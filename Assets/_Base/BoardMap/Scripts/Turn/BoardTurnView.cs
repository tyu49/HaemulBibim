using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 화면 담당. BoardTurnManager가 알려주는 결과를 순서대로 재생하고 끝나면 보고한다.
    /// 게임 결과를 직접 정하지 않는다.
    /// </summary>
    public sealed partial class BoardTurnView : MonoBehaviour
    {
        public static readonly Color[] PlayerColors =
        {
            new Color(1.00f, 0.38f, 0.33f), new Color(0.20f, 0.62f, 0.98f),
            new Color(1.00f, 0.76f, 0.16f), new Color(0.30f, 0.78f, 0.40f)
        };

        [SerializeField] private BoardTurnManager manager;
        [SerializeField] private BoardTurnHud hud;
        [SerializeField] private BoardFollowCamera followCamera;
        [SerializeField] private BoardDiceRoller dice;
        [SerializeField] private BoardMapTransition transition;
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];

        [Header("갈림길")]
        [SerializeField] private BoardBranchArrow arrowPrefab;
        [SerializeField] private Transform landingMarker;
        [SerializeField] private float arrowDistance = 3f;
        [SerializeField] private float arrowHeight = 0.9f;

        [Header("이동 속도 (주사위 합 2 → 12)")]
        [SerializeField] private float slowestJumpSpeed = 1.3f;
        [SerializeField] private float fastestJumpSpeed = 3.2f;

        [Header("효과")]
        [SerializeField] private ParticleSystem landingDust;
        [SerializeField] private ParticleSystem arriveBurst;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip turnSound, diceSound, sumSound, hopSound, arriveSound, arrowSound;

        private readonly Queue<IEnumerator> queue = new Queue<IEnumerator>();
        private readonly List<BoardBranchArrow> arrows = new List<BoardBranchArrow>();
        private readonly Transform[] seats = new Transform[4];
        private readonly int[] tiles = { -1, -1, -1, -1 };
        private BoardEraMap map;
        private int movingSlot = -1;
        private bool playing, choiceSent, changingMap, mapShown;
        private BoardTurnPhase shownPhase = BoardTurnPhase.Waiting;
        private ulong shownActive = ulong.MaxValue;
        private BoardBranchArrow hovered;

        public static float JumpSpeed(int diceTotal, float slowest, float fastest) =>
            Mathf.Lerp(slowest, fastest, Mathf.InverseLerp(2f, 12f, diceTotal));

        private void Awake()
        {
            manager.StarView = gameObject.AddComponent<StarEventView>();
            manager.StarView.Bind(manager, pawns, followCamera, hud);
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i] = new GameObject($"Seat_{i + 1}").transform;
                seats[i].SetParent(transform, false);
            }

            landingMarker.gameObject.SetActive(false);
            AwakeSubway();

            // 씬 뷰를 가리지 않게 HUD를 꺼 두고 작업해도 Play에서는 켜진다.
            hud.gameObject.SetActive(true);

            for (int i = 0; i < manager.Maps.Count; i++) manager.Maps[i].gameObject.SetActive(false);
            map = manager.Maps[manager.StartMap];
        }

        /// <summary>컷신 없이 바로 이 맵을 보여준다. 컷신을 놓친 사람도 게임은 이어서 할 수 있다.</summary>
        private void UseMap(int index)
        {
            if (map != null) map.gameObject.SetActive(false);
            map = manager.Maps[index];
            map.gameObject.SetActive(true);
            transition.SetIsland(map);
            transition.Surface();
            followCamera.SetOccluders(map);
            mapShown = true;
            foreach (BoardPlayerMotion pawn in pawns) pawn.transform.localScale = Vector3.one;
        }

        private void Start()
        {
            for (int i = 0; i < pawns.Length; i++) pawns[i].SetColors(PlayerColors[i], new Color(0.16f, 0.17f, 0.24f));

            // 게임이 시작되면 섬이 떠오르므로 그전에는 바다만 보여준다.
            if (!mapShown)
            {
                transition.Submerge();
                foreach (BoardPlayerMotion pawn in pawns) pawn.transform.localScale = Vector3.zero;
            }

            Refresh();
        }

        private AudioSource background;
        private bool backgroundPaused;

        private void UpdateMusic()
        {
            var star = manager.StarView;
            AudioClip clip = HaemulAudio.Clips.BoardTrack(manager.MapIndex.Value, out float gain);
            if (star && star.RainMusic) (clip, gain) = (star.RainMusic, 1f);
            bool pause = UnityEngine.SceneManagement.SceneManager.GetActiveScene() != gameObject.scene || (star && star.DancePlaying);
            if (!background) background = HaemulAudio.Channel(gameObject, true, .28f);
            if (background.clip != clip)
            {
                background.Stop();
                background.clip = clip;
                background.volume = .28f * gain;
                backgroundPaused = false;
            }
            if (!clip) return;
            if (pause && background.isPlaying) { background.Pause(); backgroundPaused = true; }
            else if (!pause && !background.isPlaying)
            {
                if (backgroundPaused) background.UnPause();
                else background.Play();
                backgroundPaused = false;
            }
        }

        private void OnEnable()
        {
            manager.StateChanged += Refresh;
            manager.RollStarted += OnRollStarted;
            manager.MoveStarted += OnMoveStarted;
            manager.PlayerRelocated += OnPlayerRelocated;
            manager.TaxiStarted += OnTaxiStarted;
            manager.MapChangeStarted += OnMapChangeStarted;
            EnableSubway();
        }

        private void OnDisable()
        {
            manager.StateChanged -= Refresh;
            manager.RollStarted -= OnRollStarted;
            manager.MoveStarted -= OnMoveStarted;
            manager.PlayerRelocated -= OnPlayerRelocated;
            manager.TaxiStarted -= OnTaxiStarted;
            manager.MapChangeStarted -= OnMapChangeStarted;
            DisableSubway();
            if (background) background.Stop();
            backgroundPaused = false;
        }

        // ---------- 상태 반영 ----------

        private void Refresh()
        {
            if (!manager.IsSpawned) return;

            // 방장이 시작 맵을 바꿔 둔 경우 참가자 화면도 맞춘다.
            if (!mapShown && manager.Phase.Value == BoardTurnPhase.Waiting) map = manager.Maps[manager.MapIndex.Value];

            for (int slot = 0; slot < pawns.Length; slot++)
            {
                int index = IndexOfSlot(slot);
                pawns[slot].gameObject.SetActive(index >= 0);
                if (index < 0) tiles[slot] = -1;
                else if (tiles[slot] < 0) PlaceAt(slot, manager.Players[index].Tile);
            }
        }

        private void OnPlayerRelocated(ulong actor, int destination)
        {
            int slot = SlotOf(actor);
            if (slot < 0 || map == null || (uint)destination >= (uint)map.Graph.Count) return;
            int origin = tiles[slot];
            PlaceAt(slot, destination);
            ArrangeSeats(origin);
        }

        private void PlaceAt(int slot, int tile)
        {
            tiles[slot] = tile;
            ArrangeSeats(tile);
            foreach (int other in SlotsOn(tile)) pawns[other].transform.position = seats[other].position;
        }

        private int IndexOfSlot(int slot)
        {
            for (int i = 0; i < manager.Players.Count; i++)
                if (manager.Players[i].Slot == slot) return i;
            return -1;
        }

        private int SlotOf(ulong clientId)
        {
            foreach (BoardTurnPlayer player in manager.Players)
                if (player.ClientId == clientId) return player.Slot;
            return -1;
        }

        private List<int> SlotsOn(int tile)
        {
            var list = new List<int>();
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] == tile) list.Add(i);
            return list;
        }

        /// <summary>한 칸에 여러 말이 있으면 겹치지 않게 둘러 세운다.</summary>
        private void ArrangeSeats(int tile)
        {
            if (tile < 0) return;

            List<int> slots = SlotsOn(tile);
            Vector3 middle = map.Graph[tile].StandPoint.position;
            for (int i = 0; i < slots.Count; i++)
            {
                Vector3 offset = slots.Count == 1
                    ? Vector3.zero
                    : Quaternion.Euler(0f, 360f / slots.Count * i + (slots.Count == 2 ? -90f : -45f), 0f) * Vector3.forward * 0.6f;
                seats[slots[i]].position = middle + offset;
            }
        }

        private void Update()
        {
            if (!manager.IsSpawned) return;

            UpdateMusic();
            if (!playing && queue.Count > 0) StartCoroutine(PlayQueue());
            ShowPhase();
            UpdateIdlePawns();
            UpdateArrows();
        }

        /// <summary>연출이 밀려 있으면 끝날 때까지 기다렸다가 다음 단계를 보여준다.</summary>
        private void ShowPhase()
        {
            if (playing || queue.Count > 0) return;

            BoardTurnPhase phase = manager.Phase.Value;
            ulong active = manager.ActiveClientId.Value;
            if (phase == shownPhase && active == shownActive) return;

            shownPhase = phase;
            shownActive = active;
            int slot = SlotOf(active);
            if (phase != BoardTurnPhase.ChooseBranch) ClearArrows();
            if (slot < 0 || phase == BoardTurnPhase.Waiting) return;
            if (!mapShown && phase != BoardTurnPhase.MapChange) UseMap(manager.MapIndex.Value);

            if (phase == BoardTurnPhase.TurnStart || phase == BoardTurnPhase.WaitForRoll)
            {
                followCamera.KeepVisible(TilesAhead(map.Graph[tiles[slot]], 1));
                followCamera.Follow(pawns[slot].transform, 10f);
            }

            if (phase == BoardTurnPhase.TurnStart)
            {
                PlaySound(turnSound);
                hud.ShowTurnBanner(slot);
            }
            else if (phase == BoardTurnPhase.ChooseBranch)
            {
                ShowArrows(slot);
            }
        }

        private void UpdateIdlePawns()
        {
            if (changingMap) return;

            for (int i = 0; i < pawns.Length; i++)
            {
                if (tiles[i] < 0 || i == movingSlot) continue;

                Transform pawn = pawns[i].transform;
                pawn.position = Vector3.MoveTowards(pawn.position, seats[i].position, Time.deltaTime * 4f);
                pawn.rotation = Quaternion.RotateTowards(pawn.rotation, Quaternion.Euler(0f, 180f, 0f), Time.deltaTime * 540f);
            }
        }

        // ---------- 연출 재생 ----------

        private void OnRollStarted(ulong actor, int first, int second, int seed, int id, bool special) =>
            queue.Enqueue(PlayRoll(SlotOf(actor), first, second, seed, id, special));

        private void OnMoveStarted(ulong actor, int[] path, int total, int stepsLeft, int id) =>
            queue.Enqueue(PlayMove(SlotOf(actor), path, total, stepsLeft, id));

        private void OnMapChangeStarted(int newMap, int id)
        {
            HaemulAudio.OneShot(HaemulAudio.Clips.transitionWind, .32f);
            queue.Enqueue(PlayMapChange(newMap, id));
        }

        private IEnumerator PlayQueue()
        {
            playing = true;

            // 한 번의 이동에서 갈림길을 연달아 만나면 단계가 "선택 → 선택"으로 이어진다.
            // 연출이 시작되면 직전에 보여준 단계를 잊어야 두 번째 갈림길의 화살표도 뜬다.
            shownPhase = BoardTurnPhase.Moving;
            while (queue.Count > 0) yield return queue.Dequeue();
            playing = false;
        }

        private IEnumerator PlayRoll(int slot, int first, int second, int seed, int id, bool special)
        {
            ClearArrows();
            hud.ShowDice(true);
            dice.SetTint(special ? SpecialDicePanel.Gold : (Color?)null);
            if (slot >= 0) followCamera.Follow(pawns[slot].transform, 9f);

            yield return dice.Play(first, second, seed, strength =>
            {
                PlaySound(diceSound, Mathf.Lerp(0.35f, 1f, strength), Random.Range(0.92f, 1.12f));
                followCamera.Shake(0.07f * strength);
            });

            PlaySound(sumSound, 1f, Mathf.Lerp(0.9f, 1.25f, Mathf.InverseLerp(2f, 12f, first + second)));
            hud.ShowSum(first, second);
            followCamera.Shake(Mathf.Lerp(0.04f, 0.2f, Mathf.InverseLerp(2f, 12f, first + second)));
            yield return new WaitForSeconds(0.85f);

            hud.ShowDice(false);
            dice.Show(false);
            manager.ReportDoneRpc(id);
        }

        private IEnumerator PlayMove(int slot, int[] path, int total, int stepsLeft, int id)
        {
            ClearArrows();
            if (slot >= 0)
            {
                BoardPlayerMotion pawn = pawns[slot];
                var animator = pawn.GetComponent<Animator>();
                float speed = JumpSpeed(total, slowestJumpSpeed, fastestJumpSpeed);

                movingSlot = slot;
                animator.speed = speed;
                followCamera.Follow(pawn.transform, Mathf.Lerp(9.5f, 13f, Mathf.InverseLerp(2f, 12f, total)));
                hud.ShowSteps(pawn.transform, stepsLeft, slot);

                for (int i = 0; i < path.Length && pawn.isActiveAndEnabled; i++)
                {
                    int from = tiles[slot];
                    tiles[slot] = path[i];
                    ArrangeSeats(from);
                    ArrangeSeats(path[i]);

                    followCamera.KeepVisible(TilesAhead(map.Graph[path[i]], 1));
                    stepsLeft--;
                    bool last = stepsLeft == 0;
                    yield return Hop(pawn, seats[slot], speed, () => Landed(pawn, stepsLeft, slot, i, last));
                }

                animator.speed = 1f;
                movingSlot = -1;
                if (stepsLeft == 0) yield return new WaitForSeconds(0.25f);
                hud.HideSteps(stepsLeft > 0);
            }

            manager.ReportDoneRpc(id);
        }

        /// <summary>섬이 가라앉고 다음 시대의 섬이 떠오르는 컷신. 게임을 시작할 때는 떠오르는 부분만 나온다. 끝나면 모두 시작 칸에 서 있다.</summary>
        private IEnumerator PlayMapChange(int newMap, int id)
        {
            ClearArrows();
            changingMap = true;
            hud.HideSteps(false);
            hud.SetCinematic(true);

            var standing = new List<Transform>();
            for (int slot = 0; slot < pawns.Length; slot++)
                if (tiles[slot] >= 0) standing.Add(pawns[slot].transform);

            BoardEraMap next = manager.Maps[newMap];
            if (mapShown) yield return transition.Leave(map, standing);
            map = next;
            mapShown = true;
            yield return transition.Arrive(next);
            followCamera.SetOccluders(next);

            for (int slot = 0; slot < pawns.Length; slot++)
                if (tiles[slot] >= 0) tiles[slot] = next.Graph.StartIndex;
            ArrangeSeats(next.Graph.StartIndex);

            var landing = new List<Vector3>();
            for (int slot = 0; slot < pawns.Length; slot++)
                if (tiles[slot] >= 0 && standing.Contains(pawns[slot].transform)) landing.Add(seats[slot].position);
            standing.RemoveAll(pawn => !pawn.gameObject.activeSelf);
            yield return transition.PopOut(standing, landing, next.Graph[next.Graph.StartIndex].StandPoint.position);

            hud.SetCinematic(false);
            changingMap = false;
            manager.ReportDoneRpc(id);
        }

        private static IEnumerator Hop(BoardPlayerMotion pawn, Transform seat, float speed, System.Action onLanded)
        {
            Vector3 direction = seat.position - pawn.transform.position;
            direction.y = 0f;
            Quaternion facing = direction.sqrMagnitude > 0.01f ? Quaternion.LookRotation(direction) : pawn.transform.rotation;

            pawn.JumpTo(seat);
            bool landed = false;
            while (pawn.IsJumping)
            {
                pawn.transform.rotation = Quaternion.RotateTowards(pawn.transform.rotation, facing, Time.deltaTime * 720f * speed);
                if (!landed && (pawn.transform.position - seat.position).sqrMagnitude < 0.0025f)
                {
                    landed = true;
                    onLanded();
                }

                yield return null;
            }

            if (!landed) onLanded();
        }

        private void Landed(BoardPlayerMotion pawn, int stepsLeft, int slot, int hopIndex, bool last)
        {
            hud.ShowSteps(pawn.transform, stepsLeft, slot);
            landingDust.transform.position = pawn.transform.position + Vector3.up * 0.06f;
            landingDust.Emit(last ? 16 : 7);

            // 한 칸씩 음이 올라가다가 도착에서 터진다.
            PlaySound(hopSound, 0.7f, Mathf.Pow(2f, Mathf.Min(hopIndex, 12) / 12f));
            if (!last) return;

            PlaySound(arriveSound);
            followCamera.Shake(0.12f);
            followCamera.Follow(pawn.transform, 8f);
            ParticleSystem.MainModule main = arriveBurst.main;
            main.startColor = PlayerColors[slot];
            arriveBurst.transform.position = pawn.transform.position + Vector3.up * 0.1f;
            arriveBurst.Play();
        }

        // ---------- 갈림길 ----------

        private void ShowArrows(int slot)
        {
            ClearArrows();
            choiceSent = false;

            BoardPathNode node = map.Graph[tiles[slot]];
            Vector3 origin = node.StandPoint.position;
            Vector3 middle = origin;
            Vector3[] directions = ArrowDirections(node);
            for (int i = 0; i < node.Next.Count; i++)
            {
                middle += (node.Next[i].StandPoint.position - origin) * 0.5f;

                // 오르막길이면 화살표가 땅에 묻히지 않게 경사만큼 더 띄운다.
                Vector3 toNext = node.Next[i].StandPoint.position - origin;
                float run = new Vector2(toNext.x, toNext.z).magnitude;
                float climb = run > 0.01f ? Mathf.Max(0f, toNext.y / run) * arrowDistance : 0f;

                BoardBranchArrow arrow = Instantiate(arrowPrefab, origin + directions[i] * arrowDistance + Vector3.up * (arrowHeight + climb), Quaternion.LookRotation(directions[i]), transform);
                arrow.Setup(i, manager.IsMyTurn);
                arrows.Add(arrow);
            }

            PlaySound(arrowSound);
            followCamera.KeepVisible(TilesAhead(node, 3));
            followCamera.LookAtPoint(middle, 13.5f);
            hud.HideSteps(false);
        }

        /// <summary>갈래마다 화살표 방향. 두 길이 비슷한 쪽으로 나가면 겹치지 않게 벌린다.</summary>
        private static Vector3[] ArrowDirections(BoardPathNode node)
        {
            const float minAngle = 62f;
            var directions = new Vector3[node.Next.Count];
            for (int i = 0; i < directions.Length; i++)
            {
                directions[i] = node.Next[i].StandPoint.position - node.StandPoint.position;
                directions[i].y = 0f;
                directions[i].Normalize();
            }

            for (int i = 0; i < directions.Length; i++)
            {
                for (int j = i + 1; j < directions.Length; j++)
                {
                    float angle = Vector3.SignedAngle(directions[i], directions[j], Vector3.up);
                    float push = (minAngle - Mathf.Abs(angle)) * 0.5f * (angle < 0f ? -1f : 1f);
                    if (Mathf.Abs(angle) >= minAngle) continue;
                    directions[i] = Quaternion.Euler(0f, -push, 0f) * directions[i];
                    directions[j] = Quaternion.Euler(0f, push, 0f) * directions[j];
                }
            }

            return directions;
        }

        /// <summary>모든 갈래를 depth칸까지 따라간 위치들.</summary>
        private static List<Vector3> TilesAhead(BoardPathNode node, int depth)
        {
            var points = new List<Vector3>();
            foreach (BoardPathNode exit in node.Next)
            {
                points.Add(exit.StandPoint.position);
                if (depth > 1) points.AddRange(TilesAhead(exit, depth - 1));
            }

            return points;
        }

        private void ClearArrows()
        {
            foreach (BoardBranchArrow arrow in arrows)
                if (arrow != null) Destroy(arrow.gameObject);
            arrows.Clear();
            hovered = null;
            landingMarker.gameObject.SetActive(false);
        }

        private void UpdateArrows()
        {
            if (arrows.Count == 0 || choiceSent || !manager.IsMyTurn) return;

            BoardBranchArrow pointed = ArrowUnderPointer();
            if (pointed != hovered)
            {
                hovered = pointed;
                foreach (BoardBranchArrow arrow in arrows) arrow.Hovered = arrow == hovered;
                ShowLandingPreview();
            }

            if (hovered != null && Pointer.current != null && Pointer.current.press.wasPressedThisFrame) Choose(hovered);
        }

        private BoardBranchArrow ArrowUnderPointer()
        {
            if (Pointer.current == null) return null;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;

            Ray ray = followCamera.GetComponent<Camera>().ScreenPointToRay(Pointer.current.position.ReadValue());
            BoardBranchArrow nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (BoardBranchArrow arrow in arrows)
            {
                if (!arrow.HitArea.Raycast(ray, out RaycastHit hit, 200f) || hit.distance >= nearestDistance) continue;
                nearest = arrow;
                nearestDistance = hit.distance;
            }

            return nearest;
        }

        /// <summary>가리킨 길로 갔을 때 멈출 칸(또는 다음 갈림길)을 미리 표시한다.</summary>
        private void ShowLandingPreview()
        {
            landingMarker.gameObject.SetActive(hovered != null);
            if (hovered == null) return;

            BoardPathNode node = map.Graph[tiles[SlotOf(manager.ActiveClientId.Value)]].Next[hovered.Option];
            for (int left = manager.Remaining.Value - 1; left > 0 && !node.IsBranch; left--) node = node.Next[0];
            landingMarker.position = node.StandPoint.position;
        }

        private void Choose(BoardBranchArrow arrow)
        {
            choiceSent = true;
            arrow.Choose();
            HaemulAudio.Click();
            manager.RequestBranchRpc(arrow.Option);
        }

        private void PlaySound(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;

            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }
    }
}
