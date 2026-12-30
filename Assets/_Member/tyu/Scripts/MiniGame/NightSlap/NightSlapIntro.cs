using System;
using System.Collections;
using System.Collections.Generic;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    public sealed class NightSlapIntro : MonoBehaviour
    {
        private const int Columns = 16;
        private const int Rows = 9;

        [Serializable]
        private struct Shot
        {
            public string name;
            public bool fromFirstSeat;
            public Vector3 position;
            public Vector3 lookAt;
            public Vector3 drift;
            public float roll;
            [Range(10f, 90f)] public float fieldOfView;
            public float duration;
            public RectInt[] windows;
        }

        [SerializeField] private Shot[] shots;
        [SerializeField] private RectTransform tileRoot;
        [SerializeField] private RectTransform title;
        [SerializeField] private CanvasGroup titleGroup;
        [SerializeField] private NightSlapSplitFaceIntro splitFaceIntro;

        [Header("시간(초)")]
        [SerializeField] private float blackHold = 0.45f;
        [SerializeField] private float windowStagger = 0.09f;
        [SerializeField] private float blackBetween = 0.07f;
        [SerializeField] private float returnDuration = 0.75f;
        [SerializeField] private float titleHold = 0.85f;

        [Header("정면 복귀 시작 카메라")]
        [SerializeField] private Vector3 returnPosition = new Vector3(5.2f, 5.2f, -5.6f);
        [SerializeField] private Vector3 returnLookAt = new Vector3(0f, 0.6f, 0f);

        [Header("효과음")]
        [SerializeField] private GameEventChannelSO soundChannel;
        [SerializeField] private SoundClipSO hitSound;
        [SerializeField] private SoundClipSO riseSound;
        [SerializeField] private SoundClipSO titleSound;

        private Image[] tiles;

        public IEnumerator Play(Camera view, Transform arena, Transform firstSeat, IReadOnlyList<NightSlapParticipant> participants)
        {
            if (tiles == null) BuildTiles();
            gameObject.SetActive(true);
            titleGroup.alpha = 0f;
            foreach (Image tile in tiles) tile.transform.localScale = Vector3.one;
            Cover();

            Transform rig = view.transform;
            var front = new Pose(rig.position, rig.rotation);
            float frontFieldOfView = view.fieldOfView;

            PlaySound(riseSound);
            yield return new WaitForSeconds(blackHold);

            foreach (Shot shot in shots)
            {
                bool useLocalBasis = shot.fromFirstSeat && firstSeat != null;
                Vector3 origin = useLocalBasis ? firstSeat.position : arena.position;
                Quaternion basis = Quaternion.identity;
                if (useLocalBasis)
                {
                    NightSlapParticipant lp = firstSeat.GetComponent<NightSlapParticipant>();
                    Vector3 fwd = lp != null ? lp.FacingDirection : firstSeat.forward;
                    fwd.y = 0f;
                    basis = fwd.sqrMagnitude > 0.001f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
                }

                Vector3 target = origin + basis * shot.lookAt;
                Vector3 startPos = origin + basis * shot.position;
                Vector3 worldDrift = basis * shot.drift;
                view.fieldOfView = shot.fieldOfView;

                int opened = 0;
                for (float time = 0f; time < shot.duration; time += Time.deltaTime)
                {
                    Vector3 camPos = startPos + worldDrift * (time / shot.duration);
                    camPos.x = Mathf.Clamp(camPos.x, -3.75f, 3.75f);
                    camPos.z = Mathf.Clamp(camPos.z, -3.75f, 3.75f);
                    camPos.y = Mathf.Max(0.25f, camPos.y);
                    rig.position = camPos;
                    rig.rotation = Quaternion.LookRotation(target - rig.position) * Quaternion.Euler(0f, 0f, shot.roll);
                    while (opened < shot.windows.Length && time >= opened * windowStagger)
                    {
                        if (opened == 0) PlaySound(hitSound);
                        Open(shot.windows[opened++]);
                    }
                    yield return null;
                }

                Cover();
                yield return new WaitForSeconds(blackBetween);
            }

            // 네모난 격자 타일이 작아지며 화면이 열리기 직전에 인원별 얼굴 등분 컷신 재생
            if (splitFaceIntro != null && participants != null && participants.Count >= 2)
            {
                tileRoot.gameObject.SetActive(false);
                yield return splitFaceIntro.Play(view, participants);
                tileRoot.gameObject.SetActive(true);
                Cover();
                yield return new WaitForSeconds(blackBetween);
            }

            Vector3 startPosition = arena.position + returnPosition;
            Quaternion startRotation = Quaternion.LookRotation(arena.position + returnLookAt - startPosition);
            OpenFromCenter();
            for (float time = 0f; time < returnDuration; time += Time.deltaTime)
            {
                float amount = 1f - Mathf.Pow(1f - time / returnDuration, 4f);
                rig.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, front.position, amount),
                    Quaternion.Slerp(startRotation, front.rotation, amount));
                view.fieldOfView = Mathf.Lerp(75f, frontFieldOfView, amount);
                yield return null;
            }
            rig.SetPositionAndRotation(front.position, front.rotation);
            view.fieldOfView = frontFieldOfView;

            PlaySound(titleSound);
            titleGroup.alpha = 1f;
            yield return Tween.Scale(title, 3.2f, 1f, 0.16f, Ease.InQuad).ToYieldInstruction();
            Tween.PunchScale(title, new Vector3(0.18f, -0.18f, 0f), 0.35f, 9f);
            Tween.ShakeLocalPosition(rig, new Vector3(0.22f, 0.22f, 0f), 0.35f, 22f);
            yield return new WaitForSeconds(titleHold);

            Sequence.Create()
                .Group(Tween.Alpha(titleGroup, 0f, 0.3f))
                .Group(Tween.Scale(title, 1.25f, 0.3f, Ease.InQuad))
                .ChainCallback(this, intro => intro.gameObject.SetActive(false));
        }

        private void BuildTiles()
        {
            tiles = new Image[Columns * Rows];
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = new GameObject("Tile", typeof(RectTransform), typeof(Image));
                tile.transform.SetParent(tileRoot, false);
                var rect = (RectTransform)tile.transform;
                int column = i % Columns, row = i / Columns;
                rect.anchorMin = new Vector2((float)column / Columns, (float)row / Rows);
                rect.anchorMax = new Vector2((column + 1f) / Columns, (row + 1f) / Rows);
                rect.offsetMin = -Vector2.one;
                rect.offsetMax = Vector2.one;
                tiles[i] = tile.GetComponent<Image>();
                tiles[i].color = Color.black;
            }
        }

        private void Cover()
        {
            foreach (Image tile in tiles) tile.enabled = true;
        }

        private void Open(RectInt window)
        {
            foreach (Vector2Int cell in window.allPositionsWithin)
                if (cell.x >= 0 && cell.x < Columns && cell.y >= 0 && cell.y < Rows)
                    tiles[cell.y * Columns + cell.x].enabled = false;
        }

        private void OpenFromCenter()
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                var offset = new Vector2(i % Columns - (Columns - 1) * 0.5f, i / Columns - (Rows - 1) * 0.5f);
                Tween.Scale(tiles[i].transform, 0f, 0.22f, Ease.InQuad, startDelay: offset.magnitude * 0.03f);
            }
        }

        private void PlaySound(SoundClipSO sound)
        {
            if (soundChannel != null && sound != null)
                soundChannel.RaiseEvent(new PlaySoundEvent(sound));
        }
    }
}
