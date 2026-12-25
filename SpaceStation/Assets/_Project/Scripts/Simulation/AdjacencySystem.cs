using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;
using HudTheme = SpaceStation.UI.HudTheme;

namespace SpaceStation.Simulation
{
    /// <summary>한 모듈에 적용 중인 인접 규칙 하나.</summary>
    public struct AppliedAdjacency
    {
        public AdjacencyRule Rule;
        /// <summary>규칙이 걸린 모듈 종류 (CONNECT A2 — 태그로 정한 규칙은 <see cref="AdjacencyRule.Target"/>이 비어 있음).</summary>
        public ModuleData Target;
        /// <summary>실제 적용된 중첩 수 (면제·최대 반영).</summary>
        public int Stacks;
        /// <summary>연구로 더해진 이웃당 값 (좋은 효과 쪽 부호, Phase 6).</summary>
        public float Boost;
        /// <summary>CONNECT 11번 (2026-12-07): 이웃 배율 평균 — 진화 이웃이 주는 보너스의 단계 배율 · 진화 주거의 수용 비율. 0 = 1.</summary>
        public float Scale;
        public float Factor => Scale > 0f ? Scale : 1f;
        public float PerNeighbor => Rule.ValuePerNeighbor + Boost;
        public float Total => PerNeighbor * Stacks * Factor;
    }

    /// <summary>CONNECT A5 안쪽 얼굴 하나: 이 방(대상)과 이웃 방 사이의 관계 (사고가 생길 때 변형 · 원인 한 줄 · 번짐).</summary>
    public struct InnerHit
    {
        public AdjacencyRule Rule;
        public ModuleInstance Neighbor;
        /// <summary>그 관계의 안쪽 얼굴 (없을 수 있음 — 벌칙 관계는 <see cref="Bad"/>만).</summary>
        public InnerFace Face;
        /// <summary>벌칙 관계 (바깥 효과가 나쁨) — 놓친 사고가 이 이웃 방으로 번짐 (사용자 결정 2026-11-28).</summary>
        public bool Bad;
    }

    /// <summary>배치 미리보기: 새 모듈 때문에 이웃 모듈 하나에 새로 생길 효과 (7-3 화면 표시용).</summary>
    /// <summary>CONNECT M7 묶음 옮기기 미리보기: 묶음 모듈 하나가 새 자리에서 받을 효과 하나 (Cells = 새 자리 칸 — 표시 자리).</summary>
    public struct GroupAdjacencyPreview
    {
        public ModuleInstance Module;
        public Vector3Int[] Cells;
        public AppliedAdjacency Effect;
    }

    public struct NeighborAdjacencyPreview
    {
        public ModuleInstance Module;
        public AdjacencyRule Rule;
        /// <summary>새로 더해지는 중첩 수.</summary>
        public int AddedStacks;
        public float Boost;
        /// <summary>CONNECT 11번: 이웃 배율 (<see cref="AppliedAdjacency.Scale"/>과 같음). 0 = 1.</summary>
        public float Scale;
        public float Total => (Rule.ValuePerNeighbor + Boost) * AddedStacks * (Scale > 0f ? Scale : 1f);
    }

    /// <summary>
    /// 공간 인접 효과 (GDD 13번, BALANCE 16번). 면이 맞닿은 이웃 모듈(물리적 인접, 활성 여부 무관)을 세어 규칙을 적용한다.
    /// 그리드가 바뀔 때만 <see cref="Recalculate"/>로 다시 계산하고 결과를 캐시한다.
    /// </summary>
    public sealed class AdjacencySystem
    {
        private sealed class Cached
        {
            /// <summary>효과 종류별 합 (CONNECT A14-2 — 생산 · 소비 · 수용 + 14).</summary>
            public readonly float[] Sum = new float[AdjacencyEffects.Count];
            public readonly List<AppliedAdjacency> Applied = new List<AppliedAdjacency>();
        }

        private readonly AdjacencyRuleSet _rules;
        private readonly Dictionary<ModuleInstance, Cached> _cache = new Dictionary<ModuleInstance, Cached>();
        private readonly List<ModuleInstance> _neighbors = new List<ModuleInstance>();
        private readonly List<ModuleData> _neighborData = new List<ModuleData>();
        private readonly List<AppliedAdjacency> _scratch = new List<AppliedAdjacency>();

        public AdjacencySystem(AdjacencyRuleSet rules)
        {
            _rules = rules; // null이면 효과 없음
        }

        public bool HasRules => _rules != null && _rules.Rules.Count > 0;

        /// <summary>안쪽 얼굴이 있는 규칙 묶음인지 (CONNECT A5 — 엔드리스 관계 표. 캠페인 묶음은 아직 없음 → 비상 공구함 등 곁가지도 끔).</summary>
        public bool HasInnerFaces
        {
            get
            {
                if (_hasInner == null)
                {
                    _hasInner = false;
                    if (HasRules)
                    {
                        foreach (var r in _rules.Rules)
                            _hasInner |= r.Inner != InnerFace.None;
                    }
                }
                return _hasInner.Value;
            }
        }

