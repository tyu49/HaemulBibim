using System;
using System.Collections;
using PrimeTween;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

public class Boss : MonoBehaviour
{
    [SerializeField] private Transform[] _moveTrm;

    [SerializeField] private float _speed; // 속도
    [SerializeField] private float _distanceTime; // 가는데 걸리는 시간
    [SerializeField] private float _restTime; // 대기 시간
    [SerializeField] private float _range; // 감지 범위
    
    [SerializeField] private LayerMask _whatIsPlayer;

    private bool _gameEnd;

    private void Update()
    {
        Collider2D circleTarget = Physics2D.OverlapCircle
            (transform.position, _range, _whatIsPlayer);
        Collider2D boxTarget = Physics2D.OverlapBox
        (transform.position + new Vector3(0, 0, _range / 2),
            new Vector2(_range * 2, _range),90 , _whatIsPlayer);
        
        if (circleTarget != null &&  boxTarget != null && circleTarget == boxTarget)
        {
            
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

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _range);
        
        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(transform.position + new Vector3(0, 0, _range / 2),
            new Vector2(_range * 2, _range));
    }
}
