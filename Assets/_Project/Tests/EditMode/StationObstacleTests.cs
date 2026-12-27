using System;
using System.IO;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Taş, istasyon modeline değince parçalanır; istasyon yakınında da gelmeye devam
    /// eder ve uyarısı çıkan yağmur yanaşmadan önce yetişir.
    /// </summary>
    public sealed class StationObstacleTests
    {
        private const float Dt = 0.02f;
        private const float East = MathF.PI * 0.5f;
        private const float StationX = 40f;

        // Trenin arkasında duran bina: ön duvarı 4, arka duvarı 12
        private const float FrontWall = 4f;
        private const float BackWall = 12f;

        private static void AddWall(StationFootprint footprint, float fromX, float fromZ, float toX, float toZ, float bottom, float top)
        {
            var a = new ModelPoint(fromX, bottom, fromZ);
            var b = new ModelPoint(toX, bottom, toZ);
            var c = new ModelPoint(toX, top, toZ);
            var d = new ModelPoint(fromX, top, fromZ);
            footprint.AddTriangle(in a, in b, in c);
            footprint.AddTriangle(in a, in c, in d);
        }

        private static StationFootprint Floor(float height)
        {
            var footprint = new StationFootprint(-10f, -5f, 10f, 5f);
            var a = new ModelPoint(-10f, height, -5f);
            var b = new ModelPoint(10f, height, -5f);
            var c = new ModelPoint(10f, height, 5f);
            var d = new ModelPoint(-10f, height, 5f);
            footprint.AddTriangle(in a, in b, in c);
            footprint.AddTriangle(in a, in c, in d);
            return footprint;
        }

        private static StationObstacles Building(float x = StationX)
        {
            var footprint = new StationFootprint(-15f, FrontWall, 15f, BackWall);
            AddWall(footprint, -15f, FrontWall, 15f, FrontWall, -3f, 8f);
            AddWall(footprint, 15f, FrontWall, 15f, BackWall, -3f, 8f);
            AddWall(footprint, 15f, BackWall, -15f, BackWall, -3f, 8f);
            AddWall(footprint, -15f, BackWall, -15f, FrontWall, -3f, 8f);
            var stations = new StationObstacles(2);
            stations.Place(1, footprint, x, 0f);
            return stations;
        }

        private static ShipChain Train(float x)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: East);
            for (int i = 0; i < 3; i++)
            {
                chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 5000f));
            }

            MoveTo(chain, x);
            return chain;
        }

        private static void MoveTo(ShipChain chain, float x) => chain.UpdateFollow(new FlightVector2(x, 0f), East, x);

        private static CorridorCombatSimulation Combat(StationObstacles stations)
        {
            var combat = new CorridorCombatSimulation(maxThreats: 48) { Stations = stations };
            combat.SetLateralSpawnBounds(30f, 16f, 28f, 14f);
            return combat;
        }

        private static int Stone(CorridorCombatSimulation combat, float x, float z, float speedZ)
            => combat.SpawnSideThreat(ThreatKind.SingleAsteroid, z > 0f ? ThreatSide.Top : ThreatSide.Bottom,
                new FlightVector2(x, z), new FlightVector2(0f, speedZ), 0f, 30f, hitPoints: 60f, damage: 45f);

        // ------------------------------------------------------------------ Modelin yüzeyi

        [TestCase(-0.4f, 0.7f, true)]   // peronun üstünden geçen taşın altı perona girer
        [TestCase(-0.4f, 0.35f, false)] // küçük taş sıyırıp geçer
        [TestCase(-1.2f, 0.7f, false)]
        [TestCase(1f, 0.7f, false)]     // yukarıdaki çatı
        [TestCase(0.3f, 0.7f, true)]
        public void Stone_TouchesOnlyWhatItsBodyReaches(float height, float radius, bool touches)
        {
            StationFootprint floor = Floor(height);
            for (float x = -8f; x <= 8f; x += 0.37f)
            {
                Assert.That(floor.Touches(x, x * 0.4f, radius), Is.EqualTo(touches), "x " + x);
            }
        }

        /// <summary>Alçak peronun kenarının yanından geçen yuvarlak taş, yukarıdan bakınca üstünde görünse de değmez.</summary>
        [Test]
        public void RoundStone_PassesTheEdgeOfALowPlatform()
        {
            StationFootprint floor = Floor(-0.4f);
            Assert.That(floor.Touches(0f, 5.4f, 0.5f), Is.False);
            Assert.That(floor.Touches(0f, 4.5f, 0.5f), Is.True);
        }

        [Test]
        public void TallWall_HasNoHoles_AndStopsAtItsEnds()
        {
            var wall = new StationFootprint(-30f, 0f, 30f, 0f);
            AddWall(wall, -30f, 0f, 30f, 0f, -6f, 18f);
            for (float x = -30f; x <= 30f; x += 0.11f)
            {
                Assert.That(wall.Touches(x, 0f, 0.4f), Is.True, "x " + x);
                Assert.That(wall.Touches(x, 1f, 0.7f), Is.False);
                Assert.That(wall.Touches(x, -0.5f, 0.7f), Is.True);
            }

            Assert.That(wall.Touches(-31f, 0f, 0.7f), Is.False);
            Assert.That(wall.Touches(31.2f, 0f, 0.7f), Is.False);
            Assert.That(wall.Touches(1000f, -1000f, 0.7f), Is.False);
        }

        [Test]
        public void BadAreas_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationFootprint(1f, 0f, 0f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationFootprint(0f, 0f, float.NaN, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationFootprint(0f, 0f, float.PositiveInfinity, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationObstacles(0));
        }

        /// <summary>Model okunamazsa taşlar istasyondan geçer; ayar yanlışlıkla kapanmasın.</summary>
        [TestCase("LL_Station_Dock")]
        [TestCase("Station_Outpost")]
        [TestCase("Station_BioDome")]
        [TestCase("LL_Station_Fuel")]
        [TestCase("Station_Depot")]
        [TestCase("LL_Station_Repair")]
        public void StationModel_IsReadable(string model)
            => Assert.That(
                File.ReadAllText("Assets/_Project/Resources/Stations/" + model + ".fbx.meta").Contains("isReadable: 1"), Is.True,
                model + ": Read/Write kapalı.");

        // ------------------------------------------------------------------ Taş ve istasyon

        /// <summary>Tren yoldayken de istasyonda dururken de taş, duvara değdiği yerde parçalanır; içine girmez, geri dönmez.</summary>
        [TestCase(30f, -9f, false)]
        [TestCase(30f, -9f, true)]
        [TestCase(-16f, 6f, false)]
        [TestCase(-16f, 6f, true)]
        public void Stone_BreaksWhereItTouchesTheStation(float z, float speedZ, bool docked)
        {
            ShipChain chain = Train(docked ? StationX : -200f);
            CorridorCombatSimulation combat = Combat(Building());
            int hits = 0;
            int broken = 0;
            FlightVector2 place = default;
            combat.ThreatImpactedModule += _ => hits++;
            combat.AsteroidHitStation += where =>
            {
                broken++;
                place = where;
            };

            // Yolda uzaktaki tren taşı silmesin diye taş trenin değil istasyonun hizasında, sınırın içindedir
            float trainX = docked ? StationX : StationX - 60f;
            MoveTo(chain, trainX);
            Stone(combat, StationX + 5f, z, speedZ);
            float last = z;
            for (int i = 0; i < 1000 && combat.ActiveThreatCount > 0; i++)
            {
                if (docked)
                {
                    combat.StepDepartures(chain, Dt, 60f);
                }
                else
                {
                    combat.Step(chain, Dt);
                }

                if (combat.ActiveThreatCount > 0)
                {
                    float now = combat.GetThreatSlot(0).Position.Z;
                    Assert.That((now - last) * speedZ, Is.GreaterThan(0f), "Taş geri gitti.");
                    last = now;
                }
            }

            Assert.That(broken, Is.EqualTo(1));
            Assert.That(hits, Is.EqualTo(0), "Tren hasar almamalı.");
            float wall = z > 0f ? BackWall : FrontWall;
            Assert.That(MathF.Abs(place.Z - wall), Is.InRange(0.3f, 0.95f), "Taş duvara değdiği yerde parçalanmalı.");
        }

        [Test]
        public void StoneBesideTheStation_OrAfterItIsGone_FliesOn()
        {
            ShipChain chain = Train(-20f);
            StationObstacles stations = Building();
            CorridorCombatSimulation combat = Combat(stations);
            int broken = 0;
            combat.AsteroidHitStation += _ => broken++;
            Stone(combat, StationX + 20f, 20f, -9f);
            for (int i = 0; i < 300; i++)
            {
                combat.Step(chain, Dt);
            }

            Assert.That(combat.GetThreatSlot(0).Position.Z, Is.LessThan(-20f));
            stations.Remove(1);
            combat.Clear();
            Stone(combat, StationX, 20f, -9f);
            for (int i = 0; i < 300; i++)
            {
                combat.Step(chain, Dt);
            }

            Assert.That(broken, Is.EqualTo(0));
        }

        [Test]
        public void StoneOnTheTrainsLine_StillHitsTheTrain_BeforeTheStation()
        {
            ShipChain chain = Train(StationX);
            CorridorCombatSimulation combat = Combat(Building());
            int hits = 0;
            int broken = 0;
            combat.ThreatImpactedModule += _ => hits++;
            combat.AsteroidHitStation += _ => broken++;
            Stone(combat, chain.Hull.Next.Value.Position.X, -14f, 6f);
            for (int i = 0; i < 300; i++)
            {
                combat.Step(chain, Dt);
            }

            Assert.That(hits, Is.EqualTo(1));
            Assert.That(broken, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ İstasyona yakın yağmur

        /// <summary>
        /// Yağmur, hesaplanan son anda başlasa bile: taşlar yanaşmadan önce trenin hattına varır; oyuncu hemen Shift'e
        /// bassa da yanaşmadan önce görünür.
        /// </summary>
        [TestCase(8f)]
        [TestCase(16f)]
        [TestCase(24f)]
        public void ShowerAtTheLastMoment_ArrivesBeforeDocking(float speed)
        {
            for (uint seed = 1; seed <= 40; seed++)
            {
                ShipChain chain = Train(0f);
                CorridorCombatSimulation combat = Combat(null);
                float seconds = combat.ShowerArrivalSeconds(1.2f, 8.25f);
                float dock = speed * seconds;
                combat.TriggerAsteroidShower(
                    2f, 0f, hazardFactor: 2f, warningSeconds: 1.2f, asteroidSpeed: 8.25f, seed: seed, trainSpeed: speed, zoneLimitX: dock);
                Assert.That(combat.CurrentShower.ZoneCenterX, Is.LessThanOrEqualTo(dock), "Yağmur istasyonun ötesine düşmemeli.");

                float firstSeen = float.MaxValue;
                bool arrived = false;
                for (float t = 0f; t < seconds; t += Dt)
                {
                    MoveTo(chain, speed * t);
                    combat.Step(chain, Dt);
                    for (int i = 0; i < combat.MaxThreats; i++)
                    {
                        SideThreatState stone = combat.GetThreatSlot(i);
                        if (stone.Phase == ThreatPhase.Attacking)
                        {
                            firstSeen = MathF.Min(firstSeen, t);
                            arrived |= MathF.Abs(stone.Position.Z) < 2f;
                        }
                    }
                }

                Assert.That(arrived, Is.True, "Taşlar yetişmedi, tohum " + seed);
                Assert.That(firstSeen, Is.LessThan(seconds / 1.5f), "Shift'te taşlar görünmeden yanaşılır, tohum " + seed);
            }
        }

        [Test]
        public void ShowerZone_NeverFallsBeyondTheStation()
        {
            CorridorCombatSimulation combat = Combat(null);
            combat.TriggerAsteroidShower(10f, 0f, seed: 3u, trainSpeed: 20f, zoneLimitX: 45f);
            Assert.That(combat.CurrentShower.ZoneCenterX, Is.EqualTo(45f));
            combat.TriggerAsteroidShower(10f, 0f, seed: 3u, trainSpeed: 20f);
            Assert.That(combat.CurrentShower.ZoneCenterX, Is.GreaterThan(45f));
        }

        [Test]
        public void StationsAndStones_DoNotAllocate()
        {
            ShipChain chain = Train(StationX);
            StationObstacles stations = Building();
            CorridorCombatSimulation combat = Combat(stations);
            int broken = 0;
            combat.AsteroidHitStation += _ => broken++;
            StationFootprint floor = Floor(-0.4f);
            TestDelegate visit = () =>
            {
                stations.Place(0, floor, 200f, 0f);
                for (int i = 0; i < 8; i++)
                {
                    Stone(combat, StationX - 12f + (i * 3f), 28f, -9f);
                }

                for (int i = 0; i < 300; i++)
                {
                    combat.StepDepartures(chain, Dt, 60f);
                }

                stations.Remove(0);
            };
            visit();
            Assert.That(broken, Is.EqualTo(8));
            Assert.That(visit, Is.Not.AllocatingGCMemory());
        }
    }
}