        private bool? _hasInner;

        /// <summary>
        /// 대상 모듈의 생산을 늘려 주는 이웃 모듈 (생산 + 규칙의 첫 이웃, 예: 채굴 도킹 → 제련소). 없으면 null.
        /// 이웃을 태그로만 정한 규칙은 candidates 가운데 그 태그를 가진 첫 모듈 (candidates가 없으면 건너뜀).
        /// </summary>
        public ModuleData FindProductionBooster(ModuleData target, IReadOnlyList<ModuleData> candidates = null)
        {
            if (!HasRules || target == null)
                return null;
            foreach (var rule in _rules.Rules)
            {
                if (!_rules.Applies(rule, target) || rule.AnyNeighbor || rule.Effect != AdjacencyEffect.Production || rule.ValuePerNeighbor <= 0f)
                    continue;
                if (rule.Neighbor != null)
                {
                    if (rule.Neighbor != target && _rules.Matches(rule, target, rule.Neighbor))
                        return rule.Neighbor;
                    continue;
                }
                if (candidates == null)
                    continue;
                foreach (var c in candidates)
                {
                    if (c != null && c != target && _rules.Matches(rule, target, c))
                        return c;
                }
            }
            return null;
        }

        /// <summary>Phase 6 생산 연구: 좋은 인접 효과(생산 +, 소비 −)를 이웃당 이만큼 더 강하게. null이면 0.</summary>
        public ResearchEffects Effects { get; set; }

        /// <summary>규칙에 더해질 연구 보정 (이웃당, 부호 포함). 수용 인구·나쁜 효과는 0.</summary>
        public float BoostFor(AdjacencyRule rule)
        {
            float boost = Effects != null ? Effects.AdjacencyBonusBoost : 0f;
            if (boost <= 0f || rule == null)
                return 0f;
            if (rule.Effect == AdjacencyEffect.Production && rule.ValuePerNeighbor > 0f)
                return boost;
            if (rule.Effect == AdjacencyEffect.Consumption && rule.ValuePerNeighbor < 0f)
                return -boost;
            return 0f;
        }

        public void Recalculate(StationGrid grid)
        {
            _cache.Clear();
            if (!HasRules)
                return;
            foreach (var module in grid.Modules)
            {
                if (module.Data == null)
                    continue;
                grid.GetNeighborModules(module, _neighbors);
                AddRelayed(grid, module, _neighbors);
                _neighborData.Clear();
                foreach (var n in _neighbors)
                    _neighborData.Add(n.Data);

                var cached = new Cached();
                Evaluate(module.Data, _neighborData, cached.Applied);
                foreach (var a in cached.Applied)
                    Accumulate(cached, a);
                if (cached.Applied.Count > 0)
                    _cache.Add(module, cached);
            }
        }

        private readonly List<ModuleInstance> _relayScratch = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _relays = new List<ModuleInstance>();

        /// <summary>
        /// 12-5 연결 허브: 이웃 중 허브가 있으면 그 허브에 맞닿은 다른 모듈도 이웃으로 (한 단계 — 허브끼리 이어도 더 퍼지지 않음, 허브 자신은 남김).
        /// </summary>
        private void AddRelayed(StationGrid grid, ModuleInstance self, List<ModuleInstance> neighbors)
        {
            _relays.Clear();
            foreach (var n in neighbors)
                if (n.Data != null && n.Data.AdjacencyRelay)
                    _relays.Add(n);
            foreach (var hub in _relays)
            {
                grid.GetNeighborModules(hub, _relayScratch);
                foreach (var m in _relayScratch)
                {
                    if (m != self && m.Data != null && !m.Data.AdjacencyRelay && !neighbors.Contains(m))
                        neighbors.Add(m);
                }
            }
        }

        private readonly List<ModuleInstance> _groupOutsiders = new List<ModuleInstance>();
        private readonly List<AppliedAdjacency> _groupScratch = new List<AppliedAdjacency>();

