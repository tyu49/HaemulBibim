using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using HorseRace;
using PrimeTween;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.Court
{
    /// <summary>
    /// 소송의 화면. 판결은 CourtRules(온라인에서는 서버)가 정하고 여기는 받은 대로 보여 준다.
    /// 씬을 바로 실행하면 봇과 소송하고, 보드게임에서는 BoardCourt가 GoOnline으로 진행을 맡는다.
    /// 자리 0은 고소한 사람(왼쪽), 1은 고소당한 사람(오른쪽), 나머지는 방청석이다.
    /// 영역전개부터의 연출은 CourtGame.Domain.cs에 있다.
    /// </summary>
    public sealed partial class CourtGame : MonoBehaviour
    {
        public enum TestOutcome { Random, HigherFeeWins, Overturned, Draw }

        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };
        private static readonly Vector3 TowardCamera = Vector3.back;

        [Header("혼자 테스트")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(2, 4)] private int testPlayerCount = 4;
        [SerializeField] private TestOutcome testOutcome;
        [SerializeField, Min(0)] private int testMoney = 100;
        [SerializeField] private float testHireSeconds = 30f;

        [Header("법정")]
        [SerializeField] private Camera view;
        [SerializeField] private CourtActor[] parties;
        [SerializeField] private CourtLawyer[] lawyers;
        [SerializeField] private CourtActor[] audience;
        [SerializeField] private CourtActor judge;
        [SerializeField] private Transform beard;
        [SerializeField] private Transform gavel;
        [Tooltip("받침의 윗면. 판사 것과 양측 연단의 것")]
        [SerializeField] private Transform judgeBlock;
        [SerializeField] private Transform[] podiumBlocks;
        [Tooltip("영역전개 동안 사라지는 것들")]
        [SerializeField] private GameObject courtroom;
        [SerializeField] private Light key;
        [SerializeField] private Light[] partyLights;
        [SerializeField] private Transform crown;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private HorseRaceIntro intro;
        [SerializeField] private CourtHud hud;
        [Tooltip("판결이 끝난 뒤 춤을 보여 주는 시간")]
        [SerializeField] private float resultDuration = 6.5f;

        [Header("소리")]
        [SerializeField] private AudioSource music;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip tensionMusic, victoryMusic, domainMusic;
        [SerializeField] private AudioClip gavelSound, gavelFastSound, gavelFinalSound, tickSound, coinSound, hireSound, drumrollSound, scratchSound;
        [SerializeField] private AudioClip domainSound, bladeSound, throwSound, impactSound, shatterSound, sansVoice, cheerSound;

        private readonly List<CourtPlayer> players = new();
        private readonly int[] testFees = { -1, -1 };
        private Pose home, wanted, smooth;
        private Pose[] partyHomes;
        private float homeFov, wantedFov, follow = 5f, shake, keyPower, partyPower;
        private int localSeat = -1;
        private bool cameraFree, isOnline, canRestart, isHiring;
        private Transform crowned;

        public event Action IntroFinished;
        public event Action<int> FeeChosen;
        public event Action ResultShown;

        private void Awake()
        {
            home = wanted = smooth = new Pose(view.transform.position, view.transform.rotation);
            homeFov = wantedFov = view.fieldOfView;
            keyPower = key.intensity;
            partyPower = partyLights[0].intensity;
            foreach (Light spot in partyLights) spot.intensity = 0f;
            partyHomes = parties.Select(party => new Pose(party.transform.position, party.transform.rotation)).ToArray();
            foreach (CourtLawyer lawyer in lawyers) lawyer.gameObject.SetActive(false);
            crown.gameObject.SetActive(false);
            PrepareDomain();
            hud.FeeChanged += OnFeeChanged;
            hud.FeeConfirmed += OnFeeConfirmed;
            hud.SecondPassed += () => effects.PlayOneShot(tickSound);
        }

        private void Start()
        {
            if (!fillTestPlayers || players.Count > 0) return;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(PreviewKey, false))
            {
                StartCoroutine(PreviewOverturn());
                return;
            }
#endif
            Begin(CreateTestPlayers());
        }

