using System.Text;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 8번 HUD H11 (사용자 2026-11-29): 체험 설명 = <b>키 모양 + 한 단어 + 진행 칩</b> (2~3줄 문장 · 같은 말 반복이었음).
    /// 꼭 필요한 한 줄 설명은 그 체험을 처음 탈 때만 (<see cref="Intro"/>, PlayerPrefs "exp.intro.&lt;id&gt;").
    /// </summary>
    public static class ExperienceHints
    {
        private static readonly StringBuilder Sb = new StringBuilder(128);

        /// <summary>키 모양 + 한 단어 줄 ([F] 밀기    [Esc] 내리기).</summary>
        public static string Keys(params (string key, string word)[] items)
        {
            Sb.Clear();
            foreach (var (key, word) in items)
            {
                if (Sb.Length > 0)
                    Sb.Append("    ");
                Sb.Append(ControlHints.Cap(key)).Append(' ').Append(word);
            }
            return Sb.ToString();
        }

        /// <summary>진행 칩 (한 단어 + 지금 / 최대, 지금은 굵게).</summary>
        public static string Chip(string word, int now, int max) => $"{word} <b>{now}</b><color={HudText.Muted}> / {max}</color>";

        /// <summary>처음 탈 때만 한 줄 설명 — 부르면 본 것으로 적고 이번엔 돌려줌, 다음부터 null.</summary>
        public static string Intro(string id, string line)
        {
            string key = "exp.intro." + id;
            if (PlayerPrefs.GetInt(key, 0) == 1)
                return null;
            PlayerPrefs.SetInt(key, 1);
            return line;
        }
    }
}
