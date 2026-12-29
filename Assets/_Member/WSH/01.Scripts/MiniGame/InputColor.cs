using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Member.WSH._01.Scripts.MiniGame
{
    public class InputColor : MonoBehaviour
    {
        [SerializeField] private RememberTest _rememberTest;

        [SerializeField] private Cube[] _cube;
        
        [SerializeField] private int _number;

        [SerializeField] private bool _canInput;

        [SerializeField] private Material _whiteMat;
        [SerializeField] private Color[] _inputColors = new Color[5];
        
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
            
            if (_number >= 5)
            {
                StartCoroutine(CheckColor());
            }
        }

        IEnumerator CheckColor()
        {
            _canInput = false;
            _number = 0;

            bool complete = false;

            for (int i = 0; i < _inputColors.Length; i++)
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
                // RememberTest.CountDown();
            }
            else
            {
                foreach (Cube cube in _cube)
                {
                    cube.Init(_whiteMat);
                    _canInput = true;
                }
            }
        }
    }
}
