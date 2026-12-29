using UnityEngine;

namespace HorseRace.Racing
{
	internal static class SweptBoxContact
	{
		internal static bool TryGetContact(Vector3 fromCenter, Vector3 toCenter, Quaternion bodyRotation, Vector3 fromExtents, Vector3 toExtents, Vector3 boxCenter, Quaternion boxRotation, Vector3 boxExtents, out float fraction)
		{
			fraction = 0f;
			Vector3 offset = fromCenter - boxCenter;
			Vector3 motion = toCenter - fromCenter;
			float enter = 0f;
			float exit = 1f;
			for (int i = 0; i < 3; i++)
			{
				Vector3 vector = Axis(bodyRotation, i);
				Vector3 axis = Axis(boxRotation, i);
				if (!ClipAxis(vector, offset, motion, bodyRotation, fromExtents, toExtents, boxRotation, boxExtents, ref enter, ref exit) || !ClipAxis(axis, offset, motion, bodyRotation, fromExtents, toExtents, boxRotation, boxExtents, ref enter, ref exit))
				{
					return false;
				}
				for (int j = 0; j < 3; j++)
				{
					if (!ClipAxis(Vector3.Cross(vector, Axis(boxRotation, j)), offset, motion, bodyRotation, fromExtents, toExtents, boxRotation, boxExtents, ref enter, ref exit))
					{
						return false;
					}
				}
			}
			fraction = Mathf.Clamp01(enter);
			return true;
		}

		private static bool ClipAxis(Vector3 axis, Vector3 offset, Vector3 motion, Quaternion bodyRotation, Vector3 fromExtents, Vector3 toExtents, Quaternion boxRotation, Vector3 boxExtents, ref float enter, ref float exit)
		{
			if (axis.sqrMagnitude < 1E-06f)
			{
				return true;
			}
			axis.Normalize();
			float num = Vector3.Dot(offset, axis);
			float num2 = Vector3.Dot(motion, axis);
			float num3 = ProjectedRadius(axis, boxRotation, boxExtents);
			float num4 = ProjectedRadius(axis, bodyRotation, fromExtents);
			float num5 = num3 + num4;
			float num6 = ProjectedRadius(axis, bodyRotation, toExtents) - num4;
			if (ClipTime(num - num5, num2 - num6, ref enter, ref exit))
			{
				return ClipTime(0f - num - num5, 0f - num2 - num6, ref enter, ref exit);
			}
			return false;
		}

		private static bool ClipTime(float value, float rate, ref float enter, ref float exit)
		{
			if (Mathf.Abs(rate) < 1E-06f)
			{
				return value <= 1E-06f;
			}
			float b = (0f - value) / rate;
			if (rate > 0f)
			{
				exit = Mathf.Min(exit, b);
			}
			else
			{
				enter = Mathf.Max(enter, b);
			}
			if (enter <= exit && exit >= 0f)
			{
				return enter <= 1f;
			}
			return false;
		}

		private static float ProjectedRadius(Vector3 axis, Quaternion rotation, Vector3 extents)
		{
			return Mathf.Abs(Vector3.Dot(axis, Axis(rotation, 0))) * extents.x + Mathf.Abs(Vector3.Dot(axis, Axis(rotation, 1))) * extents.y + Mathf.Abs(Vector3.Dot(axis, Axis(rotation, 2))) * extents.z;
		}

		private static Vector3 Axis(Quaternion rotation, int index)
		{
			return rotation * index switch
			{
				1 => Vector3.up, 
				0 => Vector3.right, 
				_ => Vector3.forward, 
			};
		}
	}
}