#if UNITY_EDITOR
        /// <summary>Tools 메뉴의 역전 미리보기가 켜는 SessionState 이름</summary>
        public const string PreviewKey = "HaemulBibim.Court.PreviewOverturn";

        /// <summary>인트로와 고용을 건너뛰고 판결부터 보여 준다. 돈을 적게 낸 내가 판결을 뒤집는다.</summary>
        private IEnumerator PreviewOverturn()
        {
            Seat(CreateTestPlayers());
            intro.gameObject.SetActive(false);
            cameraFree = true;
            hud.ShowPlayers(players[0], parties[0].BodyColor, players[1], parties[1].BodyColor);
            yield return new WaitForSeconds(0.5f);
            Conclude(30, 60, CourtRules.Judge(30, 60, 20, 1f, 0f));
        }
#endif

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
        }

        public void Begin(IReadOnlyList<CourtPlayer> newPlayers)
        {
            Seat(newPlayers);
            StartCoroutine(PlayIntro());
        }

        private void Seat(IReadOnlyList<CourtPlayer> newPlayers)
        {
            if (newPlayers.Count < 2 || newPlayers.Count > 2 + audience.Length)
                throw new ArgumentException($"2~{2 + audience.Length}명만 할 수 있습니다.", nameof(newPlayers));
            players.Clear();
            players.AddRange(newPlayers);
            int mine = players.FindIndex(player => player.IsLocal);
            localSeat = mine < 2 ? mine : -1;
            for (int i = 0; i < 2; i++) parties[i].Setup(players[i]);
            for (int i = 0; i < audience.Length; i++)
            {
                if (i + 2 < players.Count) audience[i].Setup(players[i + 2]);
                else audience[i].gameObject.SetActive(false);
            }
            judge.Dress(new PlayerLook { Body = PlayerLookCatalog.Instance.DefaultBody });
            judge.TakeGavel(gavel, judge.transform.InverseTransformPoint(judgeBlock.position), false);
        }

        // ---------- 시작 ----------

        private IEnumerator PlayIntro()
        {
            HaemulAudio.OneShot(HaemulAudio.Clips.courtEntrance);
            yield return intro.Play(view, transform, parties[0].transform);
            cameraFree = true;
            hud.ShowPlayers(players[0], parties[0].BodyColor, players[1], parties[1].BodyColor);
            yield return Bang(1f, gavelSound, 0.9f);
            IntroFinished?.Invoke();
            if (isOnline) yield break;

            StartHire(testHireSeconds);
            for (int seat = 0; seat < 2; seat++)
                if (seat != localSeat) StartCoroutine(ChooseAsBot(seat));
            yield return new WaitUntil(() => testFees.All(fee => fee >= 0));
            yield return new WaitForSeconds(0.4f);
            Conclude(testFees[0], testFees[1], JudgeTest());
        }

        /// <summary>양측이 몰래 변호사비를 정한다. 고른 변호사는 자기 화면에만 보인다.</summary>
        public void StartHire(float seconds)
        {
            isHiring = true;
            PlayMusic(tensionMusic, 0.5f);
            hud.StartTimer(seconds);
            if (localSeat < 0) return;
            // 내 쪽으로 다가가 내 변호사가 바뀌는 모습을 보여 준다.
            Vector3 party = partyHomes[localSeat].position;
            Vector3 aim = party + new Vector3(0f, 0.52f, 0f);
            Vector3 position = aim + new Vector3(-0.35f * SideOf(localSeat), 0.35f, -2.9f);
            LookFrom(new Pose(position, Quaternion.LookRotation(aim - position)), 40f, 3f);
            hud.AskFee(players[localSeat].Money);
        }

        private void OnFeeChanged(int fee)
        {
            if (!isHiring || localSeat < 0) return;
            if (lawyers[localSeat].Show(CourtRules.TierOf(fee))) effects.PlayOneShot(hireSound, 0.7f);
            else effects.PlayOneShot(tickSound, 0.25f);
        }

        private void OnFeeConfirmed(int fee)
        {
            effects.PlayOneShot(coinSound);
            if (isOnline) FeeChosen?.Invoke(fee);
            else SubmitTest(localSeat, fee);
        }

        /// <summary>금액은 알리지 않고 정했다는 것만 보여 준다.</summary>
        public void ShowSubmitted(int seat)
        {
            hud.ShowSubmitted(seat);
            effects.PlayOneShot(tickSound);
        }

        // ---------- 판결 ----------

        public void Conclude(int fee0, int fee1, CourtVerdict verdict) => StartCoroutine(PlayVerdict(new[] { fee0, fee1 }, verdict));

        private IEnumerator PlayVerdict(int[] amounts, CourtVerdict verdict)
        {
            isHiring = false;
            hud.StopTimer();
            yield return Reveal(amounts);
            yield return Suspense(verdict);
            if (verdict.IsDraw) yield return ShowDraw();
            else
            {
                StartDance(verdict.Favored);
                if (verdict.IsOverturned) yield return Overturn(verdict);
                else
                {
                    StepOut(1 - verdict.Favored);
                    parties[1 - verdict.Favored].Play(CourtActor.Fall, 0.05f);
                    yield return new WaitForSeconds(0.7f);
                    effects.PlayOneShot(gavelFastSound, 0.6f);
                    Shake(0.4f);
                }
                ShowDeltas(verdict);
            }

            yield return new WaitForSeconds(resultDuration);
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.ShowRetry();
            canRestart = true;
        }

        /// <summary>양쪽의 금액이 같이 올라가고, 등급을 넘을 때마다 변호사가 더 비싼 사람으로 바뀐다.</summary>
        private IEnumerator Reveal(int[] amounts)
        {
            foreach (CourtLawyer lawyer in lawyers) lawyer.Show(-1);
            music.Stop();
            CutTo(new Pose(home.position, home.rotation), homeFov);
            LookFrom(new Pose(home.position + home.forward * 0.35f + Vector3.down * 0.1f, home.rotation), homeFov, 0.8f);
            effects.PlayOneShot(gavelFastSound);
            hud.Flash(0.4f);

            int most = Mathf.Max(amounts[0], amounts[1]);
            var shown = new float[2];
            var landed = new bool[2];
            const float Seconds = 2.2f;
            float nextTick = 0f;
            for (float time = 0f; time < Seconds; time += Time.deltaTime)
            {
                // 같은 속도로 오르다가 적은 쪽이 먼저 멈춘다.
                float count = most * Mathf.Pow(time / Seconds, 1.6f);
                for (int seat = 0; seat < 2; seat++)
                {
                    shown[seat] = Mathf.Min(count, amounts[seat]);
                    if (lawyers[seat].Show(CourtRules.TierOf(Mathf.FloorToInt(shown[seat]))))
                    {
                        effects.PlayOneShot(hireSound, 0.8f);
                        Shake(0.35f);
                    }
                    if (landed[seat] || count < amounts[seat] || amounts[seat] == most) continue;
                    landed[seat] = true;
                    hud.PunchFee(seat);
                    effects.PlayOneShot(coinSound);
                }
                hud.ShowFees(shown);
                if (time >= nextTick)
                {
                    nextTick = time + 0.07f;
                    effects.PlayOneShot(tickSound, 0.35f);
                }
                yield return null;
            }
            for (int seat = 0; seat < 2; seat++)
            {
                shown[seat] = amounts[seat];
                lawyers[seat].Show(CourtRules.TierOf(amounts[seat]));
                if (amounts[seat] == most) hud.PunchFee(seat);
            }
            hud.ShowFees(shown);
            effects.PlayOneShot(coinSound);
            Shake(0.5f);
            yield return new WaitForSeconds(0.9f);
        }

        /// <summary>불이 꺼지고 조명이 양쪽을 오가다가, 판사가 땅땅땅 치는 순간 한쪽에 멈춘다.</summary>
        private IEnumerator Suspense(CourtVerdict verdict)
        {
            hud.Letterbox(true);
            hud.HideTop();
            effects.PlayOneShot(drumrollSound, 0.8f);
            Tween.LightIntensity(key, keyPower * 0.22f, 0.4f);
            Vector3 face = judge.transform.position + Vector3.up * 0.88f;
            Vector3 position = face + new Vector3(0.5f, -0.12f, -2.9f);
            LookFrom(new Pose(position, Quaternion.LookRotation(face - position)), 30f, 1.6f);
            const float Seconds = 2.4f;
            int lit = 0;
            for (float time = 0f, next = 0f; time < Seconds; time += Time.deltaTime)
            {
                if (time >= next)
                {
                    lit = 1 - lit;
                    LightParty(lit, true);
                    next = time + Mathf.Lerp(0.12f, 0.42f, time / Seconds);
                }
                yield return null;
            }
            LightParty(-1, true);

            CutTo(new Pose(face + new Vector3(-0.75f, 0.16f, -1.95f), Quaternion.LookRotation(new Vector3(0.6f, -0.26f, 1.95f)) * Quaternion.Euler(0f, 0f, -5f)), 36f);
            yield return Bang(0.42f, gavelSound, 0.7f);
            yield return Bang(0.36f, gavelSound, 0.85f);
            yield return Bang(0.75f, gavelFinalSound, 1.5f);
            hud.Flash(0.9f);
            Tween.LightIntensity(key, keyPower, 0.25f);
            LightParty(verdict.Favored, false);
            hud.Letterbox(false);
        }

        /// <summary>판사가 법봉을 치켜들었다가 seconds 뒤에 내려친다.</summary>
        private IEnumerator Bang(float seconds, AudioClip sound, float power)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                judge.Swing = SwingAt(time / seconds);
                yield return null;
            }
            judge.Swing = 0f;
            effects.PlayOneShot(sound);
            Burst(judgeBlock.position, 14, new Color(1f, 0.85f, 0.5f));
            Shake(power);
        }

        // 천천히 들고 빠르게 내려친다.
        private static float SwingAt(float t) => t < 0.65f ? Mathf.SmoothStep(0f, 1f, t / 0.65f) : 1f - Mathf.Pow((t - 0.65f) / 0.35f, 2f);

        private void LightParty(int seat, bool instantly)
        {
            for (int i = 0; i < partyLights.Length; i++)
            {
                float power = i == seat ? partyPower : 0f;
                if (instantly) partyLights[i].intensity = power;
                else Tween.LightIntensity(partyLights[i], power, 0.2f);
            }
        }

        // ---------- 결과 ----------

        private static float SideOf(int seat) => seat == 0 ? -1f : 1f;
        private static Vector3 FrontOf(int seat) => new(SideOf(seat) * 0.72f, 0f, -0.95f);

        private void StepOut(int seat) => parties[seat].Hop(FrontOf(seat), TowardCamera);

        private void StartDance(int seat)
        {
            CourtActor winner = parties[seat];
            StepOut(seat);
            winner.WearSigma();
            winner.Play(CourtActor.Victory, 0.1f);
            crowned = winner.transform;
            crown.gameObject.SetActive(true);
            PlayMusic(victoryMusic, 0.9f);
            effects.PlayOneShot(cheerSound, 0.6f);
            Burst(FrontOf(seat) + Vector3.up * 0.9f, 60, new Color(1f, 0.85f, 0.25f));
            Tween.Position(partyLights[seat].transform, partyLights[seat].transform.position + FrontOf(seat) - partyHomes[seat].position, 0.4f);
            FrameFront();
        }

        private void FrameFront()
        {
            Vector3 position = new(0f, 1.15f, -4f);
            var front = new Pose(position, Quaternion.LookRotation(new Vector3(0f, 0.72f, -0.95f) - position));
            CutTo(new Pose(front.position + Vector3.back * 0.6f, front.rotation), 46f);
            LookFrom(front, 42f, 1.5f);
        }

        /// <summary>같은 금액이면 저울처럼 양손을 오르내리는 춤(SixSeven)을 함께 춘다.</summary>
        private IEnumerator ShowDraw()
        {
            foreach (Light spot in partyLights) spot.intensity = 0f;
            for (int seat = 0; seat < 2; seat++)
            {
                StepOut(seat);
                parties[seat].Play(CourtActor.Balance, 0.1f);
            }
            judge.DropGavel().gameObject.SetActive(false);
            judge.Play(CourtActor.Balance);
            PlayMusic(victoryMusic, 0.9f);
            FrameFront();
            yield return new WaitForSeconds(0.7f);
            hud.ShowDelta(0, 0);
            hud.ShowDelta(1, 0);
        }

        private void ShowDeltas(CourtVerdict verdict)
        {
            for (int seat = 0; seat < 2; seat++) hud.ShowDelta(seat, verdict.DeltaOf(seat));
            effects.PlayOneShot(coinSound);
        }

        // ---------- 카메라, 효과 ----------

        private void Update()
        {
            if (!canRestart || Keyboard.current?.spaceKey.wasPressedThisFrame != true) return;
            canRestart = false;
            SceneManager.LoadScene(gameObject.scene.path);
        }

        private void LateUpdate()
        {
            if (crown.gameObject.activeSelf && crowned != null)
                crown.SetPositionAndRotation(crowned.position + Vector3.up * (1.52f + 0.05f * Mathf.Sin(Time.time * 4f)), Quaternion.Euler(0f, Time.time * 90f, 0f));
            if (cameraFree) MoveCamera();
        }

        private void MoveCamera()
        {
            float amount = 1f - Mathf.Exp(-follow * Time.deltaTime);
            smooth.position = Vector3.Lerp(smooth.position, wanted.position, amount);
            smooth.rotation = Quaternion.Slerp(smooth.rotation, wanted.rotation, amount);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, wantedFov, amount);
            shake = Mathf.Max(0f, shake - Time.deltaTime * 3f);
            float reach = 0.05f * shake * shake;
            view.transform.SetPositionAndRotation(
                smooth.position + smooth.rotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f)) * reach,
                smooth.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.4f * shake * shake));
        }

        private void LookFrom(Pose pose, float fieldOfView, float quickness)
        {
            wanted = pose;
            wantedFov = fieldOfView;
            follow = quickness;
        }

        private void CutTo(Pose pose, float fieldOfView)
        {
            LookFrom(pose, fieldOfView, 9f);
            smooth = pose;
            view.fieldOfView = fieldOfView;
        }

        /// <summary>from에서 target을 바라보며 자른 뒤, drift만큼 천천히 흐른다.</summary>
        private void Shot(Vector3 from, Vector3 target, float fieldOfView, float roll, Vector3 drift)
        {
            Quaternion Aim(Vector3 position) => Quaternion.LookRotation(target - position) * Quaternion.Euler(0f, 0f, roll);
            CutTo(new Pose(from, Aim(from)), fieldOfView);
            LookFrom(new Pose(from + drift, Aim(from + drift)), fieldOfView, 1.2f);
        }

        private void Shake(float power) => shake = Mathf.Max(shake, power);

        private void Burst(Vector3 position, int count, Color color)
        {
            ParticleSystem.MainModule main = sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            sparks.transform.position = position;
            sparks.Emit(count);
        }

        private void PlayMusic(AudioClip clip, float volume)
        {
            Tween.StopAll(music);
            music.clip = clip;
            music.volume = volume;
            music.pitch = 1f;
            music.Play();
        }

        // ---------- 혼자 테스트 ----------

        private List<CourtPlayer> CreateTestPlayers() => Enumerable.Range(0, testPlayerCount).Select(i => new CourtPlayer
        {
            Name = TestNames[i],
            IsLocal = i == 0,
            Money = testMoney,
            Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i, Accessory = (byte)i }
        }).ToList();

        private IEnumerator ChooseAsBot(int seat)
        {
            yield return new WaitForSeconds(Random.Range(1.5f, 4f));
            SubmitTest(seat, Random.Range(0, testMoney + 1));
        }

        private void SubmitTest(int seat, int fee)
        {
            if (seat < 0 || testFees[seat] >= 0) return;
            testFees[seat] = fee;
            ShowSubmitted(seat);
        }

        private CourtVerdict JudgeTest()
        {
            if (testOutcome == TestOutcome.Draw) testFees[1] = testFees[0];
            else if (testOutcome != TestOutcome.Random && testFees[0] == testFees[1]) testFees[1] += testFees[1] > 0 ? -1 : 1;
            float roll = testOutcome switch { TestOutcome.Overturned => 0f, TestOutcome.HigherFeeWins => 1f, _ => Random.value };
            return CourtRules.Judge(testFees[0], testFees[1], 20, 0.1f, roll);
        }
    }
}
