using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "HorseDuplication", menuName = "SO/Horse Events/Horse Duplication")]
	public sealed class HorseDuplicationEventSO : HorseEventSO
	{
		private sealed class Duplication : Instance
		{
			private readonly HorseLapRunner _runner;

			private readonly HorseLengthModule _length;

			private readonly float _interval;

			private readonly SoundClipSO _spawnSound;

			private HorseReplicaChain _chain;

			private float _elapsed;

			public Duplication(HorseEffectModule owner, HorseDuplicationEventSO definition)
			{
				_runner = owner.Runner;
				_length = owner.GetComponent<HorseLengthModule>();
				_interval = Mathf.Max(0.01f, definition._interval);
				_spawnSound = definition._spawnSound;
			}

			public override void Begin()
			{
				_chain = _runner.gameObject.AddComponent<HorseReplicaChain>();
				_chain.Initialize(_runner, _length);
				_runner.ReplicaChain = _chain;
			}

			public override void Tick(float deltaTime)
			{
				if (!_runner.HasFinished && !(_chain == null))
				{
					_elapsed += deltaTime;
					int num = Mathf.FloorToInt(_elapsed / _interval);
					if (num > _chain.CopyCount)
					{
						_chain.CopyCount = num;
						_runner.BoundRace?.PlaySound(_spawnSound);
					}
				}
			}

			public override void Dispose()
			{
				if (_runner != null && _runner.ReplicaChain == _chain)
				{
					_runner.ReplicaChain = null;
				}
				if (_chain != null)
				{
					_chain.enabled = false;
					Object.Destroy(_chain);
				}
			}
		}

		[SerializeField]
		[Min(0.01f)]
		private float _interval = 2f;

		[SerializeField]
		private SoundClipSO _spawnSound;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override bool CanApply(HorseEffectModule owner)
		{
			if (owner.Runner.ReplicaChain == null && owner.TryGetComponent<HorseLengthModule>(out var component) && component.BodyRenderer != null)
			{
				return component.BodyRenderer.sharedMesh != null;
			}
			return false;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new Duplication(owner, this);
		}
	}
}
