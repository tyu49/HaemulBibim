using UnityEngine;

namespace GGMLib.ObjectPool.Runtime
{
	public abstract class AbstractMonoPoolable : MonoBehaviour, IPoolable
	{
		[field: SerializeField]
		public PoolItemSO PoolItem { get; set; }

		public GameObject GameObject
		{
			get
			{
				if (!((Object)(object)this != (Object)null))
				{
					return null;
				}
				return ((Component)this).gameObject;
			}
		}

		public virtual void ResetItem()
		{
		}
	}
}
