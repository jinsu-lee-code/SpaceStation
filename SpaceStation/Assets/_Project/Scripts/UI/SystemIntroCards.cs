using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 새 시스템 처음 안내 카드 (사용자 2026-11-29 — 11-26 뒤 몰린 새 시스템에 안내가 없었음): 처음 나올 때 작은 카드 한 장
    /// (아이콘 + 이름 + 한 줄 + 키 모양), <b>눌러서 닫기만</b> (저절로 사라지지 않음). 시스템마다 한 번 (PlayerPrefs "intro.sys.&lt;id&gt;", 닫을 때 적음),
    /// 여럿이면 하나씩 차례로. 내부(1인칭)에 있는 동안은 마우스가 잠겨 누를 수 없으니 밖으로 나올 때까지 기다림.
    /// </summary>
    public sealed class SystemIntroCards : MonoBehaviour
    {
        private const float Width = 680f;
        private const string PrefPrefix = "intro.sys.";

        private struct Card
        {
            public string Id, Icon, Title, Line, Keys;
        }

        private static SystemIntroCards _instance;
        private readonly Queue<Card> _queue = new Queue<Card>();
        private readonly HashSet<string> _queued = new HashSet<string>();
        private RectTransform _box;
        private TMP_Text _text;
        private bool _showing;
        private Card _shown;
        private float _nextAt;
        private SpaceStation.Interior.InteriorMode _interior;
        private SpaceStation.Core.SimulationClock _clock;
        private float _interiorLookup;
        // 2026-12-01: 모듈 정보 창 (고른 모듈 옆을 따라다님)과 겹치면 비켜 섬 (IntroCardPlacement)
        private static readonly Vector2 Preferred = new Vector2(0.5f, 0.64f);
        private Canvas _canvas;
        private SelectionActionsPanel _panel;
        private CanvasGroup _panelGroup;
        private float _panelLookup;
        private Vector2 _center;
        private Vector2 _placedScreen;
        private readonly Vector3[] _corners = new Vector3[4];

        public static bool Seen(string id) => PlayerPrefs.GetInt(PrefPrefix + id, 0) == 1;

        /// <summary>그 시스템을 처음 만났을 때 부름 — 이미 본 것 · 줄에 있는 것은 무시.</summary>
        public static void Offer(string id, string icon, string title, string line, string keys = null)
        {
            if (string.IsNullOrEmpty(id) || Seen(id))
                return;
            if (_instance == null)
                _instance = new GameObject("SystemIntroCards", typeof(RectTransform)).AddComponent<SystemIntroCards>();
            if (_instance._queued.Add(id))
                _instance._queue.Enqueue(new Card { Id = id, Icon = icon, Title = title, Line = line, Keys = keys });
        }

        private void Awake()
        {
            var canvas = _canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 260;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            _box = new GameObject("Card", typeof(RectTransform)).GetComponent<RectTransform>();
            _box.SetParent(transform, false);
            _box.anchorMin = _box.anchorMax = Vector2.zero; // 자리는 Place가 화면 픽셀로 (기본 = 가운데 위 Preferred)
            _box.pivot = new Vector2(0.5f, 0.5f);
            var back = _box.gameObject.AddComponent<Image>();
            back.color = HudTheme.PanelFill;
            var arts = Resources.FindObjectsOfTypeAll<HoloArt>();
            if (arts.Length > 0)
                new HoloUi(arts[0], tech: true) { PanelLine = false }.TechPanel(_box.gameObject, HudTheme.PanelFill, HudTheme.AccentDim, null, 0.3f);
            back.raycastTarget = true;
            var button = _box.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Close);

            var hudText = FindFirstObjectByType<TextMeshProUGUI>(); // HUD 글꼴 (만들기 전에 찾음)
            _text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _text.transform.SetParent(_box, false);
            if (hudText != null)
                _text.font = hudText.font;
            _text.fontSize = 24f;
            _text.enableAutoSizing = false;
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.Normal;
            _text.color = HoloUi.TextColor;
            _text.raycastTarget = false;
            var rt = _text.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            _box.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            bool blocked = Blocked();
            if (_showing)
            {
                if (_box.gameObject.activeSelf == blocked)
                    _box.gameObject.SetActive(!blocked); // 내부에 들어가면 잠깐 숨기고, 나오면 다시 (닫힌 것은 아님)
                if (!blocked)
                    KeepClear(false);
                return;
            }
            if (blocked || _queue.Count == 0 || Time.unscaledTime < _nextAt)
                return;
            _shown = _queue.Dequeue();
            Show(_shown);
        }

        private bool Blocked()
        {
            if ((_interior == null || _clock == null) && Time.unscaledTime >= _interiorLookup)
            {
                _interiorLookup = Time.unscaledTime + 2f;
                if (_interior == null)
                    _interior = FindFirstObjectByType<SpaceStation.Interior.InteriorMode>();
                if (_clock == null)
                    _clock = FindFirstObjectByType<SpaceStation.Core.SimulationClock>();
            }
            // 연구 화면 ② 같은 화면 전체 창이 열린 동안도 기다림 (떠 있던 카드는 잠깐 숨김, 닫으면 다시)
            // 시간을 잠근 창 (일시정지 메뉴 · 게임 결과 · 서사판 장 결과 · 연출)이 떠 있는 동안도 — 그 창 위에 카드가 겹쳤음 (서사판 7장 플레이 확인 2026-11-30)
            return HudWindows.FullScreen || (_interior != null && _interior.IsInside) || (_clock != null && _clock.InputLocked);
        }

        private void Show(Card card)
        {
            string text = $"{HudTheme.Icon(card.Icon)} <b>{card.Title}</b>\n<size=82%>{card.Line}</size>";
            if (!string.IsNullOrEmpty(card.Keys))
                text += $"\n<size=80%>{card.Keys}</size>";
            text += $"\n<size=66%><color={HudText.Muted}>눌러서 닫기</color></size>";
            _text.SetText(text);
            var size = _text.GetPreferredValues(text, Width - 56f, 0f);
            _text.rectTransform.sizeDelta = new Vector2(Width - 56f, size.y + 8f);
            _box.sizeDelta = new Vector2(Width, size.y + 64f); // 위아래 여백 (틀 테두리에 글이 걸리지 않게)
            KeepClear(true);
            _box.gameObject.SetActive(true);
            _showing = true;
        }

        /// <summary>
        /// 카드 자리: 처음 (또는 화면 크기가 바뀜) = 기본 자리에서 모듈 정보 창을 피해 고름, 그 뒤 = 지금 자리가 창과 겹칠 때만 다시 고름
        /// (창이 카메라를 따라 움직여도 카드가 매번 튀지 않게).
        /// </summary>
        private void KeepClear(bool fresh)
        {
            var screen = new Vector2(Screen.width, Screen.height);
            float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            var card = _box.sizeDelta * scale;
            var avoid = PanelRect();
            if (!fresh && screen == _placedScreen && !IntroCardPlacement.Overlaps(_center, card, avoid))
                return;
            _center = IntroCardPlacement.Place(screen, card, Preferred, avoid);
            _placedScreen = screen;
            _box.anchoredPosition = _center / scale;
        }

        /// <summary>보이는 모듈 정보 창의 화면 사각형 (없거나 숨음 = 빈 사각형). HUD = 화면 덮개 캔버스라 월드 모서리 = 화면 픽셀.</summary>
        private Rect PanelRect()
        {
            if (_panel == null && Time.unscaledTime >= _panelLookup)
            {
                _panelLookup = Time.unscaledTime + 2f;
                _panel = FindFirstObjectByType<SelectionActionsPanel>();
                _panelGroup = _panel != null ? _panel.GetComponent<CanvasGroup>() : null;
            }
            if (_panel == null || !_panel.isActiveAndEnabled || (_panelGroup != null && _panelGroup.alpha < 0.05f))
                return default;
            ((RectTransform)_panel.transform).GetWorldCorners(_corners);
            return Rect.MinMaxRect(_corners[0].x, _corners[0].y, _corners[2].x, _corners[2].y);
        }

        private void Close()
        {
            if (!_showing)
                return;
            PlayerPrefs.SetInt(PrefPrefix + _shown.Id, 1);
            PlayerPrefs.Save();
            _showing = false;
            _box.gameObject.SetActive(false);
            _nextAt = Time.unscaledTime + 0.4f;
        }
    }
}
