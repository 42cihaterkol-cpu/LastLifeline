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
        [TestCase(20f, 0f)]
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
        public void NearStation_StonesFlyAway_WithoutBreaking_AndTheShowerStops()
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

            combat.SendAsteroidsAway();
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
            });

            Assert.That(goneAbove, Is.GreaterThan(WidestView));
            Assert.That(lastBelow, Is.LessThan(-WidestView), "Alttaki taş aşağı doğru çıkmalı.");
            Assert.That(broken, Is.EqualTo(0));
        }

        [Test]
        public void LeavingStones_DoNotKeepTheShowerAlive()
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
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(1), "Yağmur biterken son taş hâlâ uzaklaşıyor olmalı.");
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
            combat.SendAsteroidsAway();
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
            combat.SendAsteroidsAway(); // istasyon bölgesine girildi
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
                SpawnStone(combat, x + 20f, 10f, -5f, lifetime: 0.5f);
                for (int i = 0; i < 200; i++)
                {
                    Move(combat, chain, ref x);
                }

                combat.SendAsteroidsAway();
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
