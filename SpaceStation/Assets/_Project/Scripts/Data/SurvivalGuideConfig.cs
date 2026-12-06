using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>
    /// 4a 초반 생존 안내 (타이쿤판, 2026-12-06 4번 검증 뒤 사용자 결정 "안내로 먼저 — 수치는 그대로"):
    /// 처음 하는 플레이어 여덟 게임이 모두 소형에서 같은 고리로 무너짐 (밤 → 배터리 방전 한도 → 가동률 → 물 20% 아래 연료전지 정지 → 산소 0,
    /// 운석 연타 + 수리 슬롯 1, 정비를 잊어 노후 파괴). 그 고리를 무너지기 전에 화면 알림으로 미리 알린다. 값은 안내 시점만 — 게임 수치는 바꾸지 않음.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Tycoon/Survival Guide Config", fileName = "SurvivalGuideConfig")]
    public sealed class SurvivalGuideConfig : ScriptableObject
    {
        [Header("밤 전력 예고")]
        [Tooltip("밤이 오기 이만큼(게임 초) 전에 밤 전력 계획을 보고, 모자라면 알림 (밤마다 한 번)")]
        [SerializeField, Min(5f)] private float _nightLead = 40f;
        [Tooltip("밤 동안 가동률이 이 아래로 떨어질 것 같으면 알림 (0.9 = 90%)")]
        [SerializeField, Range(0f, 1f)] private float _nightWarnEfficiency = 0.9f;

        [Header("노후 파괴 예고")]
        [Tooltip("내구도가 이 값 아래로 내려가면 '곧 노후로 부서짐' 알림 (모듈마다 한 번, 정비로 올라가면 다시)")]
        [SerializeField, Min(1f)] private float _decayWarnDurability = 20f;
        [Tooltip("노후 알림 사이 최소 간격 (게임 초) — 여러 모듈이 한꺼번에 내려가면 한 줄로 묶음")]
        [SerializeField, Min(0f)] private float _decayWarnInterval = 30f;

        [Header("한 번만 나오는 안내 (판마다)")]
        [Tooltip("수리 대기가 이만큼 쌓이면 수리 슬롯을 늘리는 모듈 안내 (그 모듈이 없을 때)")]
        [SerializeField, Min(1)] private int _repairQueueHint = 2;
        [Tooltip("한 번에 이만큼 이상 새로 파손되면 (운석 여러 개) 방어 모듈 안내 (방어 모듈이 없을 때)")]
        [SerializeField, Min(1)] private int _meteorHitsHint = 3;
        [Tooltip("수리 슬롯을 늘리는 모듈 (정비 베이) — 이름 · 슬롯 수를 안내에 씀")]
        [SerializeField] private ModuleData _repairBay;
        [Tooltip("운석을 대신 맞는 모듈 (장갑 격벽)")]
        [SerializeField] private ModuleData _decoy;
        [Tooltip("운석을 빗겨내는 모듈 (실드 발생기)")]
        [SerializeField] private ModuleData _shield;

        public float NightLead => _nightLead;
        public float NightWarnEfficiency => _nightWarnEfficiency;
        public float DecayWarnDurability => _decayWarnDurability;
        public float DecayWarnInterval => _decayWarnInterval;
        public int RepairQueueHint => _repairQueueHint;
        public int MeteorHitsHint => _meteorHitsHint;
        public ModuleData RepairBay => _repairBay;
        public ModuleData Decoy => _decoy;
        public ModuleData Shield => _shield;

        /// <summary>에디터 설정 메뉴 · 시험용.</summary>
        public void Set(ModuleData repairBay, ModuleData decoy, ModuleData shield)
        {
            _repairBay = repairBay;
            _decoy = decoy;
            _shield = shield;
        }
    }
}
