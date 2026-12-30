using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HaemulBibim.Tyu.MiniGame.Dummy
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DummyMiniGameController : NetworkBehaviour, ISceneMiniGame
    {
        [SerializeField, Min(0f)] private float autoFinishSeconds = 3f;
        [SerializeField] private bool allowManualFinishKey = true;

        private readonly List<ulong> participantIds = new List<ulong>();
        private ulong[] resultClientIds;
        private int[] resultRanks;
        private float elapsedSeconds;
        private bool isFinished;

        public override void OnNetworkSpawn()
        {
            ResetState();
            if (!IsServer) return;

            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
                participantIds.Add(clientId);

            Debug.Log($"[DummyMiniGame] 입장 완료 (서버, 참가자 {participantIds.Count}명)");
        }

        public override void OnNetworkDespawn()
        {
            Debug.Log("[DummyMiniGame] 퇴장(Despawn)");
            ResetState();
        }

        private void Start()
        {
            // 네트워크 없이 씬만 단독으로 열어 테스트할 때의 로그
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                Debug.Log("[DummyMiniGame] 오프라인 단독 실행 입장 (Space로 퇴장 테스트)");
            }
        }

        private void Update()
        {
            if (isFinished) return;

            bool isOnline = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (allowManualFinishKey && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                if (isOnline)
                    RequestFinishRpc();
                else
                    FinishOffline();
                return;
            }

            if (autoFinishSeconds <= 0f) return;

            if (isOnline)
            {
                if (!IsServer) return;
                elapsedSeconds += Time.unscaledDeltaTime;
                if (elapsedSeconds >= autoFinishSeconds)
                    FinishOnServer();
            }
            else
            {
                elapsedSeconds += Time.unscaledDeltaTime;
                if (elapsedSeconds >= autoFinishSeconds)
                    FinishOffline();
            }
        }

        public bool TryGetRanks(out ulong[] clientIds, out int[] ranks)
        {
            if (!isFinished || resultClientIds == null || resultRanks == null)
            {
                clientIds = null;
                ranks = null;
                return false;
            }

            clientIds = resultClientIds;
            ranks = resultRanks;
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestFinishRpc()
        {
            if (isFinished) return;
            FinishOnServer();
        }

        private void FinishOnServer()
        {
            if (isFinished) return;

            int count = participantIds.Count;
            resultClientIds = new ulong[count];
            resultRanks = new int[count];
            for (int i = 0; i < count; i++)
            {
                resultClientIds[i] = participantIds[i];
                resultRanks[i] = i + 1;
            }

            isFinished = true;
            Debug.Log($"[DummyMiniGame] 종료 처리 완료 (순위 반환 준비됨, 인원 {count}명)");
        }

        private void FinishOffline()
        {
            isFinished = true;
            Debug.Log("[DummyMiniGame] 오프라인 종료 처리 완료");
        }

        private void ResetState()
        {
            participantIds.Clear();
            resultClientIds = null;
            resultRanks = null;
            elapsedSeconds = 0f;
            isFinished = false;
        }
    }
}
