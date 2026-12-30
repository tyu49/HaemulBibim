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

namespace HaemulBibim.SchoolDance
{
    /// <summary>
    /// 학교 미니게임 "선생님 몰래 춤추기"의 화면. 규칙은 SchoolDanceMatch가 돌리고 여기는 받은 대로 보여 준다.
    /// 씬을 바로 실행하면 봇과 함께 혼자 해 볼 수 있고, 보드게임에서는 BoardSchoolDance가 GoOnline으로 진행을 맡는다.
    /// </summary>
    public sealed class SchoolDanceGame : MonoBehaviour, IDanceStage
    {
        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };

        [Header("혼자 테스트")]
        [Tooltip("켜면 씬을 바로 실행했을 때 내 자리와 봇을 채운다.")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(1, 4)] private int testPlayerCount = 4;
        [Tooltip("봇이 멈칫을 보고 멈추기까지 걸리는 시간")]
        [SerializeField] private Vector2 botReaction = new(0.2f, 0.75f);

        [Header("규칙")]
        [SerializeField, Min(5f)] private float roundSeconds = 30f;
        [Tooltip("BoardPlayer.controller의 춤 상태. 춤출 때마다 하나가 무작위로 나온다.")]
        [SerializeField] private string[] dances;

        [Header("교실")]
        [SerializeField] private Camera view;
        [SerializeField] private SchoolDanceSeat[] seats;
        [SerializeField] private float seatSpacing = 1.5f;
        [SerializeField] private SchoolDanceTeacher teacher;
        [SerializeField] private HorseRaceIntro intro;
        [SerializeField] private SchoolDanceHud hud;
        [SerializeField] private float resultDuration = 6f;

        [Header("소리")]
        [SerializeField] private AudioSource music;
        [SerializeField] private AudioSource chalkLoop;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip haltSound, turnSound, cockSound, gunSound, inflateSound, popSound, bannerSound, resultSound;

        private readonly List<SchoolDancePlayer> players = new();
        private SchoolDanceMatch match;
        private Pose home, wanted, smooth;
        private float roundPitch = 1f, homeFov, wantedFov, follow, shake, musicVolume, musicTarget;
        private int localSeat = -1;
        private bool cameraFree, isOnline, isPlaying, isHolding, canRestart;
        private TeacherState teacherState;
        private AudioSource watchMusic, classroom;
        // 수업 음악은 녹음이 작아서 댄스 음악과 크기를 맞춘다.
        private const float ClassroomGain = 2.2f;

        /// <summary>인트로가 끝났다.</summary>
        public event Action IntroFinished;
        /// <summary>온라인에서 내가 춤 키를 누르거나 뗐다. 판정은 방장이 한다.</summary>
        public event Action<bool> LocalDanceChanged;
        /// <summary>순위까지 다 보여 줬다.</summary>
        public event Action ResultShown;

        public int DanceCount => dances.Length;
        public float RoundSeconds => roundSeconds;

        private void Awake()
        {
            home = wanted = smooth = new Pose(view.transform.position, view.transform.rotation);
            homeFov = wantedFov = view.fieldOfView;
            musicVolume = music.volume;
            music.volume = 0f;
        }

