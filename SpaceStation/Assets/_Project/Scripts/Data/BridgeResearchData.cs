using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>통합 연구가 답하는 중심 문장 ("정거장을 넓게 · 촘촘하게 · 단단하게 · 미리 알고") — 안내 카드 칩 (docs/DESIGN_research_screen.md 2-2).</summary>
    [Flags]
    public enum BridgeAnswer
    {
        None = 0,
        /// <summary>넓게.</summary>
        Wide = 1,
        /// <summary>촘촘하게.</summary>
        Dense = 2,
        /// <summary>단단하게.</summary>
        Sturdy = 4,
        /// <summary>미리 알고.</summary>
        Foresight = 8,
    }

    /// <summary>통합 연구의 한 단계 (1차 · 2차).</summary>
    [Serializable]
    public sealed class BridgeTier
    {
        [Tooltip("두 분야 모두 이 레벨 이상이어야 시작 (1차 3 · 2차 6)")]
        [Min(1)] public int RequiredLevel = 3;
        [Tooltip("비용 · 전력 · 시간 = 이 레벨의 줄기 연구 값 (분야 A의 레벨 표에서 그대로 읽음, 1차 4 · 2차 7)")]
        [Min(1)] public int CostLevel = 4;
        [TextArea(1, 3)] public string Description;
        [Tooltip("이 단계를 마치면 켜지는 효과 (다리만 쓰는 새 값, 높은 단계가 같은 값을 덮어씀)")]
        public List<ResearchModifier> Modifiers = new List<ResearchModifier>();
    }

    /// <summary>
    /// 통합 연구 = 정팔면체 이웃 두 분야를 잇는 다리 (연구 화면 ①, docs/DESIGN_research_screen.md 2-2, 사용자 결정 2026-11-29 Q5 · Q6 · Q7).
    /// - 이웃 쌍만 (정반대 쌍 · 같은 분야 · 자동화는 시작할 수 없음, <c>ResearchOctahedron</c>).
    /// - 1차 = 두 분야 Lv.3, 2차 = 두 분야 Lv.6 + 1차 완료. 닫지 않음 (갈림길 아님).
    /// - 비용 · 전력 · 시간 = 분야 A의 Lv.(<see cref="BridgeTier.CostLevel"/>) 연구 값 (1차 Lv.4 · 2차 Lv.7), 연구 포인트는 받지 않음.
    /// - 일반 연구소 슬롯을 씀 (연계 연구와 같은 틀, ResearchExpansionSystem).
    /// 메뉴 SpaceStation/Research/Setup Bridges가 만든다 (BR_*).
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Bridge Research", fileName = "BR_New")]
    public sealed class BridgeResearchData : ScriptableObject
    {
        [SerializeField] private string _displayName = "통합 연구";
        [Tooltip("HUD 아이콘 이름 (HUD_Icons 스프라이트)")]
        [SerializeField] private string _icon = "research";
        [Tooltip("잇는 두 분야 (이웃 쌍만). 비용은 A의 레벨 표에서 읽음")]
        [SerializeField] private ResearchCategory _a;
        [SerializeField] private ResearchCategory _b;
        [SerializeField] private BridgeAnswer _answer;
        [Tooltip("1차 · 2차 순서대로")]
        [SerializeField] private List<BridgeTier> _tiers = new List<BridgeTier>();
        [Tooltip("효과가 걸리는 규칙 (닫혀 있으면 연구는 되고 효과는 규칙이 열리면 켜짐, None = 늘)")]
        [SerializeField] private StationRule _requiredRule;
        [Tooltip("다리에 그릴 분야를 넘는 레시피 (비면 화면이 자동 계산)")]
        [SerializeField] private List<RecipeData> _crossRecipes = new List<RecipeData>();

        public string DisplayName => _displayName;
        public string Icon => _icon;
        public ResearchCategory A => _a;
        public ResearchCategory B => _b;
        public BridgeAnswer Answer => _answer;
        public IReadOnlyList<BridgeTier> Tiers => _tiers;
        public int TierCount => _tiers.Count;
        public StationRule RequiredRule => _requiredRule;
        public IReadOnlyList<RecipeData> CrossRecipes => _crossRecipes;

        /// <summary>단계(1부터)의 정의. 없으면 null.</summary>
        public BridgeTier GetTier(int tier) => tier >= 1 && tier <= _tiers.Count ? _tiers[tier - 1] : null;

        /// <summary>이 다리가 두 분야를 잇는지 (순서 상관없음).</summary>
        public bool Connects(ResearchCategory x, ResearchCategory y) => (_a == x && _b == y) || (_a == y && _b == x);

        /// <summary>이 다리에 걸린 분야인지.</summary>
        public bool Touches(ResearchCategory category) => _a == category || _b == category;

#if UNITY_EDITOR
        public void EditorSet(string displayName, string icon, ResearchCategory a, ResearchCategory b, BridgeAnswer answer,
            StationRule requiredRule, List<BridgeTier> tiers)
        {
            _displayName = displayName;
            _icon = icon;
            _a = a;
            _b = b;
            _answer = answer;
            _requiredRule = requiredRule;
            _tiers = tiers;
        }
#endif
    }
}
