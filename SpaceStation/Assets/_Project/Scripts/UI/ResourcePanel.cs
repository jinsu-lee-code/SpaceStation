using System.Collections.Generic;
using System.Text;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 우측 자원 패널: 전력(공급/수요/효율), 스톡 자원(재고/한도/순수지 + 생산·소비), 인구·만족도, 경고.
    /// 값이 바뀐 프레임에만 문자열을 다시 만든다.
    /// </summary>
    public sealed class ResourcePanel : MonoBehaviour
    {
        private const float RunOutWarnSeconds = 60f; // M-125 이 시간 안에 바닥나면 미리 경고
        private const float BreakWarnDurability = 15f; // M-125 내구도 이 값 이하면 파괴 임박

        private static readonly ResourceType[] StockOrder =
        {
            ResourceType.Oxygen, ResourceType.Water, ResourceType.Food, ResourceType.Metal,
        };

        [SerializeField] private ResourceController _resources;
        [SerializeField] private StationController _station;
        [SerializeField] private TMP_Text _body;

        [Header("Population")]
        [SerializeField] private TMP_Text _populationText;

        [Header("Grade")]
        [SerializeField] private ProgressionController _progression;
        [SerializeField] private TMP_Text _gradeText;

        [Header("Hover (5-8)")]
        [Tooltip("자원 줄에 마우스를 올리면 생산·소비 상세를 보여줄 툴팁")]
        [SerializeField] private TooltipView _tooltip;
        private string _hoverLink;

        private readonly StringBuilder _sb = new StringBuilder(1024);
        private readonly StringBuilder _popSb = new StringBuilder(256);
        private ResourceSimulation _sim;
        private PopulationSimulation _population;
        private bool _dirty = true;
        private PowerPriorityCard _powerCard; // 연구 화면 ⑩-4 전력 줄을 누르면 왼쪽에 뜨는 끄는 차례 카드 (처음 누를 때 만듦)
        private readonly ImmigrationOutlook _immigration = new ImmigrationOutlook(); // 연구 화면 ⑩-5 이민선 예보 (다시 쓰는 그릇)
        private int _immigrationSecond = -1; // 보이는 남은 초 (바뀌면 다시 그림 — 1초마다)

        private void Start()
        {
            _sim = _resources.Simulation;
            _population = _resources.Population;
            _sim.Changed += MarkDirty;
            _population.Changed += MarkDirty;
            _station.Connectivity.ActiveStateChanged += HandleActiveStateChanged;
            if (_progression != null)
                _progression.Changed += MarkDirty;
            if (_populationText != null)
                _populationText.enableWordWrapping = true; // M-119 요구 수 · 자릿수만큼 줄을 바꿈 (패널 높이는 내용을 따라감)
            Refresh();
        }

        private void OnDestroy()
        {
            if (_sim != null)
                _sim.Changed -= MarkDirty;
            if (_population != null)
                _population.Changed -= MarkDirty;
            if (_progression != null)
                _progression.Changed -= MarkDirty;
            if (_station != null && _station.Connectivity != null)
                _station.Connectivity.ActiveStateChanged -= HandleActiveStateChanged;
        }

        private void LateUpdate()
        {
            int second = ImmigrationForecastUi.ShownSecond(_station != null ? _station.Simulation : null); // ⑩-5 이민선 예보 남은 초 (안 보이면 -1 = 지금 그대로)
            if (second != _immigrationSecond)
            {
                _immigrationSecond = second;
                _dirty = true;
            }
            if (_dirty)
                Refresh();
            UpdateHover();
            _powerCard?.Tick(Time.unscaledTime);
        }

        /// <summary>연구 화면 ⑩-4: 전력 줄을 누르면 끄는 차례 카드 (무료 몫 등급 · 부하 분산 전에는 아무것도 안 함 = 지금 그대로).</summary>
        private bool TogglePowerCard()
        {
            var station = _station != null ? _station.Simulation : null;
            if (!PowerPriorityUi.CanOpen(station))
                return false;
            if (_powerCard == null)
            {
                var skin = GetComponentInParent<HoloSkin>();
                var ui = skin != null && skin.Art != null ? new HoloUi(skin.Art, tech: true) { PanelLine = false } : new HoloUi(_body.font, null, null, HoloUi.SharedButton);
                _powerCard = PowerPriorityCard.Create(ui, (RectTransform)transform, station);
            }
            _powerCard.Toggle();
            return true;
        }

        /// <summary>자원 줄(&lt;link&gt;) 위에 마우스가 있으면 상세 툴팁을 패널 왼쪽에 띄운다.</summary>
        private void UpdateHover()
        {
            if (_tooltip == null)
                return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            string link = null;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                link = FindLink(_body, pos) ?? FindLink(_populationText, pos) ?? FindLink(_gradeText, pos);
                // 8번 HUD H1: 묶음 제목의 ▼ / ▶ 누르면 접고 폄
                if (link != null && link.StartsWith("g.") && mouse.leftButton.wasPressedThisFrame)
                {
                    ToggleFold(link.Substring(2));
                    InputGate.ConsumeClick();
                }
                // 연구 화면 ⑩-4: 전력 줄 · 꺼 둔 모듈 칩을 누르면 끄는 차례 카드 (열 수 있을 때만)
                if ((link == "power" || link == "warn.shed") && mouse.leftButton.wasPressedThisFrame && TogglePowerCard())
                    InputGate.ConsumeClick();
                if (link == "power" && _powerCard != null && _powerCard.IsOpen)
                    link = null; // 카드가 같은 자리 (자원 창 왼쪽)에 떠 있으면 설명은 띄우지 않음
                // 2026-12-07 4b ④ (검증 판 4 · 5 · 6): 노후 · 분리 칩을 눌러도 어느 모듈인지 짚지 않아 카메라를 돌려 하나씩 눌러 찾았음
                // → 누를 때마다 다음 모듈로 카메라 · 선택 (노후 = 가장 낡은 것부터, 파손 표시를 누를 때와 같은 ModuleFocus)
                if ((link == "warn.worn" || link == "warn.unlink") && mouse.leftButton.wasPressedThisFrame && FocusNext(link))
                    InputGate.ConsumeClick();
            }
            if (link == null)
            {
                if (_hoverLink != null)
                    _tooltip.Hide();
                _hoverLink = null;
                return;
            }
            _hoverLink = link;
            _tooltip.ShowLeftOf(HoverText(link), (RectTransform)transform);
        }

        private static string FindLink(TMP_Text text, Vector2 screen)
        {
            if (text == null || !text.isActiveAndEnabled)
                return null;
            int index = TMP_TextUtilities.FindIntersectingLink(text, screen, null);
            return index >= 0 ? text.textInfo.linkInfo[index].GetLinkID() : null;
        }

        private string HoverText(string link)
        {
            // 8번 HUD H1: 아이콘만 남긴 칸의 설명은 여기 (글자는 마우스를 올려야 보임)
            if (link.StartsWith("g."))
                return $"<color={HudText.Muted}>눌러서 {(Folded(link.Substring(2)) ? "펼치기" : "접기")}</color>";
            if (link.StartsWith("need."))
                return NeedHover(int.Parse(link.Substring(5)));
            var pop = _population;
            var damage = _resources.Damage;
            var failure = _resources.Failure;
            switch (link)
            {
                case "battery":
                    return $"<b>{HudTheme.Icon("battery")} 배터리</b>\n충전 {_sim.BatteryCharge:0} / {_sim.BatteryCapacity:0} · {_sim.BatteryFlow:+0.#;-0.#;0}/s";
                case "daynight":
                {
                    var cycle = _resources.DayNight;
                    float time = _resources.ElapsedSeconds;
                    bool day = cycle.IsDay(time);
                    return $"<b>{HudTheme.Icon(day ? "sun" : "moon")} {(day ? "낮" : "밤")}</b>\n{(day ? "밤까지" : "낮까지")} {SpaceStation.Core.TimeText.Clock(cycle.TimeUntilPhaseChange(time))} · 태양광 {cycle.SolarMultiplier(time) * 100f:0}%";
                }
                case "repair":
                    return $"<b>{HudTheme.Icon("repair")} 수리 슬롯</b>\n수리 중 {damage.RepairingCount} / {damage.RepairCapacity} · 대기 {damage.Queue.Count}\n<color={HudText.Muted}>정비 베이로 슬롯을 늘릴 수 있습니다</color>";
                case "satisfaction":
                    return $"<b>{HudTheme.Icon("satisfaction")} 만족도</b> {pop.Satisfaction:0} · 상한 {pop.SatisfactionCap:0} · 변화 {pop.SatisfactionRate.ToString("+0.0#;-0.0#;0")}/s\n<color={HudText.Muted}>상한 = 요구 충족 · 특성 · 정책 · 집 환경. 상한을 넘으면 그쪽으로 내려갑니다</color>"
                           + LandmarkEventUi.CapLine(_station != null ? _station.Simulation : null); // 연구 화면 ⑩-8 정거장 행사 중이면 한 줄 (아니면 "")
                case "req.next":
                case "req.pop":
                case "req.mod":
                {
                    var next = _progression != null ? _progression.Progression.Next : null;
                    if (next == null)
                        return "최고 등급";
                    return $"<b>{HudTheme.Icon("grade")} 다음 {next.DisplayName}</b>\n{HudTheme.Icon("population")} 인구 {_sim.Population} / {next.MinPopulation}\n{HudTheme.Icon("module")} 모듈 {StationProgression.CountGradeModules(_station.Grid)} / {next.MinModules} <color={HudText.Muted}>(장갑 격벽 제외)</color>";
                }
                case "req.lim":
                {
                    var p = _progression.Progression;
                    return p.LimitedModule == null ? string.Empty
                        : $"<b>{HudTheme.Icon("dock")} {p.LimitedModule.DisplayName}</b> {p.CountLimited(_station.Grid)} / 최대 {p.CurrentLimit(_station.Grid)}\n<color={HudText.Muted}>등급이 오르면 더 지을 수 있습니다</color>";
                }
                case "growth":
                    return GrowthHover();
                case "warn.oxygen":
                    return $"<color={HudText.Red}><b>산소 고갈</b> · {SpaceStation.Core.TimeText.Clock(failure.OxygenRemaining)} 후 게임 오버</color>";
                case "warn.riot":
                    return $"<color={HudText.Red}><b>만족도 0 · 폭동</b> · {SpaceStation.Core.TimeText.Clock(failure.SatisfactionRemaining)} 후 게임 오버</color>";
                case "warn.core":
                    return $"<color={HudText.Red}><b>코어 주변 전부 파손</b> · {SpaceStation.Core.TimeText.Clock(failure.CoreRemaining)} 후 게임 오버</color>";
                case "warn.stop":
                    return $"<b>{HudTheme.Icon("pause")} 입력 자원 부족으로 정지</b> {_sim.StoppedModuleCount}개";
                case "warn.shed": // 연구 화면 ⑩-4 전력 배분으로 꺼 둔 모듈
                    return PowerPriorityUi.ChipHover(_station.Simulation);
                case ImmigrationForecastUi.Link: // 연구 화면 ⑩-5 이민선 예보 (포트 · 내릴 조건 · 정시 운행이면 승객마다 특성)
                    return ImmigrationForecastUi.Hover(_station.Simulation, _immigration);
                case "warn.unlink":
                    return $"<b>{HudTheme.Icon("unlink")} 코어와 분리된 모듈</b> {_station.Grid.ModuleCount - _station.Connectivity.ActiveCount}개 (비활성)" + GraceLine()
                           + $"\n<color={HudText.Muted}>눌러서 하나씩 보기</color>";
                case "warn.worn":
                    return $"<b>{HudTheme.Icon("worn")} 노후 모듈 (효율 저하)</b>\n정비 ({KeyBindings.Label(GameAction.Maintain)}) 또는 재건축 ({KeyBindings.Label(GameAction.Rebuild)})"
                           + $"\n<color={HudText.Muted}>눌러서 가장 낡은 것부터 하나씩 보기</color>";
                case "warn.poploss":
                    return $"<color={HudText.Red}><b>인구 감소 중</b>" + (pop.IsLosingFromOxygen ? "\n산소 고갈" : "") + (pop.IsLosingFromLowSatisfaction ? "\n만족도 낮음: 주민 이탈" : "")
                           + (pop.IsOvercrowded ? "\n수용 인구 초과" : "") + "</color>";
            }
            if (link == "power")
            {
                return $"<b>{HudTheme.Icon("power")} 전력</b>\n공급 {_sim.PowerSupply:0.#}  ·  수요 {_sim.PowerDemand:0.#}\n" +
                       $"<color={HudText.Muted}>효율이 100% 미만이면 전력을 쓰는 모듈의 생산·소비가 함께 줄어듭니다</color>"
                       + PowerPriorityUi.PowerHoverTail(_station != null ? _station.Simulation : null); // 연구 화면 ⑩-4 (열 수 있을 때만 한 줄)
            }
            if (link == "population")
            {
                return $"<b>{HudTheme.Icon("population")} 인구</b>\n주민 {_sim.Population} / 수용 {_sim.HousingCapacity}\n" +
                       (_population.OvercrowdingAllowance > 0 ? $"{HudTheme.Icon("house_full")} 대피 훈련: 임시 거처 {_population.OvercrowdingAllowance}명 (새 집이 생기면 들어가요)\n" : "") + // ⑦ 집이 부서졌지만 미리 대피한 주민
                       $"<color={HudText.Muted}>거주 모듈로 수용 인구를 늘리고, 만족도가 높을수록 빨리 늘어납니다</color>";
            }
            foreach (var type in StockOrder)
            {
                if (link != HudTheme.IconName(type))
                    continue;
                return $"<b>{HudTheme.Icon(type)} {HudText.ResourceName(type)}</b>\n" +
                       $"재고 {_sim.GetStock(type):0.0} / 한도 {_sim.GetCapacity(type):0}\n" +
                       $"<color={HudTheme.GreenHex}>생산 +{_sim.GetProduction(type):0.0#}/s</color>   <color={HudText.Red}>소비 -{_sim.GetConsumption(type):0.0#}/s</color>\n" +
                       ReserveHint(type) +
                       $"<color={HudText.Muted}>창고 모듈로 한도를 늘릴 수 있습니다</color>";
            }
            return string.Empty;
        }

        private string NeedHover(int index)
        {
            var needs = _resources.Needs;
            if (index < 0 || index >= needs.Statuses.Count)
                return string.Empty;
            var n = needs.Statuses[index];
            var sb = new StringBuilder();
            sb.Append("<b>").Append(HudTheme.Icon(NeedIcon(n.Need))).Append(' ').Append(n.Need.DisplayName()).Append("</b>  ");
            if (n.Need == ResidentNeed.Diet)
            {
                for (int k = 0; k < FoodKindExtensions.All.Length; k++)
                {
                    var kind = FoodKindExtensions.All[k];
                    if (k > 0)
                        sb.Append(" · ");
                    sb.Append(kind.DisplayName()).Append(' ').Append((needs.DietShare(kind) * 100f).ToString("0")).Append('%');
                }
                sb.Append("\n<color=").Append(HudText.Muted).Append(">종류마다 절반이면 충족</color>");
            }
            else
            {
                sb.Append(Mathf.FloorToInt(n.Served + 1e-3f)).Append(" / ").Append(Mathf.CeilToInt(n.Demand - 1e-3f))
                  .Append("\n<color=").Append(HudText.Muted).Append(">거주 모듈 근처의 서비스 모듈이 채웁니다</color>");
            }
            if (needs.SatisfactionCap < PopulationSimulation.MaxSatisfaction - 0.5f)
                sb.Append("\n<color=").Append(HudText.Yellow).Append(">요구 미충족 · 만족도 상한 ").Append(needs.SatisfactionCap.ToString("0")).Append("</color>");
            return sb.ToString();
        }

        private string GrowthHover()
        {
            var pop = _population;
            var needs = _resources.Needs;
            float s = pop.Satisfaction;
            if (pop.IsGrowing)
                return $"<b>{HudTheme.Icon("growth")} 다음 주민</b> {pop.GrowthProgress * 100f:0}% ({pop.GetGrowthInterval(s):0}초 주기)";
            if (pop.IsGrowthBlockedByShortage)
                return $"<b>{HudTheme.Icon("growth")} 증가 정지</b>\n산소 · 물 · 식량 고갈";
            if (_sim.Population >= _sim.HousingCapacity)
                return $"<b>{HudTheme.Icon("growth")} 증가 정지</b>\n수용 인구 가득 · 거주 모듈 필요";
            if (needs.SatisfactionCap < _resources.Balance.GrowthMinSatisfaction)
                return $"<b>{HudTheme.Icon("growth")} 증가 정지</b>\n요구 미충족으로 만족도 상한 {needs.SatisfactionCap:0}\n<color={HudText.Muted}>의료 · 여가 모듈을 거주 모듈 근처에</color>";
            return $"<b>{HudTheme.Icon("growth")} 증가 정지</b>\n만족도 {_resources.Balance.GrowthMinSatisfaction:0} 미만";
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void HandleActiveStateChanged(ModuleInstance module, bool active)
        {
            _dirty = true;
        }

        /// <summary>연구 화면 ⑧ 비상 연결: 분리된 모듈 가운데 아직 가동 중인 수 · 가장 긴 남은 시간 (없으면 빈 글).</summary>
        private string GraceLine()
        {
            var sim = _station.Simulation;
            int n = sim.DisconnectGraceCount;
            return n > 0
                ? $"\n<color={HudText.Yellow}>그 가운데 {n}개는 비상 연결로 가동 중 (최대 {SpaceStation.Core.TimeText.Clock(sim.DisconnectGraceLongest)} 뒤 멈춤)</color>"
                : string.Empty;
        }

        // ---------------- 8번 HUD H1 (사용자 2026-11-29): 글자 라벨 → 아이콘 + 묶음별 접기 ----------------
        // 묶음 넷 = 등급 요구 (req) · 전력과 낮밤 (pow) · 자원 (res) · 주민 (pop). 제목 줄의 ▼ / ▶를 누르면 접고 폄 (PlayerPrefs "rp.fold.*" — 다음 판에도).
        // 접혀도 제목 줄에 핵심 숫자는 남음. 경고 (게임 오버 초읽기 · 정지 · 분리 · 노후 · 인구 감소)는 묶음과 따로 늘 보임. 설명은 마우스를 올리면 (툴팁).

        private static readonly string[] FoldGroups = { "req", "pow", "res", "pop" };
        private readonly HashSet<string> _folded = new HashSet<string>();
        private bool _foldLoaded;

        private bool Folded(string group)
        {
            if (!_foldLoaded)
            {
                _foldLoaded = true;
                foreach (var g in FoldGroups)
                    if (PlayerPrefs.GetInt("rp.fold." + g, 0) == 1)
                        _folded.Add(g);
            }
            return _folded.Contains(group);
        }

        private void ToggleFold(string group)
        {
            if (!_folded.Remove(group))
                _folded.Add(group);
            PlayerPrefs.SetInt("rp.fold." + group, _folded.Contains(group) ? 1 : 0);
            _dirty = true;
        }

        /// <summary>묶음 접기 단추 (눌러서 접고 폄 — 모양 ▼ / ▶로 구분).</summary>
        private string Fold(string group) => $"<link=g.{group}><size=70%><color={HudText.Muted}>{(Folded(group) ? "▶" : "▼")}</color></size></link> ";

        private static string NeedIcon(ResidentNeed need) => HudTheme.IconName(need); // 방 안 상태 화면과 같은 표 (HudTheme)

        private void Refresh()
        {
            _dirty = false;
            _sb.Clear();

            // 전력 묶음: 제목 = ⚡ 공급 / 수요 · 효율 (100% 미만 노랑, 50% 미만 빨강 + ▲ 모양)
            float eff = _sim.PowerEfficiency;
            string effColor = eff < 0.5f ? HudText.Red : eff < 1f ? HudText.Yellow : HudTheme.GreenHex;
            _sb.Append(Fold("pow")).Append("<link=power>").Append(HudTheme.Icon("power")).Append(' ')
               .Append(_sim.PowerSupply.ToString("0.#")).Append("<size=78%><color=").Append(HudText.Muted).Append("> / ").Append(_sim.PowerDemand.ToString("0.#")).Append("</color></size>")
               .Append("<pos=80%><color=").Append(effColor).Append('>').Append(eff < 1f ? "▲ " : "").Append((eff * 100f).ToString("0")).Append("%</color></link>\n");
            if (!Folded("pow"))
            {
                if (_sim.BatteryCapacity > 0f)
                {
                    float flow = _sim.BatteryFlow;
                    string flowColor = flow < 0f ? HudText.Orange : HudTheme.GreenHex;
                    _sb.Append("<size=88%>    <link=battery>").Append(HudTheme.Icon("battery")).Append(' ').Append(_sim.BatteryCharge.ToString("0"))
                       .Append("<color=").Append(HudText.Muted).Append("> / ").Append(_sim.BatteryCapacity.ToString("0")).Append("</color></link>")
                       .Append("<pos=80%><color=").Append(flowColor).Append('>').Append(flow.ToString("+0.#;-0.#;0")).Append("/s</color></size>\n");
                }
                var cycle = _resources.DayNight;
                if (cycle.Enabled)
                {
                    float time = _resources.ElapsedSeconds;
                    bool day = cycle.IsDay(time);
                    string remaining = SpaceStation.Core.TimeText.Clock(cycle.TimeUntilPhaseChange(time));
                    _sb.Append("<size=88%>    <link=daynight>").Append(HudTheme.Icon(day ? "sun" : "moon")).Append(' ').Append(remaining).Append("</link>");
                    float solar = cycle.SolarMultiplier(time);
                    if (solar < 0.999f)
                        _sb.Append("<pos=80%><color=").Append(HudText.Muted).Append('>').Append(HudTheme.Icon("power")).Append((solar * 100f).ToString("0")).Append("%</color>");
                    _sb.Append("</size>\n");
                }
            }

            // 자원 묶음: 제목 = 네 자원 재고 한 줄 (고갈 빨강 · 20% 미만 노랑), 펼치면 자원마다 한도 · 증감
            // 접혔을 때만 한 줄 요약 · 펼치면 요약 없이 첫 줄에 접기 단추 (재고 숫자가 두 번 나왔음)
            if (Folded("res"))
            {
            _sb.Append(Fold("res"));
            for (int i = 0; i < StockOrder.Length; i++)
            {
                var type = StockOrder[i];
                if (i > 0)
                    _sb.Append("<pos=").Append(6 + i * 23).Append("%>");
                _sb.Append("<link=").Append(HudTheme.IconName(type)).Append('>').Append(HudTheme.Icon(type)).Append(' ')
                   .Append("<color=").Append(StockColor(type)).Append('>').Append(_sim.GetStock(type).ToString("0")).Append("</color></link>");
            }
            _sb.Append('\n');
            }
            else
            {
                for (int i = 0; i < StockOrder.Length; i++)
                    AppendStockRow(StockOrder[i], i == 0 ? Fold("res") : "    ");
                AppendReserveWait();
                var damage = _resources.Damage;
                int repairing = damage.RepairingCount, capacity = damage.RepairCapacity, waiting = damage.Queue.Count;
                string slotColor = waiting > 0 ? HudText.Red : repairing >= capacity && repairing > 0 ? HudText.Yellow : HudText.Muted;
                // 2026-12-06 4번 검증 (판 1 · 2): 아이콘 + "0 / 1"만이라 수리 슬롯인 줄 몰랐고, 대기 수에 노후 칩과 같은 ⧗를 써 헷갈림 → 낱말로
                _sb.Append("<size=88%>    <link=repair>").Append(HudTheme.Icon("repair")).Append(" <color=").Append(slotColor).Append(">수리 ")
                   .Append(repairing).Append(" / ").Append(capacity);
                if (waiting > 0)
                    _sb.Append("  · 대기 ").Append(waiting);
                _sb.Append("</color></link></size>\n");
            }

            _body.SetText(_sb);
            if (_populationText != null)
                RefreshPopulation();
            if (_gradeText != null && _progression != null)
                RefreshGrade();
        }

        private string StockColor(ResourceType type)
        {
            float stock = _sim.GetStock(type), capacity = _sim.GetCapacity(type);
            return _sim.IsDepleted(type) ? HudText.Red : capacity > 0f && stock < capacity * 0.2f ? HudText.Yellow : HudTheme.TextHex;
        }

        /// <summary>경고 칩 (묶음과 따로 늘 보임): 게임 오버 초읽기 · 입력 부족 정지 · 코어와 분리 · 노후 · 인구 감소.</summary>
        private void AppendWarnings(StringBuilder sb)
        {
            int start = sb.Length;
            var failure = _resources.Failure;
            AppendFailureChip(sb, failure.OxygenRemaining, "warn.oxygen", "oxygen");
            AppendFailureChip(sb, failure.SatisfactionRemaining, "warn.riot", "satisfaction");
            AppendFailureChip(sb, failure.CoreRemaining, "warn.core", "module");
            // 2026-12-06 4번 검증 (판 1 · 2): 아이콘 + 숫자만이라 노후(⧗)를 파손 수로 읽음 → 칩마다 한 낱말 (정지 · 분리 · 노후)
            if (_sim.StoppedModuleCount > 0)
                Chip(sb, "warn.stop", HudText.Red, "pause", $"정지 {_sim.StoppedModuleCount}");
            var shedder = _station.Simulation.PowerPriority; // 연구 화면 ⑩-4 전력 배분으로 꺼 둔 모듈 (아이콘 + "끔 N" 글 — 색만으로 X)
            if (shedder != null && shedder.ShedCount > 0)
                Chip(sb, "warn.shed", HudText.Yellow, "power", PowerPriorityUi.ChipText(shedder));
            int inactive = _station.Grid.ModuleCount - _station.Connectivity.ActiveCount;
            if (inactive > 0)
                Chip(sb, "warn.unlink", HudText.Orange, "unlink", $"분리 {inactive}");
            int worn = 0;
            var durability = _resources.Durability;
            foreach (var info in durability.Modules)
                if (durability.EfficiencyFor(info.Current) < 1f)
                    worn++;
            if (worn > 0)
                Chip(sb, "warn.worn", HudText.Yellow, "worn", $"노후 {worn}");
            var pop = _population;
            if (pop.IsLosingFromOxygen || pop.IsLosingFromLowSatisfaction || pop.IsOvercrowded)
                Chip(sb, "warn.poploss", HudText.Red, "population", "▼");
            if (sb.Length > start)
                sb.Append('\n');
        }

        private readonly List<ModuleInstance> _focusList = new List<ModuleInstance>();
        private int _wornCycle, _unlinkCycle;

        /// <summary>노후 (가장 낡은 것부터) · 분리 모듈을 차례로 카메라 · 선택. 대상이 없으면 false.</summary>
        private bool FocusNext(string link)
        {
            _focusList.Clear();
            if (link == "warn.worn")
            {
                var durability = _resources.Durability;
                var worn = new List<DurabilityInfo>();
                foreach (var info in durability.Modules)
                    if (durability.EfficiencyFor(info.Current) < 1f && info.Module != null)
                        worn.Add(info);
                worn.Sort((a, b) => a.Current.CompareTo(b.Current));
                foreach (var info in worn)
                    _focusList.Add(info.Module);
            }
            else
            {
                foreach (var m in _station.Grid.Modules)
                    if (!_station.Connectivity.IsActive(m))
                        _focusList.Add(m);
            }
            if (_focusList.Count == 0)
                return false;
            ref int cycle = ref link == "warn.worn" ? ref _wornCycle : ref _unlinkCycle;
            var module = _focusList[cycle % _focusList.Count];
            cycle = (cycle + 1) % _focusList.Count;
            SpaceStation.Building.ModuleFocus.Focus(module);
            return true;
        }

        private void AppendFailureChip(StringBuilder sb, float remaining, string link, string icon)
        {
            if (remaining < 0f)
                return;
            Chip(sb, link, HudText.Red, "warning", $"{HudTheme.Icon(icon)} {SpaceStation.Core.TimeText.Clock(remaining)}");
        }

        private static void Chip(StringBuilder sb, string link, string color, string icon, string text)
        {
            sb.Append("<link=").Append(link).Append("><b><color=").Append(color).Append('>').Append(HudTheme.Icon(icon)).Append(' ').Append(text).Append("</color></b></link>   ");
        }

        private void RefreshGrade()
        {
            var p = _progression.Progression;
            _popSb.Clear();
            _popSb.Append("<size=118%>").Append(HudTheme.Icon("grade")).Append(" <b><color=").Append(HudTheme.AccentHex).Append('>')
                  .Append(p.Current.StationTitle).Append("</color></b></size>"); // 13-0: 시작 상태는 "등급 없음"
            if (_station.Simulation != null && _station.Simulation.FreeBuild)
            {
                // 12-12 자유 건설: 한도 대신 판 설정 (글자 — 색약)
                _popSb.Append("<pos=66%><size=80%><color=").Append(HudText.Muted).Append(">자유 건설 · 위기 ")
                      .Append(SpaceStation.Data.SandboxCrisisExtensions.DisplayName(SpaceStation.Data.GameStartOptions.SandboxCrisis)).Append("</color></size>");
            }
            _popSb.Append('\n');

            // 등급 요구 묶음: 다음 등급 이름 + 인구 · 모듈 칩 (채우면 흐리게, 모자라면 밝게 — 밝기로 구분) + 한도 모듈
            var next = p.Next;
            _popSb.Append(Fold("req")).Append("<size=88%>");
            if (next == null)
            {
                _popSb.Append("<color=").Append(HudText.Muted).Append(">최고 등급</color>");
            }
            else
            {
                int pop = _sim.Population, modules = StationProgression.CountGradeModules(_station.Grid); // 8-6: 장갑 격벽 제외
                int left = (pop < next.MinPopulation ? 1 : 0) + (modules < next.MinModules ? 1 : 0);
                _popSb.Append("<link=req.next><color=").Append(HudText.Muted).Append(">→ ").Append(next.DisplayName).Append("</color></link>");
                if (Folded("req"))
                {
                    _popSb.Append("<pos=66%>").Append(left > 0 ? $"<b>{left}</b> <color={HudText.Muted}>남음</color>" : $"<color=#7CFF9A>{HudTheme.Icon("grade")}</color>");
                }
                else
                {
                    _popSb.Append("   ");
                    ReqChip("req.pop", "population", pop, next.MinPopulation);
                    ReqChip("req.mod", "module", modules, next.MinModules);
                }
            }
            if (!Folded("req") && !(_station.Simulation != null && _station.Simulation.FreeBuild) && p.LimitedModule != null)
            {
                _popSb.Append("<link=req.lim><color=").Append(HudText.Muted).Append('>').Append(HudTheme.Icon("dock")).Append(' ')
                      .Append(p.CountLimited(_station.Grid)).Append('/').Append(p.CurrentLimit(_station.Grid)).Append("</color></link>");
            }
            _popSb.Append("</size>\n");
            AppendWarnings(_popSb);
            _gradeText.SetText(_popSb);
        }

        private void ReqChip(string link, string icon, int value, int target)
        {
            bool met = value >= target;
            _popSb.Append("<link=").Append(link).Append('>').Append(HudTheme.Icon(icon)).Append(' ');
            _popSb.Append(met ? $"<color={HudText.Muted}>" : "<b>").Append(value).Append('/').Append(target).Append(met ? "</color>" : "</b>");
            _popSb.Append("</link>   ");
        }

        private void RefreshPopulation()
        {
            var pop = _population;
            _popSb.Clear();

            // 주민 묶음: 제목 = 👤 인구 / 수용 · ♥ 만족도 (상한) · 증감
            _popSb.Append(Fold("pop")).Append("<link=population>").Append(HudTheme.Icon("population")).Append(' ');
            if (pop.IsOvercrowded)
                _popSb.Append("<color=").Append(HudText.Red).Append('>');
            _popSb.Append(_sim.Population);
            if (pop.IsOvercrowded)
                _popSb.Append("</color>");
            _popSb.Append("<size=78%><color=").Append(HudText.Muted).Append("> / ").Append(_sim.HousingCapacity).Append("</color></size></link>");

            float s = pop.Satisfaction;
            string sColor = s < _resources.Balance.LowSatisfactionThreshold ? HudText.Red
                : s < _resources.Balance.GrowthMinSatisfaction ? HudText.Yellow : HudTheme.TextHex;
            _popSb.Append("<pos=36%><link=satisfaction>").Append(HudTheme.Icon("satisfaction")).Append(" <color=").Append(sColor).Append('>').Append(s.ToString("0")).Append("</color>");
            if (pop.SatisfactionCap < PopulationSimulation.MaxSatisfaction - 0.5f) // 상한 = 요구 · 특성 · 정책 · 집 환경을 다 더한 값 (넘으면 내려감)
                _popSb.Append("<size=78%><color=").Append(HudText.Yellow).Append("> → ").Append(pop.SatisfactionCap.ToString("0")).Append("</color></size>");
            _popSb.Append("</link><pos=80%>");
            string rateColor = pop.SatisfactionRate < -0.001f ? HudText.Red : pop.SatisfactionRate > 0.001f ? HudTheme.GreenHex : HudText.Muted;
            // 2026-12-07 4b ⑤ (판 7 다시): 줄 끝 "-1.0/s"가 무엇의 변화인지 몰랐음 (링크 밖이라 툴팁도 없음) → 만족도 툴팁에 묶음
            _popSb.Append("<link=satisfaction><color=").Append(rateColor).Append('>').Append(pop.SatisfactionRate.ToString("+0.0#;-0.0#;0")).Append("/s</color></link>\n");

            var needs = _resources.Needs;
            if (!Folded("pop"))
            {
                // 4-9: 거주자 요구 충족 = 아이콘 + 채움 / 필요 (다 채우면 흐리게, 모자라면 밝게 · 반 미만 빨강) — 넷마다 줄을 바꿈 (넘침 방지)
                if (needs.Statuses.Count > 0)
                {
                    _popSb.Append("<size=85%>    ");
                    for (int i = 0; i < needs.Statuses.Count; i++)
                    {
                        var n = needs.Statuses[i];
                        float ratio = n.Ratio;
                        if (i > 0 && i % 4 == 0)
                            _popSb.Append("\n    ");
                        string c = ratio >= 0.999f ? HudText.Muted : ratio >= 0.5f ? HudText.Yellow : HudText.Red;
                        _popSb.Append("<link=need.").Append(i).Append('>').Append(HudTheme.Icon(NeedIcon(n.Need))).Append(" <color=").Append(c).Append('>');
                        if (n.Need == ResidentNeed.Diet)
                            _popSb.Append((Mathf.Clamp01(ratio) * 100f).ToString("0")).Append('%');
                        else
                            _popSb.Append(Mathf.FloorToInt(n.Served + 1e-3f)).Append('/').Append(Mathf.CeilToInt(n.Demand - 1e-3f));
                        _popSb.Append("</color></link>   ");
                    }
                    _popSb.Append("</size>\n");
                }
            }
            // 인구 증가 칩 (접혀도 보임 — 막히면 이유 아이콘)
            _popSb.Append("<size=85%>    <link=growth>");
            if (pop.IsGrowing)
                _popSb.Append(HudTheme.Icon("growth")).Append(' ').Append((pop.GrowthProgress * 100f).ToString("0")).Append("%<color=").Append(HudText.Muted).Append("> · ")
                      .Append(pop.GetGrowthInterval(s).ToString("0")).Append("초</color>");
            else if (pop.IsGrowthBlockedByShortage)
                _popSb.Append("<color=").Append(HudText.Red).Append('>').Append(HudTheme.Icon("growth")).Append(" ▲ ").Append(HudTheme.Icon("oxygen")).Append(HudTheme.Icon("water")).Append(HudTheme.Icon("food")).Append("</color>");
            else if (_sim.Population >= _sim.HousingCapacity)
                _popSb.Append("<color=").Append(HudText.Orange).Append('>').Append(HudTheme.Icon("growth")).Append(" ▲ ").Append(HudTheme.Icon("house_full")).Append("</color>");
            else if (needs.SatisfactionCap < _resources.Balance.GrowthMinSatisfaction)
                _popSb.Append("<color=").Append(HudText.Orange).Append('>').Append(HudTheme.Icon("growth")).Append(" ▲ ").Append(HudTheme.Icon("need_medical")).Append(HudTheme.Icon("need_fun")).Append("</color>");
            else
                _popSb.Append("<color=").Append(HudText.Orange).Append('>').Append(HudTheme.Icon("growth")).Append(" ▲ ").Append(HudTheme.Icon("satisfaction")).Append("</color>");
            _popSb.Append("</link>");
            // 연구 화면 ⑩-5 이민선 예보 (판 데이터 등급부터 · 정시 운행이면 승객 수까지): 같은 줄 끝 — 묶음을 접어도 보임, 안 보이면 빈 글 (= 지금 그대로)
            string immigration = ImmigrationForecastUi.HudItem(_station != null ? _station.Simulation : null, _immigration);
            if (immigration.Length > 0)
                _popSb.Append("<pos=52%>").Append(immigration);
            _popSb.Append("</size>");

            _populationText.SetText(_popSb);
        }

        private void AppendStockRow(ResourceType type, string lead)
        {
            float stock = _sim.GetStock(type);
            float net = _sim.GetNetRate(type);
            bool depleted = _sim.IsDepleted(type);
            float capacity = _sim.GetCapacity(type);
            _sb.Append("<size=88%>").Append(lead).Append("<link=").Append(HudTheme.IconName(type)).Append('>').Append(HudTheme.Icon(type)).Append(" <color=").Append(StockColor(type)).Append('>')
               .Append(stock.ToString("0")).Append("</color><color=").Append(HudText.Muted).Append("> / ").Append(capacity.ToString("0")).Append("</color>");
            AppendReserveMark(type, stock);
            _sb.Append("<pos=80%>");
            string netColor = net < -0.001f ? HudText.Red : net > 0.001f ? HudTheme.GreenHex : HudText.Muted;
            _sb.Append("<color=").Append(netColor).Append('>').Append(net.ToString("+0.0;-0.0;0")).Append("/s</color>");
            if (depleted && type != ResourceType.Metal)
                _sb.Append(" <color=").Append(HudText.Red).Append("><b>▲</b></color>");
            _sb.Append("</link></size>\n");
        }

        private MaintenanceAutomation Automation => _station != null && _station.Simulation != null ? _station.Simulation.Automation : null;

        /// <summary>
        /// 자원 보호선 눈금 (사용자 피드백 2026-10-15): 자동 정비 · 재건축이 남겨 두는 양을 줄 안에 "남김 80"으로.
        /// 재고가 그 아래면 주황, 지금 정비를 막고 있는 자원이면 "남김" 대신 렌치 아이콘 (아래 대기 줄이 설명). 금속과 지금 막고 있는 자원만 (줄이 붐비지 않게).
        /// M-119 고정 칸(58%)이 아니라 재고 바로 뒤에: 재고가 5자리면 고정 칸과 겹쳤음.
        /// </summary>
        private void AppendReserveMark(ResourceType type, float stock)
        {
            var auto = Automation;
            if (auto == null || !auto.ReserveActive)
                return;
            bool blocking = auto.WaitingForReserve && auto.WaitingResource == type;
            if (type != ResourceType.Metal && !blocking)
                return;
            float line = auto.ReserveLine(type);
            string color = blocking || stock < line ? HudText.Orange : HudText.Muted;
            _sb.Append("<size=70%><color=").Append(color).Append(">  ");
            if (blocking)
                _sb.Append(HudTheme.Icon("repair")).Append(' ');
            else
                _sb.Append("남김 ");
            _sb.Append(HudText.Amount(line)).Append("</color></size>");
        }

        /// <summary>툴팁: 자동 정비 · 재건축이 이 자원을 몇 개 남겨 두는지.</summary>
        private string ReserveHint(ResourceType type)
        {
            var auto = Automation;
            if (auto == null || !auto.ReserveActive)
                return "";
            return $"<color={HudText.Orange}>자동 정비 · 재건축은 이 자원을 {auto.ReserveLine(type):0}개 이상 남겨 둡니다 (자원 보호선 {auto.ReserveRatio * 100f:0}%, 연구 창에서 조절)</color>\n";
        }

        /// <summary>자동 정비가 보호선 때문에 멈춰 있을 때 한 줄 설명.</summary>
        private void AppendReserveWait()
        {
            var auto = Automation;
            if (auto == null || !auto.WaitingForReserve)
                return;
            // 패널 폭에 맞게 짧게 (긴 설명은 상태 줄 · 연구 창 · 자원 툴팁)
            var t = auto.WaitingResource;
            _sb.Append("<size=80%><color=").Append(HudText.Orange).Append('>').Append(HudTheme.Icon("repair")).Append(" 자동 정비 대기: ");
            if (ResourceSimulation.IsStock(t))
                _sb.Append(HudText.ResourceName(t)).Append(' ').Append(auto.ReserveLine(t).ToString("0")).Append("개는 남겨 둠 · ")
                   .Append(Mathf.Ceil(auto.WaitingShortfall).ToString("0")).Append(" 더 모이면 정비");
            else
                _sb.Append(HudText.ResourceName(t)).Append(" 부족");
            _sb.Append("</color></size>\n");
        }
    }
}
