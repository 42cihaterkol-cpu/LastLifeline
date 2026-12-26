using System;
using NUnit.Framework;
using Game.Collections;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>Yan yana uçan korsan baskını testleri. Katman: <c>Game.Tests.EditMode</c>.</summary>
    public sealed class RaiderRaidTests
    {
        private const float Dt = 0.02f;
        private const float Cruise = 5f;

        private static ShipChain CreateTrain(bool turret)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 500f));
            chain.AddModuleLast(turret
                ? new ModuleSpec(2, ModuleKind.Turret, 10f, 0, maxIntegrity: 500f)
                : new ModuleSpec(2, ModuleKind.Freight, 10f, 20, maxIntegrity: 500f));
            chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 500f));
            return chain;
        }

        private static CorridorCombatSimulation CreateCombat()
        {
            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7f, turretDamage: 30f, turretFireInterval: 0.45f);
            RaiderSettings settings = RaiderSettings.Default;
            settings.HeavyMaxSpeed = Cruise * 1.15f;
            settings.HunterMaxSpeed = Cruise * 1.9f;
            combat.ConfigureRaiders(in settings);
            return combat;
        }

        private static void Run(CorridorCombatSimulation combat, ShipChain chain, ref float x, float speed, float seconds)
        {
            int steps = (int)MathF.Round(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                x += speed * Dt;
                chain.UpdateFollow(new FlightVector2(x, 0f), MathF.PI * 0.5f, x);
                combat.Step(chain, Dt);
            }
        }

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

        [Test]
        public void Raider_FliesAlongside_NeverRams_FiresEveryTwoSeconds_AndNeverGivesUp()
        {
            ShipChain chain = CreateTrain(turret: false);
            CorridorCombatSimulation combat = CreateCombat();
            int shots = 0;
            int impacts = 0;
            combat.RaiderFired += _ => shots++;
            combat.ThreatImpactedModule += _ => impacts++;

            float x = 0f;
            Run(combat, chain, ref x, Cruise, 1f);
            int id = combat.SpawnRaider(chain, RaiderType.Heavy, ThreatSide.Bottom, 1f);
            Assert.That(id, Is.GreaterThan(0));

            Run(combat, chain, ref x, Cruise, 11f);
            SideThreatState raider = Find(combat, id);
            Assert.That(raider.Stage, Is.EqualTo(RaiderStage.Escort));
            Assert.That(raider.Position.Z, Is.EqualTo(-4.5f).Within(0.5f));
            Assert.That(raider.Position.X, Is.InRange(x - 12.5f, x + 5f));

            Run(combat, chain, ref x, Cruise, 48f);
            raider = Find(combat, id);
            Assert.That(raider.IsActive && raider.Stage == RaiderStage.Escort, Is.True, "Bir dakika sonra da peşimizde olmalı.");
            Assert.That(raider.Position.X, Is.InRange(x - 12.5f, x + 5f));
            Assert.That(shots, Is.InRange(26, 30), "Saldırı baştan sona sürmeli.");
            Assert.That(impacts, Is.EqualTo(0));

            float lost = 0f;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                lost += n.Value.MaxIntegrity - n.Value.Integrity;
            }

            // Üçüncü isabette kopan vagonların aldığı hasar da sayılır
            for (int s = 0; s < chain.MaxDetachedSegmentSlots; s++)
            {
                for (DLNode<ShipModuleState> n = chain.GetDetachedSegment(s).Head; n != null; n = n.Next)
                {
                    lost += n.Value.MaxIntegrity - n.Value.Integrity;
                }
            }

            Assert.That(lost, Is.EqualTo(shots * 8f).Within(1e-3f));
        }

        [TestCase(RaiderType.Heavy, 1.5f)]
        [TestCase(RaiderType.Hunter, 1.5f)]
        [TestCase(RaiderType.Heavy, 3f)]
        [TestCase(RaiderType.Hunter, 3f)]
        public void Boost_DoesNotShakeOffRaiders_TheyKeepShooting(RaiderType type, float boost)
        {
            ShipChain chain = CreateTrain(turret: false);
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Run(combat, chain, ref x, Cruise, 1f);
            int id = combat.SpawnRaider(chain, type, ThreatSide.Top, 0f);
            Run(combat, chain, ref x, Cruise, 4f);
            Run(combat, chain, ref x, Cruise * boost, 11f);
            int shots = 0;
            combat.RaiderFired += _ => shots++;
            Run(combat, chain, ref x, Cruise * boost, 20f);

            SideThreatState raider = Find(combat, id);
            Assert.That(raider.IsActive && raider.Stage == RaiderStage.Escort, Is.True);
            Assert.That(shots, Is.GreaterThanOrEqualTo(9), "Hızlanan trene de ateş etmeyi sürdürmeli.");
        }

        [Test]
        public void TurretAndFocus_DestroyRaider_AndShotCarriesTargetPosition()
        {
            ShipChain chain = CreateTrain(turret: true);
            CorridorCombatSimulation combat = CreateCombat();
            int hits = 0;
            TurretShotEvent last = default;
            combat.TurretFired += shot =>
            {
                hits++;
                last = shot;
            };

            float x = 0f;
            Run(combat, chain, ref x, Cruise, 1f);
            int id = combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            Assert.That(combat.SetFocusTarget(id), Is.True);
            Run(combat, chain, ref x, Cruise, 12f);

            Assert.That(hits, Is.EqualTo(3));
            Assert.That(last.TargetThreatId, Is.EqualTo(id));
            Assert.That(last.TargetDestroyed, Is.True);
            Assert.That(last.TargetPosition.Z, Is.GreaterThan(1f));
            Assert.That(combat.CountRaiders(), Is.EqualTo(0));
        }

        [Test]
        public void Spawn_RespectsShipLimit_AndWaitsForAsteroidShower()
        {
            ShipChain chain = CreateTrain(turret: false);
            CorridorCombatSimulation combat = CreateCombat();
            Assert.That(combat.SpawnRaider(chain, RaiderType.Heavy, ThreatSide.Top, 0f), Is.GreaterThan(0));
            Assert.That(combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Bottom, 0f), Is.GreaterThan(0));
            Assert.That(combat.SpawnRaider(chain, RaiderType.Heavy, ThreatSide.Top, 0f), Is.EqualTo(0));

            combat.Clear();
            combat.TriggerAsteroidShower(0f, 0f);
            Assert.That(combat.SpawnRaider(chain, RaiderType.Heavy, ThreatSide.Top, 0f), Is.EqualTo(0));
        }

        [Test]
        public void WithdrawRaiders_ClearsField_WithoutMoreShots()
        {
            ShipChain chain = CreateTrain(turret: false);
            CorridorCombatSimulation combat = CreateCombat();
            float x = 0f;
            Run(combat, chain, ref x, Cruise, 1f);
            combat.SpawnRaider(chain, RaiderType.Hunter, ThreatSide.Top, 0f);
            Run(combat, chain, ref x, Cruise, 6f);
            int shots = 0;
            combat.RaiderFired += _ => shots++;
            combat.WithdrawRaiders();
            Run(combat, chain, ref x, Cruise, 5f);
            Assert.That(shots, Is.EqualTo(0));
            Assert.That(combat.CountRaiders(), Is.EqualTo(0));
        }
    }
}
