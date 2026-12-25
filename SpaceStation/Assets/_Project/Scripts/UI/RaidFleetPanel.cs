using SpaceStation.Audio;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 외부 위협 X1c 습격 창 (사용자 결정 2026-11-28). 비장의 카드 고르기 = 화면 위쪽 가운데 (역병 · 비리 창과 같은 모양, 파업 · 방문 창 아래),
    /// 전투 중 = 왼쪽 위에 붙은 좁은 창 (가운데를 가리면 다가오는 함대 · 부서지는 파츠가 안 보임 — 플레이 확인 2026-11-28).
    /// 습격 중: 단계 · 세력 · 남은 시간 (기함) · 남은 함선 (손상 단계 글자) · 기함 함교 체력 막대 (% 글자) · 파츠 다섯 상태 글자 · 비장의 카드 [쓰기].
    /// 함대 습격이 열렸는데 비장의 카드를 아직 안 고름: 고르기 버튼 둘 (방주 방패 · 궤도 포격). 상태는 색만이 아니라 글자로 (사용자 색약).
    /// </summary>
    [DefaultExecutionOrder(-250)]
    public sealed class RaidFleetPanel : MonoBehaviour
    {
        private const float BoxWidth = 940f;
        private const float DockWidth = 560f;
        private const float DockPad = 22f;
        private const string Bad = "#FFB0A0";
        private const string Good = "#A8F0C0";

        [SerializeField] private StationController _station;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Sprite _fillSprite;
        [SerializeField] private Sprite _frameSprite;
        [SerializeField] private Sprite _buttonSprite;
        [SerializeField] private HoloArt _holoArt;
        [SerializeField] private float _refreshSeconds = 0.25f;

        private HoloUi _ui;
        private StationSimulation _sim;
        private RaidFleetSystem _raid;
        private ModuleSelectionController _selection;
        private RectTransform _box, _barBack, _barFill;
        private CanvasGroup _group;
        private TMP_Text _title, _detail, _parts, _barText;
        /// <summary>연구 화면 ⑩-7 "포탑 반격 노림" 줄 (무료 등급 · 요격 교범부터, 습격 중에만).</summary>
        private TMP_Text _target;
        /// <summary>노림 줄 아래 [규칙 바꾸기] (방어 목표 규칙이 켜졌을 때만 — 연구 카드가 없는 판 (서사판 D-21)도 여기서 고름, 2026-12-05).</summary>
        private Button _rule;
        private Button _choiceA, _choiceB, _use;
        private TMP_Text _choiceALabel, _choiceBLabel, _useLabel;
        private float _nextRefresh;
        private int _layout = -1; // 0 = 가운데 (카드 고르기) · 1 = 왼쪽 위 (전투 중)

        /// <summary>지금 화면에 떠 있는 높이 (0 = 숨김) — 역병 · 비리 창이 그 아래로 쌓을 때.</summary>
        public static float ShownHeight { get; private set; }

        private void Start()
        {
            _sim = _station != null ? _station.Simulation : null;
            _raid = _sim?.RaidFleet;
            if (_raid == null)
            {
                gameObject.SetActive(false);
                return;
            }
            _selection = FindFirstObjectByType<ModuleSelectionController>();
            _ui = HoloUi.For(_holoArt, _font, _fillSprite, _frameSprite, _buttonSprite);
            Build();
            _raid.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_raid != null)
                _raid.Changed -= Refresh;
            ShownHeight = 0f;
        }

        private void Update()
        {
            if (_ui == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + _refreshSeconds;
            Refresh();
        }

        private void Build()
        {
            _box = HoloUi.Rect("RaidFleetBox", (RectTransform)transform);
            _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, 1f);
            _box.sizeDelta = new Vector2(BoxWidth, 220f);
            _ui.Panel(_box.gameObject, new Color(0.06f, 0.03f, 0.03f, 0.98f), HudTheme.Negative);
            _box.SetAsFirstSibling();
            var back = HoloUi.Rect("Backing", _box);
            HoloUi.Stretch(back, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            back.SetAsFirstSibling();
            var bi = back.gameObject.AddComponent<Image>();
            bi.color = new Color(0.045f, 0.03f, 0.03f, 0.97f);
            bi.raycastTarget = false;
            _group = _box.gameObject.AddComponent<CanvasGroup>();
            _title = _ui.Label(_box, "", 28f, TextAlignmentOptions.Center);
            HoloUi.Place(_title.rectTransform, new Vector2(0f, -8f), new Vector2(BoxWidth, 38f));
            _detail = _ui.Label(_box, "", 18f, TextAlignmentOptions.Center, wrap: true);
            HoloUi.Place(_detail.rectTransform, new Vector2(20f, -46f), new Vector2(BoxWidth - 40f, 26f));
            _barBack = _ui.Bar(_box, new Color(0.08f, 0.05f, 0.05f, 1f), new Color(0.95f, 0.55f, 0.35f, 1f), out _barFill);
            HoloUi.Place(_barBack, new Vector2(120f, -78f), new Vector2(BoxWidth - 240f, 16f));
            _barText = _ui.Label(_box, "", 16f, TextAlignmentOptions.Center);
            HoloUi.Place(_barText.rectTransform, new Vector2(0f, -96f), new Vector2(BoxWidth, 22f));
            _parts = _ui.Label(_box, "", 17f, TextAlignmentOptions.Center, wrap: true);
            HoloUi.Place(_parts.rectTransform, new Vector2(20f, -118f), new Vector2(BoxWidth - 40f, 24f));
            _target = _ui.Label(_box, "", 16f, TextAlignmentOptions.Left, wrap: true); // ⑩-7 자리는 Refresh가 (습격 창 = 왼쪽 위에 붙은 좁은 창)
            _target.gameObject.SetActive(false);
            _rule = _ui.TechButton(_box, DefensePriorityUi.CycleText, 16f, () => { DefensePriorityUi.Cycle(_sim); Refresh(); }, clickSound: true);
            _rule.gameObject.SetActive(false);
            _choiceA = Btn(() => Choose(TrumpCard.ArkShield), new Vector2(150f, -146f), out _choiceALabel);
            _choiceB = Btn(() => Choose(TrumpCard.OrbitalStrike), new Vector2(490f, -146f), out _choiceBLabel);
            _use = Btn(Use, new Vector2(320f, -146f), out _useLabel);
            Show(false, 0f);
        }

        private Button Btn(System.Action onClick, Vector2 at, out TMP_Text label)
        {
            var b = _ui.TechButton(_box, "", 19f, onClick, clickSound: true);
            HoloUi.Place((RectTransform)b.transform, at, new Vector2(300f, 64f));
            label = b.GetComponentInChildren<TMP_Text>();
            label.enableWordWrapping = true;
            return b;
        }

        private void Choose(TrumpCard card)
        {
            if (!_raid.ChooseTrump(card))
                AudioService.TryPlay(l => l.UiError);
            Refresh();
        }

        private void Use()
        {
            bool ok;
            if (_raid.Trump == TrumpCard.ArkShield)
                ok = _raid.UseArkShield();
            else
            {
                var m = _selection != null ? _selection.Selected : null;
                ok = _raid.UseOrbitalStrike(m);
                if (!ok && (m == null || !_raid.CanLaunchFrom(m)))
                    _sim.Report("궤도 포격: 발사대로 쓸 바깥 모듈 (코어 아님 · 가동 중)을 먼저 선택하세요", false);
            }
            if (!ok)
                AudioService.TryPlay(l => l.UiError);
            Refresh();
        }

        private void Show(bool visible, float height)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = visible;
            _group.interactable = visible;
            _box.sizeDelta = new Vector2(_layout == 1 ? DockWidth : BoxWidth, height);
            ShownHeight = visible && _layout != 1 ? height + 14f : 0f; // 왼쪽 위에 붙으면 가운데 창들을 밀지 않음
        }

        /// <summary>가운데 (카드 고르기) ↔ 왼쪽 위 (전투 중) 자리 · 글자 정렬 바꾸기.</summary>
        /// <summary>
        /// 외부 위협 2차 ③ 방어 편대 한 줄 (둘째 줄): "방어 편대 4/6척 · 집중 호위함 2 (3D 목표 고리를 눌러 바꿈) · 다시 만드는 중 1:20 · 드론 막음".
        /// 편대가 없으면 (연구 전 · 조선소 없음) 줄 없음 = 지금 창 그대로.
        /// </summary>
        private void AppendSquadron(System.Text.StringBuilder sb)
        {
            int cap = _raid.SquadronCapacity;
            if (cap <= 0)
                return;
            sb.Append($"\n방어 편대 {_raid.SquadronShips} / {cap}척");
            int focus = _raid.SquadronFocus;
            if (focus >= 0)
            {
                var s = _raid.Ships[focus];
                string name = s.Class == RaidShipClass.Flagship ? "기함" : s.Class == RaidShipClass.Scout ? "정찰선" : "호위함";
                sb.Append($" · 집중 <b>{name} {focus + 1}</b> <color={HudText.Muted}>(다시 누르면 풀림)</color>");
            }
            else
                sb.Append($" · <color={HudText.Muted}>집중 = 노림 규칙 · 함선을 눌러 집중 목표</color>");
            if (_raid.SquadronRebuildLeft > 0f)
                sb.Append($" · 다시 만드는 중 {SpaceStation.Core.TimeText.Clock(_raid.SquadronRebuildLeft)}");
            if (_raid.Branch == DefenseBranch.Counter && _raid.SquadronShips > 0)
                sb.Append(" · 드론 막음");
        }

        private void Arrange(bool dock)
        {
            int want = dock ? 1 : 0;
            if (_layout == want)
                return;
            _layout = want;
            var anchor = dock ? new Vector2(0f, 1f) : new Vector2(0.5f, 1f);
            _box.anchorMin = _box.anchorMax = _box.pivot = anchor;
            var align = dock ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            _title.alignment = _detail.alignment = _barText.alignment = _parts.alignment = align;
            _title.fontSize = dock ? 24f : 28f;
            _parts.fontSize = dock ? 16f : 17f;
            if (dock)
            {
                float w = DockWidth - DockPad * 2f;
                HoloUi.Place(_title.rectTransform, new Vector2(DockPad, -8f), new Vector2(w, 36f));
                HoloUi.Place(_detail.rectTransform, new Vector2(DockPad, -44f), new Vector2(w, 48f));
                HoloUi.Place(_barBack, new Vector2(DockPad, -98f), new Vector2(w, 14f));
                HoloUi.Place(_barText.rectTransform, new Vector2(DockPad, -116f), new Vector2(w, 22f));
                HoloUi.Place(_parts.rectTransform, new Vector2(DockPad, -140f), new Vector2(w, 48f));
            }
            else
            {
                HoloUi.Place(_title.rectTransform, new Vector2(0f, -8f), new Vector2(BoxWidth, 38f));
                HoloUi.Place(_detail.rectTransform, new Vector2(20f, -46f), new Vector2(BoxWidth - 40f, 26f));
                HoloUi.Place(_barBack, new Vector2(120f, -78f), new Vector2(BoxWidth - 240f, 16f));
                HoloUi.Place(_barText.rectTransform, new Vector2(0f, -96f), new Vector2(BoxWidth, 22f));
                HoloUi.Place(_parts.rectTransform, new Vector2(20f, -118f), new Vector2(BoxWidth - 40f, 24f));
            }
        }

        /// <summary>파업 경고 · 방문 대응 창이 떠 있으면 그 아래로.</summary>
        private float BoxY()
        {
            float y = -314f;
            var crisis = _sim.Crisis;
            if (crisis != null && crisis.Phase != SocialCrisisSystem.CrisisPhase.Calm)
                y -= crisis.Phase == SocialCrisisSystem.CrisisPhase.Warning ? 200f : 114f;
            if (_sim.Contact != null && _sim.Contact.Visiting)
                y -= 206f;
            return y;
        }

        private static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        private static string StageName(RaidStage s) => s == RaidStage.Scout ? "정찰" : s == RaidStage.Fleet ? "함대 습격" : "기함 습격";

        private static string StageWord(RaidShip s) => !s.Alive ? "꺾임" : s.DamageStage == 0 ? "멀쩡" : s.DamageStage == 1 ? "연기" : "불";

        private void Refresh()
        {
            if (_ui == null)
                return;
            bool choose = _raid.TrumpChoicePending && !_sim.Session.IsGameOver && !_sim.Events.Suppressed; // 12-12 자유 건설 위기 끔 = 습격 없음 → 고를 것도 없음
            // 8번 HUD H2: 고르기는 접힌 카드 줄 (습격 중 왼쪽 위 전투 창은 카드가 아님)
            bool chooseFull = WarningCards.Report(transform, _ui, "trump", choose && !_raid.Active, "adj_crosshair", "비장의 카드", 15);
            if (choose && !_raid.Active && !chooseFull)
                choose = false;
            if (_sim.Session.IsGameOver || (!_raid.Active && !choose))
            {
                Show(false, 0f);
                return;
            }
            bool raid = _raid.Active;
            Arrange(raid);
            _box.anchoredPosition = raid ? new Vector2(24f, -200f) : new Vector2(WarningCards.ExpandedX(_box), WarningCards.ExpandedY); // 왼쪽 위 = 펼친 관리 메뉴 (연구 · 주민 · 외부 접촉 · 시스템) 아래 — -96이면 겹쳤음 (8번 HUD 점검 2026-11-29)
            SetActive(_barBack, raid && _raid.Stage == RaidStage.Flagship);
            SetActive(_barText.rectTransform, raid && _raid.Stage == RaidStage.Flagship);
            SetActive(_parts.rectTransform, raid && _raid.Stage == RaidStage.Flagship && _raid.Detailed);
            string targetLine = raid ? DefensePriorityUi.RaidLine(_sim) : null; // 연구 화면 ⑩-7 (무료 등급 전 · 요격 교범 전 = null = 지금 창 그대로)
            SetActive(_target.rectTransform, targetLine != null);
            bool ruleButton = targetLine != null && _sim.DefensePriority != null && _sim.DefensePriority.CanChoose;
            SetActive(_rule.transform, ruleButton);
            SetActive(_choiceA.transform, choose);
            SetActive(_choiceB.transform, choose);
            bool canUse = _raid.CanUseTrump(out string why);
            SetActive(_use.transform, !choose && raid && _raid.Trump != TrumpCard.None && !_raid.TrumpUsed);
            if (!raid)
            {
                Show(true, 136f);
                _title.SetText($"{HudTheme.Icon("warning")} <b>비장의 카드 고르기</b>  <size=70%><color={HudText.Muted}>함대 습격이 열렸습니다 · 한 판에 한 번</color></size>");
                _detail.SetText("<color=#F4ECE8>습격 중에 한 번 쓸 수 있는 카드를 하나 고르세요</color>");
                HoloUi.Place(_choiceA.GetComponent<RectTransform>(), new Vector2(150f, -64f), new Vector2(300f, 64f));
                HoloUi.Place(_choiceB.GetComponent<RectTransform>(), new Vector2(490f, -64f), new Vector2(300f, 64f));
                ChoiceLabels();
                return;
            }
            string time = _raid.Stage == RaidStage.Flagship
                ? (_raid.Detailed && !_raid.PartAlive(RaidPartKind.Engine) ? $"  <color={Good}>엔진 꺾임 · 물러가지 못함</color>" : $"  <color={HudText.Orange}>{Clock(_raid.TimeLeft)}</color>")
                : "";
            _title.SetText($"{HudTheme.Icon("warning")} <b>{_raid.Source} {(_raid.Flagship != null && _raid.Flagship.Elite ? "정예 " : "")}{StageName(_raid.Stage)}</b>{time}");
            var sb = new System.Text.StringBuilder("<color=#F4ECE8>");
            int scouts = 0, escorts = 0, sAlive = 0, eAlive = 0, smoke = 0, fire = 0;
            foreach (var s in _raid.Ships)
            {
                if (s.Class == RaidShipClass.Scout) { scouts++; if (s.Alive) sAlive++; }
                else if (s.Class == RaidShipClass.Escort)
                {
                    escorts++;
                    if (s.Alive) eAlive++;
                    if (s.Alive && s.DamageStage == 1) smoke++;
                    if (s.Alive && s.DamageStage == 2) fire++;
                }
            }
            if (scouts > 0)
                sb.Append($"정찰선 {sAlive} / {scouts}척");
            if (escorts > 0)
            {
                if (scouts > 0) sb.Append(" · ");
                sb.Append($"호위함 {eAlive} / {escorts}척");
                if (smoke + fire > 0)
                    sb.Append($" (연기 {smoke} · 불 {fire})");
            }
            if (_raid.Detailed && _raid.FirepowerScale < 0.999f)
                sb.Append($" · 포격 {_raid.FirepowerScale * 100f:0}%");
            if (_raid.ShieldTimeLeft > 0f)
                sb.Append($" · <color={Good}>방주 방패 {SpaceStation.Core.TimeText.Clock(_raid.ShieldTimeLeft)}</color>");
            if (_raid.StrikeCharging)
                sb.Append($" · <color={Good}>궤도 포격 충전 {SpaceStation.Core.TimeText.Clock(_raid.StrikeTimeLeft)} (발사대를 지키세요)</color>");
            AppendSquadron(sb);
            _detail.SetText(sb.Append("</color>").ToString());
            float height = 44f + Mathf.Max(24f, _detail.GetPreferredValues(_detail.text, DockWidth - DockPad * 2f, 0f).y) + 10f;
            var f = _raid.Flagship;
            if (_raid.Stage == RaidStage.Flagship && f != null)
            {
                HoloUi.SetBar(_barFill, f.MaxHp > 0f ? f.Hp / f.MaxHp : 0f);
                _barText.SetText($"<color=#F4ECE8>함교 {Mathf.Max(0f, f.Hp):0} / {f.MaxHp:0} ({(f.MaxHp > 0f ? f.Hp / f.MaxHp * 100f : 0f):0}%)</color>{(_raid.ShieldUp ? $"  <color={HudText.Muted}>방패 발생기가 피해 -{(1f - _raid.Config.ShieldHullFactor) * 100f:0}%</color>" : "")}");
                height = 140f;
                if (_raid.Detailed)
                {
                    var p = new System.Text.StringBuilder();
                    int n = 0;
                    foreach (var part in f.Parts)
                    {
                        if (n++ > 0) p.Append(n == 4 ? "\n" : "  ·  "); // 좁은 창: 세 개씩 두 줄
                        p.Append(RaidFleetSystem.PartName(part.Kind)).Append(' ');
                        p.Append(part.Alive ? $"{part.Hp / part.MaxHp * 100f:0}%" : $"<color={Good}><b>꺾임</b></color>");
                        if (part.Kind == RaidPartKind.ShieldGen && f.ShieldReviveLeft > 0f)
                            p.Append($" ({f.ShieldReviveLeft:0}초 뒤 되살아남)"); // ⑥ 정예 기함
                    }
                    _parts.SetText($"<color=#F4ECE8>{p}</color>");
                    height = 194f;
                }
            }
            if (targetLine != null) // ⑩-7 포탑 반격 노림: 함선 · 파츠 줄 아래 · [쓰기] 위 (대상 = 이름 · 체력 · 손상 단계 글자)
            {
                float w = DockWidth - DockPad * 2f;
                string text = $"<color=#F4ECE8>{targetLine}</color>";
                _target.SetText(text);
                float h = Mathf.Max(22f, _target.GetPreferredValues(text, w, 0f).y);
                HoloUi.Place(_target.rectTransform, new Vector2(DockPad, -height), new Vector2(w, h));
                height += h + 6f;
                if (ruleButton) // 노림 줄 바로 아래 왼쪽 (줄 끝 "· 규칙 ○○"이 지금 규칙)
                {
                    HoloUi.Place((RectTransform)_rule.transform, new Vector2(DockPad, -height), new Vector2(170f, 34f));
                    height += 42f;
                }
            }
            if (_use.gameObject.activeSelf)
            {
                HoloUi.Place(_use.GetComponent<RectTransform>(), new Vector2(DockPad, -height), new Vector2(300f, 64f));
                _use.interactable = canUse;
                string label = _raid.Trump == TrumpCard.ArkShield
                    ? $"<b>방주 방패 펼치기</b>\n<size=82%>{_raid.Config.ShieldSeconds:0}초 포격을 모두 막음</size>"
                    : $"<b>궤도 포격</b>\n<size=82%>{(canUse ? "선택한 바깥 모듈을 발사대로" : why)}</size>";
                _useLabel.SetText(label);
                height += 74f;
            }
            Show(true, height + 6f);
        }

        private void ChoiceLabels()
        {
            var c = _raid.Config;
            _choiceALabel.SetText($"<b>방주 방패</b>\n<size=80%>{c.ShieldSeconds:0}초 포격을 모두 막음 · 코어에 침입 드론</size>");
            _choiceBLabel.SetText($"<b>궤도 포격</b>\n<size=80%>기함에 큰 피해 · 발사대를 {c.StrikeCharge:0}초 지킴</size>");
        }

        private static void SetActive(Transform t, bool on)
        {
            if (t.gameObject.activeSelf != on)
                t.gameObject.SetActive(on);
        }
    }
}
