using System;
using System.IO;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor.Balance
{
    /// <summary>
    /// X1 ⑥ 열 추적 (백그라운드, 2026-12-04): 늦은 세이브에서 한 판을 외부 위협 측정과 같은 설정으로 돌리며
    /// 구간마다 (기본 5분) 파손 · 과열 파손 · 꺼진 모듈 · 핵융합로 · 방열판 · 과열 모듈 수를, 핵융합로 · 방열판을 지을 때마다 봇의 전력 계산을 적음.
    /// 기록만 함 (봇 · 게임 결과는 같은 시드의 측정과 같음). 결과 = BalanceReports/{시각}_heat/trace.csv · builds.csv.
    /// </summary>
    public sealed class BalanceHeatTrace
    {
        private const double BudgetSeconds = 0.05;

        public static BalanceHeatTrace Current { get; private set; }

        private readonly BalanceRun _run;
        private readonly float _interval;
        private readonly float _duration;
        private readonly bool _prevManageHeat, _prevConnected;
        private readonly StringBuilder _trace = new StringBuilder();
        private readonly StringBuilder _builds = new StringBuilder();
        private float _nextAt;
        private int _damaged, _damagedHot, _damagedRaid, _fusionBuilt, _radiatorBuilt;
        private float _raidSeconds;

        public string Folder { get; }
        public bool Running { get; private set; }
        public float Elapsed => _run.Elapsed;
        public string Last { get; private set; } = "";
        /// <summary>진단용 (돌고 있는 판 — 읽기만).</summary>
        public BalanceRun Run => _run;

        /// <summary>
        /// 한 판 추적 시작. manageHeat = 봇 열 관리 스위치, placeConnectedOnly = 이어진 곳에만 짓기 (없으면 manageHeat와 같게).
        /// 끝나면 두 스위치를 원래 값으로.
        /// </summary>
        public static BalanceHeatTrace Start(string slot = "slot3", float minutes = 60f, int seed = 2, bool manageHeat = false, float interval = 300f, bool? placeConnectedOnly = null)
        {
            if (Current != null && Current.Running)
                throw new InvalidOperationException("열 추적이 이미 진행 중입니다");
            if (BalanceJob.Current != null && BalanceJob.Current.Running)
                throw new InvalidOperationException("측정이 진행 중입니다: " + BalanceJob.Current.Label);
            var s = BalanceSimulatorWindow.RaidSettingsFromSave(slot, minutes, 1, seed);
            var t = new BalanceHeatTrace(s, minutes, manageHeat, placeConnectedOnly ?? manageHeat, interval);
            Current = t;
            EditorApplication.update += t.Update;
            Debug.Log($"[HeatTrace] 시작: {slot} 시드 {seed} · {minutes:0}분 · 열 관리 {(BalanceBot.ManageHeat ? "켬" : "끔")} · 이어진 곳에만 {(BalanceBot.PlaceConnectedOnly ? "켬" : "끔")} → {t.Folder}");
            return t;
        }

        private BalanceHeatTrace(BalanceRunSettings s, float minutes, bool manageHeat, bool placeConnectedOnly, float interval)
        {
            _prevManageHeat = BalanceBot.ManageHeat;
            _prevConnected = BalanceBot.PlaceConnectedOnly;
            BalanceBot.ManageHeat = manageHeat; // 봇을 만들기 전에 (봇은 결정마다 읽음)
            BalanceBot.PlaceConnectedOnly = placeConnectedOnly;
            BalanceMilestones.Clear();
            _interval = interval;
            _duration = minutes * 60f;
            _run = BalanceReport.CreateRun(s, 0, new StringBuilder());
            string plain = BalanceReportWriter.NewFolder();
            Folder = plain + "_heat";
            Directory.Move(plain, Folder);
            _nextAt = _interval;
            var sim = _run.Simulation;
            sim.Damage.Damaged += info =>
            {
                _damaged++;
                if (sim.Heat != null && sim.Heat.Active && sim.Heat.IsOverheated(info.Module))
                    _damagedHot++;
                if (sim.RaidFleet != null && sim.RaidFleet.Active)
                    _damagedRaid++;
            };
            sim.Grid.ModulePlaced += OnPlaced;
            _trace.AppendLine("min,damaged,damaged_hot,damaged_in_raid,raid_s,modules,inactive,fusion,fusion_inactive,fusion_built,fusion_damaged,radiator,radiator_working,radiator_built,heat_sources,overheated,danger,max_heat,metal,metal_cap,night_deficit,spare_day,last_need");
            _builds.AppendLine("sec,module,x,y,z,active,last_need,plan,night_deficit,spare_day,solar,other,demand,metal,metal_cap,heat_at_cells");
            Running = true;
        }

        private void OnPlaced(ModuleInstance m)
        {
            var bot = _run.Bot;
            if (m.Data == null || bot == null)
                return;
            bool fusion = m.Data == bot.FusionData;
            bool radiator = m.Data == bot.RadiatorData;
            if (radiator)
                _radiatorBuilt++;
            if (!fusion && !radiator)
                return;
            if (fusion)
                _fusionBuilt++;
            var sim = _run.Simulation;
            float heatAt = sim.Heat != null ? sim.Heat.PreviewHeatAt(m.Cells, m) : 0f;
            // 연결은 시뮬레이션의 놓임 처리가 먼저 다시 계산함 (구독 순서) → 지금 켜졌는지
            _builds.AppendLine(string.Join(",", Mathf.RoundToInt(_run.Elapsed), m.Data.name, m.Origin.x, m.Origin.y, m.Origin.z,
                sim.Connectivity.IsActive(m) ? 1 : 0, bot.LastNeed, bot.PlanRecipe,
                F(bot.NightDeficit), F(bot.SpareDayPower), F(bot.ModelSolar), F(bot.ModelOther), F(bot.ModelDemand),
                F(sim.Resources.GetStock(ResourceType.Metal)), F(sim.Resources.GetCapacity(ResourceType.Metal)), F(heatAt)));
        }

        private static string F(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private void Update()
        {
            if (!Running)
                return;
            double until = EditorApplication.timeSinceStartup + BudgetSeconds;
            try
            {
                while (EditorApplication.timeSinceStartup < until)
                {
                    if (_run.Done || _run.Elapsed >= _duration - 1e-3f)
                    {
                        Finish();
                        return;
                    }
                    _run.Step(1);
                    var sim = _run.Simulation;
                    if (sim.RaidFleet != null && sim.RaidFleet.Active)
                        _raidSeconds += 1f;
                    if (_run.Elapsed >= _nextAt - 1e-3f)
                    {
                        Sample();
                        _nextAt += _interval;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish();
            }
        }

        private void Sample()
        {
            var sim = _run.Simulation;
            var bot = _run.Bot;
            var heat = sim.Heat;
            int inactive = 0, fusionInactive = 0, fusion = 0, fusionDamaged = 0, radiator = 0, radWorking = 0, sources = 0, over = 0, danger = 0;
            float maxHeat = 0f;
            foreach (var m in sim.Grid.Modules)
            {
                if (m.Data == null)
                    continue;
                bool off = !sim.Connectivity.IsActive(m);
                if (off)
                    inactive++;
                if (m.Data == bot.FusionData)
                {
                    fusion++;
                    if (off)
                        fusionInactive++;
                    if (sim.Damage.IsDamaged(m))
                        fusionDamaged++;
                }
                if (m.Data.HeatRemoval > 0f)
                {
                    radiator++;
                    if (heat != null && heat.RadiatorWorking(m))
                        radWorking++;
                }
                if (m.Data.HeatOutput > 0f)
                    sources++;
                if (heat != null && heat.Active)
                {
                    if (heat.IsOverheated(m))
                        over++;
                    if (heat.IsDanger(m))
                        danger++;
                    maxHeat = Mathf.Max(maxHeat, heat.HeatOf(m));
                }
            }
            var r = sim.Resources;
            string line = string.Join(",", F(_run.Elapsed / 60f), _damaged, _damagedHot, _damagedRaid, F(_raidSeconds), sim.Grid.ModuleCount, inactive,
                fusion, fusionInactive, _fusionBuilt, fusionDamaged, radiator, radWorking, _radiatorBuilt, sources, over, danger, F(maxHeat),
                F(r.GetStock(ResourceType.Metal)), F(r.GetCapacity(ResourceType.Metal)), F(bot.NightDeficit), F(bot.SpareDayPower), bot.LastNeed);
            _trace.AppendLine(line);
            Last = line;
            _damaged = _damagedHot = _damagedRaid = _fusionBuilt = _radiatorBuilt = 0;
            _raidSeconds = 0f;
            Write();
        }

        private void Write()
        {
            var utf8 = new UTF8Encoding(true);
            File.WriteAllText(Path.Combine(Folder, "trace.csv"), _trace.ToString(), utf8);
            File.WriteAllText(Path.Combine(Folder, "builds.csv"), _builds.ToString(), utf8);
        }

        public void Cancel() => Finish();

        private void Finish()
        {
            if (!Running)
                return;
            Running = false;
            EditorApplication.update -= Update;
            BalanceBot.ManageHeat = _prevManageHeat;
            BalanceBot.PlaceConnectedOnly = _prevConnected;
            Write();
            Debug.Log($"[HeatTrace] 끝: {Folder}");
        }
    }
}
