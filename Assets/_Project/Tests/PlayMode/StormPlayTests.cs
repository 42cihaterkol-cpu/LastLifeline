using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Güneş fırtınası gerçek sahnede: tren alana girince görünür, alan çekilince biter, geri sarınca eski yerine döner ve sürerken
    /// bellek ayırmaz.
    /// </summary>
    public sealed class StormPlayTests : SectorFlightFixture
    {
        private const string Waves = "StormWaves";
        private const string Edges = "StormEdges";
        private const float FarAway = 60f;

        private ScriptGcProbe _probe;

        [TearDown]
        public void StopProbe()
        {
            _probe?.Dispose();
            _probe = null;
        }

        [UnityTest]
        public IEnumerator Storm_IsFeltOnlyWhileTheTrainIsInsideTheMovingArea()
        {
            yield return LoadGame();
            StartStorm();
            PutStormOnTheTrain();
            yield return null;
            yield return null;
            Assert.That(Hud.IsInStorm, Is.False, "İstasyondaki tren etkilenmemeli.");
            Assert.That(GameObject.Find(Waves) == null, "Dalgalar istasyonda görünmemeli.");

            Depart(threats: false);
            PutStormOnTheTrain();
            yield return null;
            yield return null;
            Assert.That(Hud.IsInStorm, Is.True, "Tren alandayken fırtına başlamalı.");
            yield return WaitUntilStrength(1f);
            Assert.That(GameObject.Find(Waves) != null && GameObject.Find(Edges) != null, "Kızıl dalgalar görünmüyor.");

            Hud.WorldEvents.Field.Restore(FarAway, FarAway, FarAway, FarAway);
            yield return null;
            yield return null;
            Assert.That(Hud.IsVoyageActive, Is.True);
            Assert.That(Hud.IsInStorm, Is.False, "Alan çekilince fırtına bitmeli.");
            yield return WaitUntilStrength(0f);
            Assert.That(GameObject.Find(Waves) == null && GameObject.Find(Edges) == null, "Kızıllık kaybolmalı.");
        }

        [UnityTest]
        public IEnumerator HoldingZ_BringsTheStormBackToWhereItWas()
        {
            yield return LoadGame();
            var compass = Object.FindAnyObjectByType<TimeCompassController>();
            StartStorm();
            Hud.WorldEvents.Field.Restore(FarAway, FarAway, FarAway, FarAway);
            Depart(threats: false);
            Input.Press(Keys.dKey);
            yield return WaitSteps(75);
            Assert.That(Hud.IsInStorm, Is.False);

            PutStormOnTheTrain();
            yield return WaitSteps(25);
            Assert.That(Hud.IsInStorm, Is.True);

            Input.Press(Keys.zKey);
            float deadline = Time.time + 30f;
            bool rewound = false;
            while (Time.time < deadline && !(rewound && !compass.IsRewinding))
            {
                rewound |= compass.IsRewinding;
                yield return FixedStep;
            }

            Input.Release(Keys.zKey);
            Assert.That(rewound, Is.True, "Geri sarma başlamadı.");
            yield return null;
            yield return null;
            Assert.That(Hud.WorldEvents.Storm, Is.EqualTo(StormPhase.Active));
            Assert.That(Hud.WorldEvents.Field.X, Is.GreaterThan(FarAway * 0.5f), "Alan eski yerine dönmedi.");
            Assert.That(Hud.IsInStorm, Is.False, "Girişten önceye dönünce fırtına kalmamalı.");
            yield return WaitUntilStrength(0f);
        }

        [UnityTest]
        public IEnumerator FlyingInTheStorm_ScriptsDoNotAllocate()
        {
            yield return LoadGame();
            StartStorm();
            Depart(threats: false);
            Input.Press(Keys.dKey);
            PutStormOnTheTrain();
            yield return WaitUntilStrength(1f);
            yield return WaitSteps(50);

            _probe = new ScriptGcProbe();
            float until = Time.time + 2f;
            while (Time.time < until && Hud.VoyageProgress < 55f)
            {
                yield return null;
            }

            string report = _probe.Report();
            Assert.That(Hud.IsInStorm, Is.True, "Ölçüm fırtınanın içinde yapılmalı.");
            Assert.That(_probe.Frames, Is.GreaterThan(10), report);
            Assert.That(_probe.Total, Is.EqualTo(0), report);
        }

        /// <summary>Olay saatini fırtına başlayana kadar ilerletir; ilk fırtınayı beklememek için.</summary>
        private void StartStorm()
        {
            for (int i = 0; i < 600 && Hud.WorldEvents.Storm != StormPhase.Active; i++)
            {
                Hud.WorldEvents.Tick(0.5f, Hud.Plan.StartNodeId);
            }

            Assert.That(Hud.WorldEvents.Storm, Is.EqualTo(StormPhase.Active), "Fırtına başlamadı.");
        }

        /// <summary>Alanın ortasını Alpha Dock'a koyar; Ceres seferinin ilk bölümü bu alanın içindedir.</summary>
        private void PutStormOnTheTrain()
        {
            Assert.That(Hud.Map.TryGetNode(Hud.Plan.StartNodeId, out StarNode station), Is.True);
            Hud.WorldEvents.Field.Restore(station.MapX, station.MapY, station.MapX, station.MapY);
        }

        private IEnumerator WaitUntilStrength(float strength)
        {
            float deadline = Time.time + 5f;
            while (Hud.StormStrength != strength && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(Hud.StormStrength, Is.EqualTo(strength), "Kızıllık beklenen güce ulaşmadı.");
        }
    }
}
