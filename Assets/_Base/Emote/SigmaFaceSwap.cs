using System;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// Sigma Face 이모트의 얼굴과 손가락. 원래 머리를 목으로 접어 넣고 시그마 얼굴을 키웠다가, 끝나면 반대로 되돌린다.
    /// 크기를 애니메이션 시간에서 바로 계산해서, 도중에 점프나 다른 춤으로 끊겨도 스스로 원래 얼굴로 돌아온다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SigmaFaceSwap : MonoBehaviour
    {
        // build_dances.py의 sigma_face()와 맞춘 시각(초)
        private const float HeadOut = 0.10f, FaceIn = 0.20f, FingerIn = 0.75f, Glint = 3.12f, GlintTime = 0.36f;
        private const float FingerOut = 4.60f, FaceOut = 4.60f, HeadIn = 4.86f;
        private const float InterruptedTime = 0.16f;
        // 시그마 얼굴은 이마 옆이 원래 머리보다 좁아서, 꽃만 안쪽으로 당겨 붙인다.
        private const string FlowerName = "Flower";
        private static readonly Vector3 FlowerShift = new Vector3(0.01f, 0f, -0.045f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Animator animator;
        private SkinnedMeshRenderer skin;
        private int headIndex, state;
        private Transform head, shrinkingHead, face, finger, glint, flower;
        private float faceSize, headSize = 1f, fingerSize, interrupted;
        private bool playing;

        /// <summary>지금 시그마 얼굴이 보이는 중인지</summary>
        public bool IsShowing => playing;

        public static void Begin(Animator animator, GameObject facePrefab, GameObject fingerPrefab, int state)
        {
            if (!animator.TryGetComponent(out SigmaFaceSwap swap)) swap = animator.gameObject.AddComponent<SigmaFaceSwap>();
            swap.StartSwap(animator, facePrefab, fingerPrefab, state);
        }

        private void StartSwap(Animator owner, GameObject facePrefab, GameObject fingerPrefab, int stateHash)
        {
            Restore();
            animator = owner;
            state = stateHash;
            // 옷도 SkinnedMeshRenderer라서 몸은 이름으로 찾는다.
            skin = transform.Find("Player").GetComponent<SkinnedMeshRenderer>();
            Transform[] bones = skin.bones;
            headIndex = Array.FindIndex(bones, bone => bone.name == "Head");
            head = bones[headIndex];

            // Head 뼈를 줄이면 모자까지 줄어든다. 머리 살만 따라오는 뼈를 하나 끼워 그것만 줄인다.
            // 이모트 중에 악세서리를 바꿔도 찾을 수 있게 이름은 같게 둔다.
            if (shrinkingHead == null)
            {
                shrinkingHead = new GameObject(head.name).transform;
                shrinkingHead.SetParent(head, false);
            }

            bones[headIndex] = shrinkingHead;
            skin.bones = bones;

            face = Attach(facePrefab, head);
            glint = face.Find("Glint");
            finger = Attach(fingerPrefab, Array.Find(bones, bone => bone.name == "Hand.R"));
            var color = new MaterialPropertyBlock();
            skin.GetPropertyBlock(color, 0);
            var fingerSkin = finger.GetComponentInChildren<MeshRenderer>();
            fingerSkin.sharedMaterial = skin.sharedMaterials[0];
            if (color.HasColor(BaseColor)) fingerSkin.SetPropertyBlock(color);

            flower = null;
            if (TryGetComponent(out PlayerLookView look) && look.Accessory != null && look.Accessory.name.StartsWith(FlowerName))
                flower = look.Accessory;

            interrupted = 0f;
            playing = true;
            Pose(0f);
        }

        private Transform Attach(GameObject prefab, Transform bone)
        {
            Transform made = Instantiate(prefab, bone, false).transform;
            foreach (Transform part in made.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = skin.gameObject.layer;
            return made;
        }

        private void LateUpdate()
        {
            if (!playing) return;

            if (interrupted <= 0f && TryGetTime(out float time))
            {
                Pose(time);
                return;
            }

            // 이모트가 끝났거나 끊겼다. 남은 크기에서 빠르게 되돌린다.
            interrupted += Time.deltaTime;
            float left = 1f - Mathf.Clamp01(interrupted / InterruptedTime);
            if (left <= 0f)
            {
                Restore();
                return;
            }

            Apply(faceSize * left, Mathf.Lerp(1f, headSize, left), fingerSize * left, 0f);
        }

        /// <summary>끊긴 뒤 섞이는 동안에는 이미 다음 동작이 진짜이므로 false다.</summary>
        private bool TryGetTime(out float seconds)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                bool entering = next.fullPathHash == state;
                if (entering) info = next;
                // 끝까지 다 보여 주고 Idle로 넘어가는 중이면 계속 이어 간다.
                else if (info.fullPathHash == state && info.normalizedTime < 0.9f) info = next;
            }

            seconds = info.normalizedTime * info.length;
            return info.fullPathHash == state && info.normalizedTime < 1f;
        }

        private void Pose(float time)
        {
            faceSize = PopIn(time, FaceIn, 0.34f) * (1f - Ease(time, FaceOut, 0.28f));
            headSize = Mathf.Max(1f - Ease(time, HeadOut, 0.16f), PopIn(time, HeadIn, 0.3f));
            fingerSize = PopIn(time, FingerIn, 0.2f) * (1f - Ease(time, FingerOut, 0.16f));
            Apply(faceSize, headSize, fingerSize, Mathf.Clamp01((time - Glint) / GlintTime));
        }

        private void Apply(float faceScale, float headScale, float fingerScale, float glintAge)
        {
            face.localScale = Vector3.one * Mathf.Max(0.001f, faceScale);
            shrinkingHead.localScale = Vector3.one * Mathf.Max(0.001f, headScale);
            finger.localScale = Vector3.one * Mathf.Max(0.001f, fingerScale);
            face.gameObject.SetActive(faceScale > 0.01f);
            finger.gameObject.SetActive(fingerScale > 0.01f);

            if (flower != null) flower.localPosition = FlowerShift * faceScale;

            // 손가락이 떠난 턱 끝에서 한 번 반짝인다.
            bool shining = glintAge > 0f && glintAge < 1f;
            glint.gameObject.SetActive(shining);
            Camera view = Camera.main;
            if (!shining || view == null) return;
            glint.localScale = Vector3.one * Mathf.Sin(glintAge * Mathf.PI);
            glint.rotation = view.transform.rotation * Quaternion.Euler(0f, 0f, glintAge * 100f - 50f);
        }

        private static float Ease(float time, float start, float duration)
        {
            float t = Mathf.Clamp01((time - start) / duration);
            return t * t;
        }

        /// <summary>목표보다 크게 튀어나왔다가 돌아온다.</summary>
        private static float PopIn(float time, float start, float duration)
        {
            float t = Mathf.Clamp01((time - start) / duration);
            if (t <= 0f) return 0f;
            t -= 1f;
            return 1f + 3.6f * t * t * t + 2.6f * t * t;
        }

        private void Restore()
        {
            if (!playing) return;
            playing = false;
            faceSize = fingerSize = 0f;
            headSize = 1f;

            if (skin != null)
            {
                Transform[] bones = skin.bones;
                bones[headIndex] = head;
                skin.bones = bones;
            }

            if (flower != null) flower.localPosition = Vector3.zero;
            if (face != null) Destroy(face.gameObject);
            if (finger != null) Destroy(finger.gameObject);
        }

        private void OnDisable() => Restore();
    }
}
