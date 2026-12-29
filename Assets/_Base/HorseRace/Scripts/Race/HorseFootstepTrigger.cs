using System;
using System.Collections.Generic;
using GGMLib.EventSystem;
using GGMLib.ObjectPool.Runtime;
using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(30)]
	[RequireComponent(typeof(Animator))]
	[DisallowMultipleComponent]
	public sealed class HorseFootstepTrigger : MonoBehaviour
	{
		[Serializable]
		public enum FootSide
		{
			Left,
			Right,
			FrontLeft,
			FrontRight
		}

		[SerializeField]
		private Transform _rearLeftFoot;

		[SerializeField]
		private Transform _rearRightFoot;

		[SerializeField]
		private Transform _frontLeftFoot;

		[SerializeField]
		private Transform _frontRightFoot;

		[SerializeField]
		private PoolManagerSO _poolManager;

		[SerializeField]
		[Tooltip("PooledFootstepParticle이 붙은 ParticleSystem 프리팹의 풀 항목입니다.")]
		private PoolItemSO _particleItem;

		[SerializeField]
		private GameEventChannelSO _soundChannel;

		[SerializeField]
		private SoundClipSO _footstepSound;

		private readonly List<Transform> _pendingFootsteps = new List<Transform>();

		private void Start()
		{
			if (_footstepSound != null)
			{
				_footstepSound.PreloadAudio();
			}
		}

		public void PlayFootstep(FootSide footSide)
		{
			if (!isActiveAndEnabled || footSide < FootSide.Left || footSide > FootSide.FrontRight)
			{
				return;
			}
			if (_soundChannel != null && _footstepSound != null)
			{
				_soundChannel.RaiseEvent(new PlaySoundEvent(_footstepSound));
			}
			if (!(_poolManager == null) && !(_particleItem == null))
			{
				Transform transform = footSide switch
				{
					FootSide.Left => _rearLeftFoot, 
					FootSide.Right => _rearRightFoot, 
					FootSide.FrontLeft => _frontLeftFoot, 
					FootSide.FrontRight => _frontRightFoot, 
					_ => null, 
				};
				if (transform != null)
				{
					_pendingFootsteps.Add(transform);
				}
			}
		}

		private void LateUpdate()
		{
			if (_pendingFootsteps.Count == 0)
			{
				return;
			}
			GameObject gameObject = ((_particleItem != null) ? _particleItem.prefab : null);
			if (_poolManager != null && gameObject != null && gameObject.GetComponent<IPoolable>() is PooledFootstepParticle)
			{
				foreach (Transform pendingFootstep in _pendingFootsteps)
				{
					if (!(pendingFootstep == null))
					{
						PooledFootstepParticle pooledFootstepParticle = _poolManager.Pop<PooledFootstepParticle>(_particleItem);
						if (pooledFootstepParticle == null)
						{
							break;
						}
						pooledFootstepParticle.PoolItem = _particleItem;
						pooledFootstepParticle.Play(_poolManager, pendingFootstep.position, gameObject.transform.rotation);
					}
				}
			}
			_pendingFootsteps.Clear();
		}

		private void OnDisable()
		{
			_pendingFootsteps.Clear();
		}
	}
}
