using UnityEngine;
using UnityEngine.UI;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// Unity 6의 기본 내장 폰트(LegacyRuntime.ttf)에서 한글이 깨지지 않도록
    /// 런타임 시작 시 OS에 설치된 한글 지원 동적 폰트를 모든 하위 UI Text에 자동 적용합니다.
    /// </summary>
    public class BoardGameFontApplier : MonoBehaviour
    {
        private static Font _cachedKoreanFont;

        private void Awake()
        {
            Font font = GetBestRuntimeFont();
            if (font == null)
                return;

            Text[] texts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                    texts[i].font = font;
            }
        }

        public static Font GetBestRuntimeFont()
        {
            if (_cachedKoreanFont != null)
                return _cachedKoreanFont;

#if !UNITY_WEBGL || UNITY_EDITOR
            try
            {
                string[] preferred =
                {
                    "Malgun Gothic",
                    "Apple SD Gothic Neo",
                    "Noto Sans CJK KR",
                    "Noto Sans KR",
                    "NanumGothic",
                    "Gulim",
                    "Arial Unicode MS"
                };

                _cachedKoreanFont = Font.CreateDynamicFontFromOSFont(preferred, 20);
            }
            catch
            {
                _cachedKoreanFont = null;
            }
#endif
            if (_cachedKoreanFont == null)
                _cachedKoreanFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            return _cachedKoreanFont;
        }
    }
}
