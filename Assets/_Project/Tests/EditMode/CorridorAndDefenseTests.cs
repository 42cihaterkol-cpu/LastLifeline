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

            // Dururken tamir edilince tekrar ateş etmeli
            RepairResult repaired = chain.TryRepairMalfunctioningModule(currentSpeed: 0f);
            Assert.That(repaired.Succeeded, Is.True);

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

            // İlk dalga Trigger içinde üretilmişti; kalan dalgalar ve yaşam süreleri boyunca ilerlet
            for (int i = 0; i < 600 && safeCombat.IsAsteroidShowerActive; i++)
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
    }
}
