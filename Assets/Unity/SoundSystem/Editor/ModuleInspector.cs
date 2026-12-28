using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace SoundSystem.Editor
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class ClipPreview
    {
        static readonly Type Utility = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        static readonly MethodInfo PlayMethod = Utility?.GetMethod("PlayPreviewClip", new[] { typeof(AudioClip), typeof(int), typeof(bool) });
        static readonly MethodInfo StopMethod = Utility?.GetMethod("StopAllPreviewClips", Type.EmptyTypes);

        internal static void Stop() => StopMethod?.Invoke(null, null);
        internal static void Play(AudioClip clip)
        {
            if (!clip || PlayMethod == null) return;
            Stop();
            PlayMethod.Invoke(null, new object[] { clip, 0, false });
        }

        internal static void Controls(SoundData data)
        {
            if (!data) return;
            if (PlayMethod == null) { EditorGUILayout.HelpBox("Preview unavailable in this Editor.", MessageType.Info); return; }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Preview clip")) Play(data.clips?.FirstOrDefault(c => c));
                if (GUILayout.Button("Stop preview")) Stop();
            }
        }
    }

    [CustomEditor(typeof(AudioEmitter))]
    internal sealed class EmitterInspector : ModuleInspector { }

    internal abstract class ModuleInspector : UnityEditor.Editor
    {
        static SoundDatabase Database
        {
            get
            {
                var manager = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
                var config = manager && manager.config ? manager.config : Resources.Load<AudioConfig>("SoundSystem/AudioConfig");
                return config ? config.database : null;
            }
        }

        protected virtual void DrawPreview(SoundData data) { }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var emitter = target as AudioEmitter;
            if (emitter)
            {
                var reference = serializedObject.FindProperty("referenceType");
                EditorGUILayout.PropertyField(reference);
                if (reference.enumValueIndex == 0) EditorGUILayout.PropertyField(serializedObject.FindProperty("sound"));
                else DrawID();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("stopOnDisable"));
                if (Application.isPlaying)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Play")) emitter.Play();
                        if (GUILayout.Button("Pause")) emitter.Pause();
                        if (GUILayout.Button("Resume")) emitter.Resume();
                        if (GUILayout.Button("Stop")) emitter.Stop();
                    }
                }
                else ClipPreview.Controls(emitter.referenceType == ReferenceType.SoundData ? emitter.sound : Database?.Find(emitter.soundID));
            }
            else
            {
                var sound = (SoundData)target;
                DrawPreview(sound);
                DrawPropertiesExcluding(serializedObject, "m_Script", "modules");
                if (sound.clips == null || sound.clips.Length == 0 || sound.clips.Any(c => !c))
                    EditorGUILayout.HelpBox("Assign an AudioClip to each slot.", MessageType.Warning);
            }

            var list = serializedObject.FindProperty("modules");
            EditorGUILayout.Space();
            for (int i = 0; i < list.arraySize; i++)
                if (DrawModule(list, i)) break;
            serializedObject.ApplyModifiedProperties();
            if (GUILayout.Button("+ Add Module", GUILayout.Height(26)))
            {
                var menu = new GenericMenu();
                var types = emitter ? TypeCache.GetTypesDerivedFrom<EmitterModule>() : TypeCache.GetTypesDerivedFrom<SoundModule>();
                foreach (var type in types.Where(t => !t.IsAbstract).OrderBy(t => t.Name))
                {
                    var label = new GUIContent(ObjectNames.NicifyVariableName(type.Name));
                    bool exists = false;
                    for (int i = 0; i < list.arraySize; i++)
                        exists |= list.GetArrayElementAtIndex(i).managedReferenceValue?.GetType() == type;
                    if (exists && !typeof(TriggerModule).IsAssignableFrom(type) && type != typeof(PlaybackEvents))
                        menu.AddDisabledItem(label);
                    else menu.AddItem(label, false, () => Add(type));
                }
                menu.ShowAsContext();
            }
        }

        void Add(Type type)
        {
            if (!target) return;
            serializedObject.Update();
            var list = serializedObject.FindProperty("modules");
            var item = list.GetArrayElementAtIndex(list.arraySize++);
            item.managedReferenceValue = Activator.CreateInstance(type);
            item.isExpanded = true;
            serializedObject.ApplyModifiedProperties();
        }

        static bool DrawModule(SerializedProperty list, int index)
        {
            var item = list.GetArrayElementAtIndex(index);
            var type = item.managedReferenceValue?.GetType();
            var toggle = item.FindPropertyRelative("enabled");
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (toggle != null) toggle.boolValue = EditorGUILayout.Toggle(toggle.boolValue, GUILayout.Width(18));
                    item.isExpanded = EditorGUILayout.Foldout(item.isExpanded, type == null ? "Missing module" :
                        ObjectNames.NicifyVariableName(type.Name), true);
                    if (type != null && GUILayout.Button("Reset", GUILayout.Width(52)))
                    {
                        item.managedReferenceValue = Activator.CreateInstance(type);
                        return true;
                    }
                    if (GUILayout.Button("X", GUILayout.Width(23)))
                    {
                        list.DeleteArrayElementAtIndex(index);
                        return true;
                    }
                }
                if (!item.isExpanded || toggle == null) return false;
                using (new EditorGUI.DisabledScope(!toggle.boolValue))
                {
                    var child = item.Copy();
                    var end = child.GetEndProperty();
                    bool enter = true;
                    while (child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end))
                    {
                        enter = false;
                        if (child.depth <= item.depth) break;
                        if (child.name == "enabled") continue;
                        if (type == typeof(Restrictions) && (child.name == "maxInstances" || child.name == "overflow") &&
                            item.FindPropertyRelative("mode").enumValueIndex != (int)PlaybackMode.Limit) continue;
                        if (type == typeof(PlaybackOverride) &&
                            ((child.name == "loop" && !item.FindPropertyRelative("overrideLoop").boolValue) ||
                            (child.name == "spatialBlend" && !item.FindPropertyRelative("overrideSpatial").boolValue))) continue;
                        EditorGUILayout.PropertyField(child, true);
                    }
                }
            }
            return false;
        }

        sealed class SoundPicker : AdvancedDropdown
        {
            readonly SoundDatabase database;
            readonly Action<string> select;
            internal SoundPicker(SoundDatabase database, Action<string> select) : base(new AdvancedDropdownState())
            {
                this.database = database;
                this.select = select;
                minimumSize = new Vector2(270, 300);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem("Sound ID");
                foreach (var sound in database.sounds.Where(s => s && !string.IsNullOrWhiteSpace(s.id)).OrderBy(s => s.id))
                    root.AddChild(new AdvancedDropdownItem(sound.id));
                return root;
            }
            protected override void ItemSelected(AdvancedDropdownItem item) => select(item.name);
        }

        void DrawID()
        {
            var id = serializedObject.FindProperty("soundID");
            var db = Database;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(id);
                if (db && GUILayout.Button("Find", GUILayout.Width(48)))
                {
                    var picker = new SoundPicker(db, value =>
                    {
                        if (!target) return;
                        serializedObject.Update();
                        serializedObject.FindProperty("soundID").stringValue = value;
                        serializedObject.ApplyModifiedProperties();
                    });
                    picker.Show(GUILayoutUtility.GetLastRect());
                }
            }
            if (!db || !db.Find(id.stringValue))
                EditorGUILayout.HelpBox("Select a registered sound with a unique ID.", MessageType.Warning);
        }
    }
}
