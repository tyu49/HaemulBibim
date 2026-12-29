using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
	[DefaultExecutionOrder(40)]
	public class FallingLine : MonoBehaviour
	{
		[FormerlySerializedAs("_finishCollider")]
		[SerializeField]
		[Tooltip("라인의 충돌 범위입니다. 말이 달리는 높이와 차선을 덮도록 크기를 지정하세요.")]
		private BoxCollider _lineCollider;

		[SerializeField]
		[Tooltip("라인이 떨어질 때 통과할 지지대 콜라이더입니다.")]
		private Collider[] _supportColliders = Array.Empty<Collider>();

		private Rigidbody _body;

		private RigidbodyConstraints _fallConstraints;

		private bool _hasFallen;

		private Vector3 _restCenter;

		private Quaternion _restRotation;

		private Vector3 _restExtents;

		public bool IsReady
		{
			get
			{
				if (!isActiveAndEnabled || _lineCollider == null || !_lineCollider.enabled || !_lineCollider.gameObject.activeInHierarchy)
				{
					return false;
				}
				Vector3 size = _lineCollider.size;
				if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
				{
					return false;
				}
				Vector3 lossyScale = _lineCollider.transform.lossyScale;
				if (Mathf.Abs(lossyScale.x) > 1E-06f && Mathf.Abs(lossyScale.y) > 1E-06f)
				{
					return Mathf.Abs(lossyScale.z) > 1E-06f;
				}
				return false;
			}
		}

		public Vector3 Center
		{
			get
			{
				if (!_hasFallen)
				{
					return ColliderCenter;
				}
				return _restCenter;
			}
		}

		private Vector3 ColliderCenter
		{
			get
			{
				if (!(_lineCollider != null))
				{
					return transform.position;
				}
				return _lineCollider.transform.TransformPoint(_lineCollider.center);
			}
		}

		protected void Reset()
		{
			_lineCollider = GetComponent<BoxCollider>();
			_lineCollider.isTrigger = false;
			int num = LayerMask.NameToLayer("FallingLine");
			if (num >= 0)
			{
				gameObject.layer = num;
			}
			Rigidbody component = GetComponent<Rigidbody>();
			if (component != null)
			{
				component.isKinematic = true;
				component.useGravity = true;
			}
		}

		protected void Awake()
		{
			if (_lineCollider == null)
			{
				_lineCollider = GetComponent<BoxCollider>();
			}
			_lineCollider.isTrigger = false;
			_body = GetComponent<Rigidbody>();
			if (_body == null)
			{
				_body = gameObject.AddComponent<Rigidbody>();
			}
			_fallConstraints = _body.constraints;
			_body.useGravity = false;
			_body.constraints = RigidbodyConstraints.FreezeAll;
			_body.isKinematic = false;
		}

		protected void OnCollisionEnter(Collision collision)
		{
			if (_hasFallen || !IsReady)
			{
				return;
			}
			if (collision.rigidbody != null && !collision.rigidbody.isKinematic)
			{
				Fall();
				return;
			}
			foreach (HorseLapRunner activeRunner in HorseLapRunner.ActiveRunners)
			{
				if (activeRunner.IsRunning && !activeRunner.IsEliminated && activeRunner.LineContactCollider == collision.collider)
				{
					Fall();
					break;
				}
			}
		}

		protected virtual void LateUpdate()
		{
			if (_hasFallen || !IsReady)
			{
				return;
			}
			foreach (HorseLapRunner activeRunner in HorseLapRunner.ActiveRunners)
			{
				if (activeRunner.IsRunning && !activeRunner.IsEliminated && activeRunner.TryGetLineContact(this, out var _))
				{
					Fall();
					break;
				}
			}
		}

		internal void Fall()
		{
			if (_hasFallen)
			{
				return;
			}
			GetColliderBox(out _restCenter, out _restRotation, out _restExtents);
			_hasFallen = true;
			Collider[] supportColliders = _supportColliders;
			foreach (Collider collider in supportColliders)
			{
				if (collider != null)
				{
					Physics.IgnoreCollision(_lineCollider, collider);
				}
			}
			_body.constraints = _fallConstraints;
			_body.useGravity = true;
			_body.WakeUp();
		}

		private void GetColliderBox(out Vector3 center, out Quaternion rotation, out Vector3 extents)
		{
			Transform transform = _lineCollider.transform;
			Vector3 lossyScale = transform.lossyScale;
			center = ColliderCenter;
			rotation = transform.rotation;
			extents = Vector3.Scale(_lineCollider.size * 0.5f, new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
		}

		internal bool TryGetContact(Vector3 fromCenter, Vector3 toCenter, Quaternion bodyRotation, Vector3 fromExtents, Vector3 toExtents, out float fraction)
		{
			fraction = 0f;
			if (!IsReady)
			{
				return false;
			}
			Vector3 center = _restCenter;
			Quaternion rotation = _restRotation;
			Vector3 extents = _restExtents;
			if (!_hasFallen)
			{
				GetColliderBox(out center, out rotation, out extents);
			}
			return SweptBoxContact.TryGetContact(fromCenter, toCenter, bodyRotation, fromExtents, toExtents, center, rotation, extents, out fraction);
		}

		protected void OnDrawGizmosSelected()
		{
			BoxCollider boxCollider = ((_lineCollider != null) ? _lineCollider : GetComponent<BoxCollider>());
			if (!(boxCollider == null))
			{
				Matrix4x4 matrix = Gizmos.matrix;
				Color color = Gizmos.color;
				Gizmos.matrix = boxCollider.transform.localToWorldMatrix;
				Gizmos.color = Color.yellow;
				Gizmos.DrawWireCube(boxCollider.center, boxCollider.size);
				Gizmos.matrix = matrix;
				Gizmos.color = color;
			}
		}
	}
}
