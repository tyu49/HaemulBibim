using UnityEngine;

namespace HaemulBibim.Hospital
{
    /// <summary>
    /// 머리가 수술등인 의사. 위치와 기분만 받아 걸음, 팔, 머리의 빛, 소리를 만든다.
    /// 인형처럼 뚝뚝 끊겨 움직이도록 자세는 1초에 12번만 바꾼다.
    /// </summary>
    public sealed class HospitalMonster : MonoBehaviour
    {
        private const float PosesPerSecond = 12f, StrideLength = 0.95f, HipHeight = 1.12f;
        private static readonly Color Calm = new(0.78f, 1f, 0.86f), Angry = new(1f, 0.16f, 0.1f);

        [SerializeField] private Transform hips, chest, neck, head, armL, armR, forearmL, forearmR, handL, handR, thighL, thighR, shinL, shinR;
        [SerializeField] private Renderer bulbs, beam;
        [SerializeField] private Light lamp, glow;
        [SerializeField] private AudioSource breath, steps;
        [SerializeField] private AudioLowPassFilter breathMuffle, stepMuffle;
        [SerializeField] private AudioClip[] stepSounds;
        [Tooltip("괴물이 된 사람에게는 보이지 않아야 하는 것. 팔만 남는다.")]
        [SerializeField] private Renderer[] hiddenFromSelf;

        private Material bulbMaterial, beamMaterial;
        private float phase, nextPose, lampPower, glowPower, beamPower, turn, stoop, rage, stretch, power = 1f, dim = 1f;
        private int stride;
        private bool isAngry, isFirstPerson, isReaching;
        private Vector3 last;
        private Color color = Calm;
        private bool isPlaced;

        public Vector3 HeadPosition => head.position;
        public bool IsAngry => isAngry;

        private void Awake()
        {
            lampPower = lamp.intensity;
            glowPower = glow.intensity;
            bulbMaterial = bulbs.material;
            beamMaterial = beam.material;
            beamPower = beamMaterial.GetColor("_BaseColor").a;
        }

        private void OnDestroy()
        {
            Destroy(bulbMaterial);
            Destroy(beamMaterial);
        }

        /// <summary>0이면 전구가 모두 꺼진다.</summary>
        public void SetPower(float value) => power = value;

        public void SetSounds(bool on)
        {
            if (!on) breath.Stop();
            else if (!breath.isPlaying) breath.Play();
        }

        /// <summary>괴물이 된 사람의 화면. 머리와 몸은 숨기고 앞으로 든 두 팔만 보인다.</summary>
        public void SetFirstPerson(bool on)
        {
            isFirstPerson = on;
            foreach (Renderer part in hiddenFromSelf) part.enabled = !on;
            lamp.shadowNearPlane = on ? 0.9f : 0.3f;
            breath.volume *= on ? 0.35f : 1f;
        }

        /// <summary>괴물이 된 사람의 화면에서는 등이 떨리는 머리 대신 눈을 따라간다.</summary>
        public void AimLamp(Transform eye, float strength)
        {
            lamp.transform.SetPositionAndRotation(eye.TransformPoint(0f, 0.16f, 0.1f), eye.rotation);
            dim = strength;
        }

        /// <param name="isReaching">덮치거나 붙잡은 순간</param>
        /// <param name="isNearDoor">문을 지나느라 몸을 숙인다.</param>
        /// <param name="isMuffled">듣는 사람과의 사이에 벽이 있다.</param>
        public void Show(Vector2 position, float yaw, bool angry, bool reaching, bool isNearDoor, bool isMuffled)
        {
            isAngry = angry || reaching;
            isReaching = reaching;
            var place = new Vector3(position.x, 0f, position.y);
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            if (isPlaced) phase += Mathf.Min(Vector3.Distance(place, last), 0.5f) / StrideLength;
            last = place;
            isPlaced = true;
            stoop = Mathf.MoveTowards(stoop, isNearDoor ? 1f : 0f, Time.deltaTime * 4f);
            float cutoff = isMuffled ? 900f : 22000f;
            breathMuffle.cutoffFrequency = Mathf.Lerp(breathMuffle.cutoffFrequency, cutoff, Time.deltaTime * 6f);
            stepMuffle.cutoffFrequency = breathMuffle.cutoffFrequency;
            if ((int)phase == stride) return;
            stride = (int)phase;
            steps.pitch = Random.Range(0.92f, 1.06f);
            steps.PlayOneShot(stepSounds[stride % stepSounds.Length]);
        }

        /// <summary>붙잡는 순간의 자세로 바로 바꾼다.</summary>
        public void Lunge()
        {
            isAngry = isReaching = true;
            rage = 1f;
            color = Angry;
            nextPose = 0f;
        }

