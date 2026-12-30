using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using HaemulBibim.Court;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HaemulBibim.Hospital
{
    public enum MonsterAct { None, Swing, Trap, Search, Dazed }

    /// <summary>
    /// 근육질 몸에 괴물이 된 플레이어의 머리가 붙어 있다. 위치와 하는 일만 받아 걸음, 팔, 눈빛, 소리를 만든다.
    /// 팔다리는 손과 발이 갈 곳을 정하면 관절이 따라 굽는다. 위치 값은 모두 괴물의 발밑 기준(앞이 +Z, 오른쪽이 +X)이다.
    /// </summary>
    public sealed class HospitalMonster : MonoBehaviour
    {
        /// <summary>뼈 하나. 처음 자세에서 얼마나 돌렸는지로만 움직인다.</summary>
        private readonly struct Joint
        {
            public readonly Transform Bone;
            private readonly Quaternion rest;

            public Joint(Transform bone, Transform root)
            {
                Bone = bone;
                rest = Quaternion.Inverse(root.rotation) * bone.rotation;
            }

            public void Turn(Quaternion turn) => Bone.rotation = turn * rest;
        }

        /// <summary>처형의 한 순간. 붙잡은 손의 위치와, 매달린 사람이 뻗은 방향</summary>
        private readonly struct SlamKey
        {
            public readonly float Time, Bend, Crouch;
            public readonly Vector3 Grip, Up;

            public SlamKey(float time, Vector3 grip, Vector3 up, float bend, float crouch)
            {
                Time = time;
                Grip = grip;
                Up = up.normalized;
                Bend = bend;
                Crouch = crouch;
            }
        }

        // 다리를 낚아채 머리 위로 넘겼다가 오른쪽, 왼쪽으로 번갈아 내리치고, 뒤로 젖혔다가 던진다.
        private static readonly SlamKey[] Slams =
        {
            new(0f, new Vector3(0f, 0.55f, 0.85f), Vector3.up, 34f, 0.28f),
            new(0.28f, new Vector3(0f, 0.55f, 0.85f), Vector3.up, 38f, 0.30f),
            new(0.72f, new Vector3(0.05f, 1.62f, 0.55f), new Vector3(0.15f, 1f, -0.45f), -12f, 0f),
            new(0.92f, new Vector3(0.42f, 0.50f, 0.82f), new Vector3(0.55f, -0.24f, 0.8f), 48f, 0.34f),
            new(1.02f, new Vector3(0.42f, 0.56f, 0.80f), new Vector3(0.55f, -0.16f, 0.8f), 46f, 0.32f),
            new(1.27f, new Vector3(0f, 1.62f, 0.50f), new Vector3(0f, 1f, -0.25f), -10f, 0f),
            new(1.44f, new Vector3(-0.42f, 0.50f, 0.82f), new Vector3(-0.55f, -0.24f, 0.8f), 48f, 0.34f),
            new(1.54f, new Vector3(-0.42f, 0.56f, 0.80f), new Vector3(-0.55f, -0.16f, 0.8f), 46f, 0.32f),
            new(1.77f, new Vector3(0f, 1.62f, 0.50f), new Vector3(0f, 1f, -0.25f), -10f, 0f),
            new(1.92f, new Vector3(0.42f, 0.50f, 0.82f), new Vector3(0.55f, -0.24f, 0.8f), 50f, 0.36f),
            new(2.05f, new Vector3(0.42f, 0.56f, 0.80f), new Vector3(0.55f, -0.16f, 0.8f), 48f, 0.34f),
            new(2.50f, new Vector3(0.18f, 1.50f, 0.10f), new Vector3(0.1f, 0.55f, -0.85f), -22f, 0.10f),
            new(HospitalRules.ReleaseAt, new Vector3(0f, 1.62f, 0.95f), new Vector3(0f, 0.35f, 0.95f), 26f, 0.12f)
        };

        /// <summary>바닥을 때리는 순간들</summary>
        public static readonly float[] SlamTimes = { 0.92f, 1.44f, 1.92f };

        private const float StrideLength = 1.05f, HeadScale = 0.82f;
        private static readonly Color Calm = new(1f, 0.32f, 0.22f), Angry = new(1f, 0.07f, 0.04f), Sight = new(1f, 0.86f, 0.78f), Eyes = new(7f, 0.03f, 0.02f);

        [SerializeField] private Transform hips, chest, neck, armL, armR, forearmL, forearmR, handL, handR, thighL, thighR, shinL, shinR, footL, footR;
        [Tooltip("목이 끝나는 자리. 여기에 플레이어의 머리를 붙인다.")]
        [SerializeField] private Transform headSocket;
        [SerializeField] private CourtActor face;
        [SerializeField] private Material eyeMaterial;
        [SerializeField] private SkinnedMeshRenderer body, arms;
        [SerializeField] private Light lamp, glow;
        [SerializeField] private AudioSource breath, steps;
        [SerializeField] private AudioLowPassFilter breathMuffle, stepMuffle;
        [SerializeField] private AudioClip[] stepSounds;

        private readonly List<Renderer> hiddenFromSelf = new();
        private Joint hipsJoint, chestJoint, neckJoint, footJointL, footJointR;
        private Joint[] limbs;
        private Vector3 hipsRest, handRestL, handRestR, footRestL, footRestR, socketOnNeck;
        private Vector3 last, handAtL, handAtR;
        private float phase, lampPower, glowPower, rage, stoop, bend, crouch, power = 1f, dim = 1f, actAt, slamAt = -1f, blink;
        private int stride;
        private bool isAngry, isFirstPerson, isPlaced, swingsLeft;
        private MonsterAct act;
        private Color color = Calm;
        private Transform faceBone, eye;
        private BoardPlayerMotion avatar;
        private Color faceColor;
        private SkinnedMeshRenderer faceSkin;

        public Vector3 HeadPosition => headSocket.position + headSocket.up * 0.24f;

        private void Awake()
        {
            lampPower = lamp.intensity;
            glowPower = glow.intensity;
            hipsJoint = new Joint(hips, transform);
            chestJoint = new Joint(chest, transform);
            neckJoint = new Joint(neck, transform);
            footJointL = new Joint(footL, transform);
            footJointR = new Joint(footR, transform);
            limbs = Array.ConvertAll(new[] { armL, armR, forearmL, forearmR, handL, handR, thighL, thighR, shinL, shinR }, bone => new Joint(bone, transform));
            Vector3 From(Transform bone) => transform.InverseTransformPoint(bone.position);
            hipsRest = From(hips);
            handRestL = handAtL = From(handL);
            handRestR = handAtR = From(handR);
            footRestL = From(footL);
            footRestR = From(footR);
            socketOnNeck = From(headSocket) - From(neck);
        }

        /// <summary>괴물이 된 사람의 머리를 붙이고 몸을 그 색으로 물들인다.</summary>
        public void Dress(PlayerLook look)
        {
            face.gameObject.SetActive(true);
            face.Dress(look);
            var animator = face.GetComponentInChildren<Animator>();
            animator.enabled = false;
            var skins = face.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer skin in skins) skin.enabled = skin.name == "Player";
            faceSkin = Array.Find(skins, skin => skin.name == "Player");
            Material[] materials = faceSkin.sharedMaterials;
            materials[1] = eyeMaterial;
            faceSkin.sharedMaterials = materials;
            faceSkin.updateWhenOffscreen = true;
            avatar = face.GetComponentInChildren<BoardPlayerMotion>();
            // 눈빛이 도드라지게 얼굴은 어둡게 한다.
            faceColor = Color.Lerp(face.BodyColor, new Color(0.3f, 0.3f, 0.28f), 0.2f) * 0.27f;
            faceColor.a = 1f;

            // 머리뼈만 떼어 목에 붙이고, 나머지 몸은 목 속의 한 점으로 줄인다. 모자는 머리뼈를 따라온다.
            faceBone = face.Head;
            Vector3 size = faceBone.lossyScale;
            Quaternion upright = Quaternion.Inverse(face.transform.rotation) * faceBone.rotation;
            faceBone.SetParent(headSocket, false);
            faceBone.localPosition = Vector3.zero;
            faceBone.localRotation = upright;
            faceBone.localScale = size * HeadScale;
            Transform rest = faceSkin.bones[0];
            while (rest.parent != null && rest.parent != animator.transform) rest = rest.parent;
            rest.SetParent(headSocket, false);
            rest.localPosition = Vector3.down * 0.03f;
            rest.localScale = Vector3.one * 0.0001f;

            Color skinColor = Color.Lerp(face.BodyColor, new Color(0.42f, 0.42f, 0.40f), 0.25f) * 0.72f;
            body.material.SetColor("_BaseColor", skinColor);
            arms.material.SetColor("_BaseColor", skinColor);
            hiddenFromSelf.Clear();
            hiddenFromSelf.Add(body);
            hiddenFromSelf.Add(faceSkin);
            hiddenFromSelf.AddRange(faceBone.GetComponentsInChildren<Renderer>());
            SetFirstPerson(isFirstPerson);
        }

        /// <summary>0이면 눈빛이 꺼진다.</summary>
        public void SetPower(float value) => power = value;

        public void SetSounds(bool on)
        {
            if (!on) breath.Stop();
            else if (!breath.isPlaying) breath.Play();
        }

        /// <summary>괴물이 된 사람의 화면. 머리와 몸은 숨기고 두 팔만 보인다.</summary>
        public void SetFirstPerson(bool on)
        {
            isFirstPerson = on;
            foreach (Renderer part in hiddenFromSelf) if (part != null) part.enabled = !on;
            breath.volume = on ? 0.3f : 0.85f;
            if (on) return;
            lamp.transform.localPosition = new Vector3(0f, 0.24f, 0.3f);
            lamp.transform.localRotation = Quaternion.identity;
            glow.transform.localPosition = new Vector3(0f, 0.1f, 0.6f);
            dim = 1f;
        }

        /// <summary>괴물이 된 사람의 화면에서는 눈빛이 시선을 따라간다.</summary>
        public void AimLamp(Transform eye, float strength)
        {
            lamp.transform.SetPositionAndRotation(eye.TransformPoint(0f, 0.16f, 0.1f), eye.rotation);
            glow.transform.position = eye.TransformPoint(0f, 0.15f, 0.25f);
            dim = strength;
            this.eye = eye;
        }

        /// <summary>팔 휘두르기, 함정 놓기, 사물함 뒤지기. 휘두를 때마다 손이 바뀐다.</summary>
        public void Play(MonsterAct next)
        {
            if (next == MonsterAct.Swing) swingsLeft = !swingsLeft;
            act = next;
            actAt = Time.time;
        }

        /// <param name="angry">누군가를 보고 있다.</param>
        /// <param name="isNearDoor">문을 지나느라 몸을 숙인다.</param>
        /// <param name="isMuffled">듣는 사람과의 사이에 벽이 있다.</param>
        public void Show(Vector2 position, float yaw, bool angry, bool isNearDoor, bool isMuffled)
        {
            isAngry = angry;
            slamAt = -1f;
            var place = new Vector3(position.x, 0f, position.y);
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            if (isPlaced) phase += Mathf.Min(Vector3.Distance(place, last), 0.5f) / StrideLength;
            last = place;
            isPlaced = true;
            stoop = Mathf.MoveTowards(stoop, isNearDoor ? 1f : 0f, Time.deltaTime * 5f);
            float cutoff = isMuffled ? 900f : 22000f;
            breathMuffle.cutoffFrequency = Mathf.Lerp(breathMuffle.cutoffFrequency, cutoff, Time.deltaTime * 6f);
            stepMuffle.cutoffFrequency = breathMuffle.cutoffFrequency;
            if ((int)phase == stride) return;
            stride = (int)phase;
            steps.pitch = Random.Range(0.92f, 1.06f);
            steps.PlayOneShot(stepSounds[stride % stepSounds.Length]);
        }

        /// <summary>처형 중 time초의 자세를 잡고, 붙잡힌 사람의 발이 있을 자리와 몸이 뻗은 방향을 알려 준다.</summary>
        public (Vector3 grip, Vector3 up) Slam(Vector2 position, float yaw, float time)
        {
            isAngry = true;
            slamAt = time;
            transform.SetPositionAndRotation(new Vector3(position.x, 0f, position.y), Quaternion.Euler(0f, yaw, 0f));
            last = transform.position;
            SlamKey now = SlamPose(time);
            return (transform.TransformPoint(now.Grip), transform.rotation * now.Up);
        }

        private static SlamKey SlamPose(float time)
        {
            int next = 1;
            while (next < Slams.Length - 1 && Slams[next].Time < time) next++;
            SlamKey a = Slams[next - 1], b = Slams[next];
            float t = Mathf.Clamp01(Mathf.InverseLerp(a.Time, b.Time, time));
            // 내리칠 때는 점점 빨라지고, 들어 올릴 때는 끝에서 느려진다.
            t = b.Bend > a.Bend ? t * t : Mathf.SmoothStep(0f, 1f, t);
            return new SlamKey(time, Vector3.Lerp(a.Grip, b.Grip, t), Vector3.Slerp(a.Up, b.Up, t), Mathf.Lerp(a.Bend, b.Bend, t), Mathf.Lerp(a.Crouch, b.Crouch, t));
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            rage = Mathf.MoveTowards(rage, isAngry ? 1f : 0f, dt * (isAngry ? 5f : 1.2f));
            color = Color.Lerp(color, isFirstPerson ? Sight : isAngry ? Angry : Calm, dt * 8f);
            if (Time.time > blink + 0.12f && Random.value < dt * 0.25f) blink = Time.time;
            float level = power * (isAngry ? 0.9f + 0.25f * Mathf.PerlinNoise(Time.time * 15f, 0f) : Time.time < blink + 0.12f ? 0.05f : 1f);
            lamp.color = color;
            lamp.intensity = lampPower * level * dim * (isFirstPerson ? 0.8f : 1f + rage * 0.5f);
            // 자기 화면에서는 두 팔이 어둠에 묻히지 않게 은은히 비춘다.
            glow.color = isFirstPerson ? Sight : Angry;
            glow.intensity = glowPower * (isFirstPerson ? 0.7f : level * (1f + rage * 0.8f));
            if (faceSkin != null) avatar.SetColors(faceColor, Eyes * (0.02f + level * (1f + rage * 0.6f)));
            Pose(dt);
        }

        private void Pose(float dt)
        {
            float a = Mathf.Sin(phase * Mathf.PI), b = Mathf.Cos(phase * Mathf.PI), breathing = Mathf.Sin(Time.time * 2.1f);
            float wantBend = Mathf.Lerp(8f, 20f, rage) + stoop * 24f + breathing * 1.2f, wantCrouch = 0.05f + stoop * 0.14f + rage * 0.05f, twist = -a * 9f, headTurn = rage > 0.5f ? 0f : Mathf.Sin(Time.time * 0.8f) * 16f;
            Quaternion facing = transform.rotation;
            // 1인칭에서는 어깨를 눈앞 아래로 당겨 두 팔이 늘 화면에 걸치게 한다.
            bool isMine = isFirstPerson && eye != null;
            Vector3 shift = isMine ? transform.InverseTransformPoint(eye.position) + new Vector3(0f, -1.98f, 0.12f) : Vector3.zero;

            // 걸을 때는 어깨를 크게 흔들고, 쫓을 때는 두 손을 앞으로 든다.
            var left = Vector3.Lerp(handRestL + new Vector3(-0.02f, breathing * 0.01f, 0.10f - a * 0.26f), new Vector3(-0.42f, 1.38f + a * 0.06f, 0.55f - a * 0.12f), rage);
            var right = Vector3.Lerp(handRestR + new Vector3(0.02f, breathing * 0.01f, 0.10f + a * 0.26f), new Vector3(0.42f, 1.38f - a * 0.06f, 0.55f + a * 0.12f), rage);
            if (isMine)
            {
                wantBend = 4f + stoop * 6f;
                wantCrouch = 0f;
                twist = -a * 4f;
                left = transform.InverseTransformPoint(eye.TransformPoint(-0.36f, -0.36f + a * 0.03f + breathing * 0.008f, 0.62f - a * 0.05f));
                right = transform.InverseTransformPoint(eye.TransformPoint(0.36f, -0.36f - a * 0.03f + breathing * 0.008f, 0.62f + a * 0.05f));
            }

            float quick = 14f, t = Time.time - actAt;
            switch (act)
            {
                case MonsterAct.Swing when t < HospitalRules.SwingSeconds + 0.12f:
                {
                    // 뒤로 당겼다가 얼굴 앞을 가로질러 후려친다.
                    float side = swingsLeft ? -1f : 1f, sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.34f, t)), back = Mathf.InverseLerp(0.42f, HospitalRules.SwingSeconds + 0.12f, t);
                    float angle = Mathf.Lerp(78f, -62f, sweep) * side, reach = Mathf.Lerp(0.62f, 1.02f, Mathf.Sin(sweep * Mathf.PI));
                    var hand = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * reach, Mathf.Lerp(1.95f, isMine ? 1.70f : 1.36f, sweep), Mathf.Cos(angle * Mathf.Deg2Rad) * reach + 0.05f) + shift;
                    ref Vector3 arm = ref right;
                    if (swingsLeft) arm = ref left;
                    arm = Vector3.Lerp(hand, arm, back);
                    twist = Mathf.Lerp(Mathf.Lerp(34f, -38f, sweep) * side, twist, back);
                    if (!isMine) wantBend += 10f * sweep * (1f - back);
                    quick = 40f;
                    break;
                }
                case MonsterAct.Trap when t < HospitalRules.TrapSetSeconds:
                {
                    float down = Mathf.Sin(t / HospitalRules.TrapSetSeconds * Mathf.PI);
                    left = Vector3.Lerp(left, new Vector3(-0.22f, isMine ? 1.35f : 0.22f, 0.68f) + shift, down);
                    right = Vector3.Lerp(right, new Vector3(0.22f, isMine ? 1.35f : 0.22f, 0.68f) + shift, down);
                    if (!isMine) wantBend = Mathf.Lerp(wantBend, 62f, down);
                    if (!isMine) wantCrouch = Mathf.Lerp(wantCrouch, 0.42f, down);
                    quick = 24f;
                    break;
                }
                case MonsterAct.Search when t < HospitalRules.SearchSeconds:
                    right = Vector3.Lerp(new Vector3(0.12f, 1.45f, 1.0f), new Vector3(0.75f, 1.45f, 0.35f), Mathf.InverseLerp(0.15f, 0.4f, t));
                    break;
                case MonsterAct.Dazed when power < 0.9f || power > 1.1f:
                    // 눈이 부셔 두 팔로 얼굴을 가린다.
                    left = new Vector3(-0.10f, isMine ? 1.84f : 2.02f, 0.46f) + shift;
                    right = new Vector3(0.10f, isMine ? 1.90f : 2.10f, 0.42f) + shift;
                    if (!isMine) wantBend = 24f;
                    break;
            }

            bool isSlamming = slamAt >= 0f;
            if (isSlamming && slamAt <= HospitalRules.ReleaseAt + 0.05f)
            {
                SlamKey now = SlamPose(slamAt);
                left = now.Grip + new Vector3(-0.09f, 0f, 0f);
                right = now.Grip + new Vector3(0.09f, 0f, 0f) + now.Up * 0.14f;
                bend = now.Bend;
                crouch = now.Crouch;
                twist = now.Grip.x * 42f;
                handAtL = left;
                handAtR = right;
                a = 0f;
            }
            else if (isSlamming)
            {
                // 던지고 나서 가슴을 펴고 울부짖는다.
                float roar = Mathf.InverseLerp(HospitalRules.ReleaseAt + 0.05f, HospitalRules.ReleaseAt + 0.4f, slamAt);
                left = Vector3.Lerp(left, new Vector3(-0.78f, 1.25f, 0.12f), roar);
                right = Vector3.Lerp(right, new Vector3(0.78f, 1.25f, 0.12f), roar);
                wantBend = Mathf.Lerp(20f, -16f, roar);
                a = 0f;
            }
            if (!isSlamming || slamAt > HospitalRules.ReleaseAt + 0.05f)
            {
                float follow = 1f - Mathf.Exp(-dt * quick);
                bend = Mathf.Lerp(bend, wantBend, follow);
                crouch = Mathf.Lerp(crouch, wantCrouch, follow);
                handAtL = Vector3.Lerp(handAtL, left, follow);
                handAtR = Vector3.Lerp(handAtR, right, follow);
            }

            hips.position = transform.TransformPoint(hipsRest + shift + new Vector3(a * 0.03f, -crouch - Mathf.Abs(b) * 0.03f, -crouch * 0.45f));
            Quaternion hipsTurn = facing * Quaternion.Euler(bend * 0.3f, a * 7f + twist * 0.25f, 0f), chestTurn = facing * Quaternion.Euler(bend, twist, -a * 3f);
            hipsJoint.Turn(hipsTurn);
            chestJoint.Turn(chestTurn);
            neckJoint.Turn(facing * Quaternion.Euler(bend * 0.55f, twist * 0.4f + headTurn * 0.4f, 0f));
            foreach (Joint limb in limbs) limb.Turn(facing);
            headSocket.SetPositionAndRotation(neck.position + facing * Quaternion.Euler(bend * 0.55f, twist * 0.4f, 0f) * socketOnNeck,
                facing * Quaternion.Euler(bend * 0.2f, headTurn, rage * Random.Range(-1.5f, 1.5f)));

            Vector3 StepAt(Vector3 rest, float swing, float lift) => transform.TransformPoint(rest + new Vector3(0f, Mathf.Max(0f, lift) * 0.16f, swing * 0.36f - (isSlamming ? Mathf.Sign(rest.x) * 0.16f : 0f)));
            Bend(thighL, shinL, footL, StepAt(footRestL, a, b * Walking()), facing * Vector3.forward);
            Bend(thighR, shinR, footR, StepAt(footRestR, -a, -b * Walking()), facing * Vector3.forward);
            footJointL.Turn(facing);
            footJointR.Turn(facing);
            Bend(armL, forearmL, handL, transform.TransformPoint(handAtL), facing * new Vector3(-0.8f, -0.7f, -0.5f));
            Bend(armR, forearmR, handR, transform.TransformPoint(handAtR), facing * new Vector3(0.8f, -0.7f, -0.5f));
        }

        private float Walking() => slamAt >= 0f ? 0f : 1f;

        // 두 마디를 target에 닿게 굽힌다. 팔꿈치와 무릎은 pole 쪽으로 나온다.
        private static void Bend(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, end.position);
            Vector3 to = target - upper.position, way = to.normalized;
            float c = Mathf.Clamp(to.magnitude, 0.08f, a + b - 0.002f), cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            Vector3 middle = upper.position + way * (a * cos) + Vector3.ProjectOnPlane(pole, way).normalized * (a * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, middle - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, upper.position + way * c - lower.position) * lower.rotation;
        }
    }
}
