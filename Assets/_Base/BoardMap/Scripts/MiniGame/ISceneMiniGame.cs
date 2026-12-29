namespace HaemulBibim.Board
{
    /// <summary>씬 안에서 스스로 시작하고 끝나는 미니게임. BoardSceneMiniGame이 씬을 열고 순위가 나올 때까지 기다린다.</summary>
    public interface ISceneMiniGame
    {
        /// <summary>끝났으면 true. ranks[i]는 clientIds[i]의 등수다. 서버에서만 부른다.</summary>
        bool TryGetRanks(out ulong[] clientIds, out int[] ranks);
    }
}