        private void LateUpdate()
        {
            rage = Mathf.MoveTowards(rage, isAngry ? 1f : 0f, Time.deltaTime * (isAngry ? 5f : 1.2f));
            color = Color.Lerp(color, isAngry ? Angry : Calm, Time.deltaTime * 8f);
            // 화가 나면 전구가 불안하게 떨리고, 평소에는 가끔 깜박인다.
            float flicker = isAngry ? 0.75f + 0.45f * Mathf.PerlinNoise(Time.time * 17f, 0f) : Mathf.PerlinNoise(Time.time * 2.3f, 4f) > 0.74f ? 0.25f : 1f;
            float level = flicker * power;
            lamp.color = glow.color = color;
            lamp.intensity = lampPower * level * dim * (1f + rage * 0.6f);
            glow.intensity = glowPower * level * (isReaching ? 3f : 1f);
            bulbMaterial.SetColor("_BaseColor", color * (0.03f + 2.6f * level));
            Color haze = color;
            haze.a = beamPower * level * (1f + rage * 0.6f);
            beamMaterial.SetColor("_BaseColor", haze);

            if (Time.time < nextPose) return;
            nextPose = Time.time + 1f / PosesPerSecond;
            Pose();
        }

        private void Pose()
        {
            float swing = phase * Mathf.PI, a = Mathf.Sin(swing), b = Mathf.Cos(swing), shake = Random.Range(-1f, 1f);
            float bend = Mathf.Lerp(13f, 27f, rage) + stoop * 34f;
            hips.localPosition = new Vector3(a * 0.025f, HipHeight - 0.05f - Mathf.Abs(b) * 0.045f - stoop * 0.10f, 0f);
            hips.localRotation = Quaternion.Euler(0f, a * 7f, a * 2.5f);
            chest.localRotation = Quaternion.Euler(bend, -a * 9f, -a * 4f + shake * rage * 2f);
            turn = Mathf.Lerp(turn, rage > 0.5f ? 0f : Mathf.Sin(Time.time * 0.9f) * 24f, 0.3f);
            neck.localRotation = Quaternion.Euler(-bend * 0.35f + 6f, turn * 0.4f, 0f);
            // 몸을 숙여도 얼굴은 앞을 본다. 고개가 옆으로 꺾여 있다.
            float tilt = Mathf.Lerp(14f, 0f, rage) * Mathf.Sin(Time.time * 0.55f) + shake * Mathf.Lerp(1f, 7f, rage);
            head.localRotation = Quaternion.Euler(-bend * 0.65f + 5f + Random.Range(-3f, 3f) * rage, turn * 0.6f, tilt);

            float legs = Mathf.Lerp(22f, 34f, rage);
            thighL.localRotation = Quaternion.Euler(-a * legs - 6f, 0f, -2f);
            thighR.localRotation = Quaternion.Euler(a * legs - 6f, 0f, 2f);
            shinL.localRotation = Quaternion.Euler(8f + Mathf.Max(0f, b) * legs * 1.4f, 0f, 0f);
            shinR.localRotation = Quaternion.Euler(8f + Mathf.Max(0f, -b) * legs * 1.4f, 0f, 0f);

            // 평소에는 팔을 늘어뜨리고, 쫓을 때는 앞으로 뻗는다.
            float sway = Mathf.Sin(Time.time * 1.3f) * 4f, reach = Mathf.Lerp(-bend + 4f, -112f, rage);
            if (isFirstPerson)
            {
                // 눈앞에 자기 손이 늘 걸쳐 있고, 덮칠 때 쭉 뻗는다.
                stretch = Mathf.MoveTowards(stretch, isReaching ? 1f : 0f, isReaching ? 0.5f : 0.12f);
                reach = -bend + Mathf.Lerp(-58f, -88f, stretch);
            }
            armL.localRotation = Quaternion.Euler(reach + a * Mathf.Lerp(16f, 9f, rage) + sway, 0f, Mathf.Lerp(-9f, -4f, rage));
            armR.localRotation = Quaternion.Euler(reach - a * Mathf.Lerp(16f, 9f, rage) - sway, 0f, Mathf.Lerp(9f, 4f, rage));
            forearmL.localRotation = Quaternion.Euler(Mathf.Lerp(-16f, -14f - a * 16f, rage), 0f, 0f);
            forearmR.localRotation = Quaternion.Euler(Mathf.Lerp(-22f, -14f + a * 16f, rage), 0f, 0f);
            handL.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -34f, rage) + shake * 5f, 90f, 0f);
            handR.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -34f, rage) - shake * 5f, -90f, 0f);
        }
    }
}
