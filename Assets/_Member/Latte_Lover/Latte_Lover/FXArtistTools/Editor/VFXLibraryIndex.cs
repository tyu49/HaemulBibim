using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VFXLibrary.VFXLibrary.Editor
{
    internal enum VFXCategory { Texture, ShaderGraph, Mesh, Material }

    internal sealed class VFXEntry
    {
        internal readonly string Name;
        internal readonly string Path;
        internal readonly string Key;
        internal readonly string TextureKind;
        internal readonly long LocalId;
        private Object cachedAsset;

        internal VFXEntry(string path, string name, string key, long localId = 0, string textureKind = "")
        {
            Path = path;
            Name = name;
            Key = key;
            LocalId = localId;
            TextureKind = textureKind;
        }

        internal Object Load()
        {
            if (cachedAsset != null) return cachedAsset;
            if (LocalId == 0) cachedAsset = AssetDatabase.LoadMainAssetAtPath(Path);
            else
            {
                foreach (Object candidate in AssetDatabase.LoadAllAssetsAtPath(Path))
                {
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate,
                            out string guid, out long id) && id == LocalId)
                    {
                        cachedAsset = candidate;
                        break;
                    }
                }
            }
            return cachedAsset;
        }
    }

    internal static class VFXLibraryIndex
    {
        internal static List<VFXEntry> Build(VFXCategory category, string folder, bool includePackages)
        {
            if (!AssetDatabase.IsValidFolder(folder) ||
                !(folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal)))
                folder = "Assets";
            var roots = new List<string> { folder };
            if (includePackages && AssetDatabase.IsValidFolder("Packages")) roots.Add("Packages");
            string filter = category == VFXCategory.Texture ? "t:Texture" :
                category == VFXCategory.Material ? "t:Material" :
                category == VFXCategory.Mesh ? "t:Mesh" : "";
            var entries = new List<VFXEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets(filter, roots.ToArray()))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) continue;
                if (category == VFXCategory.ShaderGraph)
                {
                    string extension = System.IO.Path.GetExtension(path);
                    if (!extension.Equals(".shadergraph", StringComparison.OrdinalIgnoreCase) &&
                        !extension.Equals(".shadersubgraph", StringComparison.OrdinalIgnoreCase)) continue;
                }
                Type expectedType = category == VFXCategory.Mesh ? typeof(Mesh) :
                    category == VFXCategory.Material ? typeof(Material) : typeof(Texture);
                Type mainType = AssetDatabase.GetMainAssetTypeAtPath(path);
                bool enumerateSubAssets = category == VFXCategory.Mesh ||
                    (category != VFXCategory.ShaderGraph && (mainType == null || !expectedType.IsAssignableFrom(mainType)));
                if (enumerateSubAssets)
                {
                    foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (!expectedType.IsInstanceOfType(asset) || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,
                                out string meshGuid, out long id)) continue;
                        string key = meshGuid + ":" + id;
                        if (seen.Add(key)) entries.Add(new VFXEntry(path, asset.name, key, id,
                            category == VFXCategory.Texture ? "기타" : ""));
                    }
                }
                else
                {
                    string key = guid + ":main";
                    if (!seen.Add(key)) continue;
                    string textureKind = "기타";
                    if (category == VFXCategory.Texture)
                    {
                        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer != null) textureKind = importer.textureType.ToString();
                    }
                    entries.Add(new VFXEntry(path, System.IO.Path.GetFileNameWithoutExtension(path), key,
                        textureKind: textureKind));
                }
            }
            return entries;
        }

        internal static List<VFXEntry> Filter(List<VFXEntry> source, string search, string textureKind,
            bool favoritesOnly, bool favoritesFirst, int sort, Func<string, bool> isFavorite)
        {
            string[] tokens = (search ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var result = source.FindAll(entry =>
            {
                if (favoritesOnly && !isFavorite(entry.Key)) return false;
                if (!string.IsNullOrEmpty(textureKind) && textureKind != "All" &&
                    entry.TextureKind != textureKind) return false;
                foreach (string token in tokens)
                    if (entry.Name.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0 &&
                        entry.Path.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            });
            result.Sort((a, b) =>
            {
                if (favoritesFirst)
                {
                    int favoriteOrder = isFavorite(b.Key).CompareTo(isFavorite(a.Key));
                    if (favoriteOrder != 0) return favoriteOrder;
                }
                int order = StringComparer.OrdinalIgnoreCase.Compare(sort == 1 ? a.Path : a.Name,
                    sort == 1 ? b.Path : b.Name);
                if (order == 0) order = StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
                return order != 0 ? order : StringComparer.Ordinal.Compare(a.Key, b.Key);
            });
            return result;
        }

        internal static int PageCount(int count, int size) { return Math.Max(1, (count + size - 1) / size); }
    }
}
