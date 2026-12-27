using System.IO;
using NUnit.Framework;
using UnityEditor;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Dalga asset'leri: koddan taşınan değerler aynı mı, sahneye bağlı mı ve
    /// yağmur yoğunluğu asset'teki sayılardan mı geliyor.
    /// </summary>
    public class WaveAssetTests
    {
        private const string AsteroidPath = "Assets/_Project/Data/AsteroidWaveDef.asset";
        private const string RaiderPath = "Assets/_Project/Data/RaiderWaveDef.asset";
        private const string ScenePath = "Assets/_Project/Scenes/SectorFlight.unity";

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset != null, Is.True, path + " bulunamadı");
            return asset;
        }

        [Test]
        public void AsteroidAsset_KeepsTheOldValues()
        {
            WaveDefinition w = Load<WaveDefinition>(AsteroidPath);
            float[] actual =
            {
                w.SpawnIntervalSeconds, w.WarningSeconds, w.ThreatSpeed, w.ThreatHitPoints, w.ThreatDamage,
                w.SafeShowerChance, w.ShortcutShowerChance, w.ShowerGraceSeconds, w.StormShowerChance,
                w.StormSpawnIntervalScale, w.StormGraceSeconds, w.ShowerHazardFactor, w.WaveCount, w.AsteroidsPerWave, w.WaveGapSeconds,
                w.ShowerSpeedFactor, w.ShowerHitPoints, w.ShowerDamage, w.ShowerZoneHalfWidth,
            };
            float[] expected = { 4f, 1.2f, 7.5f, 60f, 45f, 0.2f, 0.7f, 10f, 0.8f, 0.4f, 1f, 2f, 3f, 3f, 2.2f, 1.1f, 40f, 35f, 8f };
            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(w.Scaling, Is.EqualTo(ShowerScaling.Default));
        }

        [Test]
        public void RaiderAsset_KeepsTheOldValues()
        {
            RaiderWaveDefinition r = Load<RaiderWaveDefinition>(RaiderPath);
            float[] actual =
            {
                r.SafeRaidChance, r.ShortcutRaidChance, r.MaxShips, r.HeavyShare, r.GraceSeconds, r.StationMargin,
                r.WarningSeconds, r.ShipStaggerSeconds, r.ShotSpeed, r.HeavySpeedFactor, r.HunterSpeedFactor,
            };
            float[] expected = { 0.1f, 0.4f, 2f, 0.7f, 2.5f, 10f, 1.2f, 0.6f, 26f, 1.15f, 1.9f };
            Assert.That(actual, Is.EqualTo(expected));

            RaiderSettings settings = r.ToSettings(1f);
            RaiderSettings old = RaiderSettings.Default;
            old.HeavyMaxSpeed = 1.15f;
            old.HunterMaxSpeed = 1.9f;
            Assert.That(settings, Is.EqualTo(old));
        }

        [Test]
        public void Scene_ReferencesBothWaveAssets()
        {
            string scene = File.ReadAllText(ScenePath);
            Assert.That(scene.Contains("asteroidWaves: {fileID: 11400000, guid: " + AssetDatabase.AssetPathToGUID(AsteroidPath)), Is.True);
            Assert.That(scene.Contains("raiderWaves: {fileID: 11400000, guid: " + AssetDatabase.AssetPathToGUID(RaiderPath)), Is.True);
        }

        [Test]
        public void ShowerScaling_ChangesWaveAndAsteroidCounts()
        {
            var combat = new CorridorCombatSimulation();
            combat.TriggerAsteroidShower(0f, 0f, hazardFactor: 2f, isShortcutRoute: true, seed: 7u);
            Assert.That(combat.CurrentShower.TotalWaves, Is.EqualTo(6));
            Assert.That(combat.CurrentShower.AsteroidsPerWave, Is.EqualTo(6));

            ShowerScaling scaling = ShowerScaling.Default;
            scaling.ShortcutExtraWaves = 0;
            scaling.ShortcutExtraAsteroids = 0;
            scaling.HighHazardExtraAsteroids = 0;
            combat.Clear();
            combat.ConfigureShower(in scaling);
            combat.TriggerAsteroidShower(0f, 0f, hazardFactor: 2f, isShortcutRoute: true, seed: 7u);
            Assert.That(combat.CurrentShower.TotalWaves, Is.EqualTo(4));
            Assert.That(combat.CurrentShower.AsteroidsPerWave, Is.EqualTo(3));
        }
    }
}
