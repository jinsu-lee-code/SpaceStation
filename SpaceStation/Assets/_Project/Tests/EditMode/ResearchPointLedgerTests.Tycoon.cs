using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.Tests
{
    /// <summary>연구 화면 ⑪-2 타이쿤판 자리: 등급 보상 (13-6 InteriorBonusSystem) · 중간 등급 (13-7 MidGradeSystem)이 제 출처로 기록되고 값은 예전 그대로.</summary>
    public partial class ResearchPointLedgerTests
    {
        [Test]
        public void TycoonRewards_GradeRewardAndMidGrade_Recorded()
        {
            var bonusConfig = Create<InteriorBonusConfig>();
            bonusConfig.Set(0f, 0.5f, new List<int> { 0, 1, 2 });
            var midConfig = Create<MidGradeConfig>();
            midConfig.Set(new List<MidGradeStep>
            {
                new MidGradeStep { DisplayName = "확장", Grade = 1, MinPopulation = 20, MinModules = 0, Modules = new List<ModuleData>(), ResearchPoints = 1 },
            });
            var (sim, _) = Sim();
            var ledger = new Ledger(sim.Supply);
            var bonus = InteriorBonusSystem.AttachTo(sim, bonusConfig);
            var mid = MidGradeSystem.AttachTo(sim, midConfig);
            sim.Progression.Evaluate(50, 0);
            Assert.AreEqual(1, sim.Progression.GradeIndex);
            bonus.Tick(1f);
            Assert.AreEqual(1, sim.Supply.ResearchPoints, "등급 1 첫 도달 = 1 (예전 SetCounts 값)");
            sim.Resources.SetPopulation(20);
            mid.Tick(1f);
            Assert.AreEqual(2, sim.Supply.ResearchPoints, "중간 단계 +1");
            Assert.AreEqual(1, ledger.Gained[(int)ResearchPointSource.GradeReward]);
            Assert.AreEqual(1, ledger.Gained[(int)ResearchPointSource.MidGrade]);
            bonus.Tick(1f);
            mid.Tick(1f);
            Assert.AreEqual(2, sim.Supply.ResearchPoints, "한 번만");
            Assert.AreEqual(2, ledger.Gained[(int)ResearchPointSource.GradeReward] + ledger.Gained[(int)ResearchPointSource.MidGrade]);
        }
    }
}
