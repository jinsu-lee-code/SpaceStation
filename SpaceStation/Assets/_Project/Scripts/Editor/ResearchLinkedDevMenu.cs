using SpaceStation.UI;
using UnityEditor;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 연구 화면 ⑧ 연계 가지 확인용 개발 메뉴 (플레이 중 · 새 연구 화면이 열려 있을 때만, 2026-11-30): 지금 보이는 분야의 해 봄형 연계 연구에 해 봄 기록을 넣음.
    /// 실제로 해 본 것과 같은 길 (<see cref="SpaceStation.Simulation.ExperienceLog.Mark(string, int)"/> → 연구 확장이 듣고 켬 → 화면 완료 연출 · 알림) — 연구 확장 코드를 따로 부르지 않음.
    /// 하나씩 = 빠진 키 하나에 1회 (n/m 배지가 한 칸씩), 모두 = 그 분야 해 봄형을 모두 채움 (줄 레벨 전이면 설정에 따라 "해 봄 완료 · Lv.N에 닿으면 켜짐").
    /// </summary>
    public static class ResearchLinkedDevMenu
    {
        private const string DevOne = "SpaceStation/Research/Dev - Linked: Mark One Experience (Shown Field)";
        private const string DevAll = "SpaceStation/Research/Dev - Linked: Mark All Experience (Shown Field)";

        /// <summary>지금 판의 시뮬레이션 (플레이 중이 아니면 null).</summary>
        private static SpaceStation.Simulation.StationSimulation PlaySim()
        {
            if (!EditorApplication.isPlaying)
                return null;
            var station = UnityEngine.Object.FindFirstObjectByType<SpaceStation.Building.StationController>();
            return station != null ? station.Simulation : null;
        }

        [MenuItem(DevOne)]
        private static void MarkOne() => Mark(all: false);

        [MenuItem(DevAll)]
        private static void MarkAll() => Mark(all: true);

        private static void Mark(bool all)
        {
            var sim = PlaySim();
            var screen = ResearchScreen.Instance;
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null || screen == null || !screen.IsOpen)
            {
                UnityEngine.Debug.Log("[ResearchScreen] 개발: 새 연구 화면 [연구] 탭을 연 채로 누르세요");
                return;
            }
            var field = screen.Front.Shown.Center;
            int marked = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || l.Category != field || sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, all ? missing : 1);
                    marked++;
                    if (!all)
                    {
                        UnityEngine.Debug.Log($"[ResearchScreen] 개발: 해 봄 기록 {key} +1 ({l.DisplayName})");
                        return;
                    }
                }
            }
            UnityEngine.Debug.Log(marked > 0
                ? $"[ResearchScreen] 개발: {field} 해 봄형 연계 연구 기록 {marked}개를 채움"
                : $"[ResearchScreen] 개발: {field}에 채울 해 봄 기록이 없음 (해 봄형이 없거나 이미 켜짐)");
        }

        [MenuItem(DevOne, true)]
        [MenuItem(DevAll, true)]
        private static bool Validate() => PlaySim() != null && ResearchScreen.IsOpenNow;

        // ---------------- ⑩-1 (2026-11-30) ----------------

        private const string DevAutomation = "SpaceStation/Research/Dev - Automation: Mark Experience (Learning Path)";

        /// <summary>
        /// ⑩-1 연구 대기열 확인용: 자동화 줄 해 봄형 연계 연구 (학습 경로 = 뇌 미로 · 시냅스)의 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬).
        /// 자동화 분야는 연구 화면 가운데 분야가 아니라 위 메뉴로는 못 채움. 대기열이 돌려면 처리 모듈 (AI 중추)이 가동 중이어야 함 (없으면 ④ 칸 카드에 "멈춤").
        /// </summary>
        [MenuItem(DevAutomation)]
        private static void MarkAutomation()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || l.Category != SpaceStation.Data.ResearchCategory.Automation || sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(marked > 0
                ? $"[ResearchScreen] 개발: 자동화 줄 해 봄 기록 {marked}개를 채움 (켜지려면 정비 자동화 완료 · 줄 레벨, 대기열이 돌려면 AI 중추 가동)"
                : "[ResearchScreen] 개발: 자동화 줄에 채울 해 봄 기록이 없음 (해 봄형이 없거나 이미 켜짐)");
        }

        [MenuItem(DevAutomation, true)]
        private static bool ValidateAutomation() => PlaySim() != null;

        // ---------------- ⑩-2 다음 위험 예고 (2026-11-30) ----------------

        private const string DevDrill = "SpaceStation/Research/Dev - Incident Drill: Mark Experience";
        private const string DevSoon = "SpaceStation/Research/Dev - Incidents: Next In 10 Seconds";
        private const string DevLog = "SpaceStation/Research/Dev - Incidents: Log Forecast";

        /// <summary>
        /// ⑩-2 확인용: 효과가 다음 사고 예고 (<see cref="SpaceStation.Data.ResearchStat.IncidentForecast"/>)인 해 봄형 연계 연구 (사고 대응 훈련 = 기본 사고 넷 각 1회)의
        /// 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬). 연구 화면을 열지 않아도 됨 (1인칭 내부 안에서도).
        /// 해 봄 대기가 켜진 판 (tycoon)은 그 분야 (유지보수)가 줄 레벨 (중형 줄 = Lv.3)에 닿아야 켜짐.
        /// </summary>
        [MenuItem(DevDrill)]
        private static void MarkDrill()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0, found = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || !GivesForecast(l))
                    continue;
                found++;
                if (sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(found == 0 ? "[ResearchScreen] 개발: 이 판에 다음 사고 예고 연구가 없음"
                : marked > 0 ? $"[ResearchScreen] 개발: 사고 대응 훈련 해 봄 기록 {marked}개를 채움 (켜지려면 그 분야가 줄 레벨에 닿아야 할 수 있음 — 연구 화면 유지보수 연계 가지)"
                : "[ResearchScreen] 개발: 사고 대응 훈련은 이미 켜졌거나 기록이 다 있음");
        }

        private static bool GivesForecast(SpaceStation.Data.LinkedResearchData l)
        {
            if (l.Level == null || l.Level.Modifiers == null)
                return false;
            foreach (var m in l.Level.Modifiers)
            {
                if (m.Stat == SpaceStation.Data.ResearchStat.IncidentForecast && m.Value > 0.5f)
                    return true;
            }
            return false;
        }

        /// <summary>⑩-2 확인용: 1인칭 내부에서 다음 사고까지 남은 시간을 10초로 줄임 (예고 칩이 깜빡이다 그 종류가 실제로 생기는지 — 사고 중 · 튜토리얼 중이면 안 함).</summary>
        [MenuItem(DevSoon)]
        private static void NextSoon()
        {
            var incidents = SpaceStation.Interior.InteriorIncidents.Current;
            UnityEngine.Debug.Log(incidents != null && incidents.DevSetTimer(10f)
                ? "[ResearchScreen] 개발: 다음 사고까지 10초 (방을 옮기면 예고도 다시 계산됨)"
                : "[ResearchScreen] 개발: 1인칭 내부에서 · 처리 중인 사고가 없을 때 누르세요");
        }

        /// <summary>⑩-2 확인용: 지금 예고 (방 · 종류 · 남은 초)를 콘솔에 — 연구와 상관없이 계산 (실제로 생긴 사고 알림과 견줘 보기).</summary>
        [MenuItem(DevLog)]
        private static void LogForecast()
        {
            var incidents = SpaceStation.Interior.InteriorIncidents.Current;
            if (incidents != null && incidents.TryGetForecast(out var room, out var kind, out float left))
                UnityEngine.Debug.Log($"[ResearchScreen] 개발: 다음 사고 = {(room.Data != null ? room.Data.DisplayName : "?")} · {SpaceStation.Interior.InteriorIncidentRules.Title(kind)} · {left:0.0}초 뒤 (지금 방 그대로면)");
            else
                UnityEngine.Debug.Log("[ResearchScreen] 개발: 예고 없음 (밖 · 사고 중 · 튜토리얼 중 · 사고가 날 방 없음)");
        }

        [MenuItem(DevDrill, true)]
        private static bool ValidateDrill() => PlaySim() != null;

        [MenuItem(DevSoon, true)]
        [MenuItem(DevLog, true)]
        private static bool ValidateIncidents() => PlaySim() != null && SpaceStation.Interior.InteriorIncidents.Current != null;

        // ---------------- ⑩-3 수리 자동 우선순위 (2026-11-30) ----------------

        private const string DevRepairOrder = "SpaceStation/Research/Dev - Repair Order: Mark Experience";
        private const string DevBreak = "SpaceStation/Research/Dev - Damage: Break 3 Modules";

        /// <summary>
        /// ⑩-3 확인용: 효과가 수리 순서 규칙 (<see cref="SpaceStation.Data.ResearchStat.RepairPriorityRules"/>)인 해 봄형 연계 연구 (수리 순서 = 수리 사령부 드론 순서 기억하기 1회)의
        /// 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬). 해 봄 대기가 켜진 판 (tycoon)은 유지보수가 줄 레벨 (대륙 줄 = Lv.7)에 닿아야 켜짐
        /// (⑥ 개발 메뉴로 레벨을 올리거나 바깥 비용 연구).
        /// </summary>
        [MenuItem(DevRepairOrder)]
        private static void MarkRepairOrder()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0, found = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || !RepairPriorityUi.IsGiver(l))
                    continue;
                found++;
                if (sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(found == 0 ? "[ResearchScreen] 개발: 이 판에 수리 순서 연구가 없음"
                : marked > 0 ? "[ResearchScreen] 개발: 수리 순서 해 봄 기록을 채움 (켜지려면 유지보수가 그 줄 레벨에 닿아야 할 수 있음 — 연구 화면 유지보수 연계 가지)"
                : "[ResearchScreen] 개발: 수리 순서는 이미 켜졌거나 기록이 다 있음");
        }

        /// <summary>
        /// ⑩-3 확인용: 코어가 아닌 파손 안 된 모듈 셋을 파손시킴 (그리드를 넷으로 나눈 자리 — 코어 가까운 것 · 먼 것 · 거주가 섞이게). 파손 목록 칩 · 수리 순서 규칙을 볼 때.
        /// HUD 파손 목록은 판 데이터 등급 (tycoon = 중형)에 닿았거나 수리 순서를 마쳤을 때만 보임.
        /// </summary>
        [MenuItem(DevBreak)]
        private static void BreakThree()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            var modules = sim.Grid.Modules;
            int broken = 0;
            for (int part = 1; part <= 3 && modules.Count > 0; part++)
            {
                int start = modules.Count * part / 4;
                for (int k = 0; k < modules.Count; k++)
                {
                    var m = modules[(start + k) % modules.Count];
                    if (m == sim.Core || sim.Damage.IsDamaged(m))
                        continue;
                    if (sim.Damage.Damage(m))
                    {
                        broken++;
                        break;
                    }
                }
            }
            UnityEngine.Debug.Log($"[ResearchScreen] 개발: 모듈 {broken}개 파손 · 파손 목록 {(SpaceStation.Simulation.RepairPriority.ListShown(sim) ? "보임 (왼쪽 위 추적기 아래 칩)" : "안 보임 (판 데이터 등급 전 · 수리 순서 전)")}");
        }

        [MenuItem(DevRepairOrder, true)]
        [MenuItem(DevBreak, true)]
        private static bool ValidateRepair() => PlaySim() != null;

        // ---------------- ⑩-4 전력 배분 우선순위 (2026-11-30) ----------------

        private const string DevShortage = "SpaceStation/Research/Dev - Power: Shortage On-Off (Supply 40%)";
        private const string DevBalancing = "SpaceStation/Research/Dev - Load Balancing: Learn Tier 1";
        private const string DevPowerLog = "SpaceStation/Research/Dev - Power Order: Log";

        /// <summary>
        /// ⑩-4 확인용: 전력 부족 만들기 — 모든 발전 배율 (태양 폭풍과 같은 칸 <see cref="SpaceStation.Simulation.ResourceSimulation.PowerSupplyMultiplier"/>)을 40% ↔ 100%로.
        /// 배터리가 있으면 비어야 모자람 (부하 분산을 익혔으면 그 전에 미리 끔). 태양 폭풍이 지나가면 그 끝이 100%로 되돌림.
        /// </summary>
        [MenuItem(DevShortage)]
        private static void ToggleShortage()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            var res = sim.Resources;
            res.PowerSupplyMultiplier = res.PowerSupplyMultiplier > 0.5f ? 0.4f : 1f;
            var p = sim.PowerPriority;
            UnityEngine.Debug.Log($"[PowerPriority] 개발: 발전 배율 {res.PowerSupplyMultiplier * 100f:0}% · 배터리 {res.BatteryCharge:0}/{res.BatteryCapacity:0} · "
                                  + (p == null ? "전력 배분 없음 (연구 확장 설정이 없는 판)"
                                      : !p.Unlocked ? "끄는 차례 카드 잠김 (무료 몫 등급 전 · 부하 분산 전 — 아래 메뉴로 1차를 익히면 열림)"
                                      : $"방식 {SpaceStation.UI.PowerPriorityUi.ModeName(p.Mode)} (자원 창 전력 줄을 눌러 카드)"));
        }

        /// <summary>⑩-4 확인용: 효과에 끄는 순서 자동 (<see cref="SpaceStation.Data.ResearchStat.PowerPriorityAuto"/>)이 있는 다리 (부하 분산)의 1차를 마친 것으로 (배전 범위 +1도 함께).</summary>
        [MenuItem(DevBalancing)]
        private static void LearnBalancing()
        {
            var sim = PlaySim();
            if (sim == null || sim.ResearchExpansion == null)
                return;
            foreach (var bridge in sim.ResearchExpansion.Bridges)
            {
                if (bridge == null || !GivesPowerAuto(bridge))
                    continue;
                if (sim.ResearchExpansion.StageOf(bridge) < 1)
                    sim.ResearchExpansion.SetStage(bridge, 1);
                UnityEngine.Debug.Log($"[PowerPriority] 개발: {bridge.DisplayName} 1차 완료 · 미리 끄기 {(sim.Effects.PowerPriorityAuto ? "켜짐" : "꺼짐")} (차례대로 끄기를 고른 판에서 돎)");
                return;
            }
            UnityEngine.Debug.Log("[PowerPriority] 개발: 이 판에 끄는 순서 자동 다리가 없음");
        }

        private static bool GivesPowerAuto(SpaceStation.Data.BridgeResearchData bridge)
        {
            for (int tier = 1; tier <= bridge.TierCount; tier++)
            {
                var t = bridge.GetTier(tier);
                if (t == null || t.Modifiers == null)
                    continue;
                foreach (var m in t.Modifiers)
                    if (m.Stat == SpaceStation.Data.ResearchStat.PowerPriorityAuto && m.Value > 0.5f)
                        return true;
            }
            return false;
        }

        /// <summary>⑩-4 확인용: 지금 방식 · 차례 · 꺼 둔 모듈 · 발전 추세 · 배터리를 콘솔에.</summary>
        [MenuItem(DevPowerLog)]
        private static void LogPowerOrder()
        {
            var sim = PlaySim();
            var p = sim?.PowerPriority;
            if (p == null)
            {
                UnityEngine.Debug.Log("[PowerPriority] 개발: 전력 배분 없음 (연구 확장 설정이 없는 판)");
                return;
            }
            var res = sim.Resources;
            var order = new System.Text.StringBuilder();
            foreach (var c in p.Order)
                order.Append(order.Length > 0 ? " → " : "").Append(SpaceStation.Data.ModuleCategoryExtensions.DisplayName(c));
            UnityEngine.Debug.Log($"[PowerPriority] 개발: 열림 {p.Unlocked} (등급 {p.FreeUnlocked} · 부하 분산 {p.Researched}) · 방식 {SpaceStation.UI.PowerPriorityUi.ModeName(p.Mode)} · 차례 {order} · "
                                  + $"꺼 둠 {p.ShedCount} ({p.ShedSummary()}) · 아낀 전력 {p.ShedPower:0.#} · 발전 {res.PowerSupply:0.#} (추세 {p.SupplySlope:+0.##;-0.##;0}/s) · 수요 {res.PowerDemand:0.#} · "
                                  + $"배터리 {res.BatteryCharge:0}/{res.BatteryCapacity:0} · 효율 {res.PowerEfficiency * 100f:0}%");
        }

        [MenuItem(DevShortage, true)]
        [MenuItem(DevBalancing, true)]
        [MenuItem(DevPowerLog, true)]
        private static bool ValidatePower() => PlaySim() != null;

        // ---------------- ⑩-5 이민선 예보 (2026-11-30) ----------------

        private const string DevOnTime = "SpaceStation/Research/Dev - On-Time Service: Mark Experience";
        private const string DevShipSoon = "SpaceStation/Research/Dev - Immigration: Next Ship In 35 Seconds";
        private const string DevShipLog = "SpaceStation/Research/Dev - Immigration: Log Forecast";

        /// <summary>
        /// ⑩-5 확인용: 효과가 이민선 예보 (<see cref="SpaceStation.Data.ResearchStat.ImmigrationForecast"/>)인 해 봄형 연계 연구 (정시 운행 = 궤도 도시 궤도열차 멈추기 1회)의
        /// 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬). 해 봄 대기가 켜진 판 (tycoon)은 건설이 줄 레벨 (대륙 줄 = Lv.7)에 닿아야 켜짐.
        /// </summary>
        [MenuItem(DevOnTime)]
        private static void MarkOnTime()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0, found = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || !ImmigrationForecastUi.IsGiver(l))
                    continue;
                found++;
                if (sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(found == 0 ? "[ResearchScreen] 개발: 이 판에 정시 운행 연구가 없음"
                : marked > 0 ? "[ResearchScreen] 개발: 정시 운행 해 봄 기록을 채움 (켜지려면 건설이 그 줄 레벨에 닿아야 할 수 있음 — 연구 화면 건설 연계 가지)"
                : "[ResearchScreen] 개발: 정시 운행은 이미 켜졌거나 기록이 다 있음");
        }

        /// <summary>
        /// ⑩-5 확인용: 다음 이민선까지 35초로 (여객 도킹 포트가 가동 중일 때만). 정시 운행을 익혔으면 5초 뒤 (30초 전) 알림 카드, 35초 뒤 실제 도착 → 예보와 견줌.
        /// </summary>
        [MenuItem(DevShipSoon)]
        private static void ShipSoon()
        {
            var sim = PlaySim();
            if (sim == null || sim.Immigration == null)
                return;
            sim.Immigration.DevSetTimeLeft(35f);
            UnityEngine.Debug.Log(sim.Immigration.TimeLeft < 0f
                ? "[Immigration] 개발: 포트 시계가 안 돎 (가동 중인 여객 도킹 포트 없음 · 서사판 시계)"
                : $"[Immigration] 개발: 다음 이민선 {sim.Immigration.TimeLeft:0.#}초 · 예보 {(SpaceStation.Simulation.ImmigrationForecast.Shown(sim) ? "보임 (자원 창 인구 줄 끝)" : "안 보임 (판 데이터 등급 전 · 정시 운행 전)")}");
        }

        /// <summary>⑩-5 확인용: 지금 예보 (남은 시간 · 승객 · 내림 · 승객마다 특성)를 콘솔에 — 보이는지와 상관없이 (정시 운행 전이면 남은 시간까지).</summary>
        [MenuItem(DevShipLog)]
        private static void LogShip()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            var o = new SpaceStation.Simulation.ImmigrationOutlook();
            if (!SpaceStation.Simulation.ImmigrationForecast.TryGet(sim, o))
            {
                UnityEngine.Debug.Log("[Immigration] 개발: 예보 없음 (포트 시계가 안 돎)");
                return;
            }
            var config = sim.Residents != null ? sim.Residents.Config : null;
            var sb = new System.Text.StringBuilder();
            sb.Append($"[Immigration] 개발: 보임 {SpaceStation.Simulation.ImmigrationForecast.Shown(sim)} (등급 {SpaceStation.Simulation.ImmigrationForecast.FreeUnlocked(sim)} · 정시 운행 {o.Detailed}) · ")
              .Append($"다음 {o.TimeLeft:0.#}초 · 포트 {o.Ports} · 간격 {o.Interval:0.#}초 · 빈 집 {o.Room} · 만족도 {o.Satisfaction:0.#}/{o.MinSatisfaction:0}");
            if (o.Detailed)
            {
                sb.Append($" · 승객 {o.Passengers} · 내림 {o.Landing} · 특성 미리 {o.TraitsKnown} · 귀환 가능 {o.ReturnPossible}");
                if (o.TraitsKnown)
                    for (int i = 0; i < o.Passengers; i++)
                    {
                        sb.Append("\n  ").Append(i + 1).Append(". ");
                        var traits = o.TraitsOf(i);
                        for (int k = 0; k < traits.Count; k++)
                            sb.Append(k > 0 ? " · " : "").Append(SpaceStation.Simulation.ImmigrationForecast.TraitName(config, traits[k]));
                        if (traits.Count == 0)
                            sb.Append("특성 없음");
                    }
                sb.Append("\n  알림 글: ").Append(SpaceStation.Simulation.ImmigrationForecast.NoticeText(o, config));
            }
            UnityEngine.Debug.Log(sb.ToString());
        }

        [MenuItem(DevOnTime, true)]
        [MenuItem(DevShipSoon, true)]
        [MenuItem(DevShipLog, true)]
        private static bool ValidateImmigration() => PlaySim() != null;

        // ---------------- ⑩-6 원격 현장 수리 (2026-11-30) ----------------

        private const string DevRemoteReady = "SpaceStation/Research/Dev - Remote Field Repair: Ready Now (Log)";

        /// <summary>
        /// ⑩-6 확인용: 원격 현장 수리 다시 쓰기까지를 0으로 + 지금 형편 (현장 교범 익힘 · 남은 초 · 설정 초 · 파손 수)을 콘솔에.
        /// 현장 교범 해 봄 기록 = ⑧ 메뉴 (연구 화면 유지보수 분야를 연 채 Dev - Linked: Mark All Experience — tycoon은 유지보수 Lv.3 줄에 닿아야 켜짐:
        /// ⑥ 개발 메뉴 All Fields Lv.3), 파손 = Dev - Damage: Break 3 Modules → 파손 모듈을 고르면 정보 창 수리 줄 아래 [원격 현장 수리].
        /// </summary>
        [MenuItem(DevRemoteReady)]
        private static void RemoteReady()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            var remote = sim.RemoteRepair;
            if (remote == null)
            {
                UnityEngine.Debug.Log("[Repair] 개발: 이 판에 원격 현장 수리 없음 (연구 확장 설정 없음)");
                return;
            }
            float left = remote.CooldownLeft;
            remote.DevClearCooldown();
            UnityEngine.Debug.Log($"[Repair] 개발: 원격 현장 수리 · 현장 교범 {(remote.Unlocked ? "익힘" : "전 (단추 없음)")} · 다시 쓰기까지 {left:0.#}초 → 0 (설정 {remote.CooldownSeconds:0.#}초) · 파손 {sim.Damage.DamagedCount}곳");
        }

        [MenuItem(DevRemoteReady, true)]
        private static bool ValidateRemote() => PlaySim() != null;

        // ---------------- ⑩-7 방어 목표 우선순위 (2026-11-30) ----------------

        private const string DevIntercept = "SpaceStation/Research/Dev - Intercept Manual: Mark Experience";
        private const string DevFleetNow = "SpaceStation/Research/Dev - Raid: Fleet Now";
        private const string DevFlagshipNow = "SpaceStation/Research/Dev - Raid: Flagship Now";
        private const string DevMeteorNow = "SpaceStation/Research/Dev - Defense: Meteor Now";
        private const string DevDefenseLog = "SpaceStation/Research/Dev - Defense Target: Log";
        private const string DevSquadron = "SpaceStation/Research/Dev - Squadron: Ready Now (Research + Fill)";
        private const string DevSquadronLose = "SpaceStation/Research/Dev - Squadron: Lose One (Flagship Salvo)";
        private const string DevBranchReady = "SpaceStation/Research/Dev - Defense Branch: Ready (Defense Lv + Kills)";

        /// <summary>
        /// 외부 위협 2차 ⑤ 확인용: 갈래 조건을 채움 — 방어 연구를 갈래 레벨 (8)까지 올리고 격추 점수를 조건 (20)까지 (이미 넘으면 그대로).
        /// 연구 화면 방어 줄기 Lv 8 카드에 [이 갈래로 정하기] · [갈래 바꾸기]가 켜짐.
        /// </summary>
        [MenuItem(DevBranchReady)]
        private static void BranchReady()
        {
            var sim = PlaySim();
            var raid = sim?.RaidFleet;
            if (raid == null || sim.Research == null)
                return;
            var defense = sim.Research.Find(SpaceStation.Data.ResearchCategory.Defense);
            if (defense != null && sim.Research.GetLevel(defense) < raid.Config.BranchLevel)
                sim.Research.SetLevel(defense, raid.Config.BranchLevel);
            if (raid.KillScore < raid.Config.BranchKills)
                raid.DevSetKillScore(raid.Config.BranchKills);
            UnityEngine.Debug.Log($"[Defense] 개발: 갈래 조건 — 방어 Lv {raid.DefenseLevel} / {raid.Config.BranchLevel} · 격추 {raid.KillScore} / {raid.Config.BranchKills} · 고를 수 있음 {raid.CanChooseBranch} · 지금 {raid.Branch}");
        }

        /// <summary>외부 위협 2차 ④ 확인용: 기함 일제 사격에 편대함 한 척을 잃은 것처럼 (25% 주사위 없이 — 바깥 표시 = 기함 주포 궤적 → 폭발 → 흩어짐, 조선소가 다시 만듦).</summary>
        [MenuItem(DevSquadronLose)]
        private static void SquadronLose()
        {
            var raid = PlaySim()?.RaidFleet;
            if (raid == null)
                return;
            raid.DevLoseSquadronShip();
            var view = UnityEngine.Object.FindFirstObjectByType<SpaceStation.Building.RaidFleetView>();
            UnityEngine.Debug.Log($"[Defense] 개발: 편대함 하나 잃음 → {raid.SquadronShips} / {raid.SquadronCapacity}척 · 다시 만드는 중 {raid.SquadronRebuildLeft:0}초 · 화면 {(view != null ? view.SquadronDebug : "없음")}");
        }

        /// <summary>
        /// 외부 위협 2차 ④ 확인용: 연계 연구 "방어 편대"를 마친 것으로 (저장 복원과 같은 길 — 더하기만) · 편대를 규모만큼 바로 채움.
        /// 규모 = 가동 조선소 (최대 3동) × 2 — 조선소가 없으면 0 (로그에 까닭). 습격 중이면 조선소에서 편대함이 나옴.
        /// </summary>
        [MenuItem(DevSquadron)]
        private static void SquadronReady()
        {
            var sim = PlaySim();
            var raid = sim != null ? sim.RaidFleet : null;
            var research = raid != null && raid.Config != null ? raid.Config.SquadronResearch : null;
            if (research == null || sim.ResearchExpansion == null)
            {
                UnityEngine.Debug.Log("[Defense] 개발: 이 판에 방어 편대 연구가 없음 (함대 설정의 편대 연구 칸이 비어 있음)");
                return;
            }
            if (!sim.ResearchExpansion.IsDone(research))
                sim.ResearchExpansion.Restore("{\"LinkedDone\":[\"" + research.name + "\"]}", _ => null);
            raid.DevFillSquadron();
            var view = UnityEngine.Object.FindFirstObjectByType<SpaceStation.Building.RaidFleetView>();
            UnityEngine.Debug.Log($"[Defense] 개발: 방어 편대 {raid.SquadronShips} / {raid.SquadronCapacity}척 (연구 {(sim.ResearchExpansion.IsActive(research) ? "켜짐" : "꺼짐 — 조선소 가동 필요")})"
                + $" · 화면 {(view != null ? view.SquadronDebug : "바깥 함대 그림 없음")}");
        }

        /// <summary>
        /// ⑩-7 확인용: 효과가 방어 목표 규칙 (<see cref="SpaceStation.Data.ResearchStat.DefensePriorityRules"/>)인 해 봄형 연계 연구 (요격 교범 = 궤도 방어망 별똥별 막기 1회)의
        /// 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬). 해 봄 대기가 켜진 판 (tycoon)은 방어가 줄 레벨 (대륙 줄 = Lv.7)에 닿아야 켜짐.
        /// </summary>
        [MenuItem(DevIntercept)]
        private static void MarkIntercept()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0, found = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || !DefensePriorityUi.IsGiver(l))
                    continue;
                found++;
                if (sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(found == 0 ? "[ResearchScreen] 개발: 이 판에 요격 교범 연구가 없음 (tycoon = 메뉴 Setup Linked를 돌려 연계 목록에 넣을 것)"
                : marked > 0 ? "[ResearchScreen] 개발: 요격 교범 해 봄 기록을 채움 (켜지려면 방어가 그 줄 레벨에 닿아야 할 수 있음 — 연구 화면 방어 연계 가지)"
                : "[ResearchScreen] 개발: 요격 교범은 이미 켜졌거나 기록이 다 있음");
        }

        /// <summary>⑩-7 확인용: 함대 습격 (호위함 넷)을 바로 시작 — 포탑이 포격을 격추할 때마다 반격, 습격 창 "포탑 반격 노림" 줄 · 포탑 정보 창 "노림" 줄.</summary>
        [MenuItem(DevFleetNow)]
        private static void FleetNow() => StartRaid(SpaceStation.Simulation.RaidStage.Fleet);

        /// <summary>⑩-7 확인용: 기함 습격을 바로 시작 (세부 전투면 파츠 여섯) — 규칙마다 반격이 노리는 파츠가 다름 (큰 것 먼저 = 방패 발생기 → 함교 · 기함 파츠 먼저 = 주포부터).</summary>
        [MenuItem(DevFlagshipNow)]
        private static void FlagshipNow() => StartRaid(SpaceStation.Simulation.RaidStage.Flagship);

        private static void StartRaid(SpaceStation.Simulation.RaidStage stage)
        {
            var sim = PlaySim();
            var raid = sim != null ? sim.RaidFleet : null;
            if (raid == null)
            {
                UnityEngine.Debug.Log("[Defense] 개발: 이 판에 함대 습격 없음 (외부 접촉 · 함대 설정 없음)");
                return;
            }
            if (raid.Active || raid.Pending)
            {
                UnityEngine.Debug.Log($"[Defense] 개발: 이미 습격 중 ({raid.Stage})");
                return;
            }
            raid.Start(stage, SpaceStation.Data.ContactFaction.Outlaw, "");
            UnityEngine.Debug.Log($"[Defense] 개발: {stage} 습격 {(raid.Active ? "시작" : "대기 (유성우 · 다른 포격이 끝나면)")} · 노림 표시 {(SpaceStation.Simulation.DefensePriority.Shown(sim) ? "보임" : "안 보임 (판 데이터 등급 전 · 요격 교범 전)")}");
        }

        /// <summary>⑩-7 확인용: 이벤트 목록의 운석 하나를 바로 떨어뜨림 (조기 경보 없이) — 격추 · 빗겨냄 · 튕김 결과는 알림 줄, "거주 쪽 먼저"면 튕김이 거주 모듈을 피함.</summary>
        [MenuItem(DevMeteorNow)]
        private static void MeteorNow()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            foreach (var e in sim.EventPool)
            {
                if (e is SpaceStation.Data.MeteorEventData)
                {
                    bool ok = sim.Events.Trigger(e);
                    UnityEngine.Debug.Log(ok ? $"[Defense] 개발: 운석 {e.name} 바로 · 규칙 {RuleText(sim)}" : "[Defense] 개발: 운석이 이미 진행 중");
                    return;
                }
            }
            UnityEngine.Debug.Log("[Defense] 개발: 이벤트 목록에 운석 없음");
        }

        /// <summary>⑩-7 확인용: 보이는지 (등급 · 요격 교범) · 규칙 · 습격 반격 대상 · 포탑마다 노림 글을 콘솔에.</summary>
        [MenuItem(DevDefenseLog)]
        private static void LogDefense()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            var sb = new System.Text.StringBuilder();
            sb.Append($"[Defense] 개발: 보임 {SpaceStation.Simulation.DefensePriority.Shown(sim)} (등급 {SpaceStation.Simulation.DefensePriority.FreeUnlocked(sim)} · 요격 교범 {SpaceStation.Simulation.DefensePriority.RulesOn(sim)}) · 규칙 {RuleText(sim)}");
            if (sim.RaidFleet != null && sim.RaidFleet.Active)
            {
                sb.Append("\n  습격 반격: ").Append(DefensePriorityUi.CounterText(sim.RaidFleet, sim.RaidFleet.CounterTargetNow));
                var rings = SpaceStation.Building.RaidFleetView.RingTargetsFor(sim, new System.Collections.Generic.List<SpaceStation.Building.RaidFleetView.RingTarget>());
                var view = UnityEngine.Object.FindFirstObjectByType<SpaceStation.Building.RaidFleetView>();
                sb.Append("\n  조준 테 (3D): ");
                if (rings.Count == 0)
                    sb.Append(SpaceStation.Simulation.DefensePriority.CanCounter(sim) ? "숨김" : "숨김 (반격할 포탑 없음)");
                for (int i = 0; i < rings.Count; i++)
                    sb.Append(i > 0 ? ", " : "").Append($"함선 {rings[i].Ship}{(rings[i].OnPart ? " " + SpaceStation.Simulation.RaidFleetSystem.PartName(rings[i].Part) : " 전체")}{(rings[i].Faint ? " (옅음)" : "")}");
                sb.Append(" · 화면 ").Append(view != null ? view.RingDebug : "바깥 함대 그림 없음");
                if (sim.RaidFleet.SquadronCapacity > 0)
                    sb.Append($"\n  방어 편대 {sim.RaidFleet.SquadronShips} / {sim.RaidFleet.SquadronCapacity} · 집중 {sim.RaidFleet.SquadronFocus} · 화면 {(view != null ? view.SquadronDebug : "없음")}");
            }
            int turrets = 0;
            foreach (var m in sim.Grid.Modules)
            {
                if (m.Data == null || !m.Data.IsTurret)
                    continue;
                turrets++;
                if (turrets <= 8)
                    sb.Append("\n  ").Append(m.Data.DisplayName).Append(' ').Append(m.Origin).Append(": ").Append(DefensePriorityUi.Threat(sim, m));
            }
            sb.Append($"\n  포탑 계통 {turrets}곳");
            UnityEngine.Debug.Log(sb.ToString());
        }

        private static string RuleText(SpaceStation.Simulation.StationSimulation sim)
        {
            var rule = SpaceStation.Simulation.DefensePriority.ActiveRule(sim);
            return rule.HasValue ? SpaceStation.Simulation.DefensePriority.Name(rule.Value) : "없음 (기본 순서)";
        }

        [MenuItem(DevIntercept, true)]
        [MenuItem(DevFleetNow, true)]
        [MenuItem(DevFlagshipNow, true)]
        [MenuItem(DevMeteorNow, true)]
        [MenuItem(DevDefenseLog, true)]
        [MenuItem(DevSquadron, true)]
        [MenuItem(DevSquadronLose, true)]
        [MenuItem(DevBranchReady, true)]
        private static bool ValidateDefense() => PlaySim() != null;

        // ---------------- ⑩-8 정거장 행사 (2026-11-30) ----------------

        private const string DevLandmark = "SpaceStation/Research/Dev - Landmark Registry: Mark Experience";
        private const string DevRides = "SpaceStation/Research/Dev - Landmark Registry: Mark Rides (Ride Modules On Station)";
        private const string DevEventReady = "SpaceStation/Research/Dev - Station Event: Ready Now (Log)";

        /// <summary>2단계 탑승 체험이 있는 모듈 (관람차 · 회전목마 · 후룸 · 은하철도 — 내부 모드가 탑승을 탈것 종류로 남기는 모듈, 개발 메뉴만 씀).</summary>
        private static readonly string[] RideModules = { "MD_Evo_FoodFactory", "MD_Evo_StorageComplex", "MD_Evo_CargoTransfer", "MD_Evo_GrandTorus" };

        /// <summary>
        /// ⑩-8 확인용: 효과가 탈것 승객 (<see cref="SpaceStation.Data.ResearchStat.ImmigrantPerRide"/>)인 해 봄형 연계 연구 (명소 등록 = 2단계 탑승 체험 1회)의
        /// 해 봄 기록을 채움 (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬). 해 봄 대기가 켜진 판 (tycoon)은 거주환경이 줄 레벨 (도시 줄 = Lv.5)에 닿아야 켜짐.
        /// 그 뒤 정거장 행사 (모듈 가동형 · 문화 센터 계통 가동)는 연구 화면 거주환경 연계 가지에서 보통 연구로 시작.
        /// </summary>
        [MenuItem(DevLandmark)]
        private static void MarkLandmark()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0, found = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || !LandmarkEventUi.IsRideGiver(l))
                    continue;
                found++;
                if (sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            UnityEngine.Debug.Log(found == 0 ? "[ResearchScreen] 개발: 이 판에 명소 등록 연구가 없음 (tycoon = 메뉴 Setup Linked를 돌려 연계 목록에 넣을 것)"
                : marked > 0 ? "[ResearchScreen] 개발: 명소 등록 해 봄 기록을 채움 (켜지려면 거주환경이 그 줄 레벨에 닿아야 할 수 있음 — 연구 화면 거주환경 연계 가지)"
                : "[ResearchScreen] 개발: 명소 등록은 이미 켜졌거나 기록이 다 있음");
        }

        /// <summary>
        /// ⑩-8 확인용: 정거장에 있는 탈것 모듈 (관람차 · 회전목마 · 후룸 · 은하철도) 종류마다 "타 봄" 기록 (내부에서 앉는 것과 같은 길 — LandmarkEventSystem.MarkRide) +
        /// 지금 명소 등록 승객 (다음 이민선 승객 수 · 마우스 설명 "(명소 +N)")을 콘솔에.
        /// </summary>
        [MenuItem(DevRides)]
        private static void MarkRides()
        {
            var sim = PlaySim();
            var events = sim != null ? sim.LandmarkEvents : null;
            if (events == null)
                return;
            var done = new System.Collections.Generic.HashSet<SpaceStation.Data.ModuleData>();
            foreach (var m in sim.Grid.Modules)
                if (m.Data != null && System.Array.IndexOf(RideModules, m.Data.name) >= 0 && done.Add(m.Data))
                    events.MarkRide(m.Data);
            UnityEngine.Debug.Log(!events.RecordsRides ? "[StationEvent] 개발: 이 판에 명소 등록 (탈것 승객) 연구가 없어 기록하지 않음"
                : $"[StationEvent] 개발: 탈것 {done.Count}종 타 봄 기록 · 가동 중인 탄 탈것 {events.RiddenKindsRunning()}종 · 승객 +{events.RidePassengers} (다음 이민선 {sim.Immigration.NextPassengers}명)");
        }

        /// <summary>
        /// ⑩-8 확인용: 정거장 행사 다시 열기까지를 0으로 + 지금 형편 (명소 등록 · 행사 중 · 예보 · 축제 정책 · 정거장의 명소마다 열 수 있는지)을 콘솔에.
        /// 명소 (드론 정비창 · 요새 포대)를 고르면 정보 창 수리 줄 아래 [정거장 행사 열기].
        /// </summary>
        [MenuItem(DevEventReady)]
        private static void EventReady()
        {
            var sim = PlaySim();
            if (sim == null)
                return;
            var events = sim.LandmarkEvents;
            if (events == null)
            {
                UnityEngine.Debug.Log("[StationEvent] 개발: 이 판에 정거장 행사 없음 (연구 확장 설정 없음)");
                return;
            }
            float left = events.CooldownLeft;
            events.DevClearCooldown();
            var sb = new System.Text.StringBuilder();
            sb.Append($"[StationEvent] 개발: 정거장 행사 연구 {(events.Unlocked ? "켜짐" : events.Learned ? "마침 · 효과 꺼짐 (문화 센터 계통 가동 아님)" : "전 (단추 없음)")} · 명소 등록 승객 +{events.RidePassengers} · 다시 열기까지 {left:0.#}초 → 0 (지금 열면 {events.CooldownSeconds:0.#}초")
              .Append(events.FestivalActive ? " · 축제 정책 시행 중)" : ")");
            sb.Append(events.Active ? $" · 행사 중 {events.Venue.Data.DisplayName} 남은 {events.TimeLeft:0.#}초 · 상한 +{events.CapBonus:0}" : " · 행사 없음");
            string threat = SpaceStation.Simulation.LandmarkEventSystem.ThreatName(sim);
            sb.Append(threat != null ? $" · 예보 {threat}" : " · 예보 없음");
            sb.Append($" · 명소 종류 {LandmarkEventUi.VenueNames(events.Config)}");
            int venues = 0;
            foreach (var m in sim.Grid.Modules)
            {
                if (!events.IsVenue(m))
                    continue;
                venues++;
                if (venues <= 8)
                    sb.Append("\n  ").Append(m.Data.DisplayName).Append(' ').Append(m.Origin).Append(": ").Append(events.Check(m))
                      .Append(" · ").Append(LandmarkEventUi.ButtonText(sim, m).Replace("\n", " / "));
            }
            sb.Append($"\n  정거장의 명소 {venues}곳");
            UnityEngine.Debug.Log(sb.ToString());
        }

        [MenuItem(DevLandmark, true)]
        [MenuItem(DevRides, true)]
        [MenuItem(DevEventReady, true)]
        private static bool ValidateStationEvent() => PlaySim() != null;

        // ---------------- ⑪-1 전문가 조합 · 항로 개설 (2026-12-01) ----------------

        private const string DevGuild = "SpaceStation/Research/Dev - Specialist Guild: Mark Promotions (Log)";
        private const string DevRoute = "SpaceStation/Research/Dev - Trade Route: Log";

        /// <summary>
        /// ⑪-1 확인용: 효과가 전문가 조합 (<see cref="SpaceStation.Data.ResearchStat.SpecialistAdjacentShare"/>)인 해 봄형 연계 연구의 기록 (직함 승진 횟수)을 채움
        /// (위 메뉴와 같은 길 — 기록만 넣고 연구 확장이 듣고 켬, 해 봄 대기 판 = 거주환경이 도시 줄 Lv.5에 닿아야 켜짐) + 지금 형편 (전문가 일터 · 직업마다 몫 받는 모듈 · 값 · 일터 자리)을 콘솔에.
        /// </summary>
        [MenuItem(DevGuild)]
        private static void MarkGuild()
        {
            var sim = PlaySim();
            if (sim == null || sim.Experience == null || sim.ResearchExpansion == null)
                return;
            int marked = 0, found = 0;
            foreach (var l in sim.ResearchExpansion.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || !SpecialistGuildUi.IsGiver(l))
                    continue;
                found++;
                if (sim.ResearchExpansion.IsDone(l))
                    continue;
                foreach (var key in l.ExperienceKeyList)
                {
                    int missing = l.ExperienceCount - sim.Experience.Count(key);
                    if (missing <= 0)
                        continue;
                    sim.Experience.Mark(key, missing);
                    marked++;
                }
            }
            var guild = sim.Specialists;
            var sb = new System.Text.StringBuilder();
            sb.Append(found == 0 ? "[ResearchScreen] 개발: 이 판에 전문가 조합 연구가 없음 (tycoon = 메뉴 Setup Linked를 돌려 연계 목록에 넣을 것)"
                : marked > 0 ? "[ResearchScreen] 개발: 전문가 조합 체험 기록 (직함 승진)을 채움 (켜지려면 거주환경이 그 줄 레벨에 닿아야 할 수 있음)"
                : "[ResearchScreen] 개발: 전문가 조합은 이미 켜졌거나 기록이 다 있음");
            sb.Append($"\n  비율 {guild.Share * 100f:0.#}% (다음 인구 틱에 다시 셈) · 전문가 일터 {guild.Workplaces}곳");
            foreach (var job in SpaceStation.Simulation.SpecialistGuild.Jobs)
            {
                sb.Append($"\n  {SpecialistGuildUi.JobName(sim, job)}: 정거장 효과 {guild.AbilityOf(job) * 100f:0.#}% · 몫 받는 모듈 {guild.CountModules(job)}곳 · {SpecialistGuildUi.EffectText(job, guild.Share * guild.AbilityOf(job))} · 일터");
                int shown = 0;
                foreach (var m in sim.Grid.Modules)
                    if (guild.IsWorkplace(m, job) && shown++ < 6)
                        sb.Append(' ').Append(m.Data.DisplayName).Append(m.Origin);
                if (shown == 0)
                    sb.Append(" 없음 (맞는 가동 중 모듈 없음 · 직함 있는 주민 없음)");
            }
            int ranked = 0;
            if (sim.Residents != null)
                foreach (var r in sim.Residents.Residents)
                    if (r != null && r.Rank >= 0)
                        ranked++;
            sb.Append($"\n  직함 있는 주민 {ranked}명 · 승진 기록 {sim.Experience.Count(SpaceStation.Simulation.ExperienceKeys.Promotion)}회");
            UnityEngine.Debug.Log(sb.ToString());
        }

        /// <summary>⑪-1 확인용: 항로 개설 형편 (연구 상태 · 통신 중계소 가동 수 / 필요 수 · 화물선 간격 배율 · 터미널마다 지금 간격)을 콘솔에.</summary>
        [MenuItem(DevRoute)]
        private static void LogRoute()
        {
            var sim = PlaySim();
            if (sim == null || sim.ResearchExpansion == null)
                return;
            var ex = sim.ResearchExpansion;
            var sb = new System.Text.StringBuilder("[ResearchScreen] 개발: 항로 개설");
            bool found = false;
            foreach (var l in ex.Linked)
            {
                if (l == null || !CargoRouteUi.IsGiver(l))
                    continue;
                found = true;
                sb.Append($" · {l.DisplayName} {ex.StateOf(l)} · {ResearchActions.ModuleName(l)} 가동 {ex.RunningModuleCount(l)}/{l.ModuleCount}");
            }
            if (!found)
                sb.Append(" 연구가 이 판에 없음 (tycoon = 메뉴 Setup Linked를 돌려 연계 목록에 넣을 것)");
            sb.Append($" · 화물선 간격 배율 {sim.Cargo.IntervalScale:0.###}");
            int terminals = 0;
            foreach (var m in sim.Grid.Modules)
            {
                if (m.Data == null || !m.Data.IsCargoTerminal)
                    continue;
                terminals++;
                if (terminals <= 8)
                    sb.Append($"\n  {m.Data.DisplayName} {m.Origin}: 간격 {sim.Cargo.IntervalOf(m):0.#}초 (데이터 {m.Data.CargoInterval:0.#}초) · 진행 {sim.Cargo.GetProgress(m) * 100f:0}%");
            }
            sb.Append($"\n  화물 터미널 {terminals}곳");
            UnityEngine.Debug.Log(sb.ToString());
        }

        [MenuItem(DevGuild, true)]
        [MenuItem(DevRoute, true)]
        private static bool ValidateRemainder() => PlaySim() != null;
    }
}
