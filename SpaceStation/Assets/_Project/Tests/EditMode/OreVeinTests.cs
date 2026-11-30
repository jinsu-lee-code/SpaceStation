using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceStation.Tests
{
    /// <summary>
    /// CONNECT_1121 1번 타이쿤판 광맥 (BALANCE 50번): 제자리 고갈 · 새 도킹은 평균에서 · 재건축 이어받기 · 광맥 2배 → 다 캐면 바닥 · 새 신호 · 세이브.
    /// </summary>
    public class OreVeinTests
    {
        private readonly List<Object> _created = new List<Object>();
        private BalanceConfig _config;
        private StationGradeConfig _grades;
        private ModuleData _core, _dock;
        private OreVeinConfig _veins;

        [SetUp]
        public void SetUp()
        {
            _config = Create<BalanceConfig>();
            var b = new SerializedObject(_config);
            b.FindProperty("_startingPopulation").intValue = 0;
            Fill(b.FindProperty("_startingResources"), R(ResourceType.Oxygen, 150), R(ResourceType.Water, 150), R(ResourceType.Food, 150), R(ResourceType.Metal, 100));
            Fill(b.FindProperty("_baseStorageCapacity"), R(ResourceType.Oxygen, 200), R(ResourceType.Water, 200), R(ResourceType.Food, 200), R(ResourceType.Metal, 100000));
            b.FindProperty("_durabilityDecayPerSecond").floatValue = 0f;
            b.FindProperty("_eventGracePeriod").floatValue = 100000f;
            b.FindProperty("_eventIntervalMin").floatValue = 100000f;
            b.FindProperty("_eventIntervalMax").floatValue = 100000f;
            b.ApplyModifiedPropertiesWithoutUndo();
            _core = Module("MD_TestCore", false, 0f);
            _dock = Module("MD_TestDock", true, 1f);
            _grades = Create<StationGradeConfig>();
            var g = new SerializedObject(_grades);
            g.FindProperty("_grades").arraySize = 1;
            g.ApplyModifiedPropertiesWithoutUndo();

            var explore = Create<ExplorationConfig>();
            explore.EditorSet(null, new List<string>()); // 신호 센서 없음 (엔드리스)
            _veins = Create<OreVeinConfig>();
            _veins.EditorSet(explore, _dock, null);
            var v = new SerializedObject(_veins);
            v.FindProperty("_startGrade").intValue = 0;
            v.FindProperty("_floor").floatValue = 0.4f;
            v.FindProperty("_depletionAmount").floatValue = 100f;
            v.FindProperty("_veinMultiplier").floatValue = 2f;
            v.FindProperty("_reserveBase").floatValue = 50f;
            v.FindProperty("_veinsMin").intValue = 1;
            v.FindProperty("_veinsMax").intValue = 1;
            v.FindProperty("_distanceMin").intValue = 2;
            v.FindProperty("_distanceMax").intValue = 2;
            v.FindProperty("_respawnDelay").floatValue = 30f;
            v.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        [Test]
        public void InPlace_DepletesToFloor_NewDockAverage_RebuildInherits()
        {
            var sim = NewSim(out var veins);
            Assert.IsTrue(sim.Grid.TryPlace(_dock, Vector3Int.right, 0, out var first));
            Assert.AreEqual(1f, veins.Scale(first), 1e-4f, "처음엔 그대로");
            Tick(sim, 30);
            float mid = veins.Scale(first);
            Assert.Less(mid, 1f, "캔 양이 쌓이면 줄어듦");
            Assert.Greater(mid, 0.4f);
            Tick(sim, 400);
            Assert.AreEqual(0.4f, veins.Scale(first), 1e-4f, "바닥값에서 멈춤");

            Assert.IsTrue(sim.Grid.TryPlace(_dock, Vector3Int.left, 0, out var second));
            Tick(sim, 1);
            Assert.AreEqual(0.4f, veins.Scale(second), 0.01f, "새 도킹 = 지금 제자리 도킹들의 평균 (철거 · 새로 짓기로 되살리지 못함)");

            var origin = first.Origin;
            Assert.IsTrue(sim.Grid.Remove(first));
            Assert.IsTrue(sim.Grid.TryPlace(_dock, origin, 0, out var rebuilt));
            Tick(sim, 1);
            Assert.AreEqual(0.4f, veins.Scale(rebuilt), 0.01f, "같은 자리 재건축 = 이어받음");
        }

        [Test]
        public void Vein_DoublesThenExhaustsToFloor_ThenNewSignal_SaveRestore()
        {
            var sim = NewSim(out var veins);
            Tick(sim, 2);
            Assert.AreEqual(1, veins.Round, "시작 등급에 오르면 신호 묶음 1");
            Assert.AreEqual(1, veins.Exploration.Sites.Count);
            var site = veins.Exploration.Sites[0];
            Assert.IsTrue(site.Revealed, "위치는 바로 보임 (탐사선 없음)");
            Assert.AreEqual(50f, site.Reserve, 1e-4f, "매장량을 정함");

            // 광맥은 코어에서 그 방향 2칸 → 코어 바로 옆(1칸)에 도킹을 두면 광맥과 맞닿음
            Assert.IsTrue(sim.Grid.TryPlace(_dock, site.Direction, 0, out var dock));
            Tick(sim, 2);
            Assert.AreEqual(2f, veins.Scale(dock), 1e-4f, "광맥에 맞닿으면 2배");
            Assert.AreSame(site, veins.VeinOf(dock));
            Assert.Less(site.Reserve, 50f, "캔 만큼 매장량이 줄어듦");

            var state = veins.Capture(m => m == dock ? 1 : m == sim.Core ? 0 : -1);
            StringAssert.Contains("\"Round\":1", state);

            Tick(sim, 40);
            Assert.AreEqual(0f, site.Reserve, 1e-4f, "다 캠");
            Assert.AreEqual(1, veins.ExhaustedCount);
            Assert.AreEqual(1, sim.Experience.Count(ExperienceKeys.VeinExhausted), "연구 화면 ⑧ 해 봄 기록 (탐광): 광맥 하나 다 캠 = 1");
            Assert.AreEqual(0.4f, veins.Scale(dock), 1e-4f, "다 캔 광맥에 붙어 있던 도킹 = 바닥값");
            Tick(sim, 32);
            Assert.AreEqual(2, veins.Round, "다 캔 뒤 일정 시간 → 새 신호");

            var copy = NewSim(out var restored);
            Assert.IsTrue(copy.Grid.TryPlace(_dock, site.Direction, 0, out var copyDock));
            restored.Restore(state, i => i == 1 ? copyDock : i == 0 ? copy.Core : null);
            Assert.AreEqual(1, restored.Round, "세이브: 묶음 번호");
        }

        /// <summary>
        /// 연구 화면 ⑧ 탐광 (연계 · 해 봄형, 값은 에셋 VeinRespawnDelay): 다 캔 뒤 새 신호까지 = 판 설정 (여기 30초), 켜지면 그 값 (늘리지는 않음).
        /// 꺼져 있으면 지금 그대로 · 첫 광맥을 다 캐서 켜지면 (기록 → 연구 확장이 켬) 기다리던 시간도 바로 당겨지고 알림 한 줄.
        /// </summary>
        [Test]
        public void Prospecting_Off_SameAsBefore_On_ShortensRespawn_FirstVeinPullsTimerIn()
        {
            // 꺼짐 = 지금 그대로 (30초, 알림 글도 그대로)
            var off = NewSim(out var offVeins);
            var offReports = new List<string>();
            off.EffectReported += (m, _) => offReports.Add(m);
            Assert.AreEqual(30f, offVeins.RespawnDelay, 1e-4f);
            ExhaustFirstVein(off, offVeins);
            Assert.AreEqual(30f, offVeins.RespawnRemaining, 1e-3f, "꺼짐 = 판 설정 30초");
            Assert.That(offReports, Has.Some.Contains("새 신호는 0.5분 뒤"));
            Assert.That(offReports, Has.None.Contains("탐광"), "꺼짐 = 탐광 글 없음");

            // 늘리지는 않음 (판 설정보다 긴 값은 무시)
            off.Effects.SetLinked(new[] { new ResearchModifier { Stat = ResearchStat.VeinRespawnDelay, Value = 60f } });
            Assert.AreEqual(30f, offVeins.RespawnDelay, 1e-4f, "탐광은 줄이기만");

            // 첫 광맥을 다 캐는 순간 켜짐 (해 봄 기록을 들은 연구 확장이 켜는 것과 같은 때)
            var on = NewSim(out var onVeins);
            var reports = new List<string>();
            on.EffectReported += (m, _) => reports.Add(m);
            on.Experience.Marked += (key, _) =>
            {
                if (key == ExperienceKeys.VeinExhausted)
                    on.Effects.SetLinked(new[] { new ResearchModifier { Stat = ResearchStat.VeinRespawnDelay, Value = 10f } });
            };
            ExhaustFirstVein(on, onVeins);
            Assert.AreEqual(10f, onVeins.RespawnDelay, 1e-4f);
            Assert.AreEqual(10f, onVeins.RespawnRemaining, 1e-3f, "켜진 순간 기다리던 30초가 10초로 당겨짐");
            Assert.That(reports, Has.Some.Contains("탐광: 새 광맥 신호가"), "당겨졌다는 알림");
            Tick(on, 11);
            Assert.AreEqual(2, onVeins.Round, "10초 뒤 새 신호");

            // 켜진 뒤 다음 광맥: 처음부터 새 값 + 알림에 "(탐광)"
            reports.Clear();
            var site = onVeins.Exploration.Sites[onVeins.Exploration.Sites.Count - 1];
            var dockCell = site.Cell - site.Direction; // 새 광맥 바로 앞 칸 (같은 방향이면 첫 도킹 바깥 — 정거장 끝이 늘어 광맥이 한 칸 멀어짐)
            if (!on.Grid.TryGetModule(dockCell, out _))
                Assert.IsTrue(on.Grid.TryPlace(_dock, dockCell, 0, out _), "새 광맥 앞 도킹");
            for (int i = 0; i < 200 && onVeins.ExhaustedCount < 2; i++)
                on.Tick(1f);
            Assert.AreEqual(2, onVeins.ExhaustedCount, "두 번째 광맥도 다 캠");
            Assert.AreEqual(10f, onVeins.RespawnRemaining, 1e-3f);
            Assert.That(reports, Has.Some.Contains("(탐광)"), "다 캔 알림에 탐광 표시");
        }

        /// <summary>첫 신호를 기다려 광맥에 맞닿게 도킹을 두고 다 캘 때까지 1초씩 (다 캔 틱에서 멈춤).</summary>
        private void ExhaustFirstVein(StationSimulation sim, OreVeinSystem veins)
        {
            Tick(sim, 2);
            Assert.AreEqual(1, veins.Exploration.Sites.Count);
            var site = veins.Exploration.Sites[0];
            Assert.IsTrue(sim.Grid.TryPlace(_dock, site.Direction, 0, out _));
            for (int i = 0; i < 200 && veins.ExhaustedCount == 0; i++)
                sim.Tick(1f);
            Assert.AreEqual(1, veins.ExhaustedCount, "다 캠");
        }

        /// <summary>
        /// 연구 화면 ⑥ 원거리 채굴 (다리 건설 × 생산): 광맥에서 곧은 방향으로 1칸 (2차 2칸) 떨어져도 닿음 — 다리가 없으면 면으로 맞닿아야 함 (지금 그대로),
        /// 범위 선 (탐사 틀 ReachRadius · 십자) · 광맥 라벨 · 도킹 정보 글도 같은 값. 대각은 <see cref="RemoteMining_StraightOnly_DiagonalNeverTouches"/>.
        /// </summary>
        [Test]
        public void RemoteMining_ReachTwoCells_LabelAndRangeFollow()
        {
            var sim = NewSim(out var veins);
            Tick(sim, 2);
            var site = veins.Exploration.Sites[0]; // 코어에서 그 방향 2칸
            // 도킹 = 코어 반대쪽 → 광맥 칸까지 거리 3 (사이에 빈칸 · 코어 둘)
            Assert.IsTrue(sim.Grid.TryPlace(_dock, -site.Direction, 0, out var dock));
            Tick(sim, 2);
            Assert.AreEqual(0, veins.Reach, "다리 없음 = 맞닿아야 함");
            Assert.IsNull(veins.VeinOf(dock), "거리 3 = 닿지 않음 (지금 규칙 그대로)");
            Assert.IsFalse(veins.Touches(site));
            Assert.AreEqual(1, veins.Exploration.ReachRadius, "범위 선 = 맞닿음 1칸");
            Assert.IsTrue(veins.Exploration.ReachCross, "범위 선 = 십자 (곧은 방향만 닿음)");
            StringAssert.Contains("맞닿은", veins.Describe(site));

            sim.Effects.SetBridges(new[] { new ResearchModifier { Stat = ResearchStat.OreVeinReach, Value = 1f } }); // 1차
            Tick(sim, 2);
            Assert.AreEqual(1, veins.Reach);
            Assert.IsNull(veins.VeinOf(dock), "1칸 떨어져도 = 거리 2까지 (여기는 3)");
            Assert.AreEqual(2, veins.Exploration.ReachRadius, "범위 선도 넓어짐");
            StringAssert.Contains("일직선 1칸 떨어져도", veins.DockInfo(dock));
            StringAssert.Contains("일직선 1칸 떨어져도", veins.Describe(site));

            sim.Effects.SetBridges(new[] { new ResearchModifier { Stat = ResearchStat.OreVeinReach, Value = 2f } }); // 2차
            Tick(sim, 2);
            Assert.AreSame(site, veins.VeinOf(dock), "2칸 떨어져도 닿음");
            Assert.IsTrue(veins.Touches(site));
            Assert.IsTrue(veins.Exploration.IsWithinReach(site));
            Assert.AreEqual(2f, veins.Scale(dock), 1e-4f, "닿으면 광맥 배율 (매장량은 그대로)");
            Assert.AreEqual(3, veins.Exploration.ReachRadius);

            // 판정 자체 (한 축 위): 다리 없음 = 1칸만 (같은 칸 0은 아님 — 지금 그대로), 닿는 거리 r = 곧은 방향 1 + r칸까지
            var far = site.Direction * 2;
            Assert.IsTrue(OreVeinSystem.Within(dock, Vector3Int.zero, 0), "면으로 맞닿음 = 1칸");
            Assert.IsFalse(OreVeinSystem.Within(dock, -site.Direction, 0), "같은 칸 (0칸)은 지금처럼 아님");
            Assert.IsFalse(OreVeinSystem.Within(dock, far, 0));
            Assert.IsFalse(OreVeinSystem.Within(dock, far, 1), "3칸 > 1 + 1");
            Assert.IsTrue(OreVeinSystem.Within(dock, far, 2), "3칸 ≤ 1 + 2");
        }

        /// <summary>
        /// 원거리 채굴 거리 = 곧은 방향으로만 (사용자 결정 2026-11-30): 한 축으로만 떨어진 칸 (dx, 0, 0) · (0, dy, 0) · (0, 0, dz)에서 |d| ≤ 1 + 닿는 거리.
        /// 1차 = 한 칸 건너 맞은편 닿음 · 대각 안 닿음, 2차 = 두 칸 건너 닿음, 0 = 지금 규칙 (면으로 맞닿음 = 가로 + 세로 + 높이 1)과 같음.
        /// 판 위에서도: 대각에 지은 가동 중 도킹은 1차 · 2차를 마쳐도 광맥을 캐지 않음 (예전 규칙이면 닿던 자리).
        /// </summary>
        [Test]
        public void RemoteMining_StraightOnly_DiagonalNeverTouches()
        {
            var sim = NewSim(out var veins);
            Tick(sim, 2);
            var site = veins.Exploration.Sites[0];
            var d = site.Direction;
            Assert.AreEqual(d * 2, site.Cell, "광맥 = 코어에서 그 방향 2칸");
            var p = d.x != 0 ? new Vector3Int(0, 0, 1) : new Vector3Int(1, 0, 0); // 옆 방향 (d와 직각)
            Assert.IsTrue(sim.Grid.TryPlace(_dock, p, 0, out var side));          // 광맥에서 p − 2d = 대각 (예전 거리 3)
            Assert.IsTrue(sim.Grid.TryPlace(_dock, d + p, 0, out var diagonal)); // 광맥에서 p − d = 대각 (예전 거리 2)
            Tick(sim, 2);
            for (int reach = 0; reach <= 2; reach++)
            {
                sim.Effects.SetBridges(new[] { new ResearchModifier { Stat = ResearchStat.OreVeinReach, Value = reach } });
                Tick(sim, 2);
                Assert.AreEqual(reach, veins.Reach);
                Assert.IsNull(veins.VeinOf(diagonal), $"닿는 거리 {reach}: 대각 (예전 거리 2) = 안 닿음");
                Assert.IsNull(veins.VeinOf(side), $"닿는 거리 {reach}: 대각 (예전 거리 3) = 안 닿음");
                Assert.IsFalse(veins.Touches(site), $"닿는 거리 {reach}: 곧은 방향 도킹 없음");
            }

            // 판정 (도킹 한 칸 = side.Origin 기준 광맥 칸 자리)
            var o = side.Origin;
            bool At(int x, int y, int z, int r) => OreVeinSystem.Within(side, o + new Vector3Int(x, y, z), r);
            // 0 = 지금 규칙 그대로: 가로 + 세로 + 높이 == 1 인 칸만 (둘레 7 × 7 × 7 모두)
            for (int x = -3; x <= 3; x++)
                for (int y = -3; y <= 3; y++)
                    for (int z = -3; z <= 3; z++)
                        Assert.AreEqual(Mathf.Abs(x) + Mathf.Abs(y) + Mathf.Abs(z) == 1, At(x, y, z, 0), $"닿는 거리 0 · ({x}, {y}, {z})");
            // 1차: 한 칸 건너 맞은편 (곧은 방향 2칸) 닿음 · 대각 안 닿음
            Assert.IsTrue(At(2, 0, 0, 1), "1차 · 한 칸 건너 (x)");
            Assert.IsTrue(At(0, -2, 0, 1), "1차 · 한 칸 건너 (아래)");
            Assert.IsTrue(At(0, 0, 2, 1), "1차 · 한 칸 건너 (z)");
            Assert.IsTrue(At(-1, 0, 0, 1), "1차 · 맞닿음도 그대로");
            Assert.IsFalse(At(1, 1, 0, 1), "1차 · 대각 (예전 거리 2 = 닿았음) 안 닿음");
            Assert.IsFalse(At(0, 1, -1, 1), "1차 · 대각 안 닿음");
            Assert.IsFalse(At(3, 0, 0, 1), "1차 · 두 칸 건너는 아직");
            Assert.IsFalse(At(0, 0, 0, 1), "같은 칸은 아님");
            // 2차: 두 칸 건너 (곧은 방향 3칸) 닿음, 대각은 여전히 안 닿음
            Assert.IsTrue(At(3, 0, 0, 2), "2차 · 두 칸 건너 (x)");
            Assert.IsTrue(At(0, 3, 0, 2), "2차 · 두 칸 건너 (위)");
            Assert.IsTrue(At(0, 0, -3, 2), "2차 · 두 칸 건너 (z)");
            Assert.IsTrue(At(2, 0, 0, 2), "2차 · 한 칸 건너도");
            Assert.IsFalse(At(2, 1, 0, 2), "2차 · 대각 (예전 거리 3 = 닿았음) 안 닿음");
            Assert.IsFalse(At(1, 1, 1, 2), "2차 · 대각 안 닿음");
            Assert.IsFalse(At(4, 0, 0, 2), "2차 · 세 칸 건너는 아님");
        }

        private StationSimulation NewSim(out OreVeinSystem veins)
        {
            var sim = new StationSimulation(new StationSimulationSettings
            {
                Balance = _config, Grades = _grades, CoreModule = _core, Events = new List<GameEventData>(), Random01 = () => 0.5f,
            });
            veins = OreVeinSystem.AttachTo(sim, _veins, () => 0.5f);
            Assert.IsNotNull(veins);
            return sim;
        }

        private static void Tick(StationSimulation sim, int seconds)
        {
            for (int i = 0; i < seconds; i++)
                sim.Tick(1f);
        }

        private ModuleData Module(string name, bool removable, float metal)
        {
            var m = Create<ModuleData>();
            m.name = name;
            var so = new SerializedObject(m);
            so.FindProperty("_removable").boolValue = removable;
            if (metal > 0f)
                Fill(so.FindProperty("_production"), R(ResourceType.Metal, metal));
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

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
