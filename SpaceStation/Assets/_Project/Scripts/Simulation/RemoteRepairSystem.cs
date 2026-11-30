using System;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>원격 현장 수리를 지금 할 수 있는지 (판정) · 한 결과 (명령) — 연구 화면 ⑩-6.</summary>
    public enum RemoteRepairStatus
    {
        /// <summary>지금 할 수 있음 (판정 <see cref="RemoteRepairSystem.Check"/>).</summary>
        Ready,
        /// <summary>했음 = 1인칭 현장 수리 완료와 같은 결과 (명령 <see cref="RemoteRepairSystem.TryRepair"/>).</summary>
        Done,
        /// <summary>현장 교범을 익히지 않았거나 이 판에 없음 (단추 없음).</summary>
        Locked,
        /// <summary>파손된 모듈이 아님.</summary>
        NotDamaged,
        /// <summary>다시 쓰기까지 기다리는 중.</summary>
        CoolingDown,
        /// <summary>현장 수리 비용이 모자람 (무료 수리권 없음 · 수리비를 아직 내지 않은 모듈).</summary>
        InsufficientResources,
    }

    /// <summary>
    /// 연구 화면 ⑩-6 원격 현장 수리 (docs/DESIGN_research_screen.md 2-6 "원격 현장 수리 | 없음 (1인칭 현장 수리가 기본) | 현장 교범", 2026-11-30):
    /// 현장 교범 (<see cref="ResearchEffects.RemoteFieldRepair"/>, 해 봄형 연계라 익히면 늘 켜짐)을 마치면 바깥 (정거장 보기)에서 파손 모듈을 골라
    /// 1인칭 현장 수리 완료와 같은 결과 — <see cref="StationSimulation.TryFieldRepair"/>와 같은 길 (현장 수리 비용 = 수리비 × 현장 비율 · 무료 수리권 먼저 ·
    /// 이미 수리비를 낸 대기 · 수리 중은 추가 비용 없음 · 수리 슬롯 · 시간 없이 바로 복구). 다른 점 둘:
    /// - 다시 쓰기까지 판 데이터 초 (<see cref="ResearchExpansionConfig.RemoteRepairCooldown"/>, 기본 90 — 게임 시간이라 일시 정지 · 배속을 따름).
    /// - 해 봄 기록 (<see cref="ExperienceKeys.FieldRepair"/>)은 남기지 않음 — 1인칭으로 해 본 것만 "해 봄".
    /// 세이브: 다시 쓰기까지 남은 초 — 기다리는 중일 때만 칸 (쓴 적이 없거나 다 기다렸으면 null = 전과 같은 세이브). 옛 세이브 = 바로 쓸 수 있음.
    /// 공통 코드 (main): 연구 확장 설정이 있는 판에만 붙음 (<see cref="StationSimulation.RemoteRepair"/>). 판정 · 명령만 — 단추는 모듈 정보 창 (UI SelectionActionsPanel).
    /// </summary>
    public sealed class RemoteRepairSystem : StationSystem
    {
        public const string SystemKey = "remote-repair";

        private float _cooldownLeft;

        public override string Key => SystemKey;

        /// <summary>현장 교범을 익혀 원격 현장 수리를 쓸 수 있는지 (쓸 수 있는 때는 <see cref="Check"/>).</summary>
        public bool Unlocked => Sim != null && Sim.Effects.RemoteFieldRepair;

        /// <summary>한 번 쓴 뒤 다시 쓰기까지 (초, 판 데이터 — 0 = 기다림 없음).</summary>
        public float CooldownSeconds
        {
            get
            {
                var config = Sim != null && Sim.ResearchExpansion != null ? Sim.ResearchExpansion.Config : null;
                return config != null ? config.RemoteRepairCooldown : 0f;
            }
        }

        /// <summary>다시 쓰기까지 남은 초 (0 = 바로 쓸 수 있음).</summary>
        public float CooldownLeft => _cooldownLeft;

        /// <summary>지금 그 모듈에 원격 현장 수리를 할 수 있는지 (바꾸는 것 없음 — 단추 · 카드가 매번 읽음). 막는 까닭 차례 = 연구 · 파손 · 기다림 · 비용.</summary>
        public RemoteRepairStatus Check(ModuleInstance module)
        {
            if (!Unlocked)
                return RemoteRepairStatus.Locked;
            if (module == null || !Sim.Damage.IsDamaged(module))
                return RemoteRepairStatus.NotDamaged;
            if (_cooldownLeft > 0f)
                return RemoteRepairStatus.CoolingDown;
            if (!Sim.FieldRepairUsesFreeRepair(module) && !Sim.Resources.CanAfford(Sim.GetFieldRepairCost(module)))
                return RemoteRepairStatus.InsufficientResources;
            return RemoteRepairStatus.Ready;
        }

        /// <summary>
        /// 원격 현장 수리: 할 수 있으면 현장 수리 완료와 같은 결과 (<see cref="StationSimulation.CompleteFieldRepair"/> — 해 봄 기록만 빼고) + 다시 쓰기 시간 시작 → <see cref="RemoteRepairStatus.Done"/>.
        /// 못 하면 아무것도 바꾸지 않고 까닭 (<see cref="Check"/>와 같은 값).
        /// </summary>
        public RemoteRepairStatus TryRepair(ModuleInstance module)
        {
            var status = Check(module);
            if (status != RemoteRepairStatus.Ready)
                return status;
            var result = Sim.CompleteFieldRepair(module, markExperience: false);
            if (result != RepairResult.Completed)
                return result == RepairResult.InsufficientResources ? RemoteRepairStatus.InsufficientResources : RemoteRepairStatus.NotDamaged;
            _cooldownLeft = CooldownSeconds;
            return RemoteRepairStatus.Done;
        }

        /// <summary>게임 시간만큼 다시 쓰기까지 줄임 (일시 정지면 틱이 없어 멈춤).</summary>
        public override void Tick(float dt)
        {
            if (_cooldownLeft > 0f && dt > 0f)
                _cooldownLeft = Math.Max(0f, _cooldownLeft - dt);
        }

        /// <summary>개발 메뉴: 다시 쓰기까지를 바로 0으로 (확인용).</summary>
        public void DevClearCooldown() => _cooldownLeft = 0f;

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            /// <summary>다시 쓰기까지 남은 초.</summary>
            public float Left;
        }

        /// <summary>기다리는 중일 때만 칸 (아니면 null = 전과 같은 세이브).</summary>
        public override string Capture(Func<ModuleInstance, int> indexOf)
            => _cooldownLeft > 0f ? JsonUtility.ToJson(new State { Left = _cooldownLeft }) : null;

        /// <summary>옛 세이브 · 칸 없음 = 바로 쓸 수 있음. 판 데이터 초보다 길면 그 초까지 (설정이 줄었을 때).</summary>
        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            _cooldownLeft = s != null ? Mathf.Clamp(s.Left, 0f, CooldownSeconds) : 0f;
        }
    }
}
