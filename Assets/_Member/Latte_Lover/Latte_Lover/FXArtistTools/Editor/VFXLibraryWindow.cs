using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VFXLibrary.VFXLibrary.Editor
{
    public sealed class VFXLibraryWindow : EditorWindow
    {
        private static readonly string[] Tabs = { "Texture", "Shader Graph", "Mesh", "Material" };
        private static readonly string[] Sorts = { "Sort by Name", "Sort by Path" };
        private static readonly int[] PageSizes = { 20, 50, 100 };
        private List<VFXEntry> entries = new List<VFXEntry>();
        private List<VFXEntry> filtered = new List<VFXEntry>();
        private string[] textureKinds = { "All" };
        private Vector2 scroll;
        private int page;
        private bool indexDirty = true;
        private bool viewDirty = true;
        private double refreshAt;
        private string selectedKey;
        private VFXEntry dragEntry;
        private Vector2 dragOrigin;
        private GUIStyle titleStyle, pathStyle, starStyle, hintStyle;
        private VFXLibraryState State { get { return VFXLibraryState.instance; } }

        [MenuItem("Tools/VFX Library/Open Library", false, 100)]
        [MenuItem("Window/AssetLibrary", false, 2010)]
        public static void Open()
        {
            var window = GetWindow<VFXLibraryWindow>();
            window.titleContent = new GUIContent("AssetLibrary", EditorGUIUtility.IconContent("d_ParticleSystem Icon").image);
            window.minSize = new Vector2(440, 360);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("AssetLibrary", EditorGUIUtility.IconContent("d_ParticleSystem Icon").image);
            minSize = new Vector2(440, 360);
            State.category = Mathf.Clamp(State.category, 0, Tabs.Length - 1);
            State.sort = Mathf.Clamp(State.sort, 0, Sorts.Length - 1);
            if (!PageSizes.Contains(State.pageSize)) State.pageSize = 50;
            EditorApplication.projectChanged += QueueRefresh;
            EditorApplication.update += Tick;
            indexDirty = viewDirty = true;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= QueueRefresh;
            EditorApplication.update -= Tick;
            State.Persist();
        }

        private void QueueRefresh()
        {
            indexDirty = true;
            refreshAt = EditorApplication.timeSinceStartup + 0.35;
        }

        private void Tick()
        {
            if ((indexDirty && EditorApplication.timeSinceStartup >= refreshAt) ||
                AssetPreview.IsLoadingAssetPreviews()) Repaint();
        }

        private void Changed(bool rebuildIndex = false)
        {
            State.Persist();
            if (rebuildIndex) { indexDirty = true; refreshAt = 0; }
            viewDirty = true;
            page = 0;
            scroll = Vector2.zero;
            Repaint();
        }

        private string FolderPath
        {
            get
            {
                string folder = AssetDatabase.GUIDToAssetPath(State.folderGuid);
                return AssetDatabase.IsValidFolder(folder) ? folder : "Assets";
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, clipping = TextClipping.Clip };
            pathStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { fontSize = 11 };
            starStyle = new GUIStyle(EditorStyles.miniButton) { fontSize = 19, alignment = TextAnchor.MiddleCenter };
            hintStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { wordWrap = true };
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (indexDirty && EditorApplication.timeSinceStartup >= refreshAt &&
                !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                entries = VFXLibraryIndex.Build((VFXCategory)State.category, FolderPath, State.includePackages);
                textureKinds = new[] { "All" }.Concat(entries.Select(x => x.TextureKind)
                    .Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderBy(x => x)).ToArray();
                if (!textureKinds.Contains(State.textureFilter)) State.textureFilter = "All";
                indexDirty = false;
                viewDirty = true;
            }
            if (viewDirty)
            {
                filtered = VFXLibraryIndex.Filter(entries, State.search,
                    State.category == 0 ? State.textureFilter : "", State.favoritesOnly,
                    State.favoritesFirst, State.sort, State.IsFavorite);
                page = Mathf.Clamp(page, 0, VFXLibraryIndex.PageCount(filtered.Count, State.pageSize) - 1);
                viewDirty = false;
            }

            DrawHeader();
            DrawSearch();
            DrawScope();
            DrawOptions();
            DrawPagination();
            DrawList();
            GUILayout.Space(3);
            GUILayout.Label("드래그하여 사용  ·  더블클릭 열기  ·  우클릭 메뉴  ·  ★ 즐겨찾기", hintStyle);
            GUILayout.Space(5);
        }

        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Asset Library", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Refresh", "Refresh Moved/Added Assets"),
                        EditorStyles.toolbarButton, GUILayout.Width(67)))
                { indexDirty = true; refreshAt = 0; Repaint(); }
            }
            int category = GUILayout.Toolbar(State.category, Tabs, GUILayout.Height(28));
            if (category != State.category) { State.category = category; Changed(true); }
        }

        private void DrawSearch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(5);
                GUI.SetNextControlName("AssetSearch");
                string value = EditorGUILayout.TextField(State.search,
                    GUI.skin.FindStyle("ToolbarSearchTextField") ?? EditorStyles.textField);
                if (value != State.search) { State.search = value; Changed(); }
                if (GUILayout.Button(new GUIContent("×", "검색 초기화"), EditorStyles.miniButton, GUILayout.Width(24)))
                { State.search = ""; GUI.FocusControl(null); Changed(); }
                GUILayout.Space(5);
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F &&
                (Event.current.control || Event.current.command))
            { EditorGUI.FocusTextInControl("AssetSearch"); Event.current.Use(); }
        }

        private void DrawScope()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6);
                GUILayout.Label("검색 폴더", GUILayout.Width(60));
                Object folder = FolderPath == "Assets" ? null : AssetDatabase.LoadAssetAtPath<DefaultAsset>(FolderPath);
                EditorGUI.BeginChangeCheck();
                Object next = EditorGUILayout.ObjectField(folder, typeof(DefaultAsset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    string path = next == null ? "Assets" : AssetDatabase.GetAssetPath(next);
                    if (AssetDatabase.IsValidFolder(path) && (path == "Assets" || path.StartsWith("Assets/", StringComparison.Ordinal)))
                    {
                        State.folderGuid = path == "Assets" ? "" : AssetDatabase.AssetPathToGUID(path);
                        Changed(true);
                    }
                    else ShowNotification(new GUIContent("Assets 안의 폴더를 선택해 주세요"));
                }
                if (GUILayout.Button(new GUIContent("전체", "Search All Assets"), EditorStyles.miniButton, GUILayout.Width(40)))
                { State.folderGuid = ""; Changed(true); }
                GUILayout.Space(6);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6);
                GUILayout.Label(State.category == 0 ? "텍스처 종류" : "정렬", GUILayout.Width(78));
                if (State.category == 0)
                {
                    int index = Math.Max(0, Array.IndexOf(textureKinds, State.textureFilter));
                    int next = EditorGUILayout.Popup(index, textureKinds);
                    if (next != index) { State.textureFilter = textureKinds[next]; Changed(); }
                }
                int sort = EditorGUILayout.Popup(State.sort, Sorts, GUILayout.Width(State.category == 0 ? 78 : 130));
                if (sort != State.sort) { State.sort = sort; Changed(); }
                GUILayout.FlexibleSpace();
                GUILayout.Space(6);
            }
        }

        private void DrawOptions()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(6);
                bool priority = GUILayout.Toggle(State.favoritesFirst,
                    new GUIContent("★ Favorite", "Show Favorite Assets"),
                    EditorStyles.miniButton, GUILayout.Width(126), GUILayout.Height(24));
                if (priority != State.favoritesFirst) { State.favoritesFirst = priority; Changed(); }
                bool only = GUILayout.Toggle(State.favoritesOnly, "Only Favorites", EditorStyles.miniButton,
                    GUILayout.Width(86), GUILayout.Height(24));
                if (only != State.favoritesOnly) { State.favoritesOnly = only; Changed(); }
                GUILayout.FlexibleSpace();
                bool packages = GUILayout.Toggle(State.includePackages,
                    new GUIContent("Packages 포함", "Include Installed Packages Assets when you search"), GUILayout.Width(116));
                if (packages != State.includePackages) { State.includePackages = packages; Changed(true); }
                GUILayout.Space(6);
            }
        }

        private void DrawPagination()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(filtered.Count + "개" + (indexDirty ? "  · 갱신 중…" : ""));
                GUILayout.FlexibleSpace();
                int sizeIndex = Array.IndexOf(PageSizes, State.pageSize);
                int next = EditorGUILayout.Popup(sizeIndex, new[] { "20", "50", "100" },
                    EditorStyles.toolbarPopup, GUILayout.Width(70));
                if (next != sizeIndex) { State.pageSize = PageSizes[next]; Changed(); }
                int pages = VFXLibraryIndex.PageCount(filtered.Count, State.pageSize);
                using (new EditorGUI.DisabledScope(page == 0))
                    if (GUILayout.Button("이전", EditorStyles.toolbarButton, GUILayout.Width(42)))
                    { page--; scroll = Vector2.zero; }
                GUILayout.Label((page + 1) + " / " + pages, hintStyle, GUILayout.Width(55));
                using (new EditorGUI.DisabledScope(page >= pages - 1))
                    if (GUILayout.Button("다음", EditorStyles.toolbarButton, GUILayout.Width(42)))
                    { page++; scroll = Vector2.zero; }
            }
        }

        private void DrawList()
        {
            if (filtered.Count == 0)
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label(indexDirty ? "리소스를 검색하고 있습니다…" : State.favoritesOnly ?
                    "즐겨찾기한 리소스가 없습니다.\n‘즐겨찾기만’을 끄고 목록의 ☆ 버튼을 눌러 추가하세요." :
                    "검색 결과가 없습니다.\n검색어·폴더·종류 필터를 확인해 주세요.", hintStyle);
                GUILayout.FlexibleSpace();
                return;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            int start = page * State.pageSize;
            int end = Mathf.Min(start + State.pageSize, filtered.Count);
            for (int i = start; i < end; i++) DrawRow(filtered[i]);
            EditorGUILayout.EndScrollView();
            if (Event.current.rawType == EventType.MouseUp) dragEntry = null;
        }

        private void DrawRow(VFXEntry entry)
        {
            Rect row = GUILayoutUtility.GetRect(0, 120, GUILayout.ExpandWidth(true));
            row.x += 5; row.width -= 10; row.y += 3; row.height -= 5;
            bool favorite = State.IsFavorite(entry.Key);
            bool selected = selectedKey == entry.Key;
            Color background = EditorGUIUtility.isProSkin ? new Color(.235f, .235f, .235f) : new Color(.84f, .84f, .84f);
            if (selected) background = EditorGUIUtility.isProSkin ? new Color(.21f, .30f, .37f) : new Color(.66f, .79f, .89f);
            EditorGUI.DrawRect(row, background);
            if (favorite) EditorGUI.DrawRect(new Rect(row.x, row.y, 3, row.height), new Color(.95f, .70f, .25f));
            Object asset = entry.Load();
            Rect preview = new Rect(row.x + 7, row.y + 8, 82, 82);
            DrawPreview(preview, asset);
            float left = preview.xMax + 9;
            float textWidth = Mathf.Max(1, row.xMax - left - 40);
            GUI.Label(new Rect(left, row.y + 7, textWidth, 20), new GUIContent(entry.Name, entry.Name), titleStyle);
            GUI.Label(new Rect(left, row.y + 29, textWidth, 45), new GUIContent(entry.Path, entry.Path), pathStyle);
            GUI.Label(new Rect(left, row.y + 75, textWidth, 17), Metadata(entry, asset), EditorStyles.miniLabel);

            Rect star = new Rect(row.xMax - 33, row.y + 7, 27, 27);
            Color previous = GUI.color;
            if (favorite) GUI.color = new Color(1, .78f, .30f);
            if (GUI.Button(star, new GUIContent(favorite ? "★" : "☆", favorite ? "즐겨찾기 해제" : "즐겨찾기 추가"), starStyle))
            { State.SetFavorite(entry.Key, !favorite); viewDirty = true; Repaint(); }
            GUI.color = previous;

            Rect field = new Rect(left, row.yMax - 23, row.xMax - left - 7, 18);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
                field.Contains(Event.current.mousePosition) && asset != null)
                Selection.activeObject = asset;
            EditorGUI.ObjectField(field, asset, typeof(Object), false);
            HandleRowEvent(row, preview, field, star, entry, asset);
        }

        private static string Metadata(VFXEntry entry, Object asset)
        {
            if (asset is Texture texture) return texture.width + " × " + texture.height + "  ·  " + entry.TextureKind;
            if (asset is Mesh mesh) return mesh.vertexCount.ToString("N0") + " vertices  ·  " + mesh.subMeshCount + " submeshes";
            if (asset is Material material) return material.shader != null ? material.shader.name : "Shader 없음";
            return entry.Path.EndsWith(".shadersubgraph", StringComparison.OrdinalIgnoreCase) ? "Shader Sub Graph" : "Shader Graph";
        }

        internal static void DrawPreview(Rect rect, Object asset)
        {
            EditorGUI.DrawRect(rect, new Color(.15f, .15f, .15f));
            if (asset == null) return;
            Texture preview = AssetPreview.GetAssetPreview(asset);
            if (preview == null && asset is Texture2D) preview = (Texture2D)asset;
            if (preview == null) preview = AssetPreview.GetMiniThumbnail(asset);
            if (preview != null)
            {
                if (preview is Texture2D texture) EditorGUI.DrawTextureTransparent(rect, texture, ScaleMode.ScaleToFit);
                else GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit, true);
            }
        }

        private void HandleRowEvent(Rect row, Rect preview, Rect field, Rect star, VFXEntry entry, Object asset)
        {
            Event evt = Event.current;
            if (evt.type == EventType.ContextClick && row.Contains(evt.mousePosition))
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent(State.IsFavorite(entry.Key) ? "즐겨찾기 해제" : "즐겨찾기 추가"), false, () =>
                { State.SetFavorite(entry.Key, !State.IsFavorite(entry.Key)); viewDirty = true; Repaint(); });
                if (asset != null)
                {
                    menu.AddItem(new GUIContent("열기"), false, () => AssetDatabase.OpenAsset(asset));
                    menu.AddItem(new GUIContent("Project에서 찾기"), false, () =>
                    { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); });
                    menu.AddItem(new GUIContent("크게 미리보기"), false, () => VFXAssetPreviewWindow.Open(asset));
                }
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("경로 복사"), false, () => EditorGUIUtility.systemCopyBuffer = entry.Path);
                menu.AddItem(new GUIContent("GUID / 파일 ID 복사"), false, () => EditorGUIUtility.systemCopyBuffer = entry.Key);
                menu.ShowAsContext(); evt.Use();
            }
            if (evt.type == EventType.MouseDown && evt.button == 0 && row.Contains(evt.mousePosition) &&
                !star.Contains(evt.mousePosition) && !field.Contains(evt.mousePosition))
            {
                selectedKey = entry.Key;
                dragEntry = entry;
                dragOrigin = evt.mousePosition;
                if (asset != null)
                {
                    if (evt.clickCount == 2) { AssetDatabase.OpenAsset(asset); dragEntry = null; }
                    else EditorGUIUtility.PingObject(asset);
                }
                Repaint(); evt.Use();
            }
            if (evt.type == EventType.MouseDrag && dragEntry == entry && asset != null &&
                (evt.mousePosition - dragOrigin).sqrMagnitude > 16)
            {
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.objectReferences = new[] { asset };
                DragAndDrop.paths = entry.LocalId == 0 ? new[] { entry.Path } : new string[0];
                DragAndDrop.StartDrag(entry.Name);
                dragEntry = null;
                evt.Use();
            }
        }
    }

    internal sealed class VFXAssetPreviewWindow : EditorWindow
    {
        [SerializeField] private Object asset;
        private UnityEditor.Editor previewEditor;

        internal static void Open(Object target)
        {
            var window = CreateInstance<VFXAssetPreviewWindow>();
            window.asset = target;
            window.titleContent = new GUIContent(target.name + " 미리보기");
            window.minSize = new Vector2(320, 320);
            window.position = new Rect(160, 120, 480, 480);
            window.ShowUtility();
        }

        private void OnGUI()
        {
            if (asset == null) { EditorGUILayout.HelpBox("리소스를 찾을 수 없습니다.", MessageType.Info); return; }
            EditorGUILayout.ObjectField(asset, typeof(Object), false);
            Rect rect = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (previewEditor == null) previewEditor = UnityEditor.Editor.CreateEditor(asset);
            if (previewEditor != null && previewEditor.HasPreviewGUI())
                previewEditor.OnInteractivePreviewGUI(rect, EditorStyles.helpBox);
            else VFXLibraryWindow.DrawPreview(rect, asset);
            if (AssetPreview.IsLoadingAssetPreviews()) Repaint();
        }

        private void OnDisable()
        {
            if (previewEditor != null) DestroyImmediate(previewEditor);
        }
    }
}
