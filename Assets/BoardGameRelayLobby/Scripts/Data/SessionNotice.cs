using UnityEngine;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// 씬 전환(MainMenu <-> Lobby <-> GameScene) 사이에서 로컬 세션 메타데이터와
    /// 이탈 종료 사유 알림을 유지하기 위한 정적 상태 저장소입니다.
    /// </summary>
    public static class SessionNotice
    {
        private const string NicknamePrefKey = "BoardGameRelayLobby.Nickname";

        public static string LastDisconnectReason { get; set; } = string.Empty;
        public static string PendingAbortReason { get; set; } = string.Empty;
        public static string CurrentJoinCode { get; set; } = string.Empty;
        public static int MaxPlayers { get; set; } = 4;
        public static bool IsSessionActive { get; set; } = false;
        public static bool GameStarted { get; set; } = false;

        private static string _cachedNickname;

        public static string GetOrCreateNickname()
        {
            if (!string.IsNullOrWhiteSpace(_cachedNickname))
                return _cachedNickname;

            string saved = PlayerPrefs.GetString(NicknamePrefKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(saved))
            {
                _cachedNickname = SanitizeNickname(saved);
                return _cachedNickname;
            }

            _cachedNickname = $"Player_{Random.Range(1000, 9999)}";
            return _cachedNickname;
        }

        public static void SetNickname(string rawNickname)
        {
            string clean = SanitizeNickname(rawNickname);
            if (string.IsNullOrWhiteSpace(clean))
                clean = $"Player_{Random.Range(1000, 9999)}";

            _cachedNickname = clean;
            PlayerPrefs.SetString(NicknamePrefKey, clean);
            PlayerPrefs.Save();
        }

        public static string SanitizeNickname(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string trimmed = raw.Trim();
            if (trimmed.Length > 12)
                trimmed = trimmed.Substring(0, 12);

            return trimmed;
        }

        public static string ConsumeLastDisconnectReason()
        {
            string msg = LastDisconnectReason;
            LastDisconnectReason = string.Empty;
            return msg;
        }

        public static void ResetSessionFlags()
        {
            PendingAbortReason = string.Empty;
            CurrentJoinCode = string.Empty;
            IsSessionActive = false;
            GameStarted = false;
        }
    }
}
