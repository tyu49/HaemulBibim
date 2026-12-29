using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace _Member.WSH._01.Scripts.MiniGame
{
    public class RememberTest : MonoBehaviour
    {
        [SerializeField] private Cube _cube;
        
        [SerializeField] private Player[] _grades;

        [SerializeField] private int _playerCount;
        [SerializeField] private int _currentCount;
        [field:SerializeField] public int[] CubeCount { get; private set; }

        [field:SerializeField] public int Level { get; private set; }
        
        [SerializeField] private float _xPosition;
        [SerializeField] private float[] _xPositions;

        [Header("Colors")]
        public Color[] colors;
        public Material[] orgColors = new Material[5];

        private void Awake()
        {
            SettingCube();
        }

        public void SettingCube()
        {
            foreach (Transform child in transform)
            {
                if(child.TryGetComponent(out Cube cube))
                    Destroy(child.gameObject);
            }
            
            colors = new Color[CubeCount[Level]];
            _xPosition = _xPositions[Level];
            
            for (int i = 0; i < CubeCount[Level]; i++)
            {
                int value = Random.Range(0, 5);
                
                switch (value)
                {
                    case 0:
                        colors[i] = Color.Red;
                        break;
                    case 1:
                        colors[i] = Color.Orange;
                        break;
                    case 2:
                        colors[i] = Color.Yellow;
                        break;
                    case 3:
                        colors[i] = Color.Green;
                        break;
                    case 4:
                        colors[i] = Color.Blue;
                        break;
                }
                
                Cube cube = Instantiate(_cube, transform);
                cube.transform.position = new Vector3(_xPosition,transform.position.y,transform.position.z);
                cube.Init(orgColors[value]);
                
                _xPosition++;
            }
        }

        public void Setting(int playerCount)
        {
            _currentCount = 0;
            _playerCount = playerCount;
            _grades = new Player[playerCount];
        }

        public void LevelUp()
        {
            Level++;
            SettingCube();
        }

        public void CountDown(Player player)
        {
            _grades[_currentCount] = player;
            _currentCount++;

            if (_currentCount >= _playerCount)
            {
                GameOver();
            }
        }

        void GameOver()
        {
            
        }
    }
}
