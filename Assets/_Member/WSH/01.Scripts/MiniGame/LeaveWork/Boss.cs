using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

public class Boss : MonoBehaviour
{
    [SerializeField] private Transform[] _moveTrm;
    
    private float _speed = 0; // 속도
    private float _distanceTime = 0; // 가는데 걸리는 시간
    private float _restTime; // 대기 시간
    private float _range; // 거리

    private void Awake()
    {
        
    }

    IEnumerator MoveCoroutine()
    {
        int value = Random.Range(0, _moveTrm.Length);

        
        switch (value)
        {
            case 0:
                _distanceTime = Vector3.Distance(transform.position, _moveTrm[value].position) / _speed;
                break;
        }
        
        
        yield return new WaitForSeconds(_distanceTime);
        yield return new WaitForSeconds(_restTime);
    }
}
