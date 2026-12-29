using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HaemulBibim.HealthWalk
{
    /// <summary>
    /// 미니게임 씬을 겹쳐 여는 동안 보드를 숨긴다.
    /// 보드의 네트워크 오브젝트는 살아 있어야 하므로 오브젝트를 끄지 않고 보이고 들리는 것만 끈다.
    /// </summary>
    public sealed class BoardCurtain
    {
        private readonly List<Behaviour> behaviours = new();
        private readonly List<Renderer> renderers = new();
        private readonly List<Collider> colliders = new();
        private readonly List<AudioSource> sources = new();

        public bool IsClosed { get; private set; }

        /// <summary>keep이 붙은 루트는 그대로 둔다. paused는 추가로 멈출 스크립트다.</summary>
        public void Close(Scene board, GameObject keep, IEnumerable<Behaviour> paused)
        {
            if (IsClosed) return;
            IsClosed = true;
            foreach (Behaviour behaviour in paused) Hide(behaviour);
            foreach (GameObject root in board.GetRootGameObjects())
            {
                if (root == keep || root.TryGetComponent<HaemulBibim.Board.BoardSettingsMenu>(out _)) continue;
                foreach (Behaviour behaviour in root.GetComponentsInChildren<Behaviour>())
                    if (behaviour is Camera or Light or AudioListener or EventSystem or Canvas or Volume or Terrain) Hide(behaviour);
                foreach (Renderer found in root.GetComponentsInChildren<Renderer>())
                {
                    if (!found.enabled) continue;
                    found.enabled = false;
                    renderers.Add(found);
                }
                foreach (Collider found in root.GetComponentsInChildren<Collider>())
                {
                    if (!found.enabled) continue;
                    found.enabled = false;
                    colliders.Add(found);
                }
                foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
                {
                    if (source.mute) continue;
                    source.mute = true;
                    sources.Add(source);
                }
            }
        }

        public void Open()
        {
            if (!IsClosed) return;
            IsClosed = false;
            foreach (Behaviour behaviour in behaviours) if (behaviour != null) behaviour.enabled = true;
            foreach (Renderer found in renderers) if (found != null) found.enabled = true;
            foreach (Collider found in colliders) if (found != null) found.enabled = true;
            foreach (AudioSource source in sources) if (source != null) source.mute = false;
            behaviours.Clear();
            renderers.Clear();
            colliders.Clear();
            sources.Clear();
        }

        private void Hide(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            behaviours.Add(behaviour);
        }
    }
}
