using System;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 14-7c 추모관 (사용자 결정 2026-11-30, REDESIGN M1 '추모 공간'): 추모관을 처음 지으면 한 번 코어 축을 움직임 (<see cref="ChapterConfig.MemorialShifts"/> — 기억 쪽 작게, 상징)
    /// + 코어 혼잣말 한 줄. 안의 이름 벽 · 꺼지지 않는 등은 내부 쪽 (<c>Interior.MemorialRoom</c>)이 떠난 주민 기록 (<see cref="ExileSystem.Departed"/>)으로 채움.
    /// 서사판 전용 — 게임 호스트가 장 설정에 추모관이 있을 때 붙임.
    /// 불러오기: 모듈이 다시 놓일 때 축을 또 움직이지 않게, 놓임은 표시만 하고 틱에서 처리 (복원은 그 전에 '이미 움직임'을 되돌려 놓음).
    /// </summary>
    public sealed class MemorialSystem : StationSystem
    {
        public const string SystemKey = "memorial";

        private readonly ChapterConfig _config;
        private bool _shifted;
        private bool _pending;

        public MemorialSystem(ChapterConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public override string Key => SystemKey;

        /// <summary>처음 지어 코어 축을 이미 움직였는지.</summary>
        public bool Shifted => _shifted;

        protected override void OnAttached() => Sim.Grid.ModulePlaced += HandlePlaced;

        private void HandlePlaced(ModuleInstance module)
        {
            if (!_shifted && module != null && module.Data != null && module.Data == _config.MemorialModule)
                _pending = true;
        }

        public override void Tick(float dt)
        {
            if (!_pending || _shifted)
                return;
            _pending = false;
            _shifted = true;
            var core = Sim.GetSystem<CorePersonalitySystem>();
            if (core == null)
                return;
            core.Apply(_config.MemorialShifts, "추모관");
            string line = core.SayAndLog("memorial.built", "추모관을 지었다. 떠난 이들의 이름을 이곳에 남긴다.");
            if (!string.IsNullOrEmpty(line))
                Sim.Report("코어 · " + line, true);
        }

        [Serializable]
        private sealed class State
        {
            public bool Shifted;
        }

        public override string Capture(Func<ModuleInstance, int> indexOf) => JsonUtility.ToJson(new State { Shifted = _shifted });

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            _shifted = s != null && s.Shifted;
            _pending = false; // 복원하며 다시 놓인 추모관은 새로 지은 것이 아님
        }
    }
}
