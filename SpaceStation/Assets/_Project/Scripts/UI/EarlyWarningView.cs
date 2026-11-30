using System.Collections.Generic;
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
    /// Phase 6 조기 경보 (방어 연구 Lv.1~2).
    /// - 상단 배너: "운석 접근 · 0:12" / "태양 폭풍 접근 · 0:12" + 경보음, 남은 시간이 줄어들고 테두리가 깜빡임
    /// - 방어 Lv.2: 맞을 예정인 모듈 위에 "운석 예상" 표시 (예정 대상이 철거되면 다시 뽑힌 곳으로 옮겨감)
    /// - 연구 화면 ② 후속 (사용자 결정 2026-11-29): 화면 전체 연구 화면이 열린 동안에도 배너는 그 위에 보임 (연구 화면이 이 오브젝트 앞 순서에 끼움).
    ///   열린 동안만 배너 둘을 탭 머리 왼쪽 빈 칸 (<see cref="ResearchScreen.NoticeColumn"/>)으로 옮기고 (좁은 화면은 줄여서), 닫으면 원래 자리로.
    ///   정거장 위 "운석 예상" 표시는 열린 동안 숨김 (덮여서 의미 없음)
    /// - 연구 화면 ⑤: 왼쪽 위 해금 줄을 펼치면 배너 칸이 펼친 목록 아래로 내려가고 왼쪽 이웃 위에 들어가게 줄어듦 (접으면 제자리, <see cref="ResearchScreen.RowBottomNow"/>)
    /// 내용은 코드로 만든다 (씬에는 글꼴·스프라이트만 연결된 빈 오브젝트).
    /// </summary>
    public sealed class EarlyWarningView : MonoBehaviour
    {
        /// <summary>배너 자리 · 크기 (캔버스 위 가운데 기준) — 경보 배너 · 그 아래 유성우 배너.</summary>
        public const float BannerTop = -150f, BannerWidth = 560f, ShowerTop = -232f, ShowerWidth = 620f, BannerHeight = 74f;
        /// <summary>연구 화면이 열린 동안 배너를 가장 작게 줄이는 배율 (4:3 1440 너비 = 약 0.74).</summary>
        public const float MinResearchScale = 0.6f;
        /// <summary>⑤ 해금 줄이 펼쳐져 배너가 내려왔을 때 왼쪽 이웃 위에 들어가게 더 줄이는 가장 작은 배율.</summary>
        public const float MinFitScale = 0.45f;

        [SerializeField] private StationController _station;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Sprite _fillSprite;
        [SerializeField] private Sprite _frameSprite;
        [SerializeField] private Camera _camera;
        [SerializeField] private float _markerHeight = 1.35f;

        private sealed class Marker
        {
            public RectTransform Rect;
            public ModuleInstance Module;
            public Vector3 World;
        }

        private HoloUi _ui;
        private StationSimulation _sim;
        private RectTransform _banners; // 배너 둘의 묶음 (화면 전체 · 기준점 위 가운데) — 연구 화면이 열린 동안 이것만 옮기고 줄임 (배너의 등장 미끄러짐은 그대로)
        private bool _researchFit;
        // ⑤ 자리 계산은 화면 크기 · 해금 줄 아래 끝이 바뀔 때만 (왼쪽 이웃 높이는 화면 높이가 바뀔 때만)
        private bool _fitCached;
        private Vector2 _fitSize;
        private float _fitRow, _fitNeighbor, _fitScale;
        private Vector2 _fitOffset;
        private RectTransform _banner;
        private CanvasGroup _group;
        private Image _frame;
        private TMP_Text _title;
        private TMP_Text _detail;
        private UiTween _tween;
        private int _shownSeconds = -1;
        // 12-3c 유성우 방향 예보 배너 (일반 경보 배너 아래)
        private MeteorShowerSystem _shower;
        private Image _showerFrame;
        private TMP_Text _showerTitle;
        private TMP_Text _showerDetail;
        private UiTween _showerTween;
        private string _showerText;
        private readonly List<Marker> _markers = new List<Marker>();
        private readonly Stack<RectTransform> _pool = new Stack<RectTransform>();

        private void Start()
        {
            _sim = _station != null ? _station.Simulation : null;
            if (_sim == null)
            {
                enabled = false;
                return;
            }
            if (_camera == null)
                _camera = Camera.main;
            _ui = new HoloUi(_font, _fillSprite, _frameSprite, null);
            _banners = HoloUi.Rect("Banners", transform); // 대상 표시 (나중에 만들어짐)보다 앞 = 지금처럼 배너 위에 대상 표시
            HoloUi.Stretch(_banners);
            _banners.pivot = new Vector2(0.5f, 1f);
            BuildBanner();
            _shower = _sim.MeteorShower;
            BuildShowerBanner();
            _sim.Events.UpcomingChanged += HandleUpcomingChanged;
            _sim.MeteorPlanChanged += RebuildMarkers;
            if (_sim.Events.Upcoming != null)
                HandleUpcomingChanged(_sim.Events.Upcoming); // 불러온 판
            RebuildMarkers();
        }

        private void OnDestroy()
        {
            if (_sim == null)
                return;
            _sim.Events.UpcomingChanged -= HandleUpcomingChanged;
            _sim.MeteorPlanChanged -= RebuildMarkers;
        }

        private void BuildBanner()
        {
            _banner = HoloUi.Rect("WarningBanner", _banners);
            _banner.anchorMin = _banner.anchorMax = _banner.pivot = new Vector2(0.5f, 1f);
            _banner.anchoredPosition = new Vector2(0f, BannerTop);
            _banner.sizeDelta = new Vector2(BannerWidth, BannerHeight);
            _ui.Panel(_banner.gameObject, new Color(0.16f, 0.05f, 0.03f, 0.9f), HudTheme.Negative);
            _banner.GetComponent<Image>().raycastTarget = false;
            _frame = _banner.Find("Frame").GetComponent<Image>();
            _group = _banner.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;
            _title = _ui.Label(_banner, "", 26f, TextAlignmentOptions.Center);
            HoloUi.Place(_title.rectTransform, new Vector2(0f, -6f), new Vector2(560f, 36f));
            _detail = _ui.Label(_banner, "", 15f, TextAlignmentOptions.Center);
            HoloUi.Place(_detail.rectTransform, new Vector2(0f, -42f), new Vector2(560f, 24f));
            _tween = new UiTween(_banner, _group, new Vector2(0f, 24f), 0.2f, 0.25f);
        }

        private void BuildShowerBanner()
        {
            var banner = HoloUi.Rect("ShowerBanner", _banners);
            banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
            banner.anchoredPosition = new Vector2(0f, ShowerTop);
            banner.sizeDelta = new Vector2(ShowerWidth, BannerHeight);
            _ui.Panel(banner.gameObject, new Color(0.18f, 0.04f, 0.02f, 0.9f), HudTheme.Negative);
            banner.GetComponent<Image>().raycastTarget = false;
            _showerFrame = banner.Find("Frame").GetComponent<Image>();
            var group = banner.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0f;
            _showerTitle = _ui.Label(banner, "", 26f, TextAlignmentOptions.Center);
            HoloUi.Place(_showerTitle.rectTransform, new Vector2(0f, -6f), new Vector2(620f, 36f));
            _showerDetail = _ui.Label(banner, "", 15f, TextAlignmentOptions.Center);
            HoloUi.Place(_showerDetail.rectTransform, new Vector2(0f, -42f), new Vector2(620f, 24f));
            _showerTween = new UiTween(banner, group, new Vector2(0f, 24f), 0.2f, 0.25f);
        }

        private void UpdateShower()
        {
            if (_shower == null)
                return;
            _showerTween.Update();
            bool on = _shower.Active && !_sim.Session.IsGameOver;
            if (!on)
            {
                if (_showerTween.Visible)
                    _showerTween.Hide();
                _showerText = null;
                return;
            }
            if (!_showerTween.Visible)
            {
                _showerTween.Play(restart: true);
                // 경보 위계 (2026-11-25): 유성우 예보 = 주의 · 습격 포격 예보 = 위험. 2026-11-26 바깥 알림: 유성우는 주의 자리에 뜻 소리 (주의 음형 + 레이더 핑 + 다가오는 바람),
                // 화면 좌우 = 오는 방향 — 습격 포격은 위험 경보 그대로 (포격 소리 raid_*는 따로)
                if (_shower.IsRaid)
                    AlertSound.TryPlay(AlertLevel.Danger);
                else if (AudioService.Instance != null && AudioService.Instance.Library != null)
                    AlertSound.TryPlayAs(AlertLevel.Caution, AudioService.Instance.Library.MeteorShowerWarn,
                        pan: _camera != null ? NoticeSound.DirectionPan(_shower.Direction, _camera.transform.right) : 0f);
            }
            int seconds = Mathf.Max(0, Mathf.CeilToInt(_shower.TimeLeft));
            string dir = MeteorShowerSystem.DirectionName(_shower.Direction);
            string title = _shower.Phase == MeteorShowerSystem.ShowerPhase.Warning
                ? $"{HudTheme.Icon("warning")} <b>{_shower.Label} 예보 · {dir}</b>  <color={HudText.Orange}>{seconds / 60}:{seconds % 60:00}</color>"
                : $"{HudTheme.Icon("warning")} <b>{_shower.Label} · {dir}</b>  <color={HudText.Orange}>{_shower.WavesDone}/{_shower.Waves}파</color>";
            if (title != _showerText)
            {
                _showerText = title;
                _showerTitle.SetText(title);
                _showerDetail.SetText($"<color=#E8C8C0>붉은 면 모듈 {_shower.FacingModules.Count}개가 맞을 수 있음 · 파마다 약 {_shower.HitsPerWave}개 · 앞을 가리거나 실드 · 포탑으로 보강</color>");
            }
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f));
            var c = HudTheme.Negative;
            _showerFrame.color = new Color(c.r, c.g, c.b, pulse);
        }

        private void HandleUpcomingChanged(GameEventData upcoming)
        {
            _shownSeconds = -1;
            if (upcoming == null)
            {
                _tween.Hide();
                return;
            }
            _tween.Play(restart: !_tween.Visible);
            AlertSound.TryPlay(AlertLevel.Caution); // 경보 위계 (2026-11-25): 운석 · 태양 폭풍 접근 예보 = 주의
            Refresh();
        }

        private void Update()
        {
            if (_tween == null)
                return;
            _tween.Update();
            UpdateShower();
            if (_sim.Session.IsGameOver)
            {
                if (_tween.Visible)
                    _tween.Hide();
                if (_markers.Count > 0)
                    RebuildMarkersEmpty();
                return;
            }
            if (_sim.Events.Upcoming != null)
            {
                Refresh();
                float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f));
                var c = HudTheme.Negative;
                _frame.color = new Color(c.r, c.g, c.b, pulse);
            }
        }

        private void LateUpdate()
        {
            bool covered = ResearchScreen.IsOpenNow; // 화면 전체 연구 화면 (② 후속)
            FitToResearchScreen(covered);
            if (_camera == null)
                return;
            foreach (var m in _markers)
            {
                if (covered) // 정거장이 덮여 있는 동안 정거장 위 표시는 숨김
                {
                    if (m.Rect.gameObject.activeSelf)
                        m.Rect.gameObject.SetActive(false);
                    continue;
                }
                Vector3 screen = _camera.WorldToScreenPoint(m.World);
                bool on = screen.z > 0f;
                if (m.Rect.gameObject.activeSelf != on)
                    m.Rect.gameObject.SetActive(on);
                if (on)
                    m.Rect.position = new Vector3(screen.x, screen.y, 0f);
            }
        }

        /// <summary>연구 화면이 열린 동안: 배너 묶음을 탭 머리 왼쪽 칸으로 (해상도가 바뀌어도 프레임마다 맞춤), 닫히면 원래대로.</summary>
        private void FitToResearchScreen(bool open)
        {
            if (_banners == null)
                return;
            if (!open)
            {
                if (_researchFit)
                {
                    _researchFit = false;
                    _banners.localScale = Vector3.one;
                    _banners.anchoredPosition = Vector2.zero;
                }
                return;
            }
            _researchFit = true;
            var size = ((RectTransform)transform).rect.size;
            float row = ResearchScreen.RowBottomNow; // ⑤ 해금 줄 (펼친 목록 포함) 아래 끝, 없으면 0
            if (!_fitCached || size != _fitSize || Mathf.Abs(row - _fitRow) > 0.25f)
            {
                if (!_fitCached || !Mathf.Approximately(size.y, _fitSize.y))
                    _fitNeighbor = ResearchScreen.LeftNeighborTop(size.y);
                _fitCached = true;
                _fitSize = size;
                _fitRow = row;
                ResearchFit(size.x, row, _fitNeighbor, out _fitScale, out _fitOffset);
            }
            var s = new Vector3(_fitScale, _fitScale, 1f);
            if (_banners.localScale != s)
                _banners.localScale = s;
            if (_banners.anchoredPosition != _fitOffset)
                _banners.anchoredPosition = _fitOffset;
        }

        /// <summary>
        /// 연구 화면이 열린 동안 배너 묶음 (기준점 = 캔버스 위 가운데)의 배율 · 옮김: 두 배너가 <see cref="ResearchScreen.NoticeColumn"/> 칸의 가운데에,
        /// 경보 배너 위 끝 = 탭 머리 위 끝, 칸이 넓은 배너 (유성우 620)보다 좁으면 줄임 (최소 <see cref="MinResearchScale"/>). 순수 함수 (시험: ResearchScreenTests).
        /// </summary>
        public static void ResearchFit(float canvasWidth, out float scale, out Vector2 offset)
        {
            ResearchScreen.NoticeColumn(canvasWidth, out float left, out float right, out float top);
            scale = Mathf.Clamp((right - left) / Mathf.Max(BannerWidth, ShowerWidth), MinResearchScale, 1f);
            offset = new Vector2((left + right) * 0.5f, top - BannerTop * scale);
        }

        /// <summary>
        /// ⑤ 위와 같고, 연구 화면 왼쪽 위 줄 (해금 줄 · 펼친 목록)이 내려오면 칸 위 끝 = 그 아래 끝 - 8 (rowBottom = 캔버스 위 끝 기준 y, 0 = 줄 없음 —
        /// <see cref="ResearchScreen.NoticeColumn(float, float, out float, out float, out float)"/>), 유성우 배너 아래 끝이 왼쪽 이웃 노드 위 끝 (neighborTop, 같은 기준) - 8보다 위에 오게 더 줄임
        /// (가장 작게 <see cref="MinFitScale"/>). 줄이 없거나 접혀 있으면 위 함수와 같은 값. 순수 함수 (시험: ResearchTreeTests).
        /// </summary>
        public static void ResearchFit(float canvasWidth, float rowBottom, float neighborTop, out float scale, out Vector2 offset)
        {
            ResearchScreen.NoticeColumn(canvasWidth, rowBottom, out float left, out float right, out float top);
            float wide = Mathf.Clamp((right - left) / Mathf.Max(BannerWidth, ShowerWidth), MinResearchScale, 1f);
            float column = BannerTop - ShowerTop + BannerHeight; // 두 배너 묶음 높이 (배율 1 = 156)
            float tall = (top - (neighborTop + ResearchTreeLayout.NoticeNeighborGap)) / column;
            scale = Mathf.Clamp(Mathf.Min(wide, tall), MinFitScale, 1f);
            offset = new Vector2((left + right) * 0.5f, top - BannerTop * scale);
        }

        private void Refresh()
        {
            var upcoming = _sim.Events.Upcoming;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(_sim.Events.TimeUntilNext));
            if (upcoming == null || seconds == _shownSeconds)
                return;
            _shownSeconds = seconds;
            bool meteor = upcoming is MeteorEventData;
            string name = meteor ? "운석 접근" : "태양 폭풍 접근";
            _title.SetText($"{HudTheme.Icon("warning")} <b>{name}</b>  <color={HudText.Orange}>{seconds / 60}:{seconds % 60:00}</color>");
            string detail;
            if (meteor)
                detail = _sim.PlannedMeteorTargets.Count > 0
                    ? $"운석 {_sim.PlannedMeteorTargets.Count}개 · 맞을 모듈을 표시했습니다 (실드·포탑으로 대비)" + EvacuationNote()
                    : "실드·포탑을 점검하고 파손에 대비하세요";
            else
                detail = upcoming is SolarStormEventData storm
                    ? $"전력 생산 -{(1f - storm.PowerSupplyMultiplier) * 100f:0}% 예상 · 배터리를 채워 두세요"
                    : "";
            _detail.SetText($"<color=#E8C8C0>{detail}{OrbitWatchNote(_sim.Effects)}</color>");
        }

        /// <summary>연구 화면 ⑧ 궤도 감시: 이번 경보에 더해진 초 (" · 궤도 감시 +20초", 없으면 빈 글 — 예보가 없거나 실드 매트릭스가 멈추면 늘 빈 글). 순수 함수 (시험).</summary>
        public static string OrbitWatchNote(ResearchEffects effects)
        {
            float extra = effects != null ? effects.EarlyWarningExtra : 0f;
            return extra > 0.5f ? $" · 궤도 감시 +{extra:0}초" : string.Empty;
        }

        /// <summary>연구 화면 ⑦ 대피 훈련: 지금 대피해 있는 주민 (없으면 빈 글 — 다리를 마치지 않았으면 늘 빈 글).</summary>
        private string EvacuationNote()
        {
            int n = _sim.Evacuation != null ? _sim.Evacuation.EvacuatedNow : 0;
            return n > 0 ? $" · 대피 {n}명" : string.Empty;
        }

        // ---------------- 대상 표시 ----------------

        private void RebuildMarkersEmpty()
        {
            foreach (var m in _markers)
            {
                m.Rect.gameObject.SetActive(false);
                _pool.Push(m.Rect);
            }
            _markers.Clear();
        }

        private void RebuildMarkers()
        {
            RebuildMarkersEmpty();
            if (_sim.Session.IsGameOver)
                return;
            foreach (var module in _sim.PlannedMeteorTargets)
            {
                var rect = _pool.Count > 0 ? _pool.Pop() : CreateMarker();
                rect.gameObject.SetActive(true);
                _markers.Add(new Marker { Rect = rect, Module = module, World = Anchor(module) });
            }
            _shownSeconds = -1; // 개수 문구 갱신
        }

        private RectTransform CreateMarker()
        {
            var rt = HoloUi.Rect("MeteorTarget", transform);
            rt.sizeDelta = new Vector2(130f, 30f);
            rt.pivot = new Vector2(0.5f, 0f);
            _ui.Panel(rt.gameObject, new Color(0.22f, 0.05f, 0.02f, 0.85f), HudTheme.Negative);
            rt.GetComponent<Image>().raycastTarget = false;
            var label = _ui.Label(rt, $"{HudTheme.Icon("warning")} <color={HudText.Orange}><b>운석 예상</b></color>", 15f, TextAlignmentOptions.Center);
            HoloUi.Stretch(label.rectTransform);
            return rt;
        }

        private Vector3 Anchor(ModuleInstance module)
        {
            Vector3 sum = Vector3.zero;
            foreach (var cell in module.Cells)
                sum += GridConfig.CellToWorld(cell);
            return sum / module.Cells.Count + Vector3.up * (_markerHeight * GridConfig.CellSize);
        }
    }
}
