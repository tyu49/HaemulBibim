using UnityEngine;

namespace GGMLib.Helpers
{
	public static class TransformExtensions
	{
		public static T TryGetComponentInChildren<T>(this Transform parent) where T : Component
		{
			foreach (Transform item in parent.transform)
			{
				if (item.TryGetComponent<T>(out var component))
				{
					return component;
				}
			}
			return null;
		}
	}
}
