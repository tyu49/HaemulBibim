using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Member.WSH._01.Scripts.MiniGame
{
    public class InputColor : MonoBehaviour
    {
        [SerializeField] private RememberTest _rememberTest;

        [SerializeField] private Cube _cubePrefab;
        
        [SerializeField] private Cube[] _cube;

        [SerializeField] private Transform _center;
        
        [SerializeField] private int _number;

        [SerializeField] private bool _canInput;

        [SerializeField] private Material _whiteMat;
        [SerializeField] private Color[] _inputColors;

        private void Start()
        {
            SettingCube();
        }

        private void Update()
        {
            if (!_canInput)
                return;
            
            if (Keyboard.current.digit1Key.wasPressedThisFrame)
            {
                _inputColors[_number] = Color.Red;
                _cube[_number].Init(_rememberTest.orgColors[0]);
                _number++;
            }
            else if (Keyboard.current.digit2Key.wasPressedThisFrame)
            {
                _inputColors[_number] = Color.Orange;
                _cube[_number].Init(_rememberTest.orgColors[1]);
                _number++;
            }
            else if (Keyboard.current.digit3Key.wasPressedThisFrame)
            {
                _inputColors[_number] = Color.Yellow;
                _cube[_number].Init(_rememberTest.orgColors[2]);
                _number++;
            }
            else if (Keyboard.current.digit4Key.wasPressedThisFrame)
            {
                _inputColors[_number] = Color.Green;
                _cube[_number].Init(_rememberTest.orgColors[3]);
                _number++;
            }
            else if (Keyboard.current.digit5Key.wasPressedThisFrame)
            {
                _inputColors[_number] = Color.Blue;
                _cube[_number].Init(_rememberTest.orgColors[4]);
                _number++;
            }
            
            if (_number >= _rememberTest.CubeCount[_rememberTest.Level])
            {
                StartCoroutine(CheckColor());
            }
        }

        public void SettingCube()
        {
            _cube = new Cube[_rememberTest.CubeCount[_rememberTest.Level]];
            
            for (int i = 0; i < _rememberTest.CubeCount[_rememberTest.Level]; i++)
            {
                _cube[i] = Instantiate(_cubePrefab, transform);
            }

            AllWhite();
            
            if (_rememberTest.CubeCount[_rememberTest.Level] <= 0 || _rememberTest.CubeCount[_rememberTest.Level] > _cube.Length)
                return;

            float spacing = 4.2f / (_rememberTest.CubeCount[_rememberTest.Level] - 1);

            for (int i = 0; i < _rememberTest.CubeCount[_rememberTest.Level]; i++)
            {
                float offset = (i - (_rememberTest.CubeCount[_rememberTest.Level] - 1) / 2f) * spacing;

                _cube[i].transform.position = _center.position + _center.right * offset;
            }
        }

        IEnumerator CheckColor()
        {
            _canInput = false;
            _number = 0;

            bool complete = false;

            for (int i = 0; i < _rememberTest.CubeCount[_rememberTest.Level]; i++)
            {
                if (_rememberTest.colors[i] == _inputColors[i])
                    complete = true;
                else
                {
                    complete = false;
                    break;
                }
            }
            yield return new WaitForSeconds(0.5f);

            if (complete)
            {
                AllReset();

                if (_rememberTest.Level >= 3)
                {
                    Debug.Log(1);
                }
                else
                {
                    _rememberTest.LevelUp();
                    _inputColors = new Color[_rememberTest.CubeCount[_rememberTest.Level]];
                    SettingCube();
                }
            }
            else
            {
                AllWhite();
            }
        }
        
        void AllReset()
        {
            for (int i = 0; i < _cube.Length; i++)
            {
                Destroy(_cube[i].gameObject);
            }
        }
        
        void AllWhite()
        {
            foreach (Cube cube in _cube)
            {
                cube.Init(_whiteMat);
                _canInput = true;
            }
        }
    }
}
