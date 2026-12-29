using System;
using System.Collections.Generic;
using UnityEngine;

namespace GGMLib.EventSystem
{
	[CreateAssetMenu(fileName = "Event channel", menuName = "Lib/EventChannel", order = 10)]
	public class GameEventChannelSO : ScriptableObject
	{
		private Dictionary<Type, Action<GameEvent>> _events = new Dictionary<Type, Action<GameEvent>>();

		private Dictionary<Delegate, Action<GameEvent>> _lookup = new Dictionary<Delegate, Action<GameEvent>>();

		public void AddListener<T>(Action<T> handler) where T : GameEvent
		{
			if (!_lookup.ContainsKey(handler))
			{
				Action<GameEvent> action = (GameEvent evt) =>
				{
					handler(evt as T);
				};
				_lookup[handler] = action;
				Type typeFromHandle = typeof(T);
				if (_events.ContainsKey(typeFromHandle))
				{
					Dictionary<Type, Action<GameEvent>> events = _events;
					Type key = typeFromHandle;
					events[key] = (Action<GameEvent>)Delegate.Combine(events[key], action);
				}
				else
				{
					_events[typeFromHandle] = action;
				}
			}
		}

		public void RemoveListener<T>(Action<T> handler) where T : GameEvent
		{
			Type typeFromHandle = typeof(T);
			if (!_lookup.TryGetValue(handler, out var value))
			{
				return;
			}
			if (_events.TryGetValue(typeFromHandle, out var value2))
			{
				value2 = (Action<GameEvent>)Delegate.Remove(value2, value);
				if (value2 == null)
				{
					_events.Remove(typeFromHandle);
				}
				else
				{
					_events[typeFromHandle] = value2;
				}
			}
			_lookup.Remove(handler);
		}

		public void RaiseEvent(GameEvent evt)
		{
			if (_events.TryGetValue(evt.GetType(), out var value))
			{
				value?.Invoke(evt);
			}
		}

		public void Clear()
		{
			_events.Clear();
			_lookup.Clear();
		}
	}
}
