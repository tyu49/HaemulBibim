using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(10)]
	public class HorseLengthModule : MonoBehaviour
	{
		[SerializeField]
		[Min(0.01f)]
		[Tooltip("기본 완주 판정의 앞뒤 전체 길이(월드 m)입니다. 길이 증가 배율만큼 판정 길이도 늘어납니다.")]
		private float _baseBodyLength = 4f;

		[SerializeField]
		[Tooltip("복제 이벤트에서 복제 간격과 맨 앞 복제본의 완주 범위를 측정할 말 몸 메시입니다.")]
		private SkinnedMeshRenderer _bodyRenderer;

		[SerializeField]
		[Tooltip("외형 밖에 있는 후방 이펙트 앵커입니다. 회전은 따르지 않고 길이에 맞춰 앞뒤 위치만 조절합니다.")]
		private Transform[] _lengthAnchors;

		private object _source;

		private Vector3 _originalScale;

		private Transform[] _activeAnchors;

		private Vector3[] _originalAnchorPositions;

		private readonly List<Vector3> _finishVertices = new List<Vector3>();

		public bool HasLengthEffect => _source != null;

		internal SkinnedMeshRenderer BodyRenderer => _bodyRenderer;

		internal Vector3 LengthenedScale => new Vector3(_originalScale.x, _originalScale.y, _originalScale.z * LengthMultiplier);

		public float BaseBodyLength => Mathf.Max(0.01f, _baseBodyLength);

		public float LengthMultiplier { get; private set; } = 1f;

		public float FrontExtension
		{
			get
			{
				if (!HasLengthEffect)
				{
					return 0f;
				}
				return BaseBodyLength * (LengthMultiplier - 1f) * 0.5f;
			}
		}

		internal bool TryGetBakedBodyDepth(Mesh mesh, Matrix4x4 worldFromPose, Vector3 origin, Vector3 forward, out float rear, out float front)
		{
			rear = (front = 0f);
			mesh.GetVertices(_finishVertices);
			if (_finishVertices.Count == 0)
			{
				return false;
			}
			Vector3 rhs = worldFromPose.transpose.MultiplyVector(forward);
			float num = Vector3.Dot(worldFromPose.MultiplyPoint3x4(Vector3.zero) - origin, forward);
			rear = float.PositiveInfinity;
			front = float.NegativeInfinity;
			foreach (Vector3 finishVertex in _finishVertices)
			{
				float b = Vector3.Dot(finishVertex, rhs) + num;
				rear = Mathf.Min(rear, b);
				front = Mathf.Max(front, b);
			}
			return true;
		}

		public bool TryBegin(object source)
		{
			if (source == null || HasLengthEffect || !isActiveAndEnabled)
			{
				return false;
			}
			_source = source;
			_originalScale = transform.localScale;
			_activeAnchors = ((_lengthAnchors != null) ? ((Transform[])_lengthAnchors.Clone()) : new Transform[0]);
			_originalAnchorPositions = new Vector3[_activeAnchors.Length];
			for (int i = 0; i < _activeAnchors.Length; i++)
			{
				if (_activeAnchors[i] != null)
				{
					_originalAnchorPositions[i] = _activeAnchors[i].localPosition;
				}
			}
			LengthMultiplier = 1f;
			return true;
		}

		public bool IsOwnedBy(object source)
		{
			if (_source == source)
			{
				return _source != null;
			}
			return false;
		}

		public void SetLengthMultiplier(object source, float multiplier)
		{
			if (IsOwnedBy(source) && !float.IsNaN(multiplier) && !float.IsInfinity(multiplier))
			{
				LengthMultiplier = Mathf.Max(1f, multiplier);
				ApplyScale();
			}
		}

		private void LateUpdate()
		{
			if (HasLengthEffect)
			{
				ApplyScale();
			}
		}

		private void ApplyScale()
		{
			transform.localScale = LengthenedScale;
			for (int i = 0; i < _activeAnchors.Length; i++)
			{
				if (!(_activeAnchors[i] == null))
				{
					Vector3 localPosition = _originalAnchorPositions[i];
					localPosition.z *= LengthMultiplier;
					_activeAnchors[i].localPosition = localPosition;
				}
			}
		}

		public void End(object source)
		{
			if (!IsOwnedBy(source))
			{
				return;
			}
			transform.localScale = _originalScale;
			for (int i = 0; i < _activeAnchors.Length; i++)
			{
				if (_activeAnchors[i] != null)
				{
					_activeAnchors[i].localPosition = _originalAnchorPositions[i];
				}
			}
			LengthMultiplier = 1f;
			_source = null;
		}

		private void OnDisable()
		{
			if (HasLengthEffect)
			{
				End(_source);
			}
		}
	}
}
