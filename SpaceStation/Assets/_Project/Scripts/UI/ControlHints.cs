using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 8번 HUD H8 (사용자 2026-11-29): 조작 안내 = 문장 대신 <b>키 모양 칸 + 한 단어</b> ([F] 작업 · [G] 패드 …),
    /// 몇 번 써 본 조작 (익숙해진 키)은 안내에서 사라짐 — 안내 고정 (H)이면 모두 다시 보임.
    /// 쓴 횟수는 PlayerPrefs ("hint.&lt;id&gt;")에 판을 넘어 남음.
    /// </summary>
    public static class ControlHints
    {
        /// <summary>이만큼 써 보면 익숙해진 것으로 보고 안내에서 뺌.</summary>
        public const int LearnedAfter = 5;

        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        private static readonly StringBuilder Sb = new StringBuilder(256);

        /// <summary>어떤 조작이 익숙해짐 (안내 줄을 다시 그려야 함) — 안내를 그리는 쪽이 비교.</summary>
        public static int Version { get; private set; }

        public static int Count(string id)
        {
            if (!Counts.TryGetValue(id, out int n))
            {
                n = PlayerPrefs.GetInt("hint." + id, 0);
                Counts[id] = n;
            }
            return n;
        }

        public static bool Learned(string id) => Count(id) >= LearnedAfter;

        /// <summary>그 조작을 한 번 씀 (익숙해지는 순간 Version이 오름).</summary>
        public static void Used(string id)
        {
            int n = Count(id);
            if (n >= LearnedAfter)
                return;
            n++;
            Counts[id] = n;
            PlayerPrefs.SetInt("hint." + id, n);
            if (n >= LearnedAfter)
                Version++;
        }

        /// <summary>
        /// 키 모양 칸 (밝은 상자 안 흰 굵은 글자 — 색이 아니라 모양 · 밝기로 구분). 2026-11-30 사용자 "조작 안내가 잘 안 보인다는 평" → 상자를 더 밝게 (19 → 35 %) + 글자 흰색
        /// (안내 줄 전체가 흐린 색으로 감싸여도 키는 밝게).
        /// </summary>
        public static string Cap(string key) => $"<mark=#9FD8FF5A padding=\"7,7,3,3\"><b><color=#FFFFFF>{CapLabel(key)}</color></b></mark>";

        /// <summary>키 칸에 쓸 글: 가는 "`" (건설 탭 기본 키)는 같은 키에 함께 적힌 "~"로 (칸이 실처럼 가늘어 안 보였음 — 2026-11-30).</summary>
        public static string CapLabel(string key) => key == "`" ? "~" : key;

        /// <summary>안내 줄 키 표시 (링크 이름) — <see cref="TextBacking"/> 키 칸 모드가 이 자리마다 밝은 칸을 그림.</summary>
        public const string KeyLinkId = "key";
        /// <summary>밝은 키 칸 위 글자 색 (어두운 남색).</summary>
        public const string KeyTextHex = "#06101A";

        /// <summary>
        /// 조작 안내 줄의 키 (2026-11-30 사용자 고른 C안 — 진한 판 + 밝게 채운 키 칸 + 어두운 굵은 글): 칸 그림은 글 뒤 판 (<see cref="TextBacking"/> keycaps)이 그림.
        /// <b>키 칸 모드 판이 붙은 글에만</b> 쓸 것 (판이 없으면 어두운 글만 남음) — 카드 · 단추 속 키는 <see cref="Cap"/>.
        /// </summary>
        public static string Key(string key) => $"<space=8><link=\"{KeyLinkId}\"><b><color={KeyTextHex}>{CapLabel(key)}</color></b></link><space=8>";

        /// <summary>안내 줄 낱말 색 (흐린 회색보다 밝게 — 우주 · 정거장 위에서도 읽히게).</summary>
        public const string WordHex = "#D6E6F5";

        /// <summary>한 조작에 키가 여럿일 때 키 글자를 이 문자로 나눔 ("휠 드래그|Q|E" → 칸 셋 + 한 단어).</summary>
        public const char KeySeparator = '|';

        /// <summary>안내 줄: (조작 id, 키 글자, 한 단어). 익숙해진 조작은 뺌 (고정이면 모두). 키 글자에 <see cref="KeySeparator"/>가 있으면 칸을 여럿 그림.</summary>
        public static string Line(bool pinned, params (string id, string key, string word)[] items)
        {
            Sb.Clear();
            foreach (var (id, key, word) in items)
            {
                if (!pinned && id != null && Learned(id))
                    continue;
                if (Sb.Length > 0)
                    Sb.Append("    ");
                foreach (var part in key.Split(KeySeparator))
                    Sb.Append(Key(part)); // 안내 줄 (상태 표시줄 · 1인칭) = 키 칸 모드 판이 붙음
                Sb.Append(' ').Append(word);
            }
            return Sb.ToString();
        }
    }
}
