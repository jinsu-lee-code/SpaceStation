using System.Text;
using SpaceStation.Audio;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 외부 위협 2차 ② 방어 갈래 고르기 (CONNECT 12번, 사용자 결정 2026-12-07): 연구 화면 방어 줄기 끝 (Lv 8) 노드 카드.
    /// 조건 전 = "격추 N/12" 줄 (또는 근접 방어 연구 → 반격형만, 닫힌 갈래는 "잠김" 글) · 조건이 차면 세 갈래 (미리 보는 것 = 괄호 + 굵게, 색만으로 구분하지 않음) + [갈래 바꾸기] (셋째 단추) · [이 갈래로 정하기] (첫 단추, 되돌릴 수 없음)
    /// · 고른 뒤 = 고른 갈래와 효과. 요격 교범 규칙 고르기 (<see cref="DefensePriorityUi"/>)와 같은 꼴.
    /// </summary>
    public static class DefenseBranchUi
    {
        public const string PickText = "이 갈래로 정하기";
        public const string CycleText = "갈래 바꾸기";

        /// <summary>카드에서 미리 보는 갈래 (화면만, 저장 안 함).</summary>
        public static DefenseBranch Preview { get; private set; } = DefenseBranch.Intercept;

        public static bool IsBranchNode(StationSimulation sim, ResearchTreeModel model, int level)
            => sim != null && sim.RaidFleet != null && model != null && model.Category == ResearchCategory.Defense
               && level == sim.RaidFleet.Config.BranchLevel;

        public static bool CanPick(StationSimulation sim, ResearchTreeModel model, int level)
            => IsBranchNode(sim, model, level) && sim.RaidFleet.CanChooseBranch;

        /// <summary>고를 수 있는 갈래가 둘 이상일 때만 [갈래 바꾸기].</summary>
        public static bool CanCycle(StationSimulation sim, ResearchTreeModel model, int level)
            => CanPick(sim, model, level) && sim.RaidFleet.BranchKillsReached;

        /// <summary>카드에 굵게 보이는 갈래 = 미리 보던 것, 닫혀 있으면 열린 것 (근접 방어로만 열렸으면 반격형).</summary>
        public static DefenseBranch Shown(RaidFleetSystem raid) => raid.CanChoose(Preview) ? Preview : DefenseBranch.Counter;

        public static void Cycle()
        {
            int i = (int)Preview;
            Preview = i >= DefenseBranches.Count ? DefenseBranches.At(0) : (DefenseBranch)(i + 1);
        }

        public static void Pick(StationSimulation sim)
        {
            if (sim == null || sim.RaidFleet == null || !sim.RaidFleet.ChooseBranch(Shown(sim.RaidFleet)))
                AudioService.TryPlay(l => l.UiError);
        }

        /// <summary>카드 줄 (방어 줄기 끝 노드).</summary>
        public static string CardLines(StationSimulation sim)
        {
            var raid = sim.RaidFleet;
            var c = raid.Config;
            var sb = new StringBuilder(400);
            if (raid.Branch != DefenseBranch.None)
            {
                sb.Append($"\n<size=84%><color={HudText.Muted}>방어 갈래</color> <b>{DefenseBranches.Name(raid.Branch)}</b></size>");
                sb.Append($"\n<size=82%><color={HudText.Muted}>{DefenseBranches.Describe(raid.Branch, c)}</color></size>");
                return sb.ToString();
            }
            if (!raid.CanChooseBranch)
            {
                sb.Append($"\n<size=84%><color={HudText.Muted}>방어 갈래 (요격형 · 보호막형 · 반격형 중 하나)</color></size>");
                sb.Append($"\n<size=82%><color={HudText.Muted}>열리는 조건: 이 레벨 {(raid.DefenseLevel >= c.BranchLevel ? "끝남" : "전")} · 함선 격추 {raid.KillScore}/{c.BranchKills}</color></size>");
                if (c.CloseDefenseResearch != null)
                    sb.Append($"\n<size=82%><color={HudText.Muted}>{DefenseBranches.Name(DefenseBranch.Counter)}은 격추 대신 {c.CloseDefenseResearch.DisplayName} 연구로도 열림{(raid.CloseDefenseDone ? " (연구 끝남)" : "")}</color></size>");
                return sb.ToString();
            }
            sb.Append($"\n<size=84%><b>방어 갈래 고르기</b> <color={HudText.Muted}>· 한 번만 (나머지는 닫힘)</color></size>");
            var shown = Shown(raid);
            for (int i = 0; i < DefenseBranches.Count; i++)
            {
                var b = DefenseBranches.At(i);
                string name = DefenseBranches.Name(b);
                if (!raid.CanChoose(b))
                {
                    sb.Append($"\n<size=82%><color={HudText.Muted}>{name} · 잠김 (함선 격추 {raid.KillScore}/{c.BranchKills})</color></size>");
                    continue;
                }
                sb.Append(b == shown
                    ? $"\n<size=82%><b>[{name}]</b> {DefenseBranches.Describe(b, c)}</size>"
                    : $"\n<size=82%><color={HudText.Muted}>{name} · {DefenseBranches.Describe(b, c)}</color></size>");
            }
            return sb.ToString();
        }
    }
}
