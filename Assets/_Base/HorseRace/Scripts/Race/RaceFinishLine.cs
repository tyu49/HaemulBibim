using UnityEngine;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(40)]
	public class RaceFinishLine : FallingLine
	{
		private RaceFlowController _race;

		internal RaceFlowController BoundRace => _race;

		internal void BindRace(RaceFlowController race)
		{
			if (_race != null && _race != race)
			{
				Debug.LogError("하나의 RaceFinishLine을 여러 경기 관리자가 공유할 수 없습니다.", this);
			}
			else
			{
				_race = race;
			}
		}

		internal void UnbindRace(RaceFlowController race)
		{
			if (_race == race)
			{
				_race = null;
			}
		}

		protected override void LateUpdate()
		{
			if (IsReady && _race != null && _race.isActiveAndEnabled)
			{
				_race.CheckFinishContacts(this);
			}
		}
	}
}
