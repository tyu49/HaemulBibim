using System;
using System.Collections;
using PrimeTween;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

public class Boss : MonoBehaviour
{
    [SerializeField] private Transform[] _moveTrm;

    [SerializeField, Range(0, 100)] private float _gauge;
    
    [SerializeField] private float _speed; // 속도
    [SerializeField] private float _distanceTime; // 가는데 걸리는 시간
    [SerializeField] private float _restTime; // 대기 시간
    [SerializeField] private float _range; // 거리

    [SerializeField] private LayerMask _whatIsPlayer;

    private bool _gameEnd;

    private void Update()
    {
        Collider2D target = Physics2D.OverlapCircle(transform.position, _range, _whatIsPlayer);
        
        if (target != null)
        {
            if (Keyboard.current.tKey.wasPressedThisFrame)
            {
                
            }
        }
    }

    void Move()
    {
        StartCoroutine(MoveCoroutine());
    }

    IEnumerator MoveCoroutine()
    {
        int value = Random.Range(0, _moveTrm.Length);
        _distanceTime = Vector3.Distance(transform.position, _moveTrm[value].position) / _speed;
        Tween.Position(transform, _moveTrm[value].position, _distanceTime);
        yield return new WaitForSeconds(_distanceTime + _restTime);

        if (_gameEnd)
            yield return null;
        else
            Move();
    }
}
