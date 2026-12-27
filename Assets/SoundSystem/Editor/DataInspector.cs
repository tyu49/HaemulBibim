using System;
using UnityEditor;
using UnityEngine;

namespace SoundSystem.Editor
{
    [CustomEditor(typeof(SoundData))]
    internal sealed class DataInspector : ModuleInspector
    {
        readonly PreviewTransport player = new PreviewTransport();
        AudioClip selected;
        int index;
        float[] peaks;
        double nextUpdate;
        bool draggedPlaying;
        string lastPath;
        Hash128 lastHash;
        string[] labels;
        static readonly Color Original = new Color(.29f, .79f, .96f);
        static readonly Color Processed = new Color(.40f, .88f, .63f);

        void OnEnable()
        {
            EditorApplication.update += UpdatePosition;
            EditorApplication.playModeStateChanged += ChangeMode;
            AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
        }

        void StopPreview() => player.Stop(true);
        void ChangeMode(PlayModeStateChange state) => StopPreview();
        void OnDisable()
        {
            EditorApplication.update -= UpdatePosition;
            EditorApplication.playModeStateChanged -= ChangeMode;
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
            StopPreview();
        }

        void UpdatePosition()
        {
            if ((!player.Active && !player.Loading) || EditorApplication.timeSinceStartup < nextUpdate) return;
            nextUpdate = EditorApplication.timeSinceStartup + 1d / 30;
            player.Tick();
            Repaint();
        }

        protected override void DrawPreview(SoundData data)
        {
            var clips = data.clips;
            if (clips == null || clips.Length == 0)
            {
                if (selected || player.Active || player.Loading) Select(null);
                return;
            }
            if (index >= clips.Length || !clips[index])
            {
                index = Array.FindIndex(clips, c => c);
                if (index < 0) { index = 0; Select(null); return; }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (clips.Length > 1)
                {
                    if (labels == null || labels.Length != clips.Length) labels = new string[clips.Length];
                    for (int i = 0; i < clips.Length; i++)
                        labels[i] = $"{i + 1}   " + (clips[i] ? clips[i].name : "(empty)");
                    index = EditorGUILayout.Popup(index, labels);
                }
                else EditorGUILayout.LabelField(clips[index].name, EditorStyles.boldLabel);
                if (selected != clips[index] || (Event.current.type == EventType.Layout &&
                    !string.IsNullOrEmpty(lastPath) && AssetDatabase.GetAssetDependencyHash(lastPath) != lastHash))
                    Select(clips[index]);
                if (!selected) return;

                var area = GUILayoutUtility.GetRect(1, 90, GUILayout.ExpandWidth(true));
                DrawWave(area);
                using (new EditorGUILayout.HorizontalScope())
                {
                    float rate = selected.frequency * (player.Active ? player.Pitch : 1f);
                    GUILayout.Label(Clock(player.Position / rate) + " / " + Clock(selected.samples / rate), EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(player.Status, EditorStyles.miniBoldLabel);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    PlayButton("Original", false, data, Original);
                    PlayButton("Sound Data", true, data, Processed);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!player.Active))
                        if (GUILayout.Button(player.Paused ? "Resume" : "Pause")) player.TogglePause();
                    if (GUILayout.Button("Stop")) player.Stop();
                }
                if (player.Processed && (player.Active || player.Loading))
                    EditorGUILayout.LabelField($"Volume {player.Volume:0.###}    Pitch {player.Pitch:0.###}x", EditorStyles.miniLabel);
                if (!string.IsNullOrEmpty(player.Error)) EditorGUILayout.HelpBox(player.Error, MessageType.Warning);
                if (data.output || data.Get<SpatialAudio>() != null || data.Get<Restrictions>() != null)
                    EditorGUILayout.HelpBox("Clip preview only. Test mixer, spatial audio and playback limits in Play Mode.", MessageType.Info);
            }
        }

        void Select(AudioClip clip)
        {
            StopPreview();
            selected = clip;
            lastPath = clip ? AssetDatabase.GetAssetPath(clip) : null;
            if (!string.IsNullOrEmpty(lastPath)) lastHash = AssetDatabase.GetAssetDependencyHash(lastPath);
            peaks = clip ? player.Peaks(clip) : null;
        }

        void PlayButton(string label, bool processed, SoundData data, Color tint)
        {
            bool current = player.Active && processed == player.Processed;
            var old = GUI.backgroundColor;
            if (current) GUI.backgroundColor = tint;
            bool play = GUILayout.Button(new GUIContent(label, "Play from the cursor. Click the active mode to restart with current settings."), GUILayout.Height(24));
            GUI.backgroundColor = old;
            if (!play) return;
            if (current) StopPreview();
            player.Play(selected, data, processed);
        }

        static string Clock(float value) => $"{(int)value / 60:00}:{value % 60:00.00}";

        void DrawWave(Rect r)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive, r);
            var e = Event.current;
            EditorGUIUtility.AddCursorRect(r, MouseCursor.SlideArrow);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when e.button == 0 && r.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    draggedPlaying = player.Active && !player.Paused;
                    if (draggedPlaying) player.TogglePause();
                    goto case EventType.MouseDrag;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) break;
                    float ratio = Mathf.InverseLerp(r.x, r.xMax, e.mousePosition.x);
                    player.Seek(Mathf.RoundToInt(ratio * (selected.samples - 1)));
                    Repaint();
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    if (draggedPlaying && player.Paused) player.TogglePause();
                    e.Use();
                    break;
                case EventType.Repaint:
                    Paint(r);
                    break;
            }
        }

        void Paint(Rect r)
        {
            Color tint = player.Active && player.Processed ? Processed : Original;
            float x = r.x + r.width * player.Position / Mathf.Max(1, selected.samples - 1);
            EditorGUI.DrawRect(r, new Color(.065f, .085f, .11f));
            EditorGUI.DrawRect(new Rect(r.x, r.y, x - r.x, r.height), new Color(tint.r, tint.g, tint.b, .12f));
            int width = Mathf.Max(1, (int)r.width);
            int stride = selected.channels * 2;
            int points = (peaks?.Length ?? 0) / stride;
            float mid = r.center.y - 2;
            float height = r.height * .42f;
            EditorGUI.DrawRect(new Rect(r.x, mid, r.width, 1), new Color(.3f, .35f, .4f));
            if (points == 0) GUI.Label(r, "Waveform unavailable • click to seek", EditorStyles.centeredGreyMiniLabel);
            else
            {
                for (int i = 0; i < width; i++)
                {
                    int start = i * points / width;
                    int end = Mathf.Max(start + 1, (i + 1) * points / width);
                    float low = 0, high = 0;
                    for (int j = start * stride; j < end * stride; j++)
                    {
                        low = Mathf.Min(low, peaks[j]);
                        high = Mathf.Max(high, peaks[j]);
                    }
                    float top = mid - Mathf.Clamp01(high) * height;
                    float bottom = mid + Mathf.Clamp01(-low) * height;
                    var color = tint;
                    if (r.x + i > x) color.a = .55f;
                    EditorGUI.DrawRect(new Rect(r.x + i, top, 1, Mathf.Max(1, bottom - top)), color);
                }
            }
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 4, x - r.x, 4), tint);
            EditorGUI.DrawRect(new Rect(Mathf.Min(x, r.xMax - 1), r.y, 1, r.height), Color.white);
            EditorGUI.DrawRect(new Rect(Mathf.Clamp(x - 3, r.x, r.xMax - 6), r.yMax - 7, 6, 7), Color.white);
        }
    }
}
