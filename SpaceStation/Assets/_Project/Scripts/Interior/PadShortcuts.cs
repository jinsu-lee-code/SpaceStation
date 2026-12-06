using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.UI;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 패드 바로가기 (사용자 결정 2026-12-01: "패드 연구 탭 = 바깥과 같은 새 연구 화면을 화면 가득" + "[관리] 메뉴 각 파트에 패드에서 바로 접속"):
    /// 1인칭 휴대 패드 (<see cref="InteriorPad"/>) 아래쪽 줄 = 바깥 왼쪽 위 [관리] 메뉴 칸 그대로 (<see cref="HudLauncher.Entries"/> — 판마다 등록된 것, 하드코딩 없음).
    /// 누르면 · 패드를 확대한 동안 그 창 키를 누르면 메뉴와 같은 <see cref="HudLauncher.Open(HudLauncher.Entry)"/>로 바깥 창을 그대로 엶 (연구 = 새 연구 화면 화면 가득, 주민 · 합성 · 정책 … = 바깥 창).
    /// 창이 열린 동안 (= <see cref="HudLauncher.AnyOpen"/>, 판정 하나) 1인칭 쪽은 아래 규칙대로 쉼 · 닫히면 패드는 그 전 상태 (들림 · 확대 · 탭) 그대로.
    /// 글은 색만으로 가르지 않음 (사용자 색약): 고를 것 = "!" · 숫자 = 글자. 순수 (시험: PadShortcutTests).
    /// </summary>
    public static class PadShortcuts
    {
        /// <summary>줄 단추 사이 틈 · 단추 최대 너비 (캔버스 단위).</summary>
        public const float Gap = 6f, MaxWidth = 170f;

        /// <summary>바로가기 줄에 그릴 칸 = 관리 메뉴에 등록된 칸 가운데 지금 보이는 것 (순서 그대로) → result.</summary>
        public static void Shown(IReadOnlyList<HudLauncher.Entry> entries, List<HudLauncher.Entry> result)
        {
            result.Clear();
            if (entries == null)
                return;
            for (int i = 0; i < entries.Count; i++)
            {
                if (HudLauncher.IsShown(entries[i]))
                    result.Add(entries[i]);
            }
        }

        /// <summary>
        /// 단추 글: [고를 것 "! "] 이름 [숫자] [" (키)" — 패드 단추가 글 끝 작은 글자로 옮김]. 예 "연구 3 (T)" · "! 시스템".
        /// 숫자 = 메뉴 칸 숫자 배지와 같은 수 (연구 = 지금 시작할 수 있는 연구, 0이면 없음, 10 이상 = "9+").
        /// </summary>
        public static string Label(HudLauncher.Entry e, string key)
        {
            if (e == null)
                return "";
            bool attention = e.Attention != null && e.Attention();
            int count = e.Count != null ? Mathf.Max(0, e.Count()) : 0;
            string text = (attention ? "<b>!</b> " : "") + e.Name;
            if (count > 0)
                text += " <b>" + (count > 9 ? "9+" : count.ToString()) + "</b>";
            if (!string.IsNullOrEmpty(key))
                text += " (" + key + ")";
            return text;
        }

        /// <summary>단추 하나 너비: 줄 너비를 칸 수로 나눔 (틈 <see cref="Gap"/>, 최대 <see cref="MaxWidth"/>).</summary>
        public static float Width(float rowWidth, int count)
        {
            if (count <= 0)
                return 0f;
            return Mathf.Min(MaxWidth, (rowWidth - Gap * (count - 1)) / count);
        }

        /// <summary>이번 프레임 누른 창 키의 칸 (보이는 칸 가운데, <see cref="HudLauncher.Entry.Shortcut"/>가 있는 것) — 없으면 null.</summary>
        public static HudLauncher.Entry ByShortcut(IReadOnlyList<HudLauncher.Entry> shown, Func<GameAction, bool> pressed)
        {
            if (shown == null || pressed == null)
                return null;
            for (int i = 0; i < shown.Count; i++)
            {
                var e = shown[i];
                if (e != null && e.Shortcut.HasValue && pressed(e.Shortcut.Value))
                    return e;
            }
            return null;
        }

        // ---------------- 1인칭 ↔ 관리 창 (덮임 = HudLauncher.AnyOpen 하나) ----------------

        /// <summary>커서가 풀림: 창이 덮은 동안 (창 조작) · 패드 확대 중. 아니면 잠김 (걷기 · 둘러보기).</summary>
        public static bool CursorFree(bool covered, bool zoomed) => covered || zoomed;

        /// <summary>걷기 · 마우스 시점 멈춤: 창이 덮은 동안 · 패드 확대 중.</summary>
        public static bool PlayerFrozen(bool covered, bool zoomed) => covered || zoomed;

        /// <summary>패드 모델을 그림: 창이 덮지 않았고 들려 있거나 아직 내려가는 중 (창이 덮은 동안은 창 뒤로 치움).</summary>
        public static bool PadShown(bool covered, bool raised, float raise) => !covered && (raised || raise > 0f);

        /// <summary>
        /// 1인칭 키 (패드 G · Tab · Esc 축소 · 내림 · 휠 · Q/E 층 · 바로가기 키, 내부의 F 작업 · Esc 나가기, 방 이름 줄 클릭)를 받음 = 창이 덮지 않음.
        /// 덮은 동안 Esc · 창 키는 그 창 몫 (<see cref="InputGate.WindowFocus"/>).
        /// </summary>
        public static bool FirstPersonKeys(bool covered) => !covered;

        /// <summary>1인칭 화면 글 (조준점 · 방 이름 · 안내 줄 · 작은 지도)을 보임 = 창이 덮지 않음 (연구 화면 위로 비치지 않게).</summary>
        public static bool OverlayShown(bool covered) => !covered;

        /// <summary>잠깐 켠 창 패널을 다시 숨길 때: 열린 창이 없고 빌린 패널이 있으며 닫힌 지 <paramref name="delay"/>초가 지남 (창 닫힘 효과가 끝나게).</summary>
        public static bool ReturnPanels(bool anyOpen, int lent, float closedFor, float delay) => !anyOpen && lent > 0 && closedFor >= delay;
    }

    /// <summary>패드가 프레임마다 보는 덮임 상태 (바뀐 순간만 알림). 순수 (시험: PadShortcutTests).</summary>
    public sealed class PadCover
    {
        public bool Covered { get; private set; }

        /// <summary>지금 열린 관리 창이 있는지 (<see cref="HudLauncher.AnyOpen"/>) → 덮임이 바뀌었으면 true.</summary>
        public bool Update(bool anyOpen)
        {
            if (anyOpen == Covered)
                return false;
            Covered = anyOpen;
            return true;
        }
    }
}
