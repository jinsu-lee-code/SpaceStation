using System;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ③ (docs/DESIGN_research_screen.md 1-10): 옛 연구 창 (<see cref="ResearchView"/>)의 시작 · 취소 · 까닭 글 · 연구 포인트 할인 토글을 꺼낸 정적 도우미.
    /// 옛 창과 새 화면 (<see cref="ResearchScreen"/>)이 같이 써서 비용 · 결과 · 글이 늘 같음 (시험: ResearchTreeTests).
    /// - 시작 = <see cref="StationSimulation.TryStartResearch"/> (할인은 포인트가 있을 때만) + 소리 (성공 = 고르기, 실패 = 오류)
    /// - 취소 = <see cref="StationSimulation.CancelResearch"/> + 닫는 소리 (진행률 · 시작 비용은 돌려받지 않음)
    /// - ④ 레시피 해금 연구 시작 · 취소 · 까닭 · 잠김 글 = 합성 창 (<see cref="RecipePanel"/>)과 같이 씀
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public static class ResearchActions
    {
        /// <summary>시작 버튼 옆 작은 줄 (옛 창 그대로).</summary>
        public const string NoRefundLine = "시작 비용은 취소해도 돌려받지 않습니다";

        /// <summary>할인을 실제로 쓰는지: 켜 두었고 연구 포인트가 하나 이상 있을 때만 (11-17 ②).</summary>
        public static bool PointUsable(StationSimulation sim, bool wanted) => wanted && sim != null && sim.Supply.ResearchPoints > 0;

        /// <summary>그 분야 다음 레벨을 시작 (옛 창 "연구 시작"과 같음).</summary>
        /// <param name="wantPoint">연구 포인트 할인을 켜 두었는지 (포인트가 없으면 할인 없이)</param>
        public static ResearchStartResult Start(StationSimulation sim, ResearchCategoryData category, bool wantPoint)
        {
            if (sim == null || category == null)
                return ResearchStartResult.Unknown;
            var result = sim.TryStartResearch(category, PointUsable(sim, wantPoint));
            AudioService.TryPlay(l => result == ResearchStartResult.Ok ? l.BuildSelect : l.UiError);
            return result;
        }

        /// <summary>진행 중인 연구 취소 (옛 창 "취소"와 같음). 반환 = 취소했는지.</summary>
        public static bool Cancel(StationSimulation sim, ResearchCategoryData category)
        {
            if (sim == null || category == null || !sim.CancelResearch(category))
                return false;
            AudioService.TryPlay(l => l.UiClose);
            return true;
        }

        /// <summary>할인 단추 글: "연구 포인트 켜짐 / 꺼짐" + "보유 N · -20%".</summary>
        public static string PointButtonText(StationSimulation sim, bool wanted)
            => $"연구 포인트 {OnOff(PointUsable(sim, wanted))}\n<size=80%><color={HudText.Muted}>보유 {sim.Supply.ResearchPoints} · -{sim.Balance.ResearchPointDiscount * 100f:0}%</color></size>";

        /// <summary>비용 줄 뒤에 붙는 할인 표시 (쓰지 않으면 빈 글).</summary>
        public static string DiscountNote(StationSimulation sim, bool wanted)
            => PointUsable(sim, wanted) ? $"  <color={HudText.Yellow}>(연구 포인트 -{sim.Balance.ResearchPointDiscount * 100f:0}%)</color>" : "";

        public static string OnOff(bool on) => on ? $"<color={HudTheme.GreenHex}>켜짐</color>" : $"<color={HudText.Muted}>꺼짐</color>";

        /// <summary>연구를 시작할 수 없는 사유 (없으면 null) — 옛 창 글 그대로.</summary>
        public static string Reason(StationSimulation sim, ResearchStartResult result, ResearchCategoryData category, int nextLevel)
        {
            var research = sim.Research;
            switch (result)
            {
                case ResearchStartResult.GradeTooLow:
                    int grade = Mathf.Min(research.RequiredGrade(category, nextLevel), sim.Progression.GradeCount - 1);
                    return $"{sim.Progression.GetGrade(grade).DisplayName} 등급 필요";
                case ResearchStartResult.PopulationTooLow:
                    return $"인구 {research.RequiredPopulation(nextLevel)}명 필요 (현재 {sim.Resources.Population})";
                case ResearchStartResult.NoFreeLab:
                    return sim.Research.LabSlots == 0 ? "연구소 필요" : "빈 연구소 없음";
                case ResearchStartResult.InsufficientResources:
                    return "자원 부족";
                case ResearchStartResult.Gated: // M-19 판 고리 (서사판: 기록 조각 등)
                    return research.Gate?.BlockReason(category, nextLevel);
                default:
                    return null;
            }
        }

        // ---------------- 레시피 해금 연구 (연구 화면 ④ — 합성 창 RecipePanel과 같이 씀) ----------------

        /// <summary>레시피 해금 연구 시작 (합성 창 "해금 연구 시작"과 같음: 비용 · 연구 포인트 · 슬롯 판정 = <see cref="ResearchExpansionSystem.TryStart(RecipeData)"/>, 소리 포함).</summary>
        public static ExpansionStartResult StartRecipe(StationSimulation sim, RecipeData recipe)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null || recipe == null)
                return ExpansionStartResult.Unknown;
            var result = ex.TryStart(recipe);
            AudioService.TryPlay(l => result == ExpansionStartResult.Ok ? l.BuildSelect : l.UiError);
            return result;
        }

        /// <summary>진행 중인 레시피 해금 연구 취소 (합성 창 "연구 취소"와 같음 — 비용 · 포인트 환급 없음). 반환 = 취소했는지.</summary>
        public static bool CancelRecipe(StationSimulation sim, RecipeData recipe)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null || recipe == null || !ex.Cancel(recipe))
                return false;
            AudioService.TryPlay(l => l.UiClose);
            return true;
        }

        /// <summary>레시피 해금 연구를 시작할 수 없는 사유 (없으면 null) — 합성 창 글 그대로.</summary>
        public static string RecipeReason(ExpansionStartResult result, RecipeResearchCost cost, int points)
        {
            switch (result)
            {
                case ExpansionStartResult.NoFreeSlot: return "레시피 연구 슬롯 없음 (연구 단지 등 연구소 계통 진화 모듈이 슬롯을 줌)";
                case ExpansionStartResult.NoResearchPoints: return $"연구 포인트 {(cost != null ? cost.ResearchPoints : 0)} 필요 (보유 {points} · 보급 특별 상자에서 얻음)";
                case ExpansionStartResult.InsufficientResources: return "자원 부족";
                default: return null;
            }
        }

        /// <summary>
        /// 합성이 잠긴 레시피 안내 (합성 창 글 그대로): 규칙을 정하는 쪽 (해금 선택 · 장 틀)이 있으면 "'합성 N단계' 시스템이 열리면", 없으면 "도시급 등급부터".
        /// </summary>
        public static string RecipeLockText(StationSimulation sim, RecipeData recipe)
        {
            if (sim == null || recipe == null)
                return "";
            if (sim.Rules != null)
                return $"'{StationRules.DisplayName(StationRules.ForSynthesisStage(recipe.Stage))}' 시스템이 열리면";
            string grade = recipe.UnlockGrade < sim.Progression.GradeCount ? sim.Progression.GetGrade(recipe.UnlockGrade).DisplayName : "?";
            return $"{grade} 등급부터";
        }

        // ---------------- 통합 연구 (다리, 연구 화면 ⑥) ----------------

        /// <summary>다리 다음 단계 시작 (<see cref="ResearchExpansionSystem.TryStart(BridgeResearchData)"/> — 시작 비용 1회 · 환급 없음 · 연구 포인트 없음, 소리 포함).</summary>
        public static ExpansionStartResult StartBridge(StationSimulation sim, BridgeResearchData bridge)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null || bridge == null)
                return ExpansionStartResult.Unknown;
            var result = ex.TryStart(bridge);
            AudioService.TryPlay(l => result == ExpansionStartResult.Ok ? l.BuildSelect : l.UiError);
            return result;
        }

        /// <summary>진행 중인 다리 단계 취소 (진행률 · 시작 비용 잃음, 마친 단계는 그대로). 반환 = 취소했는지.</summary>
        public static bool CancelBridge(StationSimulation sim, BridgeResearchData bridge)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null || bridge == null || !ex.Cancel(bridge))
                return false;
            AudioService.TryPlay(l => l.UiClose);
            return true;
        }

        private static readonly string[] NeedLevelText = new string[10], PreviousTierText = new string[4];

        /// <summary>작은 수 글을 한 번 만들고 다시 씀 (0.25초마다 다리 넷 · 단계 둘을 다시 채울 때 할당 없게).</summary>
        private static string Cached(string[] cache, int n, Func<int, string> make)
        {
            if (n < 0 || n >= cache.Length)
                return make(n);
            return cache[n] ??= make(n);
        }

        /// <summary>다리 단계를 시작할 수 없는 사유 (없으면 null).</summary>
        public static string BridgeReason(StationSimulation sim, ExpansionStartResult result, BridgeResearchData bridge, int tier)
        {
            switch (result)
            {
                case ExpansionStartResult.LevelTooLow:
                    var def = bridge != null ? bridge.GetTier(tier) : null;
                    return Cached(NeedLevelText, def != null ? def.RequiredLevel : 0, n => $"두 분야 모두 Lv.{n} 필요");
                case ExpansionStartResult.PreviousTierMissing:
                    return Cached(PreviousTierText, Mathf.Max(1, tier - 1), n => $"{n}차 먼저");
                case ExpansionStartResult.NoFreeSlot:
                    return sim != null && sim.Research.LabSlots == 0 ? "연구소 필요" : "빈 연구소 없음";
                case ExpansionStartResult.InsufficientResources:
                    return "자원 부족";
                case ExpansionStartResult.Unknown:
                    return "이 판에 없는 분야";
                default:
                    return null;
            }
        }

        // ---------------- 연계 연구 (연구 화면 ⑧ — 옛 창 ResearchView와 새 화면 연계 가지가 같이 씀) ----------------

        /// <summary>연계 연구 시작 (<see cref="ResearchExpansionSystem.TryStart(LinkedResearchData)"/> — 시작 비용 1회 · 환급 없음, 해 봄형이 해 봐서 켜지면 돌려받음, 소리 포함).</summary>
        public static ExpansionStartResult StartLinked(StationSimulation sim, LinkedResearchData linked)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null || linked == null)
                return ExpansionStartResult.Unknown;
            var result = ex.TryStart(linked);
            AudioService.TryPlay(l => result == ExpansionStartResult.Ok ? l.BuildSelect : l.UiError);
            return result;
        }

        /// <summary>진행 중인 연계 연구 취소 (진행률 · 시작 비용 잃음). 반환 = 취소했는지.</summary>
        public static bool CancelLinked(StationSimulation sim, LinkedResearchData linked)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null || linked == null || !ex.Cancel(linked))
                return false;
            AudioService.TryPlay(l => l.UiClose);
            return true;
        }

        private static readonly string[] LinkedLevelText = new string[10];

        /// <summary>연계 연구를 시작할 수 없는 사유 (없으면 null).</summary>
        public static string LinkedReason(StationSimulation sim, ExpansionStartResult result, LinkedResearchData linked)
        {
            switch (result)
            {
                case ExpansionStartResult.ModuleMissing:
                    return $"{ModuleName(linked)} 가동 중일 때 연구 가능";
                case ExpansionStartResult.LevelTooLow:
                    int row = sim?.ResearchExpansion != null ? sim.ResearchExpansion.RowOf(linked) : 1;
                    var field = linked != null && sim != null ? sim.Research.Find(linked.Category) : null;
                    if (field != null && field.MaxLevel <= 1 && row <= 1) // ⑨ 자동화 줄: 줄 = 한 단계짜리 정비 자동화
                        return $"{field.DisplayName} 연구 뒤에 시작 가능";
                    return Cached(LinkedLevelText, row, n => $"이 분야 Lv.{n} 필요");
                case ExpansionStartResult.PreviousTierMissing: // ⑩-8 선행 연계 연구 (정거장 행사 = 명소 등록 뒤)
                    return linked != null && linked.AfterLinked != null ? $"{linked.AfterLinked.DisplayName} 연구 뒤에 시작 가능" : "앞 연구 뒤에 시작 가능";
                case ExpansionStartResult.ComingSoon:
                    return "준비 중";
                case ExpansionStartResult.NoFreeSlot:
                    return sim != null && sim.Research.LabSlots == 0 ? "연구소 필요" : "빈 연구소 없음";
                case ExpansionStartResult.InsufficientResources:
                    return "자원 부족";
                case ExpansionStartResult.Unknown:
                    return "이 판에 없는 분야";
                default:
                    return null;
            }
        }

        /// <summary>
        /// 연계 연구 조건 한 줄 (짧게 — 옛 창 한 줄): 모듈 가동형 = "필요: ○○" (옛 창 글 그대로), 해 봄형 = "해 봄 n/m: (조건 글)" (해 보면 무료로 켜짐).
        /// </summary>
        public static string LinkedConditionText(StationSimulation sim, LinkedResearchData linked)
        {
            if (linked == null)
                return "";
            if (!linked.IsExperience)
                return $"필요: {ModuleName(linked)}";
            var ex = sim?.ResearchExpansion;
            int have = 0, need = 0;
            if (ex != null)
                ex.ExperienceProgress(linked, out have, out need);
            // ⑧ 설정 "해 봄 대기" (사용자 결정 2026-11-30): 해 봤지만 그 분야가 줄 레벨 전 = 레벨에 닿으면 무료로 켜짐
            if (ex != null && need > 0 && have >= need && !ex.IsDone(linked) && ex.Config.ExperienceWaitsForRow && !ex.RowReached(linked))
                return Cached(LinkedWaitText, ex.RowOf(linked), n => $"체험 완료 · Lv.{n}에 닿으면 켜짐");
            return $"체험 {have}/{need}: {linked.ExperienceText}";
        }

        private static readonly string[] LinkedWaitText = new string[10];

        /// <summary>필요 모듈 이름 (⑩-8 계통 모듈이 있으면 "문화 센터 계통", ⑪-1 가동 수가 2 이상이면 "통신 중계소 3개").</summary>
        public static string ModuleName(LinkedResearchData linked)
            => linked != null && linked.RequiredModule != null
                ? linked.RequiredModule.DisplayName + (linked.LineModules != null && linked.LineModules.Count > 0 ? " 계통" : "")
                  + (linked.ModuleCount > 1 ? $" {linked.ModuleCount}개" : "")
                : "?";

        /// <summary>효과 규칙이 닫힌 다리 한 줄 ("'칸 단위 열' 시스템이 열리면 효과가 켜집니다").</summary>
        public static string BridgeRuleText(StationRule rule)
            => $"'{StationRules.DisplayName(rule)}' 시스템이 열리면 효과가 켜집니다";

        /// <summary>남은 시간 "분:초" (멈춤 · 아주 긴 시간 = "-") — 옛 창 글 그대로.</summary>
        public static string FormatTime(float seconds)
        {
            if (float.IsInfinity(seconds) || seconds > 99 * 60)
                return "-";
            int s = Mathf.CeilToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
