using System;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// Unity 기본 내장 폰트(LegacyRuntime.ttf)에서 한글이 깨지는 문제를 방지하기 위해
    /// 실행 시 OS 한글 폰트를 자동 적용하는 경량 헬퍼입니다.
    /// </summary>
    public sealed class TurnKoreanFontHelper : MonoBehaviour
    {
        [SerializeField] private int _defaultFontSize = 24;

        private void Awake()
        {
            Font koreanFont = CreateBestOsKoreanFont(_defaultFontSize);
            if (koreanFont == null)
            {
                return;
            }

            Text[] texts = GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    texts[i].font = koreanFont;
                }
            }
        }

        private static Font CreateBestOsKoreanFont(int size)
        {
            string[] installed = Font.GetOSInstalledFontNames();
            if (installed == null || installed.Length == 0)
            {
                return null;
            }

            string[] candidates =
            {
                "Malgun Gothic",
                "맑은 고딕",
                "Apple SD Gothic Neo",
                "Noto Sans CJK KR",
                "NanumGothic",
                "Gulim"
            };

            for (int c = 0; c < candidates.Length; c++)
            {
                for (int i = 0; i < installed.Length; i++)
                {
                    if (string.Equals(installed[i], candidates[c], StringComparison.OrdinalIgnoreCase))
                    {
                        return Font.CreateDynamicFontFromOSFont(installed[i], size);
                    }
                }
            }

            return null;
        }
    }
}
