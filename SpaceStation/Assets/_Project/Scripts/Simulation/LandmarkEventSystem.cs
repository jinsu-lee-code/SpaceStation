using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>정거장 행사를 지금 열 수 있는지 (판정) · 연 결과 (명령) — 연구 화면 ⑩-8.</summary>
    public enum LandmarkEventStatus
    {
        /// <summary>지금 열 수 있음 (판정 <see cref="LandmarkEventSystem.Check"/>).</summary>
        Ready,
        /// <summary>열었음 (명령 <see cref="LandmarkEventSystem.TryOpen"/>).</summary>
        Opened,
        /// <summary>정거장 행사 연구를 익히지 않았거나 이 판에 없음 (단추 없음).</summary>
        Locked,
        /// <summary>명소 모듈 (판 데이터 목록)이 아님.</summary>
        NotVenue,
        /// <summary>정거장 어딘가에서 이미 행사 중 (한 번에 하나).</summary>
        Busy,
        /// <summary>다시 열기까지 기다리는 중 (정거장 전체에 하나).</summary>
        CoolingDown,
        /// <summary>예보 (조기 경보 · 유성우 · 포격 · 습격)가 떠 있음 (R14 "예보 중에는 열 수 없다").</summary>
        Threat,
        /// <summary>그 명소가 가동 중이 아님 (끊김 · 파손 · 합성 중 · 전력 배분으로 꺼짐).</summary>
        NotRunning,
        /// <summary>행사 비용이 모자람.</summary>
        InsufficientResources,
        /// <summary>정거장 행사 연구는 마쳤지만 효과가 꺼짐 (모듈 가동형 — 문화 센터 계통이 가동 중이 아님).</summary>
        ResearchOff,
    }

    /// <summary>
    /// 연구 화면 ⑩-8 정거장 행사 (docs/DESIGN_research_screen.md 2-6 "정거장 행사 | 없음 | 명소 등록 → 정거장 행사" · 2-3 표 · CONNECT_1121 R14, 2026-11-30 — 사용자 결정 1 = B 둘로 나눔):
    /// - 명소 등록 (해 봄형 = 2단계 탑승 체험, <see cref="ResearchEffects.ImmigrantPerRide"/>): 탄 탈것 모듈 종류 (<see cref="MarkRide"/>가 남긴 기록) 가운데 지금 가동 중인 것이
    ///   정거장에 있는 종류마다 이민선 승객 + (<see cref="RidePassengers"/>, 판 데이터 최대 — <see cref="ImmigrationSystem.PassengersFor"/>가 더함 = ⑩-5 예보와 실제가 같은 함수).
    /// - 정거장 행사 (모듈 가동형 = 문화 센터 계통 가동 + 명소 등록 뒤, <see cref="ResearchEffects.StationEvents"/> — 문화 센터 계통이 가동 중일 때만 켜짐)를 마치면 명소 모듈 (판 데이터 <see cref="ResearchExpansionConfig.EventVenues"/> —
    /// 바깥 연출이 이미 있는 체험 모듈: 드론 쇼 · 불꽃놀이)을 골라 정거장 행사를 엶 (모듈 정보 창 단추):
    /// - 비용 (판 데이터, 환급 없음) → 만족도 바로 + · 행사 길이 동안 만족도 상한 + (<see cref="CapBonus"/> — StationModuleStats가 상한에 더함).
    /// - 대가: 행사 동안 그 모듈이 본래 일을 쉼 (<see cref="IsResting"/> — 가동률 · 생산 · 수리 슬롯 · 연구소 · 센서 0, 전력 · 소비 · 수용 · 저장 · 3D 모습은 그대로).
    /// - 다시 열기까지 = 연 때부터 판 데이터 초 (정거장 전체에 하나, 축제 정책 시행 중이면 배율 — R14 "축제 문화와는 대기 시간만 잇는다").
    /// - 예보 (조기 경보 · 유성우 · 포격 · 습격)가 떠 있으면 열 수 없고, 행사 중에 뜨면 바로 끝 (모듈이 일로 돌아감 · 상한 + 끝, 바로 + 만족도 · 다시 열기까지는 그대로).
    /// - 파업 경고 중에 열면 경고 시간이 늘어남 (<see cref="SocialCrisisSystem.ExtendWarning"/> — 해소는 아님).
    /// 끈 상태: 정거장 행사 연구 전 = <see cref="LandmarkEventStatus.Locked"/> (눌러도 아무것도 안 바뀜), 열지 않으면 틱 = 아무것도 안 함 · 쉬는 모듈 없음 · 상한 + 0 · 저장 칸 없음.
    /// 세이브: 행사 중 (명소 순번 · 남은 초 · 길이 · 상한 +) 또는 다시 열기까지 기다리는 중일 때만 칸 (아니면 null = 전과 같은 세이브). 옛 세이브 = 행사 없음 · 바로 열 수 있음.
    /// 공통 코드 (main): 연구 확장 설정이 있는 판에만 붙음 (<see cref="StationSimulation.LandmarkEvents"/>). 판정 · 명령만 — 단추는 모듈 정보 창 (UI SelectionActionsPanel).
    /// </summary>
    public sealed class LandmarkEventSystem : StationSystem
    {
        public const string SystemKey = "landmark-event";

        private ModuleInstance _venue;
        private float _left;
        private float _length;
        private float _cap;
        private float _cooldownLeft;

        public override string Key => SystemKey;

        /// <summary>정거장 행사 연구 효과가 켜져 열 수 있는지 (모듈 가동형 = 문화 센터 계통 가동 중 — 열 수 있는 때는 <see cref="Check"/>).</summary>
        public bool Unlocked => Sim != null && Sim.Effects.StationEvents;

        /// <summary>정거장 행사를 주는 연계 연구 (효과 <see cref="ResearchStat.StationEvents"/> &gt; 0) — 이 판에 없으면 null.</summary>
        public LinkedResearchData Giver
        {
            get
            {
                var config = Config;
                if (config == null)
                    return null;
                foreach (var l in config.Linked)
                    if (l != null && l.Level != null && l.Level.Modifiers != null)
                        foreach (var m in l.Level.Modifiers)
                            if (m.Stat == ResearchStat.StationEvents && m.Value > 0.5f)
                                return l;
                return null;
            }
        }

        /// <summary>정거장 행사 연구를 마쳤는지 (효과가 꺼져 있어도 — 정보 창 단추 줄을 흐리게 보임).</summary>
        public bool Learned
        {
            get
            {
                if (Unlocked)
                    return true;
                var giver = Giver;
                return giver != null && Sim.ResearchExpansion != null && Sim.ResearchExpansion.IsDone(giver);
            }
        }

        /// <summary>판 데이터 (연구 확장 설정, 없으면 null).</summary>
        public ResearchExpansionConfig Config => Sim != null && Sim.ResearchExpansion != null ? Sim.ResearchExpansion.Config : null;

        /// <summary>지금 행사 중인 명소 (없으면 null).</summary>
        public ModuleInstance Venue => _venue;

        /// <summary>행사 중인지.</summary>
        public bool Active => _venue != null;

        /// <summary>행사 남은 초 (행사 중이 아니면 0).</summary>
        public float TimeLeft => _venue != null ? _left : 0f;

        /// <summary>이번 행사 길이 (초, 행사 중이 아니면 0).</summary>
        public float Length => _venue != null ? _length : 0f;

        /// <summary>지금 만족도 상한에 더하는 값 (행사 중이 아니면 0 — StationModuleStats.RefreshNeeds가 읽음).</summary>
        public float CapBonus => _venue != null ? _cap : 0f;

        /// <summary>다시 열기까지 남은 초 (0 = 바로 열 수 있음).</summary>
        public float CooldownLeft => _cooldownLeft;

        /// <summary>그 모듈이 행사로 본래 일을 쉬는지 (행사가 없으면 늘 false).</summary>
        public bool IsResting(ModuleInstance module) => _venue != null && module != null && module == _venue;

        /// <summary>그 모듈이 명소 (판 데이터 목록)인지.</summary>
        public bool IsVenue(ModuleInstance module)
        {
            var config = Config;
            return module != null && config != null && config.IsEventVenue(module.Data);
        }

        /// <summary>축제 정책 (판 데이터)이 시행 중인지.</summary>
        public bool FestivalActive
        {
            get
            {
                var config = Config;
                return config != null && config.EventFestivalPolicy != null && Sim.Policies != null && Sim.Policies.IsActive(config.EventFestivalPolicy);
            }
        }

        /// <summary>지금 열면 다시 열기까지 (초, 판 데이터 × 축제 정책 배율).</summary>
        public float CooldownSeconds
        {
            get
            {
                var config = Config;
                if (config == null)
                    return 0f;
                float seconds = config.EventCooldown;
                if (FestivalActive)
                    seconds *= config.EventFestivalCooldownScale;
                return seconds;
            }
        }

        /// <summary>
        /// 지금 떠 있는 예보 이름 (없으면 null): 습격 (진행 · 기다림) → 유성우 · 포격 (경보 · 낙하) → 조기 경보 중인 다음 이벤트 (운석 · 태양 폭풍 — 방어 연구 예보).
        /// 읽기만 (난수 · 상태를 바꾸지 않음).
        /// </summary>
        public static string ThreatName(StationSimulation sim)
        {
            if (sim == null)
                return null;
            if (sim.RaidFleet != null && (sim.RaidFleet.Active || sim.RaidFleet.Pending))
                return "습격";
            if (sim.MeteorShower != null && sim.MeteorShower.Phase != MeteorShowerSystem.ShowerPhase.Idle)
                return sim.MeteorShower.Label;
            var upcoming = sim.Events != null ? sim.Events.Upcoming : null;
            if (upcoming != null)
                return string.IsNullOrEmpty(upcoming.DisplayName) ? "위험" : upcoming.DisplayName;
            return null;
        }

        /// <summary>
        /// 지금 그 모듈에서 행사를 열 수 있는지 (바꾸는 것 없음 — 단추 · 카드가 매번 읽음).
        /// 막는 까닭 차례 = 연구 (효과 꺼짐) · 명소 · 행사 중 · 기다림 · 예보 · 가동 · 비용.
        /// </summary>
        public LandmarkEventStatus Check(ModuleInstance module)
        {
            if (!Unlocked)
                return Learned ? LandmarkEventStatus.ResearchOff : LandmarkEventStatus.Locked;
            if (!IsVenue(module))
                return LandmarkEventStatus.NotVenue;
            if (_venue != null)
                return LandmarkEventStatus.Busy;
            if (_cooldownLeft > 0f)
                return LandmarkEventStatus.CoolingDown;
            if (ThreatName(Sim) != null)
                return LandmarkEventStatus.Threat;
            if (!Working(module))
                return LandmarkEventStatus.NotRunning;
            if (!Sim.Resources.CanAfford(Config.EventCost))
                return LandmarkEventStatus.InsufficientResources;
            return LandmarkEventStatus.Ready;
        }

        /// <summary>
        /// 행사를 엶: 비용을 내고 만족도 바로 + · 상한 + 시작 · 그 모듈은 쉼 · 다시 열기까지 시작 · 파업 경고 중이면 경고 시간 + → <see cref="LandmarkEventStatus.Opened"/>.
        /// 못 하면 아무것도 바꾸지 않고 까닭 (<see cref="Check"/>와 같은 값).
        /// </summary>
        public LandmarkEventStatus TryOpen(ModuleInstance module)
        {
            var status = Check(module);
            if (status != LandmarkEventStatus.Ready)
                return status;
            var config = Config;
            if (!Sim.Resources.TrySpend(config.EventCost))
                return LandmarkEventStatus.InsufficientResources;
            _venue = module;
            _length = config.EventSeconds;
            _left = _length;
            _cap = config.EventCapBonus;
            _cooldownLeft = CooldownSeconds;
            if (config.EventSatisfaction > 0f)
                Sim.Population.AdjustSatisfaction(config.EventSatisfaction);
            bool extended = Sim.Crisis != null && Sim.Crisis.ExtendWarning(config.EventStrikeExtend);
            string name = Name(module);
            Sim.Report($"정거장 행사 시작: {name} · 만족도 +{config.EventSatisfaction:0} · {TimeText.Clock(_length)} 동안 상한 +{_cap:0} (그동안 {name} 쉼)"
                       + (extended ? $" · 파업 경고 +{config.EventStrikeExtend:0}초" : ""), true);
            return LandmarkEventStatus.Opened;
        }

        /// <summary>게임 시간만큼 다시 열기까지 · 행사 남은 시간을 줄임 (일시 정지면 틱이 없어 멈춤). 행사 중에 예보가 뜨면 바로 끝.</summary>
        public override void Tick(float dt)
        {
            if (dt <= 0f)
                return;
            if (_cooldownLeft > 0f)
                _cooldownLeft = Math.Max(0f, _cooldownLeft - dt);
            if (_venue == null)
                return;
            string threat = ThreatName(Sim);
            if (threat != null)
            {
                End($"{threat} 예보로 정거장 행사를 일찍 마쳤습니다 · {Name(_venue)} 다시 일함", false);
                return;
            }
            _left -= dt;
            if (_left <= 0f)
                End($"정거장 행사가 끝났습니다 · {Name(_venue)} 다시 일함", true);
        }

        /// <summary>행사 중인 명소가 철거 · 파괴 · 합성 재료로 없어지면 행사도 끝 (다시 열기까지는 그대로).</summary>
        public override void OnModuleRemoved(ModuleInstance module)
        {
            if (_venue != null && module == _venue)
                End("행사 중인 명소가 없어져 정거장 행사가 끝났습니다", false);
        }

        /// <summary>개발 메뉴: 다시 열기까지를 바로 0으로 (확인용).</summary>
        public void DevClearCooldown() => _cooldownLeft = 0f;

        // ---------------- 명소 등록: 탄 탈것 종류마다 이민선 승객 + ----------------

        private readonly HashSet<string> _riddenNames = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<ModuleData> _riddenKinds = new HashSet<ModuleData>();

        /// <summary>
        /// 이 판에 탈것 승객 연구 (효과 <see cref="ResearchStat.ImmigrantPerRide"/> &gt; 0 — 명소 등록)가 있는지. 있을 때만 탈것마다 기록을 남김
        /// (없는 판 = 기록 · 세이브 지금 그대로 — 서사판 등).
        /// </summary>
        public bool RecordsRides
        {
            get
            {
                var config = Config;
                if (config == null)
                    return false;
                foreach (var l in config.Linked)
                    if (l != null && l.Level != null && l.Level.Modifiers != null)
                        foreach (var m in l.Level.Modifiers)
                            if (m.Stat == ResearchStat.ImmigrantPerRide && m.Value > 0f)
                                return true;
                return false;
            }
        }

        /// <summary>
        /// 2단계 탑승 체험에 탄 모듈 종류를 기록 (<see cref="ExperienceKeys.RideAt"/> — <see cref="ExperienceKeys.Ride2"/>와 함께, 내부 모드가 부름).
        /// 탈것 승객 연구가 없는 판 · 모듈을 모르면 아무것도 안 함. 기록은 연구 전에도 남음 (명소 등록을 익히는 그 탑승도 셈).
        /// </summary>
        public void MarkRide(ModuleData data)
        {
            if (data == null || Sim == null || Sim.Experience == null || !RecordsRides)
                return;
            Sim.Experience.Mark(ExperienceKeys.RideAt(data.name));
        }

        /// <summary>탄 적 있는 탈것 모듈 종류 가운데 지금 가동 중 (끊김 · 파손 · 합성 중 · 전력 배분으로 꺼짐이 아님)인 것이 정거장에 있는 종류 수.</summary>
        public int RiddenKindsRunning()
        {
            if (Sim == null || Sim.Experience == null)
                return 0;
            _riddenNames.Clear();
            foreach (var pair in Sim.Experience.Counts)
                if (pair.Value > 0 && pair.Key.Length > ExperienceKeys.RidePrefix.Length && pair.Key.StartsWith(ExperienceKeys.RidePrefix, StringComparison.Ordinal))
                    _riddenNames.Add(pair.Key.Substring(ExperienceKeys.RidePrefix.Length));
            if (_riddenNames.Count == 0)
                return 0;
            _riddenKinds.Clear();
            foreach (var m in Sim.Grid.Modules)
                if (m.Data != null && !_riddenKinds.Contains(m.Data) && _riddenNames.Contains(m.Data.name) && Working(m))
                    _riddenKinds.Add(m.Data);
            return _riddenKinds.Count;
        }

        /// <summary>
        /// 명소 등록 승객 + = 가동 중인 탄 탈것 종류 수 × 연구 값 (판 데이터 최대 <see cref="ResearchExpansionConfig.RidePassengerMax"/>).
        /// 연구 전 · 설정 없음 = 0 (기록을 읽지도 않음 — <see cref="ImmigrationSystem.PassengersFor"/>는 정수 0을 더함 = 지금 그대로).
        /// </summary>
        public int RidePassengers
        {
            get
            {
                if (Sim == null)
                    return 0;
                float per = Sim.Effects.ImmigrantPerRide;
                var config = Config;
                if (per <= 0f || config == null || config.RidePassengerMax <= 0)
                    return 0;
                int kinds = RiddenKindsRunning();
                return kinds > 0 ? Math.Min(config.RidePassengerMax, (int)Math.Floor(kinds * per + 0.5f)) : 0;
            }
        }

        private void End(string message, bool positive)
        {
            _venue = null;
            _left = 0f;
            _length = 0f;
            _cap = 0f;
            Sim.Report(message, positive);
        }

        private bool Working(ModuleInstance module)
            => Sim.IsRunning(module) && !Sim.Damage.IsDamaged(module) && !Sim.IsHalted(module) && !Sim.IsPowerShed(module);

        private static string Name(ModuleInstance module) => module != null && module.Data != null ? module.Data.DisplayName : "명소";

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            /// <summary>행사 중인 명소 순번 (-1 = 행사 없음).</summary>
            public int Venue = -1;
            public float Left;
            public float Length;
            public float Cap;
            /// <summary>다시 열기까지 남은 초.</summary>
            public float Cooldown;
        }

        /// <summary>행사 중이거나 다시 열기까지 기다리는 중일 때만 칸 (아니면 null = 전과 같은 세이브).</summary>
        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            if (_venue == null && _cooldownLeft <= 0f)
                return null;
            return JsonUtility.ToJson(new State
            {
                Venue = _venue != null ? indexOf(_venue) : -1,
                Left = _venue != null ? _left : 0f,
                Length = _venue != null ? _length : 0f,
                Cap = _venue != null ? _cap : 0f,
                Cooldown = _cooldownLeft,
            });
        }

        /// <summary>옛 세이브 · 칸 없음 = 행사 없음 · 바로 열 수 있음. 다시 열기까지는 판 데이터 초까지 (설정이 줄었을 때), 명소를 못 찾으면 행사 없음.</summary>
        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            _venue = null;
            _left = _length = _cap = 0f;
            _cooldownLeft = 0f;
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            var config = Config;
            _cooldownLeft = Mathf.Clamp(s.Cooldown, 0f, config != null ? config.EventCooldown : 0f);
            if (s.Venue == -1 || s.Left <= 0f)
                return;
            var module = moduleAt(s.Venue);
            if (module == null)
                return;
            _venue = module;
            _left = s.Left;
            _length = Math.Max(s.Length, s.Left);
            _cap = Math.Max(0f, s.Cap);
        }
    }
}
