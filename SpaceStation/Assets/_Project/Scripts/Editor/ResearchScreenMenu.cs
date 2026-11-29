using SpaceStation.UI;
using UnityEditor;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 연구 화면 ② 숨은 스위치 (PlayerPrefs research.newScreen): 메뉴 SpaceStation/Research/New Research Screen 을 누를 때마다 켜고 끔 (체크 = 켜짐).
    /// 켜면 T · [관리] 연구 칸 · K가 옛 창 대신 화면 전체 연구 화면을 엶. 플레이 중에 바꿔도 다음 키부터 따름. ③에서 새 화면이 기본이 되면 지움.
    /// </summary>
    public static class ResearchScreenMenu
    {
        private const string Path = "SpaceStation/Research/New Research Screen";

        [MenuItem(Path)]
        private static void Toggle()
        {
            ResearchPanel.UseNewScreen = !ResearchPanel.UseNewScreen;
            UnityEngine.Debug.Log($"[ResearchScreen] 새 연구 화면 {(ResearchPanel.UseNewScreen ? "켬" : "끔")} (PlayerPrefs research.newScreen)");
        }

        [MenuItem(Path, true)]
        private static bool Validate()
        {
            Menu.SetChecked(Path, ResearchPanel.UseNewScreen);
            return true;
        }
    }
}
