using HaemulBibim.Board;
using HaemulBibim.Court;
using UnityEngine;

namespace HaemulBibim.Hospital
{
    /// <summary>병동에서 다른 사람들에게 보이는 캐릭터. 손전등을 들고 걷거나 뛰고, 다치면 엎드려 기어다닌다.</summary>
    public sealed class HospitalPatient : MonoBehaviour
    {
        private const string Stand = "PlayerWarm", Run = "PlayerRun", Panic = "PlayerPanic";
        private const float Height = 1.55f;

        [SerializeField] private CourtActor actor;
        [SerializeField] private RuntimeAnimatorController moves;
        [SerializeField] private Light lamp;
        [SerializeField] private AudioSource steps;
        [Tooltip("벽 너머로도 보이는 실루엣")]
        [SerializeField] private Material silhouetteMaterial;
        [Tooltip("이 빠르기(m/s)일 때 달리는 동작을 원래 속도로 재생한다.")]
        [SerializeField] private float runSpeed = 4.7f;

        private Animator animator;
        private SkinnedMeshRenderer silhouette;
        private Vector3 last;
        private string playing;
        private float pace, power, stride, prone;

        public void Dress(PlayerLook look)
        {
            actor.Dress(look);
            animator = actor.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = moves;
            power = lamp.intensity;

            // 같은 뼈를 따라 움직이는 겉모습을 하나 더 두고 벽을 무시하고 그린다.
            SkinnedMeshRenderer skin = System.Array.Find(actor.GetComponentsInChildren<SkinnedMeshRenderer>(), part => part.name == "Player");
            silhouette = Instantiate(skin, skin.transform.parent);
            silhouette.name = "Silhouette";
            silhouette.SetPropertyBlock(null);
            var materials = new Material[skin.sharedMesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = silhouetteMaterial;
                silhouette.SetPropertyBlock(null, i);
            }
            silhouette.sharedMaterials = materials;
            silhouette.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            silhouette.enabled = false;
        }

        /// <param name="isExposed">함정에 걸려 벽 너머로도 보인다.</param>
        public void Show(in HospitalPose pose, bool isVisible, bool isExposed, float flicker, AudioClip[] stepSounds, float dt)
        {
            if (gameObject.activeSelf != isVisible)
            {
                gameObject.SetActive(isVisible);
                playing = null;
                last = new Vector3(pose.Position.x, 0f, pose.Position.y);
            }
            if (!isVisible) return;
            silhouette.enabled = isExposed;
            var place = new Vector3(pose.Position.x, 0f, pose.Position.y);
            float walked = Vector3.Distance(place, last);
            last = place;
            if (dt > 0f) pace = Mathf.Lerp(pace, Mathf.Min(walked / dt, 6f), dt * 10f);
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, pose.Yaw, 0f));

            bool isDown = pose.State == PersonState.Down;
            prone = Mathf.MoveTowards(prone, isDown ? 1f : 0f, dt * 2.5f);
            Lay(Mathf.SmoothStep(0f, 1f, Mathf.Max(prone, isDown ? pose.Help > 0f ? 1f - pose.Help * 0.45f : 1f : 0f)));

            string wanted = isDown ? Run : pose.BindLeft > 0f ? Panic : pace < 0.5f ? Stand : pose.SafeLeft > 0f ? Panic : Run;
            Animate(wanted, isDown ? Mathf.Clamp(pace * 0.75f, 0.06f, 0.7f) : wanted == Stand ? 0.7f : pose.BindLeft > 0f ? 1.2f : Mathf.Clamp(pace / runSpeed, 0.45f, 1.3f));
            lamp.intensity = pose.IsLit && !isDown ? power * flicker : 0f;
            lamp.transform.localRotation = Quaternion.Euler(pose.Pitch, 0f, 0f);

            stride += walked;
            if (isDown || stride < 1.25f) return;
            stride = 0f;
            steps.PlayOneShot(stepSounds[Random.Range(0, stepSounds.Length)], pace > HospitalRules.WalkSpeed * 1.25f ? 1f : 0.4f);
        }

        /// <summary>괴물의 손에 다리를 잡혀 매달린다. foot은 발의 자리, up은 머리 쪽이다.</summary>
        public void Hang(Vector3 foot, Vector3 up, Vector3 back)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            silhouette.enabled = false;
            Lay(0f);
            lamp.intensity = 0f;
            transform.SetPositionAndRotation(foot, Quaternion.LookRotation(Vector3.ProjectOnPlane(back, up), up));
            last = new Vector3(foot.x, 0f, foot.z);
            prone = 1f;
            Animate(Panic, 1.6f);
        }

        // 엎드리면 몸의 한가운데가 제자리에 오도록 뒤로 물린다.
        private void Lay(float amount)
        {
            Transform body = actor.transform;
            body.localRotation = Quaternion.Euler(amount * 84f, 0f, 0f);
            body.localPosition = new Vector3(0f, amount * 0.20f, amount * -Height * 0.5f);
        }

        private void Animate(string wanted, float speed)
        {
            if (wanted != playing)
            {
                playing = wanted;
                animator.CrossFadeInFixedTime(wanted, 0.12f, 0, 0f);
            }
            animator.speed = speed;
        }
    }
}