        /// <summary>
        /// CONNECT M7 묶음 옮기기 미리보기 (사용자 2026-11-29 "묶음 전체로" — 전엔 대표 모듈 하나만 · 옛 자리도 이웃으로 셈):
        /// 묶음을 새 자리에 잠깐 옮겨 둔 채 묶음 모듈마다 새 자리에서 받을 효과 (self) 와, 묶음 밖 이웃 (옛 자리 · 새 자리 이웃 모두)의 효과 변화 (neighbors — 줄면 음수 중첩).
        /// </summary>
        public void PreviewGroup(StationGrid grid, IReadOnlyList<ModuleInstance> modules, IReadOnlyList<Vector3Int> origins, IReadOnlyList<int> rotations,
            List<GroupAdjacencyPreview> self, List<NeighborAdjacencyPreview> neighborEffects)
        {
            self.Clear();
            neighborEffects.Clear();
            if (!HasRules || grid == null || modules == null || modules.Count == 0)
                return;
            _groupOutsiders.Clear();
            foreach (var m in modules)
                CollectOutsiders(grid, m, modules); // 옛 자리 이웃 (떠나면 효과가 줄 수 있음)
            grid.PeekGroupMove(modules, origins, rotations, () =>
            {
                foreach (var m in modules)
                {
                    if (m == null || m.Data == null)
                        continue;
                    CollectOutsiders(grid, m, modules); // 새 자리 이웃
                    EvaluateAt(grid, m, _groupScratch);
                    var cells = new Vector3Int[m.Cells.Count];
                    for (int i = 0; i < cells.Length; i++)
                        cells[i] = m.Cells[i];
                    foreach (var a in _groupScratch)
                        self.Add(new GroupAdjacencyPreview { Module = m, Cells = cells, Effect = a });
                }
                foreach (var o in _groupOutsiders)
                {
                    if (o.Data == null)
                        continue;
                    EvaluateAt(grid, o, _groupScratch);
                    var before = GetApplied(o);
                    foreach (var a in _groupScratch)
                    {
                        int was = StacksOf(before, a.Rule);
                        if (a.Stacks != was)
                            neighborEffects.Add(new NeighborAdjacencyPreview { Module = o, Rule = a.Rule, AddedStacks = a.Stacks - was, Boost = a.Boost, Scale = a.Scale });
                    }
                    foreach (var b in before)
                    {
                        if (StacksOf(_groupScratch, b.Rule) == 0)
                            neighborEffects.Add(new NeighborAdjacencyPreview { Module = o, Rule = b.Rule, AddedStacks = -b.Stacks, Boost = b.Boost, Scale = b.Scale });
                    }
                }
                return PlacementResult.Valid;
            });
        }

        private void CollectOutsiders(StationGrid grid, ModuleInstance m, IReadOnlyList<ModuleInstance> group)
        {
            if (m == null)
                return;
            grid.GetNeighborModules(m, _scratchNeighbors);
            foreach (var n in _scratchNeighbors)
            {
                bool inGroup = false;
                for (int i = 0; i < group.Count && !inGroup; i++)
                    inGroup = group[i] == n;
                if (!inGroup && !_groupOutsiders.Contains(n))
                    _groupOutsiders.Add(n);
            }
        }

        /// <summary>지금 격자에서 그 모듈이 받을 효과 (<see cref="Recalculate"/>와 같은 이웃 · 허브 규칙).</summary>
        private void EvaluateAt(StationGrid grid, ModuleInstance module, List<AppliedAdjacency> results)
        {
            grid.GetNeighborModules(module, _neighbors);
            AddRelayed(grid, module, _neighbors);
            _neighborData.Clear();
            foreach (var n in _neighbors)
                _neighborData.Add(n.Data);
            Evaluate(module.Data, _neighborData, results);
        }

        private static int StacksOf(IReadOnlyList<AppliedAdjacency> list, AdjacencyRule rule)
        {
            foreach (var a in list)
                if (a.Rule == rule)
                    return a.Stacks;
            return 0;
        }

        /// <summary>대상 데이터와 이웃 목록으로 적용될 규칙을 계산한다 (규칙별 1항목).</summary>
        public void Evaluate(ModuleData target, IReadOnlyList<ModuleData> neighbors, List<AppliedAdjacency> results)
        {
            results.Clear();
            if (!HasRules || target == null)
                return;
            foreach (var rule in _rules.Rules)
            {
                if (rule.Effect == AdjacencyEffect.InnerOnly || !_rules.Applies(rule, target))
                    continue; // 안쪽만 관계는 바깥 효과 없음 (InnerFor)
                _scaleScratch.Clear();
                foreach (var n in neighbors)
                {
                    if (n != null && _rules.Matches(rule, target, n))
                        _scaleScratch.Add(ScaleFor(rule, target, n));
                }
                int count = _scaleScratch.Count;
                int stacks = Math.Min(rule.MaxStacks, Math.Max(0, count - rule.FreeNeighbors));
                if (stacks > 0)
                    results.Add(new AppliedAdjacency { Rule = rule, Target = target, Stacks = stacks, Boost = BoostFor(rule), Scale = TopAverage(_scaleScratch, stacks) });
            }
        }

        private readonly List<float> _scaleScratch = new List<float>();

