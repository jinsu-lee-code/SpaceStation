using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Building
{
    /// <summary>
    /// 12-3c (사용자 결정 2026-10-14): 표기 라벨(열 · 파손)을 누르면 그 모듈로 카메라를 옮기고 선택.
    /// 보는 각도는 그대로, 너무 멀면 가까이. 같은 클릭이 모듈 선택 · 배치로 가지 않게 소비한다.
    /// </summary>
    public static class ModuleFocus
    {
        private const float MaxDistance = 10f;
        private static OrbitCameraController _orbit;
        private static ModuleSelectionController _selection;

        public static void Focus(ModuleInstance module)
        {
            if (module == null)
                return;
            if (_orbit == null)
                _orbit = Object.FindFirstObjectByType<OrbitCameraController>();
            if (_selection == null)
                _selection = Object.FindFirstObjectByType<ModuleSelectionController>();
            if (_orbit != null && _orbit.isActiveAndEnabled) // 1인칭 내부 (정거장 카메라 꺼짐 · 카메라가 눈에 붙음)에서는 옮기지 않고 고르기만 — 2026-12-01 패드 바로가기로 연 외부 접촉 창 [해당 모듈 보기]
            {
                var rig = _orbit.Rig;
                Vector3 sum = Vector3.zero;
                foreach (var c in module.Cells)
                    sum += GridConfig.CellToWorld(c);
                var center = sum / module.Cells.Count;
                if (!OnScreen(center)) // 2026-12-06 4번 검증 (판 0 · 1 · 3): 화면에 보이는 모듈까지 카메라가 휙 옮겨 가 어디가 어딘지 헷갈림 → 화면 밖일 때만 옮김
                    _orbit.Restore(center, rig.Yaw, rig.Pitch, Mathf.Min(rig.Distance, MaxDistance));
            }
            if (_selection != null)
                _selection.Select(module);
            InputGate.ConsumeClick();
        }

        /// <summary>화면 가장자리 띠(<see cref="EdgeMargin"/>)를 뺀 안쪽에 보이는지 (카메라 뒤면 아님).</summary>
        private static bool OnScreen(Vector3 world)
        {
            var cam = Camera.main;
            if (cam == null)
                return false;
            var v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x > EdgeMargin && v.x < 1f - EdgeMargin && v.y > EdgeMargin && v.y < 1f - EdgeMargin;
        }

        /// <summary>뷰포트 가장자리 띠 — HUD(자원 창 · 건설 바)에 가린 자리는 화면 밖으로 침.</summary>
        private const float EdgeMargin = 0.12f;
    }
}
