using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 8번 HUD H10 (사용자 2026-11-29): 체험 · 미니게임 안내 화면 (캔버스)에 붙는 표시 — 하나라도 켜져 있으면 "체험 중".
    /// 내부 모드가 그동안 자원 창 · 작은 X-레이 지도 · 걷기 안내를 숨김 (경고 카드는 남음).
    /// </summary>
    public sealed class InteriorExperienceOverlay : MonoBehaviour
    {
        /// <summary>지금 켜진 체험 안내 화면 수.</summary>
        public static int Active { get; private set; }

        private void OnEnable() => Active++;

        private void OnDisable() => Active = Mathf.Max(0, Active - 1);
    }
}
