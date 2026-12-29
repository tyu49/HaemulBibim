using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	public class RaceRankingUI : MonoBehaviour
	{
		private sealed class Row
		{
			public HorseLapRunner Runner;

			public RectTransform Rect;

			public int Rank;

			public Tween Move;
		}

		[SerializeField]
		private TextMeshProUGUI[] _labels;

		[SerializeField]
		[Min(0.01f)]
		private float _swapDuration = 0.28f;

		private readonly List<Row> _rows = new List<Row>();

		private Vector2[] _positions;

		internal void Initialize(RaceFlowController.HorseEntry[] horses)
		{
			if (_labels == null)
			{
				return;
			}
			List<RaceFlowController.HorseEntry> list = new List<RaceFlowController.HorseEntry>();
			if (horses != null)
			{
				foreach (RaceFlowController.HorseEntry horseEntry in horses)
				{
					if (horseEntry != null && horseEntry.runner != null)
					{
						list.Add(horseEntry);
					}
				}
			}
			list.Sort((RaceFlowController.HorseEntry first, RaceFlowController.HorseEntry second) => first.number.CompareTo(second.number));
			_rows.Clear();
			_positions = new Vector2[_labels.Length];
			int num = 0;
			TextMeshProUGUI[] labels = _labels;
			foreach (TextMeshProUGUI textMeshProUGUI in labels)
			{
				if (!(textMeshProUGUI == null))
				{
					bool flag = num < list.Count;
					textMeshProUGUI.gameObject.SetActive(flag);
					if (flag)
					{
						RaceFlowController.HorseEntry horseEntry2 = list[num];
						textMeshProUGUI.text = $"{horseEntry2.number}번마";
						_positions[num] = textMeshProUGUI.rectTransform.anchoredPosition;
						_rows.Add(new Row
						{
							Runner = horseEntry2.runner,
							Rect = textMeshProUGUI.rectTransform,
							Rank = num
						});
						num++;
					}
				}
			}
		}

		internal void UpdateRanks(HorseLapRunner winner = null)
		{
			if (!isActiveAndEnabled)
			{
				return;
			}
			for (int i = 1; i < _rows.Count; i++)
			{
				Row row = _rows[i];
				int num = i;
				while (num > 0 && IsAhead(row.Runner, _rows[num - 1].Runner, winner))
				{
					_rows[num] = _rows[num - 1];
					num--;
				}
				_rows[num] = row;
			}
			for (int j = 0; j < _rows.Count; j++)
			{
				Row row2 = _rows[j];
				if (row2.Rank != j)
				{
					row2.Rank = j;
					row2.Move.Stop();
					row2.Move = Tween.UIAnchoredPosition(row2.Rect, _positions[j], _swapDuration, Ease.OutCubic);
				}
			}
		}

		private void OnDisable()
		{
			foreach (Row row in _rows)
			{
				row.Move.Stop();
				if (row.Rect != null)
				{
					row.Rect.anchoredPosition = _positions[row.Rank];
				}
			}
		}

		private static bool IsAhead(HorseLapRunner horse, HorseLapRunner other, HorseLapRunner winner)
		{
			if (winner != null && (horse == winner || other == winner))
			{
				if (horse == winner)
				{
					return other != winner;
				}
				return false;
			}
			bool flag = horse != null && horse.isActiveAndEnabled && !horse.IsEliminated;
			bool flag2 = other != null && other.isActiveAndEnabled && !other.IsEliminated;
			if (flag != flag2)
			{
				return flag;
			}
			if (flag)
			{
				return horse.RacePosition > other.RacePosition;
			}
			return false;
		}
	}
}