        /// <summary>
        /// CONNECT 11번 (사용자 결정 2026-12-07): 이웃 하나의 배율.
        /// 진화 주거가 받는 수용 효과 = 규칙 값 × 그 주거의 기본 수용 × 비율 (A12 — +1 → 기본 수용의 8%, 단계 배율 없음).
        /// 그 밖의 좋은 효과 = 이웃이 진화 모듈이면 그 단계 배율 (A2 — 1 · 1.5 · 2 · 2.5배), 나쁜 효과는 안 세짐 (A10).
        /// 진화 목록이 비어 있으면 늘 1 (지금까지와 같음).
        /// </summary>
        public float ScaleFor(AdjacencyRule rule, ModuleData target, ModuleData neighbor)
        {
            if (rule == null || _rules == null)
                return 1f;
            if (rule.Effect == AdjacencyEffect.Housing && target != null && _rules.TryGetProfile(target, out _) && target.HousingCapacity > 0)
                return Mathf.Max(0f, target.HousingCapacity * _rules.EvolvedHousingRatio);
            return IsBeneficial(rule, rule.ValuePerNeighbor) ? _rules.StageMultiplier(neighbor) : 1f;
        }

        /// <summary>배율이 큰 이웃부터 stacks개의 평균 (중첩 상한 · 면제가 있으면 센 이웃이 먼저 셈).</summary>
        private static float TopAverage(List<float> scales, int stacks)
        {
            if (stacks <= 0 || scales.Count == 0)
                return 1f;
            bool same = true;
            for (int i = 1; i < scales.Count && same; i++)
                same = Mathf.Approximately(scales[i], scales[0]);
            if (same)
                return scales[0];
            scales.Sort((a, b) => b.CompareTo(a));
            float sum = 0f;
            int n = Math.Min(stacks, scales.Count);
            for (int i = 0; i < n; i++)
                sum += scales[i];
            return sum / n;
        }

        public float GetProductionMultiplier(ModuleInstance module) => Multiplier(module, AdjacencyEffect.Production);

        public float GetConsumptionMultiplier(ModuleInstance module) => Multiplier(module, AdjacencyEffect.Consumption);

        /// <summary>수용 인구 가감 (정수로 반올림, 모듈 기본 수용 인구 아래로는 내려가지 않게 호출자가 처리).</summary>
        public int GetHousingBonus(ModuleInstance module) => Mathf.RoundToInt(Addend(module, AdjacencyEffect.Housing));

        /// <summary>CONNECT A14-2: 배율형 효과 (1 + 합, 규칙 묶음의 범위로 자름). 효과가 없으면 1.</summary>
        public float Multiplier(ModuleInstance module, AdjacencyEffect effect)
            => module != null && _cache.TryGetValue(module, out var c) ? ClampMultiplier(1f + c.Sum[(int)effect]) : 1f;

        /// <summary>CONNECT A14-2: 더하는 효과의 합 (수용 · 승객 · 연구 속도). 효과가 없으면 0.</summary>
        public float Addend(ModuleInstance module, AdjacencyEffect effect)
            => module != null && _cache.TryGetValue(module, out var c) ? c.Sum[(int)effect] : 0f;

        /// <summary>그 효과의 값 — 더하는 효과는 합, 나머지는 배율 (시스템 조회용).</summary>
        public float Value(ModuleInstance module, AdjacencyEffect effect)
            => AdjacencyEffects.IsAdditive(effect) ? Addend(module, effect) : Multiplier(module, effect);

        public IReadOnlyList<AppliedAdjacency> GetApplied(ModuleInstance module)
            => _cache.TryGetValue(module, out var c) ? c.Applied : (IReadOnlyList<AppliedAdjacency>)Array.Empty<AppliedAdjacency>();

        /// <summary>
        /// 배치 미리보기: 새 모듈 자신에게 적용될 효과(self)와, 새 모듈 때문에 이웃에게 새로 생길 효과 설명(neighborLines).
        /// </summary>
        public void Preview(StationGrid grid, ModuleData data, Vector3Int origin, int rotation,
            List<AppliedAdjacency> self, List<string> neighborLines)
        {
            Preview(grid, data, origin, rotation, self, _previewScratch);
            neighborLines.Clear();
            foreach (var p in _previewScratch)
                neighborLines.Add($"{p.Module.Data.DisplayName} {Describe(p.Rule, p.Module.Data, p.AddedStacks, p.Boost)}");
        }

        private readonly List<NeighborAdjacencyPreview> _previewScratch = new List<NeighborAdjacencyPreview>();

