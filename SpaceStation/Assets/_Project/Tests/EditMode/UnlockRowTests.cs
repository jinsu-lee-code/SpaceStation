using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑤ 해금 줄 (타이쿤판, docs/DESIGN_research_screen.md 1-5 ⑥ · 3장 ⑤): 칩 상태 = 해금 선택 시스템 상태 (고름 · 저절로 · 고르는 중 · 다음 등급 후보 · 빈자리) ·
    /// 칩 모양이 색 없이 구분됨 · 실제 설정 9칩 순서 · 있는 HUD 아이콘 · 여는 가지 글 (데이터) · 자리 (5 화면, 접힘 · 고르는 중 · 펼침 · 경보 배너 · 카드 · 경고 카드 줄).
    /// </summary>
    public class UnlockRowTests
    {
        private const float Eps = 1e-3f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private UnlockChoiceConfig _choices;
        private ModuleData _core;
        private UnlockOption _s1, _heat, _meteor, _s2, _social, _policy, _radiation, _s3, _contact;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_heatMinGrade").intValue = 0;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.ApplyModifiedPropertiesWithoutUndo();
            _core = Create<ModuleData>();
            _core.name = "MD_TestCore";

            // 등급 0 ~ 6 (인구 0 · 10 · … · 60), 이름 = 게임과 같게
            string[] names = { "등급 없음", "소형", "중형", "대형", "도시급", "국가급", "대륙급" };
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("_displayName").stringValue = names[i];
                e.FindPropertyRelative("_minPopulation").intValue = i * 10;
                e.FindPropertyRelative("_minModules").intValue = 0;
                e.FindPropertyRelative("_unlocks").arraySize = 0;
            }
            g.ApplyModifiedPropertiesWithoutUndo();

            // 게임 설정과 같은 모양 (Setup Unlock Choices): 중형 = 합성 1 · 열 / 대형 = 유성우 / 도시 = 합성 2 · 사회 / 국가 = 정책 확장 · 방사선 / 대륙 = 합성 3 · 방문 세력
            _s1 = new UnlockOption("synthesis1", "합성 1단계", "열림: 1단계 레시피", StationRule.Synthesis);
            _heat = new UnlockOption("heat", "칸 단위 열", "위기: 과열\n대응: 방열판 건설 · 열 지도", StationRule.Heat);
            _meteor = new UnlockOption("meteor-shower", "유성우 방향 예보", "", StationRule.MeteorShower);
            _s2 = new UnlockOption("synthesis2", "합성 2단계", "", StationRule.SynthesisStage2);
            _social = new UnlockOption("social-crisis", "사회 사건", "위기: 파업\n대응: 무마 · 강경 대응", StationRule.SocialCrisis);
            _policy = new UnlockOption("policy-expansion", "정책 슬롯 확장", "정책 슬롯이 늘어납니다.\n상시 정책을 더 많이", StationRule.PolicyExpansion);
            _radiation = new UnlockOption("radiation", "방사선 차폐", "", StationRule.Radiation);
            _s3 = new UnlockOption("synthesis3", "합성 3단계", "", StationRule.SynthesisStage3);
            _contact = new UnlockOption("contact", "방문 세력", "", StationRule.Contact | StationRule.FleetRaid);
            _choices = Create<UnlockChoiceConfig>();
            _choices.SetGrades(new List<UnlockGradeEntry>
            {
                new UnlockGradeEntry(1, StationRule.Policies | StationRule.Exile),
                new UnlockGradeEntry(2, StationRule.None, _s1, _heat),
                new UnlockGradeEntry(3, StationRule.None, _meteor),
                new UnlockGradeEntry(4, StationRule.None, _s2, _social),
                new UnlockGradeEntry(5, StationRule.None, _policy, _radiation),
                new UnlockGradeEntry(6, StationRule.None, _s3, _contact),
            });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ---------------- 칩 상태 = 시스템 상태 ----------------

        [Test]
        public void Chips_FollowUnlockChoiceState()
        {
            var (sim, u) = Sim();
            var chips = new List<UnlockChip>();
            Assert.AreEqual(9, UnlockRowView.Fill(u, chips), "후보 수대로 (지금 9)");
            CollectionAssert.AreEqual(new[] { "synthesis1", "heat", "meteor-shower", "synthesis2", "social-crisis", "policy-expansion", "radiation", "synthesis3", "contact" }, Keys(chips), "설정 순서");
            AssertStates(u, chips, "처음 (다음 등급 = 소형, 후보 없음)", L, L, L, L, L, L, L, L, L);
            Assert.AreEqual(2, chips[0].Grade, "빈자리 = 후보가 되는 등급");

            Reach(sim, u, 1);
            AssertStates(u, chips, "소형", N, N, L, L, L, L, L, L, L);
            Assert.AreEqual(2, chips[0].Grade, "다음 등급 = 중형");

            Reach(sim, u, 2);
            AssertStates(u, chips, "중형 고르는 중", C, C, N, L, L, L, L, L, L);
            Assert.AreEqual(2, chips[0].Grade, "고르는 등급");
            Assert.AreEqual(3, chips[2].Grade, "다음 등급 = 대형");

            u.Choose(0); // 합성 1 고름 · 열은 다음 등급 후보로 넘어감
            AssertStates(u, chips, "합성 1 고름", P, N, N, L, L, L, L, L, L);
            Assert.AreEqual(2, chips[0].Grade, "연 등급");
            Assert.IsFalse(chips[1].AutoNext, "넘어간 후보 = 아직 (다음 등급 후보)");

            Reach(sim, u, 3);
            AssertStates(u, chips, "대형 고르는 중 (넘어온 열 + 유성우) · 도시급 후보 = 아직", P, C, C, N, N, L, L, L, L);
            Assert.AreEqual("heat", u.Offer[0].Option.Key, "넘어온 후보가 앞");
            u.Choose(1); // 유성우 고름 · 열은 또 안 고름 → 다음 등급에 저절로
            AssertStates(u, chips, "유성우 고름", P, N, P, N, N, L, L, L, L);
            Assert.IsTrue(chips[1].AutoNext, "다음 등급에 저절로 열릴 것");
            Assert.AreEqual(4, chips[1].Grade);

            Reach(sim, u, 4);
            AssertStates(u, chips, "도시급: 열 저절로 · 합성 2 · 사회 고르는 중", P, A, P, C, C, N, N, L, L);
            Assert.AreEqual(4, chips[1].Grade, "저절로 연 등급");

            u.Choose(1); // 사회 사건 고름 · 합성 2 넘어감
            Reach(sim, u, 5);
            Assert.AreEqual("radiation", u.Offer[2].Option.Key, "후보 = 넘어온 합성 2 · 정책 확장 · 방사선");
            u.Choose(2); // 방사선 고름
            AssertStates(u, chips, "국가급 방사선 고름", P, A, P, N, P, N, P, N, N);
            Assert.IsTrue(chips[3].AutoNext, "합성 2 = 두 번 넘어옴 → 다음 등급에 저절로");
            Assert.IsFalse(chips[5].AutoNext, "정책 확장 = 처음 넘어감");

            Reach(sim, u, 6); // 마지막 등급: 합성 2 저절로 · 정책 확장 · 합성 3 · 방문 세력 후보
            AssertStates(u, chips, "대륙급 고르는 중", P, A, P, A, P, C, P, C, C);
            Assert.AreEqual("synthesis3", u.Offer[1].Option.Key, "후보 = 넘어온 정책 확장 · 합성 3 · 방문 세력");
            u.Choose(1); // 합성 3 고름 → 마지막 등급이라 나머지 모두 저절로
            AssertStates(u, chips, "모두 열림", P, A, P, A, P, A, P, P, A);
            Assert.IsFalse(u.Pending);

            // 시스템 판정과 하나하나 같음
            for (int i = 0; i < chips.Count; i++)
            {
                var o = chips[i].Option;
                Assert.IsTrue(u.IsOpened(o));
                Assert.AreEqual(u.OpenedByChoice(o) ? UnlockChipState.Chosen : UnlockChipState.Auto, chips[i].State, o.Key);
                Assert.AreEqual(u.OpenedGrade(o), chips[i].Grade, o.Key);
            }
        }

        [Test]
        public void Chips_SaveRoundTrip_OldSaveShowsChosen()
        {
            var (sim, u) = Sim();
            Reach(sim, u, 2);
            u.Choose(0);
            Reach(sim, u, 3);
            u.Choose(1);
            Reach(sim, u, 4); // 열 저절로
            var before = new List<UnlockChip>();
            UnlockRowView.Fill(u, before);
            string state = u.Capture(_ => -1);

            var (copySim, copy) = Sim();
            copySim.Progression.Evaluate(40, 0);
            copy.Restore(state, _ => null);
            var after = new List<UnlockChip>();
            UnlockRowView.Fill(copy, after);
            Assert.AreEqual(before.Count, after.Count);
            for (int i = 0; i < before.Count; i++)
            {
                Assert.AreEqual(before[i].State, after[i].State, before[i].Option.Key);
                Assert.AreEqual(before[i].Grade, after[i].Grade, before[i].Option.Key);
            }
            Assert.AreEqual(UnlockChipState.Auto, after[1].State, "저절로 기록이 세이브를 지남");

            string old = System.Text.RegularExpressions.Regex.Replace(state, ",\"Opened(Chosen|Grade)\":\\[[^\\]]*\\]", "");
            var (oldSim, oldU) = Sim();
            oldSim.Progression.Evaluate(40, 0);
            oldU.Restore(old, _ => null);
            UnlockRowView.Fill(oldU, after);
            Assert.AreEqual(UnlockChipState.Chosen, after[1].State, "옛 세이브 = 고름");
            Assert.AreEqual(-1, after[1].Grade, "옛 세이브 = 등급 모름");
            Assert.AreEqual("고름", UnlockRowView.StateText(after[1], oldSim.Progression), "등급을 모르면 글에서 뺌");
            Assert.AreEqual(UnlockChipState.Choosing, after[3].State, "대기 후보는 그대로");
        }

        [Test]
        public void StateText_Words_NoNbsp()
        {
            var (sim, u) = Sim();
            var p = sim.Progression;
            Assert.AreEqual("중형에서 고름", UnlockRowView.StateText(new UnlockChip(_s1, UnlockChipState.Chosen, 2, false), p));
            Assert.AreEqual("도시급에서 저절로", UnlockRowView.StateText(new UnlockChip(_heat, UnlockChipState.Auto, 4, false), p));
            Assert.AreEqual("고르는 중 · 중형", UnlockRowView.StateText(new UnlockChip(_s1, UnlockChipState.Choosing, 2, false), p));
            Assert.AreEqual("다음 등급 (대형) 후보", UnlockRowView.StateText(new UnlockChip(_meteor, UnlockChipState.Next, 3, false), p));
            Assert.AreEqual("다음 등급 (도시급)에 저절로", UnlockRowView.StateText(new UnlockChip(_heat, UnlockChipState.Next, 4, true), p));
            Assert.AreEqual("국가급 후보", UnlockRowView.StateText(new UnlockChip(_policy, UnlockChipState.Later, 5, false), p));
            foreach (UnlockChipState s in System.Enum.GetValues(typeof(UnlockChipState)))
                StringAssert.DoesNotContain("\u00a0", UnlockRowView.StateText(new UnlockChip(_s1, s, 3, false), p), "글꼴에 없는 U+00A0 금지");
        }

        // ---------------- 모양 · 아이콘 ----------------

        [Test]
        public void Looks_DifferWithoutColor()
        {
            var states = (UnlockChipState[])System.Enum.GetValues(typeof(UnlockChipState));
            for (int i = 0; i < states.Length; i++)
            {
                for (int j = i + 1; j < states.Length; j++)
                {
                    var a = UnlockRowView.LookOf(states[i]);
                    var c = UnlockRowView.LookOf(states[j]);
                    bool bright = Mathf.Abs(a.Brightness - c.Brightness) > 0.15f + 1e-4f;
                    bool other = a.Motion != c.Motion || a.Outline != c.Outline || a.Filled != c.Filled
                                 || UnlockRowView.HasRing(states[i]) != UnlockRowView.HasRing(states[j])
                                 || UnlockRowView.HasCardBadge(states[i]) != UnlockRowView.HasCardBadge(states[j]);
                    Assert.IsTrue(bright || other, $"{states[i]} ↔ {states[j]}: 흑백에서 구분 안 됨");
                }
            }
            Assert.AreEqual(NodeLooks.Lit.Brightness, UnlockRowView.LookOf(UnlockChipState.Chosen).Brightness, Eps, "고름 = 켜짐");
            Assert.IsTrue(UnlockRowView.HasRing(UnlockChipState.Auto), "저절로 = 켜짐 + 작은 고리");
            Assert.IsFalse(UnlockRowView.HasRing(UnlockChipState.Chosen));
            Assert.AreEqual(NodeMotion.Blink, UnlockRowView.LookOf(UnlockChipState.Choosing).Motion, "고르는 중 = 깜빡임");
            Assert.IsTrue(UnlockRowView.HasCardBadge(UnlockChipState.Choosing), "고르는 중 = 빈 카드 배지");
            Assert.AreEqual(NodeOutline.Thin, UnlockRowView.LookOf(UnlockChipState.Next).Outline, "다음 등급 후보 = 아직 (가는 실선)");
            Assert.AreEqual(NodeOutline.Dashed, UnlockRowView.LookOf(UnlockChipState.Later).Outline, "그 뒤 = 빈자리 (점선)");
        }

        [Test]
        public void GameConfig_NineChipsInOrder_ExistingIcons()
        {
            var config = AssetDatabase.LoadAssetAtPath<UnlockChoiceConfig>("Assets/_Project/Data/Tycoon/UnlockChoiceConfig.asset");
            Assert.IsNotNull(config, "타이쿤 해금 설정");
            _choices = config;
            var (_, u) = Sim();
            var chips = new List<UnlockChip>();
            UnlockRowView.Fill(u, chips);
            CollectionAssert.AreEqual(new[] { "synthesis1", "heat", "meteor-shower", "synthesis2", "social-crisis", "policy-expansion", "radiation", "synthesis3", "contact" }, Keys(chips),
                "설계 1-5 ⑥ 순서 (데이터 개수대로 — 늘면 늘어난 대로)");
            var icons = HudIconNames();
            Assert.Greater(icons.Count, 20, "HUD 아이콘 목록을 읽음");
            foreach (var c in chips)
                Assert.IsTrue(icons.Contains(UnlockRowView.IconOf(c.Option)), $"{c.Option.Key} → {UnlockRowView.IconOf(c.Option)} 없는 아이콘");
            var stages = new int[chips.Count];
            for (int i = 0; i < stages.Length; i++)
                stages[i] = UnlockRowView.StageOf(chips[i].Option);
            CollectionAssert.AreEqual(new[] { 1, 0, 0, 2, 0, 0, 0, 3, 0 }, stages, "합성 칩 셋 = 단계 숫자");
            Assert.AreEqual("module", UnlockRowView.IconOf(_s1));
            Assert.AreEqual("adj_meteor", UnlockRowView.IconOf(_meteor));
            Assert.AreEqual("adj_ship", UnlockRowView.IconOf(_contact));
        }

        [Test]
        public void Branches_FromData_ElseDescriptionLine()
        {
            var recipes = new List<RecipeData> { Recipe(1, "Production"), Recipe(1, "Habitation"), Recipe(1, "Production"), Recipe(2, "Energy"), Recipe(3, "Defense") };
            var radiator = Create<ModuleData>();
            radiator.name = "MD_TestRadiator";
            var so = new SerializedObject(radiator);
            so.FindProperty("_displayName").stringValue = "방열판";
            so.FindProperty("_requiredRule").intValue = (int)StationRule.Heat;
            so.ApplyModifiedPropertiesWithoutUndo();
            var plain = Create<ModuleData>();
            var bridge = Create<BridgeResearchData>();
            var bso = new SerializedObject(bridge);
            bso.FindProperty("_displayName").stringValue = "열 회수";
            bso.FindProperty("_requiredRule").intValue = (int)StationRule.Heat;
            bso.ApplyModifiedPropertiesWithoutUndo();
            var modules = new List<ModuleData> { plain, radiator };
            var bridges = new List<BridgeResearchData> { bridge };

            string s1 = UnlockRowView.Branches(_s1, recipes, modules, bridges);
            StringAssert.Contains("레시피 3", s1, "1단계 레시피 셋");
            StringAssert.Contains(HudTheme.Icon("production"), s1, "그 레시피가 있는 분야 아이콘");
            StringAssert.Contains(HudTheme.Icon("population"), s1);
            StringAssert.DoesNotContain(HudTheme.Icon("power"), s1, "2단계 (에너지)는 빠짐");
            StringAssert.Contains("레시피 1", UnlockRowView.Branches(_s3, recipes, modules, bridges), "3단계 이상");
            string heat = UnlockRowView.Branches(_heat, recipes, modules, bridges);
            StringAssert.Contains("방열판", heat, "규칙 조건 모듈");
            StringAssert.Contains("다리 열 회수", heat, "규칙 조건 다리");
            StringAssert.DoesNotContain("레시피", heat);
            Assert.AreEqual("무마 · 강경 대응", UnlockRowView.Branches(_social, recipes, modules, bridges), "데이터에 없으면 설명의 대응 줄");
            Assert.AreEqual("정책 슬롯이 늘어납니다.", UnlockRowView.Branches(_policy, recipes, modules, bridges), "대응 · 열림 줄이 없으면 첫 줄");
            Assert.AreEqual("1단계 레시피", UnlockRowView.DescriptionLine("모듈을 합칩니다.\n열림: 1단계 레시피"));
            foreach (var o in new[] { _s1, _heat, _social, _policy })
                StringAssert.DoesNotContain("\u00a0", UnlockRowView.Branches(o, recipes, modules, bridges), "U+00A0 금지");
        }

        // ---------------- 자리 ----------------

        private static readonly Vector2[] Canvases =
        {
            new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1080f),
            new Vector2(1663f, 1247f), // 4:3 화면 (CanvasScaler 가로 · 세로 반반)
            new Vector2(1477f, 831f),  // UI 크기 130 %
        };

        [Test]
        public void Layout_RowLineList_NoOverlap_AllScreens()
        {
            var row = UnlockRowView.NaturalRow(9);
            var avoid = new List<Rect>();
            var extra = new List<Rect>();
            var cardSize = new Vector2(ResearchNodeCard.Width, 340f);
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                var resource = l.ResourceNominal();
                float rightY = l.RightNeighborY(resource.yMin);
                var screen = new Rect(-canvas.x * 0.5f + 14f, -canvas.y * 0.5f + 14f, canvas.x - 28f, canvas.y - 28f); // 모서리 꺾쇠 안
                var others = new List<(string, Rect)>
                {
                    ("탭 머리", l.TabHead), ("분야 이름", l.TitleRect), ("칩 줄", l.ChipRowRect), ("줄기", l.StemRect), ("Esc", l.Esc), ("안내 줄", l.Hint),
                    ("모형", l.OctaRect), ("자원 창", resource), ("사건 배너", new Rect(-ResearchTreeLayout.EventBannerHalf, l.Top - 16f - 100f, 2f * ResearchTreeLayout.EventBannerHalf, 100f)),
                };
                foreach (var side in ResearchScreenLayout.Sides)
                    others.Add(($"{side} 이웃", ResearchTreeLayout.NeighborRect(side, side == ResearchScreenSide.Right ? new Vector2(l.SideX, rightY) : l.Neighbor(side))));
                foreach (bool pending in new[] { false, true })
                {
                    foreach (bool expanded in new[] { false, true })
                    {
                        string at = $"{canvas.x}×{canvas.y} 고르는 중 {pending} 펼침 {expanded}";
                        var stack = l.StackTopRow(row, pending ? UnlockRowView.NaturalLine : Vector2.zero, expanded ? UnlockRowView.NaturalList(9) : Vector2.zero);
                        var parts = new List<Rect>();
                        stack.AddRects(parts);
                        Assert.AreEqual(1 + (pending ? 1 : 0) + (expanded ? 1 : 0), parts.Count, at);
                        Assert.GreaterOrEqual(stack.Scale, 0.7f, $"{at}: 칩이 너무 작아지지 않음 ({stack.Scale})");
                        Assert.AreEqual(row.x * stack.Scale, stack.Row.width, 0.01f, $"{at}: 줄은 다 들어감 (칩을 자르지 않음)");
                        if (expanded)
                            Assert.GreaterOrEqual(stack.List.width, ResearchTreeLayout.TopRowListMinWidth * stack.Scale - Eps, $"{at}: 목록 폭");
                        var notice = l.NoticeColumnAt(stack.Bottom);
                        foreach (var p in parts)
                        {
                            Assert.IsTrue(Inside(screen, p), $"{at}: {p} 화면 안 · 꺾쇠 안");
                            foreach (var (name, rect) in others)
                                Assert.IsFalse(p.Overlaps(rect), $"{at}: {p} ↔ {name} {rect}");
                            Assert.IsFalse(p.Overlaps(notice), $"{at}: {p} ↔ 경보 배너 칸 {notice}");
                            Assert.IsFalse(p.Overlaps(l.NoticeColumn) && !expanded, $"{at}: 접힌 줄 ↔ 원래 경보 배너 칸");
                        }
                        // 경보 배너 칸 (옮겨진): 화면 안 · 왼쪽 이웃 · 탭 머리 · 분야 이름 · 칩 줄 · 다리 자리와 안 겹침
                        Assert.IsTrue(Inside(screen, notice), $"{at}: 경보 배너 칸 화면 안 {notice}");
                        foreach (var (name, rect) in others)
                            Assert.IsFalse(notice.Overlaps(rect), $"{at}: 경보 배너 칸 {notice} ↔ {name} {rect}");
                        var slot = l.BridgeSlot(ResearchScreenSide.Left, rightY);
                        float half = ResearchTreeLayout.BridgeReserve * 0.5f;
                        Assert.IsFalse(notice.Overlaps(new Rect(slot.x - half, slot.y - half, 2f * half, 2f * half)), $"{at}: 경보 배너 칸 ↔ 왼쪽 다리 자리");
                        if (!expanded)
                            Assert.AreEqual(l.NoticeColumn, notice, $"{at}: 접혀 있으면 경보 배너 칸은 제자리");
                        else
                            Assert.Less(notice.yMax, stack.Bottom, $"{at}: 펼치면 배너 칸은 목록 아래");
                        // 배너 자체 (배율 · 자리)가 칸 안
                        EarlyWarningView.ResearchFit(canvas.x, Mathf.Min(0f, stack.Bottom - l.Top), l.LeftNeighborTopFromTop, out float s, out var o);
                        Assert.GreaterOrEqual(s, EarlyWarningView.MinFitScale - Eps, at);
                        foreach (float width in new[] { EarlyWarningView.BannerWidth, EarlyWarningView.ShowerWidth })
                        {
                            Assert.GreaterOrEqual(o.x - width * 0.5f * s, notice.xMin - Eps, $"{at}: 배너 왼쪽 끝");
                            Assert.LessOrEqual(o.x + width * 0.5f * s, notice.xMax + Eps, $"{at}: 배너 오른쪽 끝");
                        }
                        float showerBottom = l.Top + o.y + (EarlyWarningView.ShowerTop - EarlyWarningView.BannerHeight) * s;
                        Assert.Greater(showerBottom, l.NeighborRect(ResearchScreenSide.Left).yMax, $"{at}: 유성우 배너는 왼쪽 이웃 위에서 끝남");
                        if (!expanded)
                        {
                            EarlyWarningView.ResearchFit(canvas.x, out float oldScale, out var oldOffset);
                            Assert.AreEqual(oldScale, s, Eps, $"{at}: 접혀 있으면 배너는 ② 그대로");
                            Assert.AreEqual(oldOffset, o, $"{at}: 접혀 있으면 배너 자리 그대로");
                        }

                        // 카드 = 줄 · 둘째 줄 · 옮긴 배너 칸 · 펼친 목록을 피함 (화면 TryPlaceCards와 같은 칸) —
                        // 자리가 없는 낮은 화면 (UI 130 %)에서만 화면이 목록을 접고 다시 놓음 (접힌 배치로 다시 봄)
                        for (int level = 1; level <= ResearchTreeModel.Levels; level++)
                        {
                            var card = PlaceCard(l, level, cardSize, canvas, resource, rightY, stack, notice, avoid, extra);
                            if (expanded && !ResearchTreeLayout.IsClear(card, avoid))
                            {
                                Assert.Less(canvas.y, 1000f, $"{at} Lv.{level}: 1080 이상 화면은 펼친 목록을 둔 채 카드 자리가 있음");
                                var folded = l.StackTopRow(row, pending ? UnlockRowView.NaturalLine : Vector2.zero, Vector2.zero);
                                card = PlaceCard(l, level, cardSize, canvas, resource, rightY, folded, l.NoticeColumnAt(folded.Bottom), avoid, extra);
                            }
                            foreach (var a in avoid)
                                Assert.IsFalse(a.Overlaps(card), $"{at} Lv.{level}: 카드 {card} ↔ {a}");
                        }
                    }
                }
                var scaled = l.StackTopRow(row, Vector2.zero, Vector2.zero);
                Assert.LessOrEqual(scaled.Row.xMax, -ResearchTreeLayout.EventBannerHalf - ResearchTreeLayout.EventBannerGap + Eps, $"{canvas}: 사건 배너 왼쪽");
                Assert.AreEqual(-canvas.x * 0.5f + ResearchTreeLayout.TopRowLeft, scaled.Row.xMin, Eps, $"{canvas}: 왼쪽 = 경보 배너 칸 · 안내 줄 왼쪽 끝과 같음");
            }
            Assert.AreEqual(1f, ResearchTreeLayout.Compute(new Vector2(1920f, 1080f)).TopRowScale(row.x), Eps, "16:9 = 줄이지 않음");
            Assert.Less(ResearchTreeLayout.Compute(new Vector2(1440f, 1080f)).TopRowScale(row.x), 1f, "4:3 1440 = 사건 배너를 비켜 줄임");
        }

        [Test]
        public void Layout_ListAvoidsWarningCardBar()
        {
            var row = UnlockRowView.NaturalRow(9);
            foreach (var canvas in Canvases)
            {
                var l = ResearchTreeLayout.Compute(canvas);
                foreach (int cards in new[] { 1, 2, 3, 4, 5 })
                {
                    float w = cards * 190f + (cards - 1) * 10f; // 경고 카드 줄 (칩 190 · 사이 10, 가운데, 위에서 124 · 높이 40)
                    var bar = new Rect(-w * 0.5f, l.Top + WarningCards.BarY - 40f, w, 40f);
                    var stack = l.StackTopRow(row, UnlockRowView.NaturalLine, UnlockRowView.NaturalList(9), bar);
                    if (bar.xMin - ResearchTreeLayout.TopRowGap - stack.List.xMin >= ResearchTreeLayout.TopRowListMinWidth * stack.Scale)
                        Assert.IsFalse(stack.List.Overlaps(bar), $"{canvas} 카드 {cards}: 목록이 경고 카드 줄 왼쪽에서 끝남 {stack.List} / {bar}");
                    if (cards <= 4 && canvas.x >= 1920f)
                        Assert.IsFalse(stack.List.Overlaps(bar), $"{canvas} 카드 {cards}");
                    Assert.GreaterOrEqual(stack.List.width, ResearchTreeLayout.TopRowListMinWidth * stack.Scale - Eps);
                }
            }
        }

        // ---------------- 도우미 ----------------

        /// <summary>화면 TryPlaceCards와 같은 피할 칸 (자원 창 · 줄 · 둘째 줄 · 경보 배너 칸 · 펼친 목록)으로 고정 카드 자리.</summary>
        private static Rect PlaceCard(ResearchTreeLayout l, int level, Vector2 size, Vector2 canvas, Rect resource, float rightY,
            ResearchTreeLayout.TopRowStack stack, Rect notice, List<Rect> avoid, List<Rect> extra)
        {
            extra.Clear();
            extra.Add(resource);
            stack.AddRects(extra, withList: false);
            extra.Add(notice);
            if (stack.List.width > 0f)
                extra.Add(stack.List);
            l.AvoidRects(avoid, rightY, extra);
            return ResearchTreeLayout.CardRect(ResearchTreeLayout.PlaceCard(l.Level(level), l.NodeHalfWidth, size, canvas, avoid), size);
        }

        private const UnlockChipState P = UnlockChipState.Chosen, A = UnlockChipState.Auto, C = UnlockChipState.Choosing, N = UnlockChipState.Next, L = UnlockChipState.Later;

        private static void AssertStates(UnlockChoiceSystem u, List<UnlockChip> chips, string at, params UnlockChipState[] expected)
        {
            UnlockRowView.Fill(u, chips);
            Assert.AreEqual(expected.Length, chips.Count, at);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], chips[i].State, $"{at}: {chips[i].Option.Key}");
        }

        private static string[] Keys(List<UnlockChip> chips)
        {
            var keys = new string[chips.Count];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = chips[i].Option.Key;
            return keys;
        }

        private (StationSimulation, UnlockChoiceSystem) Sim()
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.99f,
            });
            return (sim, UnlockChoiceSystem.AttachTo(sim, _choices));
        }

        private static void Reach(StationSimulation sim, UnlockChoiceSystem u, int grade)
        {
            sim.Progression.Evaluate(grade * 10, 0);
            Assert.AreEqual(grade, sim.Progression.GradeIndex);
            u.Advance();
        }

        private RecipeData Recipe(int stage, string category)
        {
            var r = Create<RecipeData>();
            var so = new SerializedObject(r);
            so.FindProperty("_stage").intValue = stage;
            var cat = so.FindProperty("_researchCategory");
            cat.enumValueIndex = System.Array.IndexOf(cat.enumNames, category);
            so.ApplyModifiedPropertiesWithoutUndo();
            return r;
        }

        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - Eps && inner.xMax <= outer.xMax + Eps && inner.yMin >= outer.yMin - Eps && inner.yMax <= outer.yMax + Eps;

        private static HashSet<string> HudIconNames()
        {
            var set = new HashSet<string>();
            var field = typeof(SpaceStation.Editor.HudArtBuilder).GetField("Icons", BindingFlags.NonPublic | BindingFlags.Static);
            if (field?.GetValue(null) is System.Array array)
                foreach (var item in array)
                    if (item?.GetType().GetField("Item1")?.GetValue(item) is string name)
                        set.Add(name);
            return set;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
