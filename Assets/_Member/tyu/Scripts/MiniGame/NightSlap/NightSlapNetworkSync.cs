using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NightSlapNetworkSync : NetworkBehaviour
    {
        [SerializeField] private NightSlapGameController controller;
        [SerializeField] private float movementSendInterval = 0.05f;

        public readonly NetworkVariable<int> NetPhase = new NetworkVariable<int>((int)NightSlapPhase.Idle);
        public readonly NetworkVariable<int> NetCurrentTurn = new NetworkVariable<int>(1);
        public readonly NetworkVariable<float> NetPhaseRemaining = new NetworkVariable<float>(0f);

        private readonly Dictionary<int, ulong> slotToClientId = new Dictionary<int, ulong>();
        private int localSlotId = NightSlapMatchRules.InvalidSlotId;
        private float sendTimer;

        public bool IsNetworkActive => IsSpawned && NetworkManager != null && NetworkManager.IsListening;
        public int LocalSlotId => localSlotId;

        public ulong ClientOf(int slotId) => slotToClientId.TryGetValue(slotId, out ulong id) ? id : ulong.MaxValue;

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<NightSlapGameController>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            NetPhase.OnValueChanged += OnNetPhaseChanged;
            if (controller != null)
                controller.BindNetworkSync(this);
        }

        public override void OnNetworkDespawn()
        {
            NetPhase.OnValueChanged -= OnNetPhaseChanged;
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

            SetupMatchClientRpc(idArray, nameArray, bodies, eyes, accessories, outfits);
        }

        public void PushServerState(NightSlapPhase phase, int turn, float remaining)
        {
            if (!IsServer)
                return;

            NetPhase.Value = (int)phase;
            NetCurrentTurn.Value = turn;
            NetPhaseRemaining.Value = remaining;
        }

        public void SubmitLocalMovement(int slotId, Vector3 position, float yaw, bool running)
        {
            if (!IsNetworkActive || slotId != localSlotId)
                return;

            sendTimer += Time.deltaTime;
            if (sendTimer < Mathf.Max(0.02f, movementSendInterval))
                return;

            sendTimer = 0f;
            SubmitMovementServerRpc(slotId, position, yaw, running);
        }

        public void RequestSlap(int slotId)
        {
            if (!IsNetworkActive || slotId != localSlotId)
                return;

            RequestSlapServerRpc(slotId);
        }

        public void BroadcastEmotes(byte[] emoteIndices)
        {
            if (!IsServer || emoteIndices == null)
                return;

            PlayEmotesClientRpc(emoteIndices);
        }

        public void NotifyKnockedOut(int attackerSlotId, int targetSlotId, Vector3 launchDirection)
        {
            if (!IsServer)
                return;

            KnockedOutClientRpc(attackerSlotId, targetSlotId, launchDirection);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void KnockedOutClientRpc(int attackerSlotId, int targetSlotId, Vector3 launchDirection)
        {
            controller?.ApplyKnockOutVisual(attackerSlotId, targetSlotId, launchDirection);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayEmotesClientRpc(byte[] emoteIndices)
        {
            controller?.ApplyEmotes(emoteIndices);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        private void SubmitMovementServerRpc(int slotId, Vector3 position, float yaw, bool running, RpcParams rpc = default)
        {
            if (!slotToClientId.TryGetValue(slotId, out ulong ownerId) || ownerId != rpc.Receive.SenderClientId)
                return;

            if (controller == null)
                return;

            NightSlapParticipant participant = controller.GetParticipant(slotId);
            if (participant == null || participant.IsKnockedOut)
                return;

            if (rpc.Receive.SenderClientId != NetworkManager.LocalClientId)
                participant.ApplyRemoteState(position, yaw, running);

            BroadcastMovementClientRpc(slotId, position, yaw, running, rpc.Receive.SenderClientId);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void BroadcastMovementClientRpc(int slotId, Vector3 position, float yaw, bool running, ulong senderClientId)
        {
            if (controller == null || NetworkManager.LocalClientId == senderClientId)
                return;

            NightSlapParticipant participant = controller.GetParticipant(slotId);
            if (participant == null || participant.IsKnockedOut)
                return;

            participant.ApplyRemoteState(position, yaw, running);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSlapServerRpc(int slotId, RpcParams rpc = default)
        {
            if (!slotToClientId.TryGetValue(slotId, out ulong ownerId) || ownerId != rpc.Receive.SenderClientId)
                return;

            if (controller == null || !controller.TryExecuteSlapOnServer(slotId))
                return;

            PlaySlapClientRpc(slotId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlaySlapClientRpc(int slotId)
        {
            controller?.PlaySlapVisual(slotId);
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
            localSlotId = NightSlapMatchRules.InvalidSlotId;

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

                if (NetworkManager != null && clientIds[i] == NetworkManager.LocalClientId)
                    localSlotId = i;
            }

            controller.SetupParticipantsFromNetwork(count, nameList, lookList, localSlotId);
        }

        private void OnNetPhaseChanged(int previous, int current)
        {
            controller?.ApplyPhaseVisuals((NightSlapPhase)current);
        }
    }
}