        /// <summary>배치 미리보기 (구조체 버전): 이웃 효과를 모듈·규칙 단위로 돌려준다 (7-3 모듈 위 아이콘 표시).</summary>
        public void Preview(StationGrid grid, ModuleData data, Vector3Int origin, int rotation,
            List<AppliedAdjacency> self, List<NeighborAdjacencyPreview> neighborEffects)
        {
            self.Clear();
            neighborEffects.Clear();
            if (!HasRules || data == null)
                return;

            var cells = StationGrid.ResolveCells(data.CellOffsets, origin, rotation);
            _neighbors.Clear();
            foreach (var cell in cells)
            {
                foreach (var dir in GridDirections.Faces)
                {
                    var n = cell + dir;
                    if (Array.IndexOf(cells, n) >= 0 || !grid.TryGetModule(n, out var other))
                        continue;
                    if (!_neighbors.Contains(other))
                        _neighbors.Add(other);
                }
            }
            AddRelayed(grid, null, _neighbors); // 12-5 허브 옆에 놓으면 허브 건너편 모듈도 이웃
            _neighborData.Clear();
            foreach (var n in _neighbors)
                _neighborData.Add(n.Data);
            Evaluate(data, _neighborData, self);

            // 이웃 쪽: 이웃을 대상으로 하고 새 모듈을 이웃으로 인정하는 규칙 (중첩 여유가 있을 때만)
            foreach (var neighbor in _neighbors)
            {
                if (neighbor.Data == null)
                    continue;
                foreach (var rule in _rules.Rules)
                {
                    if (rule.Effect == AdjacencyEffect.InnerOnly || !_rules.Applies(rule, neighbor.Data) || !_rules.Matches(rule, neighbor.Data, data))
                        continue;
                    int current = 0;
                    foreach (var a in GetApplied(neighbor))
                    {
                        if (a.Rule == rule)
                            current = a.Stacks;
                    }
                    grid.GetNeighborModules(neighbor, _scratchNeighbors);
                    int matching = 0;
                    foreach (var n in _scratchNeighbors)
                    {
                        if (n.Data != null && _rules.Matches(rule, neighbor.Data, n.Data))
                            matching++;
                    }
                    int after = Math.Min(rule.MaxStacks, Math.Max(0, matching + 1 - rule.FreeNeighbors));
                    if (after > current)
                        neighborEffects.Add(new NeighborAdjacencyPreview
                        {
                            Module = neighbor, Rule = rule, AddedStacks = after - current, Boost = BoostFor(rule),
                            Scale = ScaleFor(rule, neighbor.Data, data), // 새 모듈이 주는 쪽
                        });
                }
            }
        }

        private readonly List<ModuleInstance> _scratchNeighbors = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _innerNeighbors = new List<ModuleInstance>();

        /// <summary>
        /// CONNECT A5 안쪽 얼굴 (3번 ④ V2): module 방의 이웃(허브 건너편 포함)과 맺은 관계 가운데 안쪽 얼굴이 있거나 벌칙인 것 — 이웃 방마다 하나씩.
        /// 그늘처럼 이웃을 가리지 않는 관계는 뺌 (사고와 무관).
        /// </summary>
        public void InnerFor(StationGrid grid, ModuleInstance module, List<InnerHit> hits)
        {
            hits.Clear();
            if (!HasRules || grid == null || module?.Data == null)
                return;
            grid.GetNeighborModules(module, _innerNeighbors);
            AddRelayed(grid, module, _innerNeighbors);
            foreach (var rule in _rules.Rules)
            {
                if (rule.AnyNeighbor || !_rules.Applies(rule, module.Data))
                    continue;
                bool bad = rule.Effect != AdjacencyEffect.InnerOnly && !IsBeneficial(rule, rule.ValuePerNeighbor);
                if (rule.Inner == InnerFace.None && !bad)
                    continue;
                foreach (var n in _innerNeighbors)
                {
                    if (n.Data != null && _rules.Matches(rule, module.Data, n.Data))
                        hits.Add(new InnerHit { Rule = rule, Neighbor = n, Face = rule.Inner, Bad = bad });
                }
            }
        }

        /// <summary>이 모듈이 받을 수 있는 그 안쪽 얼굴의 관계 (없으면 null) — "옆에 ○○가 있었다면" 한 줄.</summary>
        public AdjacencyRule FindInnerRule(ModuleData target, InnerFace face)
        {
            if (!HasRules || target == null || face == InnerFace.None)
                return null;
            foreach (var rule in _rules.Rules)
            {
                if ((rule.Inner & face) != 0 && !rule.AnyNeighbor && _rules.Applies(rule, target))
                    return rule;
            }
            return null;
        }

        /// <summary>그 관계의 이웃을 사람이 읽는 이름으로 ("정비(정비 베이)", 모듈이면 모듈 이름).</summary>
        public static string NeighborLabel(AdjacencyRule rule)
            => rule == null ? "-" : rule.Neighbor != null ? rule.NeighborName : Tagged(rule.NeighborTag);

        /// <summary>적용 중인 효과 설명 (연구 보정 포함).</summary>
        public static string Describe(AppliedAdjacency applied) => Describe(applied.Rule, applied.Target ?? applied.Rule.Target, applied.Stacks, applied.Boost);

        /// <summary>"물 소비 -25%" 같은 짧은 설명 (대상 = 규칙의 대상 모듈). boost = 연구로 더해진 이웃당 값.</summary>
        public static string Describe(AdjacencyRule rule, int stacks, float boost = 0f) => Describe(rule, rule.Target, stacks, boost);

