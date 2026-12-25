using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.Editor.Balance
{
    /// <summary>
    /// 측정 한 판(시드 1개). 틱을 나눠 진행할 수 있어(<see cref="Step"/>) 일괄 실행과 백그라운드 실행(12-2)이 같은 코드를 쓴다.
    /// 시작 상태(<see cref="BalanceStartState"/>)가 있으면 그 정거장을 복원해 이어서 돌린다(구간 측정) — 시간 지표는 시작 시점부터 잰다.
    /// 13-8 측정 확장(<see cref="IBalanceExtension"/>)이 있으면 봇 결정 뒤 확장이 결정하고, 게임 오버 때 확장이 준 상태로 새 시뮬레이션을 만들어 이어 간다
    /// (되돌아간 시간도 <see cref="Elapsed"/>에 넣음). 확장이 없으면 예전과 같음 (같은 시드 = 같은 결과).
    /// </summary>
    public sealed class BalanceRun
    {
        private static readonly ResourceType[] Stocks = { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly BalanceRunSettings _s;
        private StationSimulation _sim;
        private BalanceBot _bot;
        private BalanceMilestones _milestones;
        private readonly BalanceBotPersona _persona;
        private readonly IBalanceExtension _ext;
        private readonly int _seed;
        private float _lost; // 13-8 다시 시작으로 되돌아간 게임 시간
        private BotTotals _carry; // 13-8 다시 시작 전 봇들이 쌓은 수
        private readonly StringBuilder _series;
        private readonly float _t0;
        private readonly int _stopAtGrade;
        private readonly bool[] _wasDepleted = new bool[3];
        private readonly bool[] _captured;
        private float _effSum;
        private int _ticks;
        private float _moodSum;
        private int _moodTicks;
        private float _nextSample;
        private int _damaged;
        private UnlockChoiceSystem _choices;
        private readonly Func<int, int> _pickChoice;
        private SupplyChainSystem _supply; // CONNECT 7번 ③ (합본: 다시 시작한 시뮬레이션에서 새로)
        private float _supplyShortSeconds;
        private SymbolSystem _symbol; // CONNECT 7번 ④
        // 제자리 봇 (CONNECT_1121 0번, 2026-11-26)
        private readonly int _holdGrade;
        private float _holdStart = float.NaN;
        private float _holdReach = float.NaN;
        private float _stableSince = float.NaN;
        private const float HoldStableSeconds = 60f;
        private const float HoldSettleMaxSeconds = 600f;
        private int _holdTicks;
        private float _holdIncomeSum, _holdNetSum;
        private int _holdDamaged0, _holdDestroyed0;
        private float _holdRepair0, _holdUpkeep0;
        public bool Holding => !float.IsNaN(_holdStart);

        public BalanceRunResult Result { get; }
        public bool Done { get; private set; }
        /// <summary>12-2 구간 시작 만들기: 이번 판에서 캡처한 상태 (등급 오름차순).</summary>
        public List<BalanceStartState> Captured { get; } = new List<BalanceStartState>();
        /// <summary>시작 상태에서 이어 돌린 판이면 그 등급, 새 판이면 -1.</summary>
        public int StartGrade { get; }
        /// <summary>시작 상태를 복원할 때 찾지 못해 건너뛴 항목 수 (데이터가 바뀌었다는 신호).</summary>
        public int RestoreMissing { get; }
        public float Elapsed => _sim.ElapsedSeconds - _t0 + _lost;
        /// <summary>진단용 (봇 선택 추적 — 한 판을 직접 돌리며 <see cref="BalanceBot.LastNeed"/> · 지은 모듈을 볼 때).</summary>
        public BalanceBot Bot => _bot;
        public StationSimulation Simulation => _sim;

        public BalanceRun(BalanceRunSettings s, int seed, StringBuilder series, BalanceStartState start = null, int holdGrade = -1)
        {
            _s = s;
            _series = series;
            _seed = seed;
            _ext = s.Extension?.Invoke();
            _sim = CreateSim(seed, 0);
            if (s.UnlockChoices != null)
            {
                // 해금 선택 난수 (시드별 고정). 가까운 시드의 System.Random은 처음 값들이 서로 닮아 모든 판이 같은 쪽을 골랐음 → 시드 · 순번을 섞는 해시
                int picks = 0;
                _pickChoice = n => (int)(Mix((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)(++picks)) % (ulong)n);
            }
            StartGrade = -1;
            if (start != null)
            {
                RestoreMissing = StationStateSerializer.Restore(_sim, start.Station);
                StartGrade = start.Grade;
            }
            var persona = BalanceBot.Persona && !s.NeutralPersona ? BalanceBotPersona.FromSeed(seed) : BalanceBotPersona.Neutral; // 13-7 시드에 묶인 봇 성향
            _persona = persona;
            _bot = new BalanceBot(_sim, s.Buildable, persona) { IgnoreAdjacency = s.IgnoreAdjacency };
            _milestones = new BalanceMilestones(_sim, s.Buildable, seed); // 13-7 새 일 간격 · 위기 빈도 · 여유 자원
            _t0 = _sim.ElapsedSeconds;
            _nextSample = _t0;
            // 구간 측정: 다음 등급에서 멈춤. 그 밖에는 설정값 (-1 = 시간 끝까지)
            _stopAtGrade = start != null && !s.ContinueFromStart ? start.Grade + 1 : s.StopAtGrade;
            _holdGrade = holdGrade; // 제자리 봇 (CONNECT_1121 0번): 이 등급에 오르면 확장을 멈추고 HoldSeconds 동안

            Result = new BalanceRunResult
            {
                Seed = seed,
                GradeReachSeconds = new float[_sim.Progression.GradeCount],
                Persona = BalanceBot.Persona ? persona.Describe() : "",
                PersonaGrowth = persona.Growth,
                PersonaSaving = persona.Saving,
                HoldGrade = holdGrade,
            };
            int reached = _sim.Progression.GradeIndex;
            for (int i = 1; i < Result.GradeReachSeconds.Length; i++)
                Result.GradeReachSeconds[i] = i <= reached ? 0f : float.NaN;
            for (int i = 0; i < 4; i++)
                Result.MinStock[i] = float.MaxValue;
            Result.MinSatisfaction = float.MaxValue;
            Result.MaxGrade = reached;

            if (s.CaptureGrades != null)
                _captured = new bool[s.CaptureGrades.Length];

            Wire();
        }

        /// <summary>
        /// 시뮬레이션 만들기 (attempt = 13-8 다시 시작 횟수 — 0이면 예전과 같은 난수 씨앗). 확장이 있으면 만들기 전 설정 · 만든 뒤 시스템 붙이기.
        /// </summary>
        private StationSimulation CreateSim(int seed, int attempt)
        {
            var rng = new Random(seed + attempt * 1000003);
            var residentRng = new Random(seed * 7919 + 13 + attempt * 31); // 이름·특성 난수 분리 (시드별 고정)
            var hazardRng = new Random(seed * 104729 + 7 + attempt * 17); // 12-3c 등급 위기 난수 분리 (시드별 고정)
            var s = _s;
            var settings = new StationSimulationSettings
            {
                Residents = s.Residents,
                ResidentRandom01 = () => (float)residentRng.NextDouble(),
                HazardRandom01 = () => (float)hazardRng.NextDouble(),
                Balance = s.Balance,
                Grades = s.Grades,
                CoreModule = s.CoreModule,
                Events = s.Events,
                AdjacencyRules = s.AdjacencyRules,
                Random01 = () => (float)rng.NextDouble(),
                ResearchCategories = s.ResearchCategories,
                ResearchCaps = s.ResearchCaps,
                Recipes = s.Recipes != null && s.Recipes.Count > 0 ? s.Recipes : null,
                ResearchExpansion = s.ResearchExpansion,
                CrateSeed = BalanceBotPersona.CrateSeedFor(seed) + attempt, // 13-7 보급 상자 · 내부 결과도 시드 고정 (같은 시드 = 같은 결과)
                Contact = s.Contact, // X1 ⑥ 외부 위협 측정만 (null = 기존 측정 그대로)
            };
            _ext?.Configure(settings, seed);
            var sim = new StationSimulation(settings);
            // 엔드리스(타이쿤판) 시스템 — 다시 시작한 시뮬레이션에도 붙음 (복원 전에)
            if (s.UnlockChoices != null)
                _choices = UnlockChoiceSystem.AttachTo(sim, s.UnlockChoices); // 13-1
            if (s.GrowthThreat != null)
                GrowthThreatSystem.AttachTo(sim, s.GrowthThreat, s.BaseGrades); // 13-2 (13-7 난이도 간격 배율)
            if (s.InteriorBonus != null)
                InteriorBonusSystem.AttachTo(sim, s.InteriorBonus); // 13-6
            if (s.MidGrade != null)
                MidGradeSystem.AttachTo(sim, s.MidGrade); // 13-7
            if (s.OreVeins != null)
            {
                var veinRng = new Random(seed * 7349 + 11 + attempt * 13); // CONNECT 1번 광맥 난수 분리 (시드별 고정 — 다른 난수 순서를 건드리지 않게)
                OreVeinSystem.AttachTo(sim, s.OreVeins, () => (float)veinRng.NextDouble());
            }
            if (s.HeatPower != null && sim.Heat != null)
                sim.Heat.Comfort = s.HeatPower; // CONNECT A10 온기 · A11 과부하
            if (s.HeatPower != null)
                EndlessHomeComfort.AttachTo(sim, s.HeatPower); // CONNECT 7번 ① 방사선 힘든 주민
            if (s.Corruption != null)
                CorruptionSystem.AttachTo(sim, s.Corruption, () => 1f); // CONNECT 7번 ② 파업 연결만 (난수 1 = 비리는 안 일어남)
            if (s.SupplyChain != null)
                _supply = SupplyChainSystem.AttachTo(sim, s.SupplyChain); // CONNECT 7번 ③ 공급 사슬 (광맥 뒤)
            if (s.Symbol != null)
                _symbol = SymbolSystem.AttachTo(sim, s.Symbol); // CONNECT 7번 ④ 상징 모듈 (공급 사슬 뒤)
            _ext?.Attach(sim, seed);
            return sim;
        }

        private void Wire()
        {
            _sim.Damage.Damaged += _ =>
            {
                _damaged++;
                if (_sim.RaidFleet != null && _sim.RaidFleet.Active)
                    Result.RaidDamaged++; // X1 ⑥ 습격 중 파손
            };
            HookRaids();
            HookYards();
            // 연구 화면 ⑪-2 (R6-10): 연구 포인트 출처별 · 쓴 곳별 · 가장 많이 쌓인 보유 (기록만 — 값 · 순서 · 난수 그대로). 시작 보유 = 복원한 판이면 그 값
            var supply = _sim.Supply;
            Result.PointsMax = supply.ResearchPoints;
            supply.ResearchPointsGained += (source, n) =>
            {
                Result.PointsGained[(int)source] += n;
                Result.PointsMax = Math.Max(Result.PointsMax, supply.ResearchPoints);
            };
            supply.ResearchPointsSpent += (use, n) => Result.PointsSpent[(int)use] += n;
            _sim.Progression.GradeChanged += (prev, next) =>
            {
                if (float.IsNaN(Result.GradeReachSeconds[next]))
                    Result.GradeReachSeconds[next] = Elapsed;
            };
        }

        // ---------------- X1 ⑥ 외부 위협 측정 ----------------
        private int _visits0;

        /// <summary>함대 습격 · 방문 · 침입 드론 기록 고리 (외부 접촉 설정이 없으면 아무것도 안 함).</summary>
        private void HookRaids()
        {
            var contact = _sim.Contact;
            if (contact == null)
                return;
            _visits0 = contact.Visits;
            contact.BoardingFinished += (_, stopped) =>
            {
                Result.ContactBoardings++;
                if (stopped)
                    Result.ContactBoardingsStopped++;
            };
            var raid = _sim.RaidFleet;
            if (raid == null)
                return;
            raid.Ended += (stage, outcome) =>
            {
                if (RaidDrill != null)
                    Result.YardLog.Add($"{Elapsed / 60f:0.0}분 습격 끝 {stage} · {outcome} · 편대 {raid.SquadronShips}척 · 편대 피해 누적 {Result.SquadronDamage:0}");
                int si = (int)stage - 1, oi = (int)outcome - 1;
                if (si >= 0 && si < Result.RaidsByStage.Length)
                    Result.RaidsByStage[si]++;
                if (oi >= 0 && oi < Result.RaidOutcomes.Length)
                    Result.RaidOutcomes[oi]++;
            };
            raid.ShipDestroyed += _ => Result.RaidShipsDestroyed++;
            raid.PartDestroyed += _ => Result.RaidPartsDestroyed++;
            // 외부 위협 2차 ⑤: 편대 공격 (피해 = 척 수 × 피해 × 반격형 배율 — 시스템과 같은 식) · 잃음
            raid.SquadronFired += _ =>
            {
                Result.SquadronVolleys++;
                Result.SquadronDamage += raid.SquadronShips * raid.Config.SquadronDamage * raid.SquadronDamageMultiplier;
            };
            raid.SquadronShipLost += () => Result.SquadronLost++;
        }

        /// <summary>
        /// 외부 위협 2차 ⑤ 짧은 측정 (사용자 결정 2026-12-22): true면 판 첫 틱에 갈래 조건을 채움 — 방어 연구를 갈래 레벨까지 · 격추 점수를 조건까지
        /// (실제로 닿는 데 2시간 넘게 걸려, 갈래 · 편대 효과만 짧게 보려고). 기본 false = 지금과 같음.
        /// </summary>
        public static bool PrefillBranch;
        private bool _prefilled;

        /// <summary>외부 위협 2차 ⑤ 이슈 확인용 (2026-12-22): 이 시각 (분)에 습격을 바로 일으킴 — 짧은 판에서도 함대 · 기함을 겪게. 비우면 (기본) 지금과 같음.</summary>
        public static (float Minute, RaidStage Stage)[] RaidDrill;
        private int _drill;

        private readonly Dictionary<SpaceStation.Core.ModuleInstance, float> _yardDamagedAt = new Dictionary<SpaceStation.Core.ModuleInstance, float>();
        private readonly List<SpaceStation.Core.ModuleInstance> _yardFixed = new List<SpaceStation.Core.ModuleInstance>();

        private bool IsYard(SpaceStation.Core.ModuleInstance m)
        {
            var research = _sim.RaidFleet?.Config?.SquadronResearch;
            if (research == null || m?.Data == null)
                return false;
            if (m.Data == research.RequiredModule)
                return true;
            var line = research.LineModules;
            for (int i = 0; line != null && i < line.Count; i++)
                if (line[i] == m.Data)
                    return true;
            return false;
        }

        private void LogYard(string what)
            => Result.YardLog.Add($"{Elapsed / 60f:0.0}분 {what} (금속 {_sim.Resources.GetStock(ResourceType.Metal):0} · 파손 {_sim.Damage.DamagedCount}곳)");

        /// <summary>외부 위협 2차 ⑤ 이슈 확인 (2026-12-22): 편대 0척의 까닭 — 조선소가 부서지고 · 고쳐지고 · 없어진 때와 그때 금속 · 밀린 파손 수.</summary>
        private void HookYards()
        {
            _sim.Damage.Damaged += info =>
            {
                if (!IsYard(info.Module))
                    return;
                _yardDamagedAt[info.Module] = Elapsed;
                LogYard($"조선소 파손 · 파괴까지 {info.TimeUntilDestroyed:0}초");
            };
            _sim.Damage.Destroyed += m =>
            {
                if (IsYard(m))
                    LogYard("조선소 파괴 — 제때 못 고침");
            };
            _sim.Grid.ModuleRemoved += m =>
            {
                if (IsYard(m))
                    LogYard("조선소 없어짐 (파괴 · 철거 · 재건축)");
            };
            _sim.Grid.ModulePlaced += m =>
            {
                if (IsYard(m))
                    LogYard("조선소 놓임");
            };
        }

        /// <summary>
        /// 외부 위협 2차 ⑤ (2026-12-08): 갈래를 고를 수 있게 되면 바로 고름 — 시드마다 돌려 가며 (1 = 요격형 · 2 = 보호막형 · 3 = 반격형 · 4 = 요격형 …) 세 갈래를 고루 잼.
        /// 편대 연구 끝난 때 · 편대 가장 많을 때 · 조선소가 고쳐진 때도 여기서 기록.
        /// </summary>
        private void StepRaidTwo()
        {
            var raid = _sim.RaidFleet;
            if (raid == null)
                return;
            if (PrefillBranch && !_prefilled)
            {
                _prefilled = true;
                var defense = _sim.Research != null ? _sim.Research.Find(ResearchCategory.Defense) : null;
                if (defense != null && _sim.Research.GetLevel(defense) < raid.Config.BranchLevel)
                    _sim.Research.SetLevel(defense, raid.Config.BranchLevel);
                if (raid.KillScore < raid.Config.BranchKills)
                    raid.DevSetKillScore(raid.Config.BranchKills);
            }
            if (RaidDrill != null && _drill < RaidDrill.Length && Elapsed >= RaidDrill[_drill].Minute * 60f && !raid.Active && !raid.Pending)
            {
                Result.YardLog.Add($"{Elapsed / 60f:0.0}분 훈련 습격 {RaidDrill[_drill].Stage} · 편대 {raid.SquadronShips}척");
                raid.Start(RaidDrill[_drill].Stage, ContactFaction.Outlaw, "훈련");
                _drill++;
            }
            if (raid.CanChooseBranch)
            {
                var pick = DefenseBranches.At((Result.Seed - 1 + DefenseBranches.Count) % DefenseBranches.Count);
                if (raid.ChooseBranch(pick))
                {
                    Result.Branch = pick;
                    Result.BranchAt = Elapsed;
                }
            }
            var research = raid.Config != null ? raid.Config.SquadronResearch : null;
            if (float.IsNaN(Result.SquadronResearchAt) && research != null && _sim.ResearchExpansion != null && _sim.ResearchExpansion.IsDone(research))
                Result.SquadronResearchAt = Elapsed;
            _yardFixed.Clear();
            foreach (var m in _yardDamagedAt.Keys)
                if (!_sim.Damage.IsDamaged(m))
                    _yardFixed.Add(m);
            foreach (var m in _yardFixed)
            {
                if (_sim.Grid.TryGetModule(m.Origin, out var now) && now == m)
                    LogYard($"조선소 수리됨 · {Elapsed - _yardDamagedAt[m]:0}초 걸림");
                _yardDamagedAt.Remove(m);
            }
            if (raid.SquadronShips > Result.SquadronMax)
                Result.SquadronMax = raid.SquadronShips;
        }

        /// <summary>
        /// X1 ⑥ 침입 드론 세기 (2026-12-04, 기록만): 보통 침입 (방문 세력 습격 · 함대 · 기함 드론)은 끝날 때 <see cref="ContactSystem.BoardingFinished"/>를
        /// 부르지 않음 (그 알림은 '방주 방패' 같은 특별한 침입만) → 예전 칸 (ContactBoardings)은 늘 0. 그래서 틱마다 침입 대상이 새로 생겼는지 봄.
        /// 습격이 그 틱 시작에 진행 중이었으면 함대 · 기함 침입 (함대는 포격이 끝나는 틱에 드론을 보내고 바로 물러감).
        /// </summary>
        private bool CountBoarding(SpaceStation.Core.ModuleInstance before, bool raidBefore)
        {
            var contact = _sim.Contact;
            if (contact == null || contact.BoardingTarget == null || contact.BoardingTarget == before)
                return false;
            Result.Boardings++;
            Result.BoardingDrones += contact.DronesTotal;
            if (raidBefore)
                Result.RaidBoardings++;
            return true;
        }

        /// <summary>해금 선택 후보 가운데 함대 습격 규칙을 여는 첫 칸 (없으면 -1).</summary>
        private int FleetRaidPick()
        {
            var offer = _choices.Offer;
            for (int i = 0; i < offer.Count; i++)
            {
                if (offer[i].Option != null && (offer[i].Option.Rules & StationRule.FleetRaid) != 0)
                    return i;
            }
            return -1;
        }

        /// <summary>SplitMix64 섞기 (13-1 해금 선택 난수).</summary>
        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>13-8 게임 오버 → 확장이 준 상태로 새 시뮬레이션 · 새 봇 (같은 성향), 되돌아간 시간은 <see cref="Elapsed"/>에 더함. 13-7 새 일 지표는 첫 시도만.</summary>
        private void Retry(StationState state)
        {
            Result.Retries++;
            _lost += _sim.ElapsedSeconds - state.Elapsed;
            _carry.Add(_bot);
            _sim = CreateSim(_seed, Result.Retries);
            StationStateSerializer.Restore(_sim, state);
            _bot = new BalanceBot(_sim, _s.Buildable, _persona) { IgnoreAdjacency = _s.IgnoreAdjacency };
            _milestones = null;
            Array.Clear(_wasDepleted, 0, _wasDepleted.Length);
            Wire();
        }

        /// <summary>다시 시작 전 봇들이 쌓은 수 (결과는 모든 시도의 합).</summary>
        private struct BotTotals
        {
            public int ModulesBuilt, RepairsStarted, Maintenances, Rebuilds, ResearchStarted;
            public float MetalSpentOnRepairs, MetalSpentOnUpkeep;

            public void Add(BalanceBot bot)
            {
                ModulesBuilt += bot.ModulesBuilt;
                RepairsStarted += bot.RepairsStarted;
                Maintenances += bot.Maintenances;
                Rebuilds += bot.Rebuilds;
                ResearchStarted += bot.ResearchStarted;
                MetalSpentOnRepairs += bot.MetalSpentOnRepairs;
                MetalSpentOnUpkeep += bot.MetalSpentOnUpkeep;
            }
        }

        /// <summary>최대 <paramref name="maxTicks"/>틱 진행. 끝나면 <see cref="Done"/>.</summary>
        public void Step(int maxTicks)
        {
            for (int n = 0; n < maxTicks && !Done; n++)
            {
                // 제자리 봇: 멈춘 뒤에는 멈춘 때부터 HoldSeconds까지 (전체 상한 대신), 멈추기 전에는 전체 상한 = 그 등급에 못 감
                if (Holding ? _sim.ElapsedSeconds - _holdStart >= _s.HoldSeconds - 1e-4f : Elapsed >= _s.DurationSeconds - 1e-4f)
                {
                    Finish();
                    return;
                }
                TickOnce();
            }
        }

        private void TickOnce()
        {
            var s = _s;
            var sim = _sim;
            var result = Result;
            while (_choices != null && _choices.Pending)
            {
                int grade = _choices.OfferGrade;
                int pick = s.PreferFleetRaid ? FleetRaidPick() : -1; // X1 ⑥: 함대 습격을 여는 칸 먼저
                if (pick < 0)
                    pick = _pickChoice(_choices.Offer.Count);
                result.Choices.Add($"{grade}:{_choices.Offer[pick].Option.Key}");
                _choices.Choose(pick);
            }
            _bot.Decide();
            _ext?.Decide(_bot, Elapsed);
            StepRaidTwo(); // 외부 위협 2차 ⑤ 갈래 · 편대 기록
            _bot.GunnerStep(s.TickInterval); // X1 ⑥ 포수석 (끄면 아무것도 안 함)
            int destroyed0 = sim.Session.ModulesDestroyed;
            bool raidBefore = sim.RaidFleet != null && sim.RaidFleet.Active;
            bool flagshipBefore = raidBefore && sim.RaidFleet.Stage == RaidStage.Flagship;
            var boardingBefore = sim.Contact?.BoardingTarget;
            sim.Tick(s.TickInterval);
            if (CountBoarding(boardingBefore, raidBefore) && flagshipBefore)
                result.FlagshipBoardings++;
            var flagship = sim.RaidFleet?.Flagship;
            if (flagship != null && flagship.MaxHp > 0f)
            {
                float hp = flagship.Hp / flagship.MaxHp;
                if (float.IsNaN(result.FlagshipMinHp) || hp < result.FlagshipMinHp)
                    result.FlagshipMinHp = hp;
            }
            if (sim.RaidFleet != null && sim.RaidFleet.Active) // X1 ⑥ 습격 시간 · 습격 중 파괴 · 첫 습격
            {
                result.RaidSeconds += s.TickInterval;
                result.RaidDestroyed += sim.Session.ModulesDestroyed - destroyed0;
                if (float.IsNaN(result.FirstRaidAt))
                    result.FirstRaidAt = Elapsed;
            }
            _milestones?.Tick(Elapsed, s.TickInterval);
            _ticks++;

            var r = sim.Resources;
            _effSum += r.PowerEfficiency;
            if (_supply != null)
                _supplyShortSeconds += _supply.ShortCount * s.TickInterval; // CONNECT 7번 ③ 공급이 모자란 모듈 · 초
            if (_symbol != null && _symbol.Started && float.IsNaN(result.SymbolAt))
                result.SymbolAt = Elapsed; // CONNECT 7번 ④
            if (r.PowerEfficiency < 1f - 1e-4f)
                result.LowPowerSeconds += s.TickInterval;
            for (int i = 0; i < 4; i++)
                result.MinStock[i] = Math.Min(result.MinStock[i], r.GetStock(Stocks[i]));
            for (int i = 0; i < 3; i++)
            {
                bool depleted = r.IsDepleted(Stocks[i]);
                if (depleted)
                    result.DepletedSeconds[i] += s.TickInterval;
                // 4-10: 고갈 "횟수" (산소·물·식량 합). 0 근처에서 깜빡이는 것을 한 번으로 세도록
                // 재고가 다시 RearmStock 이상으로 회복되어야 다음 고갈을 새로 센다.
                if (depleted && !_wasDepleted[i])
                {
                    result.DepletionEvents++;
                    _wasDepleted[i] = true;
                }
                else if (_wasDepleted[i] && r.GetStock(Stocks[i]) >= BalanceRunResult.RearmStock)
                {
                    _wasDepleted[i] = false;
                }
            }
            result.MaxGrade = Math.Max(result.MaxGrade, sim.Progression.GradeIndex);
            result.MinSatisfaction = Math.Min(result.MinSatisfaction, sim.Population.Satisfaction);
            if (sim.Residents != null)
            {
                _moodSum += sim.Residents.MoodTotal;
                _moodTicks++;
                result.MinResidentMood = Math.Min(result.MinResidentMood, sim.Residents.MoodTotal);
            }

            if (sim.ElapsedSeconds >= _nextSample - 1e-4f)
            {
                AppendSample();
                _nextSample += s.SampleInterval;
            }
            if (sim.Session.IsGameOver)
            {
                AppendSample();
                var retry = _ext?.RetryState(); // 13-8 확장이 다시 시작할 상태를 주면 이어 감
                if (retry != null)
                {
                    Retry(retry);
                    return;
                }
                result.GameOver = true;
                result.Reason = sim.Session.Reason;
                Finish();
                return;
            }
            if (_ext != null && _ext.Finished)
            {
                AppendSample();
                Finish();
                return;
            }
            CaptureReachedGrades();
            TickHold();
            if (_stopAtGrade >= 0 && sim.Progression.HighestGradeIndex >= _stopAtGrade)
                Finish();
        }

        /// <summary>제자리 봇: 멈출 등급에 처음 오른 틱에 칸 수 상한을 걸고, 그 뒤 지표를 모은다.</summary>
        private void TickHold()
        {
            if (_holdGrade < 0)
                return;
            var sim = _sim;
            var result = Result;
            var r = sim.Resources;
            if (!Holding)
            {
                if (sim.Progression.HighestGradeIndex < _holdGrade)
                    return;
                // 사용자 결정 2026-11-26 "안정된 뒤 고정": 오른 뒤 생존 자원 · 밤 전력이 1분 이어서 안정되면 고정 (최대 10분 — 그때는 그대로 고정)
                // 첫 측정: 오른 순간 인구가 막 늘어 밤 전력이 모자란 채로 고정되면 몇 분 만에 무너짐 (중형 시드 2)
                if (float.IsNaN(_holdReach))
                {
                    _holdReach = sim.ElapsedSeconds;
                    result.HoldReachSeconds = Elapsed;
                }
                if (_bot.HoldStable())
                {
                    if (float.IsNaN(_stableSince))
                        _stableSince = sim.ElapsedSeconds;
                }
                else
                {
                    _stableSince = float.NaN;
                }
                bool settled = !float.IsNaN(_stableSince) && sim.ElapsedSeconds - _stableSince >= HoldStableSeconds;
                if (!settled && sim.ElapsedSeconds - _holdReach < HoldSettleMaxSeconds)
                    return;
                result.HoldSettled = settled;
                _holdStart = sim.ElapsedSeconds;
                _bot.StartHold();
                result.HoldStartSeconds = Elapsed;
                result.HoldCells = _bot.HoldCellCap;
                result.HoldStartPopulation = r.Population;
                result.HoldStartHousing = r.HousingCapacity;
                result.HoldStartModules = sim.Grid.ModuleCount;
                result.HoldMinPopulation = r.Population;
                result.HoldMinGrade = sim.Progression.GradeIndex;
                _holdDamaged0 = _damaged;
                _holdDestroyed0 = sim.Session.ModulesDestroyed;
                _holdRepair0 = _bot.MetalSpentOnRepairs;
                _holdUpkeep0 = _bot.MetalSpentOnUpkeep;
                return;
            }
            _holdTicks++;
            if (_bot.LastNeed.StartsWith("hold")) // 지을 것이 있는데 칸 수 상한에 막힌 틱
                result.HoldBlockedSeconds += _s.TickInterval;
            _holdIncomeSum += r.GetProduction(ResourceType.Metal);
            _holdNetSum += r.GetNetRate(ResourceType.Metal);
            if (r.GetStock(ResourceType.Metal) < BalanceRunResult.HoldLowMetal)
                result.HoldLowMetalSeconds += _s.TickInterval;
            result.HoldMinPopulation = Math.Min(result.HoldMinPopulation, r.Population);
            result.HoldMinGrade = Math.Min(result.HoldMinGrade, sim.Progression.GradeIndex);
        }

        private void FinishHold()
        {
            var result = Result;
            if (!Holding)
                return;
            float minutes = Math.Max(1e-3f, (_sim.ElapsedSeconds - _holdStart) / 60f);
            result.HoldSeconds = _sim.ElapsedSeconds - _holdStart;
            result.HoldEndCells = _bot.OccupiedCells();
            result.HoldDemolished = _bot.HoldDemolished;
            result.HoldBlocked = _bot.HoldBlocked;
            result.HoldCrisisDemolished = _bot.HoldCrisisDemolished;
            result.HoldHousingTrimmed = _bot.HoldHousingTrimmed;
            result.HoldEvents.AddRange(_bot.HoldEvents);
            foreach (var kv in _bot.HoldDemolishedKinds)
                result.HoldDemolishedKinds[kv.Key] = kv.Value;
            result.HoldMetalIncome = _holdTicks > 0 ? _holdIncomeSum / _holdTicks : 0f;
            result.HoldMetalNet = _holdTicks > 0 ? _holdNetSum / _holdTicks : 0f;
            result.HoldRepairMetalPerMin = (_bot.MetalSpentOnRepairs - _holdRepair0) / minutes;
            result.HoldUpkeepMetalPerMin = (_bot.MetalSpentOnUpkeep - _holdUpkeep0) / minutes;
            result.HoldDamaged = _damaged - _holdDamaged0;
            result.HoldDestroyed = _sim.Session.ModulesDestroyed - _holdDestroyed0;
        }

        /// <summary>12-2: 캡처할 등급에 처음 도달한 틱 직후의 상태를 저장 (한 번에 여러 등급을 넘으면 같은 상태를 각 등급으로).</summary>
        private void CaptureReachedGrades()
        {
            if (_captured == null)
                return;
            int highest = _sim.Progression.HighestGradeIndex;
            StationState state = null;
            for (int i = 0; i < _captured.Length; i++)
            {
                int grade = _s.CaptureGrades[i];
                if (_captured[i] || highest < grade)
                    continue;
                _captured[i] = true;
                state ??= StationStateSerializer.Capture(_sim);
                Captured.Add(new BalanceStartState
                {
                    Seed = Result.Seed,
                    Grade = grade,
                    GradeName = _s.Grades.Grades[grade].DisplayName,
                    ReachedAt = _sim.ElapsedSeconds,
                    Population = _sim.Resources.Population,
                    Modules = _sim.Grid.ModuleCount,
                    Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm", Inv),
                    Station = state,
                });
            }
        }

        private void Finish()
        {
            if (Done)
                return;
            Done = true;
            var sim = _sim;
            var result = Result;
            var bot = _bot;
            result.EndSeconds = Elapsed;
            FinishHold();
            if (sim.RaidFleet != null) // 외부 위협 2차 ⑤
            {
                result.KillScore = sim.RaidFleet.KillScore;
                result.SquadronEnd = sim.RaidFleet.SquadronShips;
            }
            if (sim.Contact != null) // X1 ⑥
            {
                result.ContactVisits = sim.Contact.Visits - _visits0;
                for (int f = 0; f < result.Reputation.Length; f++)
                    result.Reputation[f] = sim.Contact.Reputation((ContactFaction)f);
            }
            result.FinalGrade = sim.Progression.GradeIndex;
            result.FinalPopulation = sim.Resources.Population;
            result.MaxPopulation = sim.Session.MaxPopulation;
            result.FinalModules = sim.Grid.ModuleCount;
            result.ModulesBuilt = bot.ModulesBuilt + _carry.ModulesBuilt;
            result.RadiatorsBuilt = bot.RadiatorsBuilt;
            result.GunnerHits = bot.GunnerHits;
            result.Events = sim.Session.EventsExperienced;
            result.ModulesDamaged = _damaged;
            result.ModulesDestroyed = sim.Session.ModulesDestroyed;
            result.DamageSpreads = sim.Session.DamageSpreads;
            result.MeteorsIntercepted = sim.Session.MeteorsIntercepted;
            result.MeteorsBlocked = sim.Session.MeteorsBlocked;
            result.Ricochets = sim.Session.Ricochets;
            result.RepairsStarted = bot.RepairsStarted + _carry.RepairsStarted;
            result.MetalSpentOnRepairs = bot.MetalSpentOnRepairs + _carry.MetalSpentOnRepairs;
            result.Maintenances = bot.Maintenances + _carry.Maintenances;
            result.Rebuilds = bot.Rebuilds + _carry.Rebuilds;
            var ex = sim.ResearchExpansion; // 연구 화면 ⑦ · ⑧ (2026-12-01 봇 측정)
            if (ex != null)
            {
                foreach (var l in ex.Linked)
                    if (l != null && ex.IsDone(l))
                    {
                        result.LinkedDone++;
                        if (l.IsExperience)
                            result.LinkedDoneExperience++;
                    }
                foreach (var b in ex.Bridges)
                    if (b != null)
                        result.BridgeStages += ex.StageOf(b);
            }
            result.LinkedStarted = bot.LinkedResearched;
            result.BridgesStarted = bot.BridgesResearched;
            result.PointsFinal = sim.Supply.ResearchPoints; // 연구 화면 ⑪-2
            var veins = sim.GetSystem<OreVeinSystem>(); // CONNECT_1121 1번 광맥
            if (veins != null)
            {
                result.VeinRounds = veins.Round;
                result.VeinsExhausted = veins.ExhaustedCount;
                result.VeinFrames = bot.VeinFrames;
                result.VeinDocksBuilt = bot.VeinDocksBuilt;
                result.VeinDocksMoved = bot.VeinDocksMoved;
                result.VeinReconnects = bot.VeinReconnects;
                result.VeinFramesFolded = bot.VeinFramesFolded;
                foreach (var m in sim.Grid.Modules)
                    if (m.Data != null && m.Data.name == "MD_StructureFrame")
                        result.VeinFramesFinal++;
                veins.DockSummary(out result.VeinDocksFinal, out result.InPlaceScaleFinal);
            }
            if (_symbol != null)
                result.EndlessLevel = _symbol.Level; // CONNECT 7번 ④ 끝 상태
            if (_supply != null) // CONNECT 7번 ③ 끝 상태
            {
                result.SupplyModules = _supply.SuppliedCount;
                result.SupplyShort = _supply.ShortCount;
                result.SupplyMetal = _supply.DemandOf(ResourceType.Metal);
                result.SupplyFood = _supply.DemandOf(ResourceType.Food);
                result.SupplyWater = _supply.DemandOf(ResourceType.Water);
                result.SupplyShortModuleSeconds = _supplyShortSeconds;
            }
            var heat = sim.Heat;
            if (heat != null && heat.Comfort != null) // CONNECT ⑤ 끝 상태
            {
                foreach (var m in sim.Grid.Modules)
                {
                    if (heat.PreferenceOf(m) == HeatPreference.Warm)
                        result.WarmModules++;
                    if (heat.IsWarm(m))
                        result.WarmInBand++;
                    if (heat.IsOverheated(m))
                        result.Overheated++;
                    if (heat.IsOverloaded(m))
                        result.Overloaded++;
                }
            }
            result.ResearchStarted = bot.ResearchStarted + _carry.ResearchStarted;
            foreach (var c in sim.Research.Categories)
                result.ResearchLevels[(int)c.Category] = sim.Research.GetLevel(c);
            result.MetalSpentOnUpkeep = bot.MetalSpentOnUpkeep + _carry.MetalSpentOnUpkeep;
            result.AverageEfficiency = _ticks > 0 ? _effSum / _ticks : 1f;
            result.FinalSatisfaction = sim.Population.Satisfaction;
            result.AverageResidentMood = _moodTicks > 0 ? _moodSum / _moodTicks : 0f;
            result.FinalResidentMood = sim.Residents != null ? sim.Residents.MoodTotal : 0f;
            if (result.MinResidentMood == float.MaxValue)
                result.MinResidentMood = 0f;
            if (result.MinSatisfaction == float.MaxValue)
                result.MinSatisfaction = sim.Population.Satisfaction;
            for (int i = 0; i < 4; i++)
                if (result.MinStock[i] == float.MaxValue)
                    result.MinStock[i] = sim.Resources.GetStock(Stocks[i]);
            foreach (var m in sim.Grid.Modules)
            {
                if (m.Data == null || m == sim.Core)
                    continue;
                result.FinalModuleCounts.TryGetValue(m.Data.DisplayName, out int c);
                result.FinalModuleCounts[m.Data.DisplayName] = c + 1;
            }
            _ext?.Finish(result);
        }

        private void AppendSample()
        {
            var sim = _sim;
            var r = sim.Resources;
            _series.Append(Result.Seed).Append(',')
              .Append(F(sim.ElapsedSeconds)).Append(',')
              .Append(r.Population).Append(',')
              .Append(r.HousingCapacity).Append(',')
              .Append(F(sim.Population.Satisfaction)).Append(',')
              .Append(sim.Progression.GradeIndex).Append(',')
              .Append(sim.Grid.ModuleCount).Append(',')
              .Append(F(r.GetStock(ResourceType.Oxygen))).Append(',')
              .Append(F(r.GetStock(ResourceType.Water))).Append(',')
              .Append(F(r.GetStock(ResourceType.Food))).Append(',')
              .Append(F(r.GetStock(ResourceType.Metal))).Append(',')
              .Append(F(r.PowerSupply)).Append(',')
              .Append(F(r.PowerDemand)).Append(',')
              .Append(F(r.PowerEfficiency)).Append(',')
              .Append(sim.Damage.DamagedCount).Append(',')
              .Append(sim.Events.ActiveEvents.Count).AppendLine();
        }

        private static string F(float v) => v.ToString("0.###", Inv);
    }
}
