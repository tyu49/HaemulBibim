using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	internal static class RagdollPhysics
	{
		internal static void Build(Transform root, HorseRagdollModule.BoneBinding[] bones, List<Rigidbody> bodies, List<CapsuleCollider> colliders, List<CharacterJoint> joints, IReadOnlyList<CapsuleCollider> fittedColliders = null)
		{
			if (bones == null)
			{
				return;
			}
			Dictionary<Transform, Rigidbody> dictionary = new Dictionary<Transform, Rigidbody>();
			for (int i = 0; i < bones.Length; i++)
			{
				HorseRagdollModule.BoneBinding binding = bones[i];
				if (!(binding.bone == null) && !dictionary.ContainsKey(binding.bone))
				{
					Rigidbody rigidbody = binding.bone.GetComponent<Rigidbody>();
					if (rigidbody == null)
					{
						rigidbody = binding.bone.gameObject.AddComponent<Rigidbody>();
					}
					rigidbody.isKinematic = true;
					rigidbody.detectCollisions = false;
					rigidbody.useGravity = true;
					rigidbody.mass = Mathf.Max(0.01f, binding.mass);
					rigidbody.linearDamping = 0.05f;
					rigidbody.angularDamping = 0.15f;
					rigidbody.maxAngularVelocity = 15f;
					rigidbody.solverIterations = 12;
					rigidbody.solverVelocityIterations = 6;
					rigidbody.interpolation = RigidbodyInterpolation.None;
					CapsuleCollider capsuleCollider = binding.bone.GetComponent<CapsuleCollider>();
					if (capsuleCollider == null)
					{
						capsuleCollider = binding.bone.gameObject.AddComponent<CapsuleCollider>();
					}
					if (fittedColliders == null)
					{
						FitCollider(capsuleCollider, binding);
					}
					else
					{
						CapsuleCollider capsuleCollider2 = fittedColliders[colliders.Count];
						capsuleCollider.center = capsuleCollider2.center;
						capsuleCollider.direction = capsuleCollider2.direction;
						capsuleCollider.height = capsuleCollider2.height;
						capsuleCollider.radius = capsuleCollider2.radius;
					}
					capsuleCollider.enabled = false;
					dictionary.Add(binding.bone, rigidbody);
					bodies.Add(rigidbody);
					colliders.Add(capsuleCollider);
				}
			}
			foreach (Rigidbody body in bodies)
			{
				if (!(body == bodies[0]))
				{
					Rigidbody value = bodies[0];
					Transform parent = body.transform.parent;
					while (parent != null && parent != root && !dictionary.TryGetValue(parent, out value))
					{
						value = bodies[0];
						parent = parent.parent;
					}
					CharacterJoint characterJoint = body.GetComponent<CharacterJoint>();
					if (characterJoint == null)
					{
						characterJoint = body.gameObject.AddComponent<CharacterJoint>();
					}
					characterJoint.connectedBody = value;
					characterJoint.anchor = Vector3.zero;
					characterJoint.axis = Vector3.up;
					characterJoint.swingAxis = Vector3.right;
					characterJoint.lowTwistLimit = new SoftJointLimit
					{
						limit = -25f
					};
					characterJoint.highTwistLimit = new SoftJointLimit
					{
						limit = 25f
					};
					characterJoint.swing1Limit = new SoftJointLimit
					{
						limit = 45f
					};
					characterJoint.swing2Limit = new SoftJointLimit
					{
						limit = 35f
					};
					characterJoint.enableCollision = false;
					characterJoint.enablePreprocessing = false;
					characterJoint.enableProjection = true;
					characterJoint.projectionDistance = 0.1f;
					characterJoint.projectionAngle = 15f;
					joints.Add(characterJoint);
				}
			}
		}

		private static void FitCollider(CapsuleCollider collider, HorseRagdollModule.BoneBinding binding)
		{
			Vector3 vector = ((binding.end != null) ? binding.bone.InverseTransformPoint(binding.end.position) : binding.bone.InverseTransformVector(binding.bone.up * 0.3f));
			Vector3 lossyScale = binding.bone.lossyScale;
			lossyScale = new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
			int num = ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.y))) ? 1 : 0);
			if (Mathf.Abs(vector.z) > Mathf.Abs(vector[num]))
			{
				num = 2;
			}
			float b = Mathf.Max(lossyScale[(num + 1) % 3], lossyScale[(num + 2) % 3]);
			collider.direction = num;
			collider.radius = Mathf.Max(0.01f, binding.radius) / Mathf.Max(0.0001f, b);
			collider.height = Mathf.Max(collider.radius * 2f, Mathf.Abs(vector[num]));
			collider.center = vector * 0.5f;
		}

		internal static void Launch(IReadOnlyList<Rigidbody> bodies, IReadOnlyList<Collider> colliders, IReadOnlyList<CharacterJoint> joints, Vector3 velocity, Vector3 center, float explosionVelocity, float explosionRadius, float tumbleSpeed, float limbSpin)
		{
			foreach (CharacterJoint joint in joints)
			{
				joint.autoConfigureConnectedAnchor = false;
				joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(joint.transform.position);
			}
			foreach (Collider collider in colliders)
			{
				collider.enabled = true;
			}
			Vector3 massCenter = GetMassCenter(bodies, out var _);
			Vector3 vector = RandomTumbleAxis() * Mathf.Max(0f, tumbleSpeed);
			float num = Mathf.Max(0f, limbSpin);
			float maxAngularVelocity = Mathf.Max(15f, (Mathf.Max(0f, tumbleSpeed) + num) * 2f);
			foreach (Rigidbody body in bodies)
			{
				body.detectCollisions = true;
				body.isKinematic = false;
				body.interpolation = RigidbodyInterpolation.Interpolate;
				body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				body.maxAngularVelocity = maxAngularVelocity;
				body.angularDamping = 0.05f;
				body.linearVelocity = velocity + Vector3.Cross(vector, body.worldCenterOfMass - massCenter);
				body.angularVelocity = vector + Random.insideUnitSphere * num;
				body.AddExplosionForce(explosionVelocity, center, explosionRadius, 1f, ForceMode.VelocityChange);
			}
			for (int i = 0; i < colliders.Count; i++)
			{
				for (int j = i + 1; j < colliders.Count; j++)
				{
					Physics.IgnoreCollision(colliders[i], colliders[j], ignore: true);
				}
			}
		}

		internal static Vector3 GetMassCenter(IReadOnlyList<Rigidbody> bodies, out Vector3 averageVelocity)
		{
			Vector3 zero = Vector3.zero;
			averageVelocity = Vector3.zero;
			float num = 0f;
			foreach (Rigidbody body in bodies)
			{
				zero += body.worldCenterOfMass * body.mass;
				averageVelocity += body.linearVelocity * body.mass;
				num += body.mass;
			}
			averageVelocity /= num;
			return zero / num;
		}

		internal static Vector3 RandomTumbleAxis()
		{
			return new Vector3(RandomSignedAxis(), RandomSignedAxis(), RandomSignedAxis()).normalized;
		}

		private static float RandomSignedAxis()
		{
			return Random.Range(0.4f, 1f) * ((Random.value < 0.5f) ? (-1f) : 1f);
		}
	}
}