        private void Start()
        {
            if (fillTestPlayers && players.Count == 0) Begin(CreateTestPlayers());
        }

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
        }

        /// <summary>자리를 채우고 인트로를 보여 준다. 자리 번호는 넘긴 순서다.</summary>
        public void Begin(IReadOnlyList<SchoolDancePlayer> newPlayers)
        {
            if (newPlayers.Count == 0 || newPlayers.Count > seats.Length)
                throw new ArgumentException($"1~{seats.Length}명만 할 수 있습니다.", nameof(newPlayers));

            players.Clear();
            players.AddRange(newPlayers);
            localSeat = players.FindIndex(player => player.IsLocal);
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                Vector3 position = seats[i].transform.localPosition;
                position.x = (i - (players.Count - 1) * 0.5f) * seatSpacing;
                seats[i].transform.localPosition = position;
                seats[i].Sit(players[i], view.transform);
            }
            StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(view, transform, seats[0].transform);
            cameraFree = true;
            IntroFinished?.Invoke();
            if (isOnline) yield break;

            match = new SchoolDanceMatch(this, players.Count, dances.Length, roundSeconds);
            for (int i = 0; i < players.Count; i++)
                if (!players[i].IsLocal) StartCoroutine(PlayAsBot(i));
            yield return match.Run();
        }

        // ---------- 진행 (IDanceStage) ----------

        public void BeginRound(int[] roundSeats, int level)
        {
            for (int i = 0; i < players.Count; i++)
            {
                if (roundSeats.Contains(i)) seats[i].Restore();
                else seats[i].Leave();
            }
            SetTeacher(TeacherState.Writing);
            isPlaying = roundSeats.Contains(localSeat);
            hud.ShowGauge(isPlaying);
            hud.ShowClock(true);
            hud.SetHint(isPlaying ? DanceHint.Play : DanceHint.Watch);
            if (level > 0)
            {
                effects.PlayOneShot(bannerSound);
                hud.ShowBanner(level == 1 ? "재경기!" : $"재경기 {level}!", $"{string.Join(", ", roundSeats.Select(seat => players[seat].Name))}   더 어려워집니다", 2.2f);
            }
            if (!classroom) classroom = HaemulAudio.Channel(gameObject, true, 0f);
            classroom.clip = HaemulAudio.Clips.classroomMusic;
            if (classroom.clip) classroom.Play();
            music.pitch = roundPitch = 1f + 0.06f * level;
            if (!music.isPlaying) music.Play();
            musicTarget = musicVolume;
        }

        public void SetTeacher(TeacherState state)
        {
            if (state != TeacherState.Watching && watchMusic) watchMusic.Stop();
            teacherState = state;
            teacher.SetState(state);
            hud.Letterbox = false;
            hud.Danger = state switch { TeacherState.Watching => 1f, TeacherState.Halting => 0.35f, _ => 0f };
            chalkLoop.mute = state != TeacherState.Writing;
            // 음악이 멎는 것도 돌아본다는 신호다.
            musicTarget = state switch { TeacherState.Watching => 0f, TeacherState.Halting => musicVolume * 0.35f, _ => musicVolume };
            if (state == TeacherState.Halting) effects.PlayOneShot(haltSound);
            if (state == TeacherState.Watching)
            {
                music.volume = 0f;
                if (classroom) classroom.volume = 0f;
                if (!watchMusic) watchMusic = HaemulAudio.Channel(gameObject, true, Mathf.Min(1f, musicVolume * 1.6f));
                watchMusic.clip = HaemulAudio.Clips.teacherWatching;
                if (watchMusic.clip) watchMusic.Play();
                effects.PlayOneShot(turnSound);
                Shake(0.35f);
                LookFrom(new Pose(home.position + home.forward * 0.2f, home.rotation), homeFov - 1.5f, 16f);
            }
            else if (state == TeacherState.Halting) LookFrom(home, homeFov - 2f, 5f);
            else LookFrom(home, homeFov, 5f);
        }

        public void SetDance(int seat, int dance)
        {
            if (dance < 0) seats[seat].StopDancing();
            else seats[seat].Dance(dances[dance % dances.Length]);
        }

        public void SetGauge(int seat, float value)
        {
            if (seat == localSeat) hud.SetGauge(value);
        }

        public void SetClock(int secondsLeft)
        {
            hud.SetClock(secondsLeft);
            // 마지막 5초는 음악이 빨라진다.
            if (secondsLeft <= 5) music.pitch = roundPitch + 0.15f;
        }

        public void Shoot(int[] targets)
        {
            teacherState = TeacherState.Shooting;
            if (watchMusic) watchMusic.Stop();
            music.volume = musicTarget = 0f;
            if (classroom) classroom.volume = 0f;
            hud.Letterbox = true;
            foreach (int seat in targets) seats[seat].Freeze(teacher.transform.position);
            teacher.Shoot(targets.Select(seat => seats[seat]).ToArray(), Aim, Hit, () =>
            {
                effects.PlayOneShot(cockSound);
                Vector3 position = teacher.transform.position + new Vector3(0.55f, 0.55f, -1.9f);
                LookFrom(new Pose(position, Quaternion.LookRotation(teacher.Face + Vector3.down * 0.15f - position) * Quaternion.Euler(0f, 0f, -7f)), 38f, 13f);
            });
            if (targets.Contains(localSeat)) EndLocalPlay();
        }

        // 선생님 어깨 너머로 걸린 학생의 얼굴을 보여 준다.
        private void Aim(SchoolDanceSeat target)
        {
            Vector3 way = (target.Chest - teacher.transform.position).normalized;
            way.y = 0f;
            // 선생님 바로 뒤가 칠판이라, 벽에서 먼 쪽 어깨를 고르고 벽 앞에서 멈춘다.
            Vector3 side = Vector3.Cross(Vector3.up, way);
            if (side.z > 0f) side = -side;
            Vector3 position = teacher.transform.position - way * 0.5f + Vector3.up * 1.5f + side * 0.72f;
            position.z = Mathf.Min(position.z, teacher.transform.position.z + 0.25f);
            var pose = new Pose(position, Quaternion.LookRotation(target.Chest + Vector3.up * 0.1f - position));
            LookFrom(pose, 40f, 40f);
        }

        private void Hit(SchoolDanceSeat target)
        {
            effects.PlayOneShot(gunSound);
            HaemulAudio.OneShot(HaemulAudio.Clips.shotReaction, .52f);
            hud.Flash();
            Shake(1f);
            target.GetShot(teacher.transform.position);
        }

        public void Pop(int seat)
        {
            effects.PlayOneShot(inflateSound);
            seats[seat].Pop(0.8f, () =>
            {
                effects.PlayOneShot(popSound);
                Shake(0.7f);
            });
            if (seat == localSeat) EndLocalPlay();
        }

        private void EndLocalPlay()
        {
            isPlaying = false;
            hud.ShowGauge(false);
            hud.SetHint(DanceHint.None);
        }

        public void ShowRanks(int[] ranks)
        {
            isPlaying = false;
            hud.ShowGauge(false);
            hud.ShowClock(false);
            hud.SetHint(DanceHint.None);
            chalkLoop.mute = true;
            if (classroom) classroom.Stop();
            if (watchMusic) watchMusic.Stop();
            musicTarget = musicVolume;
            effects.PlayOneShot(resultSound);
            for (int i = 0; i < players.Count; i++) seats[i].ShowRank(ranks[i], dances[i % dances.Length]);
            string winners = string.Join(", ", players.Where((_, i) => ranks[i] == 1).Select(player => player.Name));
            hud.ShowBanner($"1등 {winners}", string.Empty, 0f);

            // 칠판 쪽에서 학생들의 얼굴을 본다.
            float width = (players.Count - 1) * seatSpacing;
            var position = new Vector3(0f, 1.75f, Mathf.Lerp(3.1f, 4.0f, width / 4.5f));
            LookFrom(new Pose(position, Quaternion.LookRotation(new Vector3(0f, 1.12f, 0f) - position)), 52f, 4f);
            teacher.gameObject.SetActive(false);
            StartCoroutine(FinishResult());
        }

        private IEnumerator FinishResult()
        {
            yield return new WaitForSeconds(resultDuration);
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.SetHint(DanceHint.Retry);
            canRestart = true;
        }

        // ---------- 입력, 카메라, 음악 ----------

        private void Update()
        {
            bool studying = classroom && classroom.isPlaying && teacherState == TeacherState.Writing;
            for (int i = 0; studying && i < players.Count; i++)
                if (seats[i].IsDancing) studying = false;
            float step = Time.deltaTime * 2.5f;
            if (classroom) classroom.volume = Mathf.MoveTowards(classroom.volume, studying ? Mathf.Min(1f, musicTarget * ClassroomGain) : 0f, step * ClassroomGain);
            music.volume = Mathf.MoveTowards(music.volume, studying ? 0f : musicTarget, step);
            Keyboard keyboard = Keyboard.current;
            if (canRestart && keyboard?.spaceKey.wasPressedThisFrame == true)
            {
                canRestart = false;
                SceneManager.LoadScene(gameObject.scene.path);
                return;
            }

            bool holding = isPlaying && Application.isFocused && keyboard?.spaceKey.isPressed == true;
            SetLocalDancing(holding);
        }

        /// <summary>내 춤을 시작하거나 멈춘다. 키 입력과 테스트가 함께 쓴다.</summary>
        private void SetLocalDancing(bool dancing)
        {
            if (isHolding == dancing) return;
            isHolding = dancing;
            if (isOnline) LocalDanceChanged?.Invoke(dancing);
            else match?.SetDancing(localSeat, dancing);
        }

        private void LookFrom(Pose pose, float fieldOfView, float speed)
        {
            wanted = pose;
            wantedFov = fieldOfView;
            follow = speed;
        }

        private void Shake(float power) => shake = Mathf.Max(shake, power);

        private void LateUpdate()
        {
            if (!cameraFree) return;
            float amount = 1f - Mathf.Exp(-follow * Time.deltaTime);
            Transform rig = view.transform;
            smooth.position = Vector3.Lerp(smooth.position, wanted.position, amount);
            smooth.rotation = Quaternion.Slerp(smooth.rotation, wanted.rotation, amount);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, wantedFov, amount);
            shake = Mathf.Max(0f, shake - Time.deltaTime * 2.6f);
            float reach = 0.13f * shake * shake;
            rig.SetPositionAndRotation(
                smooth.position + smooth.rotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f)) * reach,
                smooth.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.6f * shake * shake));
        }

        // ---------- 혼자 테스트 ----------

        private List<SchoolDancePlayer> CreateTestPlayers()
        {
            return Enumerable.Range(0, testPlayerCount).Select(i => new SchoolDancePlayer
            {
                Name = TestNames[i],
                IsLocal = i == 0,
                Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i, Accessory = (byte)(i + 1) }
            }).ToList();
        }

        private IEnumerator PlayAsBot(int seat)
        {
            while (true)
            {
                while (match.Round == null || !match.Round.IsAlive(seat) || teacherState != TeacherState.Writing) yield return null;
                yield return new WaitForSeconds(Random.Range(0.1f, 0.5f));
                if (teacherState != TeacherState.Writing) continue;
                match.SetDancing(seat, true);
                float enough = Random.Range(2f, 5f);
                while (teacherState == TeacherState.Writing && (enough -= Time.deltaTime) > 0f) yield return null;
                if (teacherState != TeacherState.Writing) yield return new WaitForSeconds(Random.Range(botReaction.x, botReaction.y));
                match.SetDancing(seat, false);
            }
        }
    }
}
