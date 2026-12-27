using System.IO;
using NUnit.Framework;
using UnityEditor;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Oyun kuralları asset'i: ekran sınıflarından taşınan değerler aynı mı ve asset
    /// sahneye bağlı mı.
    /// </summary>
    public class GameRulesAssetTests
    {
        private const string RulesPath = "Assets/_Project/Data/GameRules.asset";
        private const string ScenePath = "Assets/_Project/Scenes/SectorFlight.unity";

        private static GameRulesDefinition Load()
        {
            GameRulesDefinition rules = AssetDatabase.LoadAssetAtPath<GameRulesDefinition>(RulesPath);
            Assert.That(rules != null, Is.True, RulesPath + " bulunamadı");
            return rules;
        }

        [Test]
        public void Goal_IsThreeOpenings_SixStations_AndTenThousandCredits()
        {
            GameRulesDefinition rules = Load();
            Assert.That(rules.GoalStations, Is.EqualTo(6));
            Assert.That(rules.GoalEarnings, Is.EqualTo(10000));
            Assert.That(rules.GoalOpenedStations, Is.EqualTo(3));
        }

        [Test]
        public void Goal_NeedsFiveWrecks() => Assert.That(Load().GoalWrecks, Is.EqualTo(5));

        [Test]
        public void Asset_KeepsTheOldValues()
        {
            GameRulesDefinition rules = Load();
            float[] actual =
            {
                rules.StartingReputation, rules.StartingCredits, rules.UnitsPerMapUnit, rules.ShortcutHazard,
                rules.WreckChance(false), rules.WreckChance(true),
                rules.StormRouteCostFactor, rules.VipRewardFactor,
            };
            float[] expected = { 100f, 300f, 22f, 2.3f, 0.2f, 0.6f, 8f, 1.5f };
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void Tanker_SellsAPackAndAFullTank()
        {
            TankerPricing pricing = Load().TankerPricing;
            Assert.That(pricing.PackPrice, Is.EqualTo(300));
            Assert.That(pricing.PackFuel, Is.EqualTo(150f));
            Assert.That(pricing.FillPricePerUnit, Is.EqualTo(2f));
            Assert.That(pricing, Is.EqualTo(TankerPricing.Default));
        }

        [Test]
        public void HoseAndRouteNotice_KeepTheirTimes()
        {
            Assert.That(Load().HoseSeconds, Is.EqualTo(0.8f));
            Assert.That(Load().RouteNoticeSeconds, Is.EqualTo(1.4f));
            Assert.That(Load().Tanker.RefuelSeconds, Is.EqualTo(2f));
        }

        [Test]
        public void StormShow_MatchesTheDefaults() => Assert.That(Load().StormShow, Is.EqualTo(StormShowTuning.Default));

        [Test]
        public void RepairShow_MatchesTheDefaults_AndRepairItselfIsUnchanged()
        {
            Assert.That(Load().RepairShow, Is.EqualTo(RepairShowTuning.Default));
            Assert.That(Load().RepairSeconds, Is.EqualTo(5f), "Tamir süresi değişmemeli.");
        }

        [Test]
        public void StormAndVip_HoldTheApprovedValues()
        {
            WorldEventSettings settings = Load().ToWorldEvents();
            float[] storm =
            {
                settings.FirstStormDelay, settings.StormWarning, settings.StormDurationMin, settings.StormDuration, settings.StormGapMin,
                settings.StormGapMax, settings.StormRadius, settings.StormSpeed,
            };
            float[] vip = { settings.FirstVipDelay, settings.VipStay, settings.VipGapMin, settings.VipGapMax };
            Assert.That(storm, Is.EqualTo(new[] { 60f, 8f, 45f, 75f, 20f, 30f, 3f, 0.1f }));
            Assert.That(vip, Is.EqualTo(new[] { 30f, 90f, 60f, 120f }));
        }

        [Test]
        public void Scene_ReferencesTheRules()
        {
            string scene = File.ReadAllText(ScenePath);
            Assert.That(scene.Contains("rules: {fileID: 11400000, guid: " + AssetDatabase.AssetPathToGUID(RulesPath)), Is.True);
        }
    }
}
