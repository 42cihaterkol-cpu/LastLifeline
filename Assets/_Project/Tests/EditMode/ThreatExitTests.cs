using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Asteroit yalnızca taret vurunca ya da trene çarpınca yok olur; diğer her durumda
    /// ekrandan çıkar. Korsan, tren istasyona varınca uçup gider.
    /// </summary>
    public sealed class ThreatExitTests
    {
        private const float Dt = 0.02f;
        private const float Cruise = 5f;

        // 12 vagonlu trende kameranın üst kenarı bu kadar uzağı görür; taş bundan önce silinmemeli
        private const float WidestView = 48f;

        private static ShipChain CreateTrain(int freights = 3)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            for (int i = 0; i < freights; i++)
            {
                chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 5000f));
            }

            return chain;
        }

        private static CorridorCombatSimulation CreateCombat()
        {
            var combat = new CorridorCombatSimulation(maxThreats: 48);
            combat.SetLateralSpawnBounds(56f, 17f, 54f, 15f);
            RaiderSettings settings = RaiderSettings.Default;
            settings.HitsToDetach = 1000;
            combat.ConfigureRaiders(in settings);
            return combat;
        }

        private static void Move(CorridorCombatSimulation combat, ShipChain chain, ref float x)
        {
            x += Cruise * Dt;
            chain.UpdateFollow(new FlightVector2(x, 0f), MathF.PI * 0.5f, x);
            combat.Step(chain, Dt);
        }

        private static int SpawnStone(CorridorCombatSimulation combat, float x, float z, float speedZ, float lifetime = 30f, float warning = 0f)
            => combat.SpawnSideThreat(ThreatKind.SingleAsteroid, z > 0f ? ThreatSide.Top : ThreatSide.Bottom,
                new FlightVector2(x, z), new FlightVector2(0f, speedZ), warning, lifetime, hitPoints: 60f, damage: 45f);

        private static SideThreatState Find(CorridorCombatSimulation combat, int id)
        {
            for (int i = 0; i < combat.MaxThreats; i++)
            {
                if (combat.GetThreatSlot(i).ThreatId == id)
                {
                    return combat.GetThreatSlot(i);
                }
            }

            return default;
        }

        /// <summary>Taşın sahadan silindiği andaki yana uzaklığı.</summary>
        private static float FollowUntilGone(int id, CorridorCombatSimulation combat, Action step)
        {
            float last = MathF.Abs(Find(combat, id).Position.Z);
            for (int i = 0; i < 3000; i++)
            {
                step();
                SideThreatState stone = Find(combat, id);
                if (!stone.IsActive)
                {
                    return last;
                }

                last = MathF.Abs(stone.Position.Z);
            }

            Assert.Fail("Taş bir dakikada sahadan çıkmadı.");
            return 0f;
        }

        [TestCase(20f, -6f)]
        [TestCase(-14f, 6f)]
        [TestCase(30f, -9f)]
        public void StoneWhoseTimeIsUp_DoesNotVanishOnScreen(float z, float speedZ)
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            int hits = 0;
            int broken = 0;
            combat.ThreatImpactedModule += _ => hits++;
            combat.AsteroidDestroyed += () => broken++;
            float x = 0f;
            Move(combat, chain, ref x);
            int id = SpawnStone(combat, 60f, z, speedZ, lifetime: 1f);

            float gone = FollowUntilGone(id, combat, () => Move(combat, chain, ref x));
            Assert.That(gone, Is.GreaterThan(WidestView), "Taş ekrandayken silindi.");
            Assert.That(hits + broken, Is.EqualTo(0));
        }

        [Test]
        public void NearStation_NoNewStones_AndTheOthersKeepTheirLine()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            int broken = 0;
            combat.AsteroidDestroyed += () => broken++;
            float x = 0f;
            Move(combat, chain, ref x);
            combat.TriggerAsteroidShower(x, 0f, hazardFactor: 2f, seed: 5u);
            int above = SpawnStone(combat, 30f, 20f, -8f);
            int below = SpawnStone(combat, 34f, -12f, 6f);
            int unseen = SpawnStone(combat, 38f, 40f, -8f, warning: 1f);

            combat.StopNewAsteroids();
            Assert.That(combat.IsAsteroidShowerActive, Is.False);
            Assert.That(Find(combat, unseen).IsActive, Is.False, "Henüz görünmeyen taş gelmemeli.");
            Assert.That(Find(combat, above).IsActive && Find(combat, below).IsActive, Is.True, "Görünen taşlar bir anda silinmemeli.");
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(2));

            float lastBelow = 0f;
            float goneAbove = FollowUntilGone(above, combat, () =>
            {
                Move(combat, chain, ref x);
                SideThreatState stone = Find(combat, below);
                lastBelow = stone.IsActive ? stone.Position.Z : lastBelow;
                AssertKeepsItsWay(stone, 6f);
                AssertKeepsItsWay(Find(combat, above), -8f);
            });

            Assert.That(goneAbove, Is.GreaterThan(WidestView));
            Assert.That(lastBelow, Is.GreaterThan(WidestView), "Alttan gelen taş üstten çıkmalı.");
            Assert.That(broken, Is.EqualTo(0));
        }

        [Test]
        public void StonesPastTheTrain_DoNotKeepTheShowerAlive()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            int ended = 0;
            combat.AsteroidShowerEnded += () => ended++;
            for (uint seed = 1; combat.CurrentShower.Side != ThreatSide.Bottom || !combat.IsAsteroidShowerActive; seed++)
            {
                // Alttan gelen taşın süresi, üst kenara varmadan dolar
                combat.Clear();
                combat.TriggerAsteroidShower(60f, 0f, baseWaves: 1, baseAsteroidsPerWave: 1, seed: seed);
            }

            for (int i = 0; i < 3000 && ended == 0; i++)
            {
                combat.Step(chain, Dt);
            }

            Assert.That(ended, Is.EqualTo(1));
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(1), "Yağmur biterken son taş hâlâ yoluna devam ediyor olmalı.");
        }

        private static void AssertKeepsItsWay(in SideThreatState stone, float speedZ)
        {
            if (stone.IsActive)
            {
                Assert.That(stone.Velocity.Z, Is.EqualTo(speedZ), "Taşın yönü ve karşıya geçme hızı değişmemeli.");
            }
        }

        /// <summary>Süre biter, istasyona yaklaşılır, tren durur: üstten ve alttan gelen taş hep aynı yöne gider.</summary>
        [TestCase(20f, -7f)]
        [TestCase(-15f, 5f)]
        public void ComingStone_NeverTurnsBack_WhateverHappens(float z, float speedZ)
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Move(combat, chain, ref x);
            int id = SpawnStone(combat, 60f, z, speedZ, lifetime: 0.6f);
            float last = z;
            int steps = 0;
            FollowUntilGone(id, combat, () =>
            {
                steps++;
                if (steps == 60)
                {
                    combat.StopNewAsteroids();
                }

                if (steps < 100)
                {
                    Move(combat, chain, ref x);
                }
                else
                {
                    combat.StepDepartures(chain, Dt, 60f);
                }

                SideThreatState stone = Find(combat, id);
                AssertKeepsItsWay(stone, speedZ);
                if (stone.IsActive)
                {
                    Assert.That((stone.Position.Z - last) * speedZ, Is.GreaterThan(0f), "Taş geri gitti.");
                    last = stone.Position.Z;
                }
            });
            Assert.That(last * z, Is.LessThan(0f), "Taş geldiği yandan değil, karşı yandan çıkmalı.");
        }

        /// <summary>Kafa kafaya, yandan sıyırarak ve arkadan yetişerek değen taşlar.</summary>
        [TestCase(0f, 9f, -9f)]
        [TestCase(0.02f, 9f, -9f)]
        [TestCase(-1.2f, 6f, -10f)]
        [TestCase(0.4f, 10f, 4f)]
        [TestCase(-0.7f, -4f, -11f)]
        public void StonesThatTouch_SlideAside_ButNeverTurnBack(float offsetX, float speedA, float speedB)
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Move(combat, chain, ref x);
            int a = SpawnStone(combat, 80f, 14f, speedA);
            int b = SpawnStone(combat, 80f + offsetX, 20f, speedB);
            float widest = 0f;
            for (int i = 0; i < 200; i++)
            {
                float before = Find(combat, a).Position.X;
                Move(combat, chain, ref x);
                SideThreatState stoneA = Find(combat, a);
                SideThreatState stoneB = Find(combat, b);
                AssertKeepsItsWay(stoneA, speedA);
                AssertKeepsItsWay(stoneB, speedB);
                Assert.That(MathF.Abs(stoneA.Position.X - before), Is.LessThan(0.5f), "Taş yana ışınlanmamalı.");
                widest = MathF.Max(widest, MathF.Abs(stoneB.Position.X - stoneA.Position.X));
            }

            Assert.That(widest, Is.GreaterThan(MathF.Abs(offsetX) + 0.3f), "Değen taşlar birbirine yol vermeli.");
        }

        [Test]
        public void NearStation_StoneOnTheTrainsLine_StillHits()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Move(combat, chain, ref x);
            int hits = 0;
            combat.ThreatImpactedModule += _ => hits++;

            // Taş 1 saniye sonra trenin hattına varır; vagon o anda oradadır
            float wagon = chain.Hull.Next.Value.Position.X + Cruise;
            SpawnStone(combat, wagon, 8f, -8f);
            combat.StopNewAsteroids();
            for (int i = 0; i < 100; i++)
            {
                Move(combat, chain, ref x);
            }

            Assert.That(hits, Is.EqualTo(1));
        }

        /// <summary>Üst üste birçok yağmur ve tek taş: sahadaki hiçbir taş hiçbir anda yön değiştirmez.</summary>
        [Test]
        public void WholeShowers_NoStoneEverTurnsBack()
        {
            var ways = new float[48];
            var ids = new int[48];
            for (uint seed = 1; seed <= 12; seed++)
            {
                ShipChain chain = CreateTrain();
                CorridorCombatSimulation combat = CreateCombat();
                Array.Clear(ids, 0, ids.Length);
                float x = 0f;
                Move(combat, chain, ref x);
                combat.TriggerAsteroidShower(x + 5f, 0f, hazardFactor: 2f, seed: seed);
                for (int i = 0; i < 1500; i++)
                {
                    if (i % 60 == 0 && i < 900)
                    {
                        SpawnStone(combat, x + 10f, i % 120 == 0 ? 30f : -16f, i % 120 == 0 ? -9f : 6f);
                    }

                    if (i == 900)
                    {
                        combat.StopNewAsteroids();
                    }

                    Move(combat, chain, ref x);
                    for (int s = 0; s < combat.MaxThreats; s++)
                    {
                        SideThreatState stone = combat.GetThreatSlot(s);
                        if (stone.Phase != ThreatPhase.Attacking)
                        {
                            continue;
                        }

                        if (ids[s] != stone.ThreatId)
                        {
                            ids[s] = stone.ThreatId;
                            ways[s] = stone.Velocity.Z;
                        }

                        Assert.That(stone.Velocity.Z, Is.EqualTo(ways[s]), "Taş yön veya hız değiştirdi.");
                        Assert.That(stone.Velocity.Z, Is.Not.EqualTo(0f));
                    }
                }
            }
        }

        [Test]
        public void StoneHittingTheTrain_ReportsWhereItExplodes()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            ThreatImpactEvent hit = default;
            int hits = 0;
            combat.ThreatImpactedModule += impact =>
            {
                hit = impact;
                hits++;
            };
            float x = 0f;
            Move(combat, chain, ref x);
            FlightVector2 wagon = chain.Hull.Next.Value.Position;
            int id = SpawnStone(combat, wagon.X + 1f, 3f, -8f);
            for (int i = 0; i < 50; i++)
            {
                Move(combat, chain, ref x);
            }

            Assert.That(hits, Is.EqualTo(1));
            Assert.That(Find(combat, id).IsActive, Is.False);
            Assert.That(MathF.Abs(hit.Position.Z), Is.LessThan(1.3f));
            Assert.That(hit.Position.X, Is.EqualTo(wagon.X + 1f).Within(0.01f));
        }

        [Test]
        public void AtTheStation_EveryoneFliesOff_AndNobodyIsHurt()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Move(combat, chain, ref x);
            int raider = combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Bottom, 0f);
            for (int i = 0; i < 300; i++)
            {
                Move(combat, chain, ref x);
            }

            Assert.That(Find(combat, raider).Stage, Is.EqualTo(RaiderStage.Escort));
            FlightVector2 wagon = chain.Hull.Next.Value.Position;
            int stone = SpawnStone(combat, wagon.X, 2f, -9f);
            int events = 0;
            combat.RaiderFired += _ => events++;
            combat.TurretFired += _ => events++;
            combat.ThreatImpactedModule += _ => events++;
            combat.AsteroidDestroyed += () => events++;

            const float Reach = 110f; // kenetliyken kamera iyice geri çekilir
            combat.StopNewAsteroids();
            combat.WithdrawRaiders();
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(2), "Varışta ekrandan bir anda silinmemeliler.");
            float raiderSeen = 0f;
            float gone = FollowUntilGone(stone, combat, () =>
            {
                combat.StepDepartures(chain, Dt, Reach);
                raiderSeen = MathF.Max(raiderSeen, -Find(combat, raider).Position.Z);
            });
            Assert.That(raiderSeen, Is.GreaterThan(WidestView), "Korsan ekrandayken silinmemeli.");
            Assert.That(gone, Is.GreaterThan(Reach - 1f));
            Assert.That(combat.CountRaiders(), Is.EqualTo(0));
            Assert.That(events, Is.EqualTo(0));
        }

        [Test]
        public void Raider_StaysThroughTheStationZone_UntilTheTrainArrives()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Move(combat, chain, ref x);
            combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 0.5f, 0f);
            for (int i = 0; i < 400; i++)
            {
                Move(combat, chain, ref x);
            }

            int shots = 0;
            combat.RaiderFired += _ => shots++;
            combat.StopNewAsteroids(); // istasyon bölgesine girildi
            for (int i = 0; i < 600; i++)
            {
                Move(combat, chain, ref x);
            }

            Assert.That(combat.CountRaiders(), Is.EqualTo(1));
            Assert.That(shots, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void ChaseAndDeparture_DoNotAllocate_AndNullTrainIsRejected()
        {
            ShipChain chain = CreateTrain();
            CorridorCombatSimulation combat = CreateCombat();
            Assert.Throws<ArgumentNullException>(() => combat.StepDepartures(null, Dt));
            float x = 0f;
            Move(combat, chain, ref x);
            TestDelegate visit = () =>
            {
                combat.SpawnRaider(chain, RaiderType.Heavy, ThreatSide.Top, 0f);
                SpawnStone(combat, x + 20f, 10f, -8f, lifetime: 0.5f);
                for (int i = 0; i < 200; i++)
                {
                    Move(combat, chain, ref x);
                }

                combat.StopNewAsteroids();
                combat.WithdrawRaiders();
                for (int i = 0; i < 600; i++)
                {
                    combat.StepDepartures(chain, Dt, 60f);
                }
            };

            visit();
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(0));
            Assert.That(visit, Is.Not.AllocatingGCMemory());
        }
    }
}
