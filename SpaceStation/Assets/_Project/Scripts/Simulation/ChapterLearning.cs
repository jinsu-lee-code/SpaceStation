using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// D-21 '코어가 배운다' (서사판, 사용자 결정 2026-12-05 — 넷 다 추천안):
    /// - 장이 시작될 때 앞 장 위기에서 배운 편의를 엶 (장 데이터 <see cref="ChapterData.LearnFeatures"/> · <see cref="ChapterData.LearnEffects"/>, 지금 장까지 누적).
    ///   연구 몫도 연구 없이 바로 (자동 수리 <see cref="AutomationSystem.AutoRepairGranted"/>와 같은 방식 — 처리 모듈 가동 조건 없음).
    /// - 규칙 기본값 = 코어 성격, 있는 규칙 안에서만: 수리 순서 = 연민 쪽 '거주 먼저' · 보존 쪽 '코어 가까움' · 그 밖 '확산 임박',
    ///   전력 끄는 차례 = 연민 쪽이면 생활을 마지막에. 여는 순간 한 번만 정함 (그 뒤 플레이어가 바꾼 것은 그 시스템 세이브가 지킴). 축은 읽기만.
    /// - 알림 = 장 전환 연출이 끝난 뒤 코어 혼잣말 (<c>learn.N</c>) + 알림 카드 '코어가 배운 것: ○○' (<see cref="ChapterSystem.AnnounceLearned"/>).
    /// </summary>
    public static class ChapterLearning
    {
        /// <summary>0장부터 upTo장까지 연 편의를 모음 (같은 효과는 큰 값 — <see cref="ResearchEffects.SetBoardUnlocks"/>가 고름).</summary>
        public static void Collect(IReadOnlyList<ChapterData> chapters, int upTo, List<ConvenienceFeature> features, List<ResearchModifier> effects)
        {
            features.Clear();
            effects.Clear();
            if (chapters == null)
                return;
            for (int i = 0; i <= upTo && i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c == null)
                    continue;
                foreach (var f in c.LearnFeatures)
                    if (!features.Contains(f))
                        features.Add(f);
                foreach (var m in c.LearnEffects)
                    effects.Add(m);
            }
        }

        /// <summary>그 장이 이 효과를 여는지 (값 &gt; 0.5).</summary>
        public static bool Gives(ChapterData chapter, ResearchStat stat)
        {
            if (chapter == null)
                return false;
            foreach (var m in chapter.LearnEffects)
                if (m.Stat == stat && m.Value > 0.5f)
                    return true;
            return false;
        }

        /// <summary>그 장이 이 무료 몫을 여는지.</summary>
        public static bool Opens(ChapterData chapter, ConvenienceFeature feature)
        {
            if (chapter == null)
                return false;
            foreach (var f in chapter.LearnFeatures)
                if (f == feature)
                    return true;
            return false;
        }

        /// <summary>수리 순서 기본값: 연민 쪽 = 거주 먼저 · (아니면) 보존 쪽 = 코어 가까움 · 그 밖 = 확산 임박.</summary>
        public static RepairOrder RepairOrderFor(CorePole care, CorePole scope)
        {
            if (care == CorePole.Second)
                return RepairOrder.HomesFirst;
            if (scope == CorePole.First)
                return RepairOrder.NearCore;
            return RepairOrder.Urgent;
        }

        /// <summary>전력 끄는 차례 기본값 (먼저 끄는 분류부터): 연민 쪽 = 생활을 마지막에, 그 밖 = 기본 차례 그대로.</summary>
        public static ModuleCategory[] PowerOrderFor(CorePole care)
        {
            if (care != CorePole.Second)
                return (ModuleCategory[])PowerPriority.DefaultOrder.Clone();
            var order = new List<ModuleCategory>(PowerPriority.DefaultOrder);
            order.Remove(ModuleCategory.Life);
            order.Add(ModuleCategory.Life);
            return order.ToArray();
        }

        /// <summary>기본값 설명 (알림 카드 뒤 — 기본 그대로면 빈 글).</summary>
        public static string DefaultsNote(RepairOrder? repair, bool lifeLast)
        {
            var parts = new List<string>();
            if (repair.HasValue && repair.Value != RepairOrder.Urgent)
                parts.Add($"수리 순서 = {RepairPriority.Name(repair.Value)}");
            if (lifeLast)
                parts.Add("전력이 모자라면 생활을 마지막에 끔");
            return parts.Count == 0 ? "" : "코어 성향대로 " + string.Join(" · ", parts);
        }
    }
}
