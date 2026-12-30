using HaemulBibim.Board;
using HaemulBibim.Court;
using UnityEngine;

namespace HaemulBibim.Hospital
{
    /// <summary>병동에서 다른 사람들에게 보이는 캐릭터. 손전등을 들고 걷거나 뛰고, 붙잡힌 직후에는 허둥댄다.</summary>
    public sealed class HospitalPatient : MonoBehaviour
    {
        private const string Stand = "PlayerWarm", Run = "PlayerRun", Panic = "PlayerPanic";

        [SerializeField] private CourtActor actor;
        [SerializeField] private RuntimeAnimatorController moves;
        [SerializeField] private Light lamp;
        [SerializeField] private AudioSource steps;
        [Tooltip("이 빠르기(m/s)일 때 달리는 동작을 원래 속도로 재생한다.")]
        [SerializeField] private float runSpeed = 4.7f;

        private Animator animator;
        private Vector3 last;
        private string playing;
        private float pace, power, stride;

        public void Dress(PlayerLook look)
        {
            actor.Dress(look);
            animator = actor.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = moves;
            power = lamp.intensity;
        }

        public void Show(in HospitalPose pose, bool isVisible, float flicker, AudioClip[] stepSounds, float dt)
        {
            if (gameObject.activeSelf != isVisible)
            {
                gameObject.SetActive(isVisible);
                playing = null;
                last = new Vector3(pose.Position.x, 0f, pose.Position.y);
            }
            if (!isVisible) return;
            var place = new Vector3(pose.Position.x, 0f, pose.Position.y);
            float walked = Vector3.Distance(place, last);
            last = place;
            if (dt > 0f) pace = Mathf.Lerp(pace, Mathf.Min(walked / dt, 6f), dt * 10f);
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, pose.Yaw, 0f));

            string wanted = pace < 0.5f ? Stand : pose.SafeLeft > 0f ? Panic : Run;
            if (wanted != playing)
            {
                playing = wanted;
                animator.CrossFadeInFixedTime(wanted, 0.12f, 0, 0f);
            }
            animator.speed = wanted == Stand ? 0.7f : Mathf.Clamp(pace / runSpeed, 0.45f, 1.3f);
            lamp.intensity = pose.IsLit ? power * flicker : 0f;
            lamp.transform.localRotation = Quaternion.Euler(pose.Pitch, 0f, 0f);

            stride += walked;
            if (stride < 1.25f) return;
            stride = 0f;
            steps.PlayOneShot(stepSounds[Random.Range(0, stepSounds.Length)], pace > HospitalRules.WalkSpeed * 1.25f ? 1f : 0.4f);
        }
    }
}
