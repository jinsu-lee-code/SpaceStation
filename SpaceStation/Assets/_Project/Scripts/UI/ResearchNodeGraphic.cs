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

        public NodeLook(NodeOutline outline, bool ring, bool filled, float brightness, float peak, NodeMotion motion, NodeBadge badge, float glow)
        {
            Outline = outline;
            Ring = ring;
            Filled = filled;
            Brightness = brightness;
            Peak = peak;
            Motion = motion;
            Badge = badge;
            Glow = glow;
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

        public bool SameShape(NodeLook other) => Outline == other.Outline && Ring == other.Ring && Filled == other.Filled && Badge == other.Badge;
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

        /// <summary>숨쉬기 0 → 1 → 0 (2초, 부드럽게) — 노드 · 다음 노드로 가는 선이 같은 박자.</summary>
        public static float Breath(float time) => 0.5f - 0.5f * Mathf.Cos(time * (2f * Mathf.PI / BreatheSeconds));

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
        private static Texture2D _lineSolid, _lineDashed;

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
            foreach (NodeOutline o in Enum.GetValues(typeof(NodeOutline)))
            {
                _ = HexOutline(o);
                _ = CircleOutline(o);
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

        private static bool Disc(float u, float v, float r) => u * u + v * v <= r * r;

        private static bool RoundBox(float u, float v, float hx, float hy, float round)
        {
            float qx = Mathf.Abs(u) - hx + round, qy = Mathf.Abs(v) - hy + round;
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - round <= 0f;
        }
    }

    /// <summary>노드 마우스 받기 (올림 · 내림 · 클릭).</summary>
    public sealed class ResearchNodeHit : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action Enter, Exit, Click;

        public void OnPointerEnter(PointerEventData eventData) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exit?.Invoke();

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Click?.Invoke();
        }
    }

    /// <summary>
    /// 연구 화면 노드 하나 (설계 1-4 · 1-5 · ③ 모양 결정 2): 육각 (레벨) 또는 원 (이웃 분야).
    /// 겹: 빛 번짐 (따로 뒤 묶음) · 어두운 바탕 · 채움 (켜짐) · 진행 테 바탕 · 진행 테 (Filled Radial360 · 위에서 시계 방향) · 테 끝 빛 · 윤곽 · 아이콘 · 배지.
    /// 모양 바꾸기 (<see cref="SetLook"/>)는 상태가 바뀔 때만, 밝기 (<see cref="Animate"/>)는 프레임마다 (바뀐 만큼만 색을 씀).
    /// </summary>
    public sealed class ResearchNodeGraphic
    {
        public enum Shape
        {
            Hex,
            Circle,
        }

        private static readonly Color BackColor = new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, 0.86f);
        private const float BadgeSize = 20f;
        /// <summary>진행 테 = 노드 가장자리에서 이만큼 바깥.</summary>
        private const float RingGap = 6f;

        private readonly Shape _shape;
        private readonly float _size;
        private readonly RectTransform _glowRect;
        private readonly Image _glow, _back, _fill, _outline, _track, _ring, _head, _badgeBack, _badge;
        private readonly TMP_Text _icon;
        private NodeLook _look;
        private bool _hasLook;
        private float _progress;
        private float _scale = 1f;
        private string _iconName;
        private float _shownB = -1f, _shownGlow = -1f, _shownHead = -1f, _shownBump = -1f;

        public RectTransform Root { get; }
        public NodeLook Look => _look;
        /// <summary>모양 크기 (육각 높이 · 원 지름, 배율 전).</summary>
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

        /// <param name="parent">노드 묶음 (선 · 빛 점보다 앞)</param>
        /// <param name="glowParent">빛 번짐 묶음 (선보다 뒤 — 이웃 노드 윤곽 위로 번지지 않게)</param>
        public static ResearchNodeGraphic Create(HoloUi ui, RectTransform parent, RectTransform glowParent, Shape shape, float size, float iconSize, string name)
        {
            var root = HoloUi.Rect(name, parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = shape == Shape.Hex ? new Vector2(size * 0.866f, size) : new Vector2(size, size);

            var glowRect = HoloUi.Rect(name + "Glow", glowParent);
            glowRect.anchorMin = glowRect.anchorMax = glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.sizeDelta = Vector2.one * size * 2.3f;
            var glow = Img(glowRect, ResearchNodeSprites.Glow, Color.clear);

            float image = ResearchNodeSprites.ImageSize(size);
            var back = Child(root, "Back", image, shape == Shape.Hex ? ResearchNodeSprites.HexFill : ResearchNodeSprites.CircleFill, BackColor);
            back.raycastTarget = true; // 마우스 받기 (상자 모양 — 노드가 작아 충분)
            var fill = Child(root, "Fill", image, shape == Shape.Hex ? ResearchNodeSprites.HexFill : ResearchNodeSprites.CircleFill, Color.clear);
            float ringImage = (size * 0.5f + RingGap) * ResearchNodeSprites.Size * 0.5f / ResearchNodeSprites.RingRadius * 2f; // 테 반지름 = 노드 반 + 6
            var track = Child(root, "RingTrack", ringImage, ResearchNodeSprites.Ring, Color.clear);
            var ring = Child(root, "Ring", ringImage, ResearchNodeSprites.Ring, Color.clear);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = true;
            ring.fillAmount = 0f;
            var head = Child(root, "RingHead", 14f, ResearchNodeSprites.Dot, Color.clear);
            var outline = Child(root, "Outline", image, shape == Shape.Hex ? ResearchNodeSprites.HexOutline(NodeOutline.Solid) : ResearchNodeSprites.CircleOutline(NodeOutline.Solid), Color.clear);

            var icon = ui.Label(root, "", iconSize, TextAlignmentOptions.Center);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.rectTransform.anchoredPosition = Vector2.zero;
            icon.rectTransform.sizeDelta = new Vector2(size, size);

            Image badgeBack = null, badge = null;
            if (shape == Shape.Hex)
            {
                var at = new Vector2(size * 0.3f, -size * 0.33f);
                badgeBack = Child(root, "BadgeBack", BadgeSize + 4f, ResearchNodeSprites.CircleFill, new Color(BackColor.r, BackColor.g, BackColor.b, 0.95f));
                badgeBack.rectTransform.anchoredPosition = at;
                badge = Child(root, "Badge", BadgeSize * 0.72f, ResearchNodeSprites.Lock, new Color(HudTheme.HoloBright.r, HudTheme.HoloBright.g, HudTheme.HoloBright.b, 0.95f));
                badge.rectTransform.anchoredPosition = at;
                badgeBack.enabled = badge.enabled = false;
            }
            return new ResearchNodeGraphic(shape, size, root, glowRect, glow, back, fill, outline, track, ring, head, badgeBack, badge, icon);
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

        /// <summary>마우스 받기를 붙임 (올림 · 내림 · 클릭).</summary>
        public void Listen(Action enter, Action exit, Action click)
        {
            var hit = Root.gameObject.GetComponent<ResearchNodeHit>() ?? Root.gameObject.AddComponent<ResearchNodeHit>();
            hit.Enter = enter;
            hit.Exit = exit;
            hit.Click = click;
        }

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

        /// <summary>상태 모양 (윤곽 · 채움 · 테 · 배지)과 진행률.</summary>
        public void SetLook(NodeLook look, float progress)
        {
            if (!_hasLook || !look.SameShape(_look))
            {
                _outline.sprite = _shape == Shape.Hex ? ResearchNodeSprites.HexOutline(look.Outline) : ResearchNodeSprites.CircleOutline(look.Outline);
                _fill.enabled = look.Filled;
                _track.enabled = _ring.enabled = look.Ring;
                if (_badge != null)
                {
                    bool badge = look.Badge != NodeBadge.None;
                    _badge.enabled = _badgeBack.enabled = badge;
                    if (badge)
                        _badge.sprite = look.Badge == NodeBadge.Lock ? ResearchNodeSprites.Lock : ResearchNodeSprites.Pause;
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
                    _head.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }
            }
            _shownB = -1f; // 다음 Animate에서 색을 다시
        }

        /// <summary>프레임마다: 밝기 (움직임) · 빛 번짐 · 완료 번쩍 · 마우스 올림.</summary>
        /// <param name="extraGlow">흐르는 빛 점이 지나갈 때 더할 빛 번짐</param>
        /// <param name="flash">완료 번쩍 (1 → 0)</param>
        /// <param name="hover">마우스 올림 (0 / 1)</param>
        public void Animate(float time, float extraGlow = 0f, float flash = 0f, float hover = 0f)
        {
            if (!_hasLook)
                return;
            float b = Mathf.Clamp01(_look.At(time) + 0.1f * hover);
            float glow = Mathf.Clamp01(_look.Glow + extraGlow + 0.8f * flash);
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
