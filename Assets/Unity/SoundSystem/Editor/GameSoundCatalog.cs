using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SoundSystem.Editor
{
    // Only keep asset references and addresses, never objects from a closed preview scene.
    [Serializable]
    internal sealed class GameSoundSlot
    {
        public string file, objectPath, component, field, key;
        public AudioClip original, clip;
        public bool Changed => original != clip;
    }

    internal static class GameSoundCatalog
    {
        const string MusicKey = "NewSceneBgm";

        static bool IsMusic(AudioSource source) => source.loop && source.playOnAwake && source.spatialBlend == 0;

        internal static IEnumerable<string> Files(bool allScenes)
        {
            IEnumerable<string> Paths(string filter, string extension) =>
                AssetDatabase.FindAssets(filter, new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.EndsWith(extension, StringComparison.OrdinalIgnoreCase)).OrderBy(p => p);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)
                .Concat(Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).path))
                .Where(p => p.StartsWith("Assets/") && p.EndsWith(".unity"));
            if (allScenes) scenes = scenes.Concat(Paths("t:Scene", ".unity"));
            return scenes.Concat(Paths("t:Prefab", ".prefab")).Concat(Paths("t:ScriptableObject", ".asset")).Distinct();
        }

        static string[] ClipFields(Type type)
        {
            var names = new List<string>();
            for (; type != null && type != typeof(MonoBehaviour) && type != typeof(ScriptableObject); type = type.BaseType)
            foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (f.FieldType != typeof(AudioClip) && f.FieldType != typeof(AudioClip[]) && f.FieldType != typeof(List<AudioClip>)) continue;
                if (f.IsInitOnly || f.IsDefined(typeof(NonSerializedAttribute)) || (!f.IsPublic && !f.IsDefined(typeof(SerializeField)))) continue;
                names.Add(f.Name);
            }
            return names.ToArray();
        }

        static void Visit(string file, IEnumerable<Object> objects, Action<GameSoundSlot, Object, string> visit)
        {
            var cache = new Dictionary<Type, string[]>();
            foreach (var obj in objects)
            {
                if (!obj) continue;
                var type = obj.GetType();
                bool source = obj is AudioSource;
                if (!cache.TryGetValue(type, out var fields))
                    cache[type] = fields = source ? new[] { "m_Resource" } : ClipFields(type);
                if (fields.Length == 0) continue;

                string path = obj is SoundData data ? data.id : obj.name;
                string address = type.FullName;
                if (obj is Component c)
                {
                    address += "#" + Array.IndexOf(c.GetComponents(type), c);
                    for (var t = c.transform; t; t = t.parent)
                    {
                        address = t.GetSiblingIndex() + "/" + address;
                        if (t.parent) path = t.parent.name + "/" + path;
                    }
                }

                using var so = new SerializedObject(obj);
                foreach (string field in fields)
                {
                    var property = so.FindProperty(field) ?? (source ? so.FindProperty("m_audioClip") : null);
                    if (property == null) continue;
                    bool array = property.isArray;
                    int count = array ? property.arraySize : 1;
                    for (int i = 0; i < Math.Max(1, count); i++)
                    {
                        var item = array && count > 0 ? property.GetArrayElementAtIndex(i) : property;
                        // Edit inherited values once on their prefab, and keep local overrides separate.
                        if (PrefabUtility.IsPartOfPrefabInstance(obj) && !item.prefabOverride &&
                            PrefabUtility.GetCorrespondingObjectFromSource(obj) != null) continue;
                        var value = count > 0 ? item.objectReferenceValue : null;
                        if (value && !(value is AudioClip)) continue;
                        visit(new GameSoundSlot
                        {
                            file = file, objectPath = path, component = type.Name,
                            field = source ? (IsMusic((AudioSource)obj) ? "sceneBgm" : "AudioSource.clip") : field + (array ? "[" + i + "]" : ""),
                            key = address + "|" + path + "|" + item.propertyPath,
                            original = value as AudioClip, clip = value as AudioClip
                        }, obj, item.propertyPath);
                    }
                }
            }
        }

        static IEnumerable<Object> Collect(IEnumerable<GameObject> roots)
        {
            foreach (var root in roots)
            {
                foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true)) yield return script;
                foreach (var source in root.GetComponentsInChildren<AudioSource>(true)) yield return source;
            }
        }

        internal static List<GameSoundSlot> Read(string file)
        {
            var rows = new List<GameSoundSlot>();
            void Scan(IEnumerable<Object> objects) => Visit(file, objects, (row, _, _) => rows.Add(row));
            if (file.EndsWith(".unity"))
            {
                var scene = SceneManager.GetSceneByPath(file);
                bool preview = !scene.isLoaded;
                if (preview) scene = EditorSceneManager.OpenPreviewScene(file);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    Scan(Collect(roots));
                    // These scenes have managed tracks in GameAudioSet (including four board eras).
                    if (scene.name != "MainMenu" && scene.name != "Lobby" && scene.name != "Test_BoardMap" &&
                        !roots.Any(r => r.GetComponentsInChildren<AudioSource>(true).Any(IsMusic)))
                        rows.Insert(0, new GameSoundSlot { file = file, objectPath = "씬 시작 시 반복 재생",
                            component = "BGM", field = "sceneBgm", key = MusicKey });
                }
                finally { if (preview) EditorSceneManager.ClosePreviewScene(scene); }
            }
            else if (file.EndsWith(".prefab"))
                Scan(Collect(new[] { AssetDatabase.LoadAssetAtPath<GameObject>(file) }));
            else if (AssetDatabase.LoadMainAssetAtPath(file) is ScriptableObject asset)
                Scan(new Object[] { asset });
            return rows;
        }

        // Resolve again before writing. Abort the whole file if a slot moved or somebody else edited it.
        static void Assign(string file, IEnumerable<Object> objects, List<GameSoundSlot> edits, bool undo)
        {
            var pending = edits.ToDictionary(e => e.key);
            var matches = new List<(Object target, string property, AudioClip clip)>();
            Visit(file, objects, (row, obj, prop) =>
            {
                if (!pending.TryGetValue(row.key, out var edit) || edit.original != row.original) return;
                matches.Add((obj, prop, edit.clip));
                pending.Remove(row.key);
            });
            if (pending.Count != 0) throw new InvalidOperationException("원본이 변경되었습니다. 다시 검색해 주세요.");
            foreach (var match in matches)
            {
                using var so = new SerializedObject(match.target);
                var prop = so.FindProperty(match.property);
                if (prop.isArray)
                {
                    prop.arraySize = 1;
                    prop = prop.GetArrayElementAtIndex(0);
                }
                prop.objectReferenceValue = match.clip;
                if (undo) so.ApplyModifiedProperties();
                else so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // A scene which already contained unsaved user edits is deliberately left open and dirty.
        internal static bool Save(string file, List<GameSoundSlot> edits)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("플레이 모드를 종료해 주세요.");
            if (file.EndsWith(".unity"))
            {
                var scene = SceneManager.GetSceneByPath(file);
                bool opened = !scene.isLoaded;
                bool keepUnloaded = scene.IsValid();
                if (opened) scene = EditorSceneManager.OpenScene(file, OpenSceneMode.Additive);
                try
                {
                    bool leaveDirty = !opened && scene.isDirty;
                    var music = edits.FirstOrDefault(e => e.key == MusicKey);
                    var roots = scene.GetRootGameObjects();
                    if (music != null && roots.Any(r => r.GetComponentsInChildren<AudioSource>(true).Any(IsMusic)))
                        throw new InvalidOperationException("배경음이 이미 있습니다. 다시 검색해 주세요.");
                    Assign(file, Collect(roots), edits.Where(e => e != music).ToList(), !opened);
                    if (music != null)
                    {
                        var player = new GameObject("Scene BGM");
                        SceneManager.MoveGameObjectToScene(player, scene);
                        var source = player.AddComponent<AudioSource>();
                        source.playOnAwake = source.loop = true;
                        source.volume = .35f;
                        source.clip = music.clip;
                        if (!opened) Undo.RegisterCreatedObjectUndo(player, "씬 배경음 추가");
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!leaveDirty && !EditorSceneManager.SaveScene(scene)) throw new IOException("씬 저장 실패");
                    return leaveDirty;
                }
                finally { if (opened) EditorSceneManager.CloseScene(scene, !keepUnloaded); }
            }
            if (file.EndsWith(".prefab"))
            {
                if (PrefabStageUtility.GetCurrentPrefabStage()?.assetPath == file)
                    throw new InvalidOperationException("프리팹 편집 모드를 종료해 주세요.");
                var root = PrefabUtility.LoadPrefabContents(file);
                try
                {
                    Assign(file, Collect(new[] { root }), edits, false);
                    PrefabUtility.SaveAsPrefabAsset(root, file, out var success);
                    if (!success) throw new IOException("프리팹 저장 실패");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            else
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(file);
                Assign(file, new[] { asset }, edits, true);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
            return false;
        }

        internal static string AddSound(string id, AudioClip clip)
        {
            var db = Resources.Load<AudioConfig>("SoundSystem/AudioConfig")?.database;
            if (!db) throw new InvalidOperationException("AudioConfig의 데이터베이스가 없습니다.");
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("파일 이름으로 사용할 수 있는 ID를 입력해 주세요.");
            if (db.sounds.Any(s => s && s.id == id)) throw new ArgumentException("이미 사용 중인 ID입니다.");
            string file = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(AssetDatabase.GetAssetPath(db)).Replace('\\', '/') + "/" + id + ".asset");
            var data = ScriptableObject.CreateInstance<SoundData>();
            data.id = id;
            data.clips = new[] { clip };
            AssetDatabase.CreateAsset(data, file);
            db.sounds.Add(data);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssetIfDirty(db);
            return file;
        }
    }
}
