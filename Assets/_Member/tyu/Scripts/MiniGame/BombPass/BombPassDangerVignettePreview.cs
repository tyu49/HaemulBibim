using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    [ExecuteAlways]
    [RequireComponent(typeof(BombPassDangerVignette))]
    public sealed class BombPassDangerVignettePreview : MonoBehaviour
    {
        [SerializeField] private BombPassDangerVignette targetVignette;

        [Header("Edit Mode 실시간 미리보기")]
        [SerializeField] private bool previewInEditMode;
        [SerializeField, Range(0f, 5f)] private float previewRemainingSeconds = 2.5f;
        [SerializeField] private bool animatePulseInEditMode;

        private bool wasPreviewActive;

        private void Reset()
        {
            targetVignette = GetComponent<BombPassDangerVignette>();
        }

        private void OnEnable()
        {
            if (targetVignette == null)
                targetVignette = GetComponent<BombPassDangerVignette>();

            if (targetVignette != null)
                targetVignette.SettingsChanged += HandleTargetSettingsChanged;

            if (!Application.isPlaying)
                SyncEditModePreview();
        }

        private void OnDisable()
        {
            if (targetVignette != null)
                targetVignette.SettingsChanged -= HandleTargetSettingsChanged;

            if (!Application.isPlaying && wasPreviewActive && targetVignette != null)
            {
                targetVignette.ClearPreview();
                wasPreviewActive = false;
            }
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                wasPreviewActive = false;
                return;
            }

            SyncEditModePreview();
        }

        private void HandleTargetSettingsChanged()
        {
            if (!previewInEditMode || Application.isPlaying)
                return;

#if UNITY_EDITOR
            EditorApplication.delayCall += DelayedSync;
#endif
        }

        private void OnValidate()
        {
            if (targetVignette == null)
                targetVignette = GetComponent<BombPassDangerVignette>();

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorApplication.delayCall += DelayedSync;
            }
#endif
        }

#if UNITY_EDITOR
        private void DelayedSync()
        {
            if (this == null || Application.isPlaying)
                return;

            SyncEditModePreview();
            EditorApplication.QueuePlayerLoopUpdate();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
#endif

        private void SyncEditModePreview()
        {
            if (targetVignette == null)
                return;

            if (previewInEditMode)
            {
                float maxTime = Mathf.Max(0.1f, targetVignette.WarningThresholdSeconds);
                float clamped = Mathf.Clamp(previewRemainingSeconds, 0f, maxTime);
                float time = 0f;
#if UNITY_EDITOR
                time = (float)EditorApplication.timeSinceStartup;
#endif
                targetVignette.ApplyPreview(clamped, animatePulseInEditMode, time);
                wasPreviewActive = true;
            }
            else if (wasPreviewActive)
            {
                targetVignette.ClearPreview();
                wasPreviewActive = false;
            }
        }
    }
}
