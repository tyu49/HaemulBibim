using System.Collections.Generic;
using UnityEngine;

namespace GGMLib.ObjectPool.Runtime
{
	[CreateAssetMenu(fileName = "PoolManager so", menuName = "Lib/Pool/PoolManager", order = 5)]
	public class PoolManagerSO : ScriptableObject
	{
		public List<PoolItemSO> itemList = new List<PoolItemSO>();

		private Dictionary<PoolItemSO, Pool> _poolDict;

		private Transform _rootTrm;

		public void InitializePool(Transform rootTrm)
		{
			_rootTrm = rootTrm;
			_poolDict = new Dictionary<PoolItemSO, Pool>();
			foreach (PoolItemSO item in itemList)
			{
				Pool value = new Pool(item.prefab.GetComponent<IPoolable>(), _rootTrm, item.initCount);
				_poolDict.Add(item, value);
			}
		}

		public T Pop<T>(PoolItemSO poolItem) where T : IPoolable
		{
			//IL_001d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0023: Expected Obj, but got Unknown
			if ((Object)(object)_rootTrm == (Object)null)
			{
				Debug.LogWarning((object)"풀매니저 초기화가 안된상태입니다. 강제로 만듭니다.");
				GameObject val = new GameObject("PoolMono");
				InitializePool(val.transform);
			}
			if (_poolDict.TryGetValue(poolItem, out var value))
			{
				return (T)value.Pop();
			}
			return default;
		}

		public void Push(IPoolable item)
		{
			if (_poolDict.TryGetValue(item.PoolItem, out var value))
			{
				value.Push(item);
			}
		}
	}
}
