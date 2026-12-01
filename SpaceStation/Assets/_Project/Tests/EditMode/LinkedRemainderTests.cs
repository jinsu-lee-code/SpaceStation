using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 연구 화면 ⑪-1 남은 연계 연구 넷 (docs/DESIGN_research_screen.md 2-3 표, 2026-12-01):
    /// - 전문가 조합 (체험: 직함 승진 3회 · 직함 있는 직업 주민의 집과 맞닿은 모듈이 직업 효과 50 % 더 — SpecialistGuild):
    ///   끈 상태 = 그대로 (연구 없음 · 체험했지만 줄 레벨 전 · 익혔지만 직함 있는 주민 없음 = 같은 시계열 · 세이브) · 맞닿은 모듈만 (원예가 = 식량 모듈 생산 · 정비공 = 노후 · 기술자 = 수리 시간) ·
    ///   직함 없는 주민 · 먼 모듈 · 집 자신 = 안 셈 · 승진 3회로 저절로 켜짐 · 카드 · 정보 창 글.
    /// - 항로 개설 (모듈: 통신 중계소 3개 가동 · 화물선 간격 × 0.8, 금속 차례는 양도 × 0.8):
    ///   끈 상태 = 그대로 (연구 없음 · 연구 전 · 익혔지만 중계소 2개 = 같은 시계열 · 세이브) · 가동 수 판정 (파손 = 안 셈 · 옛 에셋 = 하나라도) · 간격 · 시간당 금속 그대로 · 다른 자원은 그대로 양 · 카드 · 칩 글.
    /// - 방어 편대 · 근접 방어 = 준비 중 빈자리 (시작 · 효과 · 체험으로 켜짐 없음 · 카드 "준비 중").
    /// 판 전용 에셋 (LR_SpecialistGuild · LR_TradeRoute · LR_DefenseSquadron · LR_CloseDefense · 목록 자리)은 <c>LinkedResearchTycoonTests</c> (타이쿤판).
    /// </summary>
    public class LinkedRemainderTests
    {
        private const float Eps = 1e-4f;
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ResidentConfig _residents;
        private ModuleData _core, _farm, _block, _relay, _terminal, _shipyard;
        private LinkedResearchData _guild, _route;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0; // 주민은 시험이 틀로 넣음 (직업을 정해 두려고)
            b.FindProperty("_startingSatisfaction").floatValue = 100f;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 800), R(ResourceType.Water, 800), R(ResourceType.Food, 800), R(ResourceType.Metal, 100));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 1000), R(ResourceType.Water, 1000), R(ResourceType.Food, 1000), R(ResourceType.Metal, 1000));
            b.FindProperty("_growthIntervalAtMinSatisfaction").floatValue = 100000f; // 인구 그대로
            b.FindProperty("_growthIntervalAtMaxSatisfaction").floatValue = 100000f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.FindProperty("_showerMinGrade").intValue = 99;
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_repairCostRate").floatValue = 0.1f;
            b.FindProperty("_repairDuration").floatValue = 20f;
            b.FindProperty("_destroyAfterSeconds").floatValue = 100000f;
            b.FindProperty("_spreadAfterSeconds").floatValue = 0f;
            b.FindProperty("_baseRepairSlots").intValue = 2;
            b.ApplyModifiedPropertiesWithoutUndo();

            _core = Module("MD_TestCore", "코어", housing: 6, removable: false);
            _farm = Module("MD_TestFarm", "수경 농장", food: 2f);
            _block = Module("MD_TestBlock", "블록");
            _relay = Module("MD_TestRelay", "통신 중계소");
            _terminal = Module("MD_TestTerminal", "화물 터미널", cargoInterval: 20f, cargoFraction: 0.1f);
            _shipyard = Module("MD_TestShipyard", "조선소");

            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            var list = g.FindProperty("_grades");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minPopulation").intValue = 0;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("_minModules").intValue = 0;
            g.ApplyModifiedPropertiesWithoutUndo();

            _residents = Create<ResidentConfig>();
            _residents.EditorSet(new[]
                {
                    new TraitDefinition(ResidentTrait.Technician, "기술자", "", true, 0.04f, 0.2f),
                    new TraitDefinition(ResidentTrait.Gardener, "원예가", "", true, 0.03f, 0.15f),
                    new TraitDefinition(ResidentTrait.Mechanic, "정비공", "", true, 0.03f, 0.15f),
                    new TraitDefinition(ResidentTrait.Optimist, "낙천가", "", true, 0f, 10f),
                }, 0f, new ModuleData[0], new ModuleData[0], new ModuleData[0],
                new[] { "보리", "두부", "모카", "호두", "콩이", "마루" }, new string[0], "대원");
            _residents.EditorSetRanks(new TitleRank("선임", 0, 5f)); // 5초 산 주민부터 선임 (시험용)

            _guild = Create<LinkedResearchData>();
            _guild.name = "LR_TestSpecialistGuild";
            _guild.EditorSet("전문가 조합", ResearchCategory.Habitation, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "직함 있는 직업 주민의 집과 맞닿은 모듈이 직업 효과 50% 더",
                Modifiers = new List<ResearchModifier> { M(ResearchStat.SpecialistAdjacentShare, 0.5f) },
            });
            _guild.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.Promotion, 3, "주민 직함 승진 3회", 0, false, 0);

            _route = Create<LinkedResearchData>();
            _route.name = "LR_TestTradeRoute";
            _route.EditorSet("항로 개설", ResearchCategory.Construction, _relay, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                PowerDemand = 0f,
                Duration = 5f,
                Description = "화물선 간격 -20%",
                Modifiers = new List<ResearchModifier> { M(ResearchStat.CargoIntervalMultiplier, 0.8f) },
            });
            _route.EditorSetLinkKind(LinkedResearchKind.Module, "", 1, "", 0, false, 0);
            _route.EditorSetModuleCount(3);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                if (o != null)
                    Object.DestroyImmediate(o);
            _created.Clear();
        }

        // ================= 전문가 조합 =================

        [Test]
        public void Guild_Off_SameTimeseries_NoSaveState()
        {
            // 같은 정거장 (코어 = 집 · 맞닿은 농장 · 맞닿은 블록 · 먼 블록) · 같은 주민 (원예가 · 정비공 · 기술자, 5초에 선임) · 같은 파손 · 손 수리 · 노후를
            // (가) 전문가 조합이 없는 판 / (나) 있지만 체험 (승진 3회)을 채워도 줄 레벨 전 (해 봄 대기 · 거주환경 분야가 없는 판) = 켜지지 않음
            // = 시계열 (자원 · 내구도 · 효율 · 수리 남은 초 · 인구)이 글자 하나까지 같고 세이브도 같아야 함
            string baseline = RunGuild(new LinkedResearchData[0], waits: true, ranks: true, learned: false, out var baseSim);
            Assert.AreEqual(baseline, RunGuild(new LinkedResearchData[0], waits: true, ranks: true, learned: false, out _), "결정적");
            Assert.AreEqual(baseline, RunGuild(new[] { _guild }, waits: true, ranks: true, learned: false, out var waitingSim), "체험했지만 줄 레벨 전 = 그대로");
            Assert.AreEqual(3, waitingSim.Experience.Count(ExperienceKeys.Promotion), "시나리오가 체험 (승진 3회)을 채움");
            Assert.IsFalse(waitingSim.ResearchExpansion.IsDone(_guild), "해 봄 대기 = 안 켜짐");
            Assert.AreEqual(0f, waitingSim.Effects.SpecialistAdjacentShare);
            Assert.IsFalse(waitingSim.Specialists.Active);
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(waitingSim, dropExpansion: false), "세이브 글자 그대로 (켜지기 전)");

            // 익혔지만 직함 있는 주민이 없음 (단계 없음) = 그대로 (단계 없는 기준선과)
            string noRank = RunGuild(new LinkedResearchData[0], waits: true, ranks: false, learned: false, out var noRankSim);
            Assert.AreEqual(noRank, RunGuild(new[] { _guild }, waits: true, ranks: false, learned: true, out var learnedNoRank), "익혔지만 전문가 없음 = 그대로");
            Assert.AreEqual(0.5f, learnedNoRank.Effects.SpecialistAdjacentShare, Eps, "익힘 = 비율 켜짐");
            Assert.IsFalse(learnedNoRank.Specialists.Active, "직함 있는 주민이 없어 맞닿은 모듈 없음");
            Assert.AreEqual(Json(noRankSim, dropExpansion: true), Json(learnedNoRank, dropExpansion: true), "세이브 그대로 (익힌 연계 이름 칸만 다름 · 전문가 조합은 저장 칸 없음)");

            Assert.AreNotEqual(baseline, RunGuild(new[] { _guild }, waits: true, ranks: true, learned: true, out var usedSim), "익히고 전문가가 있으면 달라짐 (시나리오가 기능을 탐)");
            Assert.IsTrue(usedSim.Specialists.Active);
        }

        private string RunGuild(LinkedResearchData[] linked, bool waits, bool ranks, bool learned, out StationSimulation sim)
        {
            var b = new SerializedObject(_config);
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0.5f;
            b.ApplyModifiedPropertiesWithoutUndo();
            if (ranks)
                _residents.EditorSetRanks(new TitleRank("선임", 0, 5f));
            else
                _residents.EditorSetRanks();
            sim = GuildSim(Expansion(linked, waits));
            var farm = Place(sim, _farm, new Vector3Int(1, 0, 0));
            var block = Place(sim, _block, new Vector3Int(-1, 0, 0));
            var far = Place(sim, _block, new Vector3Int(-2, 0, 0));
            Arrive(sim, ResidentTrait.Gardener, ResidentTrait.Mechanic, ResidentTrait.Technician);
            if (learned)
                Done(sim, linked);
            sim.Tick(0f);
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 40; t++)
            {
                if (t == 12)
                {
                    sim.Damage.Damage(block);
                    sim.Damage.Damage(far);
                }
                if (t == 13)
                {
                    sim.TryRepair(block);
                    sim.TryRepair(far);
                }
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(F(sim.Resources.GetStock(type)));
                sb.Append(" p").Append(sim.Resources.Population)
                  .Append(" d").Append(F(Durability(sim, farm))).Append(':').Append(F(Durability(sim, block))).Append(':').Append(F(Durability(sim, far)))
                  .Append(" e").Append(F(sim.GetModuleEfficiency(farm)))
                  .Append(" r").Append(F(RepairLeft(sim, block))).Append(':').Append(F(RepairLeft(sim, far)))
                  .Append('\n');
            }
            return sb.ToString();
        }

        [Test]
        public void Guild_ExpertHomeNeighbors_GetHalfJobEffect()
        {
            var b = new SerializedObject(_config);
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0.5f;
            b.ApplyModifiedPropertiesWithoutUndo();
            var sim = GuildSim(null); // 연구 확장 없는 판 — 효과 값만 직접 넣음 (연계 효과 층)
            var farm = Place(sim, _farm, new Vector3Int(1, 0, 0));
            var block = Place(sim, _block, new Vector3Int(-1, 0, 0));
            var far = Place(sim, _block, new Vector3Int(-2, 0, 0));
            var farFarm = Place(sim, _farm, new Vector3Int(-2, 0, 1)); // 먼 블록에만 맞닿음 (코어와 안 맞닿음)
            Arrive(sim, ResidentTrait.Gardener, ResidentTrait.Mechanic, ResidentTrait.Technician);
            sim.Tick(0f);
            var guild = sim.Specialists;
            Assert.IsFalse(guild.Active, "연구 전 = 비어 있음");
            Assert.AreEqual(1f, guild.FoodScale(farm));
            Assert.AreEqual(string.Empty, SpecialistGuildUi.InfoLine(sim, farm), "연구 전 = 정보 창 줄 없음");

            sim.Effects.SetLinked(new[] { M(ResearchStat.SpecialistAdjacentShare, 0.5f) });
            sim.Tick(1f);
            Assert.AreEqual(0.5f, guild.Share, Eps, "비율 켜짐");
            Assert.IsFalse(guild.Active, "직함 없는 주민 (5초 전) = 안 셈");
            Assert.AreEqual(1f, guild.DecayScale(block));
            Tick(sim, 6);
            foreach (var r in sim.Residents.Residents)
                Assert.AreEqual(0, r.Rank, r.Name + " 선임");
            Assert.IsTrue(guild.Active, "직함 있는 직업 주민 = 전문가");
            Assert.AreEqual(1, guild.ExpertHomes, "모두 코어에 삶");

            float gardener = sim.Residents.Ability(ResidentTrait.Gardener), mechanic = sim.Residents.Ability(ResidentTrait.Mechanic), technician = sim.Residents.Ability(ResidentTrait.Technician);
            Assert.AreEqual(0.03f, gardener, Eps);
            Assert.AreEqual(1f + 0.5f * gardener, guild.FoodScale(farm), Eps, "원예가: 맞닿은 식량 모듈 생산 + 직업 효과의 50 %");
            Assert.AreEqual(1f, guild.FoodScale(block), "식량을 만들지 않는 모듈 = 원예가 몫 없음");
            Assert.AreEqual(1f, guild.FoodScale(farFarm), "집과 안 맞닿은 농장 = 없음");
            Assert.AreEqual(1f - 0.5f * mechanic, guild.DecayScale(block), Eps, "정비공: 맞닿은 모듈 노후 속도 - 직업 효과의 50 %");
            Assert.AreEqual(1f - 0.5f * mechanic, guild.DecayScale(farm), Eps, "농장도 맞닿음 (직업마다 한 번 · 여러 직업 함께)");
            Assert.AreEqual(1f, guild.DecayScale(far), "먼 모듈 = 없음");
            Assert.AreEqual(1f - 0.5f * technician, guild.RepairScale(block), Eps, "기술자: 맞닿은 모듈 수리 시간 - 직업 효과의 50 %");
            Assert.IsFalse(guild.Touches(sim.Core, ResidentTrait.Mechanic), "집 자신은 맞닿은 모듈이 아님");
            Assert.AreEqual(1, guild.CountModules(ResidentTrait.Gardener), "원예가 몫 = 식량 모듈만");
            Assert.AreEqual(2, guild.CountModules(ResidentTrait.Mechanic), "농장 · 블록");

            // 실제 계산: 노후 · 생산 · 수리
            float blockBefore = Durability(sim, block), farBefore = Durability(sim, far);
            Tick(sim, 10);
            float blockLoss = blockBefore - Durability(sim, block), farLoss = farBefore - Durability(sim, far);
            Assert.Greater(farLoss, 0f);
            Assert.AreEqual(guild.DecayScale(block), blockLoss / farLoss, 1e-3f, "노후가 그 배율만큼 느림");
            Assert.AreEqual(guild.FoodScale(farm), sim.GetModuleEfficiency(farm) / sim.GetModuleEfficiency(farFarm), 1e-3f, "생산 효율이 그 배율만큼 높음 (같은 농장)");
            sim.Damage.Damage(block);
            sim.Damage.Damage(far);
            Assert.AreEqual(RepairResult.Started, sim.TryRepair(block));
            Assert.AreEqual(RepairResult.Started, sim.TryRepair(far));
            Assert.AreEqual(guild.RepairScale(block), RepairLeft(sim, block) / RepairLeft(sim, far), 1e-3f, "수리 시간이 그 배율만큼 짧음 (수리를 시작할 때)");

            // 글
            StringAssert.Contains("식량 생산 +1.5%", SpecialistGuildUi.InfoLine(sim, farm));
            string blockLine = SpecialistGuildUi.InfoLine(sim, block);
            StringAssert.Contains("노후 속도 -1.5%", blockLine);
            StringAssert.Contains("수리 시간 -2%", blockLine);
            StringAssert.DoesNotContain("식량", blockLine);
            Assert.AreEqual(string.Empty, SpecialistGuildUi.InfoLine(sim, far), "몫이 없으면 줄 없음 (정보 창 그대로)");
            var node = new ResearchLinkedNode { Linked = _guild, State = LinkedNodeState.Active };
            Assert.IsTrue(SpecialistGuildUi.CardShown(sim, node));
            string card = ResearchNodeCard.LinkedContent(sim, null, node, true, false);
            StringAssert.Contains("전문가 집 <b>1곳</b>", card);
            StringAssert.Contains("원예가 식량 생산 +1.5%", card);
            StringAssert.Contains("(1곳)", card);
            StringAssert.Contains("정비공 노후 속도 -1.5%", card);
            StringAssert.Contains("기술자 수리 시간 -2%", card);
            Assert.IsFalse(SpecialistGuildUi.CardShown(sim, new ResearchLinkedNode { Linked = _route, State = LinkedNodeState.Active }), "다른 연구 카드엔 안 붙음");
            NoForbiddenGlyphs(card + blockLine);

            // 끄면 다음 인구 틱에 모두 1
            sim.Effects.SetLinked(new ResearchModifier[0]);
            sim.Tick(1f);
            Assert.IsFalse(guild.Active);
            Assert.AreEqual(1f, guild.FoodScale(farm));
            Assert.AreEqual(1f, guild.DecayScale(block));
            Assert.AreEqual(string.Empty, SpecialistGuildUi.InfoLine(sim, farm));
        }

        [Test]
        public void Guild_ThreePromotions_TurnsOnFree_ByExperience()
        {
            var sim = GuildSim(Expansion(new[] { _guild }, waits: false));
            Place(sim, _farm, new Vector3Int(1, 0, 0));
            var notices = new List<string>();
            sim.EffectReported += (m, _) => notices.Add(m);
            Arrive(sim, ResidentTrait.Gardener, ResidentTrait.Optimist);
            sim.Tick(0f);
            Tick(sim, 8);
            Assert.AreEqual(2, sim.Experience.Count(ExperienceKeys.Promotion), "두 명 승진 (직업 없는 주민도 승진 기록은 셈)");
            sim.ResearchExpansion.ExperienceProgress(_guild, out int have, out int need);
            Assert.AreEqual(2, have);
            Assert.AreEqual(3, need, "직함 승진 3회");
            Assert.IsFalse(sim.ResearchExpansion.IsDone(_guild));

            Arrive(sim, ResidentTrait.Mechanic);
            sim.Tick(0f);
            Tick(sim, 7);
            Assert.AreEqual(3, sim.Experience.Count(ExperienceKeys.Promotion));
            Assert.IsTrue(sim.ResearchExpansion.IsDone(_guild), "세 번째 승진 = 무료로 켜짐");
            Assert.IsTrue(sim.ResearchExpansion.IsActive(_guild), "체험형 = 늘 켜짐 (처리 모듈 없음)");
            Assert.AreEqual(0.5f, sim.Effects.SpecialistAdjacentShare, Eps);
            Assert.That(notices, Has.Some.Contains("체험 완료: 전문가 조합 켜짐"));
            Assert.IsTrue(sim.Specialists.Active, "원예가 · 정비공 집 (코어)과 맞닿은 농장");
        }

        // ================= 항로 개설 =================

        [Test]
        public void Route_Off_SameTimeseries_NoSaveState()
        {
            // 같은 정거장 (화물 터미널 · 통신 중계소) · 같은 화물선을
            // (가) 항로 개설이 없는 판 / (나) 있지만 연구 전 / (다) 익혔지만 중계소 2개 (3개 가동 아님 = 효과 꺼짐) = 시계열 · 세이브 그대로
            string baseline = RunRoute(new LinkedResearchData[0], relays: 2, learned: false, out var baseSim, out _);
            Assert.AreEqual(baseline, RunRoute(new LinkedResearchData[0], relays: 2, learned: false, out _, out _), "결정적");
            Assert.AreEqual(baseline, RunRoute(new[] { _route }, relays: 2, learned: false, out var lockedSim, out _), "연구 전 = 그대로");
            Assert.AreEqual(baseline, RunRoute(new[] { _route }, relays: 2, learned: true, out var twoSim, out _), "익혔지만 중계소 2개 = 효과 꺼짐 = 그대로");
            Assert.IsTrue(twoSim.ResearchExpansion.IsDone(_route));
            Assert.IsFalse(twoSim.ResearchExpansion.IsActive(_route), "3개 가동이 아니라 효과 꺼짐");
            Assert.AreEqual(1f, twoSim.Cargo.IntervalScale);
            Assert.AreEqual(Json(baseSim, dropExpansion: false), Json(lockedSim, dropExpansion: false), "세이브 글자 그대로 (연구 전)");
            Assert.AreEqual(Json(baseSim, dropExpansion: true), Json(twoSim, dropExpansion: true), "세이브 그대로 (익힌 연계 이름 칸만 다름)");

            string three = RunRoute(new LinkedResearchData[0], relays: 3, learned: false, out _, out int baseDeliveries);
            Assert.AreNotEqual(three, RunRoute(new[] { _route }, relays: 3, learned: true, out var routeSim, out int routeDeliveries), "3개 가동 = 달라짐 (시나리오가 기능을 탐)");
            Assert.IsTrue(routeSim.ResearchExpansion.IsActive(_route));
            Assert.Greater(routeDeliveries, baseDeliveries, "화물선이 더 자주");
        }

        private string RunRoute(LinkedResearchData[] linked, int relays, bool learned, out StationSimulation sim, out int deliveries)
        {
            sim = RouteSim(Expansion(linked, waits: false));
            var terminal = Place(sim, _terminal, new Vector3Int(1, 0, 0));
            for (int i = 0; i < relays; i++)
                Place(sim, _relay, new Vector3Int(-1 - i, 0, 0));
            if (learned)
                Done(sim, linked);
            int count = 0;
            sim.Cargo.Delivered += (m, type, amount) => count++;
            sim.Tick(0f);
            var sb = new StringBuilder(16 * 1024);
            for (int t = 0; t < 120; t++)
            {
                sim.Tick(1f);
                sb.Append(t);
                foreach (var type in new[] { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal })
                    sb.Append(' ').Append(F(sim.Resources.GetStock(type)));
                sb.Append(" c").Append(F(sim.Cargo.GetProgress(terminal))).Append(':').Append(count).Append('\n');
            }
            deliveries = count;
            return sb.ToString();
        }

        [Test]
        public void Route_ThreeRelaysRunning_IntervalShorter_MetalSameRate()
        {
            var sim = RouteSim(Expansion(new[] { _route }, waits: false), withCategory: true);
            var terminal = Place(sim, _terminal, new Vector3Int(1, 0, 0));
            var r1 = Place(sim, _relay, new Vector3Int(-1, 0, 0));
            Place(sim, _relay, new Vector3Int(-2, 0, 0));
            sim.Tick(0f);
            var ex = sim.ResearchExpansion;
            Assert.AreEqual(2, ex.RunningModuleCount(_route), "가동 중 2개");
            Assert.IsFalse(ex.HasModule(_route), "3개가 필요");
            Assert.AreEqual(ExpansionStartResult.ModuleMissing, ex.CanStart(_route));
            Assert.AreEqual("통신 중계소 3개", ResearchActions.ModuleName(_route), "필요 모듈 글 = 수까지");
            Assert.AreEqual("통신 중계소 3개 가동 중일 때 연구 가능", ResearchActions.LinkedReason(sim, ExpansionStartResult.ModuleMissing, _route));

            // 연계 가지 노드 · 카드 칩: 모자란 수를 글로 (색만으로 X)
            var branch = new ResearchLinkedBranch();
            branch.Refresh(sim, ResearchCategory.Construction);
            var node = branch.Node(branch.IndexOf(_route));
            Assert.IsNotNull(node);
            Assert.AreEqual(2, node.ModuleRunning);
            Assert.AreEqual(LinkedNodeState.NeedsModule, node.State);
            StringAssert.Contains("통신 중계소 3개 가동 필요 (지금 2)", ResearchNodeCard.LinkedContent(sim, null, node, true, false));

            var r3 = Place(sim, _relay, new Vector3Int(-3, 0, 0));
            sim.Tick(0f);
            Assert.AreEqual(3, ex.RunningModuleCount(_route));
            Assert.IsTrue(ex.HasModule(_route), "3개 가동");
            Assert.AreNotEqual(ExpansionStartResult.ModuleMissing, ex.CanStart(_route));
            sim.Damage.Damage(r3);
            Assert.AreEqual(2, ex.RunningModuleCount(_route), "파손 = 가동 아님");
            Assert.IsFalse(ex.HasModule(_route));
            sim.Damage.CompleteNow(r3);
            Assert.IsTrue(ex.HasModule(_route));

            // 옛 에셋 (가동 수 1) = 하나라도 (지금 그대로)
            var old = Create<LinkedResearchData>();
            old.name = "LR_TestOldRelay";
            old.EditorSet("옛 연계", ResearchCategory.Construction, _relay, new ResearchLevel { Modifiers = new List<ResearchModifier>() });
            Assert.AreEqual(1, old.ModuleCount, "옛 에셋 = 1");
            Assert.AreEqual("통신 중계소", ResearchActions.ModuleName(old), "옛 글 그대로");

            // 익힘 → 간격 × 0.8
            Assert.AreEqual(20f, sim.Cargo.IntervalOf(terminal), Eps, "연구 전 = 데이터 값");
            Assert.AreEqual(string.Empty, CargoRouteUi.InfoNote(sim));
            Done(sim, _route);
            sim.Tick(0f);
            Assert.IsTrue(ex.IsActive(_route));
            Assert.AreEqual(0.8f, sim.Effects.CargoIntervalMultiplier, Eps);
            Assert.AreEqual(16f, sim.Cargo.IntervalOf(terminal), Eps, "20초 → 16초");
            Assert.AreEqual(" · 항로 개설 -20%", CargoRouteUi.InfoNote(sim), "정보 창 화물 줄 괄호 끝");
            var done = new ResearchLinkedNode { Linked = _route, State = LinkedNodeState.Active };
            Assert.IsTrue(CargoRouteUi.CardShown(sim, done));
            string card = CargoRouteUi.CardLines(sim);
            StringAssert.Contains("화물선 간격 <b>-20%</b>", card);
            StringAssert.Contains("화물 터미널 1곳", card);
            NoForbiddenGlyphs(card + CargoRouteUi.InfoNote(sim) + ResearchNodeCard.LinkedContent(sim, null, done, true, false));

            // 금속 차례: 양 × 0.8 → 80초 동안 금속 합 = 항로 전과 같음 (R11 — 항로가 금속 수입을 늘리지 않음)
            var delivered = new List<(ResourceType Type, float Amount)>();
            sim.Cargo.Delivered += (_, type, amount) => delivered.Add((type, amount));
            Tick(sim, 80);
            Assert.AreEqual(5, delivered.Count, "16초마다 = 80초에 5번 (전 = 20초마다 4번)");
            float metal = 0f;
            foreach (var d in delivered)
            {
                Assert.AreEqual(ResourceType.Metal, d.Type, "금속이 가장 모자람");
                Assert.AreEqual(80f, d.Amount, Eps, "한도 1000 × 10 % × 0.8");
                metal += d.Amount;
            }
            Assert.AreEqual(4 * 100f, metal, Eps, "시간당 금속 그대로 (전 = 100 × 4번)");

            // 다른 자원은 양 그대로 (더 자주)
            sim.Resources.AddStock(ResourceType.Metal, 1000f);
            delivered.Clear();
            Tick(sim, 16);
            Assert.AreEqual(1, delivered.Count);
            Assert.AreNotEqual(ResourceType.Metal, delivered[0].Type);
            Assert.AreEqual(100f, delivered[0].Amount, Eps, "금속 아닌 자원 = 양 그대로");

            // 중계소를 잃으면 효과 꺼짐 (모듈 가동형) → 간격 그대로
            sim.Damage.Damage(r1);
            sim.Tick(1f);
            Assert.IsFalse(ex.IsActive(_route), "모듈 가동형 = 3개 가동일 때만 효과");
            Assert.AreEqual(1f, sim.Cargo.IntervalScale, "효과 꺼짐 = 데이터 간격");
            Assert.AreEqual(20f, sim.Cargo.IntervalOf(terminal), Eps);
            Assert.AreEqual(string.Empty, CargoRouteUi.InfoNote(sim));
        }

        // ================= 준비 중 둘 =================

        [Test]
        public void ComingSoon_SquadronAndCloseDefense_DrawnOnly_NoStartNoEffect()
        {
            var squadron = Create<LinkedResearchData>();
            squadron.name = "LR_TestDefenseSquadron";
            squadron.EditorSet("방어 편대", ResearchCategory.Defense, _shipyard, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                Description = "조선소가 방어 편대를 만듦 (외부 위협 2차와 함께 열림)",
                Modifiers = new List<ResearchModifier>(),
            });
            squadron.EditorSetLinkKind(LinkedResearchKind.Module, "", 1, "", 8, true, 0);
            var close = Create<LinkedResearchData>();
            close.name = "LR_TestCloseDefense";
            close.EditorSet("근접 방어", ResearchCategory.Defense, null, new ResearchLevel
            {
                StartCost = new List<ResourceAmount> { R(ResourceType.Metal, 10) },
                Description = "방어 갈래 반격형의 조건 (외부 위협 2차와 함께 열림)",
                Modifiers = new List<ResearchModifier>(),
            });
            close.EditorSetLinkKind(LinkedResearchKind.Experience, ExperienceKeys.DroneOff, 1, "침입 드론을 직접 끄기 1회", 0, true, 7);

            var sim = RouteSim(Expansion(new[] { squadron, close }, waits: false), withCategory: true, category: ResearchCategory.Defense);
            Place(sim, _shipyard, new Vector3Int(1, 0, 0));
            sim.Tick(0f);
            var ex = sim.ResearchExpansion;
            float metal = sim.Resources.GetStock(ResourceType.Metal);
            foreach (var l in new[] { squadron, close })
            {
                Assert.IsTrue(l.ComingSoon, l.name);
                Assert.AreEqual(LinkedState.ComingSoon, ex.StateOf(l), l.name);
                Assert.AreEqual(ExpansionStartResult.ComingSoon, ex.CanStart(l), l.name);
                Assert.AreEqual(ExpansionStartResult.ComingSoon, ex.TryStart(l), l.name + " 시작 안 됨");
                Assert.AreEqual("준비 중", ResearchActions.LinkedReason(sim, ExpansionStartResult.ComingSoon, l));
            }
            Assert.AreEqual(metal, sim.Resources.GetStock(ResourceType.Metal), "비용을 내지 않음");
            Assert.AreEqual(0, ex.LinkedProjects.Count);

            sim.Experience.Mark(ExperienceKeys.DroneOff);
            sim.Tick(1f);
            Assert.IsFalse(ex.IsDone(close), "체험해도 켜지지 않음 (준비 중)");

            // 연계 가지: 빈자리 (방패 · 카드 "준비 중" · 시작 단추 없음)
            var branch = new ResearchLinkedBranch();
            branch.Refresh(sim, ResearchCategory.Defense);
            Assert.AreEqual(2, branch.Count, "둘 다 그림");
            for (int i = 0; i < branch.Count; i++)
            {
                var node = branch.Node(i);
                Assert.AreEqual(LinkedNodeState.ComingSoon, node.State, node.Linked.name);
                Assert.IsFalse(node.CanStartNow);
                string card = ResearchNodeCard.LinkedContent(sim, null, node, true, false);
                StringAssert.Contains("준비 중", card);
                StringAssert.Contains("이 연구는 아직 준비 중입니다", card);
                var buttons = ResearchNodeCard.LinkedButtons(node, false, sim);
                Assert.IsFalse(buttons.Start, "시작 단추 없음");
                Assert.IsFalse(buttons.Queue, "대기열 단추 없음");
            }
            Assert.AreEqual(8, branch.Node(branch.IndexOf(squadron)).Row, "방어 편대 = Lv.8 줄 (정해 둔 줄)");

            // 세이브에 익힌 것으로 남아 있어도 효과 없음
            Done(sim, squadron, close);
            sim.Tick(1f);
            Assert.IsFalse(ex.IsActive(squadron));
            Assert.IsFalse(ex.IsActive(close));
        }

        // ================= 도우미 =================

        private static void NoForbiddenGlyphs(string text)
        {
            foreach (char c in new[] { '—', '−', '≈', ' ' })
                Assert.IsFalse(text.Contains(c.ToString()), $"글꼴에 없는 글자 U+{(int)c:X4}");
        }

        private static float Durability(StationSimulation sim, ModuleInstance module)
            => sim.Durability.TryGetInfo(module, out var info) ? info.Current : -1f;

        private static float RepairLeft(StationSimulation sim, ModuleInstance module)
            => sim.Damage.TryGetInfo(module, out var info) && info.IsRepairing ? info.RepairRemaining : -1f;

        private static void Tick(StationSimulation sim, int seconds)
        {
            for (int i = 0; i < seconds; i++)
                sim.Tick(1f);
        }

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>이번 인구 틱에 들어올 주민 (직업 하나씩 — 이름은 겹치지 않게 차례로).</summary>
        private static void Arrive(StationSimulation sim, params ResidentTrait[] jobs)
        {
            var queue = new Queue<ResidentTemplate>();
            int start = sim.Residents.Residents.Count;
            for (int i = 0; i < jobs.Length; i++)
                queue.Enqueue(new ResidentTemplate { Name = "전문가" + (start + i + 1), Traits = new List<ResidentTrait> { jobs[i] } });
            sim.Residents.ArrivalTemplate = _ => queue.Count > 0 ? queue.Dequeue() : null;
            sim.Resources.SetPopulation(start + jobs.Length);
        }

        private static void Done(StationSimulation sim, params LinkedResearchData[] linked)
        {
            var names = new StringBuilder();
            for (int i = 0; i < linked.Length; i++)
                names.Append(i > 0 ? "," : "").Append('"').Append(linked[i].name).Append('"');
            sim.ResearchExpansion.Restore("{\"Researched\":[],\"LinkedDone\":[" + names + "],\"Recipes\":[],\"LinkedProjects\":[]}", _ => null);
        }

        private static string Json(StationSimulation sim, bool dropExpansion)
        {
            var state = StationStateSerializer.Capture(sim);
            if (dropExpansion)
                state.Systems.RemoveAll(s => s.Key == ResearchExpansionSystem.SystemKey);
            return JsonUtility.ToJson(state);
        }

        private ResearchExpansionConfig Expansion(IEnumerable<LinkedResearchData> linked, bool waits)
        {
            var c = Create<ResearchExpansionConfig>();
            c.EditorSet(new List<RecipeResearchCost>(), new List<LinkedResearchData>(linked));
            c.EditorSetLinkedBrackets(new List<LinkedBracket>(), waits);
            return c;
        }

        private StationSimulation GuildSim(ResearchExpansionConfig expansion) => new StationSimulation(new StationSimulationSettings
        {
            Balance = _config,
            Grades = _grades,
            CoreModule = _core,
            Events = new List<GameEventData>(),
            Random01 = () => 0.5f,
            HazardRandom01 = () => 0.5f,
            Residents = _residents,
            ResidentRandom01 = () => 0.5f,
            ResearchCategories = new List<ResearchCategoryData>(),
            ResearchExpansion = expansion,
        });

        private StationSimulation RouteSim(ResearchExpansionConfig expansion, bool withCategory = false, ResearchCategory category = ResearchCategory.Construction)
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config,
                Grades = _grades,
                CoreModule = _core,
                Events = new List<GameEventData>(),
                Random01 = () => 0.5f,
                HazardRandom01 = () => 0.5f,
                ResearchCategories = withCategory ? new List<ResearchCategoryData> { Category(category) } : new List<ResearchCategoryData>(),
                ResearchExpansion = expansion,
            });
            sim.Resources.SetPopulation(3);
            return sim;
        }

        /// <summary>레벨 1 ~ 8 (비용 작게 · 전력 0 · 10초, 효과 없음).</summary>
        private ResearchCategoryData Category(ResearchCategory category)
        {
            var c = Create<ResearchCategoryData>();
            c.name = "RC_Test" + category;
            var levels = new List<ResearchLevel>();
            for (int i = 1; i <= 8; i++)
                levels.Add(new ResearchLevel { StartCost = new List<ResourceAmount> { R(ResourceType.Metal, i) }, PowerDemand = 0f, Duration = 10f });
            c.EditorSet(category, category.ToString(), "research", levels);
            return c;
        }

        private static ModuleInstance Place(StationSimulation sim, ModuleData data, Vector3Int at)
        {
            Assert.IsTrue(sim.Grid.TryPlace(data, at, 0, out var m), $"{data.name} @ {at}");
            return m;
        }

        private ModuleData Module(string name, string display, int housing = 0, bool removable = true, float food = 0f, float cargoInterval = 0f, float cargoFraction = 0f)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            so.FindProperty("_displayName").stringValue = display;
            var offsets = so.FindProperty("_cellOffsets");
            offsets.arraySize = 1;
            offsets.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            Fill(so.FindProperty("_buildCost"), R(ResourceType.Metal, 40));
            so.FindProperty("_housingCapacity").intValue = housing;
            if (food > 0f)
                Fill(so.FindProperty("_production"), R(ResourceType.Food, food));
            so.FindProperty("_cargoInterval").floatValue = cargoInterval;
            so.FindProperty("_cargoFraction").floatValue = cargoFraction;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        private static ResearchModifier M(ResearchStat stat, float value) => new ResearchModifier { Stat = stat, Value = value };

        private static ResourceAmount R(ResourceType t, float a) => new ResourceAmount(t, a);

        private static void Fill(SerializedProperty list, params ResourceAmount[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Type").enumValueIndex = (int)values[i].Type;
                e.FindPropertyRelative("Amount").floatValue = values[i].Amount;
            }
        }

        private T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }
    }
}
