using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>단계형 습격의 단계 (REVIEW_1115 6번).</summary>
    public enum RaidStage
    {
        None,
        /// <summary>정찰 — 냉담 세력 (작은 함선 몇 척 · 포격 한 파).</summary>
        Scout,
        /// <summary>함대 — 적대 세력 (호위함 여럿 · 포격 여러 파 · 끝나면 침입 드론).</summary>
        Fleet,
        /// <summary>기함 — 적대 세력의 함대를 몇 번 막아 낸 뒤 (체력 막대, 꺾거나 버텨야 끝남). 서사판 7장 대함대.</summary>
        Flagship,
    }

    public enum RaidShipClass
    {
        Scout,
        Escort,
        Flagship,
    }

    /// <summary>습격이 끝난 까닭.</summary>
    public enum RaidOutcome
    {
        None,
        /// <summary>함선 · 기함을 모두 꺾음.</summary>
        Defeated,
        /// <summary>포격을 마치고 남은 함선이 물러감 (정찰 · 함대).</summary>
        Withdrew,
        /// <summary>기함이 시간 안에 꺾이지 않아 큰 포격을 남기고 물러감.</summary>
        Retreated,
    }

    /// <summary>X1b 비장의 카드 (한 판에 한 번).</summary>
    public enum TrumpCard
    {
        None,
        /// <summary>방주 방패 — 한동안 습격 포격을 모두 막음, 코어의 발생기를 침입 드론에게서 지켜야 함.</summary>
        ArkShield,
        /// <summary>궤도 포격 — 기함에 큰 피해, 고른 발사대를 충전 동안 지켜야 함.</summary>
        OrbitalStrike,
    }

    [Serializable]
    public sealed class RaidPart
    {
        public RaidPartKind Kind;
        public float Hp;
        public float MaxHp;
        public bool Alive => Hp > 0f;
    }

    [Serializable]
    public sealed class RaidShip
    {
        public RaidShipClass Class;
        public float Hp;
        public float MaxHp;
        /// <summary>기함 파츠 (세부 전투일 때만, 함교는 이 함선의 체력).</summary>
        public List<RaidPart> Parts = new List<RaidPart>();
        /// <summary>정예 기함 (외부 위협 2차 ⑥): 파츠가 단단하고 방패 발생기가 한 번 되살아남.</summary>
        public bool Elite;
        /// <summary>정예: 꺾인 방패 발생기가 되살아나기까지 (초, 0 = 기다리지 않음).</summary>
        public float ShieldReviveLeft;
        /// <summary>정예: 이미 한 번 되살아났는지.</summary>
        public bool ShieldRevived;
        public bool Alive => Hp > 0f;

        /// <summary>손상 단계: 0 = 멀쩡 · 1 = 연기 (2/3 아래) · 2 = 불 · 장갑 떨어짐 (1/3 아래) · 3 = 꺾임.</summary>
        public int DamageStage => !Alive ? 3 : Hp > MaxHp * (2f / 3f) ? 0 : Hp > MaxHp / 3f ? 1 : 2;

        public RaidPart Part(RaidPartKind kind)
        {
            if (Parts != null)
                foreach (var p in Parts)
                    if (p.Kind == kind)
                        return p;
            return null;
        }
    }

    /// <summary>
    /// REVIEW_1115 6번 외부 위협 1차 공통 고리 (사용자 결정 2026-11-15 · 11-24, CONNECT_1121 X1 · X4):
    /// - 방문 세력의 습격 요청(<see cref="ContactSystem.RaidOverride"/>)을 넘겨받아 단계를 정함 — 냉담 = 정찰, 적대 = 함대, 적대인데 함대를 몇 번 막아 냈으면 기함.
    ///   기함을 꺾으면 그 세력 습격이 한동안 멈춤.
    /// - 함선은 체력이 있다. 포격(유성우와 같은 판정 <see cref="MeteorShowerSystem.BeginRaid"/>)을 포탑이 격추할 때마다 반격으로 깎임 (기함 단계 = 기함).
    ///   함선을 모두 꺾으면 남은 포격도 멈춤. 포수 의자 · 비장의 카드는 <see cref="DamageShip"/> · <see cref="DamageFlagship"/>로 더 깎음.
    /// - 기함: 쉬었다 쏘기를 되풀이, 체력이 절반 아래면 침입 드론 한 번, 시간 안에 못 꺾으면 큰 포격 한 번 남기고 물러감.
    /// - 규모 = 정거장 크기(바깥에 드러난 모듈, <see cref="SizeScale"/>) × 방문 횟수 규모, 상한.
    /// - 규칙 <see cref="StationRule.FleetRaid"/>가 열려야 넘겨받음 (없으면 기존 습격 그대로). 판(서사판 7장 위기)은 <see cref="Start"/>로 바로 부름.
    /// </summary>
    public sealed class RaidFleetSystem : StationSystem
    {
        public const string SystemKey = "raidFleet";
        public override string Key => SystemKey;

        private const int FactionCount = 3;

        private readonly RaidFleetConfig _config;
        private readonly Func<float> _random01;
        private readonly List<RaidShip> _ships = new List<RaidShip>();
        private readonly int[] _fleetsHeld = new int[FactionCount];
        private readonly float[] _pausedUntil = new float[FactionCount];
        private int _killScore;
        private bool _bombarding;
        private bool _dronesSent;
        private float _gap;
        private float _scale = 1f;
        private float _hitScale = 1f;

        /// <summary>단계 · 함선 · 체력 · 시간이 바뀜 (화면).</summary>
        public event Action Changed;
        /// <summary>함선 하나가 꺾임.</summary>
        public event Action<RaidShip> ShipDestroyed;
        /// <summary>습격이 끝남 (단계, 까닭).</summary>
        public event Action<RaidStage, RaidOutcome> Ended;
        /// <summary>세부 전투: 기함 파츠 하나가 꺾임.</summary>
        public event Action<RaidPart> PartDestroyed;
        /// <summary>방어 편대가 한 번 공격함 (④ 바깥 표시 — 집중 목표 함선 번호, -1 = '노림' 규칙). 피해를 주기 직전 (대상이 아직 살아 있음).</summary>
        public event Action<int> SquadronFired;
        /// <summary>기함 일제 사격에 편대함 한 척을 잃음 (④ 바깥 표시 — 조선소 가동이 줄어 편대가 줄어든 것과 구분).</summary>
        public event Action SquadronShipLost;
        /// <summary>정예 기함의 방패 발생기가 되살아남 (⑥ 바깥 표시).</summary>
        public event Action<RaidPart> PartRevived;
        /// <summary>항성 프리즘이 빛줄기를 쏨 (⑥ 바깥 표시 — 쏜 모듈, 맞는 대상). 피해를 주기 직전.</summary>
        public event Action<ModuleInstance, CounterTarget> BeamFired;

        /// <summary>판이 정하는 습격 규모 배율 (⑥ 타이쿤판 엔드리스 단계). 정거장 크기 · 방문 배율과 그 상한 위에 곱함 (큰 정거장은 이미 상한이라 안에 넣으면 커지지 않음). null = 1.</summary>
        public Func<float> EndlessScale { get; set; }
        /// <summary>지금 오는 기함이 정예인지 (⑥ 타이쿤판 엔드리스 단계). null = 아님.</summary>
        public Func<bool> EliteFlagship { get; set; }

        public RaidFleetSystem(RaidFleetConfig config, Func<float> random01 = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            if (random01 == null)
            {
                var rng = new System.Random();
                random01 = () => (float)rng.NextDouble();
            }
            _random01 = random01;
        }

        public RaidFleetConfig Config => _config;
        /// <summary>규칙이 열렸는지 (방문 세력이 있어야 함).</summary>
        public bool Enabled => Sim.Contact != null && Sim.RuleOpen(StationRule.FleetRaid, false);

        public RaidStage Stage { get; private set; }
        public ContactFaction Faction { get; private set; }
        public string Source { get; private set; } = "";
        /// <summary>함선이 있는 쪽 (포격이 오는 쪽).</summary>
        public Vector3Int Direction { get; private set; }
        public IReadOnlyList<RaidShip> Ships => _ships;
        public bool Active => Stage != RaidStage.None;
        /// <summary>기함 단계: 물러가기까지 (초).</summary>
        public float TimeLeft { get; private set; }
        /// <summary>시작을 기다림 (유성우 · 다른 포격이 끝나면).</summary>
        public bool Pending => _pendingStage != RaidStage.None;

        public RaidShip Flagship
        {
            get
            {
                foreach (var s in _ships)
                    if (s.Class == RaidShipClass.Flagship)
                        return s;
                return null;
            }
        }

        public int AliveShips
        {
            get
            {
                int n = 0;
                foreach (var s in _ships)
                    if (s.Alive)
                        n++;
                return n;
            }
        }

        /// <summary>그 세력의 적대 함대를 막아 낸 횟수 (기함까지).</summary>
        public int FleetsHeld(ContactFaction f) => _fleetsHeld[(int)f];

        /// <summary>
        /// 외부 위협 2차 (CONNECT 12번, 2026-12-07): 함선 격추 누적 — 정찰선 · 함대 · 호위함 1, 기함 <see cref="RaidFleetConfig.FlagshipKillScore"/>.
        /// 판 내내 쌓이고 (기함을 잡아도 안 줄어듦) 저장됨. 방어 갈래 조건.
        /// </summary>
        public int KillScore => _killScore;

        // ---------------- 방어 갈래 (외부 위협 2차 ②, CONNECT 12번, 사용자 결정 2026-12-07) ----------------

        /// <summary>고른 방어 갈래 (None = 아직). 한 번 고르면 나머지는 닫힘 · 저장.</summary>
        public DefenseBranch Branch { get; private set; }

        /// <summary>방어 연구 레벨 (갈래 조건).</summary>
        public int DefenseLevel
        {
            get
            {
                var research = Sim.Research;
                return research != null ? research.GetLevel(research.Find(ResearchCategory.Defense)) : 0;
            }
        }

        /// <summary>격추 누적 조건을 채웠음 (세 갈래 모두 열림).</summary>
        public bool BranchKillsReached => _killScore >= _config.BranchKills;

        /// <summary>연계 연구 "근접 방어"를 마침 — 격추가 모자라도 반격형만 열림 (사용자 결정 2026-12-22, 설정이 비면 늘 아님).</summary>
        public bool CloseDefenseDone
        {
            get
            {
                var research = _config.CloseDefenseResearch;
                return research != null && Sim.ResearchExpansion != null && Sim.ResearchExpansion.IsActive(research);
            }
        }

        /// <summary>이 갈래를 고를 수 있음 = 아직 안 고름 + 방어 연구 레벨 + (격추 누적, 반격형은 근접 방어 연구로도).</summary>
        public bool CanChoose(DefenseBranch branch)
            => branch != DefenseBranch.None && Branch == DefenseBranch.None && DefenseLevel >= _config.BranchLevel
               && (BranchKillsReached || (branch == DefenseBranch.Counter && CloseDefenseDone));

        /// <summary>갈래를 하나라도 고를 수 있음 (반격형은 격추 · 근접 방어 두 길이라 가장 넓음).</summary>
        public bool CanChooseBranch => CanChoose(DefenseBranch.Counter);

        public bool ChooseBranch(DefenseBranch branch)
        {
            if (!CanChoose(branch))
                return false;
            Branch = branch;
            ApplyBranch();
            Sim.Report($"방어 갈래: {DefenseBranches.Name(branch)} · 나머지 갈래는 닫혔습니다", true);
            Changed?.Invoke();
            return true;
        }

        /// <summary>정거장 방어에 갈래 효과를 건다 (요격형 = 요격 확률 · 보호막형 = 실드 반경).</summary>
        private void ApplyBranch()
        {
            if (Sim.Defense == null)
                return;
            Sim.Defense.InterceptBonus = Branch == DefenseBranch.Intercept ? _config.BranchInterceptBonus : 0f;
            Sim.Defense.ShieldRadiusBonus = Branch == DefenseBranch.Shield ? _config.BranchShieldRadius : 0;
        }

        /// <summary>반격형: 방어 편대 피해 배율 (③).</summary>
        public float SquadronDamageMultiplier => Branch == DefenseBranch.Counter ? _config.BranchSquadronMultiplier : 1f;

        // ---------------- 방어 편대 (외부 위협 2차 ③, CONNECT 12번, 사용자 결정 2026-12-07) ----------------

        private int _squadron;
        private float _squadronRebuild = -1f;
        private float _squadronCooldown;
        private int _squadronFocus = -1;

        /// <summary>편대 규모 = 연계 연구 "방어 편대"가 켜져 있으면 가동 중인 조선소 (최대 3동) × 2척, 아니면 0.</summary>
        public int SquadronCapacity
        {
            get
            {
                var research = _config.SquadronResearch;
                var expansion = Sim.ResearchExpansion;
                if (research == null || expansion == null || !expansion.IsActive(research))
                    return 0;
                return Math.Min(expansion.RunningModuleCount(research), _config.SquadronMaxShipyards) * _config.SquadronShipsPerShipyard;
            }
        }

        /// <summary>지금 편대함 수.</summary>
        public int SquadronShips => Math.Min(_squadron, SquadronCapacity);

        /// <summary>다음 한 척까지 남은 초 (모자랄 때만, 아니면 0).</summary>
        public float SquadronRebuildLeft => _squadron < SquadronCapacity ? Math.Max(0f, _squadronRebuild) : 0f;

        /// <summary>플레이어가 고른 집중 목표 (함선 번호, -1 = '노림' 규칙).</summary>
        public int SquadronFocus => _squadronFocus >= 0 && _squadronFocus < _ships.Count && _ships[_squadronFocus].Alive ? _squadronFocus : -1;

        /// <summary>3D 목표 고리 · 습격 창에서 집중 목표를 고름 (살아 있는 함선만, 같은 것을 다시 고르면 '노림' 규칙으로).</summary>
        public bool SetSquadronFocus(int shipIndex)
        {
            if (!Active || shipIndex < 0 || shipIndex >= _ships.Count || !_ships[shipIndex].Alive)
                return false;
            _squadronFocus = _squadronFocus == shipIndex ? -1 : shipIndex;
            Changed?.Invoke();
            return true;
        }

        /// <summary>개발 메뉴 · 확인용: 편대를 규모만큼 바로 채움 (재건 시간 없이).</summary>
        public void DevFillSquadron()
        {
            _squadron = SquadronCapacity;
            _squadronRebuild = -1f;
            Changed?.Invoke();
        }

        /// <summary>개발 메뉴 · 확인용: 격추 점수를 정함 (갈래 카드 화면 확인 — 저장 값 그대로 씀).</summary>
        public void DevSetKillScore(int score)
        {
            _killScore = Math.Max(0, score);
            Changed?.Invoke();
        }

        /// <summary>개발 메뉴 · 확인용: 기함 일제 사격에 편대함 한 척을 잃은 것처럼 (주사위 없이 — 같은 길).</summary>
        public void DevLoseSquadronShip()
        {
            if (_squadron > 0)
                LoseSquadronShip();
        }

        private void LoseSquadronShip()
        {
            _squadron--;
            SquadronShipLost?.Invoke();
            Sim.Report("기함 일제 사격에 방어 편대함 한 척을 잃었습니다 · 조선소가 다시 만듭니다", false);
        }

        private void TickSquadron(float dt)
        {
            int cap = SquadronCapacity;
            if (_squadron > cap)
                _squadron = cap;
            if (_squadron < cap)
            {
                if (_squadronRebuild < 0f)
                    _squadronRebuild = _config.SquadronRebuildSeconds;
                _squadronRebuild -= dt;
                if (_squadronRebuild <= 0f)
                {
                    _squadron++;
                    _squadronRebuild = _squadron < cap ? _config.SquadronRebuildSeconds : -1f;
                    Changed?.Invoke();
                }
            }
            else
                _squadronRebuild = -1f;
            if (!Active || _squadron <= 0 || !_bombarding && Stage != RaidStage.Flagship)
                return;
            _squadronCooldown -= dt;
            if (_squadronCooldown > 0f)
                return;
            _squadronCooldown = _config.SquadronInterval;
            float damage = _squadron * _config.SquadronDamage * SquadronDamageMultiplier;
            if (damage <= 0f)
                return;
            int focus = SquadronFocus;
            SquadronFired?.Invoke(focus);
            if (focus < 0)
                HitByRule(damage);
            else if (_ships[focus].Class == RaidShipClass.Flagship)
                DamageFlagship(damage);
            else
                DamageShip(focus, damage);
        }

        /// <summary>반격형: 편대가 한 척이라도 있으면 침입 드론을 막음 (근접 방어).</summary>
        private bool SquadronBlocksDrones()
        {
            if (Branch != DefenseBranch.Counter || SquadronShips <= 0)
                return false;
            Sim.Report("방어 편대가 침입 드론을 막았습니다 (반격형 · 근접 방어)", false);
            return true;
        }

        /// <summary>포수 의자 사격 간격 (요격형 = 연사).</summary>
        public float GunnerCooldown(float baseCooldown) => Branch == DefenseBranch.Intercept ? Math.Min(baseCooldown, _config.BranchGunnerCooldown) : baseCooldown;

        /// <summary>포수 의자 피해 배율 (보호막형 = 관통).</summary>
        public float GunnerDamageScale => Branch == DefenseBranch.Shield ? _config.BranchGunnerPierce : 1f;

        /// <summary>반격형 포수 의자 (범위): 맞힌 함선 말고 살아 있는 다른 함선 하나에 피해의 일부.</summary>
        public void GunnerSplash(int hitIndex, float damage)
        {
            if (Branch != DefenseBranch.Counter || _config.BranchGunnerSplash <= 0f)
                return;
            for (int i = 0; i < _ships.Count; i++)
            {
                if (i != hitIndex && _ships[i].Alive && _ships[i].Class != RaidShipClass.Flagship)
                {
                    DamageShip(i, damage * _config.BranchGunnerSplash);
                    return;
                }
            }
        }

        /// <summary>그 세력 습격이 기함을 꺾여 멈춰 있는 동안 (남은 초, 0 = 아님).</summary>
        public float PausedFor(ContactFaction f) => Math.Max(0f, _pausedUntil[(int)f] - Sim.ElapsedSeconds);

        /// <summary>CONNECT X1 고리: 정거장 크기 배율 (null = 바깥에 드러난 모듈 수로 — 엔드리스 성장 비례 위협이 바꿀 수 있음).</summary>
        public Func<float> SizeScale { get; set; }

        // ---------------- 세부 전투 (사용자 결정 2026-11-28) ----------------

        /// <summary>호위함 손상 단계 · 기함 파츠 (설정에서 켬).</summary>
        public bool Detailed => _config.DetailedCombat;

        /// <summary>함선들의 포격 세기 (1 = 처음 그대로): 정찰 · 함대 = 살아 있는 함선의 손상 단계별 기여 평균, 기함 = 꺾인 주포만큼 ↓.</summary>
        public float FirepowerScale
        {
            get
            {
                if (!Active || !Detailed || _ships.Count == 0)
                    return 1f;
                if (Stage == RaidStage.Flagship)
                {
                    var f = Flagship;
                    if (f == null)
                        return 1f;
                    int down = 0;
                    foreach (var p in f.Parts)
                        if ((p.Kind == RaidPartKind.MainGunA || p.Kind == RaidPartKind.MainGunB) && !p.Alive)
                            down++;
                    return Math.Max(0f, 1f - _config.GunFirepowerLoss * down);
                }
                float sum = 0f;
                foreach (var s in _ships)
                    sum += Contribution(s);
                return sum / _ships.Count;
            }
        }

        private float Contribution(RaidShip s)
        {
            switch (s.DamageStage)
            {
                case 0: return 1f;
                case 1: return _config.DamagedFirepower;
                case 2: return _config.BurningFirepower;
                default: return 0f;
            }
        }

        /// <summary>기함 파츠가 살아 있는지 (세부 전투가 아니거나 기함이 없으면 false).</summary>
        public bool PartAlive(RaidPartKind kind)
        {
            var p = Flagship?.Part(kind);
            return p != null && p.Alive;
        }

        /// <summary>방패 발생기가 살아 있어 함교 피해가 줄어드는 중.</summary>
        public bool ShieldUp => Detailed && PartAlive(RaidPartKind.ShieldGen);

        private bool _engineReported;

        private void AddParts(RaidShip flagship)
        {
            flagship.Parts.Clear();
            foreach (RaidPartKind k in Enum.GetValues(typeof(RaidPartKind)))
            {
                if (k == RaidPartKind.Bridge)
                    continue;
                float hp = Math.Max(1f, flagship.MaxHp * _config.PartHpRatio(k) * (flagship.Elite ? _config.ElitePartHp : 1f));
                flagship.Parts.Add(new RaidPart { Kind = k, Hp = hp, MaxHp = hp });
            }
        }

        public static string PartName(RaidPartKind kind)
        {
            switch (kind)
            {
                case RaidPartKind.MainGunA: return "좌현 주포";
                case RaidPartKind.MainGunB: return "우현 주포";
                case RaidPartKind.ShieldGen: return "방패 발생기";
                case RaidPartKind.Hangar: return "격납고";
                case RaidPartKind.Engine: return "엔진";
                default: return "함교";
            }
        }

        /// <summary>기함 파츠를 겨냥해 깎음 (포수 의자). 함교 = 선체 (방패가 살아 있으면 줄어듦), 이미 꺾인 파츠면 함교로. 기함이 꺾였으면 true.</summary>
        public bool DamagePart(RaidPartKind kind, float amount)
        {
            var f = Flagship;
            if (f == null || amount <= 0f)
                return false;
            var p = kind == RaidPartKind.Bridge ? null : f.Part(kind);
            if (p == null || !p.Alive)
                return DamageHull(amount, false);
            p.Hp = Math.Max(0f, p.Hp - amount);
            if (!p.Alive)
            {
                if (p.Kind == RaidPartKind.ShieldGen && f.Elite && !f.ShieldRevived)
                    f.ShieldReviveLeft = _config.EliteShieldRevive;
                PartDestroyed?.Invoke(p);
                Sim.Report(PartDownText(p.Kind), true);
            }
            Changed?.Invoke();
            return false;
        }

        private string PartDownText(RaidPartKind kind)
        {
            switch (kind)
            {
                case RaidPartKind.MainGunA:
                case RaidPartKind.MainGunB: return $"{Source} 기함 {PartName(kind)}를 꺾었습니다 · 기함 포격 {FirepowerScale * 100f:0}%";
                case RaidPartKind.ShieldGen: return $"{Source} 기함 방패 발생기를 꺾었습니다 · 이제 함교에 피해가 그대로 들어갑니다{(Flagship != null && Flagship.ShieldReviveLeft > 0f ? $" (정예 · {Flagship.ShieldReviveLeft:0}초 뒤 되살아남)" : "")}";
                case RaidPartKind.Hangar: return $"{Source} 기함 격납고를 꺾었습니다 · 침입 드론을 보내지 못합니다";
                case RaidPartKind.Engine: return $"{Source} 기함 엔진을 꺾었습니다 · 기함이 물러가지 못합니다 (시간 제한 풀림)";
                default: return $"{Source} 기함 {PartName(kind)}를 꺾었습니다";
            }
        }

        /// <summary>정예 기함: 꺾인 방패 발생기가 시간이 지나면 한 번 되살아남 (⑥).</summary>
        private void TickElite(float dt)
        {
            var f = Flagship;
            if (f == null || !f.Alive || f.ShieldReviveLeft <= 0f)
                return;
            f.ShieldReviveLeft -= dt;
            if (f.ShieldReviveLeft > 0f)
                return;
            f.ShieldReviveLeft = 0f;
            f.ShieldRevived = true;
            var p = f.Part(RaidPartKind.ShieldGen);
            if (p == null || p.Alive)
                return;
            p.Hp = p.MaxHp;
            PartRevived?.Invoke(p);
            Sim.Report($"{Source} 정예 기함의 방패 발생기가 되살아났습니다 · 다시 꺾으면 끝", false);
        }

        /// <summary>
        /// 항성 프리즘 빛 반격 (⑥): 포탑 반격과 같은 '노림' 대상을 한 번 침. 파츠 무작위 차례면 살아 있는 파츠 하나 (모두 꺾였으면 함교).
        /// 쏠 대상이 없으면 false (쏘지 않음). 주사위는 쏠 때만 굴림 — 프리즘이 없는 판의 난수 순서는 그대로.
        /// </summary>
        public bool FireBeam(ModuleInstance from, float amount)
        {
            var target = CounterTargetNow;
            if (!Active || amount <= 0f || !target.Valid || target.Ship >= _ships.Count)
                return false;
            if (target.RandomPart)
            {
                int alive = 0;
                foreach (var p in _ships[target.Ship].Parts)
                    if (p.Alive)
                        alive++;
                int pick = alive > 0 ? Math.Min(alive - 1, (int)(_random01() * alive)) : 0;
                target.RandomPart = false;
                target.HasPart = true;
                target.Part = RaidPartKind.Bridge;
                foreach (var p in _ships[target.Ship].Parts)
                    if (p.Alive && pick-- == 0)
                        target.Part = p.Kind;
            }
            BeamFired?.Invoke(from, target);
            if (target.HasPart)
                DamagePart(target.Part, amount);
            else
                DamageShip(target.Ship, amount);
            return true;
        }

        /// <summary>함교(선체)를 깎음 — 방패 발생기가 살아 있으면 줄어듦 (궤도 포격은 무시). 기함이 꺾였으면 true.</summary>
        public bool DamageHull(float amount, bool ignoreShield)
        {
            var f = Flagship;
            if (f == null)
                return false;
            float factor = !ignoreShield && ShieldUp ? _config.ShieldHullFactor : 1f;
            return DamageShip(_ships.IndexOf(f), amount * factor);
        }

        protected override void OnAttached()
        {
            Sim.MeteorResolved += HandleResolved;
            if (Detailed && Sim.MeteorShower != null)
                Sim.MeteorShower.RaidHitScale = () => FirepowerScale; // 세부 전투일 때만 (꺼져 있으면 예전 그대로)
            if (Sim.Contact != null)
            {
                Sim.Contact.RaidOverride = HandleRequest;
                Sim.Contact.BoardingFinished += HandleBoardingFinished;
            }
            if (Sim.MeteorShower != null)
            {
                Sim.MeteorShower.RaidBlocker = () => ShieldTimeLeft > 0f ? "방주 방패" : null;
                Sim.MeteorShower.RaidFocus = () => StrikeCharging ? _launcher : null;
                Sim.MeteorShower.RaidFocusShare = _config.StrikeFocus;
            }
        }

        // ---------------- X1b 비장의 카드 ----------------

        private const string ShieldTag = "arkShield";
        private ModuleInstance _launcher;

        /// <summary>고른 비장의 카드 (None = 아직 안 고름).</summary>
        public TrumpCard Trump { get; private set; }
        public bool TrumpUsed { get; private set; }
        /// <summary>함대 습격이 열렸는데 아직 카드를 안 고름 (화면이 고르기 창을 띄움).</summary>
        public bool TrumpChoicePending => Enabled && Trump == TrumpCard.None;
        public float ShieldTimeLeft { get; private set; }
        public float StrikeTimeLeft { get; private set; }
        public bool StrikeCharging => StrikeTimeLeft > 0f && _launcher != null;
        public ModuleInstance Launcher => _launcher;

        /// <summary>비장의 카드를 고름 (한 번만).</summary>
        public bool ChooseTrump(TrumpCard card)
        {
            if (card == TrumpCard.None || Trump != TrumpCard.None)
                return false;
            Trump = card;
            Sim.Report($"비장의 카드: {TrumpName(card)} · 한 판에 한 번 쓸 수 있습니다", true);
            Changed?.Invoke();
            return true;
        }

        public static string TrumpName(TrumpCard card) => card == TrumpCard.ArkShield ? "방주 방패" : card == TrumpCard.OrbitalStrike ? "궤도 포격" : "-";

        /// <summary>지금 쓸 수 있는지 (안 되면 까닭).</summary>
        public bool CanUseTrump(out string reason)
        {
            reason = null;
            if (Trump == TrumpCard.None)
                reason = "아직 고르지 않았습니다";
            else if (TrumpUsed)
                reason = "이미 썼습니다";
            else if (!Active)
                reason = "습격 중에만";
            else if (Trump == TrumpCard.OrbitalStrike && Stage != RaidStage.Flagship)
                reason = "기함에게만";
            return reason == null;
        }

        /// <summary>방주 방패를 켬: 한동안 포격을 모두 막고, 코어의 발생기로 침입 드론이 들어옴 (못 끄면 방패가 바로 꺼짐).</summary>
        public bool UseArkShield()
        {
            if (Trump != TrumpCard.ArkShield || !CanUseTrump(out _))
                return false;
            TrumpUsed = true;
            ShieldTimeLeft = _config.ShieldSeconds;
            Sim.Report($"방주 방패를 펼쳤습니다 · {ShieldTimeLeft:0}초 동안 포격을 모두 막습니다 · 코어의 발생기로 침입 드론이 들어옵니다", true);
            Sim.Contact?.BeginBoardingAt(Sim.Core, _config.ShieldDrones, _config.ShieldDroneSeconds, Source, ShieldTag);
            Changed?.Invoke();
            return true;
        }

        /// <summary>궤도 포격 충전 시작: 바깥에 드러난 가동 중인 모듈 하나를 발사대로 (그동안 포격이 몰림 · 파손되면 실패).</summary>
        public bool UseOrbitalStrike(ModuleInstance launcher)
        {
            if (Trump != TrumpCard.OrbitalStrike || !CanUseTrump(out _) || !CanLaunchFrom(launcher))
                return false;
            TrumpUsed = true;
            _launcher = launcher;
            StrikeTimeLeft = _config.StrikeCharge;
            Sim.Report($"궤도 포격 충전 · {launcher.Data?.DisplayName ?? "모듈"} · {StrikeTimeLeft:0}초 동안 지키세요 (포격이 몰립니다)", true);
            Changed?.Invoke();
            return true;
        }

        /// <summary>발사대가 될 수 있는 모듈 (코어가 아닌, 바깥에 드러난 가동 중인 모듈).</summary>
        public bool CanLaunchFrom(ModuleInstance m) =>
            m != null && m != Sim.Core && Sim.Connectivity.IsActive(m) && !Sim.Damage.IsDamaged(m) && DamageSystem.IsExterior(Sim.Grid, m);

        private void HandleBoardingFinished(string tag, bool cleared)
        {
            if (tag != ShieldTag || ShieldTimeLeft <= 0f)
                return;
            if (cleared)
                Sim.Report("발생기의 침입 드론을 모두 껐습니다 · 방주 방패가 그대로 이어집니다", true);
            else
            {
                ShieldTimeLeft = 0f;
                Sim.Report("발생기를 지키지 못해 방주 방패가 꺼졌습니다", false);
            }
            Changed?.Invoke();
        }

        private void TickTrump(float dt)
        {
            if (ShieldTimeLeft > 0f)
            {
                ShieldTimeLeft = Math.Max(0f, ShieldTimeLeft - dt);
                if (ShieldTimeLeft <= 0f)
                    Sim.Report("방주 방패가 꺼졌습니다", true);
            }
            if (StrikeTimeLeft <= 0f || _launcher == null)
                return;
            if (!Sim.Grid.TryGetModule(_launcher.Origin, out var still) || still != _launcher || Sim.Damage.IsDamaged(_launcher))
            {
                Sim.Report("발사대가 파손되어 궤도 포격이 실패했습니다", false);
                StrikeTimeLeft = 0f;
                _launcher = null;
                Changed?.Invoke();
                return;
            }
            StrikeTimeLeft -= dt;
            if (StrikeTimeLeft > 0f)
                return;
            StrikeTimeLeft = 0f;
            _launcher = null;
            var f = Flagship;
            if (f == null)
                return;
            Sim.Report($"궤도 포격 발사 · 기함 체력 -{f.MaxHp * _config.StrikeDamage:0}", true);
            if (Detailed)
                DamageHull(f.MaxHp * _config.StrikeDamage, true); // 세부 전투: 방패 발생기를 뚫고 함교에
            else
                DamageFlagship(f.MaxHp * _config.StrikeDamage);
        }

        // ---------------- 요청 → 단계 ----------------

        private bool HandleRequest(ContactSystem.RaidRequest r)
        {
            if (!Enabled)
                return false;
            string name = ContactConfig.FactionName(r.Faction);
            if (Active || Pending)
            {
                Sim.Report($"{name} 함선이 물러납니다 (이미 습격 중)", true);
                return true;
            }
            if (PausedFor(r.Faction) > 0f)
            {
                Sim.Report($"{name}: 기함을 잃은 뒤라 함선이 다가오지 못합니다", true);
                return true;
            }
            var stage = StageFor(r.Faction, r.Tier);
            Start(stage, r.Faction, r.Source, r.Scale, r.Guard ? Sim.Contact.Config.GuardDefense : 1f);
            return true;
        }

        /// <summary>평판 단계 + 막아 낸 횟수로 정하는 단계.</summary>
        public RaidStage StageFor(ContactFaction f, ReputationTier tier)
        {
            if (tier != ReputationTier.Hostile)
                return RaidStage.Scout;
            return _fleetsHeld[(int)f] >= _config.FleetsToFlagship ? RaidStage.Flagship : RaidStage.Fleet;
        }

        private RaidStage _pendingStage;
        private ContactFaction _pendingFaction;
        private string _pendingSource = "";
        private float _pendingVisitScale = 1f;
        private float _pendingDefense = 1f;

        /// <summary>
        /// 습격 시작 (판이 바로 부를 때도 — 서사판 7장 위기 = 기함). 유성우 · 다른 포격이 진행 중이면 끝난 뒤 시작.
        /// <paramref name="visitScale"/> = 방문 횟수 규모, <paramref name="defense"/> = 경계 태세 배율 (탄 수).
        /// </summary>
        public void Start(RaidStage stage, ContactFaction faction, string source, float visitScale = 1f, float defense = 1f)
        {
            if (stage == RaidStage.None || Active)
                return;
            _pendingStage = stage;
            _pendingFaction = faction;
            _pendingSource = string.IsNullOrEmpty(source) ? ContactConfig.FactionName(faction) : source;
            _pendingVisitScale = Math.Max(0.1f, visitScale);
            _pendingDefense = Math.Max(0.1f, defense);
            TryStartPending();
        }

        private void TryStartPending()
        {
            if (_pendingStage == RaidStage.None || Active || Sim.MeteorShower == null || Sim.MeteorShower.Active)
                return;
            Stage = _pendingStage;
            Faction = _pendingFaction;
            Source = _pendingSource;
            _pendingStage = RaidStage.None;
            _scale = Math.Min(_config.TotalScaleMax, CurrentSizeScale() * _pendingVisitScale) * Math.Max(1f, EndlessScale?.Invoke() ?? 1f);
            _hitScale = _scale * _pendingDefense;
            _dronesSent = false;
            _engineReported = false;
            _gap = 0f;
            Direction = Vector3Int.zero; // 첫 포격이 정함
            _ships.Clear();
            switch (Stage)
            {
                case RaidStage.Scout:
                    AddShips(RaidShipClass.Scout, _config.ScoutShips, _config.ScoutHp);
                    Bombard(_config.ScoutWaves, _config.ScoutHits, "정찰선 포격");
                    break;
                case RaidStage.Fleet:
                    AddShips(RaidShipClass.Escort, _config.FleetShips, _config.FleetHp);
                    Bombard(_config.FleetWaves, _config.FleetHits, "함대 포격");
                    break;
                default:
                    AddShips(RaidShipClass.Escort, _config.FlagshipEscorts, _config.FleetHp);
                    AddShips(RaidShipClass.Flagship, 1, _config.FlagshipHp);
                    Flagship.Elite = EliteFlagship != null && EliteFlagship();
                    if (Detailed)
                        AddParts(Flagship);
                    TimeLeft = _config.FlagshipSeconds;
                    Bombard(_config.VolleyWaves, _config.VolleyHits, "기함 포격");
                    break;
            }
            Sim.Report(StageText(), false);
            Changed?.Invoke();
        }

        private string StageText()
        {
            switch (Stage)
            {
                case RaidStage.Scout: return $"{Source} 정찰선 {_ships.Count}척이 {MeteorShowerSystem.DirectionName(Direction)}에 나타났습니다 · 포탑이 격추할 때마다 반격합니다";
                case RaidStage.Fleet: return $"{Source} 함대 {_ships.Count}척이 {MeteorShowerSystem.DirectionName(Direction)}에 나타났습니다 · 포격이 끝나면 침입 드론을 보냅니다";
                default: return $"{Source} {(Flagship != null && Flagship.Elite ? "정예 기함" : "기함")}이 {MeteorShowerSystem.DirectionName(Direction)}에 나타났습니다 · {TimeLeft / 60f:0.#}분 안에 꺾지 못하면 큰 포격을 남기고 물러갑니다";
            }
        }

        private void AddShips(RaidShipClass cls, int count, float hp)
        {
            float max = Math.Max(1f, hp * _config.HpScale(_scale)); // 2026-12-02: 체력은 규모 배율의 몫만 (기본 1 = 전과 같음)
            for (int i = 0; i < count; i++)
                _ships.Add(new RaidShip { Class = cls, Hp = max, MaxHp = max });
        }

        private void Bombard(int waves, int hits, string label)
        {
            if (Stage == RaidStage.Flagship && _squadron > 0 && _random01() < _config.SquadronLossChance) // ③ 기함 일제 사격 = 편대함을 잃을 수 있음 (편대가 있을 때만 주사위)
                LoseSquadronShip();
            var shower = Sim.MeteorShower;
            int h = Math.Max(1, (int)Math.Ceiling(hits * _hitScale));
            // 같은 함대는 같은 쪽에서 — 첫 포격이 방향을 정하고, 다음부터는 그 방향
            _bombarding = shower.BeginRaid(_config.Warning, waves, h, Source, label, toward: Direction);
            if (_bombarding)
                Direction = shower.Direction;
        }

        private float CurrentSizeScale()
        {
            if (SizeScale != null)
                return Math.Max(1f, SizeScale());
            int exterior = 0;
            foreach (var m in Sim.Grid.Modules)
                if (m != Sim.Core && DamageSystem.IsExterior(Sim.Grid, m))
                    exterior++;
            return _config.SizeScale(exterior);
        }

        // ---------------- 진행 ----------------

        public override void Tick(float dt)
        {
            if (Sim.Session.IsGameOver)
                return;
            if (dt > 0f)
            {
                TickTrump(dt);
                TickSquadron(dt);
            }
            if (!Active)
            {
                TryStartPending();
                return;
            }
            if (dt <= 0f)
                return;
            var shower = Sim.MeteorShower;
            bool showerDone = _bombarding && !shower.Active;
            if (showerDone)
                _bombarding = false;
            switch (Stage)
            {
                case RaidStage.Scout:
                case RaidStage.Fleet:
                    if (!showerDone)
                        break;
                    if (Stage == RaidStage.Fleet && !_dronesSent && AliveShips > 0)
                    {
                        _dronesSent = true;
                        if (!SquadronBlocksDrones())
                            Sim.Contact?.BeginBoardingRaid(Math.Max(1, (int)Math.Round(_config.FleetDrones * _hitScale)), _config.DroneSeconds, _scale, Source);
                    }
                    End(RaidOutcome.Withdrew);
                    break;
                default:
                    TickElite(dt);
                    bool stranded = Detailed && Flagship != null && Flagship.Part(RaidPartKind.Engine) is RaidPart engine && !engine.Alive;
                    if (!stranded)
                        TimeLeft -= dt; // 세부 전투: 엔진이 꺾이면 물러가지 못함 (시간 제한 풀림)
                    else if (!_engineReported)
                        _engineReported = true;
                    if (TimeLeft <= 0f)
                    {
                        Retreat();
                        break;
                    }
                    if (!_dronesSent && Detailed && Flagship != null && !PartAlive(RaidPartKind.Hangar))
                        _dronesSent = true; // 격납고가 꺾이면 드론 없음
                    if (!_dronesSent && Flagship != null && Flagship.Hp <= Flagship.MaxHp * 0.5f && Sim.Contact != null && !Sim.Contact.Boarding)
                    {
                        _dronesSent = true;
                        if (!SquadronBlocksDrones())
                            Sim.Contact.BeginBoardingRaid(Math.Max(1, (int)Math.Round(_config.FlagshipDrones * _hitScale)), _config.DroneSeconds, _scale, Source);
                    }
                    if (!_bombarding)
                    {
                        _gap -= dt;
                        if (_gap <= 0f && !shower.Active)
                        {
                            Bombard(_config.VolleyWaves, _config.VolleyHits, "기함 포격");
                            _gap = _config.VolleyGap;
                        }
                    }
                    else if (showerDone)
                        _gap = _config.VolleyGap;
                    Changed?.Invoke();
                    break;
            }
        }

        private void Retreat()
        {
            var shower = Sim.MeteorShower;
            if (_bombarding)
                shower.EndRaid();
            _bombarding = false;
            // 물러가며 큰 포격 한 번 (예보를 짧게)
            shower.BeginRaid(Math.Min(10f, _config.Warning), 1, Math.Max(1, (int)Math.Ceiling(_config.RetreatHits * _hitScale)), Source, "기함 마지막 포격", toward: Direction);
            End(RaidOutcome.Retreated);
        }

        // ---------------- 반격 · 피해 ----------------

        /// <summary>
        /// 연구 화면 ⑩-7: 포탑 반격이 지금 노리는 대상 (보이기 — 포탑 정보 창 · 습격 창 "노림" 줄). 요격 교범 전 = 기본 순서 (아래 반격과 같은 대상, 기함 세부 전투는 "파츠 무작위").
        /// </summary>
        public CounterTarget CounterTargetNow => DefensePriority.CounterTargetFor(Stage, _ships, Detailed, DefensePriority.ActiveRule(Sim));

        /// <summary>
        /// 습격 포격을 포탑이 격추하면 반격 (기함 단계 = 기함, 아니면 살아 있는 첫 함선).
        /// 연구 화면 ⑩-7 요격 교범: 고른 규칙이 대상을 정함 (<see cref="DefensePriority.CounterTargetFor"/> — 큰 것 먼저 · 기함 파츠 먼저는 기함 파츠를 무작위 없이 겨눔).
        /// 요격 교범 전 = 아래 기본 길 그대로 (난수 순서 포함).
        /// </summary>
        private void HandleResolved(MeteorFlight flight)
        {
            if (!Active || !_bombarding || !Sim.MeteorShower.IsRaid || _config.CounterDamage <= 0f)
                return;
            float amount;
            if (flight.InterceptedAt != null)
                amount = _config.CounterDamage * (Branch == DefenseBranch.Intercept ? _config.BranchCounterMultiplier : 1f); // 방어 갈래 요격형 = 반격 ×2
            else if (Branch == DefenseBranch.Shield && flight.DeflectedBy != null && _random01() < _config.BranchReflectChance)
                amount = _config.CounterDamage; // 방어 갈래 보호막형 = 실드가 빗겨낸 포탄이 되튐 (주사위는 보호막형일 때만)
            else
                return;
            HitByRule(amount);
        }

        /// <summary>'노림' 규칙 (요격 교범) 대상 → 없으면 기함 · 첫 함선 (반격 · 편대 공통).</summary>
        private void HitByRule(float amount)
        {
            var rule = DefensePriority.ActiveRule(Sim);
            if (rule != null)
            {
                var target = DefensePriority.CounterTargetFor(Stage, _ships, Detailed, rule);
                if (!target.Valid)
                    return;
                if (target.RandomPart)
                    DamageFlagship(amount); // 거주 쪽 먼저 = 기함은 기본 (파츠 무작위 · 같은 난수)
                else if (target.HasPart)
                    DamagePart(target.Part, amount); // 함교 = 선체 (방패 발생기가 살아 있으면 줄어듦)
                else
                    DamageShip(target.Ship, amount);
                return;
            }
            if (Stage == RaidStage.Flagship)
                DamageFlagship(amount);
            else
                DamageShip(FirstAlive(), amount);
        }

        private int FirstAlive()
        {
            for (int i = 0; i < _ships.Count; i++)
                if (_ships[i].Alive && _ships[i].Class != RaidShipClass.Flagship)
                    return i;
            return -1;
        }

        /// <summary>함선 하나를 깎음 (포수 의자 등). 꺾였으면 true.</summary>
        public bool DamageShip(int index, float amount)
        {
            if (!Active || index < 0 || index >= _ships.Count || amount <= 0f)
                return false;
            var s = _ships[index];
            if (!s.Alive)
                return false;
            s.Hp = Math.Max(0f, s.Hp - amount);
            Changed?.Invoke();
            if (s.Alive)
                return false;
            _killScore += s.Class == RaidShipClass.Flagship ? _config.FlagshipKillScore + (s.Elite ? _config.EliteKillBonus : 0) : 1;
            ShipDestroyed?.Invoke(s);
            if (s.Class == RaidShipClass.Flagship)
            {
                Sim.Report($"{Source} 기함을 꺾었습니다 · 남은 함선이 물러갑니다", true);
                End(RaidOutcome.Defeated);
            }
            else if (Stage != RaidStage.Flagship && AliveShips == 0)
            {
                Sim.Report($"{Source} 함선을 모두 꺾었습니다 · 포격이 멈췄습니다", true);
                End(RaidOutcome.Defeated);
            }
            return true;
        }

        /// <summary>
        /// 기함을 깎음 (반격 · 비장의 카드). 기함 단계가 아니면 false.
        /// 세부 전투: 살아 있는 파츠에 맞을 확률만큼 그 파츠, 나머지는 함교 (방패 발생기가 살아 있으면 줄어듦).
        /// </summary>
        public bool DamageFlagship(float amount)
        {
            var f = Flagship;
            if (f == null)
                return false;
            if (!Detailed)
                return DamageShip(_ships.IndexOf(f), amount);
            int alive = 0;
            foreach (var p in f.Parts)
                if (p.Alive)
                    alive++;
            if (alive > 0 && _random01() < _config.PartHitChance)
            {
                int pick = (int)(_random01() * alive);
                foreach (var p in f.Parts)
                {
                    if (!p.Alive)
                        continue;
                    if (pick-- == 0)
                        return DamagePart(p.Kind, amount);
                }
            }
            return DamageHull(amount, false);
        }

        // ---------------- 끝 ----------------

        private void End(RaidOutcome outcome)
        {
            _squadronFocus = -1;
            _squadronCooldown = 0f;
            var stage = Stage;
            if (_bombarding && outcome != RaidOutcome.Retreated)
                Sim.MeteorShower.EndRaid();
            _bombarding = false;
            int f = (int)Faction;
            if (stage == RaidStage.Fleet)
                _fleetsHeld[f]++; // 함대 습격을 끝까지 버팀 (꺾었든 물러갔든)
            if (stage == RaidStage.Flagship && outcome == RaidOutcome.Defeated)
            {
                _fleetsHeld[f] = 0;
                _pausedUntil[f] = Sim.ElapsedSeconds + _config.FlagshipPause;
            }
            if (outcome == RaidOutcome.Withdrew)
                Sim.Report($"{Source} 함선 {AliveShips}척이 물러갔습니다", true);
            if (StrikeCharging) // 쏠 기함이 없어짐 (카드는 쓴 것으로)
            {
                StrikeTimeLeft = 0f;
                _launcher = null;
            }
            Stage = RaidStage.None;
            _ships.Clear();
            TimeLeft = 0f;
            Ended?.Invoke(stage, outcome);
            Changed?.Invoke();
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public int Stage;
            public int Faction;
            public string Source = "";
            public Vector3Int Direction;
            public List<RaidShip> Ships = new List<RaidShip>();
            public float TimeLeft;
            public bool Bombarding;
            public bool DronesSent;
            public float Gap;
            public float Scale = 1f;
            public float HitScale = 1f;
            public int[] FleetsHeld = new int[FactionCount];
            public float[] PausedUntil = new float[FactionCount];
            public int PendingStage;
            public int PendingFaction;
            public string PendingSource = "";
            public float PendingVisitScale = 1f;
            public float PendingDefense = 1f;
            public int Trump;
            public bool TrumpUsed;
            public float Shield;
            public float Strike;
            public int Launcher = -1;
            public int KillScore;
            public int Branch;
            public int Squadron;
            public float SquadronRebuild = -1f;
            public int SquadronFocus = -1;
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            bool any = Active || Pending || Trump != TrumpCard.None || _killScore > 0 || Branch != DefenseBranch.None || _squadron > 0 || _squadronRebuild >= 0f;
            for (int i = 0; i < FactionCount && !any; i++)
                any = _fleetsHeld[i] > 0 || _pausedUntil[i] > 0f;
            if (!any)
                return null;
            return JsonUtility.ToJson(new State
            {
                Stage = (int)Stage, Faction = (int)Faction, Source = Source, Direction = Direction, Ships = new List<RaidShip>(_ships),
                TimeLeft = TimeLeft, Bombarding = _bombarding, DronesSent = _dronesSent, Gap = _gap, Scale = _scale, HitScale = _hitScale,
                FleetsHeld = (int[])_fleetsHeld.Clone(), PausedUntil = (float[])_pausedUntil.Clone(),
                PendingStage = (int)_pendingStage, PendingFaction = (int)_pendingFaction, PendingSource = _pendingSource,
                PendingVisitScale = _pendingVisitScale, PendingDefense = _pendingDefense,
                Trump = (int)Trump, TrumpUsed = TrumpUsed, Shield = ShieldTimeLeft, Strike = StrikeTimeLeft,
                Launcher = _launcher != null ? indexOf(_launcher) : -1,
                KillScore = _killScore,
                Branch = (int)Branch,
                Squadron = _squadron, SquadronRebuild = _squadronRebuild, SquadronFocus = _squadronFocus,
            });
        }

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            if (string.IsNullOrEmpty(state))
                return;
            var s = JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            Stage = (RaidStage)s.Stage;
            Faction = (ContactFaction)s.Faction;
            Source = s.Source ?? "";
            Direction = s.Direction;
            _ships.Clear();
            if (s.Ships != null)
                _ships.AddRange(s.Ships);
            TimeLeft = s.TimeLeft;
            _bombarding = s.Bombarding;
            _dronesSent = s.DronesSent;
            _gap = s.Gap;
            _scale = s.Scale > 0f ? s.Scale : 1f;
            _hitScale = s.HitScale > 0f ? s.HitScale : 1f;
            for (int i = 0; i < FactionCount; i++)
            {
                _fleetsHeld[i] = s.FleetsHeld != null && i < s.FleetsHeld.Length ? s.FleetsHeld[i] : 0;
                _pausedUntil[i] = s.PausedUntil != null && i < s.PausedUntil.Length ? s.PausedUntil[i] : 0f;
            }
            _pendingStage = (RaidStage)s.PendingStage;
            _pendingFaction = (ContactFaction)s.PendingFaction;
            _pendingSource = s.PendingSource ?? "";
            _pendingVisitScale = s.PendingVisitScale > 0f ? s.PendingVisitScale : 1f;
            _pendingDefense = s.PendingDefense > 0f ? s.PendingDefense : 1f;
            Trump = (TrumpCard)Mathf.Clamp(s.Trump, 0, 2);
            TrumpUsed = s.TrumpUsed;
            ShieldTimeLeft = Math.Max(0f, s.Shield);
            _launcher = s.Launcher >= 0 ? moduleAt(s.Launcher) : null;
            StrikeTimeLeft = _launcher != null ? Math.Max(0f, s.Strike) : 0f;
            _killScore = Math.Max(0, s.KillScore);
            Branch = (DefenseBranch)Mathf.Clamp(s.Branch, 0, 3);
            ApplyBranch();
            _squadron = Math.Max(0, s.Squadron);
            _squadronRebuild = s.SquadronRebuild;
            _squadronFocus = s.SquadronFocus;
            Changed?.Invoke();
        }
    }
}
