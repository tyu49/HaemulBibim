using BoardGameRelayLobby;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 씬이 바뀌는 동안 화면을 덮는 로딩 화면. 이전 씬에서 켜져 다음 씬이 준비될 때까지 살아 있는다.
    /// 여는 쪽은 Show, 다음 씬은 Current로 진행 상황을 알리고 Finish로 닫는다.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        private const string ResourcePath = "LoadingScreen";
        // 씬 읽기가 차지하는 몫. 나머지는 다른 플레이어를 기다리는 동안 찬다.
        private const float SceneShare = 0.7f;
        private const float FillSpeed = 1.1f, FinishSpeed = 2.4f; // 1초에 차는 비율
        private const float PopTime = 0.42f, LeaveTime = 0.34f;

        [Header("배경")]
        [SerializeField] private RawImage pattern;
        [Tooltip("그림 한 칸의 크기 (기준 해상도 1920x1080의 픽셀)")]
        [SerializeField] private float tileSize = 180f;
        [Tooltip("1초에 오른쪽, 아래쪽으로 각각 흐르는 픽셀")]
        [SerializeField] private float scrollSpeed = 90f;

        [Header("로딩 바")]
        [SerializeField] private RectTransform bar;
        [SerializeField] private RectTransform fill;
        [SerializeField] private RectTransform handle;
        [SerializeField] private LoadingAvatar avatar;

        [Header("글자")]
        [SerializeField] private Text title;
        [SerializeField] private Text percent;

        [Tooltip("다 되면 오른쪽 아래로 빠져나가는 부분")]
        [SerializeField] private RectTransform page;

        private static LoadingScreen current;

        private string sceneName;
        private AsyncOperation sceneLoad;
        private string titleText = "";
        private float target, shown, scroll, dotAge;
        private float finishAge = -1f;

        /// <summary>지금 떠 있는 로딩 화면. 없으면 null</summary>
        public static LoadingScreen Current => current;

        /// <summary>sceneLoad가 null이면 씬은 이미 읽은 것으로 본다. 게임을 처음 켰을 때 쓴다.</summary>
        public static LoadingScreen Show(string sceneName, AsyncOperation sceneLoad, string title = "맵을 불러오는 중")
        {
            if (current == null)
            {
                current = Instantiate(Resources.Load<LoadingScreen>(ResourcePath));
                DontDestroyOnLoad(current.gameObject);
            }
            current.Begin(sceneName, sceneLoad, title);
            return current;
        }

        private void Begin(string nextScene, AsyncOperation load, string newTitle)
        {
            sceneName = nextScene;
            sceneLoad = load;
            shown = 0f;
            target = load == null ? SceneShare : 0f;
            finishAge = -1f;
            page.anchoredPosition = Vector2.zero;
            titleText = newTitle;
            avatar.Wear(MyLook());
            Draw(0f);
        }

        /// <summary>씬을 다 읽은 뒤 다른 플레이어를 기다리는 단계</summary>
        public void ShowWaiting(int loaded, int expected)
        {
            target = Mathf.Max(target, SceneShare + (1f - SceneShare) * loaded / Mathf.Max(1, expected));
            titleText = $"다른 플레이어를 기다리는 중 ({loaded}/{expected})";
        }

        /// <summary>바를 끝까지 채우고 캐릭터가 한 번 튕긴 다음 사라진다.</summary>
        public void Finish(string message = "출발!")
        {
            if (finishAge >= 0f) return;
            target = 1f;
            finishAge = 0f;
            titleText = message;
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        // 불러오는 중에 연결이 끊겨 다른 씬으로 돌아가면 그 화면을 가리지 않는다.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && scene.name != sceneName) Destroy(gameObject);
        }

        private void Update()
        {
            // 씬이 켜지는 순간 화면이 잠깐 멈춰도 배경과 캐릭터가 건너뛰지 않게 한다.
            float step = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);

            if (sceneLoad != null) target = Mathf.Max(target, SceneShare * sceneLoad.progress);

            float before = shown;
            shown = Mathf.MoveTowards(shown, target, step * (finishAge >= 0f ? FinishSpeed : FillSpeed));
            if (finishAge >= 0f && shown >= 1f) Leave(step);

            dotAge += step;
            Draw(step);
            avatar.Tick(step, step > 0f ? (shown - before) / step : 0f);
        }

        private void Leave(float step)
        {
            if (finishAge == 0f) avatar.Pop(PopTime);
            finishAge += step;
            float t = Mathf.Clamp01((finishAge - PopTime) / LeaveTime);
            Vector2 size = ((RectTransform)page.parent).rect.size;
            page.anchoredPosition = new Vector2(size.x, -size.y) * (t * t * t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void Draw(float step)
        {
            // 그림이 오른쪽 아래로 흐르려면 UV는 왼쪽 위로 간다.
            scroll = Mathf.Repeat(scroll + scrollSpeed * step / tileSize, 1f);
            Vector2 tiles = pattern.rectTransform.rect.size / tileSize;
            pattern.uvRect = new Rect(-scroll, scroll, tiles.x, tiles.y);

            float length = bar.rect.width * shown;
            fill.sizeDelta = new Vector2(length, fill.sizeDelta.y);
            handle.anchoredPosition = new Vector2(length, handle.anchoredPosition.y);

            percent.text = $"{Mathf.FloorToInt(shown * 100f)}%";
            title.text = finishAge >= 0f ? titleText : titleText + new string('.', (int)(dotAge / 0.35f) % 4);
        }

        /// <summary>방에서는 색이 겹치면 서버가 바꿔 주므로 방에서 정해진 모습을 먼저 쓴다.</summary>
        private static PlayerLook MyLook()
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            return lobby != null && lobby.TryGetLocalPlayer(out LobbyPlayerState me) ? me.Look : PlayerLook.LoadMine();
        }
    }
}
