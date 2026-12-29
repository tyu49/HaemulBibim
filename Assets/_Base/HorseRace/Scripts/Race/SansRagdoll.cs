using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	public sealed class SansRagdoll : MonoBehaviour
	{
		[SerializeField]
		private HorseRagdollModule.BoneBinding[] _bones;

		private bool _hasCollapsed;

		internal void Collapse()
		{
			if (_hasCollapsed)
			{
				return;
			}
			List<Rigidbody> list = new List<Rigidbody>();
			List<CapsuleCollider> colliders = new List<CapsuleCollider>();
			List<CharacterJoint> joints = new List<CharacterJoint>();
			RagdollPhysics.Build(transform, _bones, list, colliders, joints);
			if (list.Count >= 2)
			{
				_hasCollapsed = true;
				if (TryGetComponent<Animator>(out var component))
				{
					component.enabled = false;
				}
				SkinnedMeshRenderer[] componentsInChildren = GetComponentsInChildren<SkinnedMeshRenderer>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].updateWhenOffscreen = true;
				}
				Physics.SyncTransforms();
				RagdollPhysics.Launch(list, colliders, joints, -transform.forward, list[0].position, 0f, 1f, 0.4f, 0f);
			}
		}
	}
}
