using SpaceStation.Building;
using SpaceStation.Data;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 4a R3 (2026-12-07, 사용자 고른 "R3 둘 다"): 건설 바의 모듈 칸 하나 (다른 분류를 보고 있으면 그 탭)에 깜빡이는 테두리 — 그 모듈을 지을 때까지 · 정한 시간까지.
    /// 연구소가 없어 연구를 못 쓴 판 (4번 검증 세 판 모두)에서 [연구소 짓기] · 첫 연구 포인트 때 연구소 칸을 가리킴. 튜토리얼 강조 테두리와 같은 모양 · 색 (깜빡임 — 색만 X).
    /// 씬 연결 없이 처음 부를 때 건설 바의 캔버스에 스스로 만듦.
    /// </summary>
    public sealed class BuildAttention : MonoBehaviour
    {
        private static BuildAttention _instance;

        private BuildMenu _menu;
        private BuildController _build;
        private StationController _station;
        private RectTransform _frame;
        private Image[] _edges;
        private ModuleData _target;
        private float _until;
        private readonly Vector3[] _corners = new Vector3[4];

        private const float Pad = 6f, Thickness = 3f;

        /// <summary>건설할 수 있는 모듈 가운데 연구 슬롯을 주는 첫 모듈 (연구소, 없으면 null).</summary>
        public static ModuleData FindLab(BuildController build)
        {
            if (build == null)
                return null;
            foreach (var m in build.BuildableModules)
                if (m != null && m.ResearchSlots > 0)
                    return m;
            return null;
        }

        /// <summary>그 모듈 칸을 seconds 동안 (지으면 바로 끝) 가리킴.</summary>
        public static void Point(ModuleData data, float seconds)
        {
            var a = Ensure();
            if (a == null || data == null)
                return;
            a._target = data;
            a._until = Time.unscaledTime + seconds;
        }

        private static BuildAttention Ensure()
        {
            if (_instance != null)
                return _instance;
            var menu = FindFirstObjectByType<BuildMenu>(FindObjectsInactive.Include);
            if (menu == null)
                return null;
            var canvas = menu.GetComponentInParent<Canvas>();
            if (canvas == null)
                return null;
            var root = new GameObject("BuildAttention", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.SetParent(canvas.rootCanvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var a = root.AddComponent<BuildAttention>();
            a._menu = menu;
            a._build = FindFirstObjectByType<BuildController>();
            a._station = FindFirstObjectByType<StationController>();
            a._frame = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
            a._frame.SetParent(rt, false);
            a._frame.anchorMin = a._frame.anchorMax = a._frame.pivot = new Vector2(0.5f, 0.5f);
            a._edges = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var e = new GameObject("Edge" + i, typeof(RectTransform)).AddComponent<Image>();
                e.transform.SetParent(a._frame, false);
                e.raycastTarget = false;
                var ert = e.rectTransform;
                // 0 위 · 1 아래 · 2 왼쪽 · 3 오른쪽
                ert.anchorMin = i == 0 ? new Vector2(0f, 1f) : i == 1 ? Vector2.zero : i == 2 ? Vector2.zero : new Vector2(1f, 0f);
                ert.anchorMax = i == 0 ? Vector2.one : i == 1 ? new Vector2(1f, 0f) : i == 2 ? new Vector2(0f, 1f) : Vector2.one;
                ert.pivot = i == 0 ? new Vector2(0.5f, 1f) : i == 1 ? new Vector2(0.5f, 0f) : i == 2 ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
                ert.sizeDelta = i < 2 ? new Vector2(0f, Thickness) : new Vector2(Thickness, 0f);
                ert.anchoredPosition = Vector2.zero;
                a._edges[i] = e;
            }
            a._frame.gameObject.SetActive(false);
            _instance = a;
            return a;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void LateUpdate()
        {
            var target = Target();
            bool on = target != null && target.gameObject.activeInHierarchy;
            if (_frame.gameObject.activeSelf != on)
                _frame.gameObject.SetActive(on);
            if (!on)
                return;
            target.GetWorldCorners(_corners);
            var parent = (RectTransform)_frame.parent;
            Vector2 min = parent.InverseTransformPoint(_corners[0]);
            Vector2 max = parent.InverseTransformPoint(_corners[2]);
            _frame.localPosition = (min + max) * 0.5f;
            _frame.sizeDelta = new Vector2(max.x - min.x + Pad * 2f, max.y - min.y + Pad * 2f);
            transform.SetAsLastSibling();
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.5f)); // 튜토리얼 강조와 같은 깜빡임
            var c = HudTheme.ButtonWarning;
            c.a = pulse;
            foreach (var e in _edges)
                e.color = c;
        }

        /// <summary>가리킬 칸: 그 분류를 보고 있으면 모듈 칸, 아니면 분류 탭. 다 지었거나 시간이 지나면 끝.</summary>
        private RectTransform Target()
        {
            if (_target == null || _menu == null)
                return null;
            if (Time.unscaledTime > _until || Built(_target))
            {
                _target = null;
                return null;
            }
            if (_build != null && _build.Selected == _target)
                return null; // 이미 골라 놓는 중
            return _build != null && _build.Category != _target.Category ? _menu.FindTab(_target.Category) : _menu.FindButton(_target);
        }

        private bool Built(ModuleData data)
        {
            var sim = _station != null ? _station.Simulation : null;
            if (sim == null)
                return false;
            foreach (var m in sim.Grid.Modules)
                if (m.Data == data)
                    return true;
            return false;
        }
    }
}
