using System.Collections.Generic;
using UnityEngine;

namespace GGMLib.ObjectPool.Runtime
{
	public class Pool
	{
		private readonly Stack<IPoolable> _pool;

		private readonly Transform _parent;

		private readonly GameObject _prefab;

		public Pool(IPoolable poolable, Transform parent, int initCount)
		{
			_pool = new Stack<IPoolable>();
			_parent = parent;
			_prefab = poolable.GameObject;
			for (int i = 0; i < initCount; i++)
			{
				GameObject val = Object.Instantiate<GameObject>(_prefab, _parent);
				val.SetActive(false);
				IPoolable component = val.GetComponent<IPoolable>();
				_pool.Push(component);
			}
		}

		public IPoolable Pop()
		{
			IPoolable poolable;
			if (_pool.Count == 0)
			{
				poolable = Object.Instantiate<GameObject>(_prefab, _parent).GetComponent<IPoolable>();
			}
			else
			{
				poolable = _pool.Pop();
				poolable.GameObject.SetActive(true);
			}
			poolable.ResetItem();
			return poolable;
		}

		public void Push(IPoolable item)
		{
			item.GameObject.SetActive(false);
			_pool.Push(item);
		}
	}
}
