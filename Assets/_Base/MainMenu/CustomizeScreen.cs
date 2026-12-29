using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Menu
{
    /// <summary>
    /// 몸 색, 눈 색, 머리 악세서리, 옷을 고르고 캐릭터를 돌려 보는 화면. 고르는 즉시 저장한다.
    /// 화면을 닫아도 캐릭터가 제자리로 돌아와야 해서 패널이 아니라 캔버스에 붙인다.
    /// </summary>
    public sealed class CustomizeScreen : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform colorPanel;
        [SerializeField] private RectTransform accessoryPanel;

        [Header("버튼 견본 (각 목록의 자식, 꺼 둔다)")]
        [SerializeField] private CustomizeChoice bodyTemplate;
        [SerializeField] private CustomizeChoice eyesTemplate;
        [SerializeField] private CustomizeChoice accessoryTemplate;
        [SerializeField] private CustomizeChoice outfitTemplate;

        [Header("캐릭터")]
        [SerializeField] private MenuDancer character;
        [SerializeField] private MenuCameraSway menuCamera;
        [Tooltip("캐릭터가 화면 가운데로 오도록 카메라가 도는 각도")]
        [SerializeField] private float cameraYaw = 15.7f;
        [Tooltip("그때 캐릭터가 카메라를 보는 각도")]
        [SerializeField] private float facingYaw = 5.7f;
        [SerializeField] private float panelSlide = 620f;

        [Header("골랐을 때 연출")]
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private int burstCount = 22;
        [Tooltip("악세서리가 이 높이에서 떨어져 머리에 얹힌다")]
        [SerializeField] private float dropHeight = 0.55f;
        [SerializeField] private float dropTime = 0.42f;
        [Tooltip("옷이 부풀었다가 몸에 붙는 시간")]
        [SerializeField] private float puffTime = 0.55f;

        private readonly List<CustomizeChoice> bodies = new();
        private readonly List<CustomizeChoice> eyes = new();
        private readonly List<CustomizeChoice> accessories = new();
        private readonly List<CustomizeChoice> outfits = new();
        private BoardPlayerMotion avatar;
        private PlayerLook look;
        private Vector2 colorHome, accessoryHome;
        private Transform dropping;
        private float dropAge = 99f;
        private SkinnedMeshRenderer puffing;
        private float puffAge = 99f;
        private float openAge, yaw, yawTarget, yawSpeed;

        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            avatar = character.GetComponent<BoardPlayerMotion>();
            colorHome = colorPanel.anchoredPosition;
            accessoryHome = accessoryPanel.anchoredPosition;

            PlayerLookCatalog catalog = PlayerLookCatalog.Instance;
            for (int i = 0; i < catalog.Bodies.Length; i++)
                AddChoice(bodies, bodyTemplate, i, index => { look.Body = index; Burst(catalog.Bodies[index]); }).picture.color = catalog.Bodies[i];
            for (int i = 0; i < catalog.Eyes.Length; i++)
                AddChoice(eyes, eyesTemplate, i, index => { look.Eyes = index; Burst(catalog.Eyes[index]); }).picture.color = catalog.Eyes[i];
            for (int i = 0; i < catalog.Accessories.Length; i++)
            {
                CustomizeChoice choice = AddChoice(accessories, accessoryTemplate, i, index =>
                {
                    look.Accessory = index;
                    if (index == 0) look.Outfit = 0; // 없음은 옷까지 모두 벗는다.
                });
                choice.label.text = catalog.Accessories[i].label;
                choice.picture.sprite = catalog.Accessories[i].icon;
                choice.picture.enabled = catalog.Accessories[i].icon != null;
            }

            // 옷은 머리 악세서리와 따로 입고 벗는다. 0번(없음)은 버튼을 만들지 않는다.
            for (int i = 1; i < catalog.Outfits.Length; i++)
            {
                CustomizeChoice choice = AddChoice(outfits, outfitTemplate, i, index =>
                {
                    look.Outfit = look.Outfit == index ? (byte)0 : index;
                    Burst(Color.white);
                });
                choice.label.text = catalog.Outfits[i].label;
                choice.picture.sprite = catalog.Outfits[i].icon;
            }

            panel.SetActive(false);
        }

        private void Start()
        {
            look = PlayerLook.LoadMine();
            ShowLook();
        }

        private CustomizeChoice AddChoice(List<CustomizeChoice> list, CustomizeChoice template, int index, Action<byte> pick)
        {
            CustomizeChoice choice = Instantiate(template, template.transform.parent);
            choice.name = $"{template.name}_{index}";
            choice.gameObject.SetActive(true);
            choice.button.onClick.AddListener(() =>
            {
                pick((byte)index);
                look.SaveMine();
                ShowLook();
                character.Touch(true);
            });
            list.Add(choice);
            return choice;
        }

        private void ShowLook()
        {
            PlayerLookView view = PlayerLookView.Apply(avatar, look);
            Transform worn = view.Accessory;
            if (IsOpen && worn != dropping) dropAge = 0f;
            dropping = worn;
            Drop();
            if (IsOpen && view.Outfit != puffing) puffAge = 0f;
            puffing = view.Outfit;
            Puff();
            Mark(bodies, look.Body);
            Mark(eyes, look.Eyes);
            bool onlyOutfit = look.Accessory == 0 && look.Outfit != 0;
            Mark(accessories, onlyOutfit ? -1 : look.Accessory);
            Mark(outfits, look.Outfit - 1);
        }

        private static void Mark(List<CustomizeChoice> choices, int selected)
        {
            for (int i = 0; i < choices.Count; i++) choices[i].selectedMark.SetActive(i == selected);
        }

        public void Show(bool open)
        {
            if (open == IsOpen) return;
            panel.SetActive(open);
            openAge = 0f;
            menuCamera.Turn = open ? cameraYaw : 0f;
            character.SetWaiting(open);
            // 몇 바퀴를 돌려 두었든 가까운 쪽으로 돌아 정면을 본다.
            yaw = Mathf.DeltaAngle(0f, yaw);
            yawTarget = open ? facingYaw : 0f;
            SlidePanels();
        }

        /// <summary>캐릭터를 돌린다. 0도여도 만진 것으로 친다.</summary>
        public void Turn(float degrees)
        {
            yawTarget += degrees;
            character.Touch(false);
        }

        private void Update()
        {
            yaw = Mathf.SmoothDamp(yaw, yawTarget, ref yawSpeed, 0.08f, Mathf.Infinity, Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            character.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            dropAge += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Drop();
            puffAge += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Puff();
            if (!IsOpen) return;
            openAge += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            SlidePanels();
        }

        private void Burst(Color color)
        {
            ParticleSystem.MainModule main = burst.main;
            main.startColor = color;
            burst.Emit(burstCount);
        }

        /// <summary>떨어져서 한 번 작게 튀고 자리를 잡는다.</summary>
        private void Drop()
        {
            if (dropping == null) return;
            float t = Mathf.Clamp01(dropAge / dropTime);
            float height = t < 0.55f
                ? 1f - t * t / (0.55f * 0.55f)
                : 0.16f * Mathf.Sin((t - 0.55f) / 0.45f * Mathf.PI);
            dropping.localPosition = Vector3.up * (height * dropHeight);
        }

        /// <summary>옷이 크게 부풀었다가 두 번 출렁이며 몸에 붙는다. 0번 블렌드셰이프가 부푼 모양이다.</summary>
        private void Puff()
        {
            if (puffing == null) return;
            float t = Mathf.Clamp01(puffAge / puffTime);
            puffing.SetBlendShapeWeight(0, 100f * (1f - t) * (1f - t) * Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2.5f)));
        }

        private void SlidePanels()
        {
            // 살짝 지나쳤다가 돌아오는 ease-out-back
            float t = Mathf.Clamp01(openAge / 0.45f) - 1f;
            float away = -(2.2f * t * t * t + 1.2f * t * t) * panelSlide;
            colorPanel.anchoredPosition = colorHome - new Vector2(away, 0f);
            accessoryPanel.anchoredPosition = accessoryHome + new Vector2(away, 0f);
        }
    }
}
