using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Yardım gemisi ve enkaz, trenin istasyonla dolu olmayan yanını seçer.
    /// </summary>
    public sealed class SideLaneTests
    {
        private const float East = MathF.PI * 0.5f;
        private const float Lane = 4.5f;

        /// <summary>30 m boyunda bina; <paramref name="nearZ"/> ile <paramref name="farZ"/> arasını kaplar.</summary>
        private static StationObstacles Building(float x, float nearZ, float farZ)
        {
            var footprint = new StationFootprint(-15f, nearZ, 15f, farZ);
            var a = new ModelPoint(-15f, 0f, nearZ);
            var b = new ModelPoint(15f, 0f, nearZ);
            var c = new ModelPoint(15f, 0f, farZ);
            var d = new ModelPoint(-15f, 0f, farZ);
            footprint.AddTriangle(in a, in b, in c);
            footprint.AddTriangle(in a, in c, in d);
            var stations = new StationObstacles(2);
            stations.Place(1, footprint, x, 0f);
            return stations;
        }

        private static bool PickTop(StationObstacles stations, float x, bool preferTop = true, DLNode<ShipModuleState> wreck = null)
            => SideLane.PickTop(stations, wreck, new FlightVector2(x, 0f), East, Lane, 42f, 55f, preferTop);

        [Test]
        public void Top_IsUpOnTheScreen_AndLeftOfTheTrain()
        {
            FlightVector2 top = SideLane.PointAt(new FlightVector2(10f, 1f), East, Lane, top: true, ahead: 3f);
            Assert.That(top.X, Is.EqualTo(13f).Within(1e-4f));
            Assert.That(top.Z, Is.EqualTo(1f + Lane).Within(1e-4f));
            Assert.That(SideLane.PointAt(new FlightVector2(10f, 1f), East, Lane, top: false).Z, Is.EqualTo(1f - Lane).Within(1e-4f));
        }

        [TestCase(0f, false, TestName = "Trenin yanında istasyon")]
        [TestCase(-45f, false, TestName = "Geliş yolunda istasyon")]
        [TestCase(60f, false, TestName = "Gidiş yolunda istasyon")]
        [TestCase(-65f, true, TestName = "İstasyon çok geride")]
        [TestCase(85f, true, TestName = "İstasyon çok ileride")]
        public void StationAbove_SendsTheShipBelow_OnlyIfItsWholePathMeetsIt(float stationX, bool top)
            => Assert.That(PickTop(Building(stationX, 1f, 12f), 0f), Is.EqualTo(top));

        [Test]
        public void StationBelow_KeepsTheShipAbove_EvenIfBelowIsPreferred()
        {
            Assert.That(PickTop(Building(0f, -12f, -1f), 0f, preferTop: false), Is.True);
            Assert.That(PickTop(Building(0f, -12f, -1f), 0f, preferTop: true), Is.True);
        }

        [Test]
        public void ChosenPath_NeverTouchesTheStation_WhereverTheTrainStops()
        {
            StationObstacles stations = Building(0f, 0.6f, 12f);
            for (float x = -120f; x <= 120f; x += 1.7f)
            {
                bool top = PickTop(stations, x);
                var at = new FlightVector2(x, 0f);
                Assert.That(
                    stations.TouchesPath(
                        SideLane.PointAt(at, East, Lane, top, -42f), SideLane.PointAt(at, East, Lane, top, 55f), SideLane.HalfWidth),
                    Is.False, "Tren x = " + x);
            }
        }

        [Test]
        public void OpenSpace_KeepsTheWish_AndNoStationsIsFine()
        {
            Assert.That(PickTop(new StationObstacles(1), 0f), Is.True);
            Assert.That(PickTop(new StationObstacles(1), 0f, preferTop: false), Is.False);
            Assert.That(PickTop(null, 0f), Is.True);
        }

        [Test]
        public void WaitingWreck_IsAvoided_ButAStationMattersMore()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: East);
            DLNode<ShipModuleState> wreck = chain.SpawnWreckInLane(
                new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f), new FlightVector2(0f, 0f), East, 20f,
                DerelictRevealOutcome.None, DerelictHintKind.HeavyMetal, isTop: true);
            Assert.That(PickTop(null, 0f, true, wreck), Is.False, "Üstte enkaz varken gemi alttan gelmeli.");
            Assert.That(PickTop(null, 200f, true, wreck), Is.True, "Uzaktaki enkaz engel değildir.");
            Assert.That(PickTop(Building(0f, -12f, -1f), 0f, true, wreck), Is.True);
        }

        [Test]
        public void Picking_AllocatesNothing()
        {
            StationObstacles stations = Building(0f, 1f, 12f);
            Assert.That(() => { PickTop(stations, 0f); }, Is.Not.AllocatingGCMemory());
        }
    }
}
