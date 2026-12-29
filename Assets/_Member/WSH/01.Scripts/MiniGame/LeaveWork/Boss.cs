using System;
using System.Collections;
using PrimeTween;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

public class Boss : MonoBehaviour
{
    private NavMeshAgent _agent;

    [SerializeField] private Transform[] _moveTrm;

    [SerializeField] private float _distanceTime; // 예상 이동 시간
    [SerializeField] private float _restTime; // 대기 시간
    [SerializeField] private float _range; // 감지 범위

    [SerializeField] private LayerMask _whatIsPlayer;
    [SerializeField] private LayerMask _wallLayer;

    private Player _targetPlayer;

    private bool _gameEnd;
    private bool _isMoving;

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        Move();
    }

    private void Update()
    {
        DetectPlayer();
    }

    private void DetectPlayer()
    {
        Collider[] targets = Physics.OverlapSphere(
            transform.position,
            _range,
            _whatIsPlayer
        );

        _targetPlayer = null;

        foreach (Collider target in targets)
        {
            Player player = target.GetComponentInParent<Player>();

            if (player == null)
                continue;

            Vector3 direction =
                player.transform.position - transform.position;

            float distance = direction.magnitude;

            Ray ray = new Ray(
                transform.position,
                direction.normalized
            );

            // 벽이 플레이어를 가리고 있는지 확인
            if (Physics.Raycast(ray, distance, _wallLayer))
                continue;

            _targetPlayer = player;

            Debug.Log("플레이어 감지!");
            break;
        }
    }

    private void Move()
    {
        if (!_isMoving && !_gameEnd)
        {
            StartCoroutine(MoveCoroutine());
        }
    }

    private IEnumerator MoveCoroutine()
    {
        _isMoving = true;

        int value = Random.Range(0, _moveTrm.Length);

        NavMeshPath path = new NavMeshPath();

        if (_agent.CalculatePath(_moveTrm[value].position, path)
            && path.status == NavMeshPathStatus.PathComplete)
        {
            float distance = 0f;

            for (int i = 1; i < path.corners.Length; i++)
            {
                distance += Vector3.Distance(
                    path.corners[i - 1],
                    path.corners[i]
                );
            }

            _distanceTime = distance / _agent.speed;

            _agent.SetDestination(_moveTrm[value].position);

            // 실제 도착할 때까지 대기
            while (_agent.pathPending ||
                   _agent.remainingDistance > _agent.stoppingDistance)
            {
                if (_gameEnd)
                    yield break;

                yield return null;
            }

            // 도착 후 대기
            yield return new WaitForSeconds(_restTime);
        }

        _isMoving = false;

        if (!_gameEnd)
            Move();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _range);
    }
}
