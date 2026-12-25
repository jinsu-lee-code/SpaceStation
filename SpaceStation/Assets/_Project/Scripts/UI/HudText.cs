using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.UI
{
    /// <summary>HUD 표시 문자열 (자원 이름, 배치 불가 사유, 모듈 툴팁).</summary>
    public static class HudText
    {
        public const string Red = "#FF5A5A";
        public const string Yellow = "#FFD24A";
        public const string Orange = "#FFA040";
        public const string Muted = "#9AA4B2";

        public static string ResourceName(ResourceType type) => type.DisplayName();

        /// <summary>M-119 정해진 칸에 넣는 수량: 소수 없이, 10만부터 "123k" (자릿수가 늘어도 칸을 넘지 않게).</summary>
        public static string Amount(float value) =>
            value >= 100000f ? (int)(value / 1000f) + "k" : value.ToString("0");

        /// <summary>M-53: 칸을 정하는 쪽이 막았으면 그쪽 사유 (서사판 4장 '파편 띠').</summary>
        public static string PlacementReason(PlacementResult result, IBuildZone zone) =>
            result == PlacementResult.OutsideZone && zone != null && !string.IsNullOrEmpty(zone.Reason) ? zone.Reason : PlacementReason(result);

        public static string PlacementReason(PlacementResult result)
        {
            switch (result)
            {
                case PlacementResult.Occupied: return "이미 사용 중인 공간";
                // 2026-12-07 4b ⑧ (판 7 다시): 윗면에 붙이려다 이 글만 보고 어느 면이 뒷면인지 몰랐음 — 도킹은 옆면에만 (입구는 자동으로 바깥)
                case PlacementResult.DockNeedsBackContact: return "채굴 도킹은 모듈 옆면에만 붙일 수 있음 (뒷면 연결 칼라가 정거장 쪽 · 위아래 면 X)";
                case PlacementResult.DockLaneBlocked: return "채굴 도킹 앞쪽 접근로가 막혀 있음 (입구 앞 2칸은 비어 있어야 함)";
                case PlacementResult.BlockedByDockLane: return "채굴 도킹 접근로 (채굴선이 드나드는 길이라 지을 수 없음)";
                case PlacementResult.KeepClearBlocked: return "안쪽에 비워 둘 칸이 막혀 있음 (고리 안 빈 칸에 다른 모듈이 있음)";
                case PlacementResult.BlockedByKeepClear: return "대형 토러스 고리 안쪽 (고리가 지나가는 자리라 지을 수 없음)";
                case PlacementResult.ReservedBySynthesis: return "합성 중인 진화 모듈이 완성 때 들어설 칸 (합성이 끝날 때까지 지을 수 없음)";
                case PlacementResult.NeedsSupport: return "코어 2층 옆에는 바로 붙일 수 없음 (바로 아래 1층에 모듈을 먼저 지어야 함)";
                case PlacementResult.CoreTopNeedsSideContact: return "코어 윗면에는 옆에 다른 모듈이 닿아야 설치 가능 (연결 통로 필요)";
                case PlacementResult.TutorialLocked: return "튜토리얼 중에는 지금 단계의 모듈만 지을 수 있습니다";
                case PlacementResult.InsufficientResources: return "자원 부족";
                case PlacementResult.ModuleLocked: return "아직 해금되지 않은 모듈 (등급 필요)";
                case PlacementResult.LimitReached: return "현재 등급의 최대 설치 수에 도달";
                case PlacementResult.InvalidDefinition: return "잘못된 모듈 정의";
                case PlacementResult.NoChange: return "지금 자리 그대로";
                case PlacementResult.NeedsContact: return "다른 모듈과 면이 닿는 자리로 옮겨야 함";
                case PlacementResult.BreaksSupport: return "옮기면 묶음 밖 모듈의 받침이 빠짐 (받치는 모듈도 함께 고르기)";
                case PlacementResult.OutsideZone: return "지금은 새 칸에 지을 수 없음 (모듈이 있던 칸에만)";
                default: return string.Empty;
            }
        }

        /// <summary>"(금속 아이콘) 20" 형식 (5-8: 자원 이름 대신 아이콘). 비용이 없으면 "무료".</summary>
        public static string Cost(IReadOnlyList<ResourceAmount> cost, float multiplier = 1f)
        {
            if (cost == null || cost.Count == 0)
                return "무료";
            var sb = new StringBuilder();
            foreach (var a in cost)
            {
                if (sb.Length > 0)
                    sb.Append("  ");
                sb.Append(HudTheme.Icon(a.Type)).Append(' ').Append((a.Amount * multiplier).ToString("0.#"));
            }
            return sb.ToString();
        }

        /// <summary>
        /// 글 속 자원 아이콘(&lt;sprite …&gt;)만 percent% 크기로 — 휴대 패드(월드 캔버스, 작은 글자)에서 비용 아이콘이 점처럼 작게 보여서
        /// (11-12 남은 것, 2026-10-20). 아이콘이 없으면 그대로.
        /// </summary>
        public static string BigIcons(string text, int percent = 150)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<sprite", StringComparison.Ordinal) < 0)
                return text;
            var sb = new StringBuilder(text.Length + 32);
            int i = 0;
            while (i < text.Length)
            {
                int start = text.IndexOf("<sprite", i, StringComparison.Ordinal);
                int end = start >= 0 ? text.IndexOf('>', start) : -1;
                if (end < 0)
                {
                    sb.Append(text, i, text.Length - i);
                    break;
                }
                sb.Append(text, i, start - i);
                sb.Append("<size=").Append(percent).Append("%>").Append(text, start, end + 1 - start).Append("</size>");
                i = end + 1;
            }
            return sb.ToString();
        }

        /// <summary>칩 사이 간격 (칩 안의 "아이콘 값" 한 칸과 구분되게 세 칸).</summary>
        public const string ChipGap = "   ";

        /// <summary>건설 메뉴 툴팁의 특성 칩은 한 줄에 이만큼까지 (툴팁은 줄바꿈 없이 가장 긴 줄만큼 넓어짐).</summary>
        private const int ChipsPerLine = 4;

        /// <summary>
        /// 건설 메뉴 툴팁 윗부분 (건설 메뉴만 씀 — 레시피 창은 <see cref="ModuleEffects"/> 문장 그대로).
        /// 피드백 "글이 너무 많다" (2026-11-29) → 문장 대신 아이콘 + 짧은 값 칩:
        /// 1줄 = 이름 · 칸 · 비용 · 전력 (공급 + · 수요 -), 2줄 = 자원 흐름 (생산 → 소비) · 입력 보호 · 식단, 그 아래 = 모듈 특성 (한 줄에 칩 최대 4개).
        /// 값은 예전 문장과 같은 데이터 · 같은 연구 반영, 아이콘은 방 안 상태 화면 칩과 같게. 조건 괄호는 빼고 꼭 필요한 것만 짧게.
        /// 나쁜 특성 · 건설 제약은 warning 아이콘을 함께 (색이 아니라 모양 — 색약). 글꼴에 없는 "×" · "−" 대신 "배" · "-".
        /// 준비 중 모듈은 칩 없이 — 건설 메뉴가 아래에 "준비 중 · …" 줄을 붙임.
        /// </summary>
        /// <param name="fx">Phase 6 연구 효과 (null이면 기본값). 비용·반경·수용·저장·배터리를 연구 반영 값으로 표시</param>
        public static string ModuleTooltip(ModuleData data, SpaceStation.Simulation.ResearchEffects fx = null)
        {
            var sb = new StringBuilder(256);
            sb.Append("<b>").Append(data.DisplayName).Append("</b>");
            sb.Append($"  <color={Muted}>{data.CellOffsets.Count}칸</color>");
            sb.Append(ChipGap).Append(Cost(fx != null ? fx.BuildCost(data) : (IReadOnlyList<ResourceAmount>)data.BuildCost));
            var chips = new List<string>(8);
            AppendPowerChips(chips, data);
            foreach (var chip in chips)
                sb.Append(ChipGap).Append(chip);
            chips.Clear();
            AppendFlowChips(chips, data);
            AppendChipLines(sb, chips);
            chips.Clear();
            AppendTraitChips(chips, data, fx);
            AppendChipLines(sb, chips);
            return sb.ToString();
        }

        /// <summary>칩을 새 줄부터 한 줄에 <see cref="ChipsPerLine"/>개씩.</summary>
        private static void AppendChipLines(StringBuilder sb, List<string> chips)
        {
            for (int i = 0; i < chips.Count; i++)
                sb.Append(i % ChipsPerLine == 0 ? "\n" : ChipGap).Append(chips[i]);
        }

        /// <summary>전력 공급 "{전력} +10" (햇빛 = 해 아이콘 앞, 모자랄 때만 = "최대 +8 (모자랄 때)") · 수요 "{전력} -5".</summary>
        private static void AppendPowerChips(List<string> chips, ModuleData data)
        {
            string power = HudTheme.Icon(ResourceType.Power);
            string sun = data.SolarPowered ? HudTheme.Icon("sun") : "";
            bool supplies = false;
            foreach (var a in data.Production)
            {
                if (a.Type != ResourceType.Power)
                    continue;
                supplies = true;
                chips.Add(data.OnDemandPower
                    ? $"{sun}{power} 최대 +{a.Amount:0.#} (모자랄 때)"
                    : $"{sun}{power} +{a.Amount:0.#}");
            }
            if (data.SolarPowered && !supplies)
                chips.Add(sun);
            foreach (var a in data.Consumption)
            {
                if (a.Type == ResourceType.Power)
                    chips.Add($"{power} -{a.Amount:0.#}");
            }
        }

        /// <summary>자원 흐름 "{식량} +2/s" · "{물} -1/s", 입력 보호 "{정지} 저장 20% 이하", 식단 "{식단} 채소".</summary>
        private static void AppendFlowChips(List<string> chips, ModuleData data)
        {
            foreach (var a in data.Production)
            {
                if (a.Type != ResourceType.Power)
                    chips.Add($"{HudTheme.Icon(a.Type)} +{a.Amount:0.##}/s");
            }
            foreach (var a in data.Consumption)
            {
                if (a.Type != ResourceType.Power)
                    chips.Add($"{HudTheme.Icon(a.Type)} -{a.Amount:0.##}/s");
            }
            if (data.InputReserveRatio > 0f) // 입력 자원이 저장 한도의 N% 이하면 정지 — 2026-12-06 4번 검증: "저장 20% 이하"가 무엇인지 몰랐음 (판 1) → 자원 이름
                chips.Add($"{HudTheme.Icon("pause")} {InputName(data)} {data.InputReserveRatio * 100f:0}% 아래면 정지");
            if (data.FoodKinds != FoodKind.None)
                chips.Add($"{HudTheme.Icon("need_diet")} {data.FoodKinds.Text()}");
        }

        /// <summary>정지 기준이 걸린 입력 자원 이름 (전력이 아닌 첫 소비, 없으면 "입력 자원").</summary>
        private static string InputName(ModuleData data)
        {
            foreach (var a in data.Consumption)
                if (a.Type != ResourceType.Power)
                    return ResourceName(a.Type);
            return "입력 자원";
        }

        /// <summary>모듈 특성 칩 (<see cref="AppendEffects"/>와 같은 순서 · 같은 값, 문장 대신 아이콘 + 짧은 값).</summary>
        private static void AppendTraitChips(List<string> chips, ModuleData data, SpaceStation.Simulation.ResearchEffects fx)
        {
            string warn = HudTheme.Icon("warning");
            string Icon(string name) => HudTheme.Icon(name);

            float battery = fx != null ? fx.BatteryCapacity(data) : data.BatteryCapacity;
            if (battery > 0f)
            {
                chips.Add($"{Icon("battery")} {battery:0}");
                chips.Add($"{Icon("adj_charge")} {data.BatteryRate:0.#}/s");          // 충 · 방전 초당
            }
            int housing = fx != null ? fx.Housing(data) : data.HousingCapacity;
            if (housing > 0)
                chips.Add($"{Icon("population")} +{housing}");                       // 수용 인구
            float storage = fx != null ? fx.StorageBonus(data) : data.StorageBonus;
            if (storage > 0f)
                chips.Add($"{Icon("adj_cargo")} +{storage:0}");                      // 저장 한도
            if (data.ResearchSlots > 0)
                chips.Add($"{Icon("research")} +{data.ResearchSlots}");              // 동시 연구
            if (data.IsCargoTerminal)
                chips.Add($"{Icon("dock")} {data.CargoInterval:0}초마다 {data.CargoFraction * 100f:0}%"); // 화물선: 가장 부족한 자원을 한도의 N%
            if (data.TerminalOnly)
                chips.Add($"{warn}{Icon("construct")} 뒷면 연결 · 앞 {data.ApproachLaneLength}칸 비움");
            if (data.KeepClearCells.Count > 0)
                chips.Add($"{warn}{Icon("construct")} 안쪽 {data.KeepClearCells.Count}칸 비움");
            if (data.LimitedModuleShare > 0)
                chips.Add($"{Icon("dock")} 한도 {data.LimitedModuleShare}개분");      // 채굴 도킹 한도에 N개로 셈
            if (data.IsShield)
            {
                chips.Add($"{Icon("shield")} {(fx != null ? fx.ShieldRadius(data) : data.ShieldRadius)}칸");
                chips.Add($"{Icon("adj_meteor")} -{data.ShieldReduction * 100f:0}%");  // 운석 빗겨냄
                chips.Add($"{warn}{Icon("adj_ricochet")} 밖으로 튐");                  // 빗겨낸 운석 일부는 범위 밖 모듈에
            }
            if (data.IsTurret)
                chips.Add($"{Icon("adj_crosshair")} {(fx != null ? fx.TurretRadius(data) : data.TurretRadius)}칸 · {data.TurretInterceptChance * (fx != null ? fx.TurretInterceptMultiplier : 1f) * 100f:0}%");
            if (data.IsDamageControl)
                chips.Add($"{Icon("adj_crack")} {(fx != null ? fx.ControlRadius(data) : data.ControlRadius)}칸 · 번짐 {data.ControlSpreadMultiplier:0.#}배 느림 · 버팀 {data.ControlDestroyMultiplier:0.#}배");
            if (data.IsService)
            {
                var needs = new StringBuilder();
                int count = 0;
                foreach (var need in data.ServiceNeeds)
                {
                    needs.Append(Icon(HudTheme.IconName(need)));
                    count++;
                }
                chips.Add($"{needs} {(fx != null ? fx.ServiceRadius(data) : data.ServiceRadius)}칸");
                chips.Add($"{Icon("adj_seat")} {(count > 1 ? "각 " : "")}{data.ServiceCapacity}명"); // 맡는 주민 (요구마다)
                if (fx != null && fx.ServiceHubRelay > 0)
                    chips.Add($"{Icon("adj_relay")} 허브 중계 {fx.ServiceHubRelay}"); // 연구 화면 ⑦ 구역 계획: 반경 안 연결 허브에서 반경을 다시 셈 (단계 수)
            }
            if (data.GrowthIntervalMultiplier < 0.999f)
                chips.Add($"{Icon("growth")} 간격 -{(1f - data.GrowthIntervalMultiplier) * 100f:0}%"); // 인구 증가 간격
            if (data.IsDecoy)
                chips.Add($"{Icon("adj_meteor")} 미끼 {(fx != null ? fx.DecoyRadius(data) : data.DecoyRadius)}칸 · {data.DecoyChance * 100f:0}%");
            if (data.MeteorWeightMultiplier > 1.001f)
                chips.Add($"{Icon("adj_meteor")} 끌기 {data.MeteorWeightMultiplier:0.#}배");
            if (data.Armored)
                chips.Add($"{Icon("shield")} 누출 · 번짐 · 파괴 없음");                 // 장갑
            if (data.RepairTimeMultiplier < 0.999f)
                chips.Add($"{Icon("adj_wrench")} 시간 {data.RepairTimeMultiplier:0.##}배"); // 수리 시간
            if (data.SpreadTimeMultiplier < 0.999f)
                chips.Add($"{warn}{Icon("adj_crack")} 번짐 {1f / data.SpreadTimeMultiplier:0.#}배 빠름");
            if (data.RepairSlots > 0)
                chips.Add($"{Icon("repair")} +{data.RepairSlots}");                  // 동시 수리
            if (data.HeatOutput > 0f)
                chips.Add($"♨ +{data.HeatOutput:0.#} · 2칸");                        // 발열 (반경 2칸에 줄어 퍼짐)
            if (data.HeatRemoval > 0f)
                chips.Add($"♨ -{data.HeatRemoval:0.#} 옆마다 (우주 면)");            // 방열 (맞닿은 모듈마다, 우주로 노출된 면이 있을 때)
            if (data.RadiationOutput > 0f)
                chips.Add($"{warn} 방사선 {data.RadiationOutput:0.#} · 1칸 집");
            if (data.RadiationLayers > 1)
                chips.Add($"{Icon("shield")} 방사선 {data.RadiationLayers}겹");       // 막는 두께 (보통 1겹)
            if (data.RadiationRemoval > 0f)
                chips.Add($"{Icon("shield")} 방사선 -{data.RadiationRemoval:0.#} 옆 집"); // 차폐
            if (data.ShelterCapacity > 0)
                chips.Add($"{Icon("shield")} 폭풍 대피 {data.ShelterCapacity}명");
            if (data.AdjacencyRelay)
                chips.Add($"{Icon("module")} 인접 중계" + (fx != null && fx.ServiceHubRelay > 0 ? " · 서비스 반경" : "")); // ⑦ 구역 계획이면 서비스 반경도 이어 줌
            if (data.WarningBonus > 0f)
                chips.Add($"{Icon("adj_meteor")} 예보 +{data.WarningBonus:0}초");     // 유성우 · 포격 예보
            if (data.ResearchSpeedBonus > 0f)
                chips.Add($"{Icon("research")} +{data.ResearchSpeedBonus * 100f:0}%"); // 연구 속도
            if (data.ImmigrationPort)
                chips.Add($"{Icon("adj_ship")} 이민선");
            if (data.RelayPower > 0)
                chips.Add($"{Icon("adj_relay")} 통신 +{data.RelayPower}");
        }

        /// <summary>12-3: 모듈 효과 줄만 (이름 · 비용 없이 — 레시피 창의 결과 모듈 설명).</summary>
        public static string ModuleEffects(ModuleData data, SpaceStation.Simulation.ResearchEffects fx = null)
        {
            var sb = new StringBuilder(256);
            AppendEffects(sb, data, fx);
            if (sb.Length > 0 && sb[sb.Length - 1] == '\n')
                sb.Length--;
            return sb.ToString();
        }

        private static void AppendEffects(StringBuilder sb, ModuleData data, SpaceStation.Simulation.ResearchEffects fx)
        {
            int shieldRadius = fx != null ? fx.ShieldRadius(data) : data.ShieldRadius;
            int turretRadius = fx != null ? fx.TurretRadius(data) : data.TurretRadius;
            int serviceRadius = fx != null ? fx.ServiceRadius(data) : data.ServiceRadius;
            int housing = fx != null ? fx.Housing(data) : data.HousingCapacity;
            float storage = fx != null ? fx.StorageBonus(data) : data.StorageBonus;
            float battery = fx != null ? fx.BatteryCapacity(data) : data.BatteryCapacity;

            foreach (var a in data.Production)
            {
                if (a.Type == ResourceType.Power)
                    sb.Append(data.OnDemandPower ? "전력 공급 최대 +" : "전력 공급 +").Append(a.Amount.ToString("0.#")).Append('\n');
            }
            if (data.OnDemandPower)
                sb.Append($"<color={Yellow}>다른 발전·배터리로 모자랄 때만 모자란 만큼 발전 (소비도 그 비율만큼)</color>\n");
            if (data.InputReserveRatio > 0f)
                sb.Append($"<color={Muted}>{InputName(data)} 저장량이 한도의 {data.InputReserveRatio * 100f:0}% 이하면 정지 (주민 몫 보호)</color>\n");
            if (data.DryRunFactor > 0f)
                sb.Append($"<color={Muted}>입력 자원이 바닥나도 멈추지 않고 출력 {data.DryRunFactor * 100f:0}%로 가동</color>\n");
            foreach (var a in data.Consumption)
            {
                if (a.Type == ResourceType.Power)
                    sb.Append("전력 수요 -").Append(a.Amount.ToString("0.#")).Append('\n');
            }
            foreach (var a in data.Production)
            {
                if (a.Type != ResourceType.Power)
                    sb.Append("생산: ").Append(ResourceName(a.Type)).Append(" +").Append(a.Amount.ToString("0.##")).Append("/s\n");
            }
            foreach (var a in data.Consumption)
            {
                if (a.Type != ResourceType.Power)
                    sb.Append("소비: ").Append(ResourceName(a.Type)).Append(" -").Append(a.Amount.ToString("0.##")).Append("/s\n");
            }
            if (data.SolarPowered)
                sb.Append($"<color={Yellow}>낮/밤 주기에 따라 발전 (밤에는 발전 안 함)</color>\n");
            if (battery > 0f)
                sb.Append("배터리 용량 ").Append(battery.ToString("0"))
                  .Append(" · 충·방전 초당 ").Append(data.BatteryRate.ToString("0.#")).Append('\n');
            if (housing > 0)
                sb.Append("수용 인구 +").Append(housing).Append('\n');
            if (storage > 0f)
                sb.Append("저장 한도 +").Append(storage.ToString("0")).Append(" (산소·물·식량·금속)\n");
            if (data.ResearchSlots > 0)
                sb.Append("동시 연구 +").Append(data.ResearchSlots).Append($" <color={Muted}>(선택 후 연구 창에서 시작, 파손·비활성 시 멈춤)</color>\n");
            if (data.IsCargoTerminal)
                sb.Append("화물선: ").Append(data.CargoInterval.ToString("0")).Append("초마다 가장 부족한 자원을 저장 한도의 ")
                  .Append((data.CargoFraction * 100f).ToString("0")).Append($"%만큼 <color={Muted}>(터미널마다 따로, 가동률만큼 느려짐)</color>\n");
            if (data.TerminalOnly)
                sb.Append($"<color={Yellow}>뒷면으로 정거장에 붙음 · 입구 앞 {data.ApproachLaneLength}칸은 접근로 (건설 불가)</color>\n");
            if (data.KeepClearCells.Count > 0)
                sb.Append($"<color={Yellow}>고리 안쪽 빈 칸 {data.KeepClearCells.Count}개는 비워 둠 (건설 불가)</color>\n");
            if (data.LimitedModuleShare > 0)
                sb.Append($"<color={Muted}>채굴 도킹 한도에 {data.LimitedModuleShare}개로 셈 (재료 도킹 수)</color>\n");
            if (data.IsShield)
                sb.Append("실드: 반경 ").Append(shieldRadius).Append("칸 안 모듈로 오는 운석을 ")
                  .Append((data.ShieldReduction * 100f).ToString("0")).Append($"% 빗겨냄 <color={Muted}>(중첩 없음)</color>\n")
                  .Append($"<color={Yellow}>빗겨낸 운석 일부는 실드 범위 밖 모듈에 맞음</color>\n");
            if (data.IsTurret)
                sb.Append("포탑: 반경 ").Append(turretRadius).Append("칸 안으로 오는 운석 완전 격추 ")
                  .Append((data.TurretInterceptChance * (fx != null ? fx.TurretInterceptMultiplier : 1f) * 100f).ToString("0")).Append($"% <color={Muted}>(포탑끼리 합산, 상한 있음)</color>\n");
            if (data.IsDamageControl)
            {
                int controlRadius = fx != null ? fx.ControlRadius(data) : data.ControlRadius;
                sb.Append("손상 통제: 반경 ").Append(controlRadius).Append("칸 안 파손 모듈이 ")
                  .Append($"{data.ControlSpreadMultiplier:0.#}배 늦게 번지고, 방치 파괴까지 {data.ControlDestroyMultiplier:0.#}배 오래 버팀")
                  .Append($" <color={Muted}>(중첩 없음)</color>\n");
            }
            if (data.IsService)
            {
                string needs = data.ServiceNeedsText();
                sb.Append(needs).Append(": 반경 ").Append(serviceRadius)
                  .Append("칸 안 거주 모듈 주민 ").Append(data.ServiceCapacity).Append("명 담당")
                  .Append(needs.Contains("·") ? " (요구마다)" : "") // 12-3 복지 센터
                  .Append($" <color={Muted}>(파손·비활성·전력 부족·노후 시 감소)</color>\n");
            }
            if (data.GrowthIntervalMultiplier < 0.999f)
                sb.Append("정거장 인구 증가 간격 -").Append(((1f - data.GrowthIntervalMultiplier) * 100f).ToString("0"))
                  .Append($"% <color={Muted}>(중첩 없음, 파손·비활성·전력 부족·노후 시 감소)</color>\n");
            if (data.IsDefense)
                sb.Append($"<color={Muted}>파손·비활성·전력 부족·노후 시 효과 감소</color>\n");
            if (data.IsDecoy)
            {
                int decoyRadius = fx != null ? fx.DecoyRadius(data) : data.DecoyRadius;
                sb.Append("미끼: 반경 ").Append(decoyRadius).Append("칸 안 모듈을 노린 운석을 ")
                  .Append((data.DecoyChance * 100f).ToString("0")).Append($"% 확률로 대신 맞음 <color={Muted}>(한 번에 격벽 하나당 1발, 파손 중에는 효과 없음)</color>\n");
            }
            if (data.MeteorWeightMultiplier > 1.001f)
                sb.Append("운석을 ").Append(data.MeteorWeightMultiplier.ToString("0.#")).Append($"배 잘 끌어당김 <color={Muted}>(외곽에 두면 다른 모듈 대신 맞음, 파손 중에는 효과 없음)</color>\n");
            if (data.Armored)
                sb.Append($"<color={Muted}>장갑: 파손돼도 산소 누출·이웃 확산 없음, 방치해도 파괴되지 않음</color>\n");
            if (data.RepairTimeMultiplier < 0.999f)
                sb.Append("수리 시간 ×").Append(data.RepairTimeMultiplier.ToString("0.##")).Append('\n');
            if (data.SpreadTimeMultiplier < 0.999f)
                sb.Append($"<color={Orange}>파손되면 이웃으로 {1f / data.SpreadTimeMultiplier:0.#}배 빨리 번짐</color>\n");
            if (data.RepairSlots > 0)
                sb.Append("동시 수리 슬롯 +").Append(data.RepairSlots).Append($" <color={Muted}>(파손·비활성 시 슬롯 없음)</color>\n");
            if (data.HeatOutput > 0f)
                sb.Append($"<color={Orange}>발열 {data.HeatOutput:0.#}</color> <color={Muted}>(반경 2칸에 거리마다 줄어 퍼짐)</color>\n");
            if (data.HeatRemoval > 0f)
                sb.Append("방열 -").Append(data.HeatRemoval.ToString("0.#")).Append($" <color={Muted}>(맞닿은 모듈마다, 우주로 노출된 면이 있을 때)</color>\n");
            if (data.RadiationOutput > 0f)
                sb.Append($"<color={Orange}>방사선 {data.RadiationOutput:0.#}</color> <color={Muted}>(1칸 안 집, 2칸은 줄어듦 · 합산 없음)</color>\n");
            if (data.RadiationLayers > 1)
                sb.Append("방사선 막는 두께 ").Append(data.RadiationLayers).Append($"겹 <color={Muted}>(보통 모듈 1겹)</color>\n");
            if (data.RadiationRemoval > 0f)
                sb.Append("차폐 -").Append(data.RadiationRemoval.ToString("0.#")).Append($" <color={Muted}>(맞닿은 집의 방사선)</color>\n");
            if (data.ShelterCapacity > 0)
                sb.Append("폭풍 대피 ").Append(data.ShelterCapacity).Append($"명 <color={Muted}>(이만큼의 주민이 폭풍에 힘들지 않음)</color>\n");
            if (data.AdjacencyRelay)
                sb.Append($"인접 효과 중계 <color={Muted}>(이 모듈에 맞닿은 모듈끼리 서로 맞닿은 것처럼)</color>\n");
            if (data.WarningBonus > 0f)
                sb.Append("유성우 · 포격 예보 +").Append(data.WarningBonus.ToString("0")).Append($"초 <color={Muted}>(여러 개 합, 상한 있음)</color>\n");
            if (data.ResearchSpeedBonus > 0f)
                sb.Append("연구 속도 +").Append((data.ResearchSpeedBonus * 100f).ToString("0")).Append($"% <color={Muted}>(여러 개 합)</color>\n");
            if (data.ImmigrationPort)
                sb.Append($"이민선 도착 <color={Muted}>(빈 수용 인원 · 만족도 기준을 넘으면 주민이 한꺼번에 들어옴, 포트가 많을수록 자주)</color>\n");
            if (data.ComingSoon)
                sb.Append($"<color={Orange}>준비 중</color> <color={Muted}>{data.ComingSoonNote}</color>\n");
            if (data.RelayPower > 0)
                sb.Append("통신 세기 +").Append(data.RelayPower).Append($" <color={Muted}>(합이 1 · 2 · 4 · 8 이상이면 그 계급 함선까지 신호 해독)</color>\n");
            if (data.FoodKinds != FoodKind.None)
                sb.Append("식단 ").Append(data.FoodKinds.Text()).Append($" <color={Muted}>(식단 요구: 정거장 식량 중 채소 · 단백질이 반반이면 충족)</color>\n");
        }
    }
}
