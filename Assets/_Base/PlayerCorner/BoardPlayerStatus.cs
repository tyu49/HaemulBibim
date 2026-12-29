using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 보드 위 플레이어의 돈과 스탯. 값은 서버만 바꾼다.
    /// 돈은 모두에게 보이고, 스탯은 주인에게만 보내므로 다른 사람의 컴퓨터에는 값 자체가 없다.
    /// 칸 이벤트나 미니게임은 서버에서 AddMoney와 AddStat을 부르면 된다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardPlayerStatus : NetworkBehaviour
    {
        internal struct PublicPlayer : INetworkSerializable, IEquatable<PublicPlayer>
        {
            public ulong ClientId;
            public int Amount, Salary, Laps, Promotions;
            public KHGCareerCatalog.Career Job;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref ClientId);
                serializer.SerializeValue(ref Amount);
                serializer.SerializeValue(ref Job);
                serializer.SerializeValue(ref Salary);
                serializer.SerializeValue(ref Laps);
                serializer.SerializeValue(ref Promotions);
            }

            public bool Equals(PublicPlayer other) => ClientId == other.ClientId && Amount == other.Amount &&
                Job == other.Job && Salary == other.Salary && Laps == other.Laps && Promotions == other.Promotions;
        }

        [Tooltip("시작할 때 가진 돈. 1이 1만이다 (MoneyFormatter와 같은 단위).")]
        [SerializeField] private int startMoney = 100;
        [Tooltip("시작할 때 스탯 네 가지의 값")]
        [SerializeField] private int startStat;

        [SerializeField] private bool useCareers;
        public bool UseCareers => useCareers;
        internal enum Selection : byte { None, Job, Stat }
        internal readonly NetworkVariable<Selection> Selecting = new();

        private readonly Dictionary<ulong, PlayerStats> serverStats = new Dictionary<ulong, PlayerStats>();
        private NetworkList<PublicPlayer> profiles;

        /// <summary>돈, 직업 또는 내 스탯이 바뀌었다.</summary>
        public event Action Changed;

        /// <summary>내 스탯. 다른 사람의 스탯은 알 수 없다.</summary>
        public PlayerStats MyStats { get; private set; }

        private void Awake()
        {
            profiles = new NetworkList<PublicPlayer>();
            MyStats = StartStats;
        }

        public override void OnDestroy()
        {
            profiles?.Dispose();
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            profiles.OnListChanged += OnProfileChanged;
            RequestMyStatsRpc();
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            profiles.OnListChanged -= OnProfileChanged;
            serverStats.Clear();
        }

        public int GetMoney(ulong clientId)
        {
            int index = IndexOf(clientId);
            return index < 0 ? startMoney : profiles[index].Amount;
        }

        // ---------- 서버 전용 ----------

        /// <summary>벌거나 잃은 금액을 아이템 효과(황금 돼지, 감봉, 보험증)로 고친다.</summary>
        public Func<ulong, int, int> AdjustMoney { get; set; }

        /// <summary>칸 이벤트나 미니게임으로 벌거나 잃은 돈. 아이템 효과가 적용된다.</summary>
        public void AddMoney(ulong clientId, int amount)
        {
            if (AdjustMoney != null && CheckServer()) amount = AdjustMoney(clientId, amount);
            Transfer(clientId, amount);
        }

        /// <summary>물건값, 예금, 대출처럼 아이템 효과를 받지 않는 돈</summary>
        public void Transfer(ulong clientId, int amount)
        {
            if (amount != 0) SetMoney(clientId, GetMoney(clientId) + amount);
        }

        public void SetMoney(ulong clientId, int amount)
        {
            if (!CheckServer()) return;
            var entry = ProfileOf(clientId);
            entry.Amount = amount;
            Store(entry);
        }

        internal PublicPlayer ProfileOf(ulong id)
        {
            int index = IndexOf(id);
            return index < 0 ? new PublicPlayer { ClientId = id, Amount = startMoney } : profiles[index];
        }

        internal void SetCareer(ulong id, KHGCareerCatalog.Career job, int salary, int laps, int promotions)
        {
            if (!CheckServer() || !useCareers) return;
            var entry = ProfileOf(id);
            entry.Job = job;
            entry.Salary = salary;
            entry.Laps = laps;
            entry.Promotions = promotions;
            Store(entry);
        }

        private void Store(PublicPlayer entry)
        {
            ulong clientId = entry.ClientId;
            int index = IndexOf(clientId);
            if (index < 0) profiles.Add(entry);
            else profiles[index] = entry;
        }

        public void AddStat(ulong clientId, StatType type, int amount)
        {
            if (CheckServer()) SetStat(clientId, type, StatsOf(clientId)[type] + amount);
        }

        public void SetStat(ulong clientId, StatType type, int value)
        {
            if (!CheckServer()) return;
            PlayerStats stats = StatsOf(clientId);
            stats[type] = useCareers ? Mathf.Clamp(value, 0, KHGStats.Maximum) : value;
            serverStats[clientId] = stats;
            SendStats(clientId);
        }

        private bool CheckServer()
        {
            if (IsSpawned && IsServer) return true;
            Debug.LogWarning("돈과 스탯은 게임에 접속한 뒤 서버에서만 바꿀 수 있습니다.", this);
            return false;
        }

        // ---------- 통신 ----------

        // 씬을 늦게 불러온 사람도 자기 값을 받도록 준비된 쪽이 먼저 묻는다.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestMyStatsRpc(RpcParams rpc = default) => SendStats(rpc.Receive.SenderClientId);

        private void SendStats(ulong clientId) =>
            ReceiveMyStatsRpc(StatsOf(clientId), RpcTarget.Single(clientId, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams)]
        private void ReceiveMyStatsRpc(PlayerStats stats, RpcParams rpc)
        {
            MyStats = stats;
            Changed?.Invoke();
        }

        private PlayerStats StartStats => new PlayerStats
            { Health = startStat, Strength = startStat, Intelligence = startStat, Luck = startStat };

        internal PlayerStats StatsOf(ulong clientId) =>
            serverStats.TryGetValue(clientId, out PlayerStats stats) ? stats : StartStats;

        private int IndexOf(ulong clientId)
        {
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].ClientId == clientId) return i;
            return -1;
        }

        private void OnProfileChanged(NetworkListEvent<PublicPlayer> _) => Changed?.Invoke();
    }
}