        /// <summary>"물 소비 -25%" 같은 짧은 설명. target = 효과를 받는 모듈 종류 (태그로 정한 규칙 — 자원 이름을 여기서 고름).</summary>
        public static string Describe(AdjacencyRule rule, ModuleData target, int stacks, float boost = 0f)
        {
            float total = (rule.ValuePerNeighbor + boost) * stacks;
            target = target ?? rule.Target;
            string what;
            switch (rule.Effect)
            {
                case AdjacencyEffect.Production: what = ProductionName(target); break;
                case AdjacencyEffect.Consumption: what = ConsumptionName(target); break;
                default: what = AdjacencyEffects.Name(rule.Effect); break;
            }
            string amount = ShortValue(rule, total);
            string label = string.IsNullOrEmpty(rule.Label) ? "" : $" ({rule.Label})";
            return $"{what} {amount}{label}";
        }

        /// <summary>건설 메뉴 툴팁용: 이 모듈이 대상이거나 이웃으로 영향을 주는 규칙 설명.</summary>
        public void DescribeRulesFor(ModuleData data, List<string> lines)
        {
            lines.Clear();
            if (!HasRules || data == null)
                return;
            foreach (var rule in _rules.Rules)
            {
                int side = SideOf(rule, data);
                if (side == 1)
                {
                    string who = !rule.AnyNeighbor ? (rule.Neighbor == null ? Tagged(rule.NeighborTag) : rule.NeighborName)
                        : rule.ExcludeSameType ? $"{data.DisplayName} 외 모든 모듈" : "모든 모듈";
                    string free = rule.FreeNeighbors > 0 ? $", {rule.FreeNeighbors}개 면제" : "";
                    string inner = rule.Inner != InnerFace.None ? $" · 안: {AdjacencyEffects.InnerText(rule.Inner)}" : "";
                    lines.Add(rule.Effect == AdjacencyEffect.InnerOnly
                        ? $"{who} 옆: 안: {AdjacencyEffects.InnerText(rule.Inner)}"
                        : $"{who} 옆: {Describe(rule, data, 1, BoostFor(rule))} / 개 (최대 {rule.MaxStacks}회{free}){inner}");
                }
                else if (side == 2)
                {
                    string what = rule.Effect == AdjacencyEffect.InnerOnly ? "" : Describe(rule, rule.Target, 1, BoostFor(rule));
                    string inner = rule.Inner != InnerFace.None ? $"{(what.Length > 0 ? " · " : "")}안: {AdjacencyEffects.InnerText(rule.Inner)}" : "";
                    lines.Add(rule.AnyTarget
                        ? $"옆 모듈마다 {what}{inner}"
                        : $"{(rule.Target == null ? Tagged(rule.TargetTag) : rule.TargetName)} 옆에 두면 그 모듈 {what}{inner}");
                }
            }
        }

        /// <summary>
        /// 그 규칙이 이 모듈 설명에 어느 쪽으로 붙는지 (<see cref="DescribeRulesFor"/> · <see cref="DescribeRuleChipsFor"/> 공용):
        /// 1 = 이 모듈이 받는 규칙, 2 = 이 모듈이 이웃으로 주는 규칙, 0 = 붙지 않음.
        /// 모든 모듈 규칙은 이웃 쪽 줄로만 (모든 모듈 설명에 같은 줄이 붙지 않게).
        /// </summary>
        private int SideOf(AdjacencyRule rule, ModuleData data)
        {
            if (_rules.Applies(rule, data) && !rule.AnyTarget)
                return 1;
            if (!rule.AnyNeighbor && _rules.CouldNeighbor(rule, data) && (rule.Target != null || rule.TargetTag != null || rule.AnyTarget))
                return 2;
            return 0;
        }

        private readonly List<string> _chipScratch = new List<string>();

