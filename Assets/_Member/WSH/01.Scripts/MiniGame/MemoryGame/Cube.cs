using System;
using UnityEngine;

namespace _Member.WSH._01.Scripts.MiniGame
{
    public class Cube : MonoBehaviour
    {
        MeshRenderer _meshRenderer;

        private void Awake()
        {
            _meshRenderer = GetComponent<MeshRenderer>();
        }

        public void Init(Material color) => _meshRenderer.material = color;
    }
    
    public enum Color // 미니게임 색깔
    {
        Red,
        Orange,
        Yellow,
        Green,
        Blue
    }
}
