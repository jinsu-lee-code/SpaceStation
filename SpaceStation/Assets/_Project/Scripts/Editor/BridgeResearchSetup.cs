using System.Collections.Generic;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 연구 화면 ① 통합 연구 (다리) 7개 (메뉴 SpaceStation/Research/Setup Bridges, docs/DESIGN_research_screen.md 2-2 가안 표,
    /// 사용자 결정 2026-11-29 Q5 2차 = 같은 규칙 값을 키움 · Q6 가안 그대로 · Q7 비용 = 다음 레벨 값 + 일반 연구소 슬롯). 여러 번 실행해도 결과가 같다.
    /// - 에셋 BR_* (Data/Research) + ResearchExpansionConfig의 다리 목록 (씬은 이미 그 설정을 씀 = 씬 작업 없음).
    /// - 1차 = 두 분야 Lv.3 · 비용 Lv.4 값, 2차 = 두 분야 Lv.6 · 비용 Lv.7 값 (비용 숫자는 여기 두지 않음: 실행 중 분야 A의 레벨 표에서 읽음).
    /// - 효과 수치는 가안 (봇 측정 뒤 BALANCE 새 번호로 확정), 효과가 실제 규칙에 걸리는 것은 ⑥ · ⑦ 단계.
    /// - 아이콘은 지금 있는 HUD 아이콘으로 임시 (모자란 그림은 ⑥에서).
    /// </summary>
    public static class BridgeResearchSetup
    {
        private const string ResearchDir = "Assets/_Project/Data/Research";
        private const string ConfigPath = ResearchDir + "/ResearchExpansionConfig.asset";

        /// <summary>단계 조건 레벨 (두 분야 모두) · 비용을 가져올 레벨 (조건 다음 레벨, Q7).</summary>
        public const int Tier1Level = 3, Tier1CostLevel = 4, Tier2Level = 6, Tier2CostLevel = 7;

        /// <summary>다리 하나의 정의 (가안 표 한 줄).</summary>
        public sealed class Def
        {
            public string File, Name, Icon;
            public ResearchCategory A, B;
            public BridgeAnswer Answer;
            public StationRule Rule;
            public string Tier1Text, Tier2Text;
            public ResearchModifier[] Tier1, Tier2;
        }

        /// <summary>가안 표 (2-2) 그대로. 쌍 순서 = 표의 "A × B" (비용은 A의 레벨 표).</summary>
        public static readonly Def[] Defs =
        {
            new Def
            {
                File = "BR_RemoteMining", Name = "원거리 채굴", Icon = "dock", A = ResearchCategory.Construction, B = ResearchCategory.Production,
                Answer = BridgeAnswer.Wide, Rule = StationRule.None,
                Tier1Text = "채굴 도킹이 광맥에서 1칸 떨어져도 닿음", Tier1 = new[] { M(ResearchStat.OreVeinReach, 1f) },
                Tier2Text = "채굴 도킹이 광맥에서 2칸 떨어져도 닿음", Tier2 = new[] { M(ResearchStat.OreVeinReach, 2f) },
            },
            new Def
            {
                File = "BR_HeatRecovery", Name = "열 회수", Icon = "inc_coolant", A = ResearchCategory.Production, B = ResearchCategory.Energy,
                Answer = BridgeAnswer.Dense, Rule = StationRule.Heat,
                Tier1Text = "온기 구간 열 0.5 ~ 4 → 0.5 ~ 6", Tier1 = new[] { M(ResearchStat.WarmRangeMax, 6f) },
                Tier2Text = "온기 구간 열 0.5 ~ 8 (과열 바로 아래까지)", Tier2 = new[] { M(ResearchStat.WarmRangeMax, 8f) },
            },
            new Def
            {
                File = "BR_LoadBalancing", Name = "부하 분산", Icon = "adj_charge", A = ResearchCategory.Energy, B = ResearchCategory.Maintenance,
                Answer = BridgeAnswer.Foresight, Rule = StationRule.None, // 과부하는 열 규칙과 상관없이 처음부터 돎 → 규칙 없이 늘 효과 (사용자 결정 2026-11-30)
                Tier1Text = "배전 범위 3 → 4칸 · 끄는 순서 자동", // 끄는 순서 자동 (PowerPriorityAuto) = ⑩-4 전력 배분 (차례대로 끄기를 고른 판에서 모자라기 전에 미리 끔, 2026-11-30 "준비 중" 뗌)
                Tier1 = new[] { M(ResearchStat.GridRangeBonus, 1f), M(ResearchStat.PowerPriorityAuto, 1f) },
                Tier2Text = "배전 범위 5칸", Tier2 = new[] { M(ResearchStat.GridRangeBonus, 2f) },
            },
            new Def
            {
                File = "BR_DamageControl", Name = "피해 통제", Icon = "adj_crack", A = ResearchCategory.Maintenance, B = ResearchCategory.Defense,
                Answer = BridgeAnswer.Sturdy, Rule = StationRule.None,
                Tier1Text = "파손 확산까지 60초 → 90초", Tier1 = new[] { M(ResearchStat.SpreadDelaySeconds, 90f) },
                Tier2Text = "확산 90초 + 번진 모듈 내구도 피해 20 → 10", Tier2 = new[] { M(ResearchStat.SpreadDamage, 10f) },
            },
            new Def
            {
                File = "BR_EvacuationDrill", Name = "대피 훈련", Icon = "house_full", A = ResearchCategory.Defense, B = ResearchCategory.Habitation,
                Answer = BridgeAnswer.Foresight, Rule = StationRule.None,
                Tier1Text = "예보 중 피격 예상 집의 주민 절반을 빈 집으로 미리 옮김", Tier1 = new[] { M(ResearchStat.EvacuationShare, 0.5f) },
                Tier2Text = "예보 중 피격 예상 집의 주민을 모두 미리 옮김", Tier2 = new[] { M(ResearchStat.EvacuationShare, 1f) },
            },
            new Def
            {
                File = "BR_ZonePlanning", Name = "구역 계획", Icon = "adj_relay", A = ResearchCategory.Habitation, B = ResearchCategory.Construction,
                Answer = BridgeAnswer.Dense, Rule = StationRule.None,
                Tier1Text = "의료 · 휴게 서비스 반경이 연결 허브 1개를 타고 전달", Tier1 = new[] { M(ResearchStat.ServiceHubRelay, 1f) },
                Tier2Text = "연결 허브 2개까지 이어짐", Tier2 = new[] { M(ResearchStat.ServiceHubRelay, 2f) },
            },
            new Def
            {
                File = "BR_HullDesign", Name = "외곽 설계", Icon = "adj_meteor", A = ResearchCategory.Construction, B = ResearchCategory.Defense,
                Answer = BridgeAnswer.Wide | BridgeAnswer.Sturdy, Rule = StationRule.None,
                Tier1Text = "구조 프레임 · 장갑 격벽의 노출 면을 위협 규모 셈에서 × 0.5", Tier1 = new[] { M(ResearchStat.FrameExposureScale, 0.5f) },
                Tier2Text = "노출 면 × 0.25", Tier2 = new[] { M(ResearchStat.FrameExposureScale, 0.25f) },
            },
        };

        [MenuItem("SpaceStation/Research/Setup Bridges")]
        public static void Run()
        {
            var config = AssetDatabase.LoadAssetAtPath<ResearchExpansionConfig>(ConfigPath);
            if (config == null)
            {
                Debug.LogError("[BridgeResearchSetup] ResearchExpansionConfig 없음 — SpaceStation/Research/Setup Expansion 먼저");
                return;
            }
            var bridges = new List<BridgeResearchData>();
            foreach (var def in Defs)
            {
                if (!ResearchOctahedron.Default.AreNeighbors(def.A, def.B))
                {
                    Debug.LogError($"[BridgeResearchSetup] {def.File}: {def.A} × {def.B}는 이웃 쌍이 아님 — 건너뜀");
                    continue;
                }
                WarnIfNoCostLevel(def.A, def.B, def.File);
                string path = $"{ResearchDir}/{def.File}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<BridgeResearchData>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<BridgeResearchData>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                Apply(asset, def);
                EditorUtility.SetDirty(asset);
                bridges.Add(asset);
            }
            config.EditorSetBridges(bridges);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BridgeResearchSetup] 통합 연구 {bridges.Count}개 · ResearchExpansionConfig 다리 목록 완료");
        }

        /// <summary>정의를 에셋에 씀 (시험은 저장하지 않은 인스턴스에 같은 값을 넣어 검사).</summary>
        public static void Apply(BridgeResearchData asset, Def def)
        {
            asset.EditorSet(def.Name, def.Icon, def.A, def.B, def.Answer, def.Rule, new List<BridgeTier>
            {
                new BridgeTier { RequiredLevel = Tier1Level, CostLevel = Tier1CostLevel, Description = def.Tier1Text, Modifiers = new List<ResearchModifier>(def.Tier1) },
                new BridgeTier { RequiredLevel = Tier2Level, CostLevel = Tier2CostLevel, Description = def.Tier2Text, Modifiers = new List<ResearchModifier>(def.Tier2) },
            });
        }

        /// <summary>저장하지 않은 다리 7개 (시험용, 다 쓰면 DestroyImmediate).</summary>
        public static List<BridgeResearchData> CreateInMemory()
        {
            var list = new List<BridgeResearchData>();
            foreach (var def in Defs)
            {
                var b = ScriptableObject.CreateInstance<BridgeResearchData>();
                b.name = def.File;
                Apply(b, def);
                list.Add(b);
            }
            return list;
        }

        private static void WarnIfNoCostLevel(ResearchCategory a, ResearchCategory b, string file)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ResearchCategoryData", new[] { ResearchDir }))
            {
                var c = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null && (c.Category == a || c.Category == b) && c.GetLevel(Tier2CostLevel) != null)
                    return;
            }
            Debug.LogWarning($"[BridgeResearchSetup] {file}: {a} · {b} 레벨 표에 Lv.{Tier2CostLevel}이 없음 (비용을 못 읽음) — Research/Setup Expansion 먼저");
        }

        private static ResearchModifier M(ResearchStat stat, float value) => new ResearchModifier { Stat = stat, Value = value };
    }
}
