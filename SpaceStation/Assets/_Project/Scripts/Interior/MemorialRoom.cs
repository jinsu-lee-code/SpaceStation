using System.Collections;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 14-7c 추모관 안 (사용자 결정 2026-11-30, REDESIGN M1 '추모 공간', 서사판 전용): 추모관 방이 지어지면 내부 템플릿 (기억의 불 광장)의
    /// 이름 판 다섯에 최근 떠난 순 <see cref="Shown"/>명 (판마다 <see cref="PerPanel"/>명, 이름과 종족) · 머리 판에 제목과 '그리고 n명 더'를 쓰고,
    /// 불 그릇 위에 꺼지지 않는 따뜻한 빛을 켠다. 빛은 방 분위기 (전력 부족 · 정전)가 조명을 모은 뒤에 붙여 꺼지거나 어두워지지 않음.
    /// 이름은 몇 초마다 다시 읽음 (시간이 흐르는 방문). 글자 자리 = 템플릿의 <see cref="MemorialWallAnchors"/> — 장 화면이 <see cref="Attach"/>로 붙임.
    /// </summary>
    public sealed class MemorialRoom : MonoBehaviour
    {
        /// <summary>이름 벽에 보이는 수 (최근 떠난 순).</summary>
        public const int Shown = 30;
        /// <summary>이름 판 하나에 쓰는 수.</summary>
        public const int PerPanel = 6;
        private const float RefreshSeconds = 4f;
        private static readonly Color Ink = new Color(0.94f, 0.9f, 0.82f);
        private static readonly Color LampColor = new Color(1f, 0.7f, 0.42f);

        private InteriorMode _interior;
        private StationController _station;
        private ModuleData _memorial;
        private readonly List<Wall> _walls = new List<Wall>();
        private float _nextRefresh;
        private readonly StringBuilder _sb = new StringBuilder();

        private sealed class Wall
        {
            public ModuleInstance Module;
            public TextMeshPro[] Panels;
            public TextMeshPro Foot;
            public Transform Flame;   // 불꽃 밑동 축 (살랑임)
            public Light Light;
            public float Seed;
        }

        /// <summary>템플릿 불꽃 조각 이름 (memorial_interior_builder).</summary>
        private const string FlamePart = "INT_Memorial_Flame";

        /// <summary>장 화면이 시작할 때 (추모관이 없는 판이면 아무것도 안 함).</summary>
        public static void Attach(InteriorMode interior, StationController station, ModuleData memorial)
        {
            if (interior == null || station == null || memorial == null || interior.Builder == null || interior.GetComponent<MemorialRoom>() != null)
                return;
            var r = interior.gameObject.AddComponent<MemorialRoom>();
            r._interior = interior;
            r._station = station;
            r._memorial = memorial;
            interior.Builder.RoomBuilt += r.HandleRoomBuilt;
        }

        private void OnDestroy()
        {
            if (_interior != null && _interior.Builder != null)
                _interior.Builder.RoomBuilt -= HandleRoomBuilt;
        }

        private void HandleRoomBuilt(ModuleInstance module)
        {
            if (module != null && module.Data == _memorial)
                StartCoroutine(Decorate(module));
        }

        private IEnumerator Decorate(ModuleInstance module)
        {
            yield return null; // 방 분위기가 이 방 조명을 모은 뒤 (꺼지지 않는 빛이 정전 · 전력 부족에 꺼지지 않게)
            var parent = _interior.Builder != null ? _interior.Builder.RoomParent(module) : null;
            var anchors = parent != null ? parent.GetComponentInChildren<MemorialWallAnchors>(true) : null;
            if (anchors == null)
            {
                Debug.LogWarning("[MemorialRoom] 추모관 방에 이름 벽 자리 (MemorialWallAnchors)가 없음. 내부 템플릿 IT_Memorial을 확인");
                yield break;
            }
            var root = anchors.transform;
            var panels = new TextMeshPro[anchors.PanelCount];
            for (int i = 0; i < panels.Length; i++)
                panels[i] = Text(root, "Names" + (i + 1), anchors.PanelCenter(i), anchors.PanelNormal(i), anchors.PanelSize, 1.3f, TextAlignmentOptions.TopLeft);
            var title = Text(root, "Title", anchors.TitlePoint, anchors.TitleNormal, anchors.TitleSize, 1.4f, TextAlignmentOptions.Center);
            title.SetText("<b>떠난 이들을 기억하며</b>");
            var foot = Text(root, "Foot", anchors.FootPoint, anchors.TitleNormal, anchors.FootSize, 0.9f, TextAlignmentOptions.Center);
            _walls.RemoveAll(w => w.Module == module || w.Foot == null);
            var wall = new Wall { Module = module, Panels = panels, Foot = foot, Seed = Random.value * 100f };
            _walls.Add(wall);
            Fill(wall);

            // 꺼지지 않는 빛: 불 그릇 위 따뜻한 빛 (그림자 없음)
            var lamp = new GameObject("EternalFlameLight");
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = anchors.Flame;
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.color = LampColor;
            light.intensity = LampIntensity;
            light.range = 4.5f;
            wall.Light = light;
            // 불꽃 조각을 밑동 축 아래로 (조각 원점 = 템플릿 원점이라 그대로 키우면 자리가 움직임)
            var flame = root.Find(FlamePart);
            var flameRenderer = flame != null ? flame.GetComponent<Renderer>() : null;
            if (flameRenderer != null)
            {
                var b = flameRenderer.bounds;
                var pivot = new GameObject("FlamePivot").transform;
                pivot.SetParent(root, false);
                pivot.position = new Vector3(b.center.x, b.min.y, b.center.z);
                flame.SetParent(pivot, true);
                wall.Flame = pivot;
            }
        }

        private const float LampIntensity = 2.2f;

        /// <summary>불꽃 살랑임 · 빛 일렁임 (매 프레임, 크기 · 세기만).</summary>
        private void LateUpdate()
        {
            float t = Time.time;
            foreach (var w in _walls)
            {
                if (w.Flame == null)
                    continue;
                float n = Mathf.PerlinNoise(w.Seed, t * 2.2f);
                float sway = Mathf.Sin(t * 6.3f + w.Seed) * 0.035f;
                w.Flame.localScale = new Vector3(1f + sway, 0.9f + 0.2f * n, 1f - sway);
                if (w.Light != null)
                    w.Light.intensity = LampIntensity * (0.88f + 0.24f * n);
            }
        }

        /// <summary>글자 하나 (템플릿 루트 기준 자리 · 방 쪽 법선 — TextMeshPro 앞 = −z라 법선 반대를 봄).</summary>
        private static TextMeshPro Text(Transform root, string name, Vector3 local, Vector3 normal, Vector2 size, float maxSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.LookRotation(-normal, Vector3.up);
            var t = go.AddComponent<TextMeshPro>();
            if (InteriorRoomDisplay.Font != null)
                t.font = InteriorRoomDisplay.Font;
            t.rectTransform.sizeDelta = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.1f;
            t.fontSizeMax = maxSize;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.color = Ink;
            t.richText = true;
            return t;
        }

        private void Update()
        {
            if (_walls.Count == 0 || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            _walls.RemoveAll(w => w.Foot == null);
            foreach (var w in _walls)
                Fill(w);
        }

        /// <summary>최근 떠난 순으로 왼쪽 판부터 판마다 <see cref="PerPanel"/>명, 넘치면 머리 판 아래 줄에 '그리고 n명 더'.</summary>
        private void Fill(Wall wall)
        {
            var sim = _station != null ? _station.Simulation : null;
            var departed = sim?.GetSystem<ExileSystem>()?.Departed;
            var ships = sim?.GetSystem<ArkShipSystem>();
            int total = departed != null ? departed.Count : 0;
            int shown = Mathf.Min(Shown, Mathf.Min(total, wall.Panels.Length * PerPanel));
            for (int p = 0; p < wall.Panels.Length; p++)
            {
                _sb.Clear();
                for (int i = p * PerPanel; i < Mathf.Min(shown, (p + 1) * PerPanel); i++)
                    Line(departed[total - 1 - i], ships);
                SetText(wall.Panels[p], _sb.ToString());
            }
            SetText(wall.Foot, total == 0 ? "아직 새겨진 이름이 없습니다" : total > shown ? $"그리고 {total - shown}명 더" : "");
        }

        private void Line(DepartedResident r, ArkShipSystem ships)
        {
            string kind = ships != null && !string.IsNullOrEmpty(r.Kind) ? ships.Find(r.Kind)?.DisplayName : null;
            _sb.Append(r.Name);
            if (!string.IsNullOrEmpty(kind))
                _sb.Append("  <size=70%><alpha=#99>").Append(kind).Append("</size>");
            _sb.Append('\n');
        }

        private static void SetText(TextMeshPro t, string text)
        {
            if (t != null && t.text != text)
                t.SetText(text);
        }
    }
}
