using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>주민 한 명 (Phase 10). 이동 AI 없이 이름·특성·집만 가진다.</summary>
    public sealed class Resident
    {
        private readonly List<ResidentTrait> _traits = new List<ResidentTrait>();

        public int Id { get; }
        public string Name { get; }
        public IReadOnlyList<ResidentTrait> Traits => _traits;
        /// <summary>사는 거주 모듈 (없으면 null = 집 없음).</summary>
        public ModuleInstance Home { get; internal set; }
        /// <summary>플레이어가 직접 옮긴 주민: 집이 없어지기 전까지 자동 재배치하지 않음.</summary>
        public bool Pinned { get; internal set; }
        /// <summary>13-3 공통 고리: 주민 종류 (서사판 종족 Id = 동물 모델 Id, 빈 문자열 = 정하지 않음 → 외형은 번호로).</summary>
        public string Kind { get; internal set; } = "";
        /// <summary>정거장에 온 때 (게임 초) — 직함 승진은 오래 산 주민부터.</summary>
        public float JoinedAt { get; internal set; }
        /// <summary>직함 단계 (−1 = 평직함, 0부터 <see cref="ResidentConfig.Ranks"/> 순서). 명단이 매 틱 다시 셈.</summary>
        public int Rank { get; internal set; } = -1;

        internal Resident(int id, string name, IEnumerable<ResidentTrait> traits)
        {
            Id = id;
            Name = name;
            _traits.AddRange(traits);
        }

        public bool Has(ResidentTrait trait) => _traits.Contains(trait);
    }

    /// <summary>REVIEW_1115 5번: 추방 대가가 작은 '문제 주민'의 이유 (불만 점수와 같은 재료).</summary>
    [Flags]
    public enum ResidentProblem
    {
        None = 0,
        /// <summary>집 없음.</summary>
        Homeless = 1,
        /// <summary>불평꾼 특성.</summary>
        Complainer = 2,
        /// <summary>집이 힘듦 (열 · 방사선 — 집 환경 고리, 방사선 민감 주민의 핵융합로 옆 집).</summary>
        HardHome = 4,
    }

    /// <summary>연구 화면 ⑧ 상담 창구: 주민 불만 원인의 종류 (주민 명단 아이콘, 세이브에 남지 않음).</summary>
    public enum ResidentComplaint
    {
        None = 0,
        /// <summary>집 없음 (이탈 순서 점수가 가장 큼 — 늘 맨 앞 원인).</summary>
        Homeless = 1,
        /// <summary>집이 힘듦 (M-120 집 환경 고리 — 판이 정하는 열 · 방사선 견딤).</summary>
        HardHome = 2,
        /// <summary>특성 하나가 만족도를 깎음 (<see cref="ComplaintCause.Trait"/>).</summary>
        Trait = 3,
    }

    /// <summary>연구 화면 ⑧ 상담 창구: 한 주민의 가장 큰 불만 원인 (<see cref="ResidentRoster.ComplaintOf"/>).</summary>
    public readonly struct ComplaintCause
    {
        public readonly ResidentComplaint Kind;
        /// <summary><see cref="ResidentComplaint.Trait"/>일 때 그 특성.</summary>
        public readonly ResidentTrait Trait;
        /// <summary>그 원인이 깎는 본인 만족도 보정 (0 이하, 집 없음은 0).</summary>
        public readonly float Mood;

        public ComplaintCause(ResidentComplaint kind, ResidentTrait trait, float mood)
        {
            Kind = kind;
            Trait = trait;
            Mood = mood;
        }

        public bool Any => Kind != ResidentComplaint.None;
    }

    /// <summary>REVIEW_1115 5번: 새로 도착하는 주민 대신 들어올 주민 (떠났던 주민의 귀환).</summary>
    public sealed class ResidentTemplate
    {
        public string Name;
        public string Kind = "";
        public List<ResidentTrait> Traits = new List<ResidentTrait>();
    }

    /// <summary>집 주변 환경 (특성 조건).</summary>
    [Flags]
    public enum HomeEnvironment
    {
        None = 0,
        Radiation = 1,  // 면이 맞닿은 핵융합로
        Noise = 2,      // 면이 맞닿은 제련소
        Nature = 4,     // 면이 맞닿은 수경 농장
        Gravity = 8,    // 회전 링 범위 안 (링 자체 포함)
        Social = 16,    // 여가 시설(휴게실·회전 링) 범위 안
    }

    /// <summary>
    /// Phase 10 주민 명단 (순수 C#, BALANCE 26번).
    /// - 인원수는 지금처럼 <see cref="ResourceSimulation.Population"/>이 기준이고, 명단은 그 수에 맞춰 도착·이탈한다.
    ///   이탈할 주민은 불만 점수(집 없음, 이탈 우선 특성, 본인 만족도 감점)가 가장 높은 사람 → 같으면 최근에 온 사람.
    /// - 집: 거주 모듈(수용 인구 > 0, 활성)마다 수용 인원까지. 새 주민·집을 잃은 주민은 특성에 맞는 빈자리로 자동 배정.
    ///   플레이어가 옮긴 주민(Pinned)은 집이 사라지거나 수용이 줄어 넘칠 때만 다시 배정.
    /// - 효과: 능력(정거장 전체 배율), 소비(본인 배율 평균), 만족도 상한 보정(특성별 합계 상한).
    /// </summary>
    public sealed class ResidentRoster
    {
        private readonly ResidentConfig _config;
        private readonly Func<float> _random01;
        private readonly List<Resident> _residents = new List<Resident>();
        private readonly Dictionary<ModuleInstance, HomeEnvironment> _environment = new Dictionary<ModuleInstance, HomeEnvironment>();
        private readonly Dictionary<ModuleInstance, int> _capacity = new Dictionary<ModuleInstance, int>();
        private readonly Dictionary<ModuleInstance, int> _occupants = new Dictionary<ModuleInstance, int>();
        private readonly List<ModuleInstance> _homes = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _neighbors = new List<ModuleInstance>();
        private readonly List<TraitDefinition> _pool = new List<TraitDefinition>();
        private readonly HashSet<string> _usedNames = new HashSet<string>();
        private readonly Dictionary<ResidentTrait, float> _moodByTrait = new Dictionary<ResidentTrait, float>();
        private int _nextId = 1;

        /// <summary>새 주민 도착 (사유: 인구 증가 등, 불러오기·명단 보정이면 null).</summary>
        public event Action<Resident, PopulationChangeReason?> Arrived;
        /// <summary>주민 이탈.</summary>
        public event Action<Resident, PopulationChangeReason?> Left;
        /// <summary>명단·집·효과가 바뀐 뒤 (UI).</summary>
        public event Action Changed;

        public ResidentConfig Config => _config;
        public IReadOnlyList<Resident> Residents => _residents;

        // 시뮬레이션이 연결
        internal StationGrid Grid;
        internal StationConnectivity Connectivity;
        /// <summary>연구 화면 ⑧ 가동 판정 (<see cref="StationSimulation.IsRunning"/> — 비상 연결 유예 중도 가동). null이면 연결만 봄.</summary>
        internal Func<ModuleInstance, bool> Running;
        internal Func<ModuleInstance, float> Housing;
        internal Func<ModuleInstance, float> Strength;
        internal ResearchEffects Effects;
        /// <summary>지금 게임 시간 (초, 승진 근속). null이면 0.</summary>
        internal Func<float> Now;
        /// <summary>도달한 가장 높은 등급 (승진 단계를 엶). null이면 0.</summary>
        internal Func<int> HighestGrade;

        /// <summary>이번 틱에 직함이 오른 주민들 (불러온 직후 첫 셈은 알리지 않음).</summary>
        public event Action<IReadOnlyList<Resident>> Promoted;
        private readonly List<Resident> _promoted = new List<Resident>();
        private bool _ranksReady;

        public ResidentRoster(ResidentConfig config, Func<float> random01)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
        }

        // ---------------- 조회 ----------------

        public int CountWith(ResidentTrait trait)
        {
            int n = 0;
            foreach (var r in _residents)
                if (r.Has(trait))
                    n++;
            return n;
        }

        /// <summary>
        /// 능력 특성의 정거장 전체 효과 (비율, 상한 적용). 예: 기술자 3명 → 0.12.
        /// 13-3: 종류 효과(<see cref="KindAbility"/>)가 있으면 더한 뒤 합산 상한(<see cref="AbilityCap"/>).
        /// </summary>
        public float Ability(ResidentTrait trait)
        {
            var def = _config.Get(trait);
            float own = def != null ? def.ClampTotal(CountWith(trait) * def.PerResident) : 0f;
            if (KindAbility == null)
                return own;
            return Math.Min(own + KindAbility(trait), AbilityCap);
        }

        /// <summary>개인 특성만의 효과 (주민 정보에 "종류 + 개인" 나눠 보이기).</summary>
        public float TraitAbility(ResidentTrait trait)
        {
            var def = _config.Get(trait);
            return def != null ? def.ClampTotal(CountWith(trait) * def.PerResident) : 0f;
        }

        // ---------------- 13-3 공통 고리: 주민 종류 ----------------

        /// <summary>새 주민의 종류 (자연 증가 등, null = 빈 문자열). 대기열(<see cref="QueueKinds"/>)이 먼저.</summary>
        public Func<string> KindPicker { get; set; }

        /// <summary>종류가 주는 능력 효과 (특성 통로로 더함, null = 없음). 서사판 종족 기술값.</summary>
        public Func<ResidentTrait, float> KindAbility { get; set; }

        /// <summary>종류 + 개인 특성 합산 상한 (<see cref="KindAbility"/>가 있을 때만).</summary>
        public float AbilityCap { get; set; } = float.MaxValue;

        private readonly Queue<string> _pendingKinds = new Queue<string>();

        /// <summary>다음에 도착하는 주민 n명의 종류 (이민선). 이번 인원 맞추기에서 다 쓰이지 않으면 버림.</summary>
        public void QueueKinds(string kind, int count)
        {
            for (int i = 0; i < count; i++)
                _pendingKinds.Enqueue(kind ?? "");
        }

        public int CountKind(string kind)
        {
            int n = 0;
            foreach (var r in _residents)
                if (r.Kind == kind)
                    n++;
            return n;
        }

        // ---------------- M-120 공통 고리: 집 환경 ----------------

        /// <summary>이 주민이 이 집에서 힘든 정도 (0 = 괜찮음, null = 없음). 서사판 = 종족 견딤 × 집의 열 · 방사선.</summary>
        public Func<Resident, ModuleInstance, float> HomeStress { get; set; }

        /// <summary>힘든 주민 1명당 만족도 상한 감소 · 합계 최대 (<see cref="HomeStress"/>를 붙이는 쪽이 정함).</summary>
        public float StressMoodPerResident { get; set; }
        public float StressMoodMax { get; set; }

        /// <summary>힘든 주민 중 세지 않는 수 (폭풍 때 대피 정원).</summary>
        public int StressExempt { get; set; }

        /// <summary>지금 힘든 주민 수 (<see cref="StressExempt"/>를 뺀 뒤).</summary>
        public int StressedCount { get; private set; }

        /// <summary>힘든 주민 때문에 깎인 만족도 상한 (0 이하, <see cref="MoodTotal"/>에 포함).</summary>
        public float StressMood { get; private set; }

        public float StressAt(Resident r, ModuleInstance home) => HomeStress != null && home != null ? HomeStress(r, home) : 0f;

        /// <summary>한 틱에 더 나은 집으로 옮기는 힘든 주민 수 (명단이 커도 틱이 무겁지 않게).</summary>
        private const int MaxStressMovesPerTick = 8;

        /// <summary>
        /// 힘든 주민을 덜 힘든 빈자리로 옮김 (고정한 주민은 그대로). 주민이 수백 명이라 손으로 옮길 수 없어,
        /// 플레이어가 좋은 집을 지으면 저절로 채워지게. 바뀌었으면 true.
        /// </summary>
        private bool MoveStressed()
        {
            if (HomeStress == null)
                return false;
            int moves = 0;
            foreach (var r in _residents)
            {
                if (r.Pinned || r.Home == null)
                    continue;
                float now = HomeStress(r, r.Home);
                if (now <= 0f)
                    continue;
                ModuleInstance best = null;
                float bestStress = now - 1e-3f;
                foreach (var home in _homes)
                {
                    if (home == r.Home || GetCapacity(home) - GetOccupantCount(home) <= 0)
                        continue;
                    float s = HomeStress(r, home);
                    if (s < bestStress)
                    {
                        bestStress = s;
                        best = home;
                    }
                }
                if (best == null)
                    continue;
                _occupants[r.Home] = GetOccupantCount(r.Home) - 1;
                _occupants[best] = GetOccupantCount(best) + 1;
                r.Home = best;
                if (++moves >= MaxStressMovesPerTick)
                    break;
            }
            return moves > 0;
        }

        /// <summary>만족도 상한 보정 합계 (특성별 상한을 적용한 뒤 더함, M-120 힘든 주민 감소 포함).</summary>
        public float MoodTotal { get; private set; }

        /// <summary>특성별 만족도 보정 (상한 적용 후, UI).</summary>
        public float MoodOf(ResidentTrait trait) => _moodByTrait.TryGetValue(trait, out var v) ? v : 0f;

        public HomeEnvironment GetEnvironment(ModuleInstance home) =>
            home != null && _environment.TryGetValue(home, out var env) ? env : HomeEnvironment.None;

        public int GetCapacity(ModuleInstance home) => home != null && _capacity.TryGetValue(home, out var c) ? c : 0;
        public int GetOccupantCount(ModuleInstance home) => home != null && _occupants.TryGetValue(home, out var c) ? c : 0;
        public int GetFreeSlots(ModuleInstance home) => Math.Max(0, GetCapacity(home) - GetOccupantCount(home));
        public IReadOnlyList<ModuleInstance> Homes => _homes;

        public void GetOccupants(ModuleInstance home, List<Resident> result)
        {
            result.Clear();
            foreach (var r in _residents)
                if (r.Home == home)
                    result.Add(r);
        }

        /// <summary>주민 한 명의 만족도 보정 (상한 적용 전, 특성 조건 반영).</summary>
        public float PersonalMood(Resident r)
        {
            float sum = 0f;
            foreach (var t in r.Traits)
                sum += MoodContribution(r, t);
            return sum;
        }

        /// <summary>이 집에 산다면 본인 만족도 보정 (이사 미리보기).</summary>
        public float MoodAt(Resident r, ModuleInstance home)
        {
            var env = GetEnvironment(home);
            float sum = 0f;
            foreach (var t in r.Traits)
            {
                var def = _config.Get(t);
                if (def == null)
                    continue;
                sum += t == ResidentTrait.Optimist || t == ResidentTrait.Complainer ? def.PerResident : EnvironmentMood(t, env);
            }
            if (StressAt(r, home) > 0f)
                sum -= StressMoodPerResident;
            return sum;
        }

        /// <summary>본인 소비 배율 (대식가·소식가).</summary>
        public float PersonalConsumption(Resident r, ResourceType type)
        {
            float m = 1f;
            if (type == ResourceType.Food && r.Has(ResidentTrait.BigEater))
                m += Value(ResidentTrait.BigEater);
            if ((type == ResourceType.Food || type == ResourceType.Water) && r.Has(ResidentTrait.LightEater))
                m += Value(ResidentTrait.LightEater);
            return Math.Max(0f, m);
        }

        /// <summary>정거장 전체 주민 소비 배율 (본인 배율의 평균, 주민이 없으면 1).</summary>
        public float ConsumptionMultiplier(ResourceType type)
        {
            if (_residents.Count == 0)
                return 1f;
            float sum = 0f;
            foreach (var r in _residents)
                sum += PersonalConsumption(r, type);
            return sum / _residents.Count;
        }

        /// <summary>REVIEW_1115 5번: 문제 주민의 이유 (없으면 None — 이유 없는 추방).</summary>
        public ResidentProblem ProblemOf(Resident r)
        {
            if (r == null)
                return ResidentProblem.None;
            var p = ResidentProblem.None;
            if (r.Home == null)
                p |= ResidentProblem.Homeless;
            if (r.Has(ResidentTrait.Complainer))
                p |= ResidentProblem.Complainer;
            if (r.Home != null && (StressAt(r, r.Home) > 0f || (r.Has(ResidentTrait.RadiationSensitive) && (GetEnvironment(r.Home) & HomeEnvironment.Radiation) != 0)))
                p |= ResidentProblem.HardHome;
            return p;
        }

        /// <summary>이 이름의 주민이 지금 명단에 있는지 (귀환 주민의 이름이 겹치지 않게).</summary>
        public bool NameInUse(string name) => !string.IsNullOrEmpty(name) && _usedNames.Contains(name);

        /// <summary>REVIEW_1115 5번 정책(추방령): 새 주민이 특성을 받을 가중치 배율 (null = 그대로).</summary>
        public Func<ResidentTrait, float> TraitWeightScale { get; set; }

        /// <summary>REVIEW_1115 5번 정책(귀환 허가): 새 주민 대신 들어올 주민 (사유를 받아, null = 새 주민). 이름은 명단에 없는 것만.</summary>
        public Func<PopulationChangeReason?, ResidentTemplate> ArrivalTemplate { get; set; }

        private Resident _forcedLeaving;

        /// <summary>REVIEW_1115 5번 추방: 다음 인원 줄이기에서 이 주민이 먼저 떠남 (명단에 없으면 false).</summary>
        internal bool MarkLeaving(Resident r)
        {
            if (r == null || !_residents.Contains(r))
                return false;
            _forcedLeaving = r;
            return true;
        }

        /// <summary>표시해 둔 추방 주민을 지움 (인원이 줄지 않았을 때).</summary>
        internal void ClearLeaving() => _forcedLeaving = null;

        /// <summary>이탈 순서 점수 (높을수록 먼저 떠남).</summary>
        public float Discontent(Resident r)
        {
            float d = r.Home == null ? _config.HomelessDiscontent : 0f;
            var env = GetEnvironment(r.Home);
            if (r.Has(ResidentTrait.Complainer) || (r.Has(ResidentTrait.RadiationSensitive) && (env & HomeEnvironment.Radiation) != 0) || StressAt(r, r.Home) > 0f)
                d += _config.LeaveFirstDiscontent;
            float mood = PersonalMood(r);
            if (mood < 0f)
                d -= mood;
            return d;
        }

        /// <summary>연구 화면 ⑧ 상담 창구 (연계 연구)가 켜져 주민 명단에 불만 원인을 보이는지.</summary>
        public bool ShowComplaintCause => Effects != null && Effects.ResidentComplaintCause;

        /// <summary>
        /// 연구 화면 ⑧ 상담 창구: 만족도가 낮은 주민의 가장 큰 불만 원인 — 지금 만족도 계산의 재료 그대로 (<see cref="Discontent"/> · <see cref="PersonalMood"/>).
        /// 집 없음 → 맨 앞. 아니면 본인 보정 가운데 가장 크게 깎는 것 (특성 하나 · 집이 힘듦). 본인 보정 합이 0 이상이고 집이 힘들지 않으면 원인 없음.
        /// 정거장 전체 만족도 상한 (요구 · 서비스)은 주민 한 명의 원인이 아니라 여기서 다루지 않음. 읽기만 함.
        /// </summary>
        public ComplaintCause ComplaintOf(Resident r)
        {
            if (r == null)
                return default;
            if (r.Home == null)
                return new ComplaintCause(ResidentComplaint.Homeless, default, 0f);
            float total = 0f, worst = 0f;
            var kind = ResidentComplaint.None;
            ResidentTrait trait = default;
            foreach (var t in r.Traits)
            {
                float v = MoodContribution(r, t);
                total += v;
                if (v < worst - 1e-4f)
                {
                    worst = v;
                    kind = ResidentComplaint.Trait;
                    trait = t;
                }
            }
            bool stressed = StressAt(r, r.Home) > 0f;
            if (stressed)
            {
                float v = -StressMoodPerResident;
                total += v;
                if (kind == ResidentComplaint.None || v <= worst)
                {
                    worst = v;
                    kind = ResidentComplaint.HardHome;
                }
            }
            if (!stressed && total >= -1e-4f)
                return default; // 만족도가 낮지 않음 (깎는 특성이 있어도 다른 특성이 메움)
            return kind == ResidentComplaint.None ? default : new ComplaintCause(kind, trait, Math.Min(0f, worst));
        }

        private float Value(ResidentTrait trait) => _config.Get(trait)?.PerResident ?? 0f;

        private float MoodContribution(Resident r, ResidentTrait trait)
        {
            var def = _config.Get(trait);
            if (def == null)
                return 0f;
            var env = GetEnvironment(r.Home);
            switch (trait)
            {
                case ResidentTrait.Optimist:
                case ResidentTrait.Complainer:
                    return def.PerResident;
                case ResidentTrait.Sociable:
                    return (env & HomeEnvironment.Social) != 0 ? def.PerResident : def.PerResidentOtherwise;
                case ResidentTrait.GravityLover:
                    return (env & HomeEnvironment.Gravity) != 0 ? def.PerResident : def.PerResidentOtherwise;
                case ResidentTrait.RadiationSensitive:
                    return (env & HomeEnvironment.Radiation) != 0 ? def.PerResident : 0f;
                case ResidentTrait.NoiseSensitive:
                    return (env & HomeEnvironment.Noise) != 0 ? def.PerResident : 0f;
                case ResidentTrait.NatureLover:
                    return (env & HomeEnvironment.Nature) != 0 ? def.PerResident : 0f;
                default:
                    return 0f; // 능력·소비·방사선 내성은 만족도 무관
            }
        }

        // ---------------- 진행 ----------------

        /// <summary>
        /// 매 틱: 집 목록·환경 갱신 → 인원 맞추기 → 집 검사·배정 → 효과 합계.
        /// </summary>
        /// <param name="reason">이번 인원 변화 사유 (알림용, 없으면 null)</param>
        internal void Update(int population, PopulationChangeReason? reason = null)
        {
            RefreshHomes();
            bool changed = false;
            while (_residents.Count > population)
            {
                var leaving = PickLeaving();
                RemoveResident(leaving);
                Left?.Invoke(leaving, reason);
                changed = true;
            }
            changed |= ValidateHomes();
            while (_residents.Count < population)
            {
                var template = ArrivalTemplate?.Invoke(reason);
                if (template != null && (string.IsNullOrEmpty(template.Name) || _usedNames.Contains(template.Name)))
                    template = null;
                var r = template != null ? FromTemplate(template) : CreateResident();
                string queued = _pendingKinds.Count > 0 ? _pendingKinds.Dequeue() : null; // 귀환 주민도 이민선 한 자리를 씀
                r.Kind = template != null ? template.Kind ?? "" : queued ?? KindPicker?.Invoke() ?? "";
                r.JoinedAt = Now?.Invoke() ?? 0f;
                _residents.Add(r);
                AssignHome(r);
                Arrived?.Invoke(r, reason);
                changed = true;
            }
            _pendingKinds.Clear();
            RecountOccupants();
            changed |= MoveStressed();
            RecalculateMood();
            changed |= UpdateRanks();
            if (changed)
                Changed?.Invoke();
        }

        /// <summary>
        /// 직함 승진 (사용자 결정 2026-10-20): 정거장이 도달한 가장 높은 등급이 단계를 열고, 그 안에서 오래 산 주민부터
        /// (<see cref="ResidentConfig.RankOf"/>). 오른 주민은 <see cref="Promoted"/>로 알림.
        /// </summary>
        private bool UpdateRanks()
        {
            if (_config.Ranks.Count == 0)
                return false;
            float now = Now?.Invoke() ?? 0f;
            int grade = HighestGrade?.Invoke() ?? 0;
            _promoted.Clear();
            bool changed = false;
            foreach (var r in _residents)
            {
                int rank = _config.RankOf(now - r.JoinedAt, grade);
                if (rank == r.Rank)
                    continue;
                if (rank > r.Rank && _ranksReady)
                    _promoted.Add(r);
                r.Rank = rank;
                changed = true;
            }
            _ranksReady = true;
            if (_promoted.Count > 0)
                Promoted?.Invoke(_promoted);
            return changed;
        }

        /// <summary>플레이어 이사: 빈자리가 있는 다른 집으로 옮기고 고정.</summary>
        public bool TryMove(Resident r, ModuleInstance home)
        {
            if (r == null || home == null || r.Home == home || !_residents.Contains(r) || GetFreeSlots(home) <= 0)
                return false;
            r.Home = home;
            r.Pinned = true;
            RecountOccupants();
            RecalculateMood();
            Changed?.Invoke();
            return true;
        }

        private void RefreshHomes()
        {
            _homes.Clear();
            _capacity.Clear();
            _environment.Clear();
            if (Grid == null)
                return;
            CollectEnvironmentSources();
            foreach (var m in Grid.Modules)
            {
                int cap = Housing != null ? (int)Math.Floor(Housing(m) + 1e-4f) : 0;
                if (cap <= 0)
                    continue;
                _homes.Add(m);
                _capacity[m] = cap;
                _environment[m] = ComputeEnvironment(m);
            }
        }

        /// <summary>범위로 영향을 주는 활성 모듈(회전 링 중력 · 여가) — 틱마다 한 번 모아 집마다 정거장 전체를 돌지 않게 (12-2b).</summary>
        private void CollectEnvironmentSources()
        {
            _sources.Clear();
            foreach (var s in Grid.Modules)
            {
                var data = s.Data;
                if (data == null || !IsActive(s))
                    continue;
                bool gravity = data.GrowthIntervalMultiplier < 1f;
                bool social = data.Serves(ResidentNeed.Recreation);
                if (!gravity && !social)
                    continue;
                _sources.Add(new EnvironmentSource
                {
                    Module = s,
                    Box = new CellBox(s.Cells),
                    Radius = Effects != null ? Effects.ServiceRadius(data) : data.ServiceRadius,
                    Gravity = gravity,
                    Social = social,
                    // 여가는 가동 중일 때만 — 틱마다 모듈당 한 번 (예전: 집마다 다시 계산)
                    SocialOn = social && (Strength == null || Strength(s) > 0f),
                });
            }
        }

        private struct EnvironmentSource
        {
            public ModuleInstance Module;
            public CellBox Box;
            public int Radius;
            public bool Gravity;
            public bool Social;
            public bool SocialOn;
        }

        private readonly List<EnvironmentSource> _sources = new List<EnvironmentSource>();

        private HomeEnvironment ComputeEnvironment(ModuleInstance home)
        {
            var env = HomeEnvironment.None;
            Grid.GetNeighborModules(home, _neighbors);
            foreach (var n in _neighbors)
            {
                if (n.Data == null || !IsActive(n))
                    continue;
                if (Contains(_config.RadiationSources, n.Data)) env |= HomeEnvironment.Radiation;
                if (Contains(_config.NoiseSources, n.Data)) env |= HomeEnvironment.Noise;
                if (Contains(_config.NatureSources, n.Data)) env |= HomeEnvironment.Nature;
            }
            foreach (int i in SourcesInRange(home))
            {
                var src = _sources[i];
                if (src.Gravity) env |= HomeEnvironment.Gravity;
                if (src.SocialOn) env |= HomeEnvironment.Social; // 여가는 가동 중일 때만
            }
            return env;
        }

        // 12-3c-opt: 집마다 범위 안 환경 모듈 목록을 정거장 모양(Grid.Version) · 환경 모듈 목록 · 반경이 바뀔 때만 다시 계산
        // (예전: 매 틱 집 × 환경 모듈 범위 비교 — 대륙급 집 182 × 179 = 틱당 10ms). 가동 여부(여가)는 매 틱 확인
        private readonly Dictionary<ModuleInstance, List<int>> _inRange = new Dictionary<ModuleInstance, List<int>>();
        private readonly List<(ModuleInstance module, int radius)> _rangeKey = new List<(ModuleInstance, int)>();
        private int _rangeVersion = -1;

        private List<int> SourcesInRange(ModuleInstance home)
        {
            if (!RangeCacheValid())
            {
                _inRange.Clear();
                _rangeKey.Clear();
                foreach (var s in _sources)
                    _rangeKey.Add((s.Module, s.Radius));
                _rangeVersion = Grid.Version;
            }
            if (_inRange.TryGetValue(home, out var list))
                return list;
            list = new List<int>();
            var homeBox = new CellBox(home.Cells);
            for (int i = 0; i < _sources.Count; i++)
            {
                var src = _sources[i];
                if (src.Module == home || CellBox.InRange(src.Module.Cells, src.Box, home.Cells, homeBox, src.Radius))
                    list.Add(i);
            }
            _inRange[home] = list;
            return list;
        }

        private bool RangeCacheValid()
        {
            if (_rangeVersion != Grid.Version || _rangeKey.Count != _sources.Count)
                return false;
            for (int i = 0; i < _sources.Count; i++)
            {
                if (_rangeKey[i].module != _sources[i].Module || _rangeKey[i].radius != _sources[i].Radius)
                    return false;
            }
            return true;
        }

        private bool IsActive(ModuleInstance m) => Running != null ? Running(m) : Connectivity == null || Connectivity.IsActive(m);

        private static bool Contains(IReadOnlyList<ModuleData> list, ModuleData data)
        {
            foreach (var d in list)
                if (d == data)
                    return true;
            return false;
        }

        private void RecountOccupants()
        {
            _occupants.Clear();
            foreach (var r in _residents)
                if (r.Home != null)
                    _occupants[r.Home] = _occupants.TryGetValue(r.Home, out var c) ? c + 1 : 1;
        }

        /// <summary>사라진 집·넘친 집의 주민을 내보내고, 집 없는 주민을 빈자리에 배정. 바뀌었으면 true.</summary>
        private bool ValidateHomes()
        {
            bool changed = false;
            foreach (var r in _residents)
            {
                if (r.Home != null && !_capacity.ContainsKey(r.Home))
                {
                    r.Home = null;
                    r.Pinned = false;
                    changed = true;
                }
            }
            RecountOccupants();
            // 넘친 집: 고정하지 않은 사람 → 최근에 온 사람부터 내보냄
            foreach (var home in _homes)
            {
                int over = GetOccupantCount(home) - GetCapacity(home);
                for (int pass = 0; pass < 2 && over > 0; pass++)
                {
                    for (int i = _residents.Count - 1; i >= 0 && over > 0; i--)
                    {
                        var r = _residents[i];
                        if (r.Home != home || (pass == 0 && r.Pinned))
                            continue;
                        r.Home = null;
                        r.Pinned = false;
                        over--;
                        changed = true;
                    }
                }
            }
            RecountOccupants();
            foreach (var r in _residents)
            {
                if (r.Home == null && AssignHome(r))
                    changed = true;
            }
            return changed;
        }

        /// <summary>특성에 가장 맞는 빈자리 (같으면 빈자리 비율이 큰 곳). 빈자리가 없으면 false.</summary>
        private bool AssignHome(Resident r)
        {
            ModuleInstance best = null;
            float bestScore = float.NegativeInfinity;
            foreach (var home in _homes)
            {
                int cap = GetCapacity(home);
                int free = cap - GetOccupantCount(home);
                if (free <= 0)
                    continue;
                float score = (Preference(r, GetEnvironment(home)) - StressAt(r, home)) * 10f + (float)free / cap;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = home;
                }
            }
            if (best == null)
                return false;
            r.Home = best;
            _occupants[best] = GetOccupantCount(best) + 1;
            return true;
        }

        /// <summary>자동 배정 선호: 본인 만족도 보정 + 방사선 내성은 방사선 집 우선, 나머지는 방사선 집을 살짝 피함 (내성 주민 몫).</summary>
        private float Preference(Resident r, HomeEnvironment env)
        {
            float p = 0f;
            foreach (var t in r.Traits)
                p += EnvironmentMood(t, env);
            if ((env & HomeEnvironment.Radiation) != 0)
                p += r.Has(ResidentTrait.RadiationTolerant) ? 1f : -0.05f;
            return p;
        }

        private float EnvironmentMood(ResidentTrait trait, HomeEnvironment env)
        {
            var def = _config.Get(trait);
            if (def == null)
                return 0f;
            switch (trait)
            {
                case ResidentTrait.Sociable: return (env & HomeEnvironment.Social) != 0 ? def.PerResident : def.PerResidentOtherwise;
                case ResidentTrait.GravityLover: return (env & HomeEnvironment.Gravity) != 0 ? def.PerResident : def.PerResidentOtherwise;
                case ResidentTrait.RadiationSensitive: return (env & HomeEnvironment.Radiation) != 0 ? def.PerResident : 0f;
                case ResidentTrait.NoiseSensitive: return (env & HomeEnvironment.Noise) != 0 ? def.PerResident : 0f;
                case ResidentTrait.NatureLover: return (env & HomeEnvironment.Nature) != 0 ? def.PerResident : 0f;
                default: return 0f;
            }
        }

        private Resident PickLeaving()
        {
            if (_forcedLeaving != null)
            {
                var forced = _forcedLeaving;
                _forcedLeaving = null;
                if (_residents.Contains(forced))
                    return forced;
            }
            Resident pick = null;
            float best = float.NegativeInfinity;
            foreach (var r in _residents) // 같은 점수면 뒤(최근)가 이김
            {
                float d = Discontent(r);
                if (d >= best)
                {
                    best = d;
                    pick = r;
                }
            }
            return pick;
        }

        private void RemoveResident(Resident r)
        {
            _residents.Remove(r);
            _usedNames.Remove(r.Name);
            if (r.Home != null && _occupants.TryGetValue(r.Home, out var c))
                _occupants[r.Home] = c - 1;
        }

        private void RecalculateMood()
        {
            _moodByTrait.Clear();
            foreach (var r in _residents)
                foreach (var t in r.Traits)
                {
                    float v = MoodContribution(r, t);
                    if (v != 0f)
                        _moodByTrait[t] = (_moodByTrait.TryGetValue(t, out var s) ? s : 0f) + v;
                }
            float total = 0f;
            var keys = new List<ResidentTrait>(_moodByTrait.Keys);
            foreach (var t in keys)
            {
                var def = _config.Get(t);
                float clamped = def != null ? def.ClampTotal(_moodByTrait[t]) : _moodByTrait[t];
                _moodByTrait[t] = clamped;
                total += clamped;
            }
            StressedCount = 0;
            StressMood = 0f;
            if (HomeStress != null)
            {
                int stressed = 0;
                foreach (var r in _residents)
                    if (StressAt(r, r.Home) > 0f)
                        stressed++;
                StressedCount = Math.Max(0, stressed - StressExempt);
                StressMood = -Math.Min(StressedCount * StressMoodPerResident, StressMoodMax);
                total += StressMood;
            }
            MoodTotal = total;
        }

        // ---------------- 새 주민 ----------------

        /// <summary>
        /// 연구 화면 ⑩-5 이민선 예보: 이 명단의 난수가 복사할 수 있는 것이면 (시뮬레이션이 만든 난수 · 설정의 <c>ResidentRng</c>) 그 난수. null = 미리 굴릴 수 없음
        /// (밸런스 봇처럼 설정이 난수 함수만 준 판 — 예보는 승객 수까지).
        /// </summary>
        internal CopyableRandom RandomSource;
        private CopyableRandom _previewRng;
        private Func<float> _previewRandom01;
        private readonly HashSet<string> _previewNames = new HashSet<string>();

        /// <summary>새 주민의 특성을 미리 굴릴 수 있는지 (<see cref="PreviewArrivals"/>).</summary>
        public bool CanPreview => RandomSource != null;

        /// <summary>
        /// 연구 화면 ⑩-5 이민선 예보 (정시 운행): 다음에 새로 올 주민 count명의 특성을 지금 난수 상태의 <b>복사본</b>으로 미리 굴림 — 새 주민을 만들 때와 같은 순서로
        /// 뽑음 (특성 → 둘째 특성 → 이름 고르기까지 — 이름은 버리지만 뽑는 수가 같아야 뒤 사람도 맞음). 명단 · 난수 · 쓴 이름 목록은 하나도 바꾸지 않아
        /// 예보를 켜든 끄든 결과가 같음 (⑩-2 사고 예고와 같은 방식). result[i] = i번째 새 주민의 특성 (목록을 다시 씀, 모자라면 늘림).
        /// "지금 그대로면": 그 전에 자연 증가로 주민이 늘거나 (같은 난수를 먼저 씀) 정책 (불평꾼 무게)이 바뀌면 달라짐, 귀환 허가로 떠났던 주민이 대신 오는 자리는 모름.
        /// 미리 굴릴 수 없으면 (<see cref="CanPreview"/>) false.
        /// </summary>
        public bool PreviewArrivals(int count, List<List<ResidentTrait>> result)
        {
            if (RandomSource == null || result == null)
                return false;
            if (_previewRng == null)
            {
                _previewRng = new CopyableRandom(0);
                _previewRandom01 = () => (float)_previewRng.NextDouble();
            }
            _previewRng.CopyFrom(RandomSource);
            _previewNames.Clear();
            int nextId = _nextId;
            for (int i = 0; i < count; i++)
            {
                while (result.Count <= i)
                    result.Add(new List<ResidentTrait>(2));
                var traits = result[i];
                traits.Clear();
                RollTraits(_previewRandom01, traits);
                nextId++; // CreateResident와 같이 번호를 먼저 올린 뒤 이름 (이름이 모자라면 번호를 붙임)
                string name = RollName(_previewRandom01, nextId, preview: true, out bool record);
                if (record)
                    _previewNames.Add(name);
            }
            _previewNames.Clear();
            return true;
        }

        private Resident CreateResident()
        {
            var traits = new List<ResidentTrait>(2);
            RollTraits(_random01, traits);
            return new Resident(_nextId++, PickName(), traits); // 번호 먼저 (_nextId++) → 이름 (PickName이 올린 번호를 씀) — 순서 그대로
        }

        /// <summary>특성 하나 + 확률로 둘째 (뽑는 순서 = 첫 특성 → 둘째 여부 → 둘째 특성). random01 = 명단 난수 또는 예보의 복사본.</summary>
        private void RollTraits(Func<float> random01, List<ResidentTrait> traits)
        {
            var first = PickTrait(traits, random01);
            if (first != null)
            {
                traits.Add(first.Trait);
                if (random01() < _config.SecondTraitChance)
                {
                    var second = PickTrait(traits, random01);
                    if (second != null)
                        traits.Add(second.Trait);
                }
            }
        }

        private Resident FromTemplate(ResidentTemplate t)
        {
            _usedNames.Add(t.Name);
            return new Resident(_nextId++, t.Name, t.Traits ?? new List<ResidentTrait>());
        }

        private TraitDefinition PickTrait(List<ResidentTrait> already, Func<float> random01)
        {
            _pool.Clear();
            float total = 0f;
            foreach (var t in _config.Traits)
            {
                if (t == null || WeightOf(t) <= 0f || already.Contains(t.Trait) || Conflicts(t, already))
                    continue;
                _pool.Add(t);
                total += WeightOf(t);
            }
            if (_pool.Count == 0)
                return null;
            float roll = random01() * total;
            foreach (var t in _pool)
            {
                float w = WeightOf(t);
                if (roll < w)
                    return t;
                roll -= w;
            }
            return _pool[_pool.Count - 1];
        }

        /// <summary>특성 가중치 × 정책 배율 (배율이 없거나 1이면 원래 값 — 기존 결과 그대로).</summary>
        private float WeightOf(TraitDefinition t)
        {
            if (TraitWeightScale == null)
                return t.Weight;
            float scale = TraitWeightScale(t.Trait);
            return scale == 1f ? t.Weight : t.Weight * Math.Max(0f, scale);
        }

        private bool Conflicts(TraitDefinition t, List<ResidentTrait> already)
        {
            foreach (var a in already)
            {
                if (t.HasConflict && t.ConflictsWith == a)
                    return true;
                var other = _config.Get(a);
                if (other != null && other.HasConflict && other.ConflictsWith == t.Trait)
                    return true;
            }
            return false;
        }

        private string PickName()
        {
            string name = RollName(_random01, _nextId, preview: false, out bool record);
            if (record)
                _usedNames.Add(name);
            return name;
        }

        /// <summary>
        /// 이름 고르기 (뽑는 수 = 겹치지 않을 때까지 최대 8번). id = 이름이 모자랄 때 붙이는 번호. preview = 예보의 복사본 (이번 예보에서 앞사람이 고른 이름도 쓴 것으로).
        /// record = 쓴 이름 목록에 넣을 이름인지 (이름 목록이 비어 "주민 N"이면 넣지 않음 — 옛 코드 그대로).
        /// </summary>
        private string RollName(Func<float> random01, int id, bool preview, out bool record)
        {
            var given = _config.GivenNames;
            var sur = _config.Surnames;
            record = false;
            if (given.Count == 0)
                return $"주민 {id}";
            string name = null;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                // 성 목록이 비면 이름만 (11-11d 동물 주민: "두부" + 직함은 표시할 때)
                name = sur.Count == 0 ? given[Index(given.Count, random01)] : $"{given[Index(given.Count, random01)]} {sur[Index(sur.Count, random01)]}";
                if (!NameTaken(name, preview))
                    break;
            }
            if (NameTaken(name, preview))
                name += $" {id}";
            record = true;
            return name;
        }

        private bool NameTaken(string name, bool preview) => _usedNames.Contains(name) || (preview && _previewNames.Contains(name));

        private static int Index(int count, Func<float> random01) => Math.Min(count - 1, (int)(random01() * count));

        // ---------------- 세이브 ----------------

        internal void Capture(List<ResidentState> result, Func<ModuleInstance, int> moduleIndex)
        {
            result.Clear();
            foreach (var r in _residents)
            {
                var s = new ResidentState { Id = r.Id, Name = r.Name, Home = r.Home != null ? moduleIndex(r.Home) : -1, Pinned = r.Pinned, Kind = r.Kind, JoinedAt = r.JoinedAt };
                foreach (var t in r.Traits)
                    s.Traits.Add(t.ToString());
                result.Add(s);
            }
        }

        internal void Restore(IReadOnlyList<ResidentState> states, Func<int, ModuleInstance> moduleAt)
        {
            _residents.Clear();
            _usedNames.Clear();
            _nextId = 1;
            _ranksReady = false; // 불러온 직후 첫 셈은 승진 알림 없이
            if (states == null)
                return;
            foreach (var s in states)
            {
                var traits = new List<ResidentTrait>();
                foreach (var name in s.Traits)
                    if (Enum.TryParse(name, out ResidentTrait t))
                        traits.Add(t);
                var r = new Resident(s.Id, s.Name, traits)
                {
                    Home = s.Home != -1 ? moduleAt(s.Home) : null, Pinned = s.Pinned, Kind = s.Kind ?? "", JoinedAt = s.JoinedAt,
                };
                _residents.Add(r);
                _usedNames.Add(r.Name);
                _nextId = Math.Max(_nextId, s.Id + 1);
            }
        }
    }

    [Serializable]
    public sealed class ResidentState
    {
        public int Id;
        public string Name;
        public List<string> Traits = new List<string>();
        /// <summary>StationState.Modules 순번, 코어 = -2, 집 없음 = -1.</summary>
        public int Home = -1;
        public bool Pinned;
        /// <summary>13-3 주민 종류 (없으면 빈 문자열).</summary>
        public string Kind = "";
        /// <summary>정거장에 온 때 (게임 초, 이전 세이브는 0 = 처음부터 산 것으로).</summary>
        public float JoinedAt;
    }
}
