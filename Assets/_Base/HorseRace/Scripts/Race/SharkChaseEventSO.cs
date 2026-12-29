using System.Collections.Generic;
using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "SharkChase", menuName = "SO/Horse Events/Shark Chase")]
	public sealed class SharkChaseEventSO : HorseEventSO
	{
		[SerializeField]
		[Min(0f)]
		private float _spawnWindow = 10f;

		[SerializeField]
		[Min(0f)]
		private float _followDistance = 5f;

		[SerializeField]
		private float _heightOffset = 2f;

		[SerializeField]
		[Min(0.1f)]
		private float _targetBlendDuration = 1.5f;

		[SerializeField]
		private Vector2 _biteInterval = new Vector2(5f, 10f);

		[SerializeField]
		[Tooltip("상어 모델을 연결합니다. 비어 있으면 테스트 큐브를 사용합니다.")]
		private GameObject _modelPrefab;

		[SerializeField]
		private SoundClipSO _spawnSound;

		[SerializeField]
		private SoundClipSO _biteSound;

		[SerializeField]
		private AnimParamSO _attackState;

		[SerializeField]
		private AnimParamSO _idleState;

		public override HorseEventCategory Category => HorseEventCategory.ExternalEncounter;

		internal float SpawnWindow => Mathf.Max(0f, _spawnWindow);

		internal float FollowDistance => Mathf.Max(0f, _followDistance);

		internal float HeightOffset => _heightOffset;

		internal float TargetBlendDuration => Mathf.Max(0.1f, _targetBlendDuration);

		internal AnimParamSO AttackState => _attackState;

		internal AnimParamSO IdleState => _idleState;

		internal SoundClipSO SpawnSound => _spawnSound;

		internal SoundClipSO BiteSound => _biteSound;

		public override bool CanApply(HorseEffectModule owner)
		{
			return false;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return null;
		}

		internal float NextBiteInterval()
		{
			float num = Mathf.Max(0.1f, Mathf.Min(_biteInterval.x, _biteInterval.y));
			float maxInclusive = Mathf.Max(num, Mathf.Max(_biteInterval.x, _biteInterval.y));
			return RaceClock.Range(RaceClock.SharkStream, num, maxInclusive);
		}

		internal SharkChaseActor Spawn(Transform parent, IReadOnlyList<HorseEffectModule> horses)
		{
			GameObject gameObject = new GameObject("Shark Chase");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.position = Vector3.zero;
			if (_modelPrefab != null)
			{
				Object.Instantiate(_modelPrefab, gameObject.transform, worldPositionStays: false);
			}
			else
			{
				GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
				gameObject2.name = "Shark Placeholder";
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject2.transform.localPosition = Vector3.up;
				gameObject2.transform.localScale = new Vector3(2f, 2f, 4f);
				Collider component = gameObject2.GetComponent<Collider>();
				component.enabled = false;
				Object.Destroy(component);
			}
			SharkChaseActor sharkChaseActor = gameObject.AddComponent<SharkChaseActor>();
			sharkChaseActor.Initialize(this, horses);
			return sharkChaseActor;
		}
	}
}
