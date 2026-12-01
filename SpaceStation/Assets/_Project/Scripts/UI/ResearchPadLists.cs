using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑪-3 (docs/DESIGN_research_screen.md 1-10 "패드 연구 탭 = 다리 · 연계 줄만 목록에 더함"): 1인칭 휴대 패드 연구 탭 (<see cref="ResearchView"/>)의
    /// 통합 연구 (다리) 줄 · 연계 연구 줄에 쓰는 글. 순수 (시험: ResearchPadTests).
    /// - 판정은 새 연구 화면과 같은 모델: 다리 = <see cref="ResearchBridgeModel.FillBridge"/>, 연계 = <see cref="ResearchLinkedBranch"/>
    ///   (판 고리가 연계 칸을 숨기면 빈 목록 — <see cref="ResearchSystem.ShowLinked"/>. 다리는 <see cref="ResearchExpansionSystem.Bridges"/> 목록을 그대로 씀 —
    ///   main의 판 고리 다리 숨김 (서사판)은 이 목록을 비움).
    /// - 시작 · 취소 = 새 화면과 같은 명령 (<see cref="ResearchActions.StartBridge"/> · <see cref="ResearchActions.StartLinked"/> → <see cref="ResearchExpansionSystem.TryStart(BridgeResearchData)"/> ·
    ///   <see cref="ResearchExpansionSystem.TryStart(LinkedResearchData)"/>, 소리 포함). 대기열 단추는 없음 (패드 = 지금 시작 · 취소만).
    /// - 상태는 글 (켜짐 · 연구 중 · 시작 가능 · 필요 …) + 줄 밝기 (<see cref="BridgeAlpha"/> · <see cref="LinkedAlpha"/>)로 가름 — 색만으로 가르지 않음 (사용자 색약).
    /// - 작은 글 = <see cref="Small"/> (13), 줄표 · 빼기 기호 · 물결 등호 없음. 연계 글의 체험형 표기 = "체험" (2026-12-01 사용자).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public static class ResearchPadText
    {
        /// <summary>줄의 작은 글 크기 (패드 화면 단위 — 최소 13).</summary>
        public const int Small = 13;

        /// <summary>아직 할 수 없는 줄의 밝기 (줄 레벨 전 · 모듈 필요 · 다리 첫 단계 전).</summary>
        public const float DimAlpha = 0.65f;

        /// <summary>준비 중 (빈자리) 줄의 밝기.</summary>
        public const float ComingSoonAlpha = 0.45f;

        /// <summary>연계 목록 아래 한 줄 (자리가 남을 때만).</summary>
        public const string LinkedNote = "체험형은 직접 체험하면 무료로 켜짐 · 시작 비용은 돌려받지 않음";

        /// <summary>다리 목록 아래 한 줄 (자리가 남을 때만).</summary>
        public const string BridgeNote = "연구 포인트 없음 · 시작 비용은 돌려받지 않음";

        private static string Pct(float progress) => (progress * 100f).ToString("0");

        /// <summary>비용 한 줄: 자원 (아이콘 크게 — 패드는 작은 글이라 아이콘이 점처럼 보임) · 전력 · 시간.</summary>
        public static string CostText(IReadOnlyList<ResourceAmount> cost, float power, float duration)
            => $"{HudText.BigIcons(HudText.Cost(cost), 130)} · 전력 +{power:0} · {TimeText.Clock(duration)}";

        // ---------------- 통합 연구 (다리) ----------------

        /// <summary>마친 단계 · 모든 단계 · 진행 중 · 지금 시작할 수 있는 다리 수 (nodes 앞 count개).</summary>
        public static void CountBridges(IReadOnlyList<ResearchBridgeNode> nodes, int count, out int done, out int total, out int running, out int startable)
        {
            done = total = running = startable = 0;
            if (nodes == null)
                return;
            for (int i = 0; i < count && i < nodes.Count; i++)
            {
                var n = nodes[i];
                if (n == null || n.IsEmpty)
                    continue;
                done += n.Stage;
                total += n.Bridge.TierCount;
                if (n.Running != null)
                    running++;
                else if (n.Next != null && n.Next.CanStartNow)
                    startable++;
            }
        }

        /// <summary>왼쪽 목록 "통합 연구" 줄 제목: "통합 연구  단계 3/14".</summary>
        public static string BridgeListTitle(IReadOnlyList<ResearchBridgeNode> nodes, int count)
        {
            CountBridges(nodes, count, out int done, out int total, out _, out _);
            return $"<b>통합 연구</b>  <size={Small}><color={HudText.Muted}>단계 {done}/{total}</color></size>";
        }

        /// <summary>왼쪽 목록 "통합 연구" 줄 상태: 연구 중 n · 시작 가능 n / 모두 완료 / 두 분야가 Lv.N에 닿으면 열림.</summary>
        public static string BridgeListSub(IReadOnlyList<ResearchBridgeNode> nodes, int count)
        {
            CountBridges(nodes, count, out int done, out int total, out int running, out int startable);
            if (running > 0 && startable > 0)
                return $"<color={HudTheme.AccentHex}>연구 중 {running}</color> · <color={HudTheme.GreenHex}>시작 가능 {startable}</color>";
            if (running > 0)
                return $"<color={HudTheme.AccentHex}>연구 중 {running}</color>";
            if (startable > 0)
                return $"<color={HudTheme.GreenHex}>시작 가능 {startable}</color>";
            if (total > 0 && done >= total)
                return $"<color={HudTheme.GreenHex}>모든 단계 완료</color>";
            int need = int.MaxValue;
            for (int i = 0; nodes != null && i < count && i < nodes.Count; i++)
            {
                var next = nodes[i] != null ? nodes[i].Next : null;
                if (next != null && next.RequiredLevel > 0 && next.RequiredLevel < need)
                    need = next.RequiredLevel;
            }
            return need < int.MaxValue
                ? $"<color={HudText.Muted}>두 분야가 Lv.{need}에 닿으면 시작</color>"
                : $"<color={HudText.Muted}>아직</color>";
        }

        /// <summary>오른쪽 칸 제목 (통합 연구를 골랐을 때).</summary>
        public static string BridgePanelTitle(IReadOnlyList<ResearchBridgeNode> nodes, int count)
        {
            CountBridges(nodes, count, out int done, out int total, out _, out _);
            return $"<b>통합 연구</b>  <size=72%><color={HudText.Muted}>이웃 두 분야를 잇는 연구 · 단계 {done}/{total}</color></size>";
        }

        /// <summary>다리 줄 첫 줄: 이름 + 두 분야 + 마친 단계 ("원격 채굴  생산 × 건설 · 경제 · 단계 1/2").</summary>
        public static string BridgeTitle(StationSimulation sim, ResearchBridgeNode node)
        {
            if (node == null || node.IsEmpty)
                return "";
            var research = sim?.Research;
            string a = ResearchStatIcons.FieldName(research?.Find(node.Center), node.Center);
            string b = ResearchStatIcons.FieldName(research?.Find(node.Neighbor), node.Neighbor);
            return $"<b>{node.Bridge.DisplayName}</b>  <size={Small}><color={HudText.Muted}>{a} × {b} · 단계 {node.Stage}/{node.Bridge.TierCount}</color></size>";
        }

        /// <summary>
        /// 다리 줄 상태 (글로 가름): "2차 연구 중 45% · 남은 1:20" / "1차 멈춤 30% · 연구소 부족" / "모든 단계 완료" /
        /// "2차 시작 가능 · (비용) · 전력 +12 · 3:00" / "1차 빈 연구소 없음 · (비용) …" / "2차 두 분야 모두 Lv.6 필요 (지금 6 · 4)",
        /// 효과 규칙이 닫혀 있고 마친 단계가 있으면 끝에 "효과는 '○○' 시스템이 열리면".
        /// </summary>
        public static string BridgeState(ResearchBridgeNode node)
        {
            if (node == null || node.IsEmpty)
                return "";
            var sb = new StringBuilder(192);
            var run = node.Running;
            var next = node.Next;
            if (run != null)
            {
                if (run.State == ResearchNodeState.Paused)
                    sb.Append($"<color={HudText.Orange}>{run.Tier}차 멈춤 {Pct(run.Progress)}% · {run.Reason}</color>");
                else
                {
                    sb.Append($"<color={HudTheme.AccentHex}>{run.Tier}차 연구 중 {Pct(run.Progress)}% · 남은 {ResearchActions.FormatTime(run.RemainingSeconds)}</color>");
                    if (run.Rate < 0.999f)
                        sb.Append($" <color={HudText.Yellow}>전력 {run.Rate * 100f:0}%</color>");
                }
            }
            else if (next == null)
                sb.Append($"<color={HudTheme.GreenHex}>모든 단계 완료</color>");
            else if (next.CanStartNow)
                sb.Append($"<color={HudTheme.GreenHex}>{next.Tier}차 시작 가능</color> · ").Append(CostText(next.Cost, next.PowerDemand, next.Duration));
            else if (next.State == ResearchNodeState.Startable) // 조건은 채움 · 지금은 못 함 (빈 연구소 없음 · 자원 부족)
                sb.Append($"<color={HudText.Orange}>{next.Tier}차 {next.Reason}</color> · ").Append(CostText(next.Cost, next.PowerDemand, next.Duration));
            else
            {
                sb.Append($"<color={HudText.Muted}>{next.Tier}차 {next.Reason}");
                if (next.Check == ExpansionStartResult.LevelTooLow)
                    sb.Append($" (지금 {node.CenterLevel} · {node.NeighborLevel})");
                sb.Append("</color>");
            }
            if (node.RuleClosed && node.Stage >= 1)
                sb.Append($" · <color={HudText.Orange}>효과는 '{StationRules.DisplayName(node.Rule)}' 시스템이 열리면</color>");
            return sb.ToString();
        }

        /// <summary>다리 줄 셋째 줄 (줄 높이가 될 때만): 진행 중 · 다음 단계의 효과 글 (다 마쳤으면 마지막 단계).</summary>
        public static string BridgeDetail(ResearchBridgeNode node)
        {
            if (node == null || node.IsEmpty)
                return "";
            var tier = node.Running ?? node.Next ?? node.Tier(node.Stage);
            string text = tier != null && tier.Data != null ? tier.Data.Description : null;
            return string.IsNullOrEmpty(text) ? "" : $"<color={HudText.Muted}>{tier.Tier}차: {text}</color>";
        }

        /// <summary>다리 줄 단추: 진행 중 · 멈춤 = [취소], 다음 단계 = [N차 시작] (지금 못 하면 흐림), 다 마침 = 없음 (null).</summary>
        public static string BridgeButton(ResearchBridgeNode node, out bool enabled)
        {
            enabled = false;
            if (node == null || node.IsEmpty)
                return null;
            if (node.Running != null)
            {
                enabled = true;
                return "취소";
            }
            var next = node.Next;
            if (next == null)
                return null;
            enabled = next.CanStartNow;
            return $"{next.Tier}차 시작";
        }

        /// <summary>다리 줄 밝기: 마친 단계가 없고 첫 단계 조건도 안 됨 = 흐림, 그 밖 (진행 중 · 시작 가능 · 마친 단계 있음) = 밝게.</summary>
        public static float BridgeAlpha(ResearchBridgeNode node)
        {
            if (node == null || node.IsEmpty)
                return ComingSoonAlpha;
            if (node.Running != null || node.Stage >= 1 || node.Next == null)
                return 1f;
            return node.Next.State == ResearchNodeState.Startable ? 1f : DimAlpha;
        }

        // ---------------- 연계 연구 ----------------

        /// <summary>오른쪽 칸 [연계] 단추 글: "연계 3" (지금 시작할 수 있으면 "연계 3 · 시작 1").</summary>
        public static string LinkedTab(ResearchLinkedBranch branch)
        {
            int count = branch != null ? branch.Count : 0;
            int now = branch != null ? branch.StartableCount : 0;
            return now > 0 ? $"연계 {count} · 시작 {now}" : $"연계 {count}";
        }

        /// <summary>연계 줄 첫 줄: 이름 + 종류 (체험형 · 모듈 가동형) + 줄 ("Lv.5 줄", 정비 자동화 분야 = "자동화 줄").</summary>
        public static string LinkedTitle(ResearchLinkedNode node)
        {
            var l = node != null ? node.Linked : null;
            if (l == null)
                return "";
            string kind = node.IsExperience ? "체험형" : "모듈 가동형";
            string row = l.Category == ResearchCategory.Automation ? "자동화 줄" : $"Lv.{node.RowLevel} 줄";
            return $"<b>{l.DisplayName}</b>  <size={Small}><color={HudText.Muted}>{kind} · {row}</color></size>";
        }

        /// <summary>
        /// 연계 줄 상태 (글로 가름 — 새 화면 카드와 같은 말): 준비 중 · 켜짐 · 완료 · 효과 꺼짐 · 체험 완료 · Lv.N에 닿으면 켜짐 · 연구 중 n% · 멈춤 n% ·
        /// 시작 가능 · (막힌 까닭), 체험형이 아직 안 켜졌으면 끝에 "체험 n/m".
        /// </summary>
        public static string LinkedState(ResearchLinkedNode node)
        {
            var l = node != null ? node.Linked : null;
            if (l == null)
                return "";
            string s;
            bool showExperience = true;
            switch (node.State)
            {
                case LinkedNodeState.ComingSoon:
                    s = $"<color={HudText.Muted}>준비 중</color>";
                    showExperience = false;
                    break;
                case LinkedNodeState.Active:
                    s = $"<color={HudTheme.GreenHex}>켜짐</color>";
                    showExperience = false;
                    break;
                case LinkedNodeState.Inactive:
                    s = $"<color={HudText.Orange}>완료 · 효과 꺼짐</color> <color={HudText.Muted}>({ResearchActions.ModuleName(l)} 가동 중일 때만)</color>";
                    showExperience = false;
                    break;
                case LinkedNodeState.ExperienceWaiting:
                    s = node.RowReached
                        ? $"<color={HudTheme.GreenHex}>체험 완료 · 곧 켜짐</color>"
                        : $"<color={HudTheme.GreenHex}>체험 완료 · Lv.{node.RowLevel}에 닿으면 켜짐</color>";
                    showExperience = false;
                    break;
                case LinkedNodeState.Researching:
                    s = $"<color={HudTheme.AccentHex}>연구 중 {Pct(node.Progress)}% · 남은 {ResearchActions.FormatTime(node.RemainingSeconds)}</color>"
                        + (node.Rate < 0.999f ? $" <color={HudText.Yellow}>전력 {node.Rate * 100f:0}%</color>" : "");
                    break;
                case LinkedNodeState.Paused:
                    s = $"<color={HudText.Orange}>멈춤 {Pct(node.Progress)}% · {node.Reason}</color>";
                    break;
                case LinkedNodeState.Startable:
                    s = $"<color={HudTheme.GreenHex}>시작 가능</color>";
                    break;
                case LinkedNodeState.Blocked:
                    s = $"<color={HudText.Orange}>{node.Reason ?? "지금은 못 함"}</color>";
                    break;
                default: // 모듈 필요 · 줄 레벨 전 · 선행 연구 전
                    s = $"<color={HudText.Muted}>{node.Reason ?? "아직"}{(node.State == LinkedNodeState.NeedsModule && l.ModuleCount > 1 ? $" (지금 {node.ModuleRunning})" : "")}</color>";
                    break;
            }
            if (showExperience && node.IsExperience && node.ExperienceNeed > 0)
                s += $"  <color={HudText.Yellow}>체험 {node.ExperienceHave}/{node.ExperienceNeed}</color>";
            return s;
        }

        /// <summary>
        /// 연계 줄 셋째 줄 (줄 높이가 될 때만): 시작 전 = 비용 · 전력 · 시간 + (체험형 = "체험: 해 볼 일" / 모듈 가동형 = 효과 글),
        /// 연구 중 · 끝남 · 준비 중 = 효과 글.
        /// </summary>
        public static string LinkedDetail(ResearchLinkedNode node)
        {
            var l = node != null ? node.Linked : null;
            if (l == null)
                return "";
            string effect = l.Level != null && !string.IsNullOrEmpty(l.Level.Description) ? l.Level.Description : null;
            if (!ResearchNodeCard.LinkedCanAsk(node.State))
                return effect != null ? $"<color={HudText.Muted}>{effect}</color>" : "";
            var sb = new StringBuilder(192);
            sb.Append(CostText(node.Cost, node.PowerDemand, node.Duration));
            if (node.IsExperience && !string.IsNullOrEmpty(l.ExperienceText))
                sb.Append($" · <color={HudText.Muted}>체험: {l.ExperienceText}</color>");
            else if (effect != null)
                sb.Append($" · <color={HudText.Muted}>{effect}</color>");
            return sb.ToString();
        }

        /// <summary>연계 줄 단추: 연구 중 · 멈춤 = [취소], 시작을 물을 수 있는 상태 = [연구 시작] (지금 못 하면 흐림), 그 밖 = 없음 (null).</summary>
        public static string LinkedButton(ResearchLinkedNode node, out bool enabled)
        {
            enabled = false;
            if (node == null || node.Linked == null)
                return null;
            if (node.State == LinkedNodeState.Researching || node.State == LinkedNodeState.Paused)
            {
                enabled = true;
                return "취소";
            }
            if (!ResearchNodeCard.LinkedCanAsk(node.State))
                return null;
            enabled = node.CanStartNow;
            return "연구 시작";
        }

        /// <summary>연계 줄 밝기: 준비 중 = 가장 흐림, 줄 레벨 전 · 모듈 필요 = 흐림, 그 밖 = 밝게.</summary>
        public static float LinkedAlpha(LinkedNodeState state)
            => state == LinkedNodeState.ComingSoon ? ComingSoonAlpha
             : state == LinkedNodeState.LevelTooLow || state == LinkedNodeState.NeedsModule ? DimAlpha
             : 1f;
    }

    /// <summary>
    /// 연구 화면 ⑪-3 패드 연구 탭 오른쪽 상세 칸 안의 줄 목록 (통합 연구 · 연계 연구): 줄마다 글 둘 ~ 셋 + 단추 하나, 줄 밝기 (CanvasGroup).
    /// 줄 높이는 줄 수에 맞춤 (셋째 줄은 높이가 될 때만), 7줄이 넘으면 쪽 넘김 단추 (휠은 패드 홀로그램 확대가 써서 스크롤 대신).
    /// 글이 줄보다 길면 끝을 "…"로 자름 (저절로 작아지지 않음).
    /// </summary>
    internal sealed class ResearchPadRows
    {
        public const int PageSize = 7;
        private const float Gap = 4f, ButtonWidth = 116f, ButtonHeight = 30f, ThreeLineHeight = 54f, TwoLineHeight = 40f, NoteHeight = 22f, PageHeight = 30f;

        private sealed class Row
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public TMP_Text Title, State, Detail;
            public Button Button;
            public TMP_Text ButtonLabel;
        }

        private readonly List<Row> _rows = new List<Row>(PageSize);
        private readonly RectTransform _root;
        private readonly TMP_Text _note;
        private readonly Button _page;
        private readonly TMP_Text _pageLabel;
        private readonly float _width, _top, _bottom;
        private readonly Action<int> _click;
        private readonly Action _changed;
        private int _pageIndex, _first, _pages = 1;

        /// <param name="panel">상세 칸 (왼쪽 위 기준)</param>
        /// <param name="width">상세 칸 너비</param>
        /// <param name="top">줄 목록 위 끝 (칸 위에서 아래로)</param>
        /// <param name="bottom">줄 목록 아래 끝 (칸 위에서 아래로)</param>
        /// <param name="click">줄 단추를 누름 (전체 목록 번호)</param>
        /// <param name="changed">쪽을 넘김 (다시 그리기)</param>
        public ResearchPadRows(HoloUi ui, RectTransform panel, float width, float top, float bottom, Action<int> click, Action changed)
        {
            _width = width;
            _top = top;
            _bottom = bottom;
            _click = click;
            _changed = changed;
            _root = HoloUi.Rect("PadRows", panel);
            HoloUi.Stretch(_root);
            var accent = HudTheme.Accent;
            var lineColor = new Color(accent.r, accent.g, accent.b, 0.22f);
            float textWidth = TextWidth;
            for (int i = 0; i < PageSize; i++)
            {
                int slot = i;
                var row = new Row { Rect = HoloUi.Rect("Row", _root) };
                row.Group = row.Rect.gameObject.AddComponent<CanvasGroup>();
                var line = HoloUi.Rect("Line", row.Rect); // 줄 위 가는 선 (줄 사이를 가름)
                HoloUi.Place(line, new Vector2(0f, 1f), new Vector2(width - 32f, 1f));
                var lineImage = line.gameObject.AddComponent<Image>();
                lineImage.color = lineColor;
                lineImage.raycastTarget = false;
                row.Title = ui.Label(row.Rect, "", 15f, TextAlignmentOptions.MidlineLeft);
                HoloUi.Place(row.Title.rectTransform, new Vector2(0f, -2f), new Vector2(textWidth, 19f));
                row.State = ui.Label(row.Rect, "", ResearchPadText.Small, TextAlignmentOptions.MidlineLeft);
                HoloUi.Place(row.State.rectTransform, new Vector2(0f, -20f), new Vector2(textWidth, 17f));
                row.Detail = ui.Label(row.Rect, "", ResearchPadText.Small, TextAlignmentOptions.MidlineLeft);
                HoloUi.Place(row.Detail.rectTransform, new Vector2(0f, -36f), new Vector2(textWidth, 17f));
                row.Title.overflowMode = row.State.overflowMode = row.Detail.overflowMode = TextOverflowModes.Ellipsis;
                row.Button = ui.TechButton(row.Rect, "", 14f, () => _click?.Invoke(_first + slot));
                row.ButtonLabel = row.Button.GetComponentInChildren<TMP_Text>();
                _rows.Add(row);
            }
            _note = ui.Label(_root, "", ResearchPadText.Small, TextAlignmentOptions.MidlineLeft);
            _note.color = HoloUi.MutedColor;
            _note.overflowMode = TextOverflowModes.Ellipsis;
            HoloUi.Place(_note.rectTransform, new Vector2(16f, -(bottom - NoteHeight)), new Vector2(width - 32f, NoteHeight));
            _page = ui.TechButton(_root, "", 14f, NextPage);
            HoloUi.Place((RectTransform)_page.transform, new Vector2(width - 16f - 150f, -(bottom - PageHeight)), new Vector2(150f, PageHeight));
            _pageLabel = _page.GetComponentInChildren<TMP_Text>();
            _root.gameObject.SetActive(false);
        }

        private float TextWidth => _width - 32f - ButtonWidth - 10f;

        public bool Active => _root.gameObject.activeSelf;

        public void SetActive(bool on)
        {
            if (_root.gameObject.activeSelf != on)
                _root.gameObject.SetActive(on);
        }

        /// <summary>첫 쪽으로 (다른 분야 · 목록을 고를 때).</summary>
        public void ResetPage() => _pageIndex = 0;

        private void NextPage()
        {
            if (_pages <= 1)
                return;
            _pageIndex = (_pageIndex + 1) % _pages;
            _changed?.Invoke();
        }

        /// <summary>
        /// 이번에 보일 줄을 정하고 자리를 잡음 (count = 전체 줄 수, wantThird = 셋째 줄을 쓰고 싶음 — 높이가 될 때만 보임, note = 목록 아래 한 줄 — 자리가 남을 때만).
        /// 반환 = 이 쪽 첫 줄의 전체 목록 번호, shown = 이 쪽 줄 수 — 이어서 <see cref="Set"/>을 0 ~ shown - 1로 부름.
        /// </summary>
        public int Begin(int count, bool wantThird, string note, out int shown)
        {
            _pages = count > PageSize ? (count + PageSize - 1) / PageSize : 1;
            if (_pageIndex >= _pages)
                _pageIndex = 0;
            _first = _pageIndex * PageSize;
            shown = Mathf.Clamp(count - _first, 0, PageSize);
            bool paging = _pages > 1;
            float bottom = _bottom - (paging ? PageHeight + Gap : 0f);
            float avail = bottom - _top;
            float preferred = wantThird ? ThreeLineHeight : TwoLineHeight;
            float height = shown > 0 ? Mathf.Floor(Mathf.Min(preferred, (avail - (shown - 1) * Gap) / shown)) : 0f;
            bool third = wantThird && height >= ThreeLineHeight - 2f;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool on = i < shown;
                if (row.Rect.gameObject.activeSelf != on)
                    row.Rect.gameObject.SetActive(on);
                if (!on)
                    continue;
                HoloUi.Place(row.Rect, new Vector2(16f, -(_top + i * (height + Gap))), new Vector2(_width - 32f, height));
                if (row.Detail.gameObject.activeSelf != third)
                    row.Detail.gameObject.SetActive(third);
                HoloUi.Place((RectTransform)row.Button.transform, new Vector2(_width - 32f - ButtonWidth, -Mathf.Max(0f, (height - ButtonHeight) * 0.5f)),
                    new Vector2(ButtonWidth, ButtonHeight));
            }
            float used = shown > 0 ? shown * height + (shown - 1) * Gap : 0f;
            bool noteOn = !paging && !string.IsNullOrEmpty(note) && avail - used >= NoteHeight + Gap;
            if (_note.gameObject.activeSelf != noteOn)
                _note.gameObject.SetActive(noteOn);
            if (noteOn)
                _note.SetText(note);
            if (_page.gameObject.activeSelf != paging)
                _page.gameObject.SetActive(paging);
            if (paging)
                _pageLabel.SetText($"다음 쪽 {_pageIndex + 1}/{_pages}");
            return _first;
        }

        /// <summary>이 쪽 slot번째 줄 (button = null이면 단추 숨김, enabled = 누를 수 있음, alpha = 줄 밝기).</summary>
        public void Set(int slot, string title, string state, string detail, string button, bool enabled, float alpha)
        {
            if (slot < 0 || slot >= _rows.Count)
                return;
            var row = _rows[slot];
            row.Title.SetText(title ?? "");
            row.State.SetText(state ?? "");
            if (row.Detail.gameObject.activeSelf)
                row.Detail.SetText(detail ?? "");
            row.Group.alpha = alpha;
            bool show = !string.IsNullOrEmpty(button);
            if (row.Button.gameObject.activeSelf != show)
                row.Button.gameObject.SetActive(show);
            if (show)
            {
                row.ButtonLabel.SetText(button);
                row.Button.interactable = enabled;
            }
        }
    }
}
