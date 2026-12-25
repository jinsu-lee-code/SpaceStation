using System.IO;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.Save;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>합본(combined) 검수 빌드: 두 모드 데이터 · 체험용 저장 (사용자 2026-10-30).</summary>
    public class CombinedBuildTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ss_combined_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_dir, "src"));
            Directory.CreateDirectory(Path.Combine(_dir, "dst"));
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.Directory = null;
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }

        /// <summary>
        /// 2026-12-25: 타이쿤판 진화 태그 표가 공통 모듈 데이터에 붙음 → 캠페인 규칙 묶음은 진화 모듈의 태그를 보지 않음 (서사판 = 진화 모듈 태그 없음).
        /// 엔드리스 묶음은 그대로 봄.
        /// </summary>
        [Test]
        public void CampaignRules_IgnoreEvolvedTags_EndlessRulesDoNot()
        {
            var shared = AssetDatabase.LoadAssetAtPath<AdjacencyRuleSet>("Assets/_Project/Data/AdjacencyRules.asset");
            var campaign = AssetDatabase.LoadAssetAtPath<AdjacencyRuleSet>("Assets/_Project/Data/Campaign/AdjacencyRules_Campaign.asset");
            Assert.IsNotNull(shared);
            Assert.IsNotNull(campaign);
            Assert.AreEqual(0, shared.IgnoreTagsOf.Count, "엔드리스 묶음은 모두 봄");
            int tagged = 0, endlessHits = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:ModuleData", new[] { "Assets/_Project/Data/Modules/Evolved" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ModuleData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data.AdjacencyTags.Count == 0)
                    continue;
                tagged++;
                foreach (var rule in campaign.Rules)
                {
                    if (rule.TargetTag != null)
                        Assert.IsFalse(campaign.Applies(rule, data), $"캠페인 대상: {data.name} · {rule.Label}");
                    if (rule.NeighborTag != null)
                        Assert.IsFalse(campaign.CouldNeighbor(rule, data), $"캠페인 이웃: {data.name} · {rule.Label}");
                }
                foreach (var rule in shared.Rules)
                    if ((rule.TargetTag != null && shared.Applies(rule, data)) || (rule.NeighborTag != null && shared.CouldNeighbor(rule, data)))
                        endlessHits++;
            }
            Assert.Greater(tagged, 40, "진화 태그 표가 들어 있음");
            Assert.Greater(endlessHits, 0, "엔드리스는 진화 태그 관계가 걸림");
            var farm = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Farm.asset");
            Assert.IsFalse(campaign.IgnoresTags(farm), "기본 모듈 태그는 캠페인도 봄");
        }

        [Test]
        public void Seed_UsesSameSlotWhenEmpty_WithThumbnail()
        {
            string src = Path.Combine(_dir, "src"), dst = Path.Combine(_dir, "dst");
            File.WriteAllText(Path.Combine(src, "slot1.json"), "demo1");
            File.WriteAllText(Path.Combine(src, "slot1.png"), "png1");

            Assert.AreEqual(1, DemoSaveSeeder.Seed(src, dst));
            Assert.AreEqual("demo1", File.ReadAllText(Path.Combine(dst, "slot1.json")));
            Assert.AreEqual("png1", File.ReadAllText(Path.Combine(dst, "slot1.png")));
            Assert.AreEqual(0, DemoSaveSeeder.Seed(Path.Combine(_dir, "none"), dst), "원본 폴더가 없으면 0");
        }

        [Test]
        public void Seed_OccupiedSlot_GoesToFirstEmptyManualSlot_NeverOverwrites()
        {
            string src = Path.Combine(_dir, "src"), dst = Path.Combine(_dir, "dst");
            File.WriteAllText(Path.Combine(src, "slot1.json"), "demo1");
            File.WriteAllText(Path.Combine(dst, "slot1.json"), "mine1");   // 예전 빌드 저장이 남은 PC

            Assert.AreEqual(1, DemoSaveSeeder.Seed(src, dst));
            Assert.AreEqual("mine1", File.ReadAllText(Path.Combine(dst, "slot1.json")), "있는 저장은 그대로");
            Assert.AreEqual("demo1", File.ReadAllText(Path.Combine(dst, "slot2.json")), "비어 있는 첫 수동 슬롯");

            File.WriteAllText(Path.Combine(dst, "slot3.json"), "mine3");
            Assert.AreEqual(0, DemoSaveSeeder.Seed(src, dst), "수동 슬롯이 다 차면 넣지 않음 (읽을 수 있거나 알 수 없는 저장)");
            Assert.AreEqual("mine3", File.ReadAllText(Path.Combine(dst, "slot3.json")));
        }

        [Test]
        public void Seed_AllSlotsFull_ReplacesOutdatedSave_KeepsItAside()
        {
            string src = Path.Combine(_dir, "src"), dst = Path.Combine(_dir, "dst");
            File.WriteAllText(Path.Combine(src, "slot1.json"), "demo1");
            File.WriteAllText(Path.Combine(dst, "slot1.json"), "{\"Version\":2}");   // 지금 버전 = 그대로
            File.WriteAllText(Path.Combine(dst, "slot2.json"), "{\"Version\":1}");   // 이전 버전 (불러올 수 없음)
            File.WriteAllText(Path.Combine(dst, "slot2.png"), "oldpng");
            File.WriteAllText(Path.Combine(dst, "slot3.json"), "{\"Version\":1}");

            Assert.AreEqual(1, DemoSaveSeeder.Seed(src, dst));
            Assert.AreEqual("{\"Version\":2}", File.ReadAllText(Path.Combine(dst, "slot1.json")));
            Assert.AreEqual("demo1", File.ReadAllText(Path.Combine(dst, "slot2.json")), "첫 이전 버전 자리");
            Assert.AreEqual("{\"Version\":1}", File.ReadAllText(Path.Combine(dst, "slot2.old.json")), "예전 저장은 옆으로 남김");
            Assert.AreEqual("oldpng", File.ReadAllText(Path.Combine(dst, "slot2.old.png")));
            Assert.IsFalse(File.Exists(Path.Combine(dst, "slot2.png")), "예전 썸네일이 체험용 저장에 붙지 않음");
            Assert.AreEqual("{\"Version\":1}", File.ReadAllText(Path.Combine(dst, "slot3.json")));
        }

        [Test]
        public void DemoSave_InStreamingAssets_IsReadableEndless()
        {
            SaveService.Directory = Path.Combine(Application.streamingAssetsPath, "DemoSaves");
            Assert.AreEqual(SaveSlotStatus.Ok, SaveService.TryRead("slot1", out var file));
            Assert.AreEqual("endless", file.Meta.Mode);
            Assert.AreEqual(529, file.Meta.Population);
            Assert.IsNotNull(file.Station);
        }

        [Test]
        public void ModeAssets_HaveStableIds()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<GameModeData>("Assets/_Project/Data/Modes/GM_Campaign.asset");
            var endless = AssetDatabase.LoadAssetAtPath<GameModeData>("Assets/_Project/Data/Modes/GM_Endless.asset");
            Assert.IsNotNull(campaign);
            Assert.IsNotNull(endless);
            Assert.AreEqual(Simulation.SimulationHost.CampaignModeId, campaign.Id);
            Assert.AreEqual("endless", endless.Id);
            Assert.IsNotNull(campaign.FixedDifficulty, "캠페인 = 난이도 하나");
            Assert.IsNull(endless.FixedDifficulty, "엔드리스 = 이지 · 노멀 · 하드");
        }
    }
}