        /// <summary>
        /// 건설 메뉴 툴팁 아이콘판 (피드백 "글이 너무 많다" 2026-11-29 — <see cref="DescribeRulesFor"/>와 같은 규칙 · 같은 순서):
        /// 받는 효과 = "{수용} -1 ← 소음원 (최대 3)", 주는 효과 = "{산소} +15% → 산소 생성기", 안쪽 얼굴은 칩으로 뒤에.
        /// 태그는 이름만 (모듈 나열 없음), 값은 이웃 하나당 (연구 반영). 나쁜 효과 · 얼굴은 warning 아이콘 (색이 아니라 모양).
        /// </summary>
        public void DescribeRuleChipsFor(ModuleData data, List<string> lines)
        {
            lines.Clear();
            if (!HasRules || data == null)
                return;
            foreach (var rule in _rules.Rules)
            {
                int side = SideOf(rule, data);
                if (side == 0)
                    continue;
                _chipScratch.Clear();
                if (rule.Effect != AdjacencyEffect.InnerOnly)
                    _chipScratch.Add(Chip(rule, side == 1 ? data : rule.Target, rule.ValuePerNeighbor + BoostFor(rule)));
                InnerChips(rule.Inner, _chipScratch);
                string chips = string.Join("  ", _chipScratch);
                if (side == 2)
                {
                    lines.Add($"{chips} → {(rule.AnyTarget ? "옆 모듈" : rule.TargetName)}");
                    continue;
                }
                string who = !rule.AnyNeighbor ? rule.NeighborName : rule.ExcludeSameType ? "다른 종류" : "모든 모듈";
                string limit = "";
                if (rule.Effect != AdjacencyEffect.InnerOnly)
                {
                    if (rule.MaxStacks > 1)
                        limit = $"최대 {rule.MaxStacks}";
                    if (rule.FreeNeighbors > 0)
                        limit += $"{(limit.Length > 0 ? " · " : "")}{rule.FreeNeighbors}개 면제";
                }
                lines.Add($"{chips} ← {who}{(limit.Length > 0 ? $" ({limit})" : "")}");
            }
        }

        /// <summary>
        /// 효과 칩 "{아이콘} +15%" (방 안 상태 화면 · 건설 메뉴 툴팁, 2026-11-29): 자원 효과 = 자원 아이콘 (자원을 모르면 생산 아이콘), 나머지 = 효과 아이콘
        /// (<see cref="AdjacencyEffects.IconName"/>). 나쁜 효과는 앞에 warning 아이콘 (색이 아니라 모양 — 색약).
        /// </summary>
        public static string Chip(AppliedAdjacency applied) => Chip(applied.Rule, applied.Target ?? applied.Rule.Target, applied.Total);

        /// <inheritdoc cref="Chip(AppliedAdjacency)"/>
        public static string Chip(AdjacencyRule rule, ModuleData target, float total)
        {
            var resource = EffectResource(rule, target);
            string icon = resource.HasValue ? HudTheme.Icon(resource.Value)
                : HudTheme.Icon(rule.Effect == AdjacencyEffect.Production || rule.Effect == AdjacencyEffect.Consumption ? "production" : AdjacencyEffects.IconName(rule.Effect));
            string chip = icon + " " + ShortValue(rule, total);
            return IsBeneficial(rule, total) ? chip : HudTheme.Icon("warning") + chip;
        }

        /// <summary>
        /// 안쪽 얼굴 칩 ("{화재} 불길 2") — 얼굴마다 하나 (<see cref="AdjacencyEffects.InnerText"/>와 같은 순서), 나쁜 이웃 얼굴(<see cref="AdjacencyEffects.BadInner"/>)은
        /// 앞에 warning 아이콘. 아이콘 = 그 사고 아이콘 (누출 · 화재 · 차단기 · 환기), 부탁 = 만족도, 현장 수리 = 수리, 가져다주기 = 상자.
        /// </summary>
        public static void InnerChips(InnerFace face, List<string> chips)
        {
            if (face == InnerFace.None)
                return;
            void Add(InnerFace f, string icon, string text)
            {
                if ((face & f) == 0)
                    return;
                string chip = HudTheme.Icon(icon) + " " + text;
                chips.Add((AdjacencyEffects.BadInner & f) != 0 && icon != "warning" ? HudTheme.Icon("warning") + chip : chip);
            }
            Add(InnerFace.LeakNeighborValve, "inc_leak", "밸브 +1");       // 누출 때 옆방에서도 잠금 · 물 회수
            Add(InnerFace.FireDoorExtinguisher, "inc_fire", "소화기 +1");  // 화재 때 문 옆 소화기 하나 더
            Add(InnerFace.FireTwoFlames, "inc_fire", "불길 2");           // 화재 때 불길 두 곳 · 시간 짧음
            Add(InnerFace.BreakerOneSwitch, "inc_breaker", "스위치 1");    // 차단기 때 스위치 하나만
            Add(InnerFace.BreakerForgiving, "inc_breaker", "힌트");        // 차단기 때 틀려도 처음으로 안 돌아감
            Add(InnerFace.BreakerBacked, "inc_breaker", "손실 0");         // 차단기를 놓쳐도 손실 없음
            Add(InnerFace.FilterEasy, "inc_filter", "간단");               // 환기 경보 때 필터 교체 없이 환기구만
            Add(InnerFace.FilterTwo, "inc_filter", "필터 2");              // 환기 경보 때 필터 두 장
            Add(InnerFace.FilterFrequent, "inc_filter", "잦음");           // 환기 경보가 잦음
            Add(InnerFace.FilterRadiation, "inc_filter", "방사선");        // 방사선 경보
            Add(InnerFace.MissNoMood, "satisfaction", "손실 0");           // 놓친 사고의 만족도 손실 막음
            Add(InnerFace.MissNoLoss, "shield", "대신 처리");              // 놓친 사고를 대신 처리
            Add(InnerFace.MissHalf, "shield", "손실 1/2");                 // 놓친 사고 손실 절반
            Add(InnerFace.NoSpread, "adj_crack", "번짐 0");                // 놓친 사고가 번지지 않음
            Add(InnerFace.RepairQuick, "repair", "빨리");                  // 현장 수리 빨리 (F 짧게)
            Add(InnerFace.RepairFewer, "repair", "지점 -1");               // 현장 수리 손상 지점 하나 적게
            Add(InnerFace.FetchNearby, "adj_cargo", "옆방");               // 가져다주기 물건이 바로 옆방에
            Add(InnerFace.FetchHere, "adj_cargo", "이 방");                // 가져다주기 물건을 이 방에서 바로
            Add(InnerFace.TalkBonus, "satisfaction", "말동무 ↑");          // 말동무 보상 ↑
            Add(InnerFace.RequestLight, "satisfaction", "가볍게");         // 부탁이 가벼움
            Add(InnerFace.RequestBonus, "satisfaction", "↑");              // 부탁 보상 ↑
            Add(InnerFace.RequestPenalty, "satisfaction", "↓");            // 부탁 보상 ↓
            Add(InnerFace.NoiseComplaint, "warning", "민원");              // 소음 민원
            Add(InnerFace.MapAlerts, "need_admin", "지도");                // 관제소 지도에 사고 · 부탁 방 표시
        }

