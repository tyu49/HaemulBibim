using System.Collections.Generic;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BombPassNetworkSync : NetworkBehaviour
    {
        [SerializeField] private BombPassGameController controller;
        [SerializeField] private float movementSendInterval = 0.05f;

        public readonly NetworkVariable<int> NetPhase = new NetworkVariable<int>((int)BombPassPhase.Idle);
        public readonly NetworkVariable<int> NetCurrentRound = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> NetTotalRounds = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> NetBombHolderId = new NetworkVariable<int>(BombPassMatchRules.InvalidParticipantId);
        public readonly NetworkVariable<float> NetBombRemaining = new NetworkVariable<float>(10f);
        public readonly NetworkVariable<float> NetPhaseRemaining = new NetworkVariable<float>(3f);
        public readonly NetworkVariable<int> NetPlayerCount = new NetworkVariable<int>(0);

        private readonly Dictionary<int, ulong> slotToClientId = new Dictionary<int, ulong>();
        private int localSlotId = BombPassMatchRules.InvalidParticipantId;
        private float sendTimer;
        private bool matchInitialized;

        public bool IsNetworkActive => IsSpawned && NetworkManager != null && NetworkManager.IsListening;
        public int LocalSlotId => localSlotId;

        /// <summary>서버에서만. 자리 번호의 주인이다.</summary>
        public ulong ClientOf(int slotId) => slotToClientId[slotId];

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<BombPassGameController>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            NetPhase.OnValueChanged += OnNetStateChanged;
            NetCurrentRound.OnValueChanged += OnNetStateChanged;
            NetBombHolderId.OnValueChanged += OnNetHolderChanged;

            if (controller != null)
                controller.BindNetworkSync(this);
        }

        public override void OnNetworkDespawn()
        {
            NetPhase.OnValueChanged -= OnNetStateChanged;
            NetCurrentRound.OnValueChanged -= OnNetStateChanged;
            NetBombHolderId.OnValueChanged -= OnNetHolderChanged;
            base.OnNetworkDespawn();
        }

        public void BeginServerMatch(IReadOnlyList<ulong> clientIds, IReadOnlyList<string> displayNames, IReadOnlyList<PlayerLook> looks)
        {
            if (!IsServer || controller == null)
                return;

            slotToClientId.Clear();
            int count = clientIds.Count;
            ulong[] idArray = new ulong[count];
            FixedString64Bytes[] nameArray = new FixedString64Bytes[count];
            byte[] bodies = new byte[count];
            byte[] eyes = new byte[count];
            byte[] accessories = new byte[count];
            byte[] outfits = new byte[count];

            for (int i = 0; i < count; i++)
            {
                slotToClientId[i] = clientIds[i];
                idArray[i] = clientIds[i];
                nameArray[i] = new FixedString64Bytes(displayNames != null && i < displayNames.Count ? displayNames[i] : $"플레이어 {i + 1}");

                PlayerLook look = looks != null && i < looks.Count ? looks[i] : default;
                bodies[i] = look.Body;
                eyes[i] = look.Eyes;
                accessories[i] = look.Accessory;
                outfits[i] = look.Outfit;
            }

            NetPlayerCount.Value = count;
            matchInitialized = true;
            SetupMatchClientRpc(idArray, nameArray, bodies, eyes, accessories, outfits);
        }

        public void PushServerState(BombPassPhase phase, int round, int totalRounds, int holderId, float bombRem, float phaseRem)
        {
            if (!IsServer)
                return;

            NetPhase.Value = (int)phase;
            NetCurrentRound.Value = round;
            NetTotalRounds.Value = totalRounds;
            NetBombHolderId.Value = holderId;
            NetBombRemaining.Value = bombRem;
            NetPhaseRemaining.Value = phaseRem;
        }

        public void NotifyBombPassed(int fromSlot, int toSlot, Vector3 knockbackDir)
        {
            if (!IsServer)
                return;

            BombPassedClientRpc(fromSlot, toSlot, knockbackDir);
        }

        public void NotifyEliminated(int slotId, int rank, BombPassDeathEffectType deathEffectType, int lastPasserSlotId = BombPassMatchRules.InvalidParticipantId)
        {
            if (!IsServer)
                return;

            EliminatedClientRpc(slotId, rank, (int)deathEffectType, lastPasserSlotId);
        }

        public void NotifyMatchFinished(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            if (!IsServer || rankings == null)
                return;

            int count = rankings.Count;
            int[] ids = new int[count];
            FixedString64Bytes[] names = new FixedString64Bytes[count];
            int[] rankArr = new int[count];
            int[] rounds = new int[count];

            for (int i = 0; i < count; i++)
            {
                ids[i] = rankings[i].ParticipantId;
                names[i] = new FixedString64Bytes(rankings[i].DisplayName ?? string.Empty);
                rankArr[i] = rankings[i].Rank;
                rounds[i] = rankings[i].EliminatedRound;
            }

            MatchFinishedClientRpc(ids, names, rankArr, rounds);
        }

        public void SubmitLocalMovement(int slotId, Vector3 position, float yaw, BombPassGait gait)
        {
            if (!IsNetworkActive || slotId != localSlotId)
                return;

            sendTimer += Time.deltaTime;
            if (sendTimer < Mathf.Max(0.02f, movementSendInterval))
                return;

            sendTimer = 0f;
            SubmitMovementServerRpc(slotId, position, yaw, gait);
        }

        public void RequestSlap(int slotId)
        {
            if (!IsNetworkActive || slotId != localSlotId)
                return;

            RequestSlapServerRpc(slotId);
        }

        public void RequestRestart(int requestedCount)
        {
            if (!IsNetworkActive)
                return;

            RequestRestartServerRpc(requestedCount);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitMovementServerRpc(int slotId, Vector3 position, float yaw, BombPassGait gait, RpcParams rpc = default)
        {
            if (!slotToClientId.TryGetValue(slotId, out ulong ownerId) || ownerId != rpc.Receive.SenderClientId)
                return;

            if (controller == null)
                return;

            BombPassParticipant participant = controller.GetParticipant(slotId);
            if (participant == null || !participant.IsAlive || participant.IsPhysicsFree)
                return;

            // 서버 쪽 위치 동기화 (폭탄 거리 판정 정확도 보장)
            if (rpc.Receive.SenderClientId != NetworkManager.LocalClientId)
            {
                participant.ApplyRemoteState(position, yaw, gait);
            }

            BroadcastMovementClientRpc(slotId, position, yaw, gait, rpc.Receive.SenderClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastMovementClientRpc(int slotId, Vector3 position, float yaw, BombPassGait gait, ulong senderClientId)
        {
            if (controller == null || NetworkManager.LocalClientId == senderClientId)
                return;

            BombPassParticipant participant = controller.GetParticipant(slotId);
            if (participant == null || !participant.IsAlive || participant.IsPhysicsFree)
                return;

            participant.ApplyRemoteState(position, yaw, gait);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSlapServerRpc(int slotId, RpcParams rpc = default)
        {
            if (!slotToClientId.TryGetValue(slotId, out ulong ownerId) || ownerId != rpc.Receive.SenderClientId)
                return;

            if (controller == null)
                return;

            if (!controller.TryExecuteSlapOnServer(slotId))
                return;

            PlaySlapClientRpc(slotId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestRestartServerRpc(int requestedCount, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId || controller == null)
                return;

            controller.StartMatch(requestedCount);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SetupMatchClientRpc(
            ulong[] clientIds,
            FixedString64Bytes[] names,
            byte[] bodies,
            byte[] eyes,
            byte[] accessories,
            byte[] outfits)
        {
            if (controller == null)
                return;

            int count = clientIds.Length;
            var nameList = new List<string>(count);
            var lookList = new List<PlayerLook>(count);
            localSlotId = BombPassMatchRules.InvalidParticipantId;

            for (int i = 0; i < count; i++)
            {
                nameList.Add(names[i].ToString());
                lookList.Add(new PlayerLook
                {
                    Body = bodies[i],
                    Eyes = eyes[i],
                    Accessory = accessories[i],
                    Outfit = outfits[i]
                });

                if (clientIds[i] == NetworkManager.LocalClientId)
                    localSlotId = i;
            }

            controller.SetupParticipantsFromNetwork(count, nameList, lookList, localSlotId);
            matchInitialized = true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlaySlapClientRpc(int slotId)
        {
            BombPassParticipant participant = controller != null ? controller.GetParticipant(slotId) : null;
            participant?.TriggerSlap();
            controller?.NotifySlapSwing(slotId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BombPassedClientRpc(int fromSlot, int toSlot, Vector3 knockbackDir)
        {
            controller?.ApplyNetworkBombPassed(fromSlot, toSlot, knockbackDir);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void EliminatedClientRpc(int slotId, int rank, int deathEffectType, int lastPasserSlotId)
        {
            controller?.ApplyNetworkEliminated(slotId, rank, (BombPassDeathEffectType)deathEffectType, lastPasserSlotId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void MatchFinishedClientRpc(int[] ids, FixedString64Bytes[] names, int[] ranks, int[] rounds)
        {
            var entries = new List<BombPassRankingEntry>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
                entries.Add(new BombPassRankingEntry(ids[i], names[i].ToString(), ranks[i], rounds[i]));

            controller?.ApplyNetworkMatchFinished(entries);
        }

        private void OnNetStateChanged(int _, int __)
        {
            if (matchInitialized)
                controller?.NotifyNetworkStateChanged();
        }

        private void OnNetHolderChanged(int _, int newHolderId)
        {
            if (matchInitialized)
                controller?.SyncBombVisualsFromNetwork(newHolderId);
        }
    }
}
