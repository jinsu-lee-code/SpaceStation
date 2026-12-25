using System.Collections.Generic;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// CONNECT 11번 진화 48종 태그 표 (사용자 결정 2026-12-07, 엔드리스 규칙 묶음 먼저):
    /// 레시피에서 진화 모듈마다 태그 · 단계 · 다시 받지 않는 관계를 계산해 넣고, 진화 모듈만 받는 태그 규칙 둘을 더한다.
    /// <list type="bullet">
    /// <item>보너스 태그는 물려받는다 (재료 태그의 합, 2단계부터는 재료 진화 모듈의 태그)</item>
    /// <item>벌칙을 주는 태그는 계통마다 — 배양 = 진화하면 뗌 · 방사선원 = 융합 계통에서 뗌 · 소음원 = 광물 처리 · 방어 포대 · 자재 재생 · 조선소만 유지 · 발열원 = 유지</item>
    /// <item>재료끼리 맺던 보너스 관계 (다른 태그 사이)는 다시 받지 않는다 — 같은 태그끼리 (주거 단지 · 실드 연동) · 벌칙 관계는 그대로</item>
    /// <item>상징 (항성 프리즘) = 규칙 밖</item>
    /// </list>
    /// 관계 설정 (<see cref="AdjacencyRelationSetup"/>)은 규칙 목록을 통째로 다시 쓰므로, 그 뒤에는 이 메뉴를 한 번 더 돌린다.
    /// </summary>
    public static class EvolvedAdjacencySetup
    {
        private const string RulesPath = "Assets/_Project/Data/AdjacencyRules.asset";
        private const string TagDir = "Assets/_Project/Data/Adjacency/Tags";
        private const string SymbolName = "MD_Evo_StellarPrism";
        private static readonly string[] NoiseKeep = { "MineralComplex", "RefineryCombine", "DefenseBattery", "Fortress", "OrbitalDefense", "MaterialReclaimer", "Shipyard" };
        /// <summary>진화 모듈만 받는 태그 규칙 (기본 모듈은 모듈을 콕 집은 규칙이 따로 — 값은 진화 공통 가안).</summary>
        private static readonly (string TargetTag, string NeighborTag, AdjacencyEffect Effect, float Value, string Label)[] EvolvedRules =
        {
            ("WaterUse", "WaterSource", AdjacencyEffect.Consumption, -0.2f, "물 공유"),
            ("OxygenSource", "Greenery", AdjacencyEffect.Production, 0.15f, "광합성 보조"),
        };

        public sealed class Result
        {
            public readonly Dictionary<ModuleData, List<AdjacencyTag>> Tags = new Dictionary<ModuleData, List<AdjacencyTag>>();
            public readonly List<EvolvedAdjacencyProfile> Profiles = new List<EvolvedAdjacencyProfile>();
        }

        [MenuItem("SpaceStation/Adjacency/Setup Evolved Tags (CONNECT 11)")]
        public static void Setup()
        {
            var set = AssetDatabase.LoadAssetAtPath<AdjacencyRuleSet>(RulesPath);
            if (set == null)
            {
                Debug.LogError($"[EvolvedAdjacencySetup] 규칙 묶음 없음: {RulesPath}");
                return;
            }
            var recipes = new List<RecipeData>();
            foreach (var guid in AssetDatabase.FindAssets("t:RecipeData"))
            {
                var r = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(guid));
                if (r != null && r.Result != null)
                    recipes.Add(r);
            }
            string Key(string k) => $"{TagDir}/AT_{k}.asset";
            var culture = AssetDatabase.LoadAssetAtPath<AdjacencyTag>(Key("Culture"));
            var radiation = AssetDatabase.LoadAssetAtPath<AdjacencyTag>(Key("RadiationSource"));
            var noise = AssetDatabase.LoadAssetAtPath<AdjacencyTag>(Key("NoiseSource"));

            // 진화 전용 규칙 둘: 이전에 넣은 것은 빼고 다시
            var rules = new List<AdjacencyRule>();
            foreach (var rule in set.Rules)
            {
                if (!rule.EvolvedOnly)
                    rules.Add(rule);
            }
            foreach (var e in EvolvedRules)
            {
                var tt = AssetDatabase.LoadAssetAtPath<AdjacencyTag>(Key(e.TargetTag));
                var nt = AssetDatabase.LoadAssetAtPath<AdjacencyTag>(Key(e.NeighborTag));
                if (tt == null || nt == null)
                {
                    Debug.LogError($"[EvolvedAdjacencySetup] 태그 없음: {e.TargetTag} / {e.NeighborTag}");
                    return;
                }
                rules.Add(AdjacencyRule.Create(e.Effect, e.Value, 3, e.Label, targetTag: tt, neighborTag: nt, evolvedOnly: true));
            }

            var result = Compute(recipes, rules, culture, radiation, noise);
            foreach (var pair in result.Tags)
            {
                var so = new SerializedObject(pair.Key);
                var list = so.FindProperty("_adjacencyTags");
                list.ClearArray();
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    list.InsertArrayElementAtIndex(i);
                    list.GetArrayElementAtIndex(i).objectReferenceValue = pair.Value[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pair.Key);
            }
            set.EditorSetRules(rules);
            set.EditorSetEvolved(result.Profiles, new[] { 1f, 1.5f, 2f, 2.5f }, 0.08f);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log($"[EvolvedAdjacencySetup] 진화 모듈 {result.Profiles.Count}개 태그 · 단계 · 안 받는 관계, 진화 전용 규칙 {EvolvedRules.Length}개");
        }

        /// <summary>레시피 → 태그 · 단계 · 안 받는 관계 (시험도 같은 길로).</summary>
        public static Result Compute(IReadOnlyList<RecipeData> recipes, IReadOnlyList<AdjacencyRule> rules,
            AdjacencyTag culture, AdjacencyTag radiation, AdjacencyTag noise)
        {
            var byResult = new Dictionary<ModuleData, RecipeData>();
            foreach (var r in recipes)
            {
                if (r != null && r.Result != null && r.Result.name != SymbolName)
                    byResult[r.Result] = r;
            }
            // 보너스 관계 (다른 태그 사이) — 닫힘 판정용
            var bonusPairs = new List<AdjacencyTagPair>();
            foreach (var rule in rules)
            {
                if (rule.TargetTag == null || rule.NeighborTag == null || rule.TargetTag == rule.NeighborTag)
                    continue;
                if (rule.Effect == AdjacencyEffect.InnerOnly || !AdjacencySystem.IsBeneficial(rule, rule.ValuePerNeighbor))
                    continue;
                var p = new AdjacencyTagPair(rule.TargetTag, rule.NeighborTag);
                if (!bonusPairs.Contains(p))
                    bonusPairs.Add(p);
            }
            var tagMemo = new Dictionary<ModuleData, List<AdjacencyTag>>();
            var closedMemo = new Dictionary<ModuleData, List<AdjacencyTagPair>>();
            var result = new Result();

            List<AdjacencyTag> TagsOf(ModuleData m)
            {
                if (!byResult.TryGetValue(m, out var recipe))
                    return new List<AdjacencyTag>(m.AdjacencyTags);
                if (tagMemo.TryGetValue(m, out var memo))
                    return memo;
                var tags = new List<AdjacencyTag>();
                var closed = new List<AdjacencyTagPair>();
                var sets = new List<List<AdjacencyTag>>();
                foreach (var ing in recipe.Ingredients)
                {
                    var t = ing.Module != null ? TagsOf(ing.Module) : new List<AdjacencyTag>();
                    sets.Add(t);
                    foreach (var x in t)
                        if (x != null && !tags.Contains(x))
                            tags.Add(x);
                    if (ing.Module != null && closedMemo.TryGetValue(ing.Module, out var inner))
                        foreach (var c in inner)
                            if (!closed.Contains(c))
                                closed.Add(c);
                }
                for (int a = 0; a < sets.Count; a++)
                {
                    for (int b = 0; b < sets.Count; b++)
                    {
                        if (a == b && recipe.Ingredients[a].Count < 2)
                            continue;
                        foreach (var p in bonusPairs)
                            if (sets[a].Contains(p.Target) && sets[b].Contains(p.Neighbor) && !closed.Contains(p))
                                closed.Add(p);
                    }
                }
                string id = m.name;
                if (culture != null)
                    tags.Remove(culture);
                if (radiation != null && id.Contains("Fusion"))
                    tags.Remove(radiation);
                if (noise != null && tags.Contains(noise))
                {
                    bool keep = false;
                    foreach (var k in NoiseKeep)
                        keep |= id.Contains(k);
                    if (!keep)
                        tags.Remove(noise);
                }
                tagMemo[m] = tags;
                closedMemo[m] = closed;
                return tags;
            }

            foreach (var pair in byResult)
            {
                var tags = TagsOf(pair.Key);
                result.Tags[pair.Key] = tags;
                result.Profiles.Add(new EvolvedAdjacencyProfile(pair.Key, pair.Value.Stage, closedMemo[pair.Key]));
            }
            result.Profiles.Sort((x, y) => x.Stage != y.Stage ? x.Stage.CompareTo(y.Stage) : string.CompareOrdinal(x.Module.name, y.Module.name));
            return result;
        }
    }
}
