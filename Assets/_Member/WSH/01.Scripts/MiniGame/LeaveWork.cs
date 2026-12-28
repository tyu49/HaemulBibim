using System;
using UnityEngine;

namespace _Member.WSH._01.Scripts.MiniGame
{
    public class LeaveWork : MonoBehaviour
    {
        [SerializeField] private Transform _arrivePoint;
        [SerializeField] private Vector2 _arriveRange;

        [SerializeField] private LayerMask _whatIsPlayer;
        
        private void Update()
        {
            Collider2D arrive = Physics2D.OverlapBox(_arrivePoint.position, _arriveRange, 0,_whatIsPlayer);
            
            if (arrive != null)
            {
                
            }
        }
    }
}
