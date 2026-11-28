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
        // 다시 짬 (사용자 2026-11-29 "글자가 이리 튀고 저리 튀고 도형이 옆에 튀어나와 이상하다"):
        // 글자 크기 · 자리를 한 번 정하면 그대로 (자동 크기 X · 앞에 점 X) — 지금 층은 같은 글자를 짙게 (밝기 차이), 움직이는 중엔 목적지 글자만 깜빡임.
        // 부르기 버튼 = "호출" 글자 (▲▼ 도형은 판 밖으로 커 보였음). 글자 판은 버튼 메시의 앞면 방향 · 크기를 그대로 따름.
        private TMPro.TextMeshPro _label;
        private static TMPro.TMP_FontAsset _hudFont;
        private int _shownState = -1;

        private static readonly Color Lit = new Color(0.02f, 0.22f, 0.42f, 1f);   // 지금 층 = 짙은 남색 (밝은 판 위에서 가장 어두움)
        private static readonly Color Unlit = new Color(0.55f, 0.58f, 0.62f, 1f); // 나머지 = 옅은 회색 (판과 밝기 차이가 작음)

        private void Start()
        {
            if (_lift == null || !FacePlane(out var center, out var normal, out var up, out var size, out float half))
                return;
            var go = new GameObject("FloorLabel");
            go.transform.SetParent(transform, true);
            go.transform.position = center + normal * (half + 0.002f);
            go.transform.rotation = Quaternion.LookRotation(-normal, up); // 글자가 앞면 밖에서 읽힘
            _label = go.AddComponent<TMPro.TextMeshPro>();
            if (_hudFont == null)
            {
                var any = FindFirstObjectByType<TMPro.TextMeshProUGUI>(); // HUD 글꼴 (한글 "호출")
                _hudFont = any != null ? any.font : null;
            }
            if (_hudFont != null)
                _label.font = _hudFont;
            _label.alignment = TMPro.TextAlignmentOptions.Center;
            _label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            _label.fontStyle = TMPro.FontStyles.Bold;
            _label.rectTransform.sizeDelta = new Vector2(size.x * 0.72f, size.y * (_call ? 0.42f : 0.6f));
            // 크기는 한 번만 잼: 가장 넓은 글 ("8" · "호출")로 칸에 맞춘 뒤 고정 — 글이 바뀌어도 크기 · 자리가 그대로
            _label.enableAutoSizing = true;
            _label.fontSizeMin = 0.05f;
            _label.fontSizeMax = 3f;
            _label.SetText(_call ? "호출" : "8");
            _label.ForceMeshUpdate();
            float fixedSize = _label.fontSize;
            _label.enableAutoSizing = false;
            _label.fontSize = fixedSize;
            _label.SetText(_call ? "호출" : (_level + 1).ToString());
            Refresh();
        }

        /// <summary>
        /// 글자를 얹을 앞면 (월드): 버튼 메시의 가장 얇은 축 = 앞면 방향 (칸 안 버튼은 엘리베이터 축 쪽 · 부르기 버튼은 바깥),
        /// 부르기 버튼 = 바탕판 + 누르는 판 두 덩이 → 작은 쪽 (누르는 판). size = 앞면의 (가로, 세로), half = 두께 절반.
        /// </summary>
        private bool FacePlane(out Vector3 center, out Vector3 normal, out Vector3 up, out Vector2 size, out float half)
        {
            center = normal = up = Vector3.zero;
            size = Vector2.zero;
            half = 0f;
            var filter = GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null)
                return false;
            var local = mesh.bounds;
            if (mesh.subMeshCount > 1)
            {
                float best = float.MaxValue;
                for (int k = 0; k < mesh.subMeshCount; k++)
                {
                    var b = mesh.GetSubMesh(k).bounds;
                    var s = b.size;
                    float area = s.x * s.y + s.y * s.z + s.x * s.z;
                    if (area > 1e-8f && area < best)
                    {
                        best = area;
                        local = b;
                    }
                }
            }
            // 축마다 월드 길이 (반)
            var axes = new[] { Vector3.right, Vector3.forward, Vector3.up };
            var dirs = new Vector3[3];
            var halves = new float[3];
            for (int i = 0; i < 3; i++)
            {
                var v = transform.TransformVector(Vector3.Scale(axes[i], local.extents));
                halves[i] = v.magnitude;
                dirs[i] = halves[i] > 1e-6f ? v / halves[i] : transform.TransformDirection(axes[i]);
            }
            int thin = 0;
            for (int i = 1; i < 3; i++)
                if (halves[i] < halves[thin])
                    thin = i;
            center = transform.TransformPoint(local.center);
            normal = dirs[thin];
            var axis = _lift.transform.TransformPoint(_lift.Center);
            var toAxis = axis - center;
            toAxis.y = 0f;
            bool facesAxis = Vector3.Dot(normal, toAxis) > 0f;
            if (facesAxis == _call) // 칸 안 버튼은 축 쪽 · 부르기 버튼은 바깥을 봄
                normal = -normal;
            // 세로 = 남은 두 축 가운데 위쪽에 가까운 것
            int a = (thin + 1) % 3, b2 = (thin + 2) % 3;
            int vert = Mathf.Abs(Vector3.Dot(dirs[a], Vector3.up)) >= Mathf.Abs(Vector3.Dot(dirs[b2], Vector3.up)) ? a : b2;
            int horiz = vert == a ? b2 : a;
            up = Vector3.Dot(dirs[vert], Vector3.up) >= 0f ? dirs[vert] : -dirs[vert];
            size = new Vector2(halves[horiz] * 2f, halves[vert] * 2f);
            half = halves[thin];
            return size.x > 1e-4f && size.y > 1e-4f;
        }

        private void Update()
        {
            if (_label != null)
                Refresh();
        }

        /// <summary>지금 층 = 짙은 남색 (밝기 차이 — 색약), 움직이는 중 = 목적지 글자만 짙게 ↔ 옅게 깜빡임, 나머지 = 옅은 회색. 글 · 크기는 그대로.</summary>
        private void Refresh()
        {
            int target = _lift.Target;
            bool here = target < 0 && _lift.Level == _level;
            bool goingHere = target >= 0 && target == _level;
            int state = here ? 1 : goingHere ? (Mathf.Repeat(Time.time, 0.8f) < 0.4f ? 2 : 3) : 0;
            if (state == _shownState)
                return;
            _shownState = state;
            _label.color = state == 1 || state == 2 ? Lit : Unlit;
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
