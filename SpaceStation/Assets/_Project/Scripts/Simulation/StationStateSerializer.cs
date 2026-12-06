using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 정거장 상태 캡처·복원 (세이브/로드). 복원은 새로 만든 시뮬레이션(코어만 있는 상태)에 한 번만 한다.
    /// 복원 순서: 연구 레벨(저장 한도·수용 인원에 영향) → 모듈·내구도 → 재고·인구·배터리 → 파손 → 이벤트 → 통계·타이머 → 진행 중 연구
    /// → 0초 틱으로 파생값(생산량·전력 효율·요구 충족 등)을 다시 계산.
    /// 데이터가 바뀌어 찾을 수 없는 항목(모듈·이벤트·연구)은 건너뛰고 개수를 돌려준다.
    /// 시작 효과가 있는 진행 중 이벤트(태양 폭풍)는 전력 배율을 그대로 저장·복원한다.
    /// </summary>
    public static class StationStateSerializer
    {
        public static StationState Capture(StationSimulation sim)
        {
            if (sim == null)
                throw new ArgumentNullException(nameof(sim));
            var s = new StationState { Elapsed = sim.ElapsedSeconds };

            var index = new Dictionary<ModuleInstance, int>();
            foreach (var module in sim.Grid.Modules)
            {
                if (module == sim.Core || module.Data == null)
                    continue;
                var m = new ModuleState { Data = module.Data.name, Origin = module.Origin, Rotation = module.Rotation };
                if (sim.Durability.TryGetInfo(module, out var d))
                {
                    m.HasDurability = true;
                    m.Durability = d.Current;
                    m.MaxDurability = d.Max;
                    m.Maintenances = d.MaintenanceCount;
                }
                index[module] = s.Modules.Count;
                s.Modules.Add(m);
            }

            var res = sim.Resources;
            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
            {
                if (ResourceSimulation.IsStock(type))
                    s.Stock.Add(new NamedValue(type.ToString(), res.GetStock(type)));
            }
            s.BatteryCharge = res.BatteryCharge;
            s.PowerSupplyMultiplier = res.PowerSupplyMultiplier;
            s.Population = res.Population;

            var pop = sim.Population;
            s.Satisfaction = pop.Satisfaction;
            s.GrowthProgress = pop.GrowthProgress;
            s.OxygenLossTimer = pop.OxygenLossTimer;
            s.LowSatisfactionLossTimer = pop.LowSatisfactionLossTimer;
            s.OvercrowdedLossTimer = pop.OvercrowdedLossTimer;

            // 파손: 대기 중이 아닌 것 먼저, 대기열은 순서대로 (복원 시 호출 순서 = 대기 순서)
            foreach (var info in sim.Damage.DamagedModules)
            {
                if (!info.IsQueued && index.TryGetValue(info.Module, out int i))
                    s.Damage.Add(ToState(info, i));
            }
            foreach (var info in sim.Damage.Queue)
            {
                if (index.TryGetValue(info.Module, out int i))
                    s.Damage.Add(ToState(info, i));
            }

            s.TimeUntilNextEvent = sim.Events.TimeUntilNext;
            foreach (var a in sim.Events.ActiveEvents)
                s.ActiveEvents.Add(new EventState { Data = a.Data.name, Duration = a.Duration, Remaining = a.Remaining });
            s.UpcomingEvent = sim.Events.Upcoming != null ? sim.Events.Upcoming.name : "";
            s.PlannedMeteorHits = sim.PlannedMeteorHits;
            foreach (var t in sim.PlannedMeteorTargets)
                if (index.TryGetValue(t, out int i))
                    s.PlannedMeteorTargets.Add(i);

            s.ReachedFinalGrade = sim.Progression.HasReachedVictory;
            s.ReachedTopGrade = sim.Progression.HasReachedTopGrade;
            s.HighestGrade = sim.Progression.HighestGradeIndex;
            s.Segment = sim.Session.CaptureSegment();
            var session = sim.Session;
            s.Session = new SessionState
            {
                HasEverHadPopulation = session.HasEverHadPopulation,
                MaxPopulation = session.MaxPopulation,
                EventsExperienced = session.EventsExperienced,
                ModulesDestroyed = session.ModulesDestroyed,
                DamageSpreads = session.DamageSpreads,
                MeteorsIntercepted = session.MeteorsIntercepted,
                MeteorsBlocked = session.MeteorsBlocked,
                Ricochets = session.Ricochets,
                Syntheses = session.Syntheses,
            };
            s.OxygenFailTimer = sim.Failure.OxygenTimer;
            s.SatisfactionFailTimer = sim.Failure.SatisfactionTimer;
            s.CoreFailTimer = sim.Failure.CoreTimer;

            foreach (var c in sim.Research.Categories)
                s.ResearchLevels.Add(new NamedValue(c.name, sim.Research.GetLevel(c)));
            foreach (var p in sim.Research.Projects)
                s.Projects.Add(new ProjectState { Category = p.Category.name, TargetLevel = p.TargetLevel, Progress = p.Progress });

            var auto = sim.Automation;
            s.Automation = new AutomationState
            {
                AutoMaintain = auto.AutoMaintain,
                AutoRebuild = auto.AutoRebuild,
                Threshold = auto.Threshold,
                ReserveRatio = auto.ReserveRatio,
                AutoMaintainCount = auto.AutoMaintainCount,
                AutoRebuildCount = auto.AutoRebuildCount,
                HasAutoRepair = true,
                AutoRepair = auto.AutoRepair,
                AutoRepairCount = auto.AutoRepairCount,
            };
            if (sim.Tutorial != null && sim.Tutorial.Active && !sim.Tutorial.Data.Transient) // 13-4 저장하지 않는 짧은 안내는 빼고
                s.Tutorial = sim.Tutorial.Capture();
            sim.Residents?.Capture(s.Residents, m => m == sim.Core ? -2 : index.TryGetValue(m, out int i) ? i : -1);

            // 11-17 ② 보급 상자 (놓인 방 = 모듈 순번, 코어 -2)
            foreach (var c in sim.Supply.Crates)
            {
                int at = c.Module == sim.Core ? -2 : index.TryGetValue(c.Module, out int i) ? i : -2;
                s.Crates.Add(new CrateState { Module = at, Resource = c.Resource.ToString(), Amount = c.Amount, Bonus = c.Bonus.ToString(), Slot = c.Slot });
            }
            s.ResearchPoints = sim.Supply.ResearchPoints;
            s.FreeRepairs = sim.Supply.FreeRepairs;

            // 12-0b 공통 틀 시스템 (Phase 12 새 시스템은 각자 상태를 문자열로)
            foreach (var system in sim.Systems)
            {
                string state = system.Capture(m => m == sim.Core ? -2 : m != null && index.TryGetValue(m, out int i) ? i : -1);
                if (state != null)
                    s.Systems.Add(new SystemState { Key = system.Key, State = state });
            }
            return s;
        }

        private static DamageState ToState(DamageInfo info, int module) => new DamageState
        {
            Module = module,
            TimeUntilDestroyed = info.NeverDestroyed ? -1f : info.TimeUntilDestroyed, // 8-5 장갑: 음수 = 파괴 없음
            Repairing = info.IsRepairing,
            RepairRemaining = info.RepairRemaining,
            TimeUntilSpread = float.IsPositiveInfinity(info.TimeUntilSpread) ? -1f : info.TimeUntilSpread,
            HasSpread = info.HasSpread,
            Queued = info.IsQueued,
        };

        /// <summary>새 시뮬레이션에 상태를 복원한다. 반환: 찾지 못해 건너뛴 항목 수.</summary>
        public static int Restore(StationSimulation sim, StationState s)
        {
            if (sim == null)
                throw new ArgumentNullException(nameof(sim));
            if (s == null)
                return 0;
            int missing = 0;
            // 복원하는 동안은 게임 오버를 판정하지 않음 — 다 복원한 뒤 8번 Tick(0)에서 판정 (서사판 14-7: 주민 0명으로 끝난 판을 불러오면
            // 새 판의 시작 인구로 '주민이 있었음'이 켜진 채 인구 0이 들어와, 빈 정거장을 허락하는 장 기록이 복원되기 전에 게임 오버가 났음)
            bool noGameOver = sim.Session.NoGameOver;
            sim.Session.NoGameOver = true;

            // 1. 연구 레벨 (저장 한도·수용 인원·배터리 용량이 먼저 맞아야 재고가 잘리지 않음)
            foreach (var lv in s.ResearchLevels)
            {
                var category = FindCategory(sim, lv.Name);
                if (category == null)
                {
                    if (lv.Value > 0f)
                        missing++;
                    continue;
                }
                sim.Research.SetLevel(category, (int)Math.Round(lv.Value));
            }
            var auto = sim.Automation;
            auto.AutoMaintain = s.Automation.AutoMaintain;
            auto.AutoRebuild = s.Automation.AutoRebuild;
            auto.Threshold = s.Automation.Threshold;
            auto.ReserveRatio = s.Automation.ReserveRatio;
            auto.AutoMaintainCount = s.Automation.AutoMaintainCount;
            auto.AutoRebuildCount = s.Automation.AutoRebuildCount;
            if (s.Automation.HasAutoRepair)
            {
                auto.AutoRepair = s.Automation.AutoRepair;
                auto.AutoRepairCount = s.Automation.AutoRepairCount;
            }

            // 2. 모듈 (규칙·비용 없이 그대로 배치) + 내구도
            var placed = new ModuleInstance[s.Modules.Count];
            sim.BeginBulkPlace(); // 12-3c-opt: 전체 재계산은 다 놓은 뒤 한 번
            for (int i = 0; i < s.Modules.Count; i++)
            {
                var m = s.Modules[i];
                var data = sim.FindModuleData(m.Data); // 등급 해금 목록 + 12-3 레시피 결과(진화 모듈)
                if (data == null || !sim.Grid.TryPlace(data, m.Origin, m.Rotation, out var module))
                {
                    missing++;
                    continue;
                }
                placed[i] = module;
                if (m.HasDurability)
                    sim.Durability.Restore(module, m.Durability, m.MaxDurability, m.Maintenances);
            }
            sim.EndBulkPlace();

            // 3. 재고·인구·배터리 (한도는 배치 때 다시 계산됨)
            foreach (var v in s.Stock)
            {
                if (Enum.TryParse(v.Name, out ResourceType type))
                    sim.Resources.SetStock(type, v.Value);
            }
            sim.Resources.SetPopulation(s.Population);
            // Phase 10 주민 (집은 모듈 순번, 코어 -2). 인원과 다르면 다음 갱신에서 맞춤
            sim.Residents?.Restore(s.Residents, i => i == -2 ? sim.Core : i >= 0 && i < placed.Length ? placed[i] : null);
            sim.Resources.RestoreBattery(s.BatteryCharge);
            sim.Resources.PowerSupplyMultiplier = s.PowerSupplyMultiplier;

            // 4. 파손 (대기열 순서 유지)
            foreach (var d in s.Damage)
            {
                var module = d.Module >= 0 && d.Module < placed.Length ? placed[d.Module] : null;
                if (module == null)
                {
                    missing++;
                    continue;
                }
                sim.Damage.Restore(module, d.TimeUntilDestroyed, d.Repairing, d.RepairRemaining, d.TimeUntilSpread, d.HasSpread, d.Queued);
            }

            // 5. 이벤트
            sim.Events.RestoreTimer(s.TimeUntilNextEvent);
            foreach (var e in s.ActiveEvents)
            {
                var data = FindEvent(sim, e.Data);
                if (data == null)
                {
                    missing++;
                    continue;
                }
                sim.Events.RestoreActive(data, e.Duration, e.Remaining);
            }
            if (!string.IsNullOrEmpty(s.UpcomingEvent))
            {
                var upcoming = FindEvent(sim, s.UpcomingEvent);
                if (upcoming == null)
                    missing++;
                else
                {
                    sim.Events.RestoreUpcoming(upcoming);
                    var targets = new List<ModuleInstance>();
                    foreach (int i in s.PlannedMeteorTargets ?? new List<int>())
                        if (i >= 0 && i < placed.Length)
                            targets.Add(placed[i]);
                    sim.RestoreMeteorPlan(s.PlannedMeteorHits, targets); // 사라진 대상은 다시 뽑아 채움
                }
            }

            // 6. 통계·타이머·만족도
            var ss = s.Session ?? new SessionState();
            sim.Session.Restore(ss.HasEverHadPopulation, ss.MaxPopulation, ss.EventsExperienced, ss.ModulesDestroyed, ss.DamageSpreads,
                ss.MeteorsIntercepted, ss.MeteorsBlocked, ss.Ricochets);
            sim.Session.RestoreSyntheses(ss.Syntheses);
            sim.Failure.Restore(s.OxygenFailTimer, s.SatisfactionFailTimer, s.CoreFailTimer);
            sim.Population.Restore(s.Satisfaction, s.GrowthProgress, s.OxygenLossTimer, s.LowSatisfactionLossTimer, s.OvercrowdedLossTimer);
            sim.RestoreElapsed(s.Elapsed);

            // 7. 진행 중 연구
            foreach (var p in s.Projects)
            {
                var category = FindCategory(sim, p.Category);
                if (category == null || !sim.Research.RestoreProject(category, p.TargetLevel, p.Progress))
                    missing++;
            }

            // 7-0. 11-17 ② 보급 상자 · 연구 포인트 · 무료 수리권 (방을 찾지 못하면 코어로)
            foreach (var c in s.Crates ?? new List<CrateState>())
            {
                var module = c.Module >= 0 && c.Module < placed.Length && placed[c.Module] != null ? placed[c.Module] : sim.Core;
                Enum.TryParse(c.Resource, out ResourceType type);
                Enum.TryParse(c.Bonus, out CrateBonus bonus);
                sim.Supply.Restore(new SupplyCrate { Module = module, Resource = type, Amount = c.Amount, Bonus = bonus, Slot = c.Slot });
            }
            sim.Supply.SetCounts(s.ResearchPoints, s.FreeRepairs);

            // 7-1. 튜토리얼 (호스트가 저장에 진행 중 튜토리얼이 있으면 미리 StartTutorial)
            sim.Tutorial?.Restore(s.Tutorial);

            // 7-2. 12-0b 공통 틀 시스템 (키가 없는 시스템은 새 판처럼, 모르는 키는 건너뜀)
            if (s.Systems != null)
            {
                foreach (var entry in s.Systems)
                {
                    var system = entry != null ? sim.GetSystem(entry.Key) : null;
                    if (system == null)
                    {
                        missing++;
                        continue;
                    }
                    system.Restore(entry.State, i => i == -2 ? sim.Core : i >= 0 && i < placed.Length ? placed[i] : null);
                }
            }

            // 8. 파생값 다시 계산 (시간은 흐르지 않음), 최고 등급 기록 · 구간 시작 값은 그 뒤에 덮어씀
            //    (복원 중 등급이 오르며 생긴 ★ · 결과 화면 구간 마감을 지움 — UI는 아직 구독 전)
            sim.Session.NoGameOver = noGameOver;
            sim.Tick(0f);
            var prog = sim.Progression;
            int highest = s.HighestGrade;
            if (highest < 0) // 12-1 전 세이브: 대형 도달 = 승리 등급, 초대형(당시 최고 등급) 도달 = 그 다음 등급
                highest = s.ReachedTopGrade ? prog.VictoryGradeIndex + 1 : s.ReachedFinalGrade ? prog.VictoryGradeIndex : 0;
            prog.RestoreReached(s.ReachedFinalGrade || prog.IsAtOrAboveVictory,
                (s.HighestGrade >= 0 && s.ReachedTopGrade) || (prog.IsFinalGrade && prog.GradeIndex > prog.VictoryGradeIndex),
                highest);
            sim.Session.RestoreSegment(s.Segment ?? new SegmentStart());
            return missing;
        }

        private static ResearchCategoryData FindCategory(StationSimulation sim, string name)
        {
            foreach (var c in sim.Research.Categories)
                if (c.name == name)
                    return c;
            return null;
        }

        private static GameEventData FindEvent(StationSimulation sim, string name)
        {
            foreach (var e in sim.EventPool)
                if (e != null && e.name == name)
                    return e;
            return null;
        }
    }
}
