using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 타이쿤판(엔드리스) 광맥 — CONNECT_1121 1번 (사용자 결정 2026-11-21 · 11-27, BALANCE 50번). 공통 탐사 틀(<see cref="ExplorationSystem"/>)의 신호를 정하는 쪽.
    /// - 중형(<see cref="OreVeinConfig.StartGrade"/>)부터 제자리 채굴 도킹은 캔 양이 쌓일수록 생산이 줄어 바닥값(40%)에서 멈춤 — 도킹마다 따로,
    ///   같은 자리 재건축 · 이동은 이어받고, 새로 지은 도킹은 지금 제자리 도킹들의 평균 고갈에서 시작 (철거 · 새로 짓기로 되살리지 못하게, 사용자 결정 2026-11-27).
    /// - 광맥 칸에 면이 맞닿은 도킹은 원래의 2배를 캐고 그만큼 광맥 매장량이 줄어듦. 다 캐면 붙어 있던 도킹은 바닥값.
    ///   연구 화면 ⑥ 원거리 채굴 (다리 건설 × 생산): 광맥에서 곧은 방향으로 1칸 (2차 2칸) 떨어져도 닿음, 대각은 안 닿음 (<see cref="Within"/>, 사용자 결정 2026-11-30)
    ///   — 라벨 · 범위 선 (십자) · 알림 글도 같은 값.
    /// - 신호: 중형부터 등급이 오를 때 + 광맥 하나를 다 캔 뒤 <see cref="OreVeinConfig.RespawnDelay"/>초. 위치는 바로 보임(<see cref="ExplorationSystem.AutoReveal"/>),
    ///   남은 매장량 숫자는 감지 모듈(센서 어레이)이 가동 중일 때만.
    /// 생산 배율은 공통 고리 <see cref="StationSimulation.ModuleProductionScale"/>로 건다 (자원 틱 · 모듈 효율).
    /// </summary>
    public sealed class OreVeinSystem : StationSystem, IExploreSignals
    {
        public const string SystemKey = "oreveins";

        private static readonly Vector3Int[] SixDirections =
        {
            Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), Vector3Int.up, Vector3Int.down,
        };

        private const float RebuildWindow = 10f; // 지운 도킹 자리를 이 시간(초) 안에 다시 쓰면 고갈을 이어받음 (재건축 = 지우고 같은 칸에 새로)

        private readonly OreVeinConfig _config;
        private readonly Func<float> _random01;
        private readonly List<SiteKind> _kinds = new List<SiteKind>();
        private readonly Dictionary<ModuleInstance, float> _mined = new Dictionary<ModuleInstance, float>();
        private readonly Dictionary<ModuleInstance, ExploreSite> _onVein = new Dictionary<ModuleInstance, ExploreSite>();
        private readonly Dictionary<Vector3Int, (float mined, float time)> _removed = new Dictionary<Vector3Int, (float, float)>();
        private readonly List<ModuleInstance> _docks = new List<ModuleInstance>();
        private ExplorationSystem _explore;
        private int _round;
        private int _roundGrade = -1;
        private int _signalGrade = -1;
        private float _respawn = -1f;
        private float _veinCheck;
        private float _baseMetal;

        /// <summary>새 광맥 신호가 잡힘 (묶음 번호).</summary>
        public event Action<int> SignalsFound;
        /// <summary>광맥 하나를 다 캠.</summary>
        public event Action<ExploreSite> VeinExhausted;

        private OreVeinSystem(OreVeinConfig config, Func<float> random01)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
        }

        /// <summary>시뮬레이션에 붙임 — 탐사 틀이 없으면 만들고, 신호 · 닿음 · 효과 문구 · 생산 배율을 이쪽으로.</summary>
        public static OreVeinSystem AttachTo(StationSimulation sim, OreVeinConfig config, Func<float> random01)
        {
            if (config == null || config.Exploration == null || config.Dock == null)
                return null;
            var explore = sim.GetSystem<ExplorationSystem>() ?? sim.AddSystem(new ExplorationSystem(config.Exploration, random01), TickStepNames.Progression);
            var system = sim.AddSystem(new OreVeinSystem(config, random01), TickStepNames.Progression);
            system._explore = explore;
            explore.Signals = system;
            explore.AutoReveal = true;
            explore.ReachRule = system.Touches;
            explore.ReachRadiusRule = () => 1 + system.Reach; // 연구 화면 ⑥ 범위 선 = 맞닿음 1칸 + 원거리 채굴
            explore.ReachCross = true; // 범위 선 = 십자 (곧은 방향만 닿음 — Within)
            explore.EffectText = system.Describe;
            explore.NameText = _ => "광맥";
            var info = sim.ModuleInfoText; // 연구 화면 ⑦: 앞서 붙은 줄 (성장 위협의 외곽 설계 한 줄)을 덮지 않고 이어 붙임 — 공급 사슬 · 상징 모듈과 같은 방식
            sim.ModuleInfoText = m =>
            {
                string a = info?.Invoke(m), b = system.DockInfo(m);
                return string.IsNullOrEmpty(a) ? b : string.IsNullOrEmpty(b) ? a : a + "\n" + b;
            };
            sim.ModuleProductionScale = system.Scale;
            return system;
        }

        public override string Key => SystemKey;
        public OreVeinConfig Config => _config;
        /// <summary>다 캔 광맥 수 (측정 · 화면).</summary>
        public int ExhaustedCount { get; private set; }
        public ExplorationSystem Exploration => _explore;

        /// <summary>고갈 · 광맥이 켜져 있음 (중형에 한 번이라도 오름).</summary>
        public bool Active => Sim != null && Sim.Progression.HighestGradeIndex >= _config.StartGrade;

        /// <summary>남은 매장량을 숫자로 볼 수 있음 (감지 모듈 가동 중 — 없으면 늘).</summary>
        public bool SensorActive
        {
            get
            {
                if (_config.Sensor == null)
                    return true;
                foreach (var m in Sim.Grid.Modules)
                    if (m.Data == _config.Sensor && Sim.IsRunning(m))
                        return true;
                return false;
            }
        }

        protected override void OnAttached()
        {
            _baseMetal = 0f;
            foreach (var a in _config.Dock.Production)
                if (a.Type == ResourceType.Metal)
                    _baseMetal += a.Amount;
            foreach (var m in Sim.Grid.Modules)
                if (m.Data == _config.Dock)
                    _docks.Add(m);
        }

        // ---------------- IExploreSignals ----------------

        public int Round => _round;
        public IReadOnlyList<SiteKind> Kinds => _kinds;
        public int DistanceMin => _config.DistanceMinFor(Math.Max(_config.StartGrade, _signalGrade));
        public int DistanceMax => _config.DistanceMaxFor(Math.Max(_config.StartGrade, _signalGrade));
        public IReadOnlyList<Vector3Int> Directions => SixDirections;
        public string RoundName(int round) => $"광맥 신호 {round}";

        // ---------------- 도킹 ----------------

        /// <summary>도킹의 생산 배율 (공통 고리). 도킹이 아니거나 아직 중형 전이면 1.</summary>
        public float Scale(ModuleInstance module)
        {
            if (module == null || module.Data != _config.Dock || !Active)
                return 1f;
            if (_onVein.TryGetValue(module, out var site) && site.Reserve > 0f)
                return _config.VeinMultiplier;
            return InPlaceScale(module);
        }

        /// <summary>제자리 생산 비율 (1 = 처음, <see cref="OreVeinConfig.Floor"/> = 바닥).</summary>
        public float InPlaceScale(ModuleInstance module)
        {
            float mined = _mined.TryGetValue(module, out var v) ? v : AverageMined();
            float t = Mathf.Clamp01(mined / _config.DepletionAmount);
            return Mathf.Max(_config.Floor, 1f - (1f - _config.Floor) * t);
        }

        /// <summary>이 도킹이 캐고 있는 광맥 (없으면 null).</summary>
        public ExploreSite VeinOf(ModuleInstance module) =>
            module != null && _onVein.TryGetValue(module, out var site) && site.Reserve > 0f ? site : null;

        /// <summary>
        /// 연구 화면 ⑥ 원거리 채굴 (다리): 광맥에서 곧은 방향으로 이 칸 수만큼 떨어져도 닿음 (<see cref="ResearchEffects.OreVeinReach"/>, 0 = 면으로 맞닿아야 함 — 다리가 없으면 지금 그대로).
        /// </summary>
        public int Reach => Sim != null ? Sim.Effects.OreVeinReach : 0;

        /// <summary>
        /// 광맥을 다 캔 뒤 새 신호까지 (초) = 판 설정 <see cref="OreVeinConfig.RespawnDelay"/>, 연구 화면 ⑧ 탐광 (연계, 해 봄형)이 켜지면 그 값 (늘리지는 않음 —
        /// <see cref="ResearchEffects.VeinRespawnDelay"/>). 탐광이 없으면 판 설정값 그대로.
        /// </summary>
        public float RespawnDelay => Sim != null ? Sim.Effects.VeinRespawnDelay(_config.RespawnDelay) : _config.RespawnDelay;

        /// <summary>다음 신호까지 남은 초 (기다리는 중이 아니면 -1, 화면 · 시험).</summary>
        public float RespawnRemaining => _respawn;

        /// <summary>도킹 정보 한 줄 (선택 창 등). 도킹이 아니면 null.</summary>
        public string DockInfo(ModuleInstance module)
        {
            if (module == null || module.Data != _config.Dock)
                return null;
            // 정보 창 글 상자 너비가 고정 (줄바꿈 없음) → 한 줄 24자 안쪽으로 두 줄
            if (!Active)
                return $"제자리 채굴 · 중형부터 생산이 줄어듦\n캔 양이 쌓일수록 · 바닥 {_config.Floor * 100f:0}%";
            var vein = VeinOf(module);
            if (vein != null)
                return SensorActive
                    ? $"광맥 채굴 · 생산 {_config.VeinMultiplier * 100f:0}%\n남은 매장량 {vein.Reserve:N0}"
                    : $"광맥 채굴 · 생산 {_config.VeinMultiplier * 100f:0}%\n매장량은 센서 어레이가 있어야 보임";
            int reach = Reach;
            return reach <= 0
                ? $"제자리 채굴 · 생산 {InPlaceScale(module) * 100f:0}% (바닥 {_config.Floor * 100f:0}%)\n광맥에 맞닿게 옮기면 {_config.VeinMultiplier * 100f:0}%"
                : $"제자리 채굴 · 생산 {InPlaceScale(module) * 100f:0}% (바닥 {_config.Floor * 100f:0}%)\n광맥과 일직선 {reach}칸 떨어져도 {_config.VeinMultiplier * 100f:0}%"; // 곧은 방향만 (대각 X)
        }

        /// <summary>측정용: 지금 광맥을 캐는 도킹 수 · 제자리 도킹 생산 비율 평균 (제자리 도킹이 없으면 1).</summary>
        public void DockSummary(out int onVein, out float inPlaceAverage)
        {
            onVein = 0;
            float sum = 0f;
            int n = 0;
            foreach (var m in _docks)
            {
                if (VeinOf(m) != null)
                    onVein++;
                else
                {
                    sum += InPlaceScale(m);
                    n++;
                }
            }
            inPlaceAverage = n > 0 ? sum / n : 1f;
        }

        /// <summary>광맥 칸에 닿은 가동 중 도킹이 있는지 (탐사 틀의 닿음 판정 — 면으로 맞닿음, 원거리 채굴을 마치면 곧은 방향으로 그 칸 수만큼 떨어져도).</summary>
        public bool Touches(ExploreSite site)
        {
            int reach = Reach;
            foreach (var m in _docks)
                if (Sim.IsRunning(m) && Within(m, site.Cell, reach))
                    return true;
            return false;
        }

        /// <summary>
        /// 도킹이 광맥 칸에 닿는지: 곧은 방향으로만 (사용자 결정 2026-11-30) — 도킹 칸이 광맥 칸에서 한 축으로만 떨어져 있고
        /// ((dx, 0, 0) · (0, dy, 0) · (0, 0, dz)) 그 칸 수 |d| ≤ 1 + reach. 대각 칸은 닿지 않음.
        /// reach 0 = |d| 1 = 면으로 맞닿음 (다리 없음 — 지금 규칙 그대로, 같은 칸은 아님), reach &gt; 0 (원거리 채굴) = 사이에 빈칸이 reach개까지 (연구 화면 ⑥).
        /// </summary>
        public static bool Within(ModuleInstance m, Vector3Int cell, int reach)
        {
            int limit = 1 + Math.Max(0, reach);
            foreach (var c in m.Cells)
            {
                var d = c - cell;
                int ax = Math.Abs(d.x), ay = Math.Abs(d.y), az = Math.Abs(d.z);
                int axes = (ax > 0 ? 1 : 0) + (ay > 0 ? 1 : 0) + (az > 0 ? 1 : 0);
                if (axes == 1 && ax + ay + az <= limit) // 한 축으로만 (곧은 방향) · 같은 칸 (axes 0) · 대각 (axes 2 이상)은 아님
                    return true;
            }
            return false;
        }

        /// <summary>탐사 틀의 효과 문구 (닿을 때 알림 · 탐사 창 · 광맥 라벨).</summary>
        public string Describe(ExploreSite site)
        {
            if (site.Reserve == 0f)
                return "다 캠";
            string reserve = SensorActive && site.Reserve > 0f ? $" · 매장량 {site.Reserve:N0}" : "";
            int reach = Reach;
            return reach <= 0
                ? $"맞닿은 채굴 도킹 생산 {_config.VeinMultiplier * 100f:0}%{reserve}"
                : $"채굴 도킹 생산 {_config.VeinMultiplier * 100f:0}% (일직선 {reach}칸 떨어져도){reserve}"; // 원거리 채굴: 광맥에서 곧은 방향으로 그 칸 수만큼 떨어져도 닿음 (대각 X)
        }

        private float AverageMined()
        {
            float sum = 0f;
            int n = 0;
            foreach (var kv in _mined)
            {
                if (_onVein.ContainsKey(kv.Key))
                    continue;
                sum += kv.Value;
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }

        // ---------------- 진행 ----------------

        public override void Tick(float dt)
        {
            if (Sim.Session.IsGameOver)
                return;
            UpdateRound(dt);
            AssignReserves();
            if (!Active || dt <= 0f)
                return;
            _veinCheck -= dt;
            if (_veinCheck <= 0f)
            {
                _veinCheck = 1f;
                RefreshVeins();
            }
            foreach (var m in _docks)
            {
                if (!Sim.IsRunning(m))
                    continue;
                EnsureTracked(m);
                float produced = _baseMetal * Sim.GetModuleEfficiency(m) * dt; // 효율에 이 시스템의 배율도 들어 있음
                if (produced <= 0f)
                    continue;
                if (_onVein.TryGetValue(m, out var site) && site.Reserve > 0f)
                {
                    site.Reserve -= produced;
                    if (site.Reserve <= 0f)
                        Exhaust(site);
                }
                else
                {
                    _mined[m] = Math.Min(_config.DepletionAmount, _mined[m] + produced);
                }
            }
        }

        private void UpdateRound(float dt)
        {
            int grade = Sim.Progression.HighestGradeIndex;
            if (grade >= _config.StartGrade && grade > _roundGrade)
            {
                _roundGrade = grade;
                NewRound(grade);
            }
            if (_respawn >= 0f && dt > 0f)
            {
                float delay = RespawnDelay;
                if (delay < _config.RespawnDelay)
                    _respawn = Math.Min(_respawn, delay); // 연구 화면 ⑧ 탐광: 기다리는 중에 켜져도 (불러온 판 포함) 남은 시간이 새 값을 넘지 않게 — 없으면 그대로
                _respawn -= dt;
                if (_respawn < 0f)
                {
                    _respawn = -1f;
                    NewRound(Math.Max(_config.StartGrade, Sim.Progression.GradeIndex));
                }
            }
        }

        private void NewRound(int grade)
        {
            _round++;
            _signalGrade = grade;
            _kinds.Clear();
            int span = _config.VeinsMax - _config.VeinsMin + 1;
            int count = _config.VeinsMin + Math.Min(span - 1, (int)(_random01() * span));
            for (int i = 0; i < count; i++)
                _kinds.Add(SiteKind.Asteroid);
        }

        /// <summary>탐사 틀이 막 만든 광맥에 매장량을 정하고 알림.</summary>
        private void AssignReserves()
        {
            if (_explore == null)
                return;
            int found = 0;
            var dirs = new List<string>();
            foreach (var site in _explore.Sites)
            {
                if (site.Kind != SiteKind.Asteroid || site.Reserve >= 0f)
                    continue;
                site.Reserve = _config.ReserveFor(Math.Max(_config.StartGrade, _signalGrade));
                found++;
                dirs.Add(MeteorShowerSystem.DirectionName(site.Direction));
            }
            if (found == 0)
                return;
            string where = Reach <= 0 ? "광맥에 맞닿게" : $"광맥과 일직선으로 {Reach}칸 떨어진 곳까지"; // 연구 화면 ⑥ 원거리 채굴 (곧은 방향만)
            Sim.Report($"새 광맥 신호 {found}개 · {string.Join(" · ", dirs)} · 채굴 도킹을 {where} 지으면 {_config.VeinMultiplier * 100f:0}% 생산", true);
            SignalsFound?.Invoke(_round);
            _veinCheck = 0f;
        }

        private void RefreshVeins()
        {
            _onVein.Clear();
            int reach = Reach; // 연구 화면 ⑥ 원거리 채굴 (0 = 맞닿음만)
            foreach (var site in _explore.Sites)
            {
                if (site.Kind != SiteKind.Asteroid || site.Reserve <= 0f)
                    continue;
                foreach (var m in _docks)
                    if (!_onVein.ContainsKey(m) && Sim.IsRunning(m) && Within(m, site.Cell, reach))
                        _onVein[m] = site;
            }
        }

        private void Exhaust(ExploreSite site)
        {
            site.Reserve = 0f;
            ExhaustedCount++;
            int docks = 0;
            foreach (var m in _docks)
            {
                if (_onVein.TryGetValue(m, out var s) && s == site)
                {
                    _mined[m] = _config.DepletionAmount; // 다 캔 광맥에 붙어 있던 도킹 = 바닥값
                    _onVein.Remove(m);
                    docks++;
                }
            }
            float delay = RespawnDelay; // 연구 화면 ⑧ 탐광 (없으면 판 설정값)
            if (_respawn < 0f)
                _respawn = delay;
            Sim.Report($"{MeteorShowerSystem.DirectionName(site.Direction)} 광맥을 다 캤습니다 · 붙어 있던 도킹 {docks}개가 바닥 생산 ({_config.Floor * 100f:0}%) · 새 신호는 {Minutes(delay)}분 뒤{ProspectingNote(delay)}", false);
            VeinExhausted?.Invoke(site);
            Sim.Experience.Mark(ExperienceKeys.VeinExhausted); // 연구 화면 ⑧ 해 봄 기록 (탐광 — 알림 순서: 다 캔 알림 다음에 "해 봄: 탐광 켜짐")
            // ⑧ 이 기록으로 탐광이 방금 켜졌으면 (첫 광맥) 기다리던 시간도 바로 새 값으로 줄이고 한 줄 더 알림 (위 알림은 켜지기 전 값)
            float now = RespawnDelay;
            if (_respawn > now)
            {
                _respawn = now;
                Sim.Report($"탐광: 새 광맥 신호가 {Minutes(now)}분 뒤로 당겨졌습니다", true);
            }
        }

        private static string Minutes(float seconds) => (seconds / 60f).ToString("0.#");

        /// <summary>탐광이 켜져 판 설정보다 짧으면 " (탐광)" — 없으면 빈 글.</summary>
        private string ProspectingNote(float delay) => delay < _config.RespawnDelay - 1e-3f ? " (탐광)" : string.Empty;

        private void EnsureTracked(ModuleInstance m)
        {
            if (_mined.ContainsKey(m))
                return;
            float start;
            if (_removed.TryGetValue(m.Origin, out var old) && Sim.ElapsedSeconds - old.time <= RebuildWindow)
            {
                start = old.mined; // 같은 자리 재건축 = 이어받음
                _removed.Remove(m.Origin);
            }
            else
            {
                start = AverageMined(); // 새 도킹 = 지금 제자리 도킹들의 평균 (철거 · 새로 짓기로 되살리지 못하게)
            }
            _mined[m] = start;
        }

        public override void OnModulePlaced(ModuleInstance module)
        {
            if (module?.Data == _config.Dock && !_docks.Contains(module))
                _docks.Add(module);
            _veinCheck = 0f;
        }

        public override void OnModuleRemoved(ModuleInstance module)
        {
            if (module?.Data != _config.Dock)
                return;
            _docks.Remove(module);
            _onVein.Remove(module);
            if (_mined.TryGetValue(module, out var mined))
            {
                _removed[module.Origin] = (mined, Sim.ElapsedSeconds);
                _mined.Remove(module);
            }
            if (_removed.Count > 32) // 오래된 자리 정리
            {
                var old = new List<Vector3Int>();
                foreach (var kv in _removed)
                    if (Sim.ElapsedSeconds - kv.Value.time > RebuildWindow)
                        old.Add(kv.Key);
                foreach (var k in old)
                    _removed.Remove(k);
            }
        }

        public override void OnModuleMoved(ModuleInstance module) => _veinCheck = 0f;

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public int Round;
            public int RoundGrade = -1;
            public int SignalGrade = -1;
            public float Respawn = -1f;
            public int KindCount;
            public List<int> Docks = new List<int>();
            public List<float> Mined = new List<float>();
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            var s = new State { Round = _round, RoundGrade = _roundGrade, SignalGrade = _signalGrade, Respawn = _respawn, KindCount = _kinds.Count };
            foreach (var kv in _mined)
            {
                int i = indexOf(kv.Key);
                if (i < 0)
                    continue;
                s.Docks.Add(i);
                s.Mined.Add(kv.Value);
            }
            return JsonUtility.ToJson(s);
        }

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            _round = s.Round;
            _roundGrade = s.RoundGrade;
            _signalGrade = s.SignalGrade;
            _respawn = s.Respawn;
            _kinds.Clear();
            for (int i = 0; i < s.KindCount; i++)
                _kinds.Add(SiteKind.Asteroid);
            _mined.Clear();
            _docks.Clear();
            foreach (var m in Sim.Grid.Modules)
                if (m.Data == _config.Dock)
                    _docks.Add(m);
            for (int i = 0; i < s.Docks.Count && i < s.Mined.Count; i++)
            {
                var m = moduleAt(s.Docks[i]);
                if (m != null)
                    _mined[m] = s.Mined[i];
            }
            _veinCheck = 0f;
        }
    }
}
