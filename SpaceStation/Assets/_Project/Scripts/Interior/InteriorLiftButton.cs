using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 유리 엘리베이터 버튼 (<see cref="InteriorLift"/>): 캡슐 안 층 버튼 = 타고 그 층으로 · 층마다 문 옆 호출 버튼 = 캡슐을 이 층으로.
    /// InteriorMode가 시선이 닿은 버튼의 안내 글을 띄우고 상호작용 키(한 번)로 누름.
    /// </summary>
    public sealed class InteriorLiftButton : MonoBehaviour
    {
        [SerializeField] private InteriorLift _lift;
        [Tooltip("층 (0 = 1층)")]
        [SerializeField] private int _level;
        [Tooltip("층마다 문 옆 호출 버튼 (아니면 캡슐 안 층 버튼)")]
        [SerializeField] private bool _call;
        [Tooltip("층 이름 (비면 N층)")]
        [SerializeField] private string _levelName;

        public void Configure(InteriorLift lift, int level, bool call, string levelName = null)
        {
            _lift = lift;
            _level = level;
            _call = call;
            _levelName = levelName;
        }

        /// <summary>안내 글 (빈 글 = 지금 누를 일 없음).</summary>
        public string Prompt(FirstPersonController player)
        {
            if (_lift == null || _lift.Moving)
                return string.Empty;
            if (_call)
                return _lift.Level == _level ? "엘리베이터가 이 층에 있어요" : "엘리베이터 부르기"; // 8번 HUD H13: 이미 이 층이어도 안내 (아무 말 없었음)
            if (_lift.Level == _level)
                return _lift.Contains(player != null ? player.transform.position : Vector3.zero) ? "지금 이 층" : string.Empty;
            return player != null && _lift.Contains(player.transform.position) ? (string.IsNullOrEmpty(_levelName) ? $"{_level + 1}층으로" : $"{_levelName}으로") : string.Empty;
        }

        // ---------------- 8번 HUD H13: 버튼 판의 층 숫자 + 지금 층 불빛 ----------------
        private TMPro.TextMeshPro _label;
        private static TMPro.TMP_FontAsset _hudFont;
        private int _shownState = -1;

        private void Start()
        {
            var col = GetComponent<Collider>();
            if (_lift == null || col == null)
                return;
            var b = ShownBounds(col.bounds); // 보이는 버튼 크기 (충돌체는 누르기 쉽게 넓혀 둠 — 그걸로 재면 글자가 버튼보다 크고 앞에 떠 안내 글을 가림)
            // 버튼 앞면 = 엘리베이터 축에서 버튼 쪽 수평 방향 (칸 안 버튼은 안쪽을 봄 · 부르기 버튼은 바깥)
            var axis = _lift.transform.TransformPoint(_lift.Center);
            var outward = b.center - axis;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
            var face = _call ? outward : -outward;
            var go = new GameObject("FloorLabel");
            go.transform.SetParent(transform, true);
            float depth = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(face.x), Mathf.Abs(face.y), Mathf.Abs(face.z))));
            go.transform.position = b.center + face * (depth + 0.006f);
            go.transform.rotation = Quaternion.LookRotation(-face, Vector3.up); // 글자가 앞면 밖에서 읽힘
            _label = go.AddComponent<TMPro.TextMeshPro>();
            if (_hudFont == null)
            {
                var any = FindFirstObjectByType<TMPro.TextMeshProUGUI>(); // HUD 글꼴 (기본 TMP 글꼴엔 ● ▲ ▼가 없음)
                _hudFont = any != null ? any.font : null;
            }
            if (_hudFont != null)
                _label.font = _hudFont;
            _label.alignment = TMPro.TextAlignmentOptions.Center;
            _label.enableAutoSizing = true;
            _label.fontSizeMin = 0.2f;
            _label.fontSizeMax = 2.4f;
            _label.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.06f, Mathf.Max(b.size.x, b.size.z) * 0.7f), b.size.y * 0.7f); // 버튼 가장자리에 여백
            _label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            Refresh();
        }

        /// <summary>글자를 얹을 판 (월드): 부르기 버튼 = 바탕판 + 누르는 판 두 덩이 → 작은 쪽 (누르는 판), 한 덩이면 메시 전체, 메시가 없으면 충돌체.</summary>
        private Bounds ShownBounds(Bounds fallback)
        {
            var shown = GetComponent<Renderer>();
            if (shown == null)
                return fallback;
            var filter = GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null || mesh.subMeshCount < 2)
                return shown.bounds;
            Bounds small = default;
            float best = float.MaxValue;
            for (int k = 0; k < mesh.subMeshCount; k++)
            {
                var s = mesh.GetSubMesh(k).bounds.size;
                float area = s.x * s.y + s.y * s.z + s.x * s.z;
                if (area > 1e-8f && area < best)
                {
                    best = area;
                    small = mesh.GetSubMesh(k).bounds;
                }
            }
            if (best == float.MaxValue)
                return shown.bounds;
            var world = new Bounds(transform.TransformPoint(small.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                world.Encapsulate(transform.TransformPoint(small.center + Vector3.Scale(small.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return world;
        }

        private void Update()
        {
            if (_label != null)
                Refresh();
        }

        /// <summary>지금 층 = 짙은 남색 · 굵게 · 앞에 점 (흰 버튼 위) (밝기 · 모양으로 구분 — 색약), 움직이는 중 = 깜빡임, 나머지 = 흐린 흰색 숫자.</summary>
        private void Refresh()
        {
            bool here = !_lift.Moving && _lift.Level == _level;
            bool moving = _lift.Moving;
            int state = here ? 1 : moving ? 2 + (Mathf.Repeat(Time.time, 0.8f) < 0.4f ? 1 : 0) : 0;
            if (state == _shownState)
                return;
            _shownState = state;
            string n = _call ? "▲▼" : (_level + 1).ToString();
            _label.SetText(here ? $"<b><size=55%>●</size> {n}</b>" : n); // 점은 작게 (크면 버튼 밖으로 삐져나옴)
            _label.color = here ? new Color(0.02f, 0.3f, 0.55f, 1f) : state == 3 ? new Color(0.1f, 0.15f, 0.2f, 1f) : new Color(0.45f, 0.5f, 0.55f, 1f); // 흰 버튼 위: 지금 층 = 짙은 남색 굵게 + 점
        }

        public void Press(FirstPersonController player)
        {
            if (_lift == null)
                return;
            // 2026-11-25 버튼 딸깍 + 단계별 유리 음 (버튼 자리 3D) — 버튼 물체의 원점은 방 원점이라 (템플릿 빌더) 충돌체 가운데에서
            var hit = GetComponent<Collider>();
            _lift.PlayButton(hit != null ? hit.bounds.center : transform.position);
            if (_call)
                _lift.Call(_level);
            else
                _lift.Ride(_level, player);
        }
    }
}
