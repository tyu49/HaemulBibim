using PrimeTween;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>갇힌 사람의 말 위로 철창을 떨어뜨리고, 풀려나면 들어 올린다. 말을 따라다닌다.</summary>
    public sealed class JailCages : MonoBehaviour
    {
        [SerializeField] private BoardItems items;
        [SerializeField] private BoardFollowCamera followCamera;
        [Tooltip("자리 순서대로")]
        [SerializeField] private Transform[] pawns;
        [SerializeField] private Transform cagePrefab;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private float dropHeight = 9f;

        private readonly Transform[] cages = new Transform[BoardTurnManager.MaxPlayers];
        private readonly float[] heights = new float[BoardTurnManager.MaxPlayers];
        private readonly bool[] locked = new bool[BoardTurnManager.MaxPlayers];

        private void OnEnable()
        {
            items.Changed += Refresh;
            items.Board.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            items.Changed -= Refresh;
            items.Board.StateChanged -= Refresh;
        }

        private void Refresh()
        {
            System.Span<bool> wanted = stackalloc bool[locked.Length];
            if (items.IsSpawned && items.Board.IsSpawned)
                foreach (BoardTurnPlayer player in items.Board.Players)
                    if (player.Slot < wanted.Length) wanted[player.Slot] = items.EffectsOf(player.ClientId).JailTurns > 0;

            for (int slot = 0; slot < locked.Length; slot++)
            {
                if (locked[slot] == wanted[slot]) continue;
                locked[slot] = wanted[slot];
                if (locked[slot]) Drop(slot);
                else Lift(slot);
            }
        }

        private void Drop(int slot)
        {
            if (cages[slot] == null) cages[slot] = Instantiate(cagePrefab, transform);
            cages[slot].gameObject.SetActive(true);
            // 바닥에 부딪히고 한 번 튄다.
            Tween.Custom(this, dropHeight, 0f, 0.55f, (target, value) => target.heights[slot] = value, Ease.OutBounce);
            Tween.Delay(this, 0.2f, target => target.Land(slot));
        }

        private void Land(int slot)
        {
            HaemulAudio.OneShot(HaemulAudio.Clips.jail);
            followCamera.Shake(0.35f);
            dust.transform.position = pawns[slot].position + Vector3.up * 0.06f;
            dust.Emit(34);
        }

        private void Lift(int slot)
        {
            Transform cage = cages[slot];
            if (cage == null) return;
            Tween.Custom(this, 0f, dropHeight, 0.6f, (target, value) => target.heights[slot] = value, Ease.InBack)
                .OnComplete(cage.gameObject, target => target.SetActive(false));
        }

        private void LateUpdate()
        {
            for (int slot = 0; slot < cages.Length; slot++)
            {
                if (cages[slot] == null || !cages[slot].gameObject.activeSelf) continue;
                cages[slot].position = pawns[slot].position + Vector3.up * heights[slot];
                cages[slot].localScale = pawns[slot].localScale;
            }
        }
    }
}
