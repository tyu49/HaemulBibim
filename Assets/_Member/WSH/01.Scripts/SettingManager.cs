using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace _Member.WSH._01.Scripts
{
    public class SettingManager : MonoBehaviour
    {
        [SerializeField] private GameObject settingPanel;
        
        private bool onPopup;

        private void Update()
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame && !onPopup)
            {
                settingPanel.SetActive(true);
                onPopup = true;
            }
            else if (Keyboard.current.escapeKey.wasPressedThisFrame && onPopup)
            {
                OnPopupOffButton();
            }
        }

        public void OnPopupOffButton()
        {
            settingPanel.SetActive(false);
            onPopup = false;
        }
    }
}
