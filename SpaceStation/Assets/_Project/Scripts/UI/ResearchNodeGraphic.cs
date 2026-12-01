using System;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>노드 윤곽 (1-4 표): 점선 · 가는 실선 · 실선 · 굵은 실선.</summary>
    public enum NodeOutline
    {
        Dashed,
        Thin,
        Solid,
        Thick,
    }

    /// <summary>노드 움직임: 없음 · 느린 숨쉬기 (2초) · 흐르는 빛 (진행 테 끝) · 깜빡임 (1초).</summary>
    public enum NodeMotion
    {
        None,
        Breathe,
        Flow,
        Blink,
    }

    /// <summary>노드 배지 (오른쪽 아래 작은 그림 — 색이 아니라 모양으로).</summary>
    public enum NodeBadge
    {
        None,
        Lock,
        Pause,
        /// <summary>⑧ 경고 세모 (완료 · 효과 꺼짐 — 1-4 표 끝에서 둘째 줄).</summary>
        Warning,
    }

    /// <summary>
    /// 노드 하나의 모양 · 밝기 (docs/DESIGN_research_screen.md 1-4 "밝기 = 상태"). 한 분야 = 한 강조색 (<see cref="HudTheme.HoloBright"/>),
    /// 상태는 밝기 · 윤곽 · 채움 · 움직임 · 배지로만 나눔 (사용자 색약 — 흑백으로 바꿔도 구분).
    /// </summary>
    public readonly struct NodeLook
    {
        public readonly NodeOutline Outline;
        /// <summary>둘레 진행 테 (진행 중 · 멈춤, 시계 방향으로 차오름 — ③ 모양 결정 2).</summary>
        public readonly bool Ring;
        /// <summary>안을 가득 채움 (켜짐).</summary>
        public readonly bool Filled;
        /// <summary>기준 밝기 (0 ~ 1).</summary>
        public readonly float Brightness;
        /// <summary>움직임의 다른 끝 (숨쉬기 = 가장 밝을 때, 깜빡임 = 꺼질 때, 움직임 없으면 = 기준).</summary>
        public readonly float Peak;
        public readonly NodeMotion Motion;
        public readonly NodeBadge Badge;
        /// <summary>뒤 빛 번짐 알파 (Overlay UI는 Bloom을 안 받으므로 부드러운 원으로).</summary>
        public readonly float Glow;
        /// <summary>④ 안 그림을 검은 실루엣 + 흐린 테두리로 (레시피 그림자 · 해금 연구 중 — 재료 · 효과는 해금 뒤 공개).</summary>
        public readonly bool Silhouette;

        public NodeLook(NodeOutline outline, bool ring, bool filled, float brightness, float peak, NodeMotion motion, NodeBadge badge, float glow, bool silhouette = false)
        {
            Outline = outline;
            Ring = ring;
            Filled = filled;
            Brightness = brightness;
            Peak = peak;
            Motion = motion;
            Badge = badge;
            Glow = glow;
            Silhouette = silhouette;
        }

        /// <summary>그 시각 (초, unscaled)의 밝기.</summary>
        public float At(float time)
        {
            switch (Motion)
            {
                case NodeMotion.Breathe:
                    return Mathf.Lerp(Brightness, Peak, NodeLooks.Breath(time));
                case NodeMotion.Blink:
                    return Mathf.Lerp(Peak, Brightness, NodeLooks.BlinkOn(time));
                default:
                    return Brightness;
            }
        }

        public bool SameShape(NodeLook other) => Outline == other.Outline && Ring == other.Ring && Filled == other.Filled && Badge == other.Badge && Silhouette == other.Silhouette;
    }

    /// <summary>
    /// NodeLook 표 (1-4 표 그대로, 이웃 상태끼리 밝기 15 % 넘게 차이 또는 움직임 · 배지가 다름 — 시험 NodeLook_StatesDifferByBrightness).
    /// </summary>
    public static class NodeLooks
    {
        public const float BreatheSeconds = 2f;
        public const float BlinkSeconds = 1f;
        /// <summary>깜빡임에서 켜져 있는 몫 (나머지는 꺼짐, 끝은 부드럽게).</summary>
        public const float BlinkOnShare = 0.6f;

        /// <summary>빈자리 (준비 중): 점선 · 20 %.</summary>
        public static readonly NodeLook Empty = new NodeLook(NodeOutline.Dashed, false, false, 0.2f, 0.2f, NodeMotion.None, NodeBadge.None, 0f);
        /// <summary>아직 (앞 레벨만 남음): 가는 실선 · 38 %.</summary>
        public static readonly NodeLook Locked = new NodeLook(NodeOutline.Thin, false, false, 0.38f, 0.38f, NodeMotion.None, NodeBadge.None, 0f);
        /// <summary>아직 (조건 미달 = 등급 · 인구 · 판 고리): 가는 실선 · 38 % + 자물쇠 배지.</summary>
        public static readonly NodeLook LockedCondition = new NodeLook(NodeOutline.Thin, false, false, 0.38f, 0.38f, NodeMotion.None, NodeBadge.Lock, 0f);
        /// <summary>시작 가능 (지금 바로): 실선 · 70 ↔ 85 % 느린 숨쉬기 (2초).</summary>
        public static readonly NodeLook Startable = new NodeLook(NodeOutline.Solid, false, false, 0.7f, 0.85f, NodeMotion.Breathe, NodeBadge.None, 0.12f);
        /// <summary>시작 가능하지만 지금은 못 함 (자원 부족 · 빈 연구소 없음): 실선 · 70 % 멈춘 채 (까닭은 비용 칩 경고 · 카드).</summary>
        public static readonly NodeLook StartableWaiting = new NodeLook(NodeOutline.Solid, false, false, 0.7f, 0.7f, NodeMotion.None, NodeBadge.None, 0.06f);
        /// <summary>진행 중: 실선 · 둘레 테가 진행률만큼 · 85 % · 테 끝에 흐르는 빛.</summary>
        public static readonly NodeLook Researching = new NodeLook(NodeOutline.Solid, true, false, 0.85f, 0.85f, NodeMotion.Flow, NodeBadge.None, 0.18f);
        /// <summary>멈춤 (연구소 부족): 실선 · 테 차오른 채 · 60 % · 1초 깜빡임 (꺼질 때 28 %) + 멈춤 배지.</summary>
        public static readonly NodeLook Paused = new NodeLook(NodeOutline.Solid, true, false, 0.6f, 0.28f, NodeMotion.Blink, NodeBadge.Pause, 0.06f);
        /// <summary>켜짐 (완료): 굵은 실선 · 가득 · 100 % + 빛 번짐 ("불이 들어옴").</summary>
        public static readonly NodeLook Lit = new NodeLook(NodeOutline.Thick, false, true, 1f, 1f, NodeMotion.None, NodeBadge.None, 0.45f);

        /// <summary>이웃 분야 노드 (둥근): 보통 = 실선 62 %, 그 분야에 시작 가능한 것이 있으면 62 ↔ 90 % 숨쉬기, 판에 없는 분야 = 점선 25 %.</summary>
        public static readonly NodeLook Neighbor = new NodeLook(NodeOutline.Solid, false, false, 0.62f, 0.62f, NodeMotion.None, NodeBadge.None, 0.05f);
        public static readonly NodeLook NeighborStartable = new NodeLook(NodeOutline.Solid, false, false, 0.62f, 0.9f, NodeMotion.Breathe, NodeBadge.None, 0.14f);
        public static readonly NodeLook NeighborMissing = new NodeLook(NodeOutline.Dashed, false, false, 0.25f, 0.25f, NodeMotion.None, NodeBadge.None, 0f);

        /// <summary>줄기 노드 모양 전부 (시험 · 상태 그림 확인용, 1-4 표 순서).</summary>
        public static readonly (string Name, NodeLook Look)[] All =
        {
            ("빈자리", Empty),
            ("아직", Locked),
            ("아직 · 조건 미달", LockedCondition),
            ("시작 가능", Startable),
            ("시작 가능 · 지금은 못 함", StartableWaiting),
            ("진행 중", Researching),
            ("멈춤", Paused),
            ("켜짐", Lit),
        };

        public static NodeLook For(ResearchNodeState state, bool canStartNow = true, bool conditionUnmet = true)
        {
            switch (state)
            {
                case ResearchNodeState.Empty: return Empty;
                case ResearchNodeState.Locked: return conditionUnmet ? LockedCondition : Locked;
                case ResearchNodeState.Startable: return canStartNow ? Startable : StartableWaiting;
                case ResearchNodeState.Researching: return Researching;
                case ResearchNodeState.Paused: return Paused;
                default: return Lit;
            }
        }

        public static NodeLook For(ResearchLevelNode node)
            => node == null ? Empty : For(node.State, node.CanStartNow, node.ConditionUnmet);

        // ---------------- ④ 레시피 네모 (1-4 표: 그림자 = 점선 + 검은 실루엣) ----------------

        /// <summary>아직 공개 전: 빈자리 점선 · 20 % (그림 없음).</summary>
        public static readonly NodeLook RecipeHidden = new NodeLook(NodeOutline.Dashed, false, false, 0.2f, 0.2f, NodeMotion.None, NodeBadge.None, 0f);
        /// <summary>그림자 (해금 연구를 지금은 못 함): 점선 · 50 % · 검은 실루엣.</summary>
        public static readonly NodeLook RecipeShadow = new NodeLook(NodeOutline.Dashed, false, false, 0.5f, 0.5f, NodeMotion.None, NodeBadge.None, 0f, silhouette: true);
        /// <summary>해금 연구 가능: 실선 · 70 ↔ 85 % 숨쉬기 · 실루엣.</summary>
        public static readonly NodeLook RecipeStartable = new NodeLook(NodeOutline.Solid, false, false, 0.7f, 0.85f, NodeMotion.Breathe, NodeBadge.None, 0.12f, silhouette: true);
        /// <summary>해금 연구 중: 실선 · 둘레 테 · 85 % · 테 끝 빛 · 실루엣.</summary>
        public static readonly NodeLook RecipeResearching = new NodeLook(NodeOutline.Solid, true, false, 0.85f, 0.85f, NodeMotion.Flow, NodeBadge.None, 0.18f, silhouette: true);
        /// <summary>해금 연구 멈춤 (레시피 연구 슬롯 부족): 테 차오른 채 · 60 % 1초 깜빡임 + 멈춤 배지 · 실루엣.</summary>
        public static readonly NodeLook RecipePaused = new NodeLook(NodeOutline.Solid, true, false, 0.6f, 0.28f, NodeMotion.Blink, NodeBadge.Pause, 0.06f, silhouette: true);
        /// <summary>켜짐 (해금): 굵은 실선 · 가득 · 100 % + 빛 번짐 · 결과 모듈 그림 그대로.</summary>
        public static readonly NodeLook RecipeLit = new NodeLook(NodeOutline.Thick, false, true, 1f, 1f, NodeMotion.None, NodeBadge.None, 0.45f);

        /// <summary>레시피 네모 모양 전부 (시험 · 상태 그림 확인용, 공개 전 → 켜짐 순서).</summary>
        public static readonly (string Name, NodeLook Look)[] RecipeAll =
        {
            ("공개 전", RecipeHidden),
            ("그림자", RecipeShadow),
            ("해금 연구 가능", RecipeStartable),
            ("해금 연구 중", RecipeResearching),
            ("멈춤", RecipePaused),
            ("켜짐", RecipeLit),
        };

        public static NodeLook For(RecipeNodeState state)
        {
            switch (state)
            {
                case RecipeNodeState.Hidden: return RecipeHidden;
                case RecipeNodeState.Shadow: return RecipeShadow;
                case RecipeNodeState.Startable: return RecipeStartable;
                case RecipeNodeState.Researching: return RecipeResearching;
                case RecipeNodeState.Paused: return RecipePaused;
                default: return RecipeLit;
            }
        }

        // ---------------- ⑥ 다리 마름모 (두 겹: 안 = 1차, 바깥 테 = 2차 — 겹마다 위 줄기 표 그대로, 자물쇠 없음) ----------------

        /// <summary>
        /// 다리 한 겹의 모양 (<see cref="For(ResearchNodeState, bool, bool)"/>와 같은 표, 아직 = 자물쇠 없이 가는 실선 — 설계 1-5 ④).
        /// 빈 다리 자리 = <see cref="Empty"/> (점선 20 %).
        /// </summary>
        public static NodeLook ForBridge(ResearchBridgeTier tier) => tier == null ? Empty : For(tier.State, tier.CanStartNow, conditionUnmet: false);

        /// <summary>다리 마름모 모양 전부 (시험 · 상태 그림 확인용).</summary>
        public static readonly (string Name, NodeLook Look)[] BridgeAll =
        {
            ("빈자리", Empty),
            ("아직", Locked),
            ("시작 가능", Startable),
            ("시작 가능 · 지금은 못 함", StartableWaiting),
            ("진행 중", Researching),
            ("멈춤", Paused),
            ("켜짐", Lit),
        };

        /// <summary>빈 다리 자리의 지나는 레시피 그림 (작은 네모, 움직임 없음 — 길잡이): 공개 전 = 점선 20 % (그림 없음) · 그림자 = 점선 50 % 실루엣 · 해금 = 가는 실선 80 % 그림.</summary>
        public static readonly NodeLook CrossHidden = new NodeLook(NodeOutline.Dashed, false, false, 0.2f, 0.2f, NodeMotion.None, NodeBadge.None, 0f);
        public static readonly NodeLook CrossShadow = new NodeLook(NodeOutline.Dashed, false, false, 0.5f, 0.5f, NodeMotion.None, NodeBadge.None, 0f, silhouette: true);
        public static readonly NodeLook CrossUnlocked = new NodeLook(NodeOutline.Thin, false, false, 0.8f, 0.8f, NodeMotion.None, NodeBadge.None, 0f);

        public static NodeLook ForCross(RecipeState state)
            => state == RecipeState.Unlocked ? CrossUnlocked : state == RecipeState.Shadow ? CrossShadow : CrossHidden;

        // ---------------- ⑧ 연계 연구 방패 (줄기 표 그대로 + 해 봄 대기 · 효과 꺼짐) ----------------

        /// <summary>해 봤는데 줄 레벨을 기다림: 가는 실선 · 54 % (아직 38 % · 지금은 못 함 70 % 사이 — 둘 다와 15 % 넘게 차이), 종류 배지가 밝게 채워진 완료 표시.</summary>
        public static readonly NodeLook LinkedWaiting = new NodeLook(NodeOutline.Thin, false, false, 0.54f, 0.54f, NodeMotion.None, NodeBadge.None, 0.06f);
        /// <summary>완료 · 효과 꺼짐 (필요 모듈을 잃음): 굵은 실선 · 가득 · 45 % + 경고 세모 배지 (1-4 표).</summary>
        public static readonly NodeLook LinkedInactive = new NodeLook(NodeOutline.Thick, false, true, 0.45f, 0.45f, NodeMotion.None, NodeBadge.Warning, 0f);

        /// <summary>연계 방패 모양 전부 (시험 · 상태 그림 확인용, 준비 중 → 효과 꺼짐 순서).</summary>
        public static readonly (string Name, NodeLook Look)[] LinkedAll =
        {
            ("준비 중", Empty),
            ("모듈 필요", LockedCondition),
            ("줄 레벨 전", Locked),
            ("체험 완료 · 레벨 대기", LinkedWaiting),
            ("시작 가능", Startable),
            ("시작 가능 · 지금은 못 함", StartableWaiting),
            ("연구 중", Researching),
            ("멈춤", Paused),
            ("켜짐", Lit),
            ("완료 · 효과 꺼짐", LinkedInactive),
        };

        /// <summary>
        /// 연계 방패 모양: 준비 중 = 빈자리 점선 20 % · 모듈 필요 = 아직 + 자물쇠 (자기 조건 미달) · 줄 레벨 전 = 아직 (자물쇠 없음 — 줄기 "앞 레벨이 남음"과 같음) ·
        /// 해 봄 대기 = 54 % · 시작 가능 = 숨쉬기 · 지금은 못 함 = 70 % 멈춘 채 · 연구 중 = 테 · 멈춤 = 깜빡임 + 배지 · 켜짐 = 굵은 실선 + 번짐 · 효과 꺼짐 = 45 % + 경고 세모.
        /// </summary>
        public static NodeLook For(LinkedNodeState state)
        {
            switch (state)
            {
                case LinkedNodeState.ComingSoon: return Empty;
                case LinkedNodeState.NeedsModule: return LockedCondition;
                case LinkedNodeState.LevelTooLow: return Locked;
                case LinkedNodeState.ExperienceWaiting: return LinkedWaiting;
                case LinkedNodeState.Startable: return Startable;
                case LinkedNodeState.Blocked: return StartableWaiting;
                case LinkedNodeState.Researching: return Researching;
                case LinkedNodeState.Paused: return Paused;
                case LinkedNodeState.Inactive: return LinkedInactive;
                default: return Lit;
            }
        }

        /// <summary>숨쉬기 0 → 1 → 0 (2초, 부드럽게) — 노드 · 다음 노드로 가는 선이 같은 박자.</summary>
        public static float Breath(float time) => 0.5f - 0.5f * Mathf.Cos(time * (2f * Mathf.PI / BreatheSeconds));

        /// <summary>⑤ 해금 줄 칩이 막는 노드 숨쉬기: 주기 (시작 가능 숨쉬기 2초보다 빠르게 — 다른 움직임으로 보이게) · 밝기를 끌어올리는 몫 · 더할 빛 번짐.</summary>
        public const float MarkSeconds = 1.2f, MarkLift = 0.85f, MarkGlow = 0.35f;

        /// <summary>⑤ 막는 노드 숨쉬기 0 → 1 → 0 (<see cref="MarkSeconds"/>, 부드럽게).</summary>
        public static float Mark(float time) => 0.5f - 0.5f * Mathf.Cos(time * (2f * Mathf.PI / MarkSeconds));

        /// <summary>깜빡임 1 (켜짐) / 0 (꺼짐), 1초 주기 · 끝 0.08초는 부드럽게.</summary>
        public static float BlinkOn(float time)
        {
            float ph = Mathf.Repeat(time, BlinkSeconds) / BlinkSeconds;
            const float ramp = 0.08f;
            if (ph < BlinkOnShare)
                return Mathf.Clamp01(Mathf.Min(ph, BlinkOnShare - ph) / ramp + 0.5f);
            return 0f;
        }

        /// <summary>밝기 → 색 (강조색 하나에 밝기만 곱함).</summary>
        public static Color Tint(float brightness, float alpha = 1f)
        {
            var a = HudTheme.HoloBright;
            return new Color(a.r * brightness, a.g * brightness, a.b * brightness, alpha);
        }
    }

    /// <summary>레벨 노드 안 아이콘: 그 레벨 첫 효과 (ResearchStat) → 있는 HUD 아이콘 이름 (없으면 분야 아이콘).</summary>
    public static class ResearchStatIcons
    {
        public static string Icon(ResearchStat stat, string fallback)
        {
            switch (stat)
            {
                case ResearchStat.RepairCostRate: return "repair";
                case ResearchStat.RepairDuration: return "adj_wrench";
                case ResearchStat.DecayMultiplier:
                case ResearchStat.DurabilityEfficiencyFloor: return "worn";
                case ResearchStat.RebuildCostMultiplier: return "construct";
                case ResearchStat.DefenseRadiusBonus: return "shield";
                case ResearchStat.HitImmunityChance: return "adj_meteor";
                case ResearchStat.RicochetChance: return "adj_ricochet";
                case ResearchStat.TurretInterceptMultiplier:
                case ResearchStat.TurretMaxIntercept: return "adj_crosshair";
                case ResearchStat.LifeSupportProductionMultiplier: return "oxygen";
                case ResearchStat.AdjacencyBonusBoost: return "module";
                case ResearchStat.MiningBonus: return "dock";
                case ResearchStat.MinPowerEfficiency: return "power";
                case ResearchStat.SolarMultiplier: return "sun";
                case ResearchStat.BatteryMultiplier: return "battery";
                case ResearchStat.SatisfactionCapBonus: return "satisfaction";
                case ResearchStat.ServiceRadiusBonus: return "need_medical";
                case ResearchStat.HousingBonus: return "population";
                case ResearchStat.BuildCostMultiplier: return "construct";
                case ResearchStat.DemolishRefundRate: return "metal";
                case ResearchStat.StorageBonusAdd: return "adj_cargo";
                case ResearchStat.MaintenanceAutomation: return "module";
                case ResearchStat.EarlyWarningSeconds: return "adj_meteor";
                case ResearchStat.MeteorTargetPreview: return "adj_crosshair";
                case ResearchStat.ResidentLifeConsumption: return "oxygen";
                case ResearchStat.RelayPowerBonus: return "adj_relay";
                case ResearchStat.ServiceRadiusExtra: return "need_medical";
                case ResearchStat.HeatOutputMultiplier: return "inc_coolant";
                case ResearchStat.SecurityRadiusExtra: return "shield";
                case ResearchStat.TensionCalmBonus: return "satisfaction";
                case ResearchStat.OreVeinReach: return "dock";
                case ResearchStat.WarmRangeMax: return "inc_coolant";
                case ResearchStat.GridRangeBonus: return "adj_charge";
                case ResearchStat.SpreadDelaySeconds:
                case ResearchStat.SpreadDamage: return "adj_crack";
                case ResearchStat.EvacuationShare: return "house_full";
                case ResearchStat.ServiceHubRelay: return "adj_relay";
                case ResearchStat.FrameExposureScale: return "adj_meteor";
                case ResearchStat.PowerPriorityAuto: return "power";
                // ⑧ 연계 연구 첫 묶음 (있는 아이콘을 다시 씀, 2026-11-30)
                case ResearchStat.VeinRespawnDelay: return "dock";
                case ResearchStat.DisconnectGrace: return "unlink";
                case ResearchStat.DemolishRefundExtra: return "metal";
                case ResearchStat.RebuildCostExtra: return "construct";
                case ResearchStat.EarlyWarningExtra: return "adj_meteor";
                case ResearchStat.RemoteFieldRepair: return "repair";
                case ResearchStat.IncidentForecast: return "event";
                case ResearchStat.ResidentComplaintCause: return "satisfaction";
                // ⑨ 자동화 줄 (있는 아이콘을 다시 씀, 2026-11-30)
                case ResearchStat.AutomationRuleSlots: return "adj_wrench";
                case ResearchStat.AutoRepair: return "repair";
                case ResearchStat.ResearchQueueSlots: return "research";
                case ResearchStat.RepairPriorityRules: return "repair"; // ⑩-3 수리 순서 (2026-11-30)
                case ResearchStat.ImmigrationForecast: return "adj_ship"; // ⑩-5 정시 운행 (방 상태 화면 "이민선" 칩과 같은 그림)
                case ResearchStat.DefensePriorityRules: return "adj_crosshair"; // ⑩-7 요격 교범 (포탑 격추 확률 · 노림 줄과 같은 그림)
                case ResearchStat.StationEvents: return "need_fun"; // ⑩-8 정거장 행사 (주민 요구 "여가" 칩과 같은 그림)
                case ResearchStat.ImmigrantPerRide: return "adj_ship"; // ⑩-8 명소 등록 (이민선 예보 · 방 상태 화면 "이민선" 칩과 같은 그림)
                case ResearchStat.CargoIntervalMultiplier: return "adj_cargo"; // ⑪-1 항로 개설 (화물 · 저장 한도 칩과 같은 그림)
                case ResearchStat.SpecialistAdjacentShare: return "population"; // ⑪-1 전문가 조합 (주민 · 수용 칩과 같은 그림)
                default: return fallback;
            }
        }

        /// <summary>그 레벨 첫 효과의 아이콘 (효과가 없으면 fallback).</summary>
        public static string FirstEffect(ResearchLevel level, string fallback)
            => level != null && level.Modifiers != null && level.Modifiers.Count > 0 ? Icon(level.Modifiers[0].Stat, fallback) : fallback;

        /// <summary>분야 아이콘 (데이터 → 없으면 분야 기본).</summary>
        public static string Field(ResearchCategoryData data, ResearchCategory category)
        {
            if (data != null && !string.IsNullOrEmpty(data.Icon))
                return data.Icon;
            switch (category)
            {
                case ResearchCategory.Construction: return "construct";
                case ResearchCategory.Maintenance: return "repair";
                case ResearchCategory.Production: return "production";
                case ResearchCategory.Habitation: return "population";
                case ResearchCategory.Defense: return "shield";
                case ResearchCategory.Energy: return "power";
                default: return "research";
            }
        }

        /// <summary>분야 이름 (데이터 → 없으면 분야 기본).</summary>
        public static string FieldName(ResearchCategoryData data, ResearchCategory category)
        {
            if (data != null && !string.IsNullOrEmpty(data.DisplayName))
                return data.DisplayName;
            switch (category)
            {
                case ResearchCategory.Construction: return "건설 · 경제";
                case ResearchCategory.Maintenance: return "유지보수";
                case ResearchCategory.Production: return "생산";
                case ResearchCategory.Habitation: return "거주환경";
                case ResearchCategory.Defense: return "방어";
                case ResearchCategory.Energy: return "에너지";
                default: return "연구";
            }
        }
    }

    /// <summary>
    /// 노드 그림 스프라이트 (코드로 한 번 그려 캐시, 흰색 · 알파만 — 색은 Image.color): 육각 윤곽 (실선 3 · 점선) · 육각 채움 · 원 윤곽 · 원 채움 · 진행 테 · 빛 번짐 원 ·
    /// 빛 점 · 자물쇠 · 멈춤 배지, 선 (실선 · 점선, 반복). 모양은 128 텍셀 안 반지름 <see cref="ShapeRadius"/> → 표시 크기 = <see cref="ImageSize"/>.
    /// </summary>
    public static class ResearchNodeSprites
    {
        public const int Size = 128;
        /// <summary>텍스처 안 모양 반지름 (육각 = 꼭짓점, 원 = 반지름, 텍셀).</summary>
        public const float ShapeRadius = 60f;
        /// <summary>진행 테 반지름 · 두께 (텍셀).</summary>
        public const float RingRadius = 56f, RingWidth = 6f;
        // 윤곽 두께 (텍셀, 노드 56 표시 = 0.47배 → 약 1.6 · 2.8 · 4.7 px)
        public const float ThinWidth = 3.5f, SolidWidth = 6f, ThickWidth = 10f, DashedWidth = 4.5f;
        private const float Aa = 1.25f;
        /// <summary>점선 한 주기 (표시 px).</summary>
        public const float DashPeriod = 10f;

        private static Sprite _hexFill, _hexThin, _hexSolid, _hexThick, _hexDashed;
        private static Sprite _circleFill, _circleSolid, _circleDashed, _ring, _glow, _dot, _lock, _pause;
        private static Sprite _squareFill, _squareThin, _squareSolid, _squareThick, _squareDashed, _squareRing, _rule;
        private static Sprite _diamondFill, _diamondThin, _diamondSolid, _diamondThick, _diamondDashed, _diamondRing;
        private static Sprite _shieldFill, _shieldThin, _shieldSolid, _shieldThick, _shieldDashed, _shieldRing, _hand, _check, _warning;
        private static Sprite _arrowFill, _arrowThin, _arrowSolid, _arrowThick, _arrowDashed, _arrowRing;
        private static Texture2D _lineSolid, _lineDashed;
        /// <summary>④ 네모 모서리 둥글기 (텍셀).</summary>
        public const float SquareRound = 12f;

        /// <summary>모양 크기 (육각 높이 · 원 지름) → 이미지 크기.</summary>
        public static float ImageSize(float shape) => shape * Size / (2f * ShapeRadius);

        public static Sprite HexFill => Get(ref _hexFill, "ResearchHexFill", (x, y) => Fill(Hex(x, y)));
        public static Sprite CircleFill => Get(ref _circleFill, "ResearchCircleFill", (x, y) => Fill(Circle(x, y)));
        public static Sprite Ring => Get(ref _ring, "ResearchRing", (x, y) => Fill(Mathf.Abs(Mathf.Sqrt(x * x + y * y) - RingRadius) - RingWidth * 0.5f));
        public static Sprite Glow => Get(ref _glow, "ResearchGlow", (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) / (Size * 0.5f)), 2.2f));
        public static Sprite Dot => Get(ref _dot, "ResearchDot", (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) / (Size * 0.5f)), 1.5f));
        public static Sprite Lock => Get(ref _lock, "ResearchLock", (x, y) => Supersample(x, y, LockShape));
        public static Sprite Pause => Get(ref _pause, "ResearchPause", (x, y) => Supersample(x, y, PauseShape));

        public static Sprite HexOutline(NodeOutline outline)
        {
            switch (outline)
            {
                case NodeOutline.Dashed: return Get(ref _hexDashed, "ResearchHexDashed", (x, y) => Stroke(Hex(x, y), DashedWidth) * Dash(x, y, 12, 30f, 0.22f));
                case NodeOutline.Thin: return Get(ref _hexThin, "ResearchHexThin", (x, y) => Stroke(Hex(x, y), ThinWidth));
                case NodeOutline.Thick: return Get(ref _hexThick, "ResearchHexThick", (x, y) => Stroke(Hex(x, y), ThickWidth));
                default: return Get(ref _hexSolid, "ResearchHexSolid", (x, y) => Stroke(Hex(x, y), SolidWidth));
            }
        }

        public static Sprite CircleOutline(NodeOutline outline)
            => outline == NodeOutline.Dashed
                ? Get(ref _circleDashed, "ResearchCircleDashed", (x, y) => Stroke(Circle(x, y), DashedWidth) * Dash(x, y, 16, 0f, 0.22f))
                : Get(ref _circleSolid, "ResearchCircleSolid", (x, y) => Stroke(Circle(x, y), SolidWidth));

        /// <summary>④ 레시피 네모 채움 (둥근 모서리, 한 변 = 모양 크기).</summary>
        public static Sprite SquareFill => Get(ref _squareFill, "ResearchSquareFill", (x, y) => Fill(Square(x, y, ShapeRadius)));

        /// <summary>④ 레시피 네모 윤곽 (점선 = 변마다 3조각, 틈은 모서리).</summary>
        public static Sprite SquareOutline(NodeOutline outline)
        {
            switch (outline)
            {
                case NodeOutline.Dashed: return Get(ref _squareDashed, "ResearchSquareDashed", (x, y) => Stroke(Square(x, y, ShapeRadius), DashedWidth) * SquareDash(x, y, 3, 0.2f));
                case NodeOutline.Thin: return Get(ref _squareThin, "ResearchSquareThin", (x, y) => Stroke(Square(x, y, ShapeRadius), ThinWidth));
                case NodeOutline.Thick: return Get(ref _squareThick, "ResearchSquareThick", (x, y) => Stroke(Square(x, y, ShapeRadius), ThickWidth));
                default: return Get(ref _squareSolid, "ResearchSquareSolid", (x, y) => Stroke(Square(x, y, ShapeRadius), SolidWidth));
            }
        }

        /// <summary>④ 네모 둘레 진행 테 (Filled Radial360으로 위에서 시계 방향으로 차오름).</summary>
        public static Sprite SquareRing => Get(ref _squareRing, "ResearchSquareRing", (x, y) => Fill(Mathf.Abs(Square(x, y, RingRadius) + RingWidth * 0.5f) - RingWidth * 0.5f));

        /// <summary>④ 해금 선택 필요 배지 (-1 ~ 1): 겹친 카드 두 장 (해금 줄 칩과 같은 "고르기" 그림 — 자물쇠 · 멈춤과 모양이 다름).</summary>
        public static Sprite Rule => Get(ref _rule, "ResearchRule", (x, y) => Supersample(x, y, RuleShape));

        /// <summary>⑥ 다리 마름모 채움 (꼭짓점이 위 · 아래 · 좌 · 우, 꼭짓점 사이 = 모양 크기).</summary>
        public static Sprite DiamondFill => Get(ref _diamondFill, "ResearchDiamondFill", (x, y) => Fill(Diamond(x, y)));

        /// <summary>⑥ 다리 마름모 윤곽 (점선 = 변마다 두 조각, 틈은 꼭짓점 · 변 가운데).</summary>
        public static Sprite DiamondOutline(NodeOutline outline)
        {
            switch (outline)
            {
                case NodeOutline.Dashed: return Get(ref _diamondDashed, "ResearchDiamondDashed", (x, y) => Stroke(Diamond(x, y), DashedWidth) * Dash(x, y, 8, 0f, 0.2f));
                case NodeOutline.Thin: return Get(ref _diamondThin, "ResearchDiamondThin", (x, y) => Stroke(Diamond(x, y), ThinWidth));
                case NodeOutline.Thick: return Get(ref _diamondThick, "ResearchDiamondThick", (x, y) => Stroke(Diamond(x, y), ThickWidth));
                default: return Get(ref _diamondSolid, "ResearchDiamondSolid", (x, y) => Stroke(Diamond(x, y), SolidWidth));
            }
        }

        /// <summary>⑥ 마름모 진행 테 = 윤곽 자리의 띠 (Filled Radial360으로 위 꼭짓점에서 시계 방향으로 차오름 — "테 차오름").</summary>
        public static Sprite DiamondRing => Get(ref _diamondRing, "ResearchDiamondRing", (x, y) => Stroke(Diamond(x, y), RingWidth + 2f));

        // ---------------- ⑧ 연계 연구 방패 ----------------

        /// <summary>
        /// 방패 모양 (모양 반지름 <see cref="ShapeRadius"/> 비율): 위 변 높이 · 곧은 옆 변이 끝나는 높이 · 아래 끝 · 폭 반 · 위 모서리 둥글기 · 아래 끝 둥글기.
        /// 모양 크기 (이미지 칸) 40이면 그림 = 폭 32.8 · 높이 35.2 (위 0.43 · 아래 -0.44 × 크기 — 가운데가 거의 칸 가운데).
        /// </summary>
        public const float ShieldTop = 0.86f, ShieldJoin = 0.12f, ShieldTip = -0.9f, ShieldHalfWidth = 0.82f, ShieldCorner = 0.2f, ShieldTipRound = 0.1f;

        /// <summary>⑧ 연계 방패 채움.</summary>
        public static Sprite ShieldFill => Get(ref _shieldFill, "ResearchShieldFill", (x, y) => Fill(ShieldDistance(x, y)));

        /// <summary>⑧ 연계 방패 윤곽 (점선 = 둘레 12조각, 틈 하나가 위 가운데).</summary>
        public static Sprite ShieldOutline(NodeOutline outline)
        {
            switch (outline)
            {
                case NodeOutline.Dashed: return Get(ref _shieldDashed, "ResearchShieldDashed", (x, y) => Stroke(ShieldDistance(x, y), DashedWidth) * Dash(x, y, 12, 90f, 0.22f));
                case NodeOutline.Thin: return Get(ref _shieldThin, "ResearchShieldThin", (x, y) => Stroke(ShieldDistance(x, y), ThinWidth));
                case NodeOutline.Thick: return Get(ref _shieldThick, "ResearchShieldThick", (x, y) => Stroke(ShieldDistance(x, y), ThickWidth));
                default: return Get(ref _shieldSolid, "ResearchShieldSolid", (x, y) => Stroke(ShieldDistance(x, y), SolidWidth));
            }
        }

        /// <summary>⑧ 방패 진행 테 = 윤곽 자리의 띠 (다리 마름모처럼 — 위 종류 배지 · 아래 상태 배지 자리 밖으로 나가지 않게, Filled Radial360으로 위에서 시계 방향).</summary>
        public static Sprite ShieldRing => Get(ref _shieldRing, "ResearchShieldRing", (x, y) => Stroke(ShieldDistance(x, y), RingWidth + 2f));

        /// <summary>⑧ 해 봄 배지 (-1 ~ 1): 펼친 손 (손바닥 + 손가락 넷 + 엄지) — "직접 해 보면 무료".</summary>
        public static Sprite Hand => Get(ref _hand, "ResearchHand", (x, y) => Supersample(x, y, HandShape));

        /// <summary>⑧ 해 봄 완료 표시 (-1 ~ 1): 체크 (글꼴에 체크 글자가 없어 그림으로).</summary>
        public static Sprite Check => Get(ref _check, "ResearchCheck", (x, y) => Supersample(x, y, CheckShape));

        /// <summary>⑧ 효과 꺼짐 배지 (-1 ~ 1): 경고 세모 (가운데 느낌표 구멍).</summary>
        public static Sprite Warning => Get(ref _warning, "ResearchWarning", (x, y) => Supersample(x, y, WarningShape));

        /// <summary>
        /// 방패까지의 거리 (텍셀, 안 = 음수): 위 = 둥근 모서리 상자 (아래로 끝보다 길게 — 아래는 호가 자름) ∩ (이음 높이 위 ∪ 아래 호 두 개가 만나는 둥근 끝 = vesica).
        /// 아래 호는 이음 높이에서 옆 변과 같은 방향 (세로)이라 이음이 매끈함. 진행 테 끝 빛 자리도 이 거리로 찾음 (<see cref="ShieldRadius"/>).
        /// </summary>
        public static float ShieldDistance(float x, float y)
        {
            float r = ShapeRadius;
            float hw = ShieldHalfWidth * r, top = ShieldTop * r, join = ShieldJoin * r, tip = ShieldTip * r, corner = ShieldCorner * r;
            float bottom = tip - 0.2f * r; // 상자 아래 끝은 방패 끝보다 아래 (끝을 납작하게 자르지 않게)
            float cy = (top + bottom) * 0.5f, hy = (top - bottom) * 0.5f;
            float qx = Mathf.Abs(x) - hw + corner, qy = Mathf.Abs(y - cy) - hy + corner;
            float box = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - corner;
            float h = join - tip;
            float rho = (hw * hw + h * h) / (2f * hw); // 이음 (hw, join)에서 세로로 닿고 끝 (0, tip)을 지나는 원
            float d = rho - hw;
            float t = ShieldTipRound * r;
            float lens = Vesica(x, y - join, rho - t, d) - t;
            float below = Mathf.Min(lens, join - y);
            return Mathf.Max(box, below);
        }

        /// <summary>그 방향 (단위 벡터)으로 방패 윤곽 띠 가운데 (거리 = -inset 텍셀)까지 텍셀 거리 — 진행 테 끝 빛 자리 (상태가 바뀔 때만).</summary>
        public static float ShieldRadius(Vector2 dir, float inset)
        {
            float lo = 0f, hi = Size * 0.6f;
            for (int i = 0; i < 18; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (ShieldDistance(dir.x * mid, dir.y * mid) < -inset)
                    lo = mid;
                else
                    hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        // ---------------- ⑨ 자동화 줄 화살표 칸 ----------------

        /// <summary>
        /// 화살표 칸 (설계 1-4 "오른쪽을 가리키는 화살표 칸 (이어짐)", 모양 반지름 <see cref="ShapeRadius"/> 비율): 폭 반 · 높이 반 · 오른쪽 끝 깊이 · 왼쪽 홈 깊이.
        /// 앞 칸의 끝이 다음 칸의 홈에 들어가 칸끼리 이어져 보임 (끝 · 홈 깊이 = 높이 반 × 비율, 모양 크기 68이면 그림 = 폭 62.6 · 높이 40.8 · 끝 · 홈 14.3).
        /// </summary>
        public const float ArrowHalfWidth = 0.92f, ArrowHalfHeight = 0.6f, ArrowPoint = 0.7f, ArrowNotch = 0.7f;

        /// <summary>⑨ 화살표 칸 채움.</summary>
        public static Sprite ArrowFill => Get(ref _arrowFill, "ResearchArrowFill", (x, y) => Fill(ArrowDistance(x, y)));

        /// <summary>⑨ 화살표 칸 윤곽 (점선 = 둘레 14조각).</summary>
        public static Sprite ArrowOutline(NodeOutline outline)
        {
            switch (outline)
            {
                case NodeOutline.Dashed: return Get(ref _arrowDashed, "ResearchArrowDashed", (x, y) => Stroke(ArrowDistance(x, y), DashedWidth) * Dash(x, y, 14, 90f, 0.22f));
                case NodeOutline.Thin: return Get(ref _arrowThin, "ResearchArrowThin", (x, y) => Stroke(ArrowDistance(x, y), ThinWidth));
                case NodeOutline.Thick: return Get(ref _arrowThick, "ResearchArrowThick", (x, y) => Stroke(ArrowDistance(x, y), ThickWidth));
                default: return Get(ref _arrowSolid, "ResearchArrowSolid", (x, y) => Stroke(ArrowDistance(x, y), SolidWidth));
            }
        }

        /// <summary>⑨ 화살표 칸 진행 테 = 윤곽 자리의 띠 (방패 · 마름모처럼 — 이웃 칸으로 나가지 않게, Filled Radial360으로 위에서 시계 방향).</summary>
        public static Sprite ArrowRing => Get(ref _arrowRing, "ResearchArrowRing", (x, y) => Stroke(ArrowDistance(x, y), RingWidth + 2f));

        private static readonly Vector2[] ArrowCorners = new Vector2[6];

        /// <summary>화살표 칸까지의 거리 (텍셀, 안 = 음수): 꼭짓점 여섯 (왼위 · 오른위 어깨 · 끝 · 오른아래 어깨 · 왼아래 · 홈)의 다각형 (오목 — 홈).</summary>
        public static float ArrowDistance(float x, float y)
        {
            float r = ShapeRadius;
            float w = ArrowHalfWidth * r, h = ArrowHalfHeight * r, point = ArrowPoint * h, notch = ArrowNotch * h;
            var c = ArrowCorners;
            c[0] = new Vector2(-w, h);
            c[1] = new Vector2(w - point, h);
            c[2] = new Vector2(w, 0f);
            c[3] = new Vector2(w - point, -h);
            c[4] = new Vector2(-w, -h);
            c[5] = new Vector2(-w + notch, 0f);
            var p = new Vector2(x, y);
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = c.Length - 1; i < c.Length; j = i++)
            {
                var a = c[j];
                var b = c[i];
                var e = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-6f, e.sqrMagnitude));
                d = Mathf.Min(d, (p - (a + e * t)).sqrMagnitude);
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            d = Mathf.Sqrt(d);
            return inside ? -d : d;
        }

        /// <summary>그 방향 (단위 벡터)으로 화살표 칸 윤곽 띠 가운데 (거리 = -inset 텍셀)까지 텍셀 거리 — 진행 테 끝 빛 자리.</summary>
        public static float ArrowRadius(Vector2 dir, float inset)
        {
            float lo = 0f, hi = Size * 0.6f;
            for (int i = 0; i < 18; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (ArrowDistance(dir.x * mid, dir.y * mid) < -inset)
                    lo = mid;
                else
                    hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        /// <summary>세로 vesica (원 둘 (-d, 0) · (d, 0), 반지름 r이 겹친 곳 — 위아래 끝은 x = 0) 까지의 거리. 정확한 거리라 반지름을 줄이고 빼면 끝이 둥글어짐.</summary>
        private static float Vesica(float px, float py, float r, float d)
        {
            px = Mathf.Abs(px);
            py = Mathf.Abs(py);
            float b = Mathf.Sqrt(Mathf.Max(0f, r * r - d * d));
            return (py - b) * d > px * b
                ? Mathf.Sqrt(px * px + (py - b) * (py - b))
                : Mathf.Sqrt((px + d) * (px + d) + py * py) - r;
        }

        /// <summary>선 텍스처 (가로 = 길이 방향, 세로 = 굵기 방향 부드러운 끝). 점선은 가로 반복 (uvRect 너비 = 길이 / <see cref="DashPeriod"/>).</summary>
        public static Texture2D Line(bool dashed)
        {
            if (dashed)
            {
                if (_lineDashed == null)
                    _lineDashed = LineTexture(32, true);
                return _lineDashed;
            }
            if (_lineSolid == null)
                _lineSolid = LineTexture(4, false);
            return _lineSolid;
        }

        /// <summary>화면을 만들 때 미리 (첫 갱신 도중에 그리느라 끊기지 않게).</summary>
        public static void Warm()
        {
            _ = HexFill; _ = CircleFill; _ = Ring; _ = Glow; _ = Dot; _ = Lock; _ = Pause;
            _ = SquareFill; _ = SquareRing; _ = Rule;
            _ = DiamondFill; _ = DiamondRing;
            _ = ShieldFill; _ = ShieldRing; _ = Hand; _ = Check; _ = Warning;
            _ = ArrowFill; _ = ArrowRing;
            foreach (NodeOutline o in Enum.GetValues(typeof(NodeOutline)))
            {
                _ = HexOutline(o);
                _ = CircleOutline(o);
                _ = SquareOutline(o);
                _ = DiamondOutline(o);
                _ = ShieldOutline(o);
                _ = ArrowOutline(o);
            }
            Line(true);
            Line(false);
        }

        // ---------------- 그리기 ----------------

        private static Sprite Get(ref Sprite cache, string name, Func<float, float, float> alpha)
        {
            if (cache != null)
                return cache;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var pixels = new Color32[Size * Size];
            float c = Size * 0.5f;
            for (int j = 0; j < Size; j++)
            {
                for (int i = 0; i < Size; i++)
                {
                    float a = Mathf.Clamp01(alpha(i + 0.5f - c, j + 0.5f - c));
                    pixels[j * Size + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            cache = Sprite.Create(tex, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            cache.name = name;
            return cache;
        }

        private static Texture2D LineTexture(int width, bool dashed)
        {
            const int height = 16;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = dashed ? "ResearchLineDashed" : "ResearchLineSolid",
                filterMode = FilterMode.Bilinear,
                wrapModeU = dashed ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                wrapModeV = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[width * height];
            for (int j = 0; j < height; j++)
            {
                float d = Mathf.Abs((j + 0.5f) / height - 0.5f) * 2f; // 0 = 가운데, 1 = 끝
                float across = Mathf.Clamp01((1f - d) / 0.4f);
                for (int i = 0; i < width; i++)
                {
                    float along = 1f;
                    if (dashed)
                    {
                        float u = (i + 0.5f) / width; // 한 주기: 앞 55 % = 선
                        along = Mathf.Clamp01(Mathf.Min(u, 0.55f - u) / 0.06f + 0.5f);
                    }
                    pixels[j * width + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(across * along * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>꼭짓점이 위아래인 육각형까지의 거리 (안 = 음수, 모서리 살짝 둥글게).</summary>
        private static float Hex(float x, float y)
        {
            const float round = 3f;
            float a = ShapeRadius * 0.8660254f - round; // 변까지 (둥글린 만큼 안쪽)
            float px = Mathf.Abs(y), py = Mathf.Abs(x); // 평평한 변이 좌우 = 꼭짓점이 위아래
            const float kx = -0.8660254f, ky = 0.5f, kz = 0.57735027f;
            float d = kx * px + ky * py;
            if (d < 0f)
            {
                px -= 2f * d * kx;
                py -= 2f * d * ky;
            }
            px -= Mathf.Clamp(px, -kz * a, kz * a);
            py -= a;
            return Mathf.Sqrt(px * px + py * py) * (py < 0f ? -1f : 1f) - round;
        }

        private static float Circle(float x, float y) => Mathf.Sqrt(x * x + y * y) - ShapeRadius;

        /// <summary>꼭짓점이 위아래 · 좌우인 마름모까지의 거리 (꼭짓점 = 반지름 <see cref="ShapeRadius"/>, 안 = 음수).</summary>
        private static float Diamond(float x, float y) => (Mathf.Abs(x) + Mathf.Abs(y) - ShapeRadius) * 0.70710678f;

        /// <summary>둥근 모서리 네모까지의 거리 (반 변 = half, 안 = 음수).</summary>
        private static float Square(float x, float y, float half)
        {
            float qx = Mathf.Abs(x) - half + SquareRound, qy = Mathf.Abs(y) - half + SquareRound;
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - SquareRound;
        }

        /// <summary>네모 둘레 점선: 변마다 perSide 조각 (변을 따라 잰 자리, 모서리 = 틈). 끝은 부드럽게.</summary>
        private static float SquareDash(float x, float y, int perSide, float gapHalf)
        {
            // 변을 따라 -1 ~ 1 (가장 가까운 변 기준)
            float along = Mathf.Abs(x) >= Mathf.Abs(y) ? y / Mathf.Max(1e-3f, Mathf.Abs(x)) : x / Mathf.Max(1e-3f, Mathf.Abs(y));
            float f = Mathf.Repeat((along + 1f) * 0.5f * perSide, 1f);
            float piece = 2f * ShapeRadius / perSide; // 한 조각 길이 (텍셀)
            return Mathf.Clamp01(Mathf.Min(f - gapHalf, 1f - gapHalf - f) * piece / Aa + 0.5f);
        }

        private static float Fill(float d) => Mathf.Clamp01(0.5f - d / Aa);

        /// <summary>가장자리 안쪽 두께 w의 선.</summary>
        private static float Stroke(float d, float w) => Mathf.Clamp01(0.5f + (w * 0.5f - Mathf.Abs(d + w * 0.5f)) / Aa);

        /// <summary>둘레를 count 조각으로 나눈 점선 (각 조각 가운데 = 선, 시작 각 start°에서 틈). 끝은 부드럽게.</summary>
        private static float Dash(float x, float y, int count, float start, float gapHalf)
        {
            float deg = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            float f = Mathf.Repeat((deg - start) / 360f * count, 1f);
            float arc = 2f * Mathf.PI * ShapeRadius / count; // 한 조각 길이 (텍셀)
            return Mathf.Clamp01(Mathf.Min(f - gapHalf, 1f - gapHalf - f) * arc / Aa + 0.5f);
        }

        private static float Supersample(float x, float y, Func<float, float, bool> shape)
        {
            const int n = 4;
            float scale = 1f / (Size * 0.5f);
            int hit = 0;
            for (int sy = 0; sy < n; sy++)
                for (int sx = 0; sx < n; sx++)
                    if (shape((x + (sx + 0.5f) / n - 0.5f) * scale, (y + (sy + 0.5f) / n - 0.5f) * scale))
                        hit++;
            return hit / (float)(n * n);
        }

        /// <summary>자물쇠 (-1 ~ 1): 둥근 몸통 + 위 고리 + 열쇠 구멍.</summary>
        private static bool LockShape(float u, float v)
        {
            bool body = RoundBox(u, v + 0.3f, 0.6f, 0.4f, 0.14f);
            if (body)
                return !(Disc(u, v + 0.22f, 0.11f) || (Mathf.Abs(u) < 0.05f && v > -0.48f && v < -0.22f));
            float r = Mathf.Sqrt(u * u + (v - 0.32f) * (v - 0.32f));
            bool arc = Mathf.Abs(r - 0.34f) < 0.1f && v >= 0.32f;
            bool legs = Mathf.Abs(Mathf.Abs(u) - 0.34f) < 0.1f && v >= 0.08f && v < 0.32f;
            return arc || legs;
        }

        /// <summary>멈춤 (-1 ~ 1): 세로 막대 둘.</summary>
        private static bool PauseShape(float u, float v)
            => RoundBox(u - 0.32f, v, 0.17f, 0.62f, 0.06f) || RoundBox(u + 0.32f, v, 0.17f, 0.62f, 0.06f);

        /// <summary>해금 선택 (-1 ~ 1): 뒤 카드 윤곽 (왼쪽 위) + 앞 카드 (오른쪽 아래, 채움).</summary>
        private static bool RuleShape(float u, float v)
        {
            bool front = RoundBox(u - 0.16f, v + 0.16f, 0.46f, 0.6f, 0.12f);
            bool back = RoundBox(u + 0.2f, v - 0.2f, 0.46f, 0.6f, 0.12f) && !RoundBox(u + 0.2f, v - 0.2f, 0.3f, 0.44f, 0.06f);
            bool gap = RoundBox(u - 0.16f, v + 0.16f, 0.6f, 0.74f, 0.16f); // 앞 카드 둘레 틈 (두 장이 떨어져 보이게)
            return front || (back && !gap);
        }

        private static readonly float[] FingerTops = { 0.5f, 0.74f, 0.7f, 0.52f };

        /// <summary>펼친 손 (-1 ~ 1): 둥근 손바닥 + 손가락 넷 (가운데가 가장 김) + 왼쪽으로 벌린 엄지.</summary>
        private static bool HandShape(float u, float v)
        {
            if (RoundBox(u - 0.04f, v + 0.3f, 0.4f, 0.36f, 0.16f))
                return true;
            for (int i = 0; i < 4; i++)
                if (Capsule(u, v, -0.27f + i * 0.2f, -0.1f, -0.27f + i * 0.2f, FingerTops[i], 0.085f))
                    return true;
            return Capsule(u, v, -0.34f, -0.4f, -0.74f, 0.02f, 0.1f);
        }

        /// <summary>체크 (-1 ~ 1): 짧은 획 (왼쪽 아래로) + 긴 획 (오른쪽 위로).</summary>
        private static bool CheckShape(float u, float v)
            => Capsule(u, v, -0.62f, 0.02f, -0.18f, -0.44f, 0.14f) || Capsule(u, v, -0.18f, -0.44f, 0.64f, 0.5f, 0.14f);

        /// <summary>경고 세모 (-1 ~ 1): 꼭짓점 위 (0, 0.82) · 아래 두 모서리 (±0.9, -0.7), 가운데 느낌표 (막대 + 점) 구멍.</summary>
        private static bool WarningShape(float u, float v)
        {
            bool inside = v >= -0.7f && 1.52f * Mathf.Abs(u) + 0.9f * v <= 0.9f * 0.82f + 0.02f;
            if (!inside)
                return false;
            bool bar = Mathf.Abs(u) < 0.09f && v > -0.12f && v < 0.42f;
            bool dot = Disc(u, v + 0.38f, 0.11f);
            return !(bar || dot);
        }

        /// <summary>선분 (a → b) 둘레 반지름 r 안인지.</summary>
        private static bool Capsule(float u, float v, float ax, float ay, float bx, float by, float r)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01(((u - ax) * dx + (v - ay) * dy) / Mathf.Max(1e-6f, dx * dx + dy * dy));
            float px = u - (ax + dx * t), py = v - (ay + dy * t);
            return px * px + py * py <= r * r;
        }

        private static bool Disc(float u, float v, float r) => u * u + v * v <= r * r;

        private static bool RoundBox(float u, float v, float hx, float hy, float round)
        {
            float qx = Mathf.Abs(u) - hx + round, qy = Mathf.Abs(v) - hy + round;
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - round <= 0f;
        }
    }

    /// <summary>노드 마우스 받기 (올림 · 내림 · 클릭 · ④ 더블클릭).</summary>
    public sealed class ResearchNodeHit : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action Enter, Exit, Click;
        /// <summary>④ 두 번째 클릭 (<see cref="PointerEventData.clickCount"/> = 2) — 있으면 그때는 Click 대신 이것만 (첫 클릭이 고른 것을 다시 놓지 않게).</summary>
        public Action DoubleClick;

        public void OnPointerEnter(PointerEventData eventData) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exit?.Invoke();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            if (DoubleClick != null && IsDoubleClick(eventData.clickCount))
                DoubleClick();
            else
                Click?.Invoke();
        }

        /// <summary>두 번째 클릭인지 (세 번째부터는 다시 한 번 클릭으로 — 순수, 시험용).</summary>
        public static bool IsDoubleClick(int clickCount) => clickCount == 2;
    }

    /// <summary>
    /// 연구 화면 노드 하나 (설계 1-4 · 1-5 · ③ 모양 결정 2): 육각 (레벨) · 원 (이웃 분야) · ④ 네모 (레시피).
    /// 겹: 빛 번짐 (따로 뒤 묶음) · 어두운 바탕 · 채움 (켜짐) · 진행 테 바탕 · 진행 테 (Filled Radial360 · 위에서 시계 방향) · 테 끝 빛 · 윤곽 · 아이콘 · 배지.
    /// ④ 네모: 안 그림 = 결과 모듈 그림 (<see cref="ModuleData.Icon"/>, 실루엣이면 검은 그림 + 흐린 테두리), 오른쪽 위 = 정거장 개수 "×N", 왼쪽 아래 = 해금 선택 필요 배지.
    /// 모양 바꾸기 (<see cref="SetLook"/>)는 상태가 바뀔 때만, 밝기 (<see cref="Animate"/>)는 프레임마다 (바뀐 만큼만 색을 씀).
    /// </summary>
    public sealed class ResearchNodeGraphic
    {
        public enum Shape
        {
            Hex,
            Circle,
            Square,
            /// <summary>⑥ 다리 마름모 (진행 테는 윤곽 위 띠 — 바깥으로 나가지 않음, 좁은 다리 자리 안).</summary>
            Diamond,
            /// <summary>⑧ 연계 연구 방패 (위 평평 · 아래 뾰족, 진행 테는 윤곽 위 띠 — 위 종류 배지 · 아래 상태 배지 자리 안).</summary>
            Shield,
            /// <summary>⑨ 자동화 줄 화살표 칸 (오른쪽 끝 · 왼쪽 홈, 진행 테는 윤곽 위 띠, 마우스 = 끝 · 홈을 뺀 가운데 상자만 — 이웃 칸과 겹치지 않게).</summary>
            Arrow,
        }

        private static readonly Color BackColor = new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, 0.86f);
        private const float BadgeSize = 20f;
        /// <summary>⑥ 다리 마름모 배지 (좁은 다리 자리 — 배지 바탕 = 이 값 + 4).</summary>
        private const float DiamondBadgeSize = 14f;
        /// <summary>진행 테 = 노드 가장자리에서 이만큼 바깥.</summary>
        private const float RingGap = 6f;
        /// <summary>④ 네모 안 그림 크기 (네모 한 변 대비) · 실루엣 테두리 배율.</summary>
        private const float PictureShare = 0.74f, RimScale = 1.12f;
        /// <summary>④ 개수 배지 높이 · 글 크기.</summary>
        public const float CountHeight = 16f, CountFont = 12f;
        /// <summary>④ 네모 모서리 배지 (멈춤 · 해금 선택) 가운데 = 모서리에서 안쪽으로 (배지 반 12 → 바깥으로 7 = <see cref="ResearchTreeLayout.RecipeBadgeOut"/>).</summary>
        private const float SquareBadgeInset = 5f;
        /// <summary>⑧ 방패 상태 배지 가운데 (모양 크기 대비) — 오른쪽 아래 (방패가 좁아지는 곳, 줄기 쪽). 배지 바깥 끝 = <see cref="ResearchTreeLayout.LinkedDown"/> · <see cref="ResearchTreeLayout.LinkedSide"/> 안.</summary>
        public const float ShieldBadgeX = 0.27f, ShieldBadgeY = -0.3f;

        /// <summary>⑧ 방패 상태 배지 가운데 (노드 안 좌표, 배율 전).</summary>
        public static Vector2 ShieldBadgeAt(float size) => new Vector2(size * ShieldBadgeX, size * ShieldBadgeY);

        /// <summary>⑨ 화살표 칸 상태 배지 가운데 (모양 크기 대비) — 오른쪽 위 어깨 안쪽 (아래는 칸 밑 모듈 그림 자리).</summary>
        public const float ArrowBadgeX = 0.17f, ArrowBadgeY = 0.13f;

        /// <summary>⑩-1 대기열 배지 (작은 글 칩 — 차례 ① ② ③ · ④ 칸 = 담은 수 / 칸 수) 높이 · 글 크기 · 글 좌우 여백.</summary>
        public const float TagHeight = 20f, TagFont = 14f, TagPad = 4f;
        /// <summary>⑨ 화살표 칸 배지는 작게 그대로 (칸이 낮고 오른쪽 위에 상태 배지 — "3/3"이 닿지 않게).</summary>
        public const float ArrowTagHeight = 16f, ArrowTagFont = 12f;

        /// <summary>그 모양의 대기열 배지 높이.</summary>
        public static float TagHeightOf(Shape shape) => shape == Shape.Arrow ? ArrowTagHeight : TagHeight;
        /// <summary>배지 너비 어림 (자리 시험): 차례 "①" · 담은 수 "3/3".</summary>
        public const float TagOrderWidth = 20f, TagCountWidth = 26f;

        /// <summary>
        /// 2026-11-30 화면 확인 (사용자 "배지 + 노드 테두리 점선"): 대기열에 담긴 노드 둘레 점선 테 = 모양 점선을 조금 크게 (육각 · 방패 · 마름모),
        /// 화살표 = 모양 점선 (이웃 칸과 붙어 있어 같은 크기). 밝기가 숨쉼 (색이 아니라 밝기 · 움직임 — 사용자 색약).
        /// 동그라미 점선이 도는 안은 줄기 왼쪽 "Lv.N" 글 끝을 덮어 뺌 (육각 옆 폭 24 → 동그라미 반지름 35).
        /// </summary>
        public const float QueueRingShapeScale = 1.12f;

        /// <summary>
        /// ⑩-1 대기열 배지 가운데 (노드 안 좌표, 배율 전) — 상태 배지 (오른쪽 아래 · 화살표 = 오른쪽 위)와 겹치지 않는 쪽:
        /// 육각 = 왼쪽 위 (Lv 글은 노드 바깥 왼쪽), 방패 = 왼쪽 아래 (위는 해 봄 알약), 마름모 = 왼쪽 위 바깥 변 (아래 둘은 상태 · 규칙 배지, 안 마름모를 덜 가리게),
        /// 화살표 = 왼쪽 위 (상태 배지와 좌우 대칭보다 조금 더 왼쪽 — "3/3"이 닿지 않게). 네모 (레시피) · 동그라미 (이웃) = 없음 (대기열에 넣지 않음).
        /// </summary>
        public static Vector2 TagAt(Shape shape, float size)
        {
            switch (shape)
            {
                case Shape.Hex: return new Vector2(-size * 0.25f, size * 0.3f);
                case Shape.Shield: return new Vector2(-size * 0.29f, size * ShieldBadgeY);
                case Shape.Diamond: return new Vector2(-size * 0.2875f, size * 0.2875f);
                case Shape.Arrow: return new Vector2(-size * 0.2f, size * ArrowBadgeY);
                default: return Vector2.zero;
            }
        }

        /// <summary>상태 배지 가운데 · 한 변 (배지 바탕, 배율 전 — 자리 시험이 대기열 배지와 견줌). 배지가 없는 모양 = 크기 0.</summary>
        public static Rect BadgeRect(Shape shape, float size)
        {
            float b = (shape == Shape.Diamond ? DiamondBadgeSize : BadgeSize) + 4f;
            float corner = size * 0.5f - SquareBadgeInset;
            Vector2 at;
            switch (shape)
            {
                case Shape.Hex: at = new Vector2(size * 0.3f, -size * 0.33f); break;
                case Shape.Diamond: at = new Vector2(size * 0.25f, -size * 0.25f); break;
                case Shape.Shield: at = ShieldBadgeAt(size); break;
                case Shape.Arrow: at = new Vector2(size * ArrowBadgeX, size * ArrowBadgeY); break;
                case Shape.Square: at = new Vector2(corner, -corner); break;
                default: return default;
            }
            return new Rect(at.x - b * 0.5f, at.y - b * 0.5f, b, b);
        }

        /// <summary>그 모양에 대기열 배지가 있는지.</summary>
        public static bool HasTag(Shape shape) => shape == Shape.Hex || shape == Shape.Shield || shape == Shape.Diamond || shape == Shape.Arrow;

        /// <summary>⑨ 화살표 칸 크기 (폭 · 높이, 모양 크기 size 기준 — 배율 전).</summary>
        public static Vector2 ArrowExtent(float size)
            => new Vector2(size * ResearchNodeSprites.ArrowHalfWidth, size * ResearchNodeSprites.ArrowHalfHeight);

        /// <summary>⑨ 화살표 칸의 끝 · 홈 깊이 (모양 크기 size 기준).</summary>
        public static float ArrowTipDepth(float size)
            => size * ResearchNodeSprites.ArrowHalfHeight * ResearchNodeSprites.ArrowPoint * 0.5f;

        private readonly Shape _shape;
        private readonly float _size;
        private readonly RectTransform _glowRect;
        private readonly Image _glow, _back, _fill, _outline, _track, _ring, _head, _badgeBack, _badge;
        private readonly TMP_Text _icon;
        // ④ 네모만
        private Image _picture, _rim, _ruleBack, _rule;
        private RectTransform _countRect;
        private TMP_Text _countText;
        // ⑩-1 대기열 배지 (육각 · 방패 · 마름모 · 화살표)
        private RectTransform _tagRect;
        private TMP_Text _tagText;
        private string _tagShown;
        private Image _queueRing;
        private bool _queueOn;
        private float _tagHeight = TagHeight;
        private Sprite _pictureSprite;
        private bool _hasPicture;
        private int _countShown = -1;
        private bool _ruleShown;
        private NodeLook _look;
        private bool _hasLook;
        private float _progress;
        private float _scale = 1f;
        private string _iconName;
        private float _shownB = -1f, _shownGlow = -1f, _shownHead = -1f, _shownBump = -1f;

        public RectTransform Root { get; }
        public NodeLook Look => _look;
        /// <summary>모양 크기 (육각 높이 · 원 지름 · 네모 한 변, 배율 전).</summary>
        public float Size => _size;

        private ResearchNodeGraphic(Shape shape, float size, RectTransform root, RectTransform glowRect, Image glow, Image back, Image fill, Image outline,
            Image track, Image ring, Image head, Image badgeBack, Image badge, TMP_Text icon)
        {
            _shape = shape;
            _size = size;
            Root = root;
            _glowRect = glowRect;
            _glow = glow;
            _back = back;
            _fill = fill;
            _outline = outline;
            _track = track;
            _ring = ring;
            _head = head;
            _badgeBack = badgeBack;
            _badge = badge;
            _icon = icon;
        }

        private static Sprite FillSprite(Shape shape)
        {
            switch (shape)
            {
                case Shape.Hex: return ResearchNodeSprites.HexFill;
                case Shape.Square: return ResearchNodeSprites.SquareFill;
                case Shape.Diamond: return ResearchNodeSprites.DiamondFill;
                case Shape.Shield: return ResearchNodeSprites.ShieldFill;
                case Shape.Arrow: return ResearchNodeSprites.ArrowFill;
                default: return ResearchNodeSprites.CircleFill;
            }
        }

        private static Sprite OutlineSprite(Shape shape, NodeOutline outline)
        {
            switch (shape)
            {
                case Shape.Hex: return ResearchNodeSprites.HexOutline(outline);
                case Shape.Square: return ResearchNodeSprites.SquareOutline(outline);
                case Shape.Diamond: return ResearchNodeSprites.DiamondOutline(outline);
                case Shape.Shield: return ResearchNodeSprites.ShieldOutline(outline);
                case Shape.Arrow: return ResearchNodeSprites.ArrowOutline(outline);
                default: return ResearchNodeSprites.CircleOutline(outline);
            }
        }

        /// <param name="parent">노드 묶음 (선 · 빛 점보다 앞)</param>
        /// <param name="glowParent">빛 번짐 묶음 (선보다 뒤 — 이웃 노드 윤곽 위로 번지지 않게)</param>
        /// <param name="badges">⑥ 상태 · 해금 선택 배지를 만들지 (다리 안 마름모 = 없음 — 바깥 테가 둘 다 맡음)</param>
        public static ResearchNodeGraphic Create(HoloUi ui, RectTransform parent, RectTransform glowParent, Shape shape, float size, float iconSize, string name, bool badges = true)
        {
            var root = HoloUi.Rect(name, parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = shape == Shape.Hex ? new Vector2(size * 0.866f, size)
                : shape == Shape.Shield ? new Vector2(size * ResearchNodeSprites.ShieldHalfWidth, size * (ResearchNodeSprites.ShieldTop - ResearchNodeSprites.ShieldTip) * 0.5f)
                : shape == Shape.Arrow ? ArrowExtent(size)
                : new Vector2(size, size);

            var glowRect = HoloUi.Rect(name + "Glow", glowParent);
            glowRect.anchorMin = glowRect.anchorMax = glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.sizeDelta = Vector2.one * size * 2.3f;
            var glow = Img(glowRect, ResearchNodeSprites.Glow, Color.clear);

            float image = ResearchNodeSprites.ImageSize(size);
            var back = Child(root, "Back", image, FillSprite(shape), BackColor);
            back.raycastTarget = true; // 마우스 받기 (상자 모양 — 노드가 작아 충분)
            var fill = Child(root, "Fill", image, FillSprite(shape), Color.clear);
            if (shape == Shape.Arrow)
            {
                // ⑨ 마우스 = 끝 · 홈을 뺀 가운데 상자 (이웃 칸과 겹치는 끝 · 홈은 받지 않음 — 이어진 칸의 올림 · 내림이 깜빡이지 않게)
                back.raycastTarget = false;
                var extent = ArrowExtent(size);
                var hitRect = HoloUi.Rect("Hit", root);
                hitRect.anchorMin = hitRect.anchorMax = hitRect.pivot = new Vector2(0.5f, 0.5f);
                hitRect.anchoredPosition = Vector2.zero;
                hitRect.sizeDelta = new Vector2(extent.x - 2f * ArrowTipDepth(size), extent.y);
                var hit = hitRect.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;
            }
            float ringImage = shape == Shape.Diamond || shape == Shape.Shield || shape == Shape.Arrow
                ? image // ⑥ 마름모 · ⑧ 방패 · ⑨ 화살표 = 윤곽 위 띠 (좁은 자리 · 배지 자리 밖으로 나가지 않게)
                : (size * 0.5f + RingGap) * ResearchNodeSprites.Size * 0.5f / ResearchNodeSprites.RingRadius * 2f; // 테 반지름 = 노드 반 + 6
            var ringSprite = shape == Shape.Square ? ResearchNodeSprites.SquareRing : shape == Shape.Diamond ? ResearchNodeSprites.DiamondRing
                : shape == Shape.Shield ? ResearchNodeSprites.ShieldRing : shape == Shape.Arrow ? ResearchNodeSprites.ArrowRing : ResearchNodeSprites.Ring;
            var track = Child(root, "RingTrack", ringImage, ringSprite, Color.clear);
            var ring = Child(root, "Ring", ringImage, ringSprite, Color.clear);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = true;
            ring.fillAmount = 0f;
            var head = Child(root, "RingHead", 14f, ResearchNodeSprites.Dot, Color.clear);

            Image rim = null, picture = null;
            if (shape == Shape.Square) // ④ 결과 모듈 그림 (윤곽 밑 — 실루엣 테두리 = 같은 그림을 조금 크게 흐린 강조색으로 뒤에)
            {
                rim = Child(root, "PictureRim", size * PictureShare * RimScale, null, Color.clear);
                rim.preserveAspect = true;
                picture = Child(root, "Picture", size * PictureShare, null, Color.clear);
                picture.preserveAspect = true;
                rim.enabled = picture.enabled = false;
            }
            Image queueRing = null;
            if (badges && HasTag(shape))
            {
                // 대기열 점선 테 (윤곽 밑 · 진행 테와 같은 층 — 담긴 노드는 아직 시작 전이라 진행 테가 비어 있음)
                var queueSprite = OutlineSprite(shape, NodeOutline.Dashed);
                float queueImage = shape == Shape.Arrow ? image : image * QueueRingShapeScale;
                queueRing = Child(root, "QueueRing", queueImage, queueSprite, Color.clear);
                queueRing.enabled = false;
            }
            var outline = Child(root, "Outline", image, OutlineSprite(shape, NodeOutline.Solid), Color.clear);

            var icon = ui.Label(root, "", iconSize, TextAlignmentOptions.Center);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.rectTransform.anchoredPosition = Vector2.zero;
            icon.rectTransform.sizeDelta = new Vector2(size, size);

            Image badgeBack = null, badge = null;
            // ⑥ 마름모 배지 = 아래 두 변 가운데 (꼭짓점 사이 상자 안), 좁은 자리라 조금 작게
            float badgeSize = shape == Shape.Diamond ? DiamondBadgeSize : BadgeSize;
            if (badges && (shape == Shape.Hex || shape == Shape.Square || shape == Shape.Diamond || shape == Shape.Shield || shape == Shape.Arrow))
            {
                // 육각 = 오른쪽 아래 · 마름모 = 아래 두 변 가운데 · 방패 = 오른쪽 아래 · 화살표 = 오른쪽 위 · ④ 네모 = 모서리 (바깥으로 ResearchTreeLayout.RecipeBadgeOut까지만) — ⑩-1 대기열 배지 시험과 같은 값 (BadgeRect)
                var at = BadgeRect(shape, size).center;
                badgeBack = Child(root, "BadgeBack", badgeSize + 4f, ResearchNodeSprites.CircleFill, new Color(BackColor.r, BackColor.g, BackColor.b, 0.95f));
                badgeBack.rectTransform.anchoredPosition = at;
                badge = Child(root, "Badge", badgeSize * 0.72f, ResearchNodeSprites.Lock, new Color(HudTheme.HoloBright.r, HudTheme.HoloBright.g, HudTheme.HoloBright.b, 0.95f));
                badge.rectTransform.anchoredPosition = at;
                badgeBack.enabled = badge.enabled = false;
            }
            var node = new ResearchNodeGraphic(shape, size, root, glowRect, glow, back, fill, outline, track, ring, head, badgeBack, badge, icon);
            if (badges && HasTag(shape))
            {
                // ⑩-1 대기열 배지 (어두운 칩 + 밝은 글 — 레시피 "×N" 개수 배지와 같은 꼴, 안 쓰면 꺼 둠)
                var tag = HoloUi.Rect("QueueTag", root);
                tag.anchorMin = tag.anchorMax = tag.pivot = new Vector2(0.5f, 0.5f);
                tag.anchoredPosition = TagAt(shape, size);
                float tagHeight = TagHeightOf(shape);
                tag.sizeDelta = new Vector2(tagHeight, tagHeight);
                var tagBack = tag.gameObject.AddComponent<Image>();
                tagBack.sprite = ui.ButtonSprite;
                tagBack.type = Image.Type.Sliced;
                var bright = HudTheme.HoloBright;
                tagBack.color = new Color(bright.r, bright.g, bright.b, 0.95f); // 밝은 칩 + 어두운 굵은 숫자 (작은 어두운 칩은 잘 안 보였음 — 2026-11-30 화면 확인)
                tagBack.raycastTarget = false;
                var tagText = ui.Label(tag, "", shape == Shape.Arrow ? ArrowTagFont : TagFont, TextAlignmentOptions.Center);
                HoloUi.Stretch(tagText.rectTransform);
                tagText.fontStyle = FontStyles.Bold;
                tagText.color = new Color(0.02f, 0.06f, 0.1f, 1f);
                tagText.raycastTarget = false;
                node._tagRect = tag;
                node._tagText = tagText;
                node._queueRing = queueRing;
                node._tagHeight = tagHeight;
                tag.gameObject.SetActive(false);
            }
            if (badges && shape == Shape.Diamond)
            {
                // ⑥ 왼쪽 아래 변 = 효과 규칙 닫힘 (해금 선택 배지와 같은 그림 — 연구는 되고 효과는 규칙이 열리면)
                var ruleAt = new Vector2(-size * 0.25f, -size * 0.25f);
                node._ruleBack = Child(root, "RuleBack", badgeSize + 4f, ResearchNodeSprites.CircleFill, new Color(BackColor.r, BackColor.g, BackColor.b, 0.95f));
                node._ruleBack.rectTransform.anchoredPosition = ruleAt;
                node._rule = Child(root, "Rule", badgeSize * 0.78f, ResearchNodeSprites.Rule, new Color(HudTheme.HoloBright.r, HudTheme.HoloBright.g, HudTheme.HoloBright.b, 0.95f));
                node._rule.rectTransform.anchoredPosition = ruleAt;
                node._ruleBack.enabled = node._rule.enabled = false;
            }
            if (shape == Shape.Square)
            {
                node._rim = rim;
                node._picture = picture;
                if (!badges)
                    return node; // ⑥ 다리 자리의 지나는 레시피 그림 (배지 · 개수 없음)
                // 왼쪽 아래 = 해금 선택 필요 (상태 배지와 따로 — 상태는 그대로, 설계 1-4 표 끝 줄)
                float corner = size * 0.5f - SquareBadgeInset;
                var ruleAt = new Vector2(-corner, -corner);
                node._ruleBack = Child(root, "RuleBack", BadgeSize + 4f, ResearchNodeSprites.CircleFill, new Color(BackColor.r, BackColor.g, BackColor.b, 0.95f));
                node._ruleBack.rectTransform.anchoredPosition = ruleAt;
                node._rule = Child(root, "Rule", BadgeSize * 0.78f, ResearchNodeSprites.Rule, new Color(HudTheme.HoloBright.r, HudTheme.HoloBright.g, HudTheme.HoloBright.b, 0.95f));
                node._rule.rectTransform.anchoredPosition = ruleAt;
                node._ruleBack.enabled = node._rule.enabled = false;
                // 오른쪽 위 = 정거장 개수 "×N" (작은 숫자 배지 하나 — 점을 여러 개 찍지 않음)
                var count = HoloUi.Rect("Count", root);
                count.anchorMin = count.anchorMax = new Vector2(0.5f, 0.5f);
                count.pivot = new Vector2(1f, 0.5f); // 오른쪽 끝 고정 · 안쪽으로 늘어남 (숫자가 길어져도 옆 네모로 넘어가지 않게)
                count.anchoredPosition = new Vector2(size * 0.5f + 3f, size * 0.5f - CountHeight * 0.5f + 3f);
                count.sizeDelta = new Vector2(26f, CountHeight);
                var countBack = count.gameObject.AddComponent<Image>();
                countBack.sprite = ui.ButtonSprite;
                countBack.type = Image.Type.Sliced;
                countBack.color = new Color(0.02f, 0.06f, 0.1f, 0.92f);
                countBack.raycastTarget = false;
                var countText = ui.Label(count, "", CountFont, TextAlignmentOptions.Center);
                HoloUi.Stretch(countText.rectTransform);
                countText.color = HudTheme.HoloBright;
                node._countRect = count;
                node._countText = countText;
                count.gameObject.SetActive(false);
            }
            return node;
        }

        private static Image Child(RectTransform parent, string name, float size, Sprite sprite, Color color)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            return Img(rt, sprite, color);
        }

        private static Image Img(RectTransform rt, Sprite sprite, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>마우스 받기를 붙임 (올림 · 내림 · 클릭 · ④ 더블클릭).</summary>
        public void Listen(Action enter, Action exit, Action click, Action doubleClick = null)
        {
            var hit = Root.gameObject.GetComponent<ResearchNodeHit>() ?? Root.gameObject.AddComponent<ResearchNodeHit>();
            hit.Enter = enter;
            hit.Exit = exit;
            hit.Click = click;
            hit.DoubleClick = doubleClick;
        }

        /// <summary>⑥ 마우스를 받지 않음 (다리 안 마름모 · 지나는 레시피 그림 — 바깥 테 하나가 받아 올림 · 내림이 깜빡이지 않게).</summary>
        public void DisableHit() => _back.raycastTarget = false;

        /// <summary>자리 (연구 화면 가운데 기준) · 배율 (줄기가 줄어든 화면).</summary>
        public void Place(Vector2 position, float scale)
        {
            Root.anchoredPosition = position;
            _glowRect.anchoredPosition = position;
            _scale = scale;
            Root.localScale = new Vector3(scale, scale, 1f);
            _glowRect.localScale = Root.localScale;
            _shownBump = -1f;
        }

        public Vector2 Position => Root.anchoredPosition;

        /// <summary>안 아이콘 (HUD 아이콘 이름, null = 없음) — 바뀔 때만 다시 씀.</summary>
        public void SetIcon(string name)
        {
            if (name == _iconName)
                return;
            _iconName = name;
            _icon.SetText(string.IsNullOrEmpty(name) ? "" : HudTheme.Icon(name));
        }

        /// <summary>
        /// ④ 네모 안 그림: 결과 모듈 그림 (null + show = 그림이 없는 모듈 → HUD "module" 아이콘으로 대신, show = false = 비움 — 공개 전).
        /// 실루엣 여부는 <see cref="NodeLook.Silhouette"/> (<see cref="SetLook"/>).
        /// </summary>
        public void SetPicture(Sprite sprite, bool show)
        {
            if (_picture == null)
                return;
            SetIcon(show && sprite == null ? "module" : null);
            bool has = show && sprite != null;
            if (has == _hasPicture && sprite == _pictureSprite)
                return;
            _hasPicture = has;
            _pictureSprite = sprite;
            _picture.sprite = sprite;
            _rim.sprite = sprite;
            _picture.enabled = has;
            _rim.enabled = has && _look.Silhouette;
            _shownB = -1f;
        }

        /// <summary>④ 정거장 개수 배지 "×N" (0 = 없음) — 바뀔 때만 다시 씀.</summary>
        public void SetCount(int count)
        {
            if (_countRect == null || count == _countShown)
                return;
            _countShown = count;
            bool on = count > 0;
            if (_countRect.gameObject.activeSelf != on)
                _countRect.gameObject.SetActive(on);
            if (!on)
                return;
            string text = count > 99 ? "×99+" : "×" + count;
            _countText.SetText(text);
            float w = _countText.GetPreferredValues(text, 200f, 0f).x;
            _countRect.sizeDelta = new Vector2(Mathf.Ceil(w) + 8f, CountHeight);
        }

        /// <summary>⑩-1 대기열 배지 글 (null · 빈 글 = 숨김, <see cref="ResearchQueueUi.Tag"/> · <see cref="ResearchQueueUi.CountTag"/>) — 바뀔 때만 다시 씀. 배지가 없는 모양은 아무것도 안 함.</summary>
        public void SetTag(string text)
        {
            if (_tagRect == null || text == _tagShown)
                return;
            _tagShown = text;
            bool on = !string.IsNullOrEmpty(text);
            if (_tagRect.gameObject.activeSelf != on)
                _tagRect.gameObject.SetActive(on);
            // 점선 테 = 차례 배지일 때만 (④ 칸의 담은 수 "n/3"은 담긴 노드가 아님)
            _queueOn = on && text.IndexOf('/') < 0;
            if (_queueRing != null && _queueRing.enabled != _queueOn)
                _queueRing.enabled = _queueOn;
            if (!on)
                return;
            _tagText.SetText(text);
            float w = _tagText.GetPreferredValues(text, 200f, 0f).x;
            _tagRect.sizeDelta = new Vector2(Mathf.Max(_tagHeight, Mathf.Ceil(w) + 2f * TagPad), _tagHeight);
        }

        /// <summary>④ 해금 선택 필요 배지 (합성 단계 규칙이 닫힘).</summary>
        public void SetRuleBadge(bool on)
        {
            if (_rule == null || on == _ruleShown)
                return;
            _ruleShown = on;
            _rule.enabled = _ruleBack.enabled = on;
        }

        /// <summary>상태 모양 (윤곽 · 채움 · 테 · 배지)과 진행률.</summary>
        public void SetLook(NodeLook look, float progress)
        {
            if (!_hasLook || !look.SameShape(_look))
            {
                _outline.sprite = OutlineSprite(_shape, look.Outline);
                if (_rim != null)
                    _rim.enabled = _hasPicture && look.Silhouette;
                _fill.enabled = look.Filled;
                _track.enabled = _ring.enabled = look.Ring;
                if (_badge != null)
                {
                    bool badge = look.Badge != NodeBadge.None;
                    _badge.enabled = _badgeBack.enabled = badge;
                    if (badge)
                        _badge.sprite = look.Badge == NodeBadge.Lock ? ResearchNodeSprites.Lock
                            : look.Badge == NodeBadge.Warning ? ResearchNodeSprites.Warning : ResearchNodeSprites.Pause;
                }
            }
            _look = look;
            _hasLook = true;
            progress = Mathf.Clamp01(progress);
            if (!Mathf.Approximately(progress, _progress) || !look.Ring)
            {
                _progress = look.Ring ? progress : 0f;
                _ring.fillAmount = _progress;
                if (look.Ring)
                {
                    float angle = (90f - 360f * _progress) * Mathf.Deg2Rad; // 위에서 시계 방향
                    float radius = _size * 0.5f + RingGap;
                    var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    if (_shape == Shape.Square) // 네모 테: 그 방향의 테 위 (모서리 둥글기는 무시)
                        radius /= Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
                    else if (_shape == Shape.Diamond) // ⑥ 마름모 테 = 윤곽 위 (꼭짓점 반지름 = 크기 반, 띠 가운데)
                        radius = (_size * 0.5f - 2f) / Mathf.Max(1e-3f, Mathf.Abs(dir.x) + Mathf.Abs(dir.y));
                    else if (_shape == Shape.Shield) // ⑧ 방패 테 = 윤곽 위 띠 가운데 (거리로 찾음, 1 텍셀 = 크기 / 120)
                        radius = ResearchNodeSprites.ShieldRadius(dir, (ResearchNodeSprites.RingWidth + 2f) * 0.5f) * _size / (2f * ResearchNodeSprites.ShapeRadius);
                    else if (_shape == Shape.Arrow) // ⑨ 화살표 테 = 윤곽 위 띠 가운데 (방패와 같은 방법)
                        radius = ResearchNodeSprites.ArrowRadius(dir, (ResearchNodeSprites.RingWidth + 2f) * 0.5f) * _size / (2f * ResearchNodeSprites.ShapeRadius);
                    _head.rectTransform.anchoredPosition = dir * radius;
                }
            }
            _shownB = -1f; // 다음 Animate에서 색을 다시
        }

        /// <summary>프레임마다: 밝기 (움직임) · 빛 번짐 · 완료 번쩍 · 마우스 올림.</summary>
        /// <param name="extraGlow">흐르는 빛 점이 지나갈 때 더할 빛 번짐</param>
        /// <param name="flash">완료 번쩍 (1 → 0)</param>
        /// <param name="hover">마우스 올림 (0 / 1)</param>
        /// <param name="mark">⑤ 해금 줄 칩이 막는 노드 숨쉬기 (0 → 1 → 0, <see cref="NodeLooks.Mark"/>) — 윤곽이 거의 가장 밝게 + 빛 번짐</param>
        public void Animate(float time, float extraGlow = 0f, float flash = 0f, float hover = 0f, float mark = 0f)
        {
            if (!_hasLook)
                return;
            float b = Mathf.Clamp01(_look.At(time) + 0.1f * hover);
            if (mark > 0f)
                b = Mathf.Lerp(b, 1f, NodeLooks.MarkLift * mark);
            float glow = Mathf.Clamp01(_look.Glow + extraGlow + 0.8f * flash + NodeLooks.MarkGlow * mark);
            if (Mathf.Abs(b - _shownB) > 0.003f)
            {
                _shownB = b;
                _outline.color = NodeLooks.Tint(b);
                if (_look.Filled)
                    _fill.color = NodeLooks.Tint(1f, 0.32f * b);
                if (_look.Ring)
                {
                    _track.color = NodeLooks.Tint(b, 0.28f);
                    _ring.color = NodeLooks.Tint(b);
                }
                _icon.color = new Color(1f, 1f, 1f, Mathf.Clamp(b * 1.1f, 0.25f, 1f));
                if (_hasPicture)
                {
                    if (_look.Silhouette) // 검은 실루엣 + 흐린 강조색 테두리 (어두운 바탕에서도 모양이 보이게)
                    {
                        _picture.color = new Color(0f, 0f, 0f, 0.92f);
                        _rim.color = NodeLooks.Tint(b, 0.5f);
                    }
                    else
                        _picture.color = new Color(1f, 1f, 1f, Mathf.Clamp(b, 0.3f, 1f));
                }
            }
            if (Mathf.Abs(glow - _shownGlow) > 0.003f)
            {
                _shownGlow = glow;
                var a = HudTheme.HoloBright;
                _glow.color = new Color(a.r, a.g, a.b, glow);
            }
            float head = _look.Ring && _look.Motion == NodeMotion.Flow && _progress > 0.005f ? 0.55f + 0.45f * Mathf.Sin(time * 5.2f) : 0f;
            if (Mathf.Abs(head - _shownHead) > 0.01f)
            {
                _shownHead = head;
                _head.color = new Color(1f, 1f, 1f, head);
            }
            if (_queueOn && _queueRing != null)
            {
                var q = HudTheme.HoloBright;
                _queueRing.color = new Color(q.r, q.g, q.b, 0.55f + 0.35f * (0.5f + 0.5f * Mathf.Sin(time * 3.1f)));
            }
            float bump = 1f + 0.12f * flash + 0.05f * hover;
            if (Mathf.Abs(bump - _shownBump) > 0.002f)
            {
                _shownBump = bump;
                Root.localScale = new Vector3(_scale * bump, _scale * bump, 1f);
            }
        }

        public void SetVisible(bool on)
        {
            if (Root.gameObject.activeSelf != on)
                Root.gameObject.SetActive(on);
            if (_glowRect.gameObject.activeSelf != on)
                _glowRect.gameObject.SetActive(on);
        }
    }

    /// <summary>노드 사이 선 하나 (실선 · 점선, 부드러운 끝). 밝기는 색으로 (바뀐 만큼만 씀).</summary>
    public sealed class ResearchLink
    {
        private readonly RectTransform _rt;
        private readonly RawImage _image;
        private bool _dashed;
        private float _length;
        private Color _shown = new Color(-1f, 0f, 0f, 0f);

        private ResearchLink(RectTransform rt, RawImage image)
        {
            _rt = rt;
            _image = image;
        }

        public static ResearchLink Create(RectTransform parent, string name)
        {
            var rt = HoloUi.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var image = rt.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = ResearchNodeSprites.Line(false);
            image.color = Color.clear;
            return new ResearchLink(rt, image);
        }

        /// <summary>a → b, 굵기 (캔버스 단위), 점선 여부.</summary>
        public void Set(Vector2 a, Vector2 b, float thickness, bool dashed)
        {
            var d = b - a;
            float length = d.magnitude;
            bool on = length > 0.5f;
            if (_image.enabled != on)
                _image.enabled = on;
            if (!on)
                return;
            _rt.anchoredPosition = (a + b) * 0.5f;
            _rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _rt.sizeDelta = new Vector2(length, thickness);
            if (dashed != _dashed || !Mathf.Approximately(length, _length))
            {
                _dashed = dashed;
                _length = length;
                _image.texture = ResearchNodeSprites.Line(dashed);
                _image.uvRect = dashed ? new Rect(0f, 0f, length / ResearchNodeSprites.DashPeriod, 1f) : new Rect(0f, 0f, 1f, 1f);
            }
        }

        public void SetColor(Color color)
        {
            if (Mathf.Abs(color.r - _shown.r) + Mathf.Abs(color.g - _shown.g) + Mathf.Abs(color.b - _shown.b) + Mathf.Abs(color.a - _shown.a) < 0.006f)
                return;
            _shown = color;
            _image.color = color;
        }
    }
}
