using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	public sealed class SharkRagdoll : MonoBehaviour
	{
		[SerializeField]
		private HorseRagdollModule.BoneBinding[] _bones;

		private readonly List<Rigidbody> _bodies = new List<Rigidbody>();

		private readonly List<CapsuleCollider> _colliders = new List<CapsuleCollider>();

		private readonly List<CharacterJoint> _joints = new List<CharacterJoint>();

		private SkinnedMeshRenderer[] _renderers;

		private void Awake()
		{
			_renderers = GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			RagdollPhysics.Build(transform, _bones, _bodies, _colliders, _joints);
		}

		internal bool TryLaunch(Vector3 velocity, float tumbleSpeed, float limbSpin)
		{
			if (_bodies.Count < 2)
			{
				return false;
			}
			SkinnedMeshRenderer[] renderers = _renderers;
			for (int i = 0; i < renderers.Length; i++)
			{
				renderers[i].updateWhenOffscreen = true;
			}
			Physics.SyncTransforms();
			RagdollPhysics.Launch(_bodies, _colliders, _joints, velocity, _bodies[0].position, 0f, 1f, tumbleSpeed, limbSpin);
			return true;
		}
	}
}
