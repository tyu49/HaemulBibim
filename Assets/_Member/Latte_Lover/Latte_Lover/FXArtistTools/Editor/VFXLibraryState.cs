using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VFXLibrary.VFXLibrary.Editor
{
    [FilePath("UserSettings/FrontierVFXLibrary.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class VFXLibraryState : ScriptableSingleton<VFXLibraryState>
    {
        [SerializeField] internal bool favoritesFirst = true;
        [SerializeField] internal bool favoritesOnly;
        [SerializeField] internal bool includePackages;
        [SerializeField] internal string folderGuid = "";
        [SerializeField] internal int category;
        [SerializeField] internal int sort;
        [SerializeField] internal int pageSize = 50;
        [SerializeField] internal string search = "";
        [SerializeField] internal string textureFilter = "All";
        [SerializeField] private List<string> favorites = new List<string>();
        [NonSerialized] private HashSet<string> favoriteSet;

        internal bool IsFavorite(string key)
        {
            if (favoriteSet == null)
                favoriteSet = new HashSet<string>(favorites, StringComparer.Ordinal);
            return favoriteSet.Contains(key);
        }

        internal void SetFavorite(string key, bool value)
        {
            IsFavorite(key);
            if (value ? favoriteSet.Add(key) : favoriteSet.Remove(key))
            {
                favorites = new List<string>(favoriteSet);
                favorites.Sort(StringComparer.Ordinal);
                Persist();
            }
        }

        internal void Persist() { Save(true); }
    }
}
