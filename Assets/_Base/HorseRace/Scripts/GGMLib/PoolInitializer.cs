using UnityEngine;

namespace GGMLib.ObjectPool.Runtime
{
	public class PoolInitializer : MonoBehaviour
	{
		[field: SerializeField]
		public PoolManagerSO PoolManagerAsset { get; private set; }

		private void Awake()
		{
			if (Object.FindObjectsByType<PoolInitializer>((FindObjectsSortMode)0).Length <= 1)
			{
				PoolManagerAsset.InitializePool(((Component)this).transform);
				Object.DontDestroyOnLoad((Object)(object)((Component)this).gameObject);
			}
		}
	}
}
