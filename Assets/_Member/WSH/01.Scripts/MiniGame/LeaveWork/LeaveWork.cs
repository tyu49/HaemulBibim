using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Member.WSH._01.Scripts.MiniGame
{
    public class LeaveWork : MonoBehaviour
    {
        [SerializeField] private Transform _arrivePoint;
        [SerializeField] private Vector2 _arriveRange;
    
        [SerializeField, Range(0, 100)] private float _gauge;
    
        [SerializeField] private LayerMask _whatIsPlayer;
        
        private void Update()
        {
            if (_arrivePoint == null)
                return;
            
            Collider2D arrive = Physics2D.OverlapBox(_arrivePoint.position, _arriveRange, 0,_whatIsPlayer);
            
            if (arrive != null)
            {
                if (Keyboard.current.tKey.wasPressedThisFrame)
                {
                    _gauge++;
                }
            }
        }
    }
}
