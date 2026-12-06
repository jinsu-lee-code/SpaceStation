using SpaceStation.Interior;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 합본 (combined 브랜치) 게임 씬 값 모드별로 (SPLIT.md 6번 "모드별로 나눔" 줄 — 게임 씬을 타이쿤판으로 받아 서사판 씬 값이 사라지므로):
    /// 튜토리얼 카드 자리 (<see cref="TutorialView.UnderResources"/>) · 합성 창 위치 (<see cref="RecipePanel.WindowOffset"/>) · 1인칭 정전의 밤 (<see cref="InteriorMoodTuning.BlackoutBelow"/>).
    /// <see cref="SimulationHost"/>가 Awake에서 모드를 정한 뒤 (실행 순서 -100), 화면들이 Start에서 카드 · 창을 만들기 전에 값을 넣는다.
    /// 값은 메뉴 SpaceStation/Combined/Setup Modes가 채움.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class CombinedModeScene : MonoBehaviour
    {
        [SerializeField] private SimulationHost _host;
        [SerializeField] private TutorialView _tutorial;
        [SerializeField] private RecipePanel _recipes;
        [SerializeField] private InteriorMode _interior;

        [Header("캠페인 (서사판 씬 값)")]
        [SerializeField] private bool _campaignDockUnderResources;
        [SerializeField] private Vector2 _campaignRecipeOffset = new Vector2(-50f, 40f);
        [SerializeField] private float _campaignBlackoutBelow = 0.4f;

        [Header("엔드리스 (타이쿤판 씬 값)")]
        [SerializeField] private bool _endlessDockUnderResources = true;
        [SerializeField] private Vector2 _endlessRecipeOffset = new Vector2(-150f, 40f);
        [SerializeField] private float _endlessBlackoutBelow;

        private void Awake()
        {
            bool campaign = _host != null && _host.IsCampaign;
            if (_tutorial != null)
                _tutorial.UnderResources = campaign ? _campaignDockUnderResources : _endlessDockUnderResources;
            if (_recipes != null)
                _recipes.WindowOffset = campaign ? _campaignRecipeOffset : _endlessRecipeOffset;
            if (_interior != null && _interior.MoodTuning != null)
                _interior.MoodTuning.BlackoutBelow = campaign ? _campaignBlackoutBelow : _endlessBlackoutBelow;
        }
    }
}
