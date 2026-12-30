using System;
using System.Collections;
using System.Collections.Generic;
using BoardGameRelayLobby;
using HaemulBibim.Tyu.FinalResult;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 결산 씬과 서버를 잇는다. 모두 씬을 연 뒤 순위와 모습을 보내 같은 때에 컷신을 시작하고,
    /// 1등이 고른 춤과 다시하기 투표를 맞춘다. 접속하지 않고 씬만 열면 예시 순위로 재생한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class FinalResultBridge : NetworkBehaviour
    {
        // 로딩 화면이 치워지지 않아도 이 시간(초) 뒤에는 시작한다.
        private const float LoadingLimit = 4f;
        private const float RematchDelay = 0.8f;

        [SerializeField] private CyberConcertCutsceneController cutscene;
        [SerializeField] private CyberConcertStageLayout stage;
        [SerializeField] private FinalNamePlates plates;

        private readonly HashSet<ulong> agreed = new HashSet<ulong>();
        private FinalStanding[] ranked;
        private bool sent, leaving;

        private void OnEnable()
        {
            cutscene.LocalWinnerDancePicked += OnLocalDance;
            cutscene.LocalRematchVoteToggled += OnLocalVote;
        }

        private void OnDisable()
        {
            cutscene.LocalWinnerDancePicked -= OnLocalDance;
            cutscene.LocalRematchVoteToggled -= OnLocalVote;
        }

        private void Start()
        {
            // 보드의 시점 조작이나 미니게임이 마우스를 잡고 있었을 수 있다. 여기는 마우스로만 조작한다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening) StartCoroutine(Play(Sample()));
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            StartCoroutine(SendAfterTimeout());
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null && NetworkManager.SceneManager != null)
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
        }

        // ---------- 시작 ----------

        private void OnLoadCompleted(string loaded, LoadSceneMode _, List<ulong> __, List<ulong> ___)
        {
            if (loaded == gameObject.scene.name) SendStandings();
        }

        private IEnumerator SendAfterTimeout()
        {
            yield return new WaitForSecondsRealtime(NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);
            SendStandings();
        }

        private void SendStandings()
        {
            if (sent || !IsSpawned) return;
            sent = true;
            PlayRpc(FinalStandings.Ranked);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayRpc(FinalStanding[] standings) => StartCoroutine(Play(standings));

        private IEnumerator Play(FinalStanding[] standings)
        {
            ranked = standings;
            if (ranked.Length == 0) ranked = Sample();

            stage.ApplyFormation(ranked.Length);
            var slots = new Transform[ranked.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = i == 0 ? stage.WinnerSlot : stage.LoserSlots[i - 1];
                PlayerLookView.Apply(slots[i].GetComponentInChildren<BoardPlayerMotion>(), ranked[i].Look);
            }
            // 무대는 두 자리부터라서 혼자 테스트할 때는 빈자리의 캐릭터를 치운다.
            if (ranked.Length == 1)
                foreach (Renderer body in stage.LoserSlots[0].GetComponentsInChildren<Renderer>()) Destroy(body);

            cutscene.ConfigureWinnerAuthority(ranked[0].ClientId);

            if (LoadingScreen.Current != null) LoadingScreen.Current.Finish("결과 발표!");
            float limit = Time.realtimeSinceStartup + LoadingLimit;
            while (LoadingScreen.Current != null && Time.realtimeSinceStartup < limit) yield return null;

            cutscene.PlayCutscene();
            plates.Show(slots, ranked);
        }

        // ---------- 1등의 춤 ----------

        private void OnLocalDance(int index, string _)
        {
            if (IsSpawned) RequestDanceRpc(index);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestDanceRpc(int index, RpcParams rpc = default)
        {
            if (!sent || FinalStandings.Ranked.Length == 0 || rpc.Receive.SenderClientId != FinalStandings.Ranked[0].ClientId) return;
            if (Enum.IsDefined(typeof(CyberConcertDanceType), index)) DanceRpc(index);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void DanceRpc(int index)
        {
            // 1등 화면에서는 누르는 순간 이미 추고 있다.
            if (ranked != null && ranked[0].ClientId == NetworkManager.LocalClientId) return;
            cutscene.ApplySyncedWinnerDance(((CyberConcertDanceType)index).ToString(), index);
        }

        // ---------- 다시하기 ----------

        private void OnLocalVote(bool agree)
        {
            if (IsSpawned) VoteRpc(agree);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void VoteRpc(bool agree, RpcParams rpc = default)
        {
            if (leaving) return;
            if (agree) agreed.Add(rpc.Receive.SenderClientId);
            else agreed.Remove(rpc.Receive.SenderClientId);

            int total = NetworkManager.ConnectedClientsIds.Count;
            VoteCountRpc(agreed.Count, total);
            if (agreed.Count < total) return;
            leaving = true;
            StartCoroutine(OpenBoard());
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void VoteCountRpc(int count, int total) => cutscene.SetRematchVoteState(count, total);

        private IEnumerator OpenBoard()
        {
            string board = string.IsNullOrEmpty(FinalStandings.BoardScene) ? RelaySessionManager.GameSceneName : FinalStandings.BoardScene;
            yield return new WaitForSecondsRealtime(RematchDelay);
            while (IsSpawned && NetworkManager.SceneManager.LoadScene(board, LoadSceneMode.Single) != SceneEventProgressStatus.Started)
                yield return new WaitForSecondsRealtime(1f);
        }

        // ---------- 혼자 보기 ----------

        private static FinalStanding[] Sample()
        {
            string[] names = { "해물", "비빔", "초장", "오징어" };
            int[] assets = { 1240, 860, 430, -70 };
            var sample = new FinalStanding[names.Length];
            for (int i = 0; i < sample.Length; i++)
                sample[i] = new FinalStanding
                {
                    ClientId = (ulong)i,
                    Name = new FixedString64Bytes(names[i]),
                    Assets = assets[i],
                    Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i, Accessory = (byte)i }
                };
            return sample;
        }
    }
}
