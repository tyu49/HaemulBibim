using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HaemulBibim.Board.EditorTools
{
    /// <summary>
    /// Source~/layout_*.tsv(Blender 생성기의 출력)를 읽어 시대별 맵 프리팹을 만든다.
    /// 프리팹을 통째로 다시 만들기 때문에, 손으로 고친 뒤에는 실행하지 않는다.
    /// </summary>
    public static class BoardMapBuilder
    {
        private const string Base = "Assets/_Base/BoardMap/";
        private const string Kit = "Assets/_Member/Latte_Lover/";
        private static readonly string[] Groups = { "Terrain", "Water", "Roads", "Buildings", "Landmarks", "Props", "BoardTiles", "PathArrows" };

        public static string PrefabPath(string era) => $"{Base}Prefabs/Maps/BoardMap_{era}.prefab";

        public static string Build(string era, string title, Color titleColor, string[] trainModels, float trainSpacing, float trainSpeed)
        {
            string models = $"{Base}Models/{era}/";
            Material kitTown = Load<Material>(Kit + "BoardIsland/BoardTownKit/BoardTown_Surface.mat");
            Material kitIsland = Load<Material>(Kit + "BoardIsland/BoardIsland_Surface.mat");
            Material town = MakeMaterial(models, era + "_Town", kitTown);
            Material island = MakeMaterial(models, era + "_Island", kitIsland);
            ImportModels(models, town, island);

            var root = new GameObject("BoardMap_" + era);
            try
            {
                var groups = Groups.ToDictionary(n => n, n => Child(root.transform, n));
                var nodes = new Dictionary<string, BoardPathNode>();
                var nodeRows = new List<string[]>();
                var landmarks = new Dictionary<string, Transform>();
                Vector3[] rail = new Vector3[0];

                foreach (string line in File.ReadAllLines($"{Base}Source~/layout_{era.ToLowerInvariant()}.tsv"))
                {
                    string[] c = line.Split('\t');
                    if (c[0] == "R")
                    {
                        rail = c[1].Split(';').Select(p => p.Split(',')).Select(p => new Vector3(F(p[0]), F(p[1]) + 0.24f, F(p[2]))).ToArray();
                    }
                    else if (c[0] == "P")
                    {
                        Transform item = Place(FindModel(models, c[2]), groups[c[1]], c[3], new Vector3(F(c[4]), F(c[5]), F(c[6])), Quaternion.Euler(F(c[7]), F(c[8]), 0f), F(c[9]));
                        if (c[1] == "Landmarks" && c[3].StartsWith("Landmark_")) landmarks[c[3]] = item;
                        if (c[1] == "Water") SetWater(item, c[2]);
                        else Swap(item, kitTown, town);
                    }
                    else
                    {
                        nodes[c[1]] = PlaceTile(c, groups["BoardTiles"]);
                        nodeRows.Add(c);
                    }
                }

                foreach (string[] c in nodeRows) Link(c, nodes, landmarks);

                var graph = root.AddComponent<BoardGraph>();
                graph.Collect();
                if (rail.Length > 0 && trainModels.Length > 0) MakeTrain(root.transform, models, rail, trainModels, trainSpacing, trainSpeed);

                var map = new SerializedObject(root.AddComponent<BoardEraMap>());
                map.FindProperty("title").stringValue = title;
                map.FindProperty("titleColor").colorValue = titleColor;
                map.FindProperty("graph").objectReferenceValue = graph;
                map.FindProperty("islandMaterial").objectReferenceValue = island;
                map.ApplyModifiedPropertiesWithoutUndo();

                Directory.CreateDirectory(Base + "Prefabs/Maps");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(era), out bool ok);
                return $"{era} saved {ok}, tiles {nodes.Count}, landmarks {landmarks.Count}, objects {groups.Values.Sum(g => g.childCount)}";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException(path);
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static Material MakeMaterial(string folder, string name, Material source)
        {
            string path = folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name + ".png");
            if (importer.filterMode != FilterMode.Point || importer.mipmapEnabled)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            var texture = Load<Texture2D>(folder + name + ".png");
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static void ImportModels(string folder, Material town, Material island)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder.TrimEnd('/') }))
                {
                    var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                    bool terrain = Path.GetFileNameWithoutExtension(importer.assetPath).StartsWith("Terrain");   // 컷신에서 지형이 자라려면 메시를 읽을 수 있어야 한다
                    if (importer.GetExternalObjectMap().Count > 0 && importer.isReadable == terrain) continue;

                    importer.isReadable = terrain;

                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "BoardTown_Palette"), town);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "BoardIsland_Palette"), island);
                    importer.importAnimation = importer.importCameras = importer.importLights = false;
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static GameObject FindModel(string models, string name)
        {
            string prefabs = Kit + "01. Prefabs/Models/";
            string[] candidates =
            {
                $"{models}{name}.fbx", $"{prefabs}Trees/{name}.prefab", $"{prefabs}Houses/{name}.prefab", $"{prefabs}Buildings/{name}.prefab",
                $"{prefabs}Signals/{name}.prefab", $"{Base}Models/V2/{name}.fbx", $"{Base}Models/{name}.fbx"
            };
            string path = candidates.FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("모델 없음: " + name);
            return Load<GameObject>(path);
        }

        private static Transform Place(GameObject source, Transform parent, string name, Vector3 position, Quaternion rotation, float scale)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            item.name = name;
            item.transform.SetPositionAndRotation(position, rotation);
            item.transform.localScale = Vector3.one * scale;
            return item.transform;
        }

        private static void SetWater(Transform item, string model)
        {
            Material material = Load<Material>($"{Base}Shaders/{(model.StartsWith("Water_Fall") ? "Water_Fall" : "Water_River")}.mat");
            foreach (MeshRenderer part in item.GetComponentsInChildren<MeshRenderer>())
            {
                part.sharedMaterial = material;
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>공용 키트의 나무와 소품도 시대에 맞는 색을 쓰게 한다.</summary>
        private static void Swap(Transform item, Material from, Material to)
        {
            foreach (MeshRenderer part in item.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] materials = part.sharedMaterials;
                if (!materials.Contains(from)) continue;
                part.sharedMaterials = materials.Select(m => m == from ? to : m).ToArray();
            }
        }

        private static BoardPathNode PlaceTile(string[] c, Transform parent)
        {
            string type = c[2];
            string prefab = type == "Event" ? Base + "Prefabs/Board_Event_Question.prefab"
                : type == "Roulette" ? Base + "Prefabs/Board_Roulette.prefab"
                : Kit + (type == "Special" ? "01. Prefabs/Board/Board_Special.prefab" : "01. Prefabs/Board/Board.prefab");
            Transform tile = Place(Load<GameObject>(prefab), parent, c[1], new Vector3(F(c[4]), F(c[5]), F(c[6])), Quaternion.identity, 1.2f);

            // 룰렛과 시작 칸은 아직 전용 데이터가 없어 기본 칸으로 둔다.
            string data = type == "Event" || type == "Special" ? type : "Basic";
            var boardTile = tile.GetComponent<BoardTile>();
            var tileObject = new SerializedObject(boardTile != null ? boardTile : tile.gameObject.AddComponent<BoardTile>());
            tileObject.FindProperty("tileData").objectReferenceValue = Load<BoardTileSO>($"Assets/_Member/KHG/05.SO/TileType/TileType_{data}.asset");
            if (type == "Special") tileObject.FindProperty("assignedEvent").objectReferenceValue = Load<BoardEventSO>("Assets/_Member/KHG/05.SO/BoardEventData/Event_Special_Test.asset");
            tileObject.ApplyModifiedPropertiesWithoutUndo();

            if (type == "Start") Swap(tile, Load<Material>(Kit + "BoardIsland/BoardTownKit/BoardSpaces/BoardSpace_Color.mat"), Load<Material>(Base + "Models/BoardSpace_Start.mat"));
            var node = tile.GetComponent<BoardPathNode>();
            return node != null ? node : tile.gameObject.AddComponent<BoardPathNode>();
        }

        private static void Link(string[] c, Dictionary<string, BoardPathNode> nodes, Dictionary<string, Transform> landmarks)
        {
            BoardPathNode node = nodes[c[1]];
            var target = new SerializedObject(node);
            target.FindProperty("standPoint").objectReferenceValue = node.transform.Find("StandPoint");
            target.FindProperty("isStart").boolValue = c[2] == "Start";
            if (c[8] != "") target.FindProperty("landmark").objectReferenceValue = landmarks[c[8]];

            string[] exits = c[7].Split(',');
            SerializedProperty next = target.FindProperty("next");
            next.arraySize = exits.Length;
            for (int i = 0; i < exits.Length; i++) next.GetArrayElementAtIndex(i).objectReferenceValue = nodes[exits[i]];
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MakeTrain(Transform root, string models, Vector3[] rail, string[] trainModels, float spacing, float speed)
        {
            Transform parent = Child(root, "Train");
            var cars = trainModels.Select((n, i) => Place(FindModel(models, n), parent, $"Car_{i}", rail[0], Quaternion.identity, 1f)).ToArray();
            var train = new SerializedObject(parent.gameObject.AddComponent<BoardTrain>());
            SerializedProperty path = train.FindProperty("path");
            path.arraySize = rail.Length;
            for (int i = 0; i < rail.Length; i++) path.GetArrayElementAtIndex(i).vector3Value = rail[i];
            SerializedProperty list = train.FindProperty("cars");
            list.arraySize = cars.Length;
            for (int i = 0; i < cars.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cars[i];
            train.FindProperty("spacing").floatValue = spacing;
            train.FindProperty("speed").floatValue = speed;
            train.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
