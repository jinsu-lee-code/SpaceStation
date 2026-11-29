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
    /// 14-7c 추모관 안 (사용자 결정 2026-11-30, REDESIGN M1 '추모 공간', 서사판 전용): 추모관 방이 지어지면 문이 없는 벽 하나에 이름 벽
    /// (최근 떠난 순 <see cref="Shown"/>명 · 이름과 종족 + '그리고 n명 더')과 그 앞 바닥에 꺼지지 않는 따뜻한 등.
    /// 등은 방 분위기 (전력 부족 · 정전)가 조명을 모은 뒤에 붙여 꺼지거나 어두워지지 않음. 이름은 몇 초마다 다시 읽음 (시간이 흐르는 방문).
    /// 기본 벽 키트 방 위에 코드로 놓음 (내부 템플릿 없이) — 장 화면이 <see cref="Attach"/>로 붙임.
    /// </summary>
    public sealed class MemorialRoom : MonoBehaviour
    {
        /// <summary>이름 벽에 보이는 수 (최근 떠난 순).</summary>
        public const int Shown = 30;
        private const float RefreshSeconds = 4f;
        private const float EyeHeight = 1.6f;
        private static readonly Color Ink = new Color(0.94f, 0.9f, 0.82f);
        private static readonly Color LampColor = new Color(1f, 0.78f, 0.52f);

        private InteriorMode _interior;
        private StationController _station;
        private ModuleData _memorial;
        private readonly List<(ModuleInstance module, TextMeshPro left, TextMeshPro right, TextMeshPro foot)> _walls = new List<(ModuleInstance, TextMeshPro, TextMeshPro, TextMeshPro)>();
        private float _nextRefresh;
        private readonly StringBuilder _sb = new StringBuilder();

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
            yield return null; // 방 분위기가 이 방 조명을 모은 뒤 (등이 정전 · 전력 부족에 꺼지지 않게)
            var builder = _interior.Builder;
            var parent = builder != null ? builder.RoomParent(module) : null;
            if (parent == null || module.Cells.Count == 0)
                yield break;
            var cell = module.Cells[0];
            var floor = builder.FloorPoint(cell);
            var eye = floor + Vector3.up * EyeHeight;
            var dir = WallDirection(cell, eye, DoorDirection(cell), out var wall);
            var root = new GameObject("MemorialWall").transform;
            root.SetParent(parent, true);
            root.position = wall - dir * WallLift; // 광선은 벽 뒤 충돌판에 맞음 — 보이는 벽 판은 그보다 앞
            root.rotation = Quaternion.LookRotation(dir, Vector3.up); // 글자가 방 쪽을 봄 (TextMeshPro 앞 = -z)

            var title = Text(root, "Title", new Vector3(0f, 0.95f, 0f), new Vector2(3.4f, 0.4f), 2.6f, TextAlignmentOptions.Center);
            title.SetText("<b>떠난 이들을 기억하며</b>");
            var left = Text(root, "NamesLeft", new Vector3(-0.85f, -0.05f, 0f), new Vector2(1.6f, 1.6f), 1.3f, TextAlignmentOptions.TopLeft);
            var right = Text(root, "NamesRight", new Vector3(0.85f, -0.05f, 0f), new Vector2(1.6f, 1.6f), 1.3f, TextAlignmentOptions.TopLeft);
            var foot = Text(root, "Foot", new Vector3(0f, -0.98f, 0f), new Vector2(3.4f, 0.3f), 1.4f, TextAlignmentOptions.Center);
            _walls.RemoveAll(w => w.module == module || w.left == null);
            _walls.Add((module, left, right, foot));
            Fill(left, right, foot);

            // 꺼지지 않는 등: 이름 벽 앞 바닥 위 따뜻한 빛 (그림자 없음)
            var lamp = new GameObject("EternalLamp");
            lamp.transform.SetParent(parent, true);
            lamp.transform.position = new Vector3(wall.x, floor.y + 0.9f, wall.z) - dir * 0.7f;
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.color = LampColor;
            light.intensity = 2.2f;
            light.range = 4.5f;
        }

        /// <summary>
        /// 이름 벽 쪽: 문이 없는 수평 벽 (이웃 칸이 비어 있음) 중 벽 앞이 가장 트인 쪽 — 벽에서 <see cref="Probe"/>m 앞에서 벽 쪽으로 눈높이 광선을 쏴
        /// 가장 멀리 닿는 쪽 (벽 소품 · 장치가 서 있으면 먼저 맞아 짧음). 방 가운데 위아래 이동 장치는 이 광선에 걸리지 않음.
        /// 모두 문이면 모든 쪽 중에서. wall = 광선이 닿은 면 (안 닿으면 칸 끝 조금 앞). 시간이 멈춰 물리가 돌지 않아도 막 지은 충돌체가 맞게 먼저 맞춤.
        /// 들어오는 자리(toDoor)에서 비스듬히 보이는 옆 벽을 앞 벽보다 먼저 — 방 가운데 위아래 이동 장치가 앞 벽을 가림.
        /// </summary>
        private Vector3 WallDirection(Vector3Int cell, Vector3 eye, Vector3 toDoor, out Vector3 wall)
        {
            Physics.SyncTransforms();
            var dirs = new[] { Vector3Int.forward, Vector3Int.right, Vector3Int.back, Vector3Int.left };
            float edge = InteriorGeometry.CellSize * 0.5f;
            Vector3 best = Vector3.forward;
            wall = eye + best * (edge - 0.3f);
            float bestDistance = -1f;
            for (int pass = 0; pass < 2 && bestDistance < 0f; pass++)
                foreach (var d in dirs)
                {
                    if (pass == 0 && _station.Grid.TryGetModule(cell + d, out _))
                        continue; // 첫 번째는 문 없는 벽만
                    Vector3 v = d;
                    var origin = eye + v * (edge - Probe);
                    float distance = Physics.Raycast(origin, v, out var hit, Probe + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        ? hit.distance : Probe - 0.3f;
                    float score = distance + 0.6f * (1f - Mathf.Abs(Vector3.Dot(v, toDoor))); // 옆 벽 덤
                    if (score > bestDistance)
                    {
                        bestDistance = score;
                        best = v;
                        wall = origin + v * distance;
                    }
                }
            return best;
        }

        /// <summary>문 쪽 (수평 이웃 모듈이 있는 첫 방향, 없으면 0) — 방 가운데 이동 장치는 트인 앞을 이쪽으로 둠.</summary>
        private Vector3 DoorDirection(Vector3Int cell)
        {
            foreach (var d in new[] { Vector3Int.forward, Vector3Int.right, Vector3Int.back, Vector3Int.left })
                if (_station.Grid.TryGetModule(cell + d, out _))
                    return d;
            return Vector3.zero;
        }

        /// <summary>광선이 닿은 면에서 이름 벽을 띄우는 거리 (m) — 키트 벽 판 앞면은 충돌판보다 약 0.15 앞.</summary>
        private const float WallLift = 0.2f;

        /// <summary>벽이 트였는지 볼 때 광선을 쏘는 자리 (칸 끝에서 안쪽으로, m) — 벽 장치 앞 서는 자리 · 이름을 읽는 거리.</summary>
        private const float Probe = 1.8f;

        private static TextMeshPro Text(Transform root, string name, Vector3 local, Vector2 size, float maxSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.identity;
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
            _walls.RemoveAll(w => w.left == null);
            foreach (var w in _walls)
                Fill(w.left, w.right, w.foot);
        }

        /// <summary>최근 떠난 순으로 왼쪽 열 → 오른쪽 열 (열마다 절반), 넘치면 아래에 '그리고 n명 더'.</summary>
        private void Fill(TextMeshPro left, TextMeshPro right, TextMeshPro foot)
        {
            var sim = _station != null ? _station.Simulation : null;
            var departed = sim?.GetSystem<ExileSystem>()?.Departed;
            var ships = sim?.GetSystem<ArkShipSystem>();
            int total = departed != null ? departed.Count : 0;
            int shown = Mathf.Min(Shown, total);
            int half = (shown + 1) / 2;
            _sb.Clear();
            for (int i = 0; i < half; i++)
                Line(departed[total - 1 - i], ships);
            SetText(left, _sb.ToString());
            _sb.Clear();
            for (int i = half; i < shown; i++)
                Line(departed[total - 1 - i], ships);
            SetText(right, _sb.ToString());
            SetText(foot, total == 0 ? "아직 새겨진 이름이 없습니다" : total > shown ? $"그리고 {total - shown}명 더" : "");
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
