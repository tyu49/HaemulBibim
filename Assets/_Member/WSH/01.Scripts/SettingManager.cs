using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace _Member.WSH._01.Scripts
{
    public class SettingManager : MonoBehaviour
    {
        [SerializeField] private Slider _bgmSlider;
        [SerializeField] private Slider _sfxSlider;

        private bool _onPopup;
        
        private void Awake()
        {
            
        }

        private void Update()
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame &&  !_onPopup)
            {
                transform.GetChild(0).gameObject.gameObject.SetActive(true);
                _onPopup = true;
            }
            else if (Keyboard.current.escapeKey.wasPressedThisFrame && _onPopup)
            {
                transform.GetChild(0).gameObject.gameObject.SetActive(true);
                _onPopup = false;
            }
            
            
        }

        public void OnPopupOffButton()
        {
            _onPopup = false;
        }

        public void OnTitleButton()
        {
            SceneManager.LoadScene("MainMenu");
        }

        public void OnExitButton()
        {
            Application.Quit();
        }
    }
}
