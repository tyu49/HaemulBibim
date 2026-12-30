using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>
    /// 규칙의 시간에 맞춰 동작을 튼다. 동작은 1프레임이 1틱이라, 조금 어긋나면 재생 속도를 바꿔 서서히 맞춘다.
    /// 타격감을 위해 잠깐 멈춰도 그 뒤에 저절로 따라잡는다.
    /// </summary>
    public sealed class MotionDriver
    {
        private const int None = -1;

        private readonly Animator animator;
        private string shown;
        private int shownKey = None, startedAt;
        private float frozen;

        public MotionDriver(Animator animator)
        {
            this.animator = animator;
        }

        /// <summary>때리거나 맞은 순간 그대로 굳는다.</summary>
        public void Freeze(float seconds) => frozen = Mathf.Max(frozen, seconds);

        /// <summary>반복하는 동작. 이미 틀고 있으면 이어 간다.</summary>
        public void Loop(string state, float pace = 1f, float fade = 0.12f)
        {
            if (Begin(state, None, 0f, fade)) return;
            Apply(pace);
        }

        /// <summary>한 번 하는 동작. key가 바뀌면 처음부터 다시 튼다.</summary>
        public void Follow(string state, int key, float seconds, float fade = 0.06f)
        {
            if (Begin(state, key, seconds, fade)) return;
            AnimatorStateInfo info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            // info.length는 재생 속도로 나눈 값이라, 곱해서 원래 길이로 되돌린다.
            float length = info.length * animator.speed;
            float gap = info.IsName(state) ? Mathf.Min(seconds, length) - info.normalizedTime * length : 0f;
            Apply(Mathf.Clamp(1f + gap * 9f, 0.05f, 4f));
        }

        private bool Begin(string state, int key, float seconds, float fade)
        {
            if (state == shown && key == shownKey) return false;
            shown = state;
            shownKey = key;
            startedAt = Time.frameCount;
            animator.speed = 1f;
            animator.CrossFadeInFixedTime(state, fade, 0, Mathf.Max(0f, seconds));
            return true;
        }

        private void Apply(float pace)
        {
            // 막 바꾼 동작은 다음 프레임에야 재생 정보가 나온다.
            if (Time.frameCount - startedAt < 2) return;
            frozen -= Time.deltaTime;
            animator.speed = frozen > 0f ? 0.01f : pace;
        }
    }
}
