using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Yatay koridor uçuşu (kilitli eksen, kütle ölçekleme, yakıt tüketimi)
    /// ve <see cref="CorridorCombatSimulation"/> (üst/alt yan tehditler, <c>SplitAfter</c> kopma, taret otomatik
    /// en yakın hedef + Tıkla-Odaklan önceliği) birim ve Zero-GC testleri.
    /// </summary>
    public class CorridorAndDefenseTests
    {
        private const float FixedDt = 0.02f;

        // ================================================================== Yatay Koridor + Kütle + Yakıt

        [Test]
        public void HorizontalCorridorFlight_IgnoresTurn_ScalesWithFreightMass_AndConsumesFuel()
        {
            var spec = new ShipFlightSpec(
                mainThrust: 20f,
                reverseThrust: 12f,
                turnSpeedRadians: 3f,
                maxSpeed: 30f,
                linearDrag: 0f,
                boostMultiplier: 1.5f,
                fuelBurnPerSecond: 10f,
                boostFuelMultiplier: 2f,
                referenceMass: 25f);

            // +X yatay koridor ekseni (Heading = +π/2)
            float horizontalHeading = MathF.PI * 0.5f;
            var lightShip = new ShipFlightSimulation(spec, new ShipFlightState(
                FlightVector2.Zero, FlightVector2.Zero, horizontalHeading, 0f, fuel: 10f, maxFuel: 10f));
            var heavyShip = new ShipFlightSimulation(spec, new ShipFlightState(
                FlightVector2.Zero, FlightVector2.Zero, horizontalHeading, 0f, fuel: 10f, maxFuel: 10f));

            // Turn = +1 verilse bile yönelim asla değişmemeli ve Z ekseni 0 kalmalı
            var gasAndTurn = new ShipFlightInput(throttle: 1f, turn: 1f, boost: false);
            for (int i = 0; i < 25; i++)
            {
                lightShip.Step(in gasAndTurn, FixedDt, totalMass: 25f);
                heavyShip.Step(in gasAndTurn, FixedDt, totalMass: 100f); // Ağır Freight vagonları
            }

            Assert.That(lightShip.State.HeadingRadians, Is.EqualTo(horizontalHeading).Within(1e-5f));
            Assert.That(lightShip.State.Position.Z, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(lightShip.State.Position.X, Is.GreaterThan(0f));
            Assert.That(lightShip.State.Speed, Is.GreaterThan(heavyShip.State.Speed),
                "Ağır Freight yüklü mekik daha yavaş ivmelenmeli.");
            Assert.That(lightShip.State.Fuel, Is.EqualTo(5f).Within(1e-3f));

            // 1 sn daha tam gaz -> yakıt biter, ileri itki durur
            for (int i = 0; i < 50; i++)
            {
                lightShip.Step(in gasAndTurn, FixedDt, totalMass: 25f);
            }

            Assert.That(lightShip.State.IsOutOfFuel, Is.True);
            float speedWhenEmpty = lightShip.State.Speed;
            lightShip.Step(in gasAndTurn, FixedDt, totalMass: 25f);
            Assert.That(lightShip.State.Speed, Is.EqualTo(speedWhenEmpty).Within(1e-4f));

            // Yakıt doldurma çalışmalı
            lightShip.Refuel(4f);
            Assert.That(lightShip.State.Fuel, Is.EqualTo(4f).Within(1e-4f));
        }

        // ================================================================== Yan Tehditler & Taret Savunma

        [Test]
        public void SideThreat_WarningThenImpact_DetachesWagonViaSplitAfter()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 50f, spacing: 2.5f));
            chain.AddModuleLast(new ModuleSpec(2, ModuleKind.Passenger, 12f, 15, maxIntegrity: 80f, spacing: 2.5f));

            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 10f);
            int warnings = 0;
            int launches = 0;
            ThreatImpactEvent lastImpact = default;

            combat.ThreatWarningStarted += _ => warnings++;
            combat.ThreatLaunched += _ => launches++;
            combat.ThreatImpactedModule += e => lastImpact = e;

            // Üst kenardan Biyo-Kargo vagonunu dik kesecek sabit yan hatlı asteroid
            FlightVector2 targetPos = bio.Value.Position;
            combat.SpawnSideThreat(
                ThreatKind.Asteroid,
                ThreatSide.Top,
                spawnPosition: new FlightVector2(targetPos.X, targetPos.Z + 6f),
                velocity: new FlightVector2(0f, -10f),
                warningSeconds: 0.5f,
                lifetimeSeconds: 3f,
                hitPoints: 100f,
                damage: 60f,
                hitRadius: 1.2f);

            Assert.That(warnings, Is.EqualTo(1));
            Assert.That(launches, Is.EqualTo(0));

            // 0.4 sn: hâlâ uyarı aşamasında, hareket etmez
            combat.Step(chain, 0.4f);
            Assert.That(launches, Is.EqualTo(0));
            Assert.That(chain.HasDetachedSegment, Is.False);

            // 0.2 sn: uyarı biter ve saldırıya geçer
            combat.Step(chain, 0.2f);
            Assert.That(launches, Is.EqualTo(1));

            // Sabit yan hattan ilerleyip Biyo-Kargo vagonuna çarpar -> SplitAfter ile kopma
            for (int i = 0; i < 40 && !chain.HasDetachedSegment; i++)
            {
                combat.Step(chain, FixedDt);
            }

            Assert.That(chain.HasDetachedSegment, Is.True);
            Assert.That(lastImpact.HitModuleId, Is.EqualTo(bio.Value.ModuleId));
            Assert.That(lastImpact.SegmentDetached, Is.True);
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(0));
        }

        [Test]
        public void TurretDefense_AutoTargetsNearest_AndClickToFocusOverridesPriority()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> turret = chain.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
            FlightVector2 turretPos = turret.Value.Position;

            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 20f, turretDamage: 50f, turretFireInterval: 0.2f);
            int lastShotTargetId = 0;
            int shotsFired = 0;
            combat.TurretFired += e =>
            {
                lastShotTargetId = e.TargetThreatId;
                shotsFired++;
            };

            // Yakın tehdit (mesafe 6) ve uzak tehdit (mesafe 14, ikisi de menzilde)
            int nearId = combat.SpawnSideThreat(
                ThreatKind.Asteroid, ThreatSide.Top,
                new FlightVector2(turretPos.X, turretPos.Z + 6f),
                FlightVector2.Zero, warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 100f, damage: 10f);

            int farId = combat.SpawnSideThreat(
                ThreatKind.Pirate, ThreatSide.Bottom,
                new FlightVector2(turretPos.X, turretPos.Z - 14f),
                FlightVector2.Zero, warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 50f, damage: 10f);

            // Odak yokken taret en yakın tehdide (nearId) ateş etmeli
            combat.Step(chain, FixedDt);
            Assert.That(shotsFired, Is.EqualTo(1));
            Assert.That(lastShotTargetId, Is.EqualTo(nearId));

            // Oyuncu sol tıkla uzak korsanı seçer (Tıkla-Odaklan) -> sonraki atış farId'ye gitmeli ve onu yok etmeli
            Assert.That(combat.SetFocusTarget(farId), Is.True);
            Assert.That(combat.FocusedThreatId, Is.EqualTo(farId));

            combat.Step(chain, 0.25f);
            Assert.That(shotsFired, Is.EqualTo(2));
            Assert.That(lastShotTargetId, Is.EqualTo(farId));
            Assert.That(combat.FocusedThreatId, Is.EqualTo(0), "Odak hedef yok edildiğinde odak otomatik temizlenmeli.");
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(1));

            // Odak temizlendikten sonra taret kalan en yakın tehdide (nearId) dönüp onu da yok etmeli
            combat.Step(chain, 0.25f);
            Assert.That(lastShotTargetId, Is.EqualTo(nearId));
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(0));
        }

        [Test]
        public void CorridorCombat_StepLoop_AllocatesZeroGCMemory()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            chain.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 20f, turretDamage: 50f, turretFireInterval: 0.1f);

            TestDelegate cycle = () =>
            {
                int id = combat.SpawnSideThreat(
                    ThreatKind.Pirate, ThreatSide.Top,
                    new FlightVector2(0f, 10f), new FlightVector2(0f, -1f),
                    warningSeconds: 0f, lifetimeSeconds: 5f, hitPoints: 50f, damage: 10f);
                combat.SetFocusTarget(id);
                combat.Step(chain, FixedDt);
                combat.Clear();
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }
    }
}
