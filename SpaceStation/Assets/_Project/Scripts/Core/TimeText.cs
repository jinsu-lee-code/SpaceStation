using UnityEngine;

namespace SpaceStation.Core
{
    /// <summary>
    /// 남은 시간 글 — 늘 "분:초" (8번 HUD H9, 사용자 2026-11-29: "1:29" · "0:45", 초만 쓰던 "118초" 대신).
    /// 정해진 길이 ("30초 동안" · "60초마다")는 이걸 쓰지 않고 초 그대로.
    /// </summary>
    public static class TimeText
    {
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
