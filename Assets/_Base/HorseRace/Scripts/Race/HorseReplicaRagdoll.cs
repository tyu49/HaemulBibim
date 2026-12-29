using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorseRace.Racing
{
	internal sealed class HorseReplicaRagdoll
	{
		private readonly Transform _sourceRoot;

		private readonly Vector3 _offset;

		private readonly Dictionary<Transform, Transform> _bones = new Dictionary<Transform, Transform>();

		internal GameObject Root { get; }

		internal List<Rigidbody> Bodies { get; } = new List<Rigidbody>();

		internal List<CapsuleCollider> Colliders { get; } = new List<CapsuleCollider>();

		internal List<CharacterJoint> Joints { get; } = new List<CharacterJoint>();

		internal HorseReplicaRagdoll(Transform sourceRoot, Vector3 offset, SkinnedMeshRenderer[] renderers)
		{
			_sourceRoot = sourceRoot;
			_offset = offset;
			Root = new GameObject("Horse Replica Ragdoll");
			Root.layer = sourceRoot.gameObject.layer;
			if (Root.scene != sourceRoot.gameObject.scene)
			{
				SceneManager.MoveGameObjectToScene(Root, sourceRoot.gameObject.scene);
			}
			Root.transform.SetPositionAndRotation(sourceRoot.position + offset, sourceRoot.rotation);
			Root.transform.localScale = sourceRoot.lossyScale;
			_bones.Add(sourceRoot, Root.transform);
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in renderers)
			{
				if (!(skinnedMeshRenderer == null) && skinnedMeshRenderer.enabled && skinnedMeshRenderer.gameObject.activeInHierarchy && !(skinnedMeshRenderer.sharedMesh == null))
				{
					SkinnedMeshRenderer skinnedMeshRenderer2 = CopyTransform(skinnedMeshRenderer.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
					skinnedMeshRenderer2.sharedMesh = skinnedMeshRenderer.sharedMesh;
					skinnedMeshRenderer2.sharedMaterials = skinnedMeshRenderer.sharedMaterials;
					skinnedMeshRenderer2.renderingLayerMask = skinnedMeshRenderer.renderingLayerMask;
					skinnedMeshRenderer2.shadowCastingMode = skinnedMeshRenderer.shadowCastingMode;
					skinnedMeshRenderer2.receiveShadows = skinnedMeshRenderer.receiveShadows;
					skinnedMeshRenderer2.quality = skinnedMeshRenderer.quality;
					skinnedMeshRenderer2.updateWhenOffscreen = true;
					skinnedMeshRenderer2.rootBone = CopyTransform(skinnedMeshRenderer.rootBone);
					Transform[] bones = skinnedMeshRenderer.bones;
					for (int j = 0; j < bones.Length; j++)
					{
						bones[j] = CopyTransform(bones[j]);
					}
					skinnedMeshRenderer2.bones = bones;
					skinnedMeshRenderer2.localBounds = skinnedMeshRenderer.localBounds;
					for (int k = 0; k < skinnedMeshRenderer.sharedMesh.blendShapeCount; k++)
					{
						skinnedMeshRenderer2.SetBlendShapeWeight(k, skinnedMeshRenderer.GetBlendShapeWeight(k));
					}
					skinnedMeshRenderer.GetPropertyBlock(materialPropertyBlock);
					skinnedMeshRenderer2.SetPropertyBlock(materialPropertyBlock);
				}
			}
		}

		internal Transform CopyTransform(Transform source)
		{
			if (source == null)
			{
				return null;
			}
			if (_bones.TryGetValue(source, out var value))
			{
				return value;
			}
			value = new GameObject(source.name).transform;
			value.gameObject.layer = source.gameObject.layer;
			Transform parent = source.parent;
			if (parent != null && (parent == _sourceRoot || parent.IsChildOf(_sourceRoot)))
			{
				value.SetParent(CopyTransform(parent), worldPositionStays: false);
				value.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
				value.localScale = source.localScale;
			}
			else
			{
				value.SetPositionAndRotation(source.position + _offset, source.rotation);
				value.localScale = source.lossyScale;
				value.SetParent(Root.transform, worldPositionStays: true);
			}
			_bones.Add(source, value);
			return value;
		}
	}
}
