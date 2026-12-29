using GGMLib.ObjectPool.Runtime;
using UnityEngine;

namespace HorseRace.Racing
{
	[RequireComponent(typeof(ParticleSystem))]
	[DisallowMultipleComponent]
	public sealed class PooledFootstepParticle : AbstractMonoPoolable
	{
		private ParticleSystem _particles;

		private PoolManagerSO _returnPool;

		private void Awake()
		{
			_particles = GetComponent<ParticleSystem>();
			ParticleSystem[] componentsInChildren = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				ParticleSystem.MainModule main = componentsInChildren[i].main;
				main.playOnAwake = false;
				main.loop = false;
				main.stopAction = ParticleSystemStopAction.None;
			}
		}

		internal void Play(PoolManagerSO pool, Vector3 position, Quaternion rotation)
		{
			transform.SetPositionAndRotation(position, rotation);
			gameObject.SetActive(value: true);
			_particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			_returnPool = pool;
			_particles.Play(withChildren: true);
		}

		private void LateUpdate()
		{
			if (!(_returnPool == null) && !_particles.IsAlive(withChildren: true))
			{
				PoolManagerSO returnPool = _returnPool;
				_returnPool = null;
				returnPool.Push(this);
			}
		}
	}
}
