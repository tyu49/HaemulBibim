using System.Collections;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>콜택시 연출. 하늘에서 내려온 택시가 말을 태우고 날아가 건물 칸에 내려 준다.</summary>
    public sealed partial class BoardTurnView
    {
        private const float TaxiSide = 1.9f, TaxiSky = 13f, TaxiSize = 1.35f;

        private void OnTaxiStarted(ulong actor, int from, int to, int id) =>
            queue.Enqueue(PlayTaxi(SlotOf(actor), from, to, id));

        /// <summary>택시로 갈 곳을 고르는 동안 그 건물을 미리 보여 준다. 음수면 다시 말을 본다.</summary>
        public void PreviewTile(int tile)
        {
            if (map == null || playing || queue.Count > 0) return;
            if (tile >= 0)
            {
                BoardPathNode node = map.Graph[tile];
                Vector3 stand = node.StandPoint.position;
                followCamera.KeepVisible(new[] { stand });
                followCamera.LookAtPoint(node.Landmark != null ? Vector3.Lerp(stand, node.Landmark.position, 0.5f) : stand, 17f);
                return;
            }

            int slot = SlotOf(manager.ActiveClientId.Value);
            if (slot < 0 || tiles[slot] < 0) return;
            followCamera.KeepVisible(TilesAhead(map.Graph[tiles[slot]], 1));
            followCamera.Follow(pawns[slot].transform, 10f);
        }

        private IEnumerator PlayTaxi(int slot, int from, int to, int id)
        {
            ClearArrows();
            // 타고 있던 사람이 나가면 Refresh가 tiles를 -1로 바꾸고, 남은 연출은 바로 끝난다.
            if (slot >= 0 && tiles[slot] >= 0)
            {
                hud.SetCinematic(true);
                hud.HideSteps(false);
                movingSlot = slot;
                tiles[slot] = to;
                ArrangeSeats(from);
                ArrangeSeats(to);

                GameObject taxi = Instantiate(Resources.Load<GameObject>("BoardTaxi"), transform);
                yield return RideTaxi(slot, taxi.transform, map.Graph[from], map.Graph[to]);

                Destroy(taxi);
                pawns[slot].transform.localScale = Vector3.one;
                pawns[slot].GetComponent<Animator>().speed = 1f;
                if (tiles[slot] >= 0) followCamera.Follow(pawns[slot].transform, 8f);
                movingSlot = -1;
                hud.SetCinematic(false);
            }

            manager.ReportDoneRpc(id);
        }

        private IEnumerator RideTaxi(int slot, Transform taxi, BoardPathNode from, BoardPathNode to)
        {
            const float hopSpeed = 1.6f;
            BoardPlayerMotion pawn = pawns[slot];
            bool Gone() => tiles[slot] < 0;

            Vector3 travel = to.StandPoint.position - from.StandPoint.position;
            travel.y = 0f;
            Vector3 heading = travel.sqrMagnitude > 0.01f ? travel.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, heading) * TaxiSide;
            Vector3 start = from.StandPoint.position + side, end = to.StandPoint.position + side;
            taxi.rotation = Quaternion.LookRotation(heading);
            taxi.localScale = Vector3.one * TaxiSize;

            // 1. 말 옆으로 쿵 내려온다.
            followCamera.Follow(pawn.transform, 10f);
            HaemulAudio.OneShot(HaemulAudio.Clips.transitionWind, 0.3f);
            for (float t = 0f; t < 1f && !Gone(); t += Time.deltaTime / 0.55f)
            {
                taxi.position = start + Vector3.up * (TaxiSky * (1f - t * t));
                yield return null;
            }
            if (Gone()) yield break;
            taxi.position = start;
            TaxiLanded(taxi);
            yield return Squash(taxi, 0.28f);

            // 2. 올라탄다.
            insidePoint.position = start + Vector3.up * 0.35f;
            pawn.GetComponent<Animator>().speed = hopSpeed;
            StartCoroutine(ScalePawn(pawn, 1f, 0f, 0.24f, 0.2f));
            yield return Hop(pawn, insidePoint, hopSpeed, () => HaemulAudio.OneShot(HaemulAudio.Clips.trainDoor, 0.5f));
            if (Gone()) yield break;
            pawn.transform.localScale = Vector3.zero;
            yield return Squash(taxi, 0.22f);

            // 3. 건물 위를 넘어 날아간다. 먼 곳일수록 높이, 조금 더 오래 난다.
            float length = Vector3.Distance(start, end), seconds = Mathf.Clamp(length / 26f, 1.5f, 3f);
            float height = Mathf.Lerp(7f, TaxiSky, Mathf.InverseLerp(10f, 60f, length));
            followCamera.KeepVisible(new Vector3[0]);
            followCamera.Follow(taxi, 12f);
            HaemulAudio.OneShot(HaemulAudio.Clips.transitionWind, 0.3f);
            Dust(start, 14);
            float nextDust = 0f;
            for (float time = 0f; time < seconds && !Gone(); time += Time.deltaTime)
            {
                float t = time / seconds, k = Mathf.SmoothStep(0f, 1f, t);
                float climb = Mathf.Cos(Mathf.PI * t);
                taxi.SetPositionAndRotation(Vector3.Lerp(start, end, k) + Vector3.up * (height * Mathf.Sin(Mathf.PI * t)),
                    Quaternion.LookRotation(heading) * Quaternion.Euler(-24f * climb, 0f, 7f * Mathf.Sin(t * 14f) * Mathf.Sin(Mathf.PI * t)));
                if (time >= nextDust)
                {
                    nextDust = time + 0.05f;
                    Dust(taxi.position - taxi.forward * 1.2f, 3);
                }

                yield return null;
            }
            if (Gone()) yield break;
            taxi.SetPositionAndRotation(end, Quaternion.LookRotation(heading));
            TaxiLanded(taxi);
            yield return Squash(taxi, 0.28f);

            // 4. 칸에 내려 주고 떠난다.
            followCamera.Follow(seats[slot], 9f);
            pawn.transform.position = end + Vector3.up * 0.35f;
            HaemulAudio.OneShot(HaemulAudio.Clips.trainDoor, 0.5f);
            StartCoroutine(ScalePawn(pawn, 0f, 1f, 0f, 0.25f));
            yield return Hop(pawn, seats[slot], hopSpeed, () => Landed(pawn, 0, slot, 0, true));
            for (float t = 0f; t < 1f && !Gone(); t += Time.deltaTime / 0.6f)
            {
                taxi.position = end + heading * (5f * t * t) + Vector3.up * (TaxiSky * t * t);
                taxi.localScale = Vector3.one * (TaxiSize * (1f - t * t * t));
                yield return null;
            }
        }

        private void TaxiLanded(Transform taxi)
        {
            Dust(taxi.position, 18);
            followCamera.Shake(0.18f);
            HaemulAudio.OneShot(HaemulAudio.Clips.itemHit, 0.45f);
        }

        /// <summary>눌렸다가 튀어 오른다.</summary>
        private static IEnumerator Squash(Transform body, float seconds)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float press = 0.3f * Mathf.Sin(Mathf.PI * t) * (1f - t);
                body.localScale = new Vector3(1f + press * 0.6f, 1f - press, 1f + press * 0.6f) * TaxiSize;
                yield return null;
            }

            body.localScale = Vector3.one * TaxiSize;
        }
    }
}
