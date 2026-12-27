using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Görünen istasyon ne kaybolur ne de yer değiştirir.</summary>
    public sealed class StationPlacementTests
    {
        private const float Tolerance = 20f;
        private const float HalfView = 80f;

        /// <summary>Kamera <paramref name="camera"/> konumundayken her istasyonu bir kez ilerletir.</summary>
        private static void Look(StationPlacement places, float camera)
        {
            for (int i = 0; i < places.Count; i++)
            {
                places.Step(i, Math.Abs(places.PositionOf(i) - camera) < HalfView, Math.Abs(places.WantedPositionOf(i) - camera) < HalfView);
            }
        }

        [Test]
        public void SeenStation_IsNeitherHiddenNorMoved()
        {
            var places = new StationPlacement(2, Tolerance);
            places.Dock(0, 0f);
            places.Release(0);
            Assert.That(places.Step(0, isSeen: true, wouldBeSeen: true), Is.False);
            Assert.That(places.IsPlaced(0), Is.True);

            places.Request(0, 126f);
            Assert.That(places.Step(0, isSeen: true, wouldBeSeen: false), Is.False);
            Assert.That(places.PositionOf(0), Is.EqualTo(0f));
        }

        [Test]
        public void UnseenStation_IsHiddenOrMoved_ButNeverIntoTheView()
        {
            var places = new StationPlacement(1, Tolerance);
            places.Dock(0, 0f);
            places.Request(0, 126f);
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: true), Is.False, "Oyuncunun gözü önünde belirmemeli.");
            Assert.That(places.PositionOf(0), Is.EqualTo(0f));
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: false), Is.True);
            Assert.That(places.PositionOf(0), Is.EqualTo(126f));
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: false), Is.False, "Yerindeyse değişiklik bildirmemeli.");

            places.Release(0);
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: false), Is.True);
            Assert.That(places.IsPlaced(0), Is.False);
        }

        /// <summary>Tren ortası vagon sayısıyla kayar; yerleşmiş istasyon görünmese bile buna uymaz.</summary>
        [TestCase(-1.25f)]
        [TestCase(2.6f)]
        [TestCase(-11.25f)]
        [TestCase(16.25f)]
        public void PlacedStation_NeverFollowsTheTrainCentre_EvenUnseen(float newCentre)
        {
            var places = new StationPlacement(1, Tolerance);
            places.Dock(0, 2.5f);
            places.Request(0, newCentre);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(places.Step(0, isSeen: false, wouldBeSeen: false), Is.False);
                Assert.That(places.PositionOf(0), Is.EqualTo(2.5f));
            }

            places.Request(0, 2.5f + 126f);
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: false), Is.True, "En kısa etabın ucuna taşınabilmeli.");
            Assert.That(places.PositionOf(0), Is.EqualTo(128.5f));
        }

        [Test]
        public void NewStation_WaitsUntilItsPlaceIsOutOfView()
        {
            var places = new StationPlacement(1, Tolerance);
            places.Request(0, 126f);
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: true), Is.False);
            Assert.That(places.IsPlaced(0), Is.False);
            Assert.That(places.Step(0, isSeen: false, wouldBeSeen: false), Is.True);
            Assert.That(places.IsPlaced(0), Is.True);
        }

        [TestCase(0f)]
        [TestCase(-13.75f)]
        [TestCase(20f)]
        public void Docking_KeepsAStationThatIsAlreadyThere(float shift)
        {
            var places = new StationPlacement(1, Tolerance);
            places.Dock(0, 100f);
            places.Dock(0, 100f + shift);
            Assert.That(places.PositionOf(0), Is.EqualTo(100f));
        }

        [Test]
        public void Docking_BringsAStationThatIsMissingOrFarAway()
        {
            var places = new StationPlacement(2, Tolerance);
            places.Dock(0, 100f);
            Assert.That(places.IsPlaced(0), Is.True);
            places.Dock(0, 500f);
            Assert.That(places.PositionOf(0), Is.EqualTo(500f));
        }

        /// <summary>126 birimlik en kısa hat: gidiş, Zaman Pusulası, yine gidiş ve aynı istasyona dönüş seferi.</summary>
        [Test]
        public void ShortLeg_BothStationsStayPut_EvenWithRewind()
        {
            const float Leg = 126f;
            var places = new StationPlacement(2, Tolerance);
            places.Dock(0, 0f);
            places.Request(1, Leg);
            for (float x = 0f; x <= 70f; x += 0.5f)
            {
                Travel(places, x);
            }

            Assert.That(places.IsPlaced(0) && places.IsPlaced(1), Is.True, "Yolun ortasında ikisi de yerinde olmalı.");
            for (float x = 70f; x >= 20f; x -= 3f)
            {
                Travel(places, x);
            }

            for (float x = 20f; x <= Leg; x += 0.5f)
            {
                Travel(places, x);
            }

            places.Release(0);
            places.Dock(1, Leg);
            Assert.That(places.PositionOf(0), Is.EqualTo(0f));
            Assert.That(places.PositionOf(1), Is.EqualTo(Leg));

            // Geri dönüş seferi de +X yönündedir: ilk istasyon bu kez önde belirir
            places.Request(0, Leg * 2f);
            for (float x = Leg; x <= Leg * 2f; x += 0.5f)
            {
                Travel(places, x);
            }

            Assert.That(places.PositionOf(0), Is.EqualTo(Leg * 2f));
        }

        /// <summary>Bir adım ilerler; bu sırada görünen istasyonların durumu değişmemelidir.</summary>
        private static void Travel(StationPlacement places, float camera)
        {
            for (int i = 0; i < places.Count; i++)
            {
                bool wasPlaced = places.IsPlaced(i);
                float old = places.PositionOf(i);
                Look(places, camera);
                if (wasPlaced && Math.Abs(old - camera) < HalfView)
                {
                    Assert.That(places.IsPlaced(i), Is.True, "Görünen istasyon kayboldu.");
                    Assert.That(places.PositionOf(i), Is.EqualTo(old), "Görünen istasyon yer değiştirdi.");
                }
            }
        }

        [Test]
        public void BadCount_IsRejected_AndStepsDoNotAllocate()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationPlacement(0, Tolerance));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationPlacement(1, -1f));
            var places = new StationPlacement(6, Tolerance);
            TestDelegate trip = () =>
            {
                places.Dock(0, 0f);
                places.Request(1, 126f);
                Look(places, 60f);
                places.Release(0);
                Look(places, 200f);
            };

            trip();
            Assert.That(trip, Is.Not.AllocatingGCMemory());
        }
    }
}
