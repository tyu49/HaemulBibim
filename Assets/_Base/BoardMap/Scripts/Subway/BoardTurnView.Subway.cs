using System;
using System.Collections;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>지하철 연출. 역으로 들어감 → 철길의 기차 → 반대편 역까지 운행 → 역에서 나와 칸에 착지.</summary>
    public sealed partial class BoardTurnView
    {
        private struct Shot
        {
            public Vector3 Focus;
            public float Distance, Pitch, Yaw;
        }

        private static readonly float[] StationYaws = { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 100f, -100f };
        private static readonly float[] StationPitches = { 26f, 36f, 48f, 60f, 72f };

        [Header("지하철")]
        [Tooltip("기차가 멈춘 뒤 출발하기까지의 시간(초)")]
        [SerializeField] private float boardingSeconds = 1.4f;
        [Tooltip("역 사이를 달리는 평균 속도")]
        [SerializeField] private float subwaySpeed = 36f;

        private SubwayEntryPanel subwayPanel;
        private Transform doorPoint, insidePoint;
        private Coroutine subwayCamera;
        private int subwayOffer;

        private void AwakeSubway()
        {
            subwayPanel = Instantiate(Resources.Load<SubwayEntryPanel>("SubwayEntry"), transform);
            doorPoint = new GameObject("SubwayDoor").transform;
            insidePoint = new GameObject("SubwayInside").transform;
            doorPoint.SetParent(transform, false);
            insidePoint.SetParent(transform, false);
        }

        private void EnableSubway()
        {
            manager.SubwayOffered += OnSubwayOffered;
            manager.SubwayDeparted += OnSubwayDeparted;
            manager.SubwayClosed += subwayPanel.Hide;
            subwayPanel.Chosen += OnSubwayChosen;
        }

        private void DisableSubway()
        {
            manager.SubwayOffered -= OnSubwayOffered;
            manager.SubwayDeparted -= OnSubwayDeparted;
            manager.SubwayClosed -= subwayPanel.Hide;
            subwayPanel.Chosen -= OnSubwayChosen;
        }

        private void OnSubwayOffered(ulong actor, int from, int to, float seconds, int ticket)
        {
            subwayOffer = ticket;
            if (actor == manager.NetworkManager.LocalClientId)
                subwayPanel.Ask(seconds);
            else
                subwayPanel.ShowWaiting(NameOf(actor), seconds);
        }

        private void OnSubwayChosen(bool ride) => manager.ChooseSubwayRpc(subwayOffer, ride);

        private void OnSubwayDeparted(ulong actor, int from, int to, int ticket)
        {
            subwayPanel.Hide();
            queue.Enqueue(PlaySubway(SlotOf(actor), from, to, ticket));
        }

        private string NameOf(ulong clientId)
        {
            foreach (BoardTurnPlayer player in manager.Players)
                if (player.ClientId == clientId) return player.Name.ToString();
            return "플레이어";
        }

        private IEnumerator PlaySubway(int slot, int from, int to, int ticket)
        {
            // 타고 있던 사람이 나가면 Refresh가 tiles를 -1로 바꾸고, 남은 연출은 바로 끝난다.
            if (slot >= 0 && tiles[slot] >= 0)
            {
                hud.SetCinematic(true);
                hud.HideSteps(false);
                movingSlot = slot;
                tiles[slot] = to;
                ArrangeSeats(from);
                ArrangeSeats(to);

                yield return RideSubway(slot, map.Graph[from], map.Graph[to], map.Train, ticket);

                if (subwayCamera != null) StopCoroutine(subwayCamera);
                subwayCamera = null;
                map.Train.Release();
                ShowTraffic(true);
                pawns[slot].transform.localScale = Vector3.one;
                pawns[slot].GetComponent<Animator>().speed = 1f;
                if (tiles[slot] >= 0) followCamera.Follow(pawns[slot].transform, 8f);
                movingSlot = -1;
                hud.SetCinematic(false);
            }

            manager.ReportSubwayDoneRpc(ticket);
        }

        private IEnumerator RideSubway(int slot, BoardPathNode from, BoardPathNode to, BoardTrain train, int ticket)
        {
            const float hopSpeed = 1.7f;
            BoardPlayerMotion pawn = pawns[slot];
            bool Gone() => tiles[slot] < 0;

            // 1. 역으로 들어간다.
            PlaceDoor(from.Landmark);
            HaemulAudio.OneShot(HaemulAudio.Clips.trainDoor);
            ShowShot(StationShot(from, out _), 0.8f);
            pawn.GetComponent<Animator>().speed = hopSpeed;
            yield return Hop(pawn, doorPoint, hopSpeed, () => Dust(pawn.transform.position, 6));
            if (Gone()) yield break;
            StartCoroutine(ScalePawn(pawn, 1f, 0f, 0.24f, 0.2f));
            yield return Hop(pawn, insidePoint, hopSpeed, () => { });
            if (Gone()) yield break;
            pawn.transform.localScale = Vector3.zero;
            yield return Wobble(from.Landmark, 0.35f);
            if (Gone()) yield break;

            // 2. 옆 철길로 카메라를 옮기면 기차가 들어와 멈춘다.
            ShowTraffic(false);
            float departure = train.StopNear(from.Landmark.position);
            float arrival = train.StopNear(to.Landmark.position);
            Coroutine arriving = StartCoroutine(train.DriveTo(departure, 3f, t => 1f - Mathf.Pow(1f - t, 3f)));
            Vector3 platform = train.PointNear(departure);
            Vector3 heading = train.HeadingNear(departure);
            ShowShot(() => RailShot(platform, heading, 12f, 20f, 0.55f), 1.5f);
            yield return arriving;
            if (Gone()) yield break;
            followCamera.Shake(0.12f);
            Dust(train.Middle, 14);
            ShowShot(() => RailShot(platform + heading * 3f, heading, 8.5f, 9f, 1.7f), boardingSeconds);
            yield return Wait(boardingSeconds, Gone);
            if (Gone()) yield break;

            // 3. 반대편 역까지 달린다. 얼굴 앞에서 출발해 옆으로 스쳐 보내고, 가운데쯤에서는 섬이 보이도록 멀어진다.
            float seconds = Mathf.Clamp(train.TravelLength(departure, arrival) / subwaySpeed, 5f, 8.5f);
            float progress = 0f;
            ShowShot(() =>
            {
                float wide = Mathf.Sin(Mathf.PI * progress);
                return RailShot(train.Middle, train.Direction, Mathf.Lerp(8.5f, 12f, progress) + 16f * wide,
                    Mathf.Lerp(9f, 20f, progress) + 14f * wide, Mathf.Lerp(1.7f, 0.55f, progress) - 0.9f * wide);
            }, 0.9f);
            followCamera.Shake(0.15f);
            Dust(train.Rear, 14);
            // 습격당하는 날에는 한창 달리던 가운데에서 갑자기 멈춘다.
            bool ambushed = manager.IsSubwayAmbushed;
            if (ambushed) seconds *= 0.55f;
            StartCoroutine(ambushed
                ? train.DriveTo(departure + train.TravelLength(departure, arrival) * 0.5f, seconds, t => t * t * (2f - t))
                : train.DriveTo(arrival, seconds, Travel));
            float nextDust = 0f;
            for (float time = 0f; time < seconds && !Gone(); time += Time.deltaTime)
            {
                progress = time / seconds * (ambushed ? 0.5f : 1f);
                followCamera.Shake(0.05f * Mathf.Sin(Mathf.PI * progress));
                if (time >= nextDust)
                {
                    nextDust = time + 0.05f;
                    Dust(train.Rear, 5);
                }

                yield return null;
            }

            if (Gone()) yield break;
            if (ambushed)
            {
                yield return BlowUp(train, ticket, Gone);
            }
            else
            {
                progress = 1f;
                followCamera.Shake(0.14f);
                Dust(train.Middle, 14);
                yield return Wait(0.6f, Gone);
            }
            if (Gone()) yield break;

            // 4. 반대편 역에서 튀어나와 칸에 착지한다.
            PlaceDoor(to.Landmark);
            HaemulAudio.OneShot(HaemulAudio.Clips.trainDoor);
            pawn.transform.position = insidePoint.position;
            train.Release();
            ShowTraffic(true);
            ShowShot(StationShot(to, out bool seesTile), 1.5f);
            yield return Wait(1.45f, Gone);
            if (Gone()) yield break;
            yield return Wobble(to.Landmark, 0.4f);
            if (Gone()) yield break;
            StartCoroutine(ScalePawn(pawn, 0f, 1f, 0f, 0.28f));
            yield return Hop(pawn, doorPoint, hopSpeed, () => Dust(pawn.transform.position, 8));
            if (Gone()) yield break;
            if (!seesTile)
            {
                StopShot();
                followCamera.Follow(pawn.transform, 8f);
            }

            yield return Hop(pawn, seats[slot], 1.4f, () =>
            {
                StopShot();
                Landed(pawn, 0, slot, 0, true);
            });
            if (Gone()) yield break;
            yield return Wait(0.5f, Gone);
        }

        /// <summary>기차가 폭발한다. 단소살인마와의 싸움이 끝나면 도착역으로 이어진다.</summary>
        private IEnumerator BlowUp(BoardTrain train, int ticket, Func<bool> gone)
        {
            manager.ExplodeSubway(train.Middle);
            StartCoroutine(train.Derail(0.5f));
            for (float time = 0f; time < 1.9f && !gone(); time += Time.deltaTime)
            {
                followCamera.Shake(0.9f * Mathf.Exp(-2.2f * time));
                yield return null;
            }

            manager.ReportSubwayDoneRpc(ticket);
            while (!manager.IsSubwayResumed && !gone()) yield return null;
        }

        // ---------- 카메라 ----------

        private void ShowShot(Shot shot, float seconds) => ShowShot(() => shot, seconds);

        /// <summary>지금 자리에서 새 장면까지 부드럽게 날아간 뒤 계속 따라간다.</summary>
        private void ShowShot(Func<Shot> target, float seconds)
        {
            StopShot();
            subwayCamera = StartCoroutine(FlyCamera(target, seconds));
        }

        private void StopShot()
        {
            if (subwayCamera != null) StopCoroutine(subwayCamera);
            subwayCamera = null;
        }

        private IEnumerator FlyCamera(Func<Shot> target, float seconds)
        {
            var start = new Shot { Focus = followCamera.Center, Distance = followCamera.Distance, Pitch = followCamera.Pitch, Yaw = followCamera.Yaw };
            for (float time = 0f; ; time += Time.deltaTime)
            {
                Shot end = target();
                float t = Mathf.Clamp01(time / seconds);
                float k = Mathf.SmoothStep(0f, 1f, t);

                // 멀리 옮겨 갈 때는 건물을 뚫지 않게 위로 떠올랐다가 내려온다.
                float lift = Mathf.Sin(Mathf.PI * k) * Mathf.InverseLerp(6f, 40f, Vector3.Distance(start.Focus, end.Focus));
                followCamera.Drive(Vector3.Lerp(start.Focus, end.Focus, k),
                    Mathf.Lerp(start.Distance, end.Distance, k) + 14f * lift,
                    Mathf.Lerp(start.Pitch, end.Pitch, k) + 26f * lift,
                    Mathf.LerpAngle(start.Yaw, end.Yaw, k));
                yield return null;
            }
        }

        /// <summary>
        /// 역의 입구와 칸이 건물에 가려지지 않는 자리를 찾는다. 정면의 낮은 각도를 먼저 고른다.
        /// 둘을 함께 볼 수 없으면 입구에 바짝 붙고 seesTile이 false가 된다.
        /// </summary>
        private Shot StationShot(BoardPathNode station, out bool seesTile)
        {
            Transform building = station.Landmark;
            Vector3 door = building.position + building.forward * 2.7f + Vector3.up;
            Vector3 tile = station.StandPoint.position + Vector3.up;
            float front = Mathf.Atan2(-building.forward.x, -building.forward.z) * Mathf.Rad2Deg;

            seesTile = true;
            Vector3 focus = Vector3.Lerp(door, tile, 0.4f);
            float distance = 6.5f + Vector3.Distance(door, tile) * 0.6f;
            if (FindShot(focus, distance, front, 50f, door, tile, out Shot both)) return both;

            seesTile = false;
            if (FindShot(door, 6f, front, 90f, door, door, out Shot close)) return close;

            seesTile = true;
            return new Shot { Focus = focus, Distance = distance, Pitch = 78f, Yaw = front };
        }

        private bool FindShot(Vector3 focus, float distance, float front, float steepest, Vector3 first, Vector3 second, out Shot shot)
        {
            foreach (float pitch in StationPitches)
            {
                if (pitch > steepest) break;
                foreach (float offset in StationYaws)
                {
                    Vector3 eye = focus - Quaternion.Euler(pitch, front + offset, 0f) * Vector3.forward * distance;
                    if (followCamera.IsHidden(first, eye) || followCamera.IsHidden(second, eye)) continue;
                    shot = new Shot { Focus = focus, Distance = distance, Pitch = pitch, Yaw = front + offset };
                    return true;
                }
            }

            shot = default;
            return false;
        }

        /// <summary>섬 바깥에서 안쪽을 보는 기차 장면. 바깥에는 가리는 건물이 없다.</summary>
        private Shot RailShot(Vector3 point, Vector3 heading, float distance, float pitch, float lead)
        {
            Vector3 outward = Vector3.Cross(Vector3.up, heading);
            if (Vector3.Dot(outward, point - map.transform.position) < 0f) outward = -outward;

            // lead가 클수록 기차 앞에서 얼굴을 보고, 작으면 옆이나 뒤에서 본다.
            Vector3 view = -(outward + heading * lead);
            return new Shot
            {
                Focus = point + Vector3.up * 1.2f,
                Distance = distance,
                Pitch = pitch,
                Yaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg
            };
        }

        // ---------- 작은 연출 ----------

        private void PlaceDoor(Transform building)
        {
            doorPoint.position = building.position + building.forward * 2.6f + Vector3.up * 0.2f;
            insidePoint.position = building.position + building.forward * 0.4f + Vector3.up * 0.2f;
        }

        /// <summary>천천히 출발해 빠르게 달리다가 천천히 멈춘다.</summary>
        private static float Travel(float t) => t * t * t * (t * (6f * t - 15f) + 10f);

        /// <summary>하늘을 나는 차는 철길 바로 바깥을 돌아 기차를 가리므로 타고 가는 동안 숨긴다.</summary>
        private void ShowTraffic(bool visible)
        {
            Transform traffic = map.Group("Traffic");
            if (traffic != null) traffic.gameObject.SetActive(visible);
        }

        private void Dust(Vector3 position, int count)
        {
            landingDust.transform.position = position + Vector3.up * 0.06f;
            landingDust.Emit(count);
        }

        private static IEnumerator Wait(float seconds, Func<bool> stop)
        {
            for (float time = 0f; time < seconds && !stop(); time += Time.deltaTime) yield return null;
        }

        private static IEnumerator ScalePawn(BoardPlayerMotion pawn, float from, float to, float delay, float seconds)
        {
            pawn.transform.localScale = Vector3.one * from;
            yield return new WaitForSeconds(delay);
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / seconds);
                pawn.transform.localScale = Vector3.one * Mathf.SmoothStep(from, to, t);
                yield return null;
            }
        }

        /// <summary>사람이 드나들 때 건물이 젤리처럼 출렁인다.</summary>
        private static IEnumerator Wobble(Transform building, float seconds)
        {
            Vector3 scale = building.localScale;
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                float wave = 0.14f * Mathf.Exp(-7f * time) * Mathf.Sin(time * 26f);
                building.localScale = Vector3.Scale(scale, new Vector3(1f + wave, 1f - wave, 1f + wave));
                yield return null;
            }

            building.localScale = scale;
        }
    }
}
