using System.Collections.Generic;
using System.Text;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>해금 줄 칩 상태 (docs/DESIGN_research_screen.md 1-5 ⑥ — 밝기 · 윤곽 · 움직임 · 배지로, 색만으로 나누지 않음).</summary>
    public enum UnlockChipState
    {
        /// <summary>열림 · 플레이어가 고름: 켜짐 (굵은 실선 · 가득 · 100 %).</summary>
        Chosen,
        /// <summary>열림 · 저절로 (넘어온 후보를 또 안 고름 · 고를 것이 하나뿐 · 마지막 등급의 나머지): 켜짐 + 작은 고리.</summary>
        Auto,
        /// <summary>지금 고르는 중 (후보 대기): 1초 깜빡임 + 빈 카드 배지.</summary>
        Choosing,
        /// <summary>다음 등급 후보 (넘어간 후보 · 다음 등급에 저절로 · 다음 등급 새 후보): 아직 (가는 실선 38 %).</summary>
        Next,
        /// <summary>그 뒤: 빈자리 (점선 20 %).</summary>
        Later,
    }

    /// <summary>해금 줄 칩 하나 (<see cref="UnlockRowView.Fill"/>).</summary>
    public readonly struct UnlockChip
    {
        public readonly UnlockOption Option;
        public readonly UnlockChipState State;
        /// <summary>열림 = 연 등급 (-1 = 모름 · 옛 세이브) / 고르는 중 = 고르는 등급 / 아직 = 다음 등급 / 빈자리 = 후보가 되는 등급 (설정).</summary>
        public readonly int Grade;
        /// <summary>아직 가운데 다음 등급에 저절로 열릴 것 (넘어온 후보를 또 안 고름).</summary>
        public readonly bool AutoNext;

        public UnlockChip(UnlockOption option, UnlockChipState state, int grade, bool autoNext)
        {
            Option = option;
            State = state;
            Grade = grade;
            AutoNext = autoNext;
        }

        public bool Same(UnlockChip other) => Option == other.Option && State == other.State && Grade == other.Grade && AutoNext == other.AutoNext;
    }

    /// <summary>
    /// 연구 화면 ⑤ 해금 줄 (타이쿤판 전용, docs/DESIGN_research_screen.md 1-1 · 1-4 · 1-5 ⑥ · 3장 ⑤). 연구 화면 왼쪽 위 끼움 자리 (<see cref="ResearchScreen.ITopLeftRow"/>)에 붙음.
    /// - 칩 = 해금 선택 후보 하나 (설정 순서 · 데이터 개수대로, 지금 9), 안 = 그 시스템 HUD 아이콘 (<see cref="IconOf"/>, 합성 셋은 오른쪽 아래 단계 숫자)
    /// - 상태 (<see cref="UnlockChipState"/> · <see cref="LookOf"/>): 고름 = 켜짐 / 저절로 = 켜짐 + 오른쪽 위 작은 고리 / 고르는 중 = 깜빡임 + 왼쪽 아래 빈 카드 배지 /
    ///   다음 등급 후보 = 가는 실선 38 % / 그 뒤 = 점선 20 %
    /// - 줄 (칩 포함)을 누르면 아래로 펼침: 칩마다 두 줄 (아이콘 · 이름 · 상태 글 / → 이것이 여는 가지 — 데이터에서, <see cref="Branches"/>). 다시 누르거나 Esc (고정 카드 다음)로 접힘
    /// - 칩 · 목록 줄에 마우스 = 지금 화면에서 그 칩의 규칙이 막는 (열린 칩이면 연) 노드 윤곽이 숨쉼 (<see cref="Marked"/> → <see cref="ResearchTreeLayer.SetMarkedRule"/>),
    ///   접혀 있으면 둘째 줄에 이름 · 상태 한 줄
    /// - 고르는 중이면 둘째 줄 [고르기 · 등급] → 지금 해금 선택 창 (<see cref="UnlockChoicePanel"/>)이 연구 화면 위에 뜸 (화면은 닫지 않음, 그 창이 떠 있는 동안 키는 그 창 몫)
    /// 갱신 = 0.25초마다 (바뀐 칩 · 줄만 다시), 움직임 = 프레임마다 (할당 없음).
    /// </summary>
    public sealed class UnlockRowView : ResearchScreen.ITopLeftRow
    {
        // 자연 크기 (배율 1 — 실제 = ResearchTreeLayout.TopRowScale)
        public const float ChipSize = 32f, ChipGap = 6f, Pad = 8f, LabelWidth = 56f, RowHeight = 40f;
        public const float LineHeight = 30f, PickWidth = 150f, LineGap = 8f, CaptionWidth = 380f;
        public const float EntryHeight = 38f, ListPad = 8f, ListWidth = 560f, EntryIndent = 26f;
        /// <summary>칩 그림 = 레시피 네모 그림 (38)을 칩 크기로 줄여 씀 (배지 비율 그대로).</summary>
        private const float ChipGraphic = ResearchTreeLayout.RecipeSize;
        private const float RingSize = 12f, DigitSize = 15f;
        private const float WarningBarSearchSeconds = 1f;

        /// <summary>열림 = 켜짐 (굵은 실선 · 가득 · 100 %) — 빛 번짐은 작은 칩이라 노드 (0.45)보다 옅게 (줄 밖으로 번지지 않게).</summary>
        public static readonly NodeLook LitLook = new NodeLook(NodeOutline.Thick, false, true, 1f, 1f, NodeMotion.None, NodeBadge.None, 0.2f);
        /// <summary>고르는 중 = 1초 깜빡임 100 ↔ 35 % (실선 · 채움 없음, 빈 카드 배지).</summary>
        public static readonly NodeLook ChoosingLook = new NodeLook(NodeOutline.Solid, false, false, 1f, 0.35f, NodeMotion.Blink, NodeBadge.None, 0.2f);

        public static Vector2 NaturalRow(int chips)
            => new Vector2(Pad + LabelWidth + Pad + chips * ChipSize + Mathf.Max(0, chips - 1) * ChipGap + Pad, RowHeight);

        public static Vector2 NaturalLine => new Vector2(PickWidth + LineGap + CaptionWidth, LineHeight);

        public static Vector2 NaturalList(int entries) => new Vector2(ListWidth, ListPad * 2f + entries * EntryHeight);

        private sealed class Entry
        {
            public RectTransform Rect;
            public Image Back;
            public TMP_Text Title, Branch;
            public string TitleShown, BranchShown;
            public UnlockChip Chip;
            public bool HasChip;
        }

        private readonly StationSimulation _sim;
        private readonly UnlockChoiceSystem _u;
        private readonly HoloUi _ui;
        private readonly RectTransform _parent, _root, _rowRect, _chipParent, _glows, _lineRect, _listRect;
        private readonly TMP_Text _label, _caption, _pickLabel;
        private readonly Button _pick;
        private readonly List<UnlockChip> _chips = new List<UnlockChip>(12);
        private readonly List<UnlockChip> _shown = new List<UnlockChip>(12);
        private readonly List<ResearchNodeGraphic> _graphics = new List<ResearchNodeGraphic>(12);
        private readonly List<Image> _rings = new List<Image>(12), _ringBacks = new List<Image>(12);
        private readonly List<TMP_Text> _digits = new List<TMP_Text>(12);
        private readonly List<Image> _digitBacks = new List<Image>(12);
        private readonly List<Entry> _entries = new List<Entry>(12);
        private readonly List<string> _branches = new List<string>(12);
        private readonly List<ModuleData> _modules = new List<ModuleData>(64);
        private readonly Vector3[] _corners = new Vector3[4];
        private UnlockChoicePanel _panel;
        private WarningCardBar _barView;
        private float _nextBarSearch;
        private Rect _bar;
        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private ResearchTreeLayout.TopRowStack _stack;
        private bool _expanded, _pending, _lineShown, _arranged;
        private int _hoverChip = -1, _hoverEntry = -1, _captionFor = -2;
        private string _labelShown, _captionShown, _pickShown;
        private float _listWidth = -1f;

        // ---------------- 순수 (시험: UnlockRowTests) ----------------

        /// <summary>
        /// 칩 목록 = 설정 순서 (등급 목록 → 그 등급 후보 순서, 같은 키는 처음 자리만) · 상태는 <see cref="UnlockChoiceSystem"/> 그대로:
        /// 열림 = 고름 / 저절로 (<see cref="UnlockChoiceSystem.OpenedByChoice"/>) · 후보 대기 = 고르는 중 · 넘어간 후보 · 다음 등급에 저절로 · 다음 등급 (<see cref="UnlockChoiceSystem.NextGrade"/>) 새 후보 = 아직 · 그 밖 = 빈자리.
        /// 반환 = 칩 수. chips는 비우고 채움 (할당 없음).
        /// </summary>
        public static int Fill(UnlockChoiceSystem u, List<UnlockChip> chips)
        {
            chips.Clear();
            if (u == null || u.Config == null)
                return 0;
            int next = u.NextGrade;
            var grades = u.Config.Grades;
            for (int g = 0; g < grades.Count; g++)
            {
                var entry = grades[g];
                if (entry == null)
                    continue;
                var options = entry.Options;
                for (int k = 0; k < options.Count; k++)
                {
                    var o = options[k];
                    if (o == null || string.IsNullOrEmpty(o.Key) || IndexOf(chips, o.Key) >= 0)
                        continue;
                    chips.Add(ChipOf(u, o, entry.Grade, next));
                }
            }
            return chips.Count;
        }

        private static UnlockChip ChipOf(UnlockChoiceSystem u, UnlockOption o, int configGrade, int next)
        {
            if (u.IsOpened(o))
                return new UnlockChip(o, u.OpenedByChoice(o) ? UnlockChipState.Chosen : UnlockChipState.Auto, u.OpenedGrade(o), false);
            if (u.IsOffered(o))
                return new UnlockChip(o, UnlockChipState.Choosing, u.OfferGrade, false);
            bool auto = Contains(u.AutoNext, o);
            if (auto || Contains(u.Carry, o) || configGrade == next)
                return new UnlockChip(o, UnlockChipState.Next, next, auto);
            return new UnlockChip(o, UnlockChipState.Later, configGrade, false);
        }

        private static int IndexOf(List<UnlockChip> chips, string key)
        {
            for (int i = 0; i < chips.Count; i++)
                if (chips[i].Option.Key == key)
                    return i;
            return -1;
        }

        private static bool Contains(IReadOnlyList<UnlockOption> list, UnlockOption o)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == o)
                    return true;
            return false;
        }

        /// <summary>칩 모양 (밝기 · 윤곽 · 움직임). 고름 · 저절로는 같은 켜짐 — 저절로는 작은 고리 (<see cref="HasRing"/>), 고르는 중은 빈 카드 배지 (<see cref="HasCardBadge"/>).</summary>
        public static NodeLook LookOf(UnlockChipState state)
        {
            switch (state)
            {
                case UnlockChipState.Chosen:
                case UnlockChipState.Auto: return LitLook;
                case UnlockChipState.Choosing: return ChoosingLook;
                case UnlockChipState.Next: return NodeLooks.Locked;
                default: return NodeLooks.Empty;
            }
        }

        public static bool HasRing(UnlockChipState state) => state == UnlockChipState.Auto;

        public static bool HasCardBadge(UnlockChipState state) => state == UnlockChipState.Choosing;

        /// <summary>그 시스템 아이콘 (있는 HUD 아이콘만 — 규칙으로 고름: 합성 = module · 열 = inc_fire · 유성우 = adj_meteor · 방문 세력 = adj_ship · 정책 = adj_policy · 방사선 = shield · 사회 사건 = satisfaction).</summary>
        public static string IconOf(UnlockOption o)
        {
            var r = o != null ? o.Rules : StationRule.None;
            if ((r & (StationRule.Synthesis | StationRule.SynthesisStage2 | StationRule.SynthesisStage3)) != 0)
                return "module";
            if ((r & StationRule.Heat) != 0)
                return "inc_fire";
            if ((r & StationRule.MeteorShower) != 0)
                return "adj_meteor";
            if ((r & (StationRule.Contact | StationRule.FleetRaid)) != 0)
                return "adj_ship";
            if ((r & (StationRule.PolicyExpansion | StationRule.Policies)) != 0)
                return "adj_policy";
            if ((r & StationRule.Radiation) != 0)
                return "shield";
            if ((r & StationRule.SocialCrisis) != 0)
                return "satisfaction";
            if ((r & StationRule.Exile) != 0)
                return "population";
            return "grade";
        }

        /// <summary>합성 단계 숫자 (합성 칩 셋이 같은 그림이라 오른쪽 아래에 작게), 합성이 아니면 0.</summary>
        public static int StageOf(UnlockOption o)
        {
            var r = o != null ? o.Rules : StationRule.None;
            if ((r & StationRule.Synthesis) != 0)
                return 1;
            if ((r & StationRule.SynthesisStage2) != 0)
                return 2;
            if ((r & StationRule.SynthesisStage3) != 0)
                return 3;
            return 0;
        }

        private static string GradeName(StationProgression progression, int grade)
            => progression != null && grade >= 0 && grade < progression.GradeCount ? progression.GetGrade(grade).DisplayName : null;

        /// <summary>상태 글 (색이 아니라 글로도 — 연 등급 · 고름 / 저절로 · 후보 등급).</summary>
        public static string StateText(UnlockChip chip, StationProgression progression)
        {
            string g = GradeName(progression, chip.Grade);
            switch (chip.State)
            {
                case UnlockChipState.Chosen: return g != null ? $"{g}에서 고름" : "고름";
                case UnlockChipState.Auto: return g != null ? $"{g}에서 저절로" : "저절로";
                case UnlockChipState.Choosing: return g != null ? $"고르는 중 · {g}" : "고르는 중";
                case UnlockChipState.Next:
                    if (chip.AutoNext)
                        return g != null ? $"다음 등급 ({g})에 저절로" : "다음 등급에 저절로";
                    return g != null ? $"다음 등급 ({g}) 후보" : "다음 등급 후보";
                default: return g != null ? $"{g} 후보" : "나중 후보";
            }
        }

        /// <summary>
        /// 이것이 여는 가지 (데이터에서): 합성 단계 규칙이 겹치는 레시피 수 + 그 분야 아이콘 · 규칙 조건 모듈 (<see cref="ModuleData.RequiredRule"/>) ·
        /// 규칙 조건 다리 (<see cref="BridgeResearchData.RequiredRule"/>). 아무것도 없으면 설명의 "대응:" · "열림:" 줄 (없으면 첫 줄).
        /// </summary>
        public static string Branches(UnlockOption o, IReadOnlyList<RecipeData> recipes, IReadOnlyList<ModuleData> modules, IReadOnlyList<BridgeResearchData> bridges)
        {
            if (o == null)
                return "";
            var rule = o.Rules;
            var sb = new StringBuilder();
            int count = 0;
            int fields = 0; // 분야 비트 (아이콘을 한 번씩)
            var icons = new StringBuilder();
            if (recipes != null)
            {
                for (int i = 0; i < recipes.Count; i++)
                {
                    var r = recipes[i];
                    if (r == null || (StationRules.ForSynthesisStage(r.Stage) & rule) == 0)
                        continue;
                    count++;
                    int bit = 1 << (int)r.ResearchCategory;
                    if ((fields & bit) != 0)
                        continue;
                    fields |= bit;
                    icons.Append(HudTheme.Icon(ResearchStatIcons.Field(null, r.ResearchCategory)));
                }
            }
            if (count > 0)
                sb.Append($"{HudTheme.Icon("module")} 레시피 {count} {icons}");
            bool first = true;
            if (modules != null)
            {
                for (int i = 0; i < modules.Count; i++)
                {
                    var m = modules[i];
                    if (m == null || m.RequiredRule == StationRule.None || (m.RequiredRule & rule) == 0)
                        continue;
                    if (first)
                    {
                        if (sb.Length > 0)
                            sb.Append(" · ");
                        sb.Append(HudTheme.Icon("construct")).Append(' ');
                        first = false;
                    }
                    else
                        sb.Append(" · ");
                    sb.Append(string.IsNullOrEmpty(m.DisplayName) ? m.name : m.DisplayName);
                }
            }
            first = true;
            if (bridges != null)
            {
                for (int i = 0; i < bridges.Count; i++)
                {
                    var b = bridges[i];
                    if (b == null || b.RequiredRule == StationRule.None || (b.RequiredRule & rule) == 0)
                        continue;
                    if (first)
                    {
                        if (sb.Length > 0)
                            sb.Append(" · ");
                        sb.Append("다리 ");
                        first = false;
                    }
                    else
                        sb.Append(" · ");
                    sb.Append(b.DisplayName);
                }
            }
            if (sb.Length > 0)
                return sb.ToString();
            return DescriptionLine(o.Description);
        }

        /// <summary>설명에서 "대응:" 줄 → 없으면 "열림:" 줄 → 없으면 첫 줄 (머리말은 뺌).</summary>
        public static string DescriptionLine(string description)
        {
            if (string.IsNullOrEmpty(description))
                return "";
            var lines = description.Split('\n');
            foreach (var prefix in new[] { "대응:", "열림:" })
                foreach (var line in lines)
                {
                    var t = line.Trim();
                    if (t.StartsWith(prefix))
                        return t.Substring(prefix.Length).Trim();
                }
            return lines[0].Trim();
        }

        // ---------------- 만들기 ----------------

        /// <summary>해금 선택 시스템이 있는 판에서만 (없으면 null = 줄 없음).</summary>
        public static UnlockRowView Create(HoloUi ui, RectTransform parent, StationSimulation sim)
        {
            var u = sim?.GetSystem<UnlockChoiceSystem>();
            if (ui == null || parent == null || u == null)
                return null;
            return new UnlockRowView(ui, parent, sim, u);
        }

        private UnlockRowView(HoloUi ui, RectTransform parent, StationSimulation sim, UnlockChoiceSystem u)
        {
            _ui = ui;
            _parent = parent;
            _sim = sim;
            _u = u;
            _panel = Object.FindFirstObjectByType<UnlockChoicePanel>(FindObjectsInactive.Include);
            CollectModules();

            // 뿌리 = 화면 왼쪽 위 (가운데 앵커 · 피벗 왼쪽 위, 배율 = 줄 배율), 아래는 모두 왼쪽 위 기준 자연 크기
            _root = HoloUi.Rect("UnlockRow", parent);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0f, 1f);
            _root.sizeDelta = Vector2.zero;

            // 줄 (누르면 펼침 · 접힘)
            _rowRect = HoloUi.Rect("Row", _root);
            HoloUi.Place(_rowRect, Vector2.zero, NaturalRow(0));
            ui.GlowPanel(_rowRect.gameObject, new Color(0.02f, 0.05f, 0.08f, 0.88f), HudTheme.AccentDim, 0f); // 바탕 + 테두리만 (테크 줄무늬가 칩을 덮지 않게)
            var rowBack = _rowRect.GetComponent<Image>();
            if (rowBack != null)
                rowBack.raycastTarget = true;
            var rowHit = _rowRect.gameObject.AddComponent<ResearchNodeHit>();
            rowHit.Click = Toggle;
            _label = ui.Label(_rowRect, "", 15f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(_label.rectTransform, new Vector2(Pad, 0f), new Vector2(LabelWidth, RowHeight));
            HoloUi.Glow(_label, 0.35f);
            _glows = Center("Glows", _rowRect);
            _chipParent = Center("Chips", _rowRect);

            // 둘째 줄: [고르기 · 등급] (고르는 중) + 안내 한 줄 (접힌 채 칩에 마우스)
            _lineRect = HoloUi.Rect("Line", _root);
            HoloUi.Place(_lineRect, new Vector2(0f, -(RowHeight + ResearchTreeLayout.TopRowGap)), NaturalLine);
            _pick = ui.TechButton(_lineRect, "고르기", 16f, Pick, clickSound: false);
            var prt = (RectTransform)_pick.transform;
            HoloUi.Place(prt, Vector2.zero, new Vector2(PickWidth, LineHeight));
            _pickLabel = _pick.GetComponentInChildren<TMP_Text>();
            if (_pickLabel != null)
                _pickLabel.margin = new Vector4(20f, 0f, 0f, 0f); // 왼쪽 빈 카드 그림 자리
            var card = HoloUi.Rect("Cards", prt);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 0.5f);
            card.anchoredPosition = new Vector2(10f, 0f);
            card.sizeDelta = new Vector2(16f, 16f);
            var cardImage = card.gameObject.AddComponent<Image>();
            cardImage.sprite = ResearchNodeSprites.Rule; // ④ 해금 선택 배지 · 칩 고르는 중 배지와 같은 빈 카드 그림
            cardImage.color = HudTheme.HoloBright;
            cardImage.raycastTarget = false;
            _caption = ui.Label(_lineRect, "", 14f, TextAlignmentOptions.MidlineLeft);
            _caption.overflowMode = TextOverflowModes.Truncate;
            HoloUi.Place(_caption.rectTransform, new Vector2(PickWidth + LineGap, 0f), new Vector2(CaptionWidth, LineHeight));
            _lineRect.gameObject.SetActive(false);

            // 펼친 목록
            _listRect = HoloUi.Rect("List", _root);
            HoloUi.Place(_listRect, Vector2.zero, NaturalList(0));
            ui.GlowPanel(_listRect.gameObject, new Color(0.02f, 0.045f, 0.07f, 0.94f), HudTheme.AccentDim, 0f);
            var listBack = _listRect.GetComponent<Image>();
            if (listBack != null)
                listBack.raycastTarget = true; // 목록 빈 곳 클릭이 뒤 (고정 카드 닫기)로 새지 않게
            _listRect.gameObject.SetActive(false);

            Refresh();
        }

        private static RectTransform Center(string name, RectTransform parent)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        /// <summary>규칙 조건 모듈 후보 (등급 해금 목록 + 레시피 결과, 겹치지 않게) — 한 번.</summary>
        private void CollectModules()
        {
            _modules.Clear();
            var p = _sim.Progression;
            for (int g = 0; g < p.GradeCount; g++)
            {
                var unlocks = p.GetGrade(g).Unlocks;
                if (unlocks == null)
                    continue;
                for (int i = 0; i < unlocks.Count; i++)
                    if (unlocks[i] != null && !_modules.Contains(unlocks[i]))
                        _modules.Add(unlocks[i]);
            }
            var recipes = _sim.Synthesis?.Recipes;
            if (recipes != null)
                for (int i = 0; i < recipes.Count; i++)
                {
                    var m = recipes[i] != null ? recipes[i].Result : null;
                    if (m != null && !_modules.Contains(m))
                        _modules.Add(m);
                }
        }

        /// <summary>칩 · 목록 줄을 필요한 만큼 (데이터 수가 늘면 늘어난 대로 — 처음 필요할 때 한 번).</summary>
        private void EnsureChips(int n)
        {
            while (_graphics.Count < n)
            {
                int index = _graphics.Count;
                var g = ResearchNodeGraphic.Create(_ui, _chipParent, _glows, ResearchNodeGraphic.Shape.Square, ChipGraphic, 22f, $"Chip{index}");
                g.Listen(() => HoverChip(index), () => UnhoverChip(index), Toggle);
                _graphics.Add(g);
                // 오른쪽 위 = 저절로 열림 작은 고리 (어두운 바탕 + 실선 고리)
                float corner = ChipGraphic * 0.5f - 3f;
                _ringBacks.Add(Badge(g.Root, "RingBack", RingSize + 4f, ResearchNodeSprites.CircleFill, new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, 0.95f), new Vector2(corner, corner)));
                _rings.Add(Badge(g.Root, "Ring", RingSize, ResearchNodeSprites.CircleOutline(NodeOutline.Solid), HudTheme.HoloBright, new Vector2(corner, corner)));
                // 오른쪽 아래 = 합성 단계 숫자
                _digitBacks.Add(Badge(g.Root, "DigitBack", DigitSize + 1f, ResearchNodeSprites.CircleFill, new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, 0.95f), new Vector2(corner, -corner)));
                var digit = _ui.Label(g.Root, "", 13f, TextAlignmentOptions.Center);
                var drt = digit.rectTransform;
                drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = new Vector2(corner, -corner);
                drt.sizeDelta = new Vector2(DigitSize, DigitSize);
                digit.fontStyle = FontStyles.Bold;
                digit.color = HudTheme.HoloBright;
                _digits.Add(digit);
                _shown.Add(new UnlockChip(null, (UnlockChipState)(-1), -9, false));
                _branches.Add(null);
                _entries.Add(CreateEntry(index));
            }
        }

        private static Image Badge(RectTransform parent, string name, float size, Sprite sprite, Color color, Vector2 at)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private Entry CreateEntry(int index)
        {
            var rt = HoloUi.Rect($"Entry{index}", _listRect);
            HoloUi.Place(rt, new Vector2(4f, -(ListPad + index * EntryHeight)), new Vector2(ListWidth - 8f, EntryHeight - 2f));
            var back = rt.gameObject.AddComponent<Image>();
            back.sprite = _ui.ButtonSprite;
            back.type = Image.Type.Sliced;
            back.color = Color.clear;
            back.raycastTarget = true; // 목록 줄에 마우스 = 그 칩에 마우스와 같음
            var hit = rt.gameObject.AddComponent<ResearchNodeHit>();
            hit.Enter = () => HoverEntry(index);
            hit.Exit = () => UnhoverEntry(index);
            var title = _ui.Label(rt, "", 15f, TextAlignmentOptions.MidlineLeft);
            title.overflowMode = TextOverflowModes.Truncate;
            HoloUi.Place(title.rectTransform, new Vector2(8f, -1f), new Vector2(ListWidth - 24f, 20f));
            var branch = _ui.Label(rt, "", 13f, TextAlignmentOptions.MidlineLeft);
            branch.overflowMode = TextOverflowModes.Truncate;
            branch.color = HoloUi.MutedColor;
            HoloUi.Place(branch.rectTransform, new Vector2(8f + EntryIndent, -19f), new Vector2(ListWidth - 24f - EntryIndent, 17f));
            return new Entry { Rect = rt, Back = back, Title = title, Branch = branch };
        }

        // ---------------- ITopLeftRow ----------------

        public void Place(ResearchTreeLayout layout)
        {
            _layout = layout;
            _hasLayout = true;
            _arranged = false;
            Arrange();
        }

        /// <summary>0.25초마다: 칩 상태 (바뀐 칩만 모양 · 글), 고르는 중 줄, 펼친 목록 글 · 경고 카드 줄 자리.</summary>
        public void Refresh()
        {
            int n = Fill(_u, _chips);
            bool shape = n != _shownCount;
            EnsureChips(n);
            for (int i = 0; i < _graphics.Count; i++)
            {
                bool on = i < n;
                _graphics[i].SetVisible(on);
                if (_entries[i].Rect.gameObject.activeSelf != on)
                    _entries[i].Rect.gameObject.SetActive(on);
                if (!on || _chips[i].Same(_shown[i]))
                    continue;
                ApplyChip(i);
            }
            _shownCount = n;
            bool pending = _u.Pending;
            if (pending != _pending)
            {
                _pending = pending;
                shape = true;
            }
            if (pending && _u.OfferGrade != _pickGrade)
            {
                _pickGrade = _u.OfferGrade; // 글은 고르는 등급이 바뀔 때만
                string g = GradeName(_sim.Progression, _pickGrade);
                SetText(_pickLabel, ref _pickShown, g != null ? $"고르기 · {g}" : "고르기");
            }
            if (_expanded)
            {
                RefreshEntries();
                if (FindWarningBar())
                    shape = true;
            }
            if (shape)
                _arranged = false;
            RefreshLine();
            Arrange();
        }

        private int _shownCount = -1;
        private int _pickGrade = -9;

        private void ApplyChip(int i)
        {
            var chip = _chips[i];
            var g = _graphics[i];
            g.SetLook(LookOf(chip.State), 0f);
            g.SetIcon(IconOf(chip.Option));
            g.SetRuleBadge(HasCardBadge(chip.State)); // 왼쪽 아래 빈 카드 (④ 레시피 "해금 선택 필요" 배지와 같은 그림)
            bool ring = HasRing(chip.State);
            _rings[i].enabled = _ringBacks[i].enabled = ring;
            int stage = StageOf(chip.Option);
            _digitBacks[i].enabled = stage > 0;
            string digit = stage > 0 ? stage.ToString() : "";
            if (_digits[i].text != digit)
                _digits[i].SetText(digit);
            float b = LookOf(chip.State).Brightness;
            _digits[i].color = NodeLooks.Tint(Mathf.Max(0.45f, b));
            _rings[i].color = NodeLooks.Tint(1f);
            if (_shown[i].Option != chip.Option)
                _branches[i] = null; // 다른 후보가 그 자리에 옴 (데이터가 바뀜)
            _shown[i] = chip;
            if (_hoverChip == i || _hoverEntry == i)
                _captionFor = -2; // 안내 한 줄 · 목록 글을 다시
        }

        /// <summary>펼친 목록 글 (바뀐 줄만 — 글은 그 칩 상태가 바뀔 때만 다시 만듦).</summary>
        private void RefreshEntries()
        {
            var recipes = _sim.Synthesis?.Recipes;
            var bridges = _sim.ResearchExpansion?.Bridges;
            for (int i = 0; i < _shownCount; i++)
            {
                var chip = _chips[i];
                var e = _entries[i];
                if (!e.HasChip || !chip.Same(e.Chip))
                {
                    e.Chip = chip;
                    e.HasChip = true;
                    SetText(e.Title, ref e.TitleShown, $"{HudTheme.Icon(IconOf(chip.Option))} <b>{chip.Option.DisplayName}</b>  <size=86%><color={HudText.Muted}>{StateText(chip, _sim.Progression)}</color></size>");
                }
                if (_branches[i] == null)
                    _branches[i] = "→ " + Branches(chip.Option, recipes, _modules, bridges); // 데이터는 판 동안 그대로 — 한 번
                SetText(e.Branch, ref e.BranchShown, _branches[i]);
                bool hover = _hoverChip == i || _hoverEntry == i;
                var c = hover ? NodeLooks.Tint(1f, 0.16f) : Color.clear;
                if (e.Back.color != c)
                    e.Back.color = c;
            }
        }

        /// <summary>둘째 줄: 고르는 중 = [고르기] + (마우스 칩 이름 · 상태), 접힌 채 칩에 마우스 = 안내 한 줄만.</summary>
        private void RefreshLine()
        {
            int hover = _hoverChip >= 0 ? _hoverChip : -1;
            bool caption = hover >= 0 && hover < _shownCount && !_expanded;
            bool line = _pending || caption;
            if (line != _lineShown)
            {
                _lineShown = line;
                _arranged = false;
            }
            if (_pick.gameObject.activeSelf != _pending)
            {
                _pick.gameObject.SetActive(_pending);
                _arranged = false;
            }
            int want = caption ? hover : -1;
            if (want != _captionFor)
            {
                _captionFor = want;
                string text = "";
                if (want >= 0)
                {
                    var chip = _chips[want];
                    text = $"{HudTheme.Icon(IconOf(chip.Option))} <b>{chip.Option.DisplayName}</b>  <color={HudText.Muted}>{StateText(chip, _sim.Progression)}</color>";
                }
                SetText(_caption, ref _captionShown, text);
            }
        }

        public void Tick(float time)
        {
            for (int i = 0; i < _shownCount; i++)
                _graphics[i].Animate(time, 0f, 0f, _hoverChip == i || _hoverEntry == i ? 1f : 0f);
        }

        public void AddRects(List<Rect> list)
        {
            if (_hasLayout && _arranged)
                _stack.AddRects(list, withList: false);
        }

        public Rect Popup => _hasLayout && _arranged && _expanded ? _stack.List : default;

        public float Bottom => _hasLayout && _arranged ? _stack.Bottom : float.MaxValue;

        public StationRule Marked
        {
            get
            {
                int i = _hoverChip >= 0 ? _hoverChip : _hoverEntry;
                return i >= 0 && i < _shownCount ? _chips[i].Option.Rules : StationRule.None;
            }
        }

        public bool Collapse()
        {
            if (!_expanded)
                return false;
            _expanded = false;
            _hoverEntry = -1;
            _arranged = false;
            RefreshLine();
            Arrange();
            return true;
        }

        public void Reset()
        {
            _expanded = false;
            _hoverChip = _hoverEntry = -1;
            _arranged = false;
            RefreshLine();
            Arrange();
        }

        public bool Covering => _panel != null && _panel.IsOpen;

        public bool KeepsOpen(object window) => _panel != null && ReferenceEquals(window, _panel);

        // ---------------- 조작 ----------------

        private void Toggle()
        {
            _expanded = !_expanded;
            _hoverEntry = -1;
            _arranged = false;
            AudioService.TryPlay(l => _expanded ? l.UiOpen : l.UiClose);
            if (_expanded)
            {
                _nextBarSearch = 0f;
                FindWarningBar();
                RefreshEntries();
            }
            RefreshLine();
            Arrange();
        }

        private void Pick()
        {
            if (_panel == null)
                _panel = Object.FindFirstObjectByType<UnlockChoicePanel>(FindObjectsInactive.Include);
            if (_panel == null || !_u.Pending)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            _panel.Open(); // 연구 화면은 닫지 않음 (KeepsOpen) — 창이 위에 뜸 (그 창이 소리를 냄)
        }

        private void HoverChip(int index)
        {
            if (_hoverChip == index)
                return;
            _hoverChip = index;
            AudioService.TryPlay(l => l.UiHover);
            if (_expanded)
                RefreshEntries();
            RefreshLine();
            Arrange();
        }

        private void UnhoverChip(int index)
        {
            if (_hoverChip != index)
                return;
            _hoverChip = -1;
            if (_expanded)
                RefreshEntries();
            RefreshLine();
            Arrange();
        }

        private void HoverEntry(int index)
        {
            if (_hoverEntry == index || !_expanded)
                return;
            _hoverEntry = index;
            RefreshEntries();
        }

        private void UnhoverEntry(int index)
        {
            if (_hoverEntry != index)
                return;
            _hoverEntry = -1;
            if (_expanded)
                RefreshEntries();
        }

        // ---------------- 자리 ----------------

        /// <summary>경고 카드 줄 (HUD 위 가운데, 연구 화면 위에 그려짐) 자리 — 펼친 목록이 그 왼쪽에서 끝나게. 바뀌었으면 true.</summary>
        private bool FindWarningBar()
        {
            if (_barView == null && Time.unscaledTime >= _nextBarSearch)
            {
                _nextBarSearch = Time.unscaledTime + WarningBarSearchSeconds;
                _barView = Object.FindFirstObjectByType<WarningCardBar>();
            }
            var bar = default(Rect);
            if (_barView != null && _barView.isActiveAndEnabled)
            {
                ((RectTransform)_barView.transform).GetWorldCorners(_corners);
                Vector2 a = _parent.InverseTransformPoint(_corners[0]), b = _parent.InverseTransformPoint(_corners[2]);
                var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                if (r.width > 1f)
                    bar = r;
            }
            bool changed = Mathf.Abs(bar.xMin - _bar.xMin) > 0.5f || Mathf.Abs(bar.width - _bar.width) > 0.5f || Mathf.Abs(bar.yMin - _bar.yMin) > 0.5f;
            _bar = bar;
            return changed;
        }

        /// <summary>줄 · 둘째 줄 · 펼친 목록 자리 (<see cref="ResearchTreeLayout.StackTopRow"/>) — 바뀔 때만.</summary>
        private void Arrange()
        {
            if (!_hasLayout || _arranged || _shownCount < 0)
                return;
            _arranged = true;
            int n = Mathf.Max(0, _shownCount);
            var rowSize = NaturalRow(n);
            _stack = _layout.StackTopRow(rowSize, _lineShown ? NaturalLine : Vector2.zero, _expanded ? NaturalList(n) : Vector2.zero, _expanded ? _bar : default);
            float s = Mathf.Max(0.01f, _stack.Scale);
            float top = _layout.TopRowY;
            _root.anchoredPosition = new Vector2(_layout.TopRowX, top);
            _root.localScale = new Vector3(s, s, 1f);

            float rowWidth = _stack.Row.width / s;
            _rowRect.sizeDelta = new Vector2(rowWidth, RowHeight);
            float x0 = Pad + LabelWidth + Pad + ChipSize * 0.5f - rowWidth * 0.5f;
            for (int i = 0; i < n; i++)
                _graphics[i].Place(new Vector2(x0 + i * (ChipSize + ChipGap), 0f), ChipSize / ChipGraphic);
            SetText(_label, ref _labelShown, _expanded ? "<b>해금</b> <size=80%>▲</size>" : "<b>해금</b> <size=80%>▼</size>");

            if (_lineRect.gameObject.activeSelf != _lineShown)
                _lineRect.gameObject.SetActive(_lineShown);
            if (_lineShown)
            {
                float w = _stack.Line.width / s;
                _lineRect.anchoredPosition = new Vector2(0f, (_stack.Line.yMax - top) / s);
                _lineRect.sizeDelta = new Vector2(w, LineHeight);
                float cx = _pending ? PickWidth + LineGap : 0f;
                var crt = _caption.rectTransform;
                crt.anchoredPosition = new Vector2(cx, 0f);
                crt.sizeDelta = new Vector2(Mathf.Max(40f, w - cx), LineHeight);
            }

            if (_listRect.gameObject.activeSelf != _expanded)
                _listRect.gameObject.SetActive(_expanded);
            if (_expanded)
            {
                float w = _stack.List.width / s;
                _listRect.anchoredPosition = new Vector2(0f, (_stack.List.yMax - top) / s);
                _listRect.sizeDelta = new Vector2(w, _stack.List.height / s);
                if (Mathf.Abs(w - _listWidth) > 0.5f)
                {
                    _listWidth = w;
                    for (int i = 0; i < _entries.Count; i++)
                    {
                        var e = _entries[i];
                        e.Rect.sizeDelta = new Vector2(w - 8f, EntryHeight - 2f);
                        e.Title.rectTransform.sizeDelta = new Vector2(w - 24f, 20f);
                        e.Branch.rectTransform.sizeDelta = new Vector2(w - 24f - EntryIndent, 17f);
                    }
                }
            }
        }

        private static void SetText(TMP_Text label, ref string shown, string text)
        {
            if (label == null || shown == text)
                return;
            shown = text;
            label.SetText(text);
        }

        // ---------------- 확인용 ----------------

        /// <summary>지금 칩 수.</summary>
        public int Count => Mathf.Max(0, _shownCount);

        /// <summary>펼쳐 있는지.</summary>
        public bool Expanded => _expanded;

        /// <summary>그 칩 상태.</summary>
        public UnlockChip ChipAt(int index) => index >= 0 && index < _shownCount ? _chips[index] : default;

        /// <summary>지금 자리 (연구 화면 가운데 기준).</summary>
        public ResearchTreeLayout.TopRowStack Stack => _stack;
    }
}