        /// <summary>태그 이름 + 해당 모듈 ("소음원(채굴 도킹 · 제련소 · 방어 포탑)") — 태그만으로는 어떤 모듈인지 모름 (CONNECT A14-8 읽히게).</summary>
        public static string Tagged(AdjacencyTag tag)
        {
            if (tag == null)
                return "-";
            string members = tag.Members;
            return string.IsNullOrEmpty(members) ? tag.DisplayName : $"{tag.DisplayName}({members})";
        }

        /// <summary>좋은 효과인지 (생산 +, 소비 −, 수용 인구 + … 작을수록 좋은 효과는 −). 색 구분용.</summary>
        public static bool IsBeneficial(AdjacencyRule rule, float total)
            => AdjacencyEffects.LowerIsBetter(rule.Effect) ? total < 0f : total >= 0f;

        /// <summary>"+15%" / "-2" 같은 수치만 (7-3 아이콘 옆).</summary>
        public static string ShortValue(AdjacencyRule rule, float total)
            => AdjacencyEffects.IsPercent(rule.Effect) ? (total * 100f).ToString("+0;-0") + "%" : total.ToString("+0;-0");

        /// <summary>효과가 걸리는 자원 (아이콘 선택용). 수용 인구면 null.</summary>
        public static ResourceType? EffectResource(AdjacencyRule rule, ModuleData target = null)
        {
            target = target ?? rule.Target;
            if (target == null || (rule.Effect != AdjacencyEffect.Production && rule.Effect != AdjacencyEffect.Consumption))
                return null; // 수용 · CONNECT A14-2 새 효과는 자원 아이콘이 아니라 효과 모양 (AdjacencyEffects.IconName)
            var list = rule.Effect == AdjacencyEffect.Production ? target.Production : target.Consumption;
            foreach (var a in list)
            {
                if (a.Amount > 0f && (rule.Effect == AdjacencyEffect.Production || a.Type != ResourceType.Power))
                    return a.Type;
            }
            return null;
        }

        public static string DescribeAll(IReadOnlyList<AppliedAdjacency> applied)
        {
            var sb = new StringBuilder();
            foreach (var a in applied)
            {
                if (sb.Length > 0)
                    sb.Append(", ");
                sb.Append(Describe(a));
            }
            return sb.ToString();
        }

        private float ClampMultiplier(float value)
        {
            return Mathf.Clamp(value, _rules.MinMultiplier, _rules.MaxMultiplier);
        }

        private static void Accumulate(Cached cached, AppliedAdjacency a)
        {
            int i = (int)a.Rule.Effect;
            if (i >= 0 && i < cached.Sum.Length)
                cached.Sum[i] += a.Total;
        }

        private static string ProductionName(ModuleData target)
        {
            if (target != null)
            {
                foreach (var p in target.Production)
                {
                    if (p.Amount > 0f)
                        return p.Type == ResourceType.Power ? "발전" : p.Type.DisplayName() + " 생산";
                }
            }
            return "생산";
        }

        private static string ConsumptionName(ModuleData target)
        {
            if (target != null)
            {
                foreach (var c in target.Consumption)
                {
                    if (c.Type != ResourceType.Power && c.Amount > 0f)
                        return c.Type.DisplayName() + " 소비";
                }
            }
            return "소비";
        }
    }
}
