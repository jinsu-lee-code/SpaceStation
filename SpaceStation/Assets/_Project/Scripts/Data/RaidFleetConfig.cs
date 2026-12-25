using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>기함 파츠 (세부 전투, 사용자 결정 2026-11-28).</summary>
    public enum RaidPartKind
    {
        /// <summary>주포 — 꺾일 때마다 기함 포격 파 크기 ↓.</summary>
        MainGunA,
        MainGunB,
        /// <summary>방패 발생기 — 살아 있는 동안 함교 피해 ↓.</summary>
        ShieldGen,
        /// <summary>격납고 — 침입 드론 발사 (꺾으면 드론 없음).</summary>
        Hangar,
        /// <summary>엔진 — 꺾으면 물러가지 못함 (시간 제한이 풀림).</summary>
        Engine,
        /// <summary>함교 — 마지막 핵심 (= 기함 체력, 0이면 꺾임).</summary>
        Bridge,
    }

    /// <summary>
    /// REVIEW_1115 6번 외부 위협 1차 (사용자 결정 2026-11-15 · 11-24, CONNECT_1121 X1 · X4) — 단계형 습격 값 (가안, 측정으로 정함).
    /// 정찰(냉담) → 함대(적대) → 기함(적대인데 함대를 몇 번 막아 냄). 함선은 체력이 있고, 포탑 격추마다 반격으로 깎임.
    /// 한 단계 안의 규모 = 정거장 크기(바깥에 드러난 모듈) × 방문 횟수 규모, 합쳐서 상한.
    /// <see cref="ContactConfig.Fleet"/>가 가리키고, 규칙 <see cref="StationRule.FleetRaid"/>가 열려야 동작 (규칙을 정하는 쪽이 없으면 닫힘 — 기존 습격 그대로).
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Raid Fleet Config", fileName = "RaidFleetConfig")]
    public sealed class RaidFleetConfig : ScriptableObject
    {
        [Header("단계 오름")]
        [Tooltip("적대 세력의 함대를 이만큼 막아 내면 다음은 기함")]
        [SerializeField, Min(1)] private int _fleetsToFlagship = 2;
        [Tooltip("기함을 꺾으면 그 세력 습격이 이 시간(초) 동안 멈춤")]
        [SerializeField, Min(0f)] private float _flagshipPause = 1200f;
        [Header("격추 누적 (외부 위협 2차, 2026-12-07)")]
        [Tooltip("함선 격추 누적에 더하는 값: 정찰선 · 함대 · 호위함 = 1, 기함 = 이 값 (방어 갈래 조건)")]
        [SerializeField, Min(1)] private int _flagshipKillScore = 5;

        [Header("정예 기함 (외부 위협 2차 ⑥, 사용자 결정 2026-12-22 — 언제 나오는지는 판이 정함: 타이쿤판 = 엔드리스 단계)")]
        [Tooltip("파츠 체력 배율 (함교는 그대로)")]
        [SerializeField, Min(1f)] private float _elitePartHp = 1.5f;
        [Tooltip("방패 발생기가 꺾이고 이 초 뒤 한 번 되살아남 (0 = 되살아나지 않음)")]
        [SerializeField, Min(0f)] private float _eliteShieldRevive = 90f;
        [Tooltip("꺾으면 격추 점수에 더함")]
        [SerializeField, Min(0)] private int _eliteKillBonus = 5;
        [Header("방어 갈래 (외부 위협 2차 ②, 사용자 결정 2026-12-07)")]
        [Tooltip("갈래를 고를 수 있는 방어 연구 레벨 (방어 줄기 끝)")]
        [SerializeField, Min(0)] private int _branchLevel = 8;
        [Tooltip("갈래를 고를 수 있는 함선 격추 누적")]
        [SerializeField, Min(0)] private int _branchKills = 12;
        [Tooltip("이 연계 연구 (근접 방어)를 마치면 격추 누적이 모자라도 반격형을 고를 수 있음 (비우면 격추로만)")]
        [SerializeField] private LinkedResearchData _closeDefenseResearch;
        [Tooltip("요격형: 포탑 요격 확률 더하기 (포탑이 덮는 곳만, 상한 그대로)")]
        [SerializeField, Range(0f, 1f)] private float _branchInterceptBonus = 0.15f;
        [Tooltip("요격형: 요격한 포탄의 반격 피해 배율")]
        [SerializeField, Min(1f)] private float _branchCounterMultiplier = 2f;
        [Tooltip("보호막형: 실드가 빗겨낸 습격 포탄이 함선에 되튈 확률 (반격 피해 1)")]
        [SerializeField, Range(0f, 1f)] private float _branchReflectChance = 0.3f;
        [Tooltip("보호막형: 실드 반경 더하기 (칸)")]
        [SerializeField, Min(0)] private int _branchShieldRadius = 1;
        [Tooltip("반격형: 방어 편대 피해 배율")]
        [SerializeField, Min(1f)] private float _branchSquadronMultiplier = 1.5f;
        [Tooltip("요격형 포수 의자: 사격 간격 (초, 연사)")]
        [SerializeField, Min(0.05f)] private float _branchGunnerCooldown = 0.4f;
        [Tooltip("보호막형 포수 의자: 피해 배율 (관통)")]
        [SerializeField, Min(1f)] private float _branchGunnerPierce = 1.5f;
        [Tooltip("반격형 포수 의자: 다른 함선 하나에 주는 몫 (범위)")]
        [SerializeField, Range(0f, 1f)] private float _branchGunnerSplash = 0.5f;
        [Header("방어 편대 (외부 위협 2차 ③, 사용자 결정 2026-12-07)")]
        [Tooltip("편대를 여는 연계 연구 (조선소 계통 — 비우면 편대 없음)")]
        [SerializeField] private LinkedResearchData _squadronResearch;
        [Tooltip("가동 중인 조선소 1동마다 편대함 수")]
        [SerializeField, Min(0)] private int _squadronShipsPerShipyard = 2;
        [Tooltip("편대 규모에 세는 조선소 최대 수")]
        [SerializeField, Min(0)] private int _squadronMaxShipyards = 3;
        [Tooltip("편대함 한 척이 공격마다 주는 피해")]
        [SerializeField, Min(0f)] private float _squadronDamage = 0.5f;
        [Tooltip("편대 공격 간격 (초)")]
        [SerializeField, Min(0.1f)] private float _squadronInterval = 2f;
        [Tooltip("기함 일제 사격마다 편대함 한 척을 잃을 확률")]
        [SerializeField, Range(0f, 1f)] private float _squadronLossChance = 0.25f;
        [Tooltip("모자란 편대함 한 척을 다시 만드는 시간 (초, 습격 밖에서도)")]
        [SerializeField, Min(1f)] private float _squadronRebuildSeconds = 160f;
        [Tooltip("포격 예보 (초)")]
        [SerializeField, Min(1f)] private float _warning = 30f;

        [Header("정찰 (냉담)")]
        [SerializeField, Min(1)] private int _scoutShips = 2;
        [SerializeField, Min(1f)] private float _scoutHp = 3f;
        [SerializeField, Min(1)] private int _scoutWaves = 1;
        [SerializeField, Min(1)] private int _scoutHits = 3;

        [Header("함대 (적대)")]
        [SerializeField, Min(1)] private int _fleetShips = 4;
        [SerializeField, Min(1f)] private float _fleetHp = 4f;
        [SerializeField, Min(1)] private int _fleetWaves = 2;
        [SerializeField, Min(1)] private int _fleetHits = 4;
        [Tooltip("포격이 끝나고 남은 함선이 보내는 침입 드론 (0 = 없음)")]
        [SerializeField, Min(0)] private int _fleetDrones = 2;

        [Header("기함")]
        [SerializeField, Min(1f)] private float _flagshipHp = 40f;
        [SerializeField, Min(0)] private int _flagshipEscorts = 2;
        [Tooltip("한 번 쏠 때 파 수 · 한 파 탄 수 · 다음 쏘기까지 쉬는 시간 (초)")]
        [SerializeField, Min(1)] private int _volleyWaves = 2;
        [SerializeField, Min(1)] private int _volleyHits = 5;
        [SerializeField, Min(1f)] private float _volleyGap = 30f;
        [Tooltip("이 시간(초) 안에 못 꺾으면 물러가며 큰 포격 한 번")]
        [SerializeField, Min(10f)] private float _flagshipSeconds = 420f;
        [SerializeField, Min(1)] private int _retreatHits = 10;
        [Tooltip("체력이 절반 아래로 떨어지면 한 번 보내는 침입 드론 (0 = 없음)")]
        [SerializeField, Min(0)] private int _flagshipDrones = 3;

        [Header("반격 · 침입")]
        [Tooltip("습격 포격을 포탑이 격추할 때마다 함선 체력 감소 (기함 단계 = 기함)")]
        [SerializeField, Min(0f)] private float _counterDamage = 1f;
        [Tooltip("침입 드론 제한 시간 (초)")]
        [SerializeField, Min(10f)] private float _droneSeconds = 150f;

        [Header("비장의 카드 (X1b, 사용자 결정 2026-11-24 — 함대 습격이 열릴 때 하나를 골라 한 판에 한 번)")]
        [Tooltip("방주 방패: 켜져 있는 동안 습격 포격을 모두 막음 (초)")]
        [SerializeField, Min(1f)] private float _shieldSeconds = 45f;
        [Tooltip("방패를 켜면 코어의 발생기로 들어오는 침입 드론 · 끄는 제한 시간 (못 끄면 방패가 바로 꺼짐)")]
        [SerializeField, Min(1)] private int _shieldDrones = 3;
        [SerializeField, Min(1f)] private float _shieldDroneSeconds = 20f;
        [Tooltip("궤도 포격: 발사대 충전 (초) — 그동안 기함 포격이 발사대에 몰림, 발사대가 파손되면 실패")]
        [SerializeField, Min(1f)] private float _strikeCharge = 60f;
        [Tooltip("성공하면 기함 최대 체력의 이 비율만큼")]
        [SerializeField, Range(0f, 1f)] private float _strikeDamage = 0.5f;
        [Tooltip("충전 동안 포격 한 파 중 발사대로 가는 몫")]
        [SerializeField, Range(0f, 1f)] private float _strikeFocus = 0.5f;

        [Header("세부 전투 (사용자 결정 2026-11-28 — 엔드리스 지구급 엔드 컨텐츠, 기본 꺼짐)")]
        [Tooltip("켜면: 호위함 손상 단계 (단계마다 포격 기여 ↓) · 기함 6파츠 (주포 2 · 방패 발생기 · 격납고 · 엔진 · 함교). 끄면 예전 그대로 (체력 하나)")]
        [SerializeField] private bool _detailedCombat;
        [Tooltip("손상 1단계 (체력 2/3 아래 — 연기) · 2단계 (1/3 아래 — 불 · 장갑 떨어짐) 함선의 포격 기여")]
        [SerializeField, Range(0f, 1f)] private float _damagedFirepower = 0.7f;
        [SerializeField, Range(0f, 1f)] private float _burningFirepower = 0.4f;
        [Tooltip("기함 파츠 체력 = 기함 최대 체력 × 이 비율 (함교 = 기함 체력 그대로)")]
        [SerializeField, Range(0.05f, 1f)] private float _gunHp = 0.25f;
        [SerializeField, Range(0.05f, 1f)] private float _shieldGenHp = 0.3f;
        [SerializeField, Range(0.05f, 1f)] private float _hangarHp = 0.25f;
        [SerializeField, Range(0.05f, 1f)] private float _engineHp = 0.3f;
        [Tooltip("주포 하나가 꺾일 때마다 기함 포격 파 크기 −")]
        [SerializeField, Range(0f, 0.5f)] private float _gunFirepowerLoss = 0.35f;
        [Tooltip("방패 발생기가 살아 있는 동안 함교(선체) 피해 배율")]
        [SerializeField, Range(0f, 1f)] private float _shieldHullFactor = 0.4f;
        [Tooltip("포탑 반격 · 겨냥하지 않은 피해가 살아 있는 파츠에 맞을 확률 (나머지는 함교)")]
        [SerializeField, Range(0f, 1f)] private float _partHitChance = 0.6f;

        [Header("포수 의자 (X1d — 포탑 계통 포수석에 앉아 직접 쏨)")]
        [Tooltip("한 발 피해 (함선 · 파츠 체력에서 — 함교는 방패 발생기가 살아 있으면 줄어듦)")]
        [SerializeField, Min(0f)] private float _gunnerDamage = 1.5f;
        [Tooltip("다음 발까지 (실제 초)")]
        [SerializeField, Min(0.05f)] private float _gunnerCooldown = 0.6f;
        [Tooltip("겨눔 너그러움 (도, 기본 시야각 기준 — 확대하면 좁아짐)")]
        [SerializeField, Min(0.1f)] private float _gunnerAimTolerance = 2.5f;

        [Header("규모 (CONNECT X1: 정거장 크기 · 노출 면)")]
        [Tooltip("바깥에 드러난 모듈이 이 수를 넘으면 커지기 시작")]
        [SerializeField, Min(1)] private int _exteriorReference = 40;
        [Tooltip("기준을 넘는 기준 수마다 더하는 배율")]
        [SerializeField, Min(0f)] private float _exteriorStep = 0.5f;
        [SerializeField, Min(1f)] private float _sizeScaleMax = 2f;
        [Tooltip("크기 배율 × 방문 횟수 규모의 상한 (곱으로 끝없이 커지지 않게)")]
        [SerializeField, Min(1f)] private float _totalScaleMax = 3f;
        [Tooltip("배 체력이 규모 배율을 따르는 몫 (1 = 포격과 같이 · 0.5 = 늘어난 배율의 절반만 · 0 = 체력은 안 커짐). 엔드리스 2026-12-02 사용자 결정 0.5 — 큰 정거장도 포탑으로 함대를 꺾을 수 있게")]
        [SerializeField, Range(0f, 1f)] private float _hpScaleShare = 1f;

        public int FleetsToFlagship => _fleetsToFlagship;
        public float FlagshipPause => _flagshipPause;
        public int FlagshipKillScore => Mathf.Max(1, _flagshipKillScore);
        public int BranchLevel => _branchLevel;
        public int BranchKills => _branchKills;
        public float BranchInterceptBonus => _branchInterceptBonus;
        public float BranchCounterMultiplier => _branchCounterMultiplier;
        public float BranchReflectChance => _branchReflectChance;
        public int BranchShieldRadius => _branchShieldRadius;
        public float BranchSquadronMultiplier => _branchSquadronMultiplier;
        public float BranchGunnerCooldown => _branchGunnerCooldown;
        public float BranchGunnerPierce => _branchGunnerPierce;
        public float BranchGunnerSplash => _branchGunnerSplash;
        public LinkedResearchData CloseDefenseResearch => _closeDefenseResearch;
        public LinkedResearchData SquadronResearch => _squadronResearch;
        public int SquadronShipsPerShipyard => _squadronShipsPerShipyard;
        public int SquadronMaxShipyards => _squadronMaxShipyards;
        public float SquadronDamage => _squadronDamage;
        public float SquadronInterval => _squadronInterval;
        public float SquadronLossChance => _squadronLossChance;
        public float SquadronRebuildSeconds => _squadronRebuildSeconds;

        /// <summary>시험 · 편집기: 편대를 여는 연계 연구를 정함.</summary>
        public void EditorSetSquadronResearch(LinkedResearchData research) => _squadronResearch = research;

        /// <summary>시험 · 편집기: 반격형을 여는 연계 연구를 정함.</summary>
        public void EditorSetCloseDefenseResearch(LinkedResearchData research) => _closeDefenseResearch = research;
        public float Warning => _warning;
        public int ScoutShips => _scoutShips;
        public float ScoutHp => _scoutHp;
        public int ScoutWaves => _scoutWaves;
        public int ScoutHits => _scoutHits;
        public int FleetShips => _fleetShips;
        public float FleetHp => _fleetHp;
        public int FleetWaves => _fleetWaves;
        public int FleetHits => _fleetHits;
        public int FleetDrones => _fleetDrones;
        public float FlagshipHp => _flagshipHp;
        public int FlagshipEscorts => _flagshipEscorts;
        public int VolleyWaves => _volleyWaves;
        public int VolleyHits => _volleyHits;
        public float VolleyGap => _volleyGap;
        public float FlagshipSeconds => _flagshipSeconds;
        public int RetreatHits => _retreatHits;
        public int FlagshipDrones => _flagshipDrones;
        public float CounterDamage => _counterDamage;
        public float DroneSeconds => _droneSeconds;
        public float ShieldSeconds => _shieldSeconds;
        public int ShieldDrones => _shieldDrones;
        public float ShieldDroneSeconds => _shieldDroneSeconds;
        public float StrikeCharge => _strikeCharge;
        public float StrikeDamage => _strikeDamage;
        public float StrikeFocus => _strikeFocus;
        public int ExteriorReference => _exteriorReference;
        public float ExteriorStep => _exteriorStep;
        public float SizeScaleMax => _sizeScaleMax;
        public float TotalScaleMax => _totalScaleMax;
        public float ElitePartHp => _elitePartHp;
        public float EliteShieldRevive => _eliteShieldRevive;
        public int EliteKillBonus => _eliteKillBonus;
        public float HpScaleShare => _hpScaleShare;

        /// <summary>규모 배율 → 배 체력 배율 (늘어난 몫에 <see cref="HpScaleShare"/>를 곱함, 1 아래로는 그대로).</summary>
        public float HpScale(float scale) => scale <= 1f ? scale : 1f + (scale - 1f) * _hpScaleShare;
        public bool DetailedCombat => _detailedCombat;
        public float GunnerDamage => _gunnerDamage;
        public float GunnerCooldown => _gunnerCooldown;
        public float GunnerAimTolerance => _gunnerAimTolerance;
        public float DamagedFirepower => _damagedFirepower;
        public float BurningFirepower => _burningFirepower;
        public float GunFirepowerLoss => _gunFirepowerLoss;
        public float ShieldHullFactor => _shieldHullFactor;
        public float PartHitChance => _partHitChance;

        /// <summary>기함 파츠 체력 비율 (함교 = 1).</summary>
        public float PartHpRatio(RaidPartKind kind)
        {
            switch (kind)
            {
                case RaidPartKind.MainGunA:
                case RaidPartKind.MainGunB: return _gunHp;
                case RaidPartKind.ShieldGen: return _shieldGenHp;
                case RaidPartKind.Hangar: return _hangarHp;
                case RaidPartKind.Engine: return _engineHp;
                default: return 1f;
            }
        }

        /// <summary>바깥에 드러난 모듈 수 → 크기 배율 (1 ~ 상한).</summary>
        public float SizeScale(int exteriorModules)
        {
            if (exteriorModules <= _exteriorReference)
                return 1f;
            float over = (exteriorModules - _exteriorReference) / (float)Mathf.Max(1, _exteriorReference);
            return Mathf.Min(_sizeScaleMax, 1f + over * _exteriorStep);
        }

#if UNITY_EDITOR
        /// <summary>메뉴 · 시험용: 세부 전투 켜고 끔.</summary>
        public void EditorSetDetailed(bool on) => _detailedCombat = on;

        /// <summary>시험용: 기함 값만 바꿈.</summary>
        public void EditorSetFlagship(float hp, float seconds, int volleyWaves, int volleyHits, float volleyGap)
        {
            _flagshipHp = hp;
            _flagshipSeconds = seconds;
            _volleyWaves = volleyWaves;
            _volleyHits = volleyHits;
            _volleyGap = volleyGap;
        }
#endif
    }
}
