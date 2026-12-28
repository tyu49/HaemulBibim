using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Latte_Lover.FXArtistTools
{
    public sealed class ParticleMaterialBatchWindow : EditorWindow
    {
        [SerializeField] private GameObject sourcePrefab;
        [SerializeField] private List<Material> materials = new();
        [SerializeField] private bool includeChildren = true;
        [SerializeField] private string outputFolder = "";

        private SerializedObject _serializedWindow;
        private Vector2 _scroll;

        [MenuItem("Tools/ArtTools/Particle Material Batch")]
        private static void Open()
        {
            var window = GetWindow<ParticleMaterialBatchWindow>("Particle Material Batch");
            window.minSize = new Vector2(380, 320);
        }

        private void OnEnable()
        {
            _serializedWindow = new SerializedObject(this);
        }

        private void OnGUI()
        {
            _serializedWindow.Update();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Particle Material Batch", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Create one prefab per material. The source prefab is not modified.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(sourcePrefab)), new GUIContent("Particle Prefab"));
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(includeChildren)), new GUIContent("Include Children"));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Materials", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(nameof(materials)), true);
            _serializedWindow.ApplyModifiedProperties();

            DrawMaterialDropArea();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Selected Materials"))
                    AddMaterials(Selection.objects);
                if (GUILayout.Button("Clear", GUILayout.Width(65)))
                    materials.Clear();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Save Folder", GUILayout.Width(90));
                EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(outputFolder) ? "No folder selected" : outputFolder,
                    EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button("Browse...", GUILayout.Width(85)))
                    BrowseFolder();
            }

            List<Material> validMaterials = ParticleMaterialBatchGenerator.GetUniqueMaterials(materials);
            string error = ParticleMaterialBatchGenerator.Validate(sourcePrefab, includeChildren, outputFolder, validMaterials);
            EditorGUILayout.LabelField("Prefabs to Create", validMaterials.Count.ToString());
            EditorGUILayout.LabelField("File Name", "PrefabName_MaterialName.prefab");

            if (error != null)
                EditorGUILayout.HelpBox(error, MessageType.Warning);

            using (new EditorGUI.DisabledScope(error != null))
            {
                if (GUILayout.Button($"Generate {validMaterials.Count} Prefab(s)", GUILayout.Height(32)))
                    Generate(validMaterials);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawMaterialDropArea()
        {
            Rect rect = GUILayoutUtility.GetRect(0, 42, GUILayout.ExpandWidth(true));
            GUI.Box(rect, "Drop Materials Here", EditorStyles.helpBox);
            Event evt = Event.current;
            if (!rect.Contains(evt.mousePosition) ||
                (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform))
                return;

            bool hasMaterial = false;
            foreach (UnityEngine.Object obj in DragAndDrop.objectReferences)
                if (obj is Material && EditorUtility.IsPersistent(obj))
                    hasMaterial = true;

            DragAndDrop.visualMode = hasMaterial ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (evt.type == EventType.DragPerform && hasMaterial)
            {
                DragAndDrop.AcceptDrag();
                AddMaterials(DragAndDrop.objectReferences);
            }
            evt.Use();
        }

        private void AddMaterials(IEnumerable<UnityEngine.Object> objects)
        {
            foreach (UnityEngine.Object obj in objects)
                if (obj is Material material && EditorUtility.IsPersistent(material) && !materials.Contains(material))
                    materials.Add(material);
            Repaint();
        }

        private void BrowseFolder()
        {
            string selected = EditorUtility.OpenFolderPanel("Select Prefab Output Folder",
                string.IsNullOrEmpty(outputFolder) ? "Assets" : outputFolder, "");
            if (string.IsNullOrEmpty(selected)) return;

            AssetDatabase.Refresh();
            string relative = (FileUtil.GetProjectRelativePath(selected) ?? "").Replace('\\', '/').TrimEnd('/');
            if (!ParticleMaterialBatchGenerator.IsOutputFolder(relative))
            {
                EditorUtility.DisplayDialog("Invalid Folder", "Choose a folder inside this project's Assets folder.", "OK");
                return;
            }
            outputFolder = relative;
        }

        private void Generate(List<Material> validMaterials)
        {
            var created = new List<UnityEngine.Object>();
            var failures = new List<string>();
            try
            {
                for (int i = 0; i < validMaterials.Count; i++)
                {
                    Material material = validMaterials[i];
                    if (EditorUtility.DisplayCancelableProgressBar("Generating Prefabs", material.name,
                        (float)i / validMaterials.Count)) break;
                    try
                    {
                        created.Add(ParticleMaterialBatchGenerator.Create(sourcePrefab, material, outputFolder, includeChildren));
                    }
                    catch (Exception exception)
                    {
                        failures.Add(material.name);
                        Debug.LogException(exception);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (created.Count > 0)
            {
                Selection.objects = created.ToArray();
                EditorGUIUtility.PingObject(created[0]);
            }
            int unprocessed = validMaterials.Count - created.Count - failures.Count;
            EditorUtility.DisplayDialog("Particle Material Batch",
                $"Created: {created.Count}\nFailed: {failures.Count}\nUnprocessed: {unprocessed}\n\n{outputFolder}" +
                (failures.Count > 0 ? "\n\nSee Console for errors." : ""), "OK");
        }
    }

    internal static class ParticleMaterialBatchGenerator
    {
        public static List<Material> GetUniqueMaterials(IEnumerable<Material> materials)
        {
            var result = new List<Material>();
            var seen = new HashSet<Material>();
            foreach (Material material in materials)
                if (material != null && EditorUtility.IsPersistent(material) && seen.Add(material))
                    result.Add(material);
            return result;
        }

        public static bool IsOutputFolder(string path)
        {
            return !string.IsNullOrEmpty(path) &&
                (path == "Assets" || path.StartsWith("Assets/", StringComparison.Ordinal)) &&
                AssetDatabase.IsValidFolder(path);
        }

        public static string Validate(GameObject prefab, bool includeChildren, string folder, List<Material> materials)
        {
            if (prefab == null) return "Assign a particle prefab asset.";
            string path = AssetDatabase.GetAssetPath(prefab);
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                AssetDatabase.LoadAssetAtPath<GameObject>(path) != prefab)
                return "Select the root of a .prefab asset from the Project window.";
            if (GetRenderers(prefab, includeChildren).Length == 0)
                return "No Particle System Renderer found in the selected scope.";
            if (materials.Count == 0) return "Add at least one material asset.";
            if (!IsOutputFolder(folder)) return "Select an output folder inside Assets.";
            return null;
        }

        public static GameObject Create(GameObject prefab, Material material, string folder, bool includeChildren)
        {
            string sourcePath = AssetDatabase.GetAssetPath(prefab);
            string fileName = SanitizeName($"{material.name}");
            string outputPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{fileName}.prefab");
            GameObject root = PrefabUtility.LoadPrefabContents(sourcePath);
            try
            {
                ParticleSystemRenderer[] renderers = GetRenderers(root, includeChildren);
                if (renderers.Length == 0)
                    throw new InvalidOperationException("No particle renderers found.");

                foreach (ParticleSystemRenderer renderer in renderers)
                {
                    renderer.sharedMaterial = material;
                    if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outputPath, out bool success);
                if (!success || saved == null)
                    throw new IOException($"Failed to save prefab: {outputPath}");
                return saved;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static ParticleSystemRenderer[] GetRenderers(GameObject root, bool includeChildren)
        {
            return includeChildren ? root.GetComponentsInChildren<ParticleSystemRenderer>(true)
                : root.GetComponents<ParticleSystemRenderer>();
        }

        private static string SanitizeName(string name)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');
            foreach (char invalid in "<>:\"/\\|?*")
                name = name.Replace(invalid, '_');
            return name.Trim().TrimEnd('.');
        }
    }
}
