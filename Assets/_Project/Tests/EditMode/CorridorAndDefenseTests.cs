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
                ThreatKind.SingleAsteroid,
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

            // Sabit yan hattan ilerleyip merkez %60 bölgeye çarpar -> BioCargo %0'da Remove ile silinir ve Passenger kopar
            for (int i = 0; i < 40 && !chain.HasDetachedSegment; i++)
            {
                combat.Step(chain, FixedDt);
            }

            Assert.That(chain.HasDetachedSegment, Is.True);
            Assert.That(lastImpact.HitZone, Is.EqualTo(ModuleHitZone.CenterBody));
            Assert.That(lastImpact.HitModuleId, Is.EqualTo(bio.Value.ModuleId));
            Assert.That(lastImpact.SegmentDetached, Is.True);
            Assert.That(bio.IsLinked, Is.False);
            Assert.That(combat.ActiveThreatCount, Is.EqualTo(0));
        }

        [Test]
        public void CouplingZoneHit_FrontOrRearTwentyPercent_SnapsWithSplitAfterWithoutExplosion()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 80f, spacing: 2.5f));
            DLNode<ShipModuleState> freight = chain.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 25f, 40, maxIntegrity: 140f, spacing: 2.5f));

            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7f);
            ThreatImpactEvent lastImpact = default;
            combat.ThreatImpactedModule += e => lastImpact = e;

            // 1. Ön %20 bağlantı bölgesine darbe (bio.Position.X + 0.9f -> normalizedAlong = +0.72 >= 0.6)
            FlightVector2 bioPos = bio.Value.Position;
            combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid, ThreatSide.Top,
                new FlightVector2(bioPos.X + 0.9f, bioPos.Z + 0.5f),
                new FlightVector2(0f, -10f),
                warningSeconds: 0f, lifetimeSeconds: 2f, hitPoints: 50f, damage: 90f, hitRadius: 1.3f);

            combat.Step(chain, FixedDt);
            Assert.That(lastImpact.HitZone, Is.EqualTo(ModuleHitZone.FrontCoupling));
            Assert.That(lastImpact.SegmentDetached, Is.True);
            Assert.That(lastImpact.Damage, Is.EqualTo(0f), "Bağlantı darbesinde gövde patlaması olmamalı.");
            Assert.That(bio.Value.Integrity, Is.EqualTo(80f).Within(1e-4f));
            Assert.That(chain.AttachedCount, Is.EqualTo(1));
            Assert.That(chain.DetachedCount, Is.EqualTo(2));

            // 2. Arka %20 bağlantı bölgesine darbe (yeni zincirde Freight arka bağlantısı)
            var chain2 = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> bio2 = chain2.AddModuleLast(new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 80f, spacing: 2.5f));
            chain2.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 25f, 40, maxIntegrity: 140f, spacing: 2.5f));

            FlightVector2 bio2Pos = bio2.Value.Position;
            combat.Clear();
            combat.SpawnSideThreat(
                ThreatKind.Pirate, ThreatSide.Top,
                new FlightVector2(bio2Pos.X - 0.9f, bio2Pos.Z + 0.5f),
                new FlightVector2(0f, -10f),
                warningSeconds: 0f, lifetimeSeconds: 2f, hitPoints: 50f, damage: 90f, hitRadius: 1.3f);

            combat.Step(chain2, FixedDt);
            Assert.That(lastImpact.HitZone, Is.EqualTo(ModuleHitZone.RearCoupling));
            Assert.That(lastImpact.SegmentDetached, Is.True);
            Assert.That(chain2.AttachedCount, Is.EqualTo(2));
            Assert.That(chain2.DetachedCount, Is.EqualTo(1));
        }

        [Test]
        public void MalfunctioningTurret_AtOrBelowThirtyPercent_StopsFiringUntilRepaired()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> turret = chain.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
            chain.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 25f, 40, maxIntegrity: 140f, spacing: 2.5f, spareParts: 2));

            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7.0f, turretDamage: 50f, turretFireInterval: 0.2f);
            int shotsFired = 0;
            combat.TurretFired += _ => shotsFired++;

            // Taret <= %30 sarı arızaya düşerse menzildeki tehdide ateş edemez
            chain.ApplyDamage(turret, 75f);
            Assert.That(turret.Value.IsTurretOperational, Is.False);

            FlightVector2 turretPos = turret.Value.Position;
            combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid, ThreatSide.Top,
                new FlightVector2(turretPos.X, turretPos.Z + 3.0f),
                FlightVector2.Zero, warningSeconds: 0f, lifetimeSeconds: 5f, hitPoints: 50f, damage: 10f);

            combat.Step(chain, FixedDt);
            Assert.That(shotsFired, Is.EqualTo(0));

            // Dururken 5 sn tamir kitiyle %100 onarılınca tekrar ateş etmeli
            Assert.That(chain.TryAddRepairKit(1), Is.True);
            Assert.That(chain.TryStartRepair(currentSpeed: 0f).Succeeded, Is.True);
            Assert.That(chain.StepRepair(ShipChain.RepairDurationSeconds, currentSpeed: 0f, out RepairResult repaired), Is.True);
            Assert.That(repaired.Succeeded, Is.True);
            Assert.That(turret.Value.Integrity, Is.EqualTo(turret.Value.MaxIntegrity).Within(1e-4f));
            Assert.That(chain.RepairKits, Is.EqualTo(0));

            combat.Step(chain, FixedDt);
            Assert.That(shotsFired, Is.EqualTo(1));
        }

        [Test]
        public void TurretDefense_AutoTargetsNearest_AndClickToFocusOverridesPriority()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> turret = chain.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
            FlightVector2 turretPos = turret.Value.Position;

            var combat = new CorridorCombatSimulation(maxThreats: 16, turretDamage: 50f, turretFireInterval: 0.2f);
            Assert.That(combat.TurretRange, Is.EqualTo(7.0f));
            int lastShotTargetId = 0;
            int shotsFired = 0;
            combat.TurretFired += e =>
            {
                lastShotTargetId = e.TargetThreatId;
                shotsFired++;
            };

            // Yakın tehdit (mesafe 3.0) ve uzak tehdit (mesafe 6.0, ikisi de 7.0f yarıçapı içinde)
            int nearId = combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid, ThreatSide.Top,
                new FlightVector2(turretPos.X, turretPos.Z + 3.0f),
                FlightVector2.Zero, warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 100f, damage: 10f);

            int farId = combat.SpawnSideThreat(
                ThreatKind.Pirate, ThreatSide.Bottom,
                new FlightVector2(turretPos.X, turretPos.Z - 6.0f),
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
        public void TurretLimitedRadius_CreatesBlindSpotOnLongTrain()
        {
            // 5 vagonlu uzun tren: Taret yalnızca 1. vagonda (varsayılan 7.0f yarıçap ≈ 3-4 vagon)
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), initialHeadingRadians: MathF.PI * 0.5f);
            DLNode<ShipModuleState> turret = chain.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
            chain.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 25f, 40, maxIntegrity: 140f, spacing: 2.5f));
            chain.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 25f, 40, maxIntegrity: 140f, spacing: 2.5f));
            chain.AddModuleLast(new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 80f, spacing: 2.5f));
            DLNode<ShipModuleState> rearWagon = chain.AddModuleLast(new ModuleSpec(2, ModuleKind.Passenger, 12f, 15, maxIntegrity: 90f, spacing: 2.5f));

            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7.0f, turretDamage: 50f, turretFireInterval: 0.2f);
            int shotsFired = 0;
            combat.TurretFired += _ => shotsFired++;

            // Arka vagonun hizasında (taretin ~10.3m gerisinde, 7.0f dışı kör noktada) tehdit -> taret ateş edememeli
            FlightVector2 rearPos = rearWagon.Value.Position;
            combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid, ThreatSide.Top,
                new FlightVector2(rearPos.X, rearPos.Z + 2.5f),
                FlightVector2.Zero, warningSeconds: 0f, lifetimeSeconds: 5f, hitPoints: 50f, damage: 10f);

            combat.Step(chain, FixedDt);
            Assert.That(shotsFired, Is.EqualTo(0), "Taret 7.0f yarıçap dışındaki kör noktaya ateş edememeli.");

            // Taretin kendi menzilinde (5.0f <= 7.0f) tehdit -> taret ateş etmeli
            FlightVector2 turretPos = turret.Value.Position;
            combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid, ThreatSide.Top,
                new FlightVector2(turretPos.X, turretPos.Z + 5.0f),
                FlightVector2.Zero, warningSeconds: 0f, lifetimeSeconds: 5f, hitPoints: 50f, damage: 10f);

            combat.Step(chain, FixedDt);
            Assert.That(shotsFired, Is.EqualTo(1), "Taret 7.0f yarıçap içindeki tehdide ateş etmeli.");
        }

        [Test]
        public void AsteroidShower_MultiWaveWithGaps_ScalesWithShortcutAndHazard_AndAllocatesZeroGC()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);

            // Güvenli rota vs. Kestirme (yüksek tehlikeli) rota yoğunluk karşılaştırması
            var safeCombat = new CorridorCombatSimulation(maxThreats: 48);
            var shortcutCombat = new CorridorCombatSimulation(maxThreats: 48);

            safeCombat.TriggerAsteroidShower(zoneCenterX: 10f, zoneCenterZ: 0f, hazardFactor: 1.0f, isShortcutRoute: false);
            shortcutCombat.TriggerAsteroidShower(zoneCenterX: 10f, zoneCenterZ: 0f, hazardFactor: 2.2f, isShortcutRoute: true);

            Assert.That(shortcutCombat.CurrentShower.TotalWaves, Is.GreaterThan(safeCombat.CurrentShower.TotalWaves));
            Assert.That(shortcutCombat.CurrentShower.AsteroidsPerWave, Is.GreaterThan(safeCombat.CurrentShower.AsteroidsPerWave));
            Assert.That(shortcutCombat.CurrentShower.WaveGapSeconds, Is.LessThan(safeCombat.CurrentShower.WaveGapSeconds));

            // Çok dalgalı yağmur zamanlayıcısı tüm dalgaları boşluklarla üretip sonunda bitmeli
            int wavesSpawned = 0;
            int endedCount = 0;
            safeCombat.AsteroidShowerWaveSpawned += _ => wavesSpawned++;
            safeCombat.AsteroidShowerEnded += () => endedCount++;

            // İlk dalga Trigger içinde üretilmişti; kalan dalgalar ve ekran dışı yavaş geçiş süreleri boyunca ilerlet
            for (int i = 0; i < 1400 && safeCombat.IsAsteroidShowerActive; i++)
            {
                safeCombat.Step(chain, FixedDt);
            }

            Assert.That(wavesSpawned, Is.EqualTo(safeCombat.CurrentShower.TotalWaves - 1));
            Assert.That(safeCombat.IsAsteroidShowerActive, Is.False);
            Assert.That(endedCount, Is.EqualTo(1));

            // Zero-GC doğrulaması
            TestDelegate showerCycle = () =>
            {
                safeCombat.TriggerAsteroidShower(zoneCenterX: 15f, zoneCenterZ: 0f, hazardFactor: 1.5f, isShortcutRoute: true, baseWaves: 2, baseAsteroidsPerWave: 2);
                for (int i = 0; i < 10; i++)
                {
                    safeCombat.Step(chain, FixedDt);
                }

                safeCombat.Clear();
            };
            showerCycle(); // JIT ısınması

            Assert.That(showerCycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void IdleFuelBurn_AndThrusterMultipliers_ApplyDuringCorridorFlight()
        {
            var spec = new ShipFlightSpec(
                mainThrust: 20f,
                reverseThrust: 10f,
                turnSpeedRadians: 2f,
                maxSpeed: 20f,
                linearDrag: 0f,
                boostMultiplier: 1.5f,
                fuelBurnPerSecond: 4f,
                boostFuelMultiplier: 2f,
                referenceMass: 25f,
                idleFuelBurnPerSecond: 1f);

            var sim = new ShipFlightSimulation(spec, new ShipFlightState(
                FlightVector2.Zero, FlightVector2.Zero, MathF.PI * 0.5f, 0f, fuel: 50f, maxFuel: 50f));

            // Yağmur beklerken (Throttle = 0) rölanti yakıt tüketimi işlemeli
            var idle = new ShipFlightInput(0f, 0f);
            for (int i = 0; i < 50; i++)
            {
                sim.Step(in idle, FixedDt, totalMass: 25f, thrustMultiplier: 1f, maxSpeedMultiplier: 1f, fuelBurnMultiplier: 1.5f);
            }

            Assert.That(sim.State.Fuel, Is.EqualTo(48.5f).Within(1e-3f));

            // Thruster çarpanıyla azami hız 20 * 1.4 = 28 m/s'ye çıkmalı
            var gas = new ShipFlightInput(1f, 0f);
            for (int i = 0; i < 200; i++)
            {
                sim.Step(in gas, FixedDt, totalMass: 25f, thrustMultiplier: 1.5f, maxSpeedMultiplier: 1.4f, fuelBurnMultiplier: 1.3f);
            }

            Assert.That(sim.State.Speed, Is.EqualTo(28f).Within(1e-3f));
        }

        [Test]
        public void CorridorCombat_StepLoop_AllocatesZeroGCMemory()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            chain.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7.0f, turretDamage: 50f, turretFireInterval: 0.1f);

            TestDelegate cycle = () =>
            {
                int id = combat.SpawnSideThreat(
                    ThreatKind.Pirate, ThreatSide.Top,
                    new FlightVector2(0f, 5f), new FlightVector2(0f, -1f),
                    warningSeconds: 0f, lifetimeSeconds: 5f, hitPoints: 50f, damage: 10f);
                combat.SetFocusTarget(id);
                combat.Step(chain, FixedDt);
                combat.Clear();
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void SideThreat_ImpactsDetachedSegment_Malfunctions_DoesNotSubSplit_DestroysAtZero_ZeroGC()
        {
            static ShipChain CreateDetachedTestChain(
                out DLNode<ShipModuleState> cryoNode,
                out DLNode<ShipModuleState> freightNode,
                out DLNode<ShipModuleState> turretNode)
            {
                var c = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), initialHeadingRadians: MathF.PI * 0.5f);
                DLNode<ShipModuleState> bio = c.AddModuleLast(new ModuleSpec(1, ModuleKind.BioCargo, 10f, 10, maxIntegrity: 100f, spacing: 2.5f));
                cryoNode = c.AddModuleLast(new ModuleSpec(5, ModuleKind.FuelCryo, 14f, 0, maxIntegrity: 100f, fuelCapacity: 80f, cryoCoolingFactor: 0.5f, spacing: 2.5f, cryoExplosionSplashDamage: 0f));
                freightNode = c.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 25f, 30, maxIntegrity: 100f, spacing: 2.5f, spareParts: 2));
                turretNode = c.AddModuleLast(new ModuleSpec(4, ModuleKind.Turret, 15f, 0, maxIntegrity: 100f, spacing: 2.5f));
                c.TryBreakAfter(bio);
                return c;
            }

            ShipChain chain = CreateDetachedTestChain(
                out DLNode<ShipModuleState> cryo,
                out DLNode<ShipModuleState> freight,
                out DLNode<ShipModuleState> turret);
            var combat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7.0f, turretDamage: 25f, turretFireInterval: 0.5f);

            ThreatImpactEvent lastImpact = default;
            int destroyedCount = 0;
            combat.ThreatImpactedModule += e => lastImpact = e;
            chain.ModuleDestroyed += _ => destroyedCount++;

            // 1. Kopuk Freight gövdesine yan tehdit -> Sarı Arıza (<= %30)
            combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid,
                ThreatSide.Top,
                new FlightVector2(freight.Value.Position.X, 0.4f),
                new FlightVector2(0f, -20f),
                warningSeconds: 0f,
                lifetimeSeconds: 2f,
                hitPoints: 100f,
                damage: 75f,
                hitRadius: 1.0f);
            combat.Step(chain, FixedDt);

            Assert.That(lastImpact.HitModuleId, Is.EqualTo(freight.Value.ModuleId));
            Assert.That(lastImpact.HitZone, Is.EqualTo(ModuleHitZone.CenterBody));
            Assert.That(freight.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));

            // 2. Kopuk Freight arka ucuna yan tehdit -> alt-bölünme yapılmaz, normal hasar işler
            combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid,
                ThreatSide.Top,
                new FlightVector2(freight.Value.Position.X - 0.9f, 0.4f),
                new FlightVector2(0f, -20f),
                warningSeconds: 0f,
                lifetimeSeconds: 2f,
                hitPoints: 100f,
                damage: 10f,
                hitRadius: 1.2f);
            combat.Step(chain, FixedDt);

            Assert.That(lastImpact.HitModuleId, Is.EqualTo(freight.Value.ModuleId));
            Assert.That(lastImpact.HitZone, Is.EqualTo(ModuleHitZone.CenterBody));
            Assert.That(lastImpact.Damage, Is.EqualTo(10f));
            Assert.That(lastImpact.SegmentDetached, Is.False);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(1));
            Assert.That(freight.Value.Integrity, Is.EqualTo(15f).Within(1e-4f));

            // 3. Kopuk Freight, Turret ve Cryo %0'a inip yok olur -> slot 0 temizlenir
            combat.SpawnSideThreat(ThreatKind.Pirate, ThreatSide.Bottom, new FlightVector2(freight.Value.Position.X, -0.4f), new FlightVector2(0f, 20f), 0f, 2f, 100f, 50f, 1.0f);
            combat.Step(chain, FixedDt);
            combat.SpawnSideThreat(ThreatKind.Pirate, ThreatSide.Bottom, new FlightVector2(turret.Value.Position.X, -0.4f), new FlightVector2(0f, 20f), 0f, 2f, 100f, 100f, 1.0f);
            combat.Step(chain, FixedDt);
            combat.SpawnSideThreat(ThreatKind.Pirate, ThreatSide.Bottom, new FlightVector2(cryo.Value.Position.X, -0.4f), new FlightVector2(0f, 20f), 0f, 2f, 100f, 100f, 1.0f);
            combat.Step(chain, FixedDt);

            Assert.That(destroyedCount, Is.EqualTo(3));
            Assert.That(chain.IsDetachedSegmentActive(0), Is.False);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(0));

            // 4. Zero-GC doğrulaması: kopuk arıza + hasar + yok olma döngüsü 0 byte tahsis etmeli
            ShipChain warmupChain = CreateDetachedTestChain(out DLNode<ShipModuleState> wCryo, out DLNode<ShipModuleState> wFreight, out DLNode<ShipModuleState> wTurret);
            var warmupCombat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7.0f, turretDamage: 25f, turretFireInterval: 0.5f);
            ShipChain measureChain = CreateDetachedTestChain(out DLNode<ShipModuleState> mCryo, out DLNode<ShipModuleState> mFreight, out DLNode<ShipModuleState> mTurret);
            var measureCombat = new CorridorCombatSimulation(maxThreats: 16, turretRange: 7.0f, turretDamage: 25f, turretFireInterval: 0.5f);

            static void RunCycle(
                ShipChain c,
                CorridorCombatSimulation sim,
                DLNode<ShipModuleState> cr,
                DLNode<ShipModuleState> fr,
                DLNode<ShipModuleState> tr)
            {
                sim.SpawnSideThreat(ThreatKind.SingleAsteroid, ThreatSide.Top, new FlightVector2(fr.Value.Position.X, 0.4f), new FlightVector2(0f, -20f), 0f, 2f, 100f, 75f, 1.0f);
                sim.Step(c, FixedDt);
                sim.SpawnSideThreat(ThreatKind.SingleAsteroid, ThreatSide.Top, new FlightVector2(fr.Value.Position.X - 0.9f, 0.4f), new FlightVector2(0f, -20f), 0f, 2f, 100f, 30f, 1.2f);
                sim.Step(c, FixedDt);
                sim.SpawnSideThreat(ThreatKind.Pirate, ThreatSide.Bottom, new FlightVector2(tr.Value.Position.X, -0.4f), new FlightVector2(0f, 20f), 0f, 2f, 100f, 100f, 1.0f);
                sim.Step(c, FixedDt);
                sim.SpawnSideThreat(ThreatKind.Pirate, ThreatSide.Bottom, new FlightVector2(cr.Value.Position.X, -0.4f), new FlightVector2(0f, 20f), 0f, 2f, 100f, 100f, 1.0f);
                sim.Step(c, FixedDt);
            }

            RunCycle(warmupChain, warmupCombat, wCryo, wFreight, wTurret); // JIT ısınması
            TestDelegate gcCheck = () => RunCycle(measureChain, measureCombat, mCryo, mFreight, mTurret);
            Assert.That(gcCheck, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void AsteroidShower_SameSeedIsDeterministic_AndZeroSeedFallsBackToDefaultConstant()
        {
            // XorShift32 seed == 0 -> DefaultSeed (0x6D2B79F5u) doğrulaması
            var zeroRng = new XorShift32(0u);
            var defaultRng = new XorShift32(XorShift32.DefaultSeed);
            Assert.That(zeroRng.State, Is.EqualTo(0x6D2B79F5u));
            for (int i = 0; i < 8; i++)
            {
                Assert.That(zeroRng.NextUInt(), Is.EqualTo(defaultRng.NextUInt()));
            }

            // Aynı seed ile iki farklı simülasyon birebir aynı yağmur kümesini üretmelidir
            var simA = new CorridorCombatSimulation(maxThreats: 48);
            var simB = new CorridorCombatSimulation(maxThreats: 48);

            const uint testSeed = 0x13579BDFu;
            simA.TriggerAsteroidShower(zoneCenterX: 12f, zoneCenterZ: 0f, hazardFactor: 1.5f, isShortcutRoute: true, baseWaves: 2, baseAsteroidsPerWave: 4, seed: testSeed);
            simB.TriggerAsteroidShower(zoneCenterX: 12f, zoneCenterZ: 0f, hazardFactor: 1.5f, isShortcutRoute: true, baseWaves: 2, baseAsteroidsPerWave: 4, seed: testSeed);

            Assert.That(simA.HasActiveShowerCluster, Is.True);
            Assert.That(simA.ActiveShowerClusterCenter.X, Is.EqualTo(12f).Within(1e-5f));
            Assert.That(simA.ActiveShowerClusterCenter.Z, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(simA.ActiveShowerSide, Is.EqualTo(simB.ActiveShowerSide));
            Assert.That(simA.ActiveThreatCount, Is.EqualTo(simB.ActiveThreatCount));
            Assert.That(simA.ActiveThreatCount, Is.GreaterThan(0));

            for (int i = 0; i < simA.MaxThreats; i++)
            {
                ref readonly SideThreatState a = ref simA.GetThreatSlot(i);
                ref readonly SideThreatState b = ref simB.GetThreatSlot(i);
                Assert.That(a.IsActive, Is.EqualTo(b.IsActive));
                if (!a.IsActive)
                {
                    continue;
                }

                Assert.That(a.Side, Is.EqualTo(b.Side));
                Assert.That(a.Position.X, Is.EqualTo(b.Position.X).Within(1e-5f));
                Assert.That(a.Position.Z, Is.EqualTo(b.Position.Z).Within(1e-5f));
                Assert.That(a.Velocity.X, Is.EqualTo(b.Velocity.X).Within(1e-5f));
                Assert.That(a.Velocity.Z, Is.EqualTo(b.Velocity.Z).Within(1e-5f));
                Assert.That(a.SpawnDelay, Is.EqualTo(b.SpawnDelay).Within(1e-5f));
                Assert.That(a.SizeScale, Is.EqualTo(b.SizeScale).Within(1e-5f));
                Assert.That(a.HitPoints, Is.EqualTo(b.HitPoints).Within(1e-5f));
                Assert.That(a.HitRadius, Is.EqualTo(b.HitRadius).Within(1e-5f));
            }
        }

        [Test]
        public void AsteroidShower_SingleSideCluster_VariesOffsetDelaySpeedAngleSize_WithinBounds_AndZeroGC()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            var combat = new CorridorCombatSimulation(maxThreats: 64);

            const float centerX = 20f;
            const float halfWidth = 8f;
            const float baseSpeed = 10f;
            float effectiveHalfWidth = halfWidth * CorridorCombatSimulation.ShowerSpreadMultiplier;
            float effectiveBaseSpeed = baseSpeed * CorridorCombatSimulation.ShowerSpeedScale;
            const float maxAllowedAngleRad = 12f * (MathF.PI / 180f);

            int inspectedCount = 0;
            float minOffsetX = float.MaxValue, maxOffsetX = float.MinValue;
            float minDelay = float.MaxValue, maxDelay = float.MinValue;
            float minSpeed = float.MaxValue, maxSpeed = float.MinValue;
            float minAngle = float.MaxValue, maxAngle = float.MinValue;
            float minSize = float.MaxValue, maxSize = float.MinValue;
            float minHp = float.MaxValue, maxHp = float.MinValue;

            ThreatSide expectedSide = ThreatSide.Top;
            bool sideCaptured = false;

            combat.ThreatWarningStarted += t =>
            {
                if (t.Kind != ThreatKind.ShowerAsteroid)
                {
                    return;
                }

                if (!sideCaptured)
                {
                    expectedSide = t.Side;
                    sideCaptured = true;
                }

                Assert.That(t.Side, Is.EqualTo(expectedSide), "Tek bir yağmur olayındaki tüm taşlar aynı yan yönden gelmelidir.");

                float offsetX = t.Position.X - centerX;
                Assert.That(MathF.Abs(offsetX), Is.LessThanOrEqualTo(effectiveHalfWidth + 1e-4f));

                float speed = t.Velocity.Length;
                Assert.That(speed, Is.InRange(effectiveBaseSpeed * 0.75f, effectiveBaseSpeed * 1.25f));

                float angleRad = MathF.Atan2(t.Velocity.X, MathF.Abs(t.Velocity.Z));
                Assert.That(MathF.Abs(angleRad), Is.LessThanOrEqualTo(maxAllowedAngleRad + 1e-4f));

                Assert.That(t.SpawnDelay, Is.GreaterThanOrEqualTo(0f));
                Assert.That(t.SizeScale, Is.InRange(0.65f, 1.45f));

                if (offsetX < minOffsetX) minOffsetX = offsetX;
                if (offsetX > maxOffsetX) maxOffsetX = offsetX;
                if (t.SpawnDelay < minDelay) minDelay = t.SpawnDelay;
                if (t.SpawnDelay > maxDelay) maxDelay = t.SpawnDelay;
                if (speed < minSpeed) minSpeed = speed;
                if (speed > maxSpeed) maxSpeed = speed;
                if (angleRad < minAngle) minAngle = angleRad;
                if (angleRad > maxAngle) maxAngle = angleRad;
                if (t.SizeScale < minSize) minSize = t.SizeScale;
                if (t.SizeScale > maxSize) maxSize = t.SizeScale;
                if (t.HitPoints < minHp) minHp = t.HitPoints;
                if (t.HitPoints > maxHp) maxHp = t.HitPoints;
                inspectedCount++;
            };

            combat.TriggerAsteroidShower(
                zoneCenterX: centerX,
                zoneCenterZ: 0f,
                laneEdgeOffsetZ: 14f,
                hazardFactor: 1.2f,
                isShortcutRoute: false,
                baseWaves: 3,
                baseAsteroidsPerWave: 5,
                baseWaveGapSeconds: 1.5f,
                warningSeconds: 0.6f,
                asteroidSpeed: baseSpeed,
                hitPoints: 40f,
                damage: 30f,
                zoneHalfWidth: halfWidth,
                seed: 424242u);

            Assert.That(combat.HasActiveShowerCluster, Is.True);
            Assert.That(combat.ActiveShowerSide, Is.EqualTo(expectedSide));

            // 3 dalganın tamamı üretilene kadar ilerlet
            for (int i = 0; i < 200; i++)
            {
                combat.Step(chain, FixedDt);
            }

            Assert.That(inspectedCount, Is.EqualTo(15));
            Assert.That(maxOffsetX - minOffsetX, Is.GreaterThan(2f), "OffsetX değerleri tekdüze olmamalı.");
            Assert.That(maxDelay - minDelay, Is.GreaterThan(0.05f), "SpawnDelay değerleri çeşitlilik göstermeli.");
            Assert.That(maxSpeed - minSpeed, Is.GreaterThan(0.5f), "SpeedJitter değerleri çeşitlilik göstermeli.");
            Assert.That(maxAngle - minAngle, Is.GreaterThan(0.05f), "AngleJitter değerleri çeşitlilik göstermeli.");
            Assert.That(maxSize - minSize, Is.GreaterThan(0.15f), "Boyut çeşitliliği olmalı.");
            Assert.That(maxHp - minHp, Is.GreaterThan(5f), "Can (HP) çeşitliliği olmalı.");

            // Zero-GC doğrulaması
            var gcCombat = new CorridorCombatSimulation(maxThreats: 64);
            TestDelegate clusterCycle = () =>
            {
                gcCombat.TriggerAsteroidShower(
                    zoneCenterX: 15f,
                    zoneCenterZ: 0f,
                    hazardFactor: 1.5f,
                    isShortcutRoute: true,
                    baseWaves: 2,
                    baseAsteroidsPerWave: 4,
                    seed: 98765u);
                _ = gcCombat.HasActiveShowerCluster;
                _ = gcCombat.ActiveShowerClusterCenter;
                for (int i = 0; i < 15; i++)
                {
                    gcCombat.Step(chain, FixedDt);
                }

                gcCombat.Clear();
            };
            clusterCycle(); // JIT ısınması
            Assert.That(clusterCycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void AsteroidCollision_SeparatesOverlap_DeflectsSmallerMore_DamagesAndFragmentsLargeAsteroid_ZeroGC()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);

            // 1. Pozisyon ayrıştırma + küçük taşın büyük taştan daha belirgin sekmesi
            var bounceSim = new CorridorCombatSimulation(maxThreats: 16);
            int smallId = bounceSim.SpawnSideThreat(
                ThreatKind.ShowerAsteroid, ThreatSide.Top,
                spawnPosition: new FlightVector2(10f, 8f),
                velocity: new FlightVector2(1.5f, 0f),
                warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 100f, damage: 15f,
                hitRadius: 0.8f, sizeScale: 0.65f);
            int bigId = bounceSim.SpawnSideThreat(
                ThreatKind.ShowerAsteroid, ThreatSide.Top,
                spawnPosition: new FlightVector2(12.1f, 8f),
                velocity: new FlightVector2(-1.5f, 0f),
                warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 100f, damage: 30f,
                hitRadius: 1.4f, sizeScale: 1.45f);

            bounceSim.Step(chain, FixedDt);

            SideThreatState smallAfter = default;
            SideThreatState bigAfter = default;
            for (int i = 0; i < bounceSim.MaxThreats; i++)
            {
                ref readonly SideThreatState s = ref bounceSim.GetThreatSlot(i);
                if (!s.IsActive) continue;
                if (s.ThreatId == smallId) smallAfter = s;
                if (s.ThreatId == bigId) bigAfter = s;
            }

            float separation = (bigAfter.Position - smallAfter.Position).Length;
            Assert.That(separation, Is.GreaterThanOrEqualTo(smallAfter.HitRadius + bigAfter.HitRadius - 1e-4f),
                "Çarpışan iki asteroid iç içe geçmemelidir.");

            float smallDeltaVx = MathF.Abs(smallAfter.Velocity.X - 1.5f);
            float bigDeltaVx = MathF.Abs(bigAfter.Velocity.X - (-1.5f));
            Assert.That(smallAfter.Velocity.X, Is.LessThan(0f), "Küçük taş geri sekmelidir.");
            Assert.That(smallDeltaVx, Is.GreaterThan(bigDeltaVx),
                "Küçük taş büyük taştan daha belirgin hız/yön değişimi yaşamalıdır.");

            // 2. Yüksek hızlı çarpışmada karşılıklı hasar ve büyük taşın (SizeScale >= 1.15) en fazla 2 tekrar bölünemez parçaya ayrılması
            var shatterSim = new CorridorCombatSimulation(maxThreats: 16);
            shatterSim.SpawnSideThreat(
                ThreatKind.ShowerAsteroid, ThreatSide.Top,
                spawnPosition: new FlightVector2(10f, 8f),
                velocity: new FlightVector2(10f, 0f),
                warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 15f, damage: 35f,
                hitRadius: 1.3f, sizeScale: 1.35f, canFragment: true);
            int survivorId = shatterSim.SpawnSideThreat(
                ThreatKind.SingleAsteroid, ThreatSide.Top,
                spawnPosition: new FlightVector2(12.2f, 8f),
                velocity: new FlightVector2(-10f, 0f),
                warningSeconds: 0f, lifetimeSeconds: 10f, hitPoints: 200f, damage: 25f,
                hitRadius: 1.0f, sizeScale: 1.0f, canFragment: false);

            shatterSim.Step(chain, FixedDt);

            int fragmentCount = 0;
            float survivorHp = 200f;
            for (int i = 0; i < shatterSim.MaxThreats; i++)
            {
                ref readonly SideThreatState s = ref shatterSim.GetThreatSlot(i);
                if (!s.IsActive) continue;
                if (s.ThreatId == survivorId)
                {
                    survivorHp = s.HitPoints;
                }
                else
                {
                    fragmentCount++;
                    Assert.That(s.SizeScale, Is.EqualTo(0.55f).Within(1e-3f));
                    Assert.That(s.CanFragment, Is.False, "Parçalanma sonucu oluşan küçük taşlar tekrar bölünmemelidir.");
                }
            }

            Assert.That(survivorHp, Is.LessThan(200f), "Yüksek hızlı çarpışmada her iki taş da karşılıklı hasar almalıdır.");
            Assert.That(fragmentCount, Is.EqualTo(2), "Büyük taş parçalandığında en fazla 2 küçük parçaya ayrılmalıdır.");

            // 3. Zero-GC doğrulaması (çarpışma + ayrıştırma + sekme + hasar + 2 parçaya bölünme)
            var gcSim = new CorridorCombatSimulation(maxThreats: 16);
            TestDelegate collisionCycle = () =>
            {
                gcSim.SpawnSideThreat(
                    ThreatKind.ShowerAsteroid, ThreatSide.Top,
                    new FlightVector2(10f, 8f), new FlightVector2(10f, 0f),
                    0f, 10f, 15f, 35f, 1.3f, 1.35f, 0f, canFragment: true);
                gcSim.SpawnSideThreat(
                    ThreatKind.SingleAsteroid, ThreatSide.Top,
                    new FlightVector2(12.2f, 8f), new FlightVector2(-10f, 0f),
                    0f, 10f, 200f, 25f, 1.0f, 1.0f, 0f, canFragment: false);
                gcSim.Step(chain, FixedDt);
                gcSim.Clear();
            };
            collisionCycle(); // JIT ısınması
            Assert.That(collisionCycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void OffscreenSlowShowerStone_CrossesCorridorWithoutEarlyCull_AndRespectsSpawnDelay_ZeroGC()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            var combat = new CorridorCombatSimulation(maxThreats: 16, lateralSpawnDistance: 32f);

            Assert.That(combat.LateralSpawnDistance, Is.EqualTo(32f));
            Assert.That(combat.MaxLateralCullDistance, Is.GreaterThanOrEqualTo(50f));

            // 1. SpawnDelay > 0 iken taş çarpışmaya ve Attacking fazına erken girmemeli
            int impacts = 0;
            combat.ThreatImpactedModule += _ => impacts++;

            // Kokpitin tam üzerinde bile olsa SpawnDelay bitmeden çarpışmamalı
            int delayedId = combat.SpawnSideThreat(
                ThreatKind.ShowerAsteroid,
                ThreatSide.Top,
                spawnPosition: new FlightVector2(0f, 0f),
                velocity: new FlightVector2(0f, -4.5f),
                warningSeconds: 0f,
                lifetimeSeconds: 20f,
                hitPoints: 40f,
                damage: 20f,
                hitRadius: 1.2f,
                sizeScale: 1.3f,
                spawnDelay: 0.5f);

            for (int i = 0; i < 20; i++) // 0.40s < 0.50s
            {
                combat.Step(chain, FixedDt);
            }

            Assert.That(impacts, Is.EqualTo(0), "SpawnDelay bitmeden taş çarpışmaya girmemelidir.");
            ref readonly SideThreatState delayedSlot = ref combat.GetThreatSlot(0);
            Assert.That(delayedSlot.ThreatId, Is.EqualTo(delayedId));
            Assert.That(delayedSlot.IsPendingSpawnDelay, Is.True);
            Assert.That(delayedSlot.Phase, Is.EqualTo(ThreatPhase.Warning));
            Assert.That(delayedSlot.Position.Z, Is.EqualTo(0f).Within(1e-5f));

            // 2. Uzak ekran dışından (+32m) gelen yavaş taş (4.5 m/s) erken silinmeden koridoru (Z = 0) geçip -10m altına inebilmeli
            combat.Clear();
            combat.SpawnSideThreat(
                ThreatKind.ShowerAsteroid,
                ThreatSide.Top,
                spawnPosition: new FlightVector2(18f, 32f), // gemiden uzakta, serbest geçiş
                velocity: new FlightVector2(0f, -4.5f),
                warningSeconds: 0.5f,
                lifetimeSeconds: (32f * 2.4f) / 4.5f, // ~17.07s
                hitPoints: 60f,
                damage: 30f,
                hitRadius: 1.3f,
                sizeScale: 1.4f,
                spawnDelay: 0.3f);

            bool crossedZero = false;
            float minZReached = float.MaxValue;
            for (int i = 0; i < 600; i++) // 12.0s (0.5s uyarı + 11.5s * 4.5 = 51.75m yol -> Z ≈ -19.75)
            {
                combat.Step(chain, FixedDt);
                ref readonly SideThreatState s = ref combat.GetThreatSlot(0);
                if (s.IsActive)
                {
                    if (s.Position.Z < minZReached) minZReached = s.Position.Z;
                    if (s.Position.Z <= 0f) crossedZero = true;
                }
            }

            Assert.That(crossedZero, Is.True, "Uzaktan doğan yavaş yağmur taşı erken silinmeden koridor merkezini geçmelidir.");
            Assert.That(minZReached, Is.LessThan(-10f), "Taş koridorun karşı tarafına kadar kesintisiz akmalıdır.");

            // 3. trainSpeed dinamik önleme payı (lead) ve Zero-GC doğrulaması
            combat.Clear();
            combat.SetLateralSpawnDistance(30f);
            combat.TriggerAsteroidShower(zoneCenterX: 10f, zoneCenterZ: 0f, hazardFactor: 1.2f, isShortcutRoute: false, baseWaves: 1, baseAsteroidsPerWave: 3, seed: 777u, trainSpeed: 12f);
            Assert.That(combat.ActiveShowerClusterCenter.X, Is.GreaterThan(30f).And.LessThanOrEqualTo(130f));
            combat.Clear();

            TestDelegate offscreenCycle = () =>
            {
                combat.SetLateralSpawnDistance(30f);
                combat.TriggerAsteroidShower(zoneCenterX: 10f, zoneCenterZ: 0f, hazardFactor: 1.2f, isShortcutRoute: false, baseWaves: 1, baseAsteroidsPerWave: 3, seed: 777u, trainSpeed: 12f);
                for (int i = 0; i < 10; i++)
                {
                    combat.Step(chain, FixedDt);
                }

                combat.Clear();
            };
            offscreenCycle();
            Assert.That(offscreenCycle, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void AsteroidShower_DynamicInterceptionLead_AlignsClusterWithMovingTrain()
        {
            var combat = new CorridorCombatSimulation(maxThreats: 32, lateralSpawnDistance: 24f);
            const float trainSpeed = 14f;
            const float baseAsteroidSpeed = 10f;
            const float warning = 1.0f;

            combat.TriggerAsteroidShower(
                zoneCenterX: 0f,
                zoneCenterZ: 0f,
                laneEdgeOffsetZ: 24f,
                hazardFactor: 1.0f,
                isShortcutRoute: false,
                baseWaves: 2,
                baseAsteroidsPerWave: 4,
                baseWaveGapSeconds: 2.0f,
                warningSeconds: warning,
                asteroidSpeed: baseAsteroidSpeed,
                seed: 12345u,
                trainSpeed: trainSpeed);

            AsteroidShowerState shower = combat.CurrentShower;
            float avgDelay = MathF.Min(0.6f, shower.WaveGapSeconds * 0.35f) * 0.5f;
            float eta = shower.WarningSeconds + avgDelay + (shower.LaneEdgeOffsetZ / shower.AsteroidSpeed);
            float trainXAtArrival = trainSpeed * eta;

            // Sabit hızda giden tren yağmurun ortalama varış anında küme merkezinin içine denk gelmelidir
            float diff = MathF.Abs(combat.ActiveShowerClusterCenter.X - trainXAtArrival);
            Assert.That(diff, Is.LessThanOrEqualTo(shower.ZoneHalfWidth),
                "Dinamik +X önleme payı hareket eden trenin yağmur kümesini geçip gitmesini önlemelidir.");
        }

        [Test]
        public void AsymmetricCameraBounds_EqualizesTopAndBottomReactionTimes_AndAllocatesZeroGC()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);
            var combat = new CorridorCombatSimulation(maxThreats: 32);

            // Asimetrik izometrik kadraj: üst görünür alan geniş (+22m), alt görünür alan dar (-8m)
            combat.SetLateralSpawnBounds(topSpawnZ: 24f, bottomSpawnZ: 10f, topVisibleZ: 22f, bottomVisibleZ: 8f);
            Assert.That(combat.TopSpawnDistance, Is.EqualTo(24f));
            Assert.That(combat.BottomSpawnDistance, Is.EqualTo(10f));
            Assert.That(combat.MaxLateralCullDistance, Is.GreaterThanOrEqualTo(42f));

            combat.GetSidePacing(ThreatSide.Top, baseWarningSeconds: 1.2f, out float topSpawn, out float topWarning, out float topSpeedMult);
            combat.GetSidePacing(ThreatSide.Bottom, baseWarningSeconds: 1.2f, out float bottomSpawn, out float bottomWarning, out float bottomSpeedMult);

            Assert.That(bottomWarning, Is.GreaterThan(topWarning), "Dar alt kenar daha uzun ön uyarı süresi almalıdır.");
            Assert.That(topSpeedMult, Is.GreaterThan(1.2f), "Geniş üst kenar daha yüksek hız çarpanı almalıdır.");
            Assert.That(bottomSpeedMult, Is.LessThan(0.85f), "Dar alt kenar daha düşük hız çarpanı almalıdır.");

            const float baseSpeed = 7.5f;
            float topReaction = topWarning + (topSpawn / (baseSpeed * topSpeedMult));
            float bottomReaction = bottomWarning + (bottomSpawn / (baseSpeed * bottomSpeedMult));

            Assert.That(topReaction, Is.InRange(2.8f, 4.2f));
            Assert.That(bottomReaction, Is.InRange(2.8f, 4.2f));
            Assert.That(MathF.Abs(topReaction - bottomReaction), Is.LessThan(0.75f),
                "Üst ve alt kenar efektif tepki süreleri birbirine yakın olmalıdır.");

            // Zero-GC doğrulaması
            TestDelegate asymmetricCycle = () =>
            {
                combat.SetLateralSpawnBounds(24f, 10f, 22f, 8f);
                combat.GetSidePacing(ThreatSide.Top, 1.2f, out _, out _, out _);
                combat.GetSidePacing(ThreatSide.Bottom, 1.2f, out _, out _, out _);
                combat.TriggerAsteroidShower(0f, 0f, laneEdgeOffsetZ: -1f, hazardFactor: 1.2f, isShortcutRoute: false, baseWaves: 1, baseAsteroidsPerWave: 3, seed: 555u, trainSpeed: 10f);
                for (int i = 0; i < 10; i++)
                {
                    combat.Step(chain, FixedDt);
                }

                combat.Clear();
            };
            asymmetricCycle();
            Assert.That(asymmetricCycle, Is.Not.AllocatingGCMemory());
        }
    }
}
