using GGMLib.EventSystem;
using HaemulBibim.Board;
using HorseRace.Racing.CoreSystem;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HorseRace
{
    /// <summary>관람석 한 자리. 캐릭터와 이름표, 뒤집으면 답이 나오는 판을 다룬다.</summary>
    public sealed class HorseRaceSeat : MonoBehaviour
    {
        private const float FadeDuration = 0.15f;

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private TextMeshPro nameLabel;
        [Tooltip("Y축으로 반 바퀴 돌면 답이 적힌 면이 앞으로 온다.")]
        [SerializeField] private Transform board;
        [SerializeField] private TextMeshPro coverLabel;
        [SerializeField] private TextMeshPro answerLabel;
        [SerializeField] private Renderer frame;

        [Header("판 테두리 색")]
        [SerializeField] private Color writingColor = new(0.35f, 0.24f, 0.16f);
        [SerializeField] private Color submittedColor = new(1f, 0.76f, 0.16f);
        [SerializeField] private Color correctColor = new(0.25f, 0.8f, 0.35f);
        [SerializeField] private Color wrongColor = new(0.85f, 0.22f, 0.2f);

        [Header("받거나 잃은 돈")]
        [SerializeField] private Color gainColor = new(0.55f, 1f, 0.5f);
        [SerializeField] private Color lossColor = new(1f, 0.62f, 0.55f);

        [Header("효과음")]
        [SerializeField] private GameEventChannelSO soundChannel;
        [SerializeField] private SoundClipSO submitSound;
        [Tooltip("판이 도는 소리와 멈추는 소리가 한 클립에 들어 있다.")]
        [SerializeField] private SoundClipSO flipSound;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock frameColor;
        private Animator animator;

        public void Sit(HorseRacePlayer player)
        {
            gameObject.SetActive(true);
            animator = avatar.GetComponent<Animator>();
            PlayerLookView.Apply(avatar, player.Look);
            // 악세서리도 관람석 레이어로 맞춰야 경주 카메라에 찍히지 않는다.
            foreach (Transform part in avatar.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = gameObject.layer;
            nameLabel.text = player.Name;
            nameLabel.color = Color.white;
            coverLabel.text = "작성 중";
            answerLabel.text = string.Empty;
            board.localRotation = Quaternion.identity;
            SetFrame(writingColor);
        }

        public void ShowSubmitted()
        {
            coverLabel.text = "제출!";
            SetFrame(submittedColor);
            Tween.PunchScale(board, Vector3.one * 0.25f, 0.35f, 6f);
            Play(submitSound);
        }

        public void Reveal(HorseRaceBet bet, float delay)
        {
            answerLabel.text = bet == HorseRaceBet.None ? "기권" : HorseRaceBets.GetLabel(bet);
            Tween.LocalRotation(board, Quaternion.Euler(0f, 180f, 0f), 0.55f, Ease.OutBack, startDelay: delay);
            if (delay > 0f) Tween.Delay(this, delay, seat => seat.Play(seat.flipSound));
            else Play(flipSound);
        }

        public void ShowResult(bool isCorrect, int reward)
        {
            if (reward != 0)
            {
                nameLabel.text = $"{reward:+0;-0}만";
                nameLabel.color = isCorrect ? gainColor : lossColor;
                Tween.PunchScale(nameLabel.transform, Vector3.one * 0.5f, 0.45f, 6f);
            }
            board.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetFrame(isCorrect ? correctColor : wrongColor);
            animator.CrossFadeInFixedTime(isCorrect ? "VictoryRide" : "Collapse", FadeDuration);
        }

        private void Play(SoundClipSO sound)
        {
            if (soundChannel != null && sound != null) soundChannel.RaiseEvent(new PlaySoundEvent(sound));
        }

        private void SetFrame(Color color)
        {
            frameColor ??= new MaterialPropertyBlock();
            frameColor.SetColor(BaseColor, color);
            frame.SetPropertyBlock(frameColor);
        }
    }
}
