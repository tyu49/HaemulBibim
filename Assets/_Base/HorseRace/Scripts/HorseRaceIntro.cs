using System;
using System.Collections;
using System.Collections.Generic;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace HorseRace
{
    /// <summary>
    /// 입장 컷신. 검은 화면에 뚫린 조각으로만 경마장을 여러 각도로 짧게 보여 주다가,
    /// 정면으로 돌아오며 화면이 전부 열리고 "베팅하세요!"가 꽂힌다.
    /// </summary>
    public sealed class HorseRaceIntro : MonoBehaviour
    {
        private const int Columns = 16;
        private const int Rows = 9;

        [Serializable]
        private struct Shot
        {
            public string name;
            [Tooltip("켜면 첫 번째 자리를 기준으로 한 위치다. 인원이 달라도 캐릭터가 화면에 잡힌다.")]
            public bool fromFirstSeat;
            [Tooltip("관람석 기준 카메라 위치와 바라보는 곳")]
            public Vector3 position;
            public Vector3 lookAt;
            [Tooltip("보여 주는 동안 카메라가 움직이는 거리")]
            public Vector3 drift;
            public float roll;
            [Range(10f, 90f)] public float fieldOfView;
            public float duration;
            [Tooltip("차례로 열리는 조각. 화면을 가로 16, 세로 9칸으로 나눈 왼쪽 아래 칸과 크기")]
            public RectInt[] windows;
        }

        [SerializeField] private Shot[] shots;
        [SerializeField] private RectTransform tileRoot;
        [SerializeField] private RectTransform title;
        [SerializeField] private CanvasGroup titleGroup;

        [Header("시간(초)")]
        [SerializeField] private float blackHold = 0.45f;
        [SerializeField] private float windowStagger = 0.09f;
        [SerializeField] private float blackBetween = 0.07f;
        [SerializeField] private float returnDuration = 0.75f;
        [SerializeField] private float titleHold = 0.85f;

        [Header("정면으로 돌아오기 직전의 카메라 (관람석 기준)")]
        [SerializeField] private Vector3 returnPosition = new(9f, 6.5f, -4f);
        [SerializeField] private Vector3 returnLookAt = new(0f, 3f, 2f);

        [Header("효과음")]
        [SerializeField] private GameEventChannelSO soundChannel;
        [SerializeField] private SoundClipSO hitSound;
        [SerializeField] private SoundClipSO riseSound;
        [SerializeField] private SoundClipSO titleSound;

        private Image[] tiles;

        public IEnumerator Play(Camera view, Transform arena, Transform firstSeat)
        {
            if (tiles == null) BuildTiles();
            gameObject.SetActive(true);
            titleGroup.alpha = 0f;
            foreach (Image tile in tiles) tile.transform.localScale = Vector3.one;
            Cover();

            Transform rig = view.transform;
            var front = new Pose(rig.position, rig.rotation);
            float frontFieldOfView = view.fieldOfView;

            Play(riseSound);
            yield return new WaitForSeconds(blackHold);

            foreach (Shot shot in shots)
            {
                Vector3 origin = shot.fromFirstSeat ? firstSeat.position : arena.position;
                Vector3 target = origin + shot.lookAt;
                view.fieldOfView = shot.fieldOfView;

                int opened = 0;
                for (float time = 0f; time < shot.duration; time += Time.deltaTime)
                {
                    rig.position = origin + shot.position + shot.drift * (time / shot.duration);
                    rig.rotation = Quaternion.LookRotation(target - rig.position) * Quaternion.Euler(0f, 0f, shot.roll);
                    while (opened < shot.windows.Length && time >= opened * windowStagger)
                    {
                        if (opened == 0) Play(hitSound);
                        Open(shot.windows[opened++]);
                    }
                    yield return null;
                }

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

            Play(titleSound);
            titleGroup.alpha = 1f;
            yield return Tween.Scale(title, 3.2f, 1f, 0.16f, Ease.InQuad).ToYieldInstruction();
            Tween.PunchScale(title, new Vector3(0.18f, -0.18f, 0f), 0.35f, 9f);
            Tween.ShakeLocalPosition(rig, new Vector3(0.22f, 0.22f, 0f), 0.35f, 22f);
            yield return new WaitForSeconds(titleHold);

            // 글자가 빠지는 동안 바로 답을 적을 수 있게 기다리지 않고 끝낸다.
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
                // 조각 사이로 화면이 비치는 실금을 막는다.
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
                if (cell.x >= 0 && cell.x < Columns && cell.y >= 0 && cell.y < Rows) tiles[cell.y * Columns + cell.x].enabled = false;
        }

        private void OpenFromCenter()
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                var offset = new Vector2(i % Columns - (Columns - 1) * 0.5f, i / Columns - (Rows - 1) * 0.5f);
                Tween.Scale(tiles[i].transform, 0f, 0.22f, Ease.InQuad, startDelay: offset.magnitude * 0.03f);
            }
        }

        private void Play(SoundClipSO sound)
        {
            if (soundChannel != null && sound != null) soundChannel.RaiseEvent(new PlaySoundEvent(sound));
        }
    }
}
