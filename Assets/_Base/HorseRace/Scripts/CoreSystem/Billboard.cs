using UnityEngine;

namespace HorseRace.Racing.CoreSystem
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(100)]
	public sealed class Billboard : MonoBehaviour
	{
		private enum FacingMode
		{
			ScreenAligned,
			FaceCamera,
			YAxisLocked
		}

		private const float MinDirectionSqrMagnitude = 1E-08f;

		private static readonly Quaternion ReverseFacing = Quaternion.Euler(0f, 180f, 0f);

		[SerializeField]
		[Tooltip("화면과 나란하게 유지하거나, 카메라 위치를 바라보거나, 월드 Y축으로만 회전합니다.")]
		private FacingMode _mode;

		[SerializeField]
		[Tooltip("오브젝트의 앞면이 로컬 +Z 방향이면 켜세요. 기본 앞면은 로컬 -Z 방향입니다.")]
		private bool _flipFacing;

		private void LateUpdate()
		{
			Camera main = Camera.main;
			if (main == null)
			{
				return;
			}
			Transform transform = main.transform;
			Quaternion quaternion = transform.rotation;
			if (_mode != FacingMode.ScreenAligned)
			{
				Vector3 vector = base.transform.position - transform.position;
				Vector3 vector2 = transform.up;
				if (_mode == FacingMode.YAxisLocked)
				{
					vector.y = 0f;
					vector2 = Vector3.up;
				}
				if (vector.sqrMagnitude < 1E-08f)
				{
					return;
				}
				vector.Normalize();
				if (Vector3.Cross(vector, vector2).sqrMagnitude < 1E-08f)
				{
					vector2 = Vector3.Cross(vector, transform.right);
				}
				quaternion = Quaternion.LookRotation(vector, vector2);
			}
			base.transform.rotation = (_flipFacing ? (quaternion * ReverseFacing) : quaternion);
		}
	}
}
