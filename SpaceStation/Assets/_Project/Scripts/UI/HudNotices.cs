using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 알림 카드 자리 (2026-11-30 사용자 "평소도 카드로"): 상태 표시줄 알림 (<see cref="StatusBar.MessageShown"/>)을 늘 오른쪽 자원 창 바로 아래 카드 (<see cref="NoticeCards"/>)로 —
    /// 아래 가운데 알림 줄은 쓰지 않음 (<see cref="StatusBar.CardsTakeOver"/>). 연구 화면이 열린 동안은 그 화면이 카드가 내려갈 바닥 (오른쪽 이웃 노드 위)을 정함 (<see cref="BottomOverride"/>).
    /// HUD 캔버스에서 자원 창 바로 뒤 순서 (연구 화면 · 자원 창 위, 다른 창 아래). 연구 창 (<see cref="ResearchPanel"/>)이 시작할 때 만듦.
    /// </summary>
    public sealed class HudNotices : MonoBehaviour
    {
        public static HudNotices Instance { get; private set; }

        /// <summary>연구 화면이 열린 동안 카드 바닥 (HUD 판 가운데 기준 y — 연구 화면 판과 같은 좌표). null = 평소 (화면 아래 1/4 위).</summary>
        public static float? BottomOverride { get; set; }

        /// <summary>평소 바닥: 화면 높이의 이만큼 (아래에서) 위까지만 — 건설 바 · 조작 안내와 안 겹침.</summary>
        public const float NormalBottomShare = 0.3f;

        private NoticeCards _cards;
        private RectTransform _root, _resource;
        private readonly Vector3[] _corners = new Vector3[4];

        public NoticeCards Cards => _cards;

        public static HudNotices Create(HoloUi ui, Transform fallbackParent)
        {
            if (Instance != null)
                return Instance;
            var panel = FindFirstObjectByType<ResourcePanel>(FindObjectsInactive.Include);
            var parent = panel != null && panel.transform.parent != null ? panel.transform.parent : fallbackParent;
            var root = HoloUi.Rect("HudNotices", parent);
            HoloUi.Stretch(root);
            root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true; // 부모가 레이아웃 그룹이어도 자리를 차지하지 않음
            var h = root.gameObject.AddComponent<HudNotices>();
            h._root = root;
            h._resource = panel != null ? (RectTransform)panel.transform : null;
            h._cards = NoticeCards.Create(ui, root);
            h.KeepOrder();
            return h;
        }

        private void OnEnable()
        {
            Instance = this; // 상태 표시줄은 이것이 있으면 아래 알림 줄 대신 카드 (StatusBar.CardsTakeOver)
            StatusBar.MessageShown -= Push;
            StatusBar.MessageShown += Push;
        }

        private void OnDisable()
        {
            StatusBar.MessageShown -= Push;
            if (Instance == this)
                Instance = null;
            BottomOverride = null;
        }

        private void Push(string message) => _cards?.Push(message);

        /// <summary>자원 창 바로 뒤 순서 (연구 화면은 자원 창 앞에 끼므로 카드가 그 위).</summary>
        private void KeepOrder()
        {
            if (_resource == null || _resource.parent != _root.parent)
                return;
            int want = _resource.GetSiblingIndex() + 1;
            int now = _root.GetSiblingIndex();
            if (now != want && now != want - 1)
                _root.SetSiblingIndex(now < want ? want - 1 : want);
        }

        private void LateUpdate()
        {
            if (_cards == null)
                return;
            KeepOrder();
            var r = _root.rect;
            float bottom = BottomOverride ?? (r.yMin + r.height * NormalBottomShare);
            if (_resource != null && _resource.gameObject.activeInHierarchy)
            {
                _resource.GetWorldCorners(_corners); // 0 = 왼아래, 2 = 오른위
                Vector2 a = _root.InverseTransformPoint(_corners[0]), b = _root.InverseTransformPoint(_corners[2]);
                _cards.Place(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)), bottom);
            }
            else
                _cards.Place(Rect.MinMaxRect(r.xMax - 456f, r.yMax - 16f, r.xMax - 16f, r.yMax - 16f), bottom); // 자원 창이 없으면 (1인칭 등) 오른쪽 위에서
            _cards.Tick();
        }
    }
}
