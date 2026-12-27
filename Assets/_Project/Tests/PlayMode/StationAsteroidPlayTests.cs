using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>İstasyonun yanında da asteroit gelir; istasyon modeline değen taş orada parçalanır.</summary>
    public sealed class StationAsteroidPlayTests : SectorFlightFixture
    {
        private const float StationZone = 55f;

        private int CountAsteroidsAfter(int threatId)
        {
            int count = 0;
            for (int i = 0; i < Defense.Combat.MaxThreats; i++)
            {
                ref readonly SideThreatState t = ref Defense.Combat.GetThreatSlot(i);
                if (t.IsActive && t.Kind != ThreatKind.Pirate && t.ThreatId > threatId)
                {
                    count++;
                }
            }

            return count;
        }

        private int LastThreatId()
        {
            int last = 0;
            for (int i = 0; i < Defense.Combat.MaxThreats; i++)
            {
                last = Mathf.Max(last, Defense.Combat.GetThreatSlot(i).ThreatId);
            }

            return last;
        }

        /// <summary>İstasyonun arkasından trene doğru bir taş yollar ve nerede parçalandığını bekler.</summary>
        private IEnumerator ThrowAtStation(StationBackdrop stations, int stationId)
        {
            Assert.That(stations.IsPlaced(stationId), Is.True, "İstasyon sahnede değil: " + stationId);
            float x = stations.PositionOf(stationId);
            int broken = 0;
            float brokenZ = 0f;
            System.Action<FlightVector2> handler = place =>
            {
                if (Mathf.Abs(place.X - x) < 2f)
                {
                    broken++;
                    brokenZ = place.Z;
                }
            };
            Defense.Combat.AsteroidHitStation += handler;
            Defense.Combat.SpawnSideThreat(ThreatKind.SingleAsteroid, ThreatSide.Top,
                new FlightVector2(x, 40f), new FlightVector2(0f, -20f), 0f, 20f, 5000f, 1f);
            var pools = Object.FindAnyObjectByType<SectorPoolManager>();
            bool burst = false;
            float end = Time.time + 5f;
            while (Time.time < end && !burst)
            {
                yield return null;
                burst = broken > 0 && pools.ActiveBlastCount > 0 && pools.ActiveDebrisCount > 0;
            }

            Defense.Combat.AsteroidHitStation -= handler;
            Assert.That(broken, Is.EqualTo(1), "Taş istasyonda parçalanmadı: " + stationId);
            Assert.That(burst, Is.True, "Patlama görünmedi.");
            Assert.That(brokenZ, Is.GreaterThan(0f), "Taş istasyonun içinden geçip trene vardı.");
        }

        [UnityTest]
        public IEnumerator Stone_BreaksOnBothStations()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            int origin = Hud.Plan.StartNodeId;
            Depart(threats: true);
            yield return null;
            yield return ThrowAtStation(stations, origin);
            yield return ThrowAtStation(stations, StationContracts.CeresOutpost);
        }

        [UnityTest]
        public IEnumerator SingleAsteroids_KeepComing_BesideTheStation()
        {
            yield return LoadGame();
            Assert.That(Hud.Map.TryFindEdge(
                StationContracts.AlphaDock, StationContracts.CeresOutpost, RouteEdgeKind.Safe, out RouteEdge leg), Is.True);
            Depart(threats: true);
            Input.Press(Keys.dKey);
            float deadline = Time.time + 60f;
            while (Hud.IsVoyageActive && leg.Distance - Hud.VoyageProgress > StationZone && Time.time < deadline)
            {
                yield return null;
            }

            Input.Release(Keys.dKey);
            Assert.That(Hud.IsVoyageActive, Is.True, "Tren istasyon bölgesinde durmadan yanaştı.");
            int before = LastThreatId();
            int most = 0;
            float end = Time.time + 14f; // en az üç sıra: her üçüncüsü boş geçilir
            while (Time.time < end && Hud.IsVoyageActive && most == 0)
            {
                yield return null;
                most = Mathf.Max(most, CountAsteroidsAfter(before));
            }

            Assert.That(most, Is.GreaterThan(0), "İstasyonun yanında yeni asteroit gelmedi.");
        }
    }
}
