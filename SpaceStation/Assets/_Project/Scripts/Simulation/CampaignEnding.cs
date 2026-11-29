using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 14-6 엔딩 갈래 · 코어 독백 (사용자 결정 2026-11-30, REDESIGN E1 · E2 · P3-3 · T8).
    /// - 홀로 남은 코어 = 마지막 장 위기 '대함대'에서 주민이 모두 떠남 (결과 '잃음')
    /// - 번영한 새 지구 = 그 밖에서 위기 깔끔이 <see cref="ChapterConfig.EndingCleanMin"/>개 이상 · 상처 입은 새 지구 = 그 밖
    /// - 코어 독백 = 갈래 한 줄 + 4축마다 기운 쪽 한 줄 (균형인 축은 건너뜀, 모두 균형이면 그 한 줄) + 맺는 줄. 문장은 코어 문장 표 (ending.*)
    /// 장 결과 기록만으로 정함 → 계속 플레이 뒤에 다시 열거나 불러와도 같은 갈래. 판정은 거울 — 좋고 나쁨을 말하지 않음 (E1).
    /// </summary>
    public static class CampaignEnding
    {
        public static readonly CoreAxis[] Axes = { CoreAxis.Care, CoreAxis.Control, CoreAxis.Scope, CoreAxis.Memory };

        public static EndingBranch Branch(ChapterSystem chapters)
        {
            var records = chapters?.Records;
            if (records == null || records.Count == 0)
                return EndingBranch.Scarred;
            var last = records[records.Count - 1];
            var data = last.Chapter >= 0 && last.Chapter < chapters.Count ? chapters.GetChapter(last.Chapter) : null;
            if (last.Outcome == ChapterOutcome.Lost && data != null && data.Climax.Kind == ChapterClimaxKind.Armada)
                return EndingBranch.Alone;
            int clean = 0;
            foreach (var r in records)
                if (r.Outcome == ChapterOutcome.Clean)
                    clean++;
            return clean >= chapters.Config.EndingCleanMin ? EndingBranch.Prosperous : EndingBranch.Scarred;
        }

        public static string Title(ChapterSystem chapters, EndingBranch branch) => chapters?.Config != null ? chapters.Config.EndingTitle(branch) : branch.ToString();

        /// <summary>깔끔한 위기 수 (연대기 줄).</summary>
        public static int CleanCount(ChapterSystem chapters)
        {
            int n = 0;
            if (chapters != null)
                foreach (var r in chapters.Records)
                    if (r.Outcome == ChapterOutcome.Clean)
                        n++;
            return n;
        }

        /// <summary>코어 독백 줄 (코어가 없으면 빈 목록).</summary>
        public static List<string> CoreLines(CorePersonalitySystem core, EndingBranch branch)
        {
            var lines = new List<string>();
            if (core == null)
                return lines;
            Add(lines, core.Say("ending." + branch, null));
            int axes = 0;
            foreach (var axis in Axes)
                if (core.Lean(axis) != CorePole.Neutral && Add(lines, core.Say("ending.axis." + axis, null)))
                    axes++;
            if (axes == 0)
                Add(lines, core.Say("ending.axis.none", null));
            Add(lines, core.Say("ending.close." + branch, null) ?? core.Say("ending.close", null));
            return lines;
        }

        /// <summary>"첫 줄\n둘째 줄" → 줄 목록 (빈 줄 뺌).</summary>
        public static List<string> Lines(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text))
                return list;
            foreach (var part in text.Split('\n'))
                Add(list, part.Trim());
            return list;
        }

        private static bool Add(List<string> lines, string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            lines.Add(text);
            return true;
        }
    }
}
