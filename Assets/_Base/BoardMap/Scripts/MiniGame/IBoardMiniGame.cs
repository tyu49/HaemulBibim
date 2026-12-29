using System;
using System.Collections;

namespace HaemulBibim.Board
{
    /// <summary>라운드 룰렛에 들어가는 미니게임. 보드 씬의 오브젝트가 구현하고, 모두 서버에서만 부른다.</summary>
    public interface IBoardMiniGame
    {
        /// <summary>이 인원(탈락한 사람 제외)으로 할 수 있는지. false면 룰렛에 나오지 않는다.</summary>
        bool CanPlay(int playerCount);

        /// <summary>
        /// 화면을 덮고 씬을 열어 게임을 한 뒤 보드로 돌아온다. 돌아온 다음 finished(clientIds, ranks)를 한 번 부르며,
        /// ranks[i]는 clientIds[i]의 등수(1부터)다. 게임을 열지 못했으면 부르지 않고 끝낸다.
        /// </summary>
        IEnumerator Play(Action<ulong[], int[]> finished);
    }
}
