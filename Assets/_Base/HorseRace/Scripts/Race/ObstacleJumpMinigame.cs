using System.Collections.Generic;
using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(20)]
	[DisallowMultipleComponent]
	public sealed class ObstacleJumpMinigame : MonoBehaviour
	{
		private sealed class Entrant
		{
			public HorseLapRunner Runner;

			public HorseRagdollModule Ragdoll;

			public float GroundHeight;

			public float PreviousDistanceToFinish;

			public float DistanceToFinish;

			public float JumpHeight;

			public bool IsJumping;
		}

		private sealed class Obstacle
		{
			public Transform Transform;

			public float DistanceFromFinish;

			public bool HasRolledTrip;

			public Entrant TripTarget;
		}

		private const float JumpRange = 7f;

		private const float TripDistance = 2.5f;

		private const float ObstacleHeight = 0.8f;

		private const float ObstacleDepth = 0.75f;

		private const float LaneMargin = 1f;

		private const float FinishClearance = 10f;

		[SerializeField]
		[Range(0f, 100f)]
		private float _tripChancePercent = 20f;

		[SerializeField]
		[Min(0.1f)]
		private float _spawnInterval = 3.25f;

		[SerializeField]
		[Min(0.1f)]
		private float _obstacleSpeed = 17f;

		[SerializeField]
		[Tooltip("장애물 외형 프리팹입니다. 바닥 기준 피벗과 프리팹의 크기를 사용합니다. 비어 있으면 기본 큐브가 나옵니다.")]
		private GameObject _obstaclePrefab;

		[SerializeField]
		[Tooltip("기본 큐브에 적용하는 머티리얼입니다.")]
		private Material _obstacleMaterial;

		[SerializeField]
		private AnimParamSO _jumpState;

		[SerializeField]
		private SoundClipSO _jumpSound;

		[SerializeField]
		private GameObject _sansPrefab;

		[SerializeField]
		private Transform _sansSpawnPoint;

		[SerializeField]
		private SansDialogueUI _sansDialogue;

		private readonly List<Entrant> _entrants = new List<Entrant>();

		private readonly List<Obstacle> _obstacles = new List<Obstacle>();

		private readonly Stack<Obstacle> _availableObstacles = new Stack<Obstacle>();

		private readonly List<Entrant> _tripCandidates = new List<Entrant>();

		private Transform _preparedSans;

		private Vector3 _forward;

		private Vector3 _spawnPosition;

		private float _trackWidth;

		private float _timeUntilSpawn;

		internal Transform Sans { get; private set; }

		internal void PrepareSans()
		{
			EndRound();
			_preparedSans = CreateSans();
			if (_preparedSans != null)
			{
				_preparedSans.gameObject.SetActive(value: false);
			}
		}

		internal void PrepareFirstObstacle()
		{
			if (_obstaclePrefab != null && _availableObstacles.Count == 0)
			{
				RecycleObstacle(CreateObstacle());
			}
		}

		internal void BeginRound(RaceFlowController.HorseEntry[] entries, Vector3 finishCenter)
		{
			for (int i = 0; i < entries.Length; i++)
			{
				HorseLapRunner horseLapRunner = entries[i]?.runner;
				if (IsRacing(horseLapRunner))
				{
					_entrants.Add(new Entrant
					{
						Runner = horseLapRunner,
						Ragdoll = horseLapRunner.GetComponent<HorseRagdollModule>(),
						GroundHeight = horseLapRunner.MovementRoot.position.y
					});
				}
			}
			if (_entrants.Count == 0)
			{
				return;
			}
			Transform movementRoot = _entrants[0].Runner.MovementRoot;
			_forward = Vector3.ProjectOnPlane(movementRoot.forward, Vector3.up).normalized;
			Vector3 vector = Vector3.Cross(Vector3.up, _forward);
			Vector3 position = movementRoot.position;
			float num = 0f;
			float num2 = 0f;
			foreach (Entrant entrant in _entrants)
			{
				float b = Vector3.Dot(entrant.Runner.MovementRoot.position - position, vector);
				num = Mathf.Min(num, b);
				num2 = Mathf.Max(num2, b);
			}
			Vector3 vector2 = position + vector * ((num + num2) * 0.5f);
			_spawnPosition = vector2 + _forward * Vector3.Dot(finishCenter - vector2, _forward);
			_trackWidth = num2 - num + 2f;
			foreach (Entrant entrant2 in _entrants)
			{
				entrant2.DistanceToFinish = GetDistanceToFinish(entrant2);
			}
			_timeUntilSpawn = 0f;
			Sans = ((_preparedSans != null) ? _preparedSans : CreateSans());
			_preparedSans = null;
			if (Sans != null)
			{
				Sans.gameObject.SetActive(value: true);
			}
			if (_sansDialogue != null)
			{
				_sansDialogue.Play();
			}
		}

		private Transform CreateSans()
		{
			if (!(_sansPrefab != null) || !(_sansSpawnPoint != null))
			{
				return null;
			}
			return Object.Instantiate(_sansPrefab, _sansSpawnPoint.position, _sansSpawnPoint.rotation, transform).transform;
		}

		private float GetDistanceToFinish(Entrant entrant)
		{
			return Vector3.Dot(_spawnPosition - entrant.Runner.MovementRoot.position, _forward);
		}

		private void LateUpdate()
		{
			if (_entrants.Count == 0)
			{
				return;
			}
			float num = float.PositiveInfinity;
			foreach (Entrant entrant in _entrants)
			{
				if (IsRacing(entrant.Runner))
				{
					entrant.PreviousDistanceToFinish = entrant.DistanceToFinish;
					entrant.DistanceToFinish = GetDistanceToFinish(entrant);
					entrant.JumpHeight = 0f;
					num = Mathf.Min(num, entrant.DistanceToFinish);
				}
			}
			float travel = Mathf.Max(0.1f, _obstacleSpeed) * Time.deltaTime;
			int num2 = 0;
			while (num2 < _obstacles.Count)
			{
				Obstacle obstacle = _obstacles[num2];
				bool flag = AdvanceObstacle(obstacle, travel, num);
				if (_entrants.Count == 0)
				{
					return;
				}
				if (flag)
				{
					num2++;
					continue;
				}
				RecycleObstacle(obstacle);
				_obstacles.RemoveAt(num2);
			}
			foreach (Entrant entrant2 in _entrants)
			{
				if (IsRacing(entrant2.Runner))
				{
					SetHeight(entrant2, entrant2.JumpHeight);
				}
			}
			_timeUntilSpawn -= Time.deltaTime;
			if (_timeUntilSpawn <= 0f && num > 17f && !float.IsPositiveInfinity(num))
			{
				SpawnObstacle();
			}
		}

		private bool AdvanceObstacle(Obstacle obstacle, float travel, float leaderDistance)
		{
			float distanceFromFinish = obstacle.DistanceFromFinish;
			obstacle.DistanceFromFinish += travel;
			obstacle.Transform.position = _spawnPosition - _forward * obstacle.DistanceFromFinish;
			if (obstacle.DistanceFromFinish < 10f)
			{
				return true;
			}
			if (!obstacle.HasRolledTrip && leaderDistance - obstacle.DistanceFromFinish <= 7f)
			{
				obstacle.HasRolledTrip = true;
				if (RollTrip())
				{
					obstacle.TripTarget = PickTripTarget(distanceFromFinish);
				}
			}
			else if (obstacle.TripTarget != null && !IsRacing(obstacle.TripTarget.Runner))
			{
				obstacle.TripTarget = PickTripTarget(distanceFromFinish);
			}
			bool flag = false;
			foreach (Entrant entrant in _entrants)
			{
				if (!IsRacing(entrant.Runner))
				{
					continue;
				}
				float num = entrant.DistanceToFinish - obstacle.DistanceFromFinish;
				flag |= num > -7f;
				if (entrant == obstacle.TripTarget && num <= 2.5f)
				{
					obstacle.TripTarget = null;
					SetHeight(entrant, 0.68f, playJumpSound: false);
					entrant.Ragdoll.Launch(new Vector3(0f, 0.5f, 0f), 0.6f, 0f, 1f, 4f, 1f, 8f, 0.3f);
					if (_entrants.Count == 0)
					{
						return false;
					}
				}
				else
				{
					float num2 = Mathf.Clamp01((7f - num) / 14f);
					float num3 = ((entrant == obstacle.TripTarget) ? 0.8f : 1.6f);
					entrant.JumpHeight = Mathf.Max(entrant.JumpHeight, 4f * num3 * num2 * (1f - num2));
				}
			}
			return flag;
		}

		private void SpawnObstacle()
		{
			Obstacle obstacle = ((_availableObstacles.Count > 0) ? _availableObstacles.Pop() : CreateObstacle());
			obstacle.DistanceFromFinish = 0f;
			obstacle.HasRolledTrip = false;
			obstacle.Transform.SetPositionAndRotation(_spawnPosition, Quaternion.LookRotation(_forward));
			obstacle.Transform.gameObject.SetActive(value: true);
			_obstacles.Add(obstacle);
			_timeUntilSpawn = Mathf.Max(0.1f, _spawnInterval);
		}

		private Obstacle CreateObstacle()
		{
			Transform transform = new GameObject("Hurdle").transform;
			transform.SetParent(base.transform, worldPositionStays: false);
			CreateObstacleVisual(transform);
			return new Obstacle
			{
				Transform = transform
			};
		}

		private void CreateObstacleVisual(Transform parent)
		{
			GameObject gameObject;
			if (_obstaclePrefab != null)
			{
				gameObject = Object.Instantiate(_obstaclePrefab, parent, worldPositionStays: false);
			}
			else
			{
				gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
				gameObject.transform.SetParent(parent, worldPositionStays: false);
				gameObject.transform.localPosition = Vector3.up * 0.4f;
				gameObject.transform.localScale = new Vector3(_trackWidth, 0.8f, 0.75f);
				if (_obstacleMaterial != null)
				{
					gameObject.GetComponent<Renderer>().sharedMaterial = _obstacleMaterial;
				}
			}
			Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].enabled = false;
			}
			Rigidbody[] componentsInChildren2 = gameObject.GetComponentsInChildren<Rigidbody>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				componentsInChildren2[i].isKinematic = true;
			}
		}

		private bool RollTrip()
		{
			float num = _tripChancePercent * 0.01f;
			if (num > 0f)
			{
				if (!(num >= 1f))
				{
					return RaceClock.Value(RaceClock.HurdleStream) < num;
				}
				return true;
			}
			return false;
		}

		private Entrant PickTripTarget(float previousObstacleDistance)
		{
			_tripCandidates.Clear();
			foreach (Entrant entrant in _entrants)
			{
				if (IsRacing(entrant.Runner) && entrant.Ragdoll != null && entrant.Ragdoll.CanRagdoll && entrant.PreviousDistanceToFinish - previousObstacleDistance > 2.5f)
				{
					_tripCandidates.Add(entrant);
				}
			}
			if (_tripCandidates.Count <= 0)
			{
				return null;
			}
			return _tripCandidates[RaceClock.Range(RaceClock.HurdleStream, 0, _tripCandidates.Count)];
		}

		private static bool IsRacing(HorseLapRunner runner)
		{
			if (runner != null && runner.isActiveAndEnabled && runner.IsRunning && !runner.HasFinished)
			{
				return !runner.IsEliminated;
			}
			return false;
		}

		private void SetHeight(Entrant entrant, float offset, bool playJumpSound = true)
		{
			Transform movementRoot = entrant.Runner.MovementRoot;
			Vector3 position = movementRoot.position;
			float num = entrant.GroundHeight + offset;
			if (position.y != num)
			{
				position.y = num;
				movementRoot.position = position;
			}
			bool flag = offset > 0f;
			if (entrant.IsJumping == flag)
			{
				return;
			}
			entrant.IsJumping = flag;
			if (flag & playJumpSound)
			{
				entrant.Runner.BoundRace?.PlaySound(_jumpSound);
			}
			if (!(_jumpState == null))
			{
				if (flag)
				{
					entrant.Runner.TryPlayRunningAnimation(_jumpState);
				}
				else
				{
					entrant.Runner.RestoreRunningAnimation();
				}
			}
		}

		private void RecycleObstacle(Obstacle obstacle)
		{
			if (!(obstacle.Transform == null))
			{
				obstacle.TripTarget = null;
				obstacle.Transform.gameObject.SetActive(value: false);
				_availableObstacles.Push(obstacle);
			}
		}

		internal void CollapseSans()
		{
			if (Sans != null && Sans.TryGetComponent<SansRagdoll>(out var component))
			{
				component.Collapse();
			}
		}

		internal void EndRound(bool keepSans = false)
		{
			if (_sansDialogue != null)
			{
				_sansDialogue.StopPlayback();
			}
			foreach (Obstacle obstacle in _obstacles)
			{
				RecycleObstacle(obstacle);
			}
			_obstacles.Clear();
			Obstacle result;
			while (_availableObstacles.TryPop(out result))
			{
				if (result.Transform != null)
				{
					Object.Destroy(result.Transform.gameObject);
				}
			}
			foreach (Entrant entrant in _entrants)
			{
				if (entrant.Runner != null && !entrant.Runner.IsEliminated)
				{
					SetHeight(entrant, 0f);
				}
			}
			_entrants.Clear();
			_tripCandidates.Clear();
			if (_preparedSans != null)
			{
				Object.Destroy(_preparedSans.gameObject);
				_preparedSans = null;
			}
			if (!keepSans && Sans != null)
			{
				Sans.gameObject.SetActive(value: false);
				Object.Destroy(Sans.gameObject);
				Sans = null;
			}
		}

		private void OnDisable()
		{
			EndRound();
		}
	}
}
