using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Koddan asset'lere taşınan oyun sayıları: asset'teki değer eski değerin aynısı mı
    /// ve her sayı değişince oyun gerçekten değişiyor mu.
    /// </summary>
    public class TuningAssetTests
    {
        private const string Data = "Assets/_Project/Data/";
        private const float Dt = 0.02f;
        private const float East = MathF.PI * 0.5f;

        private static T Load<T>(string name) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(Data + name + ".asset");
            Assert.That(asset != null, Is.True, name + " bulunamadı");
            return asset;
        }

        /// <summary>Bütün alanları yazılış sırasıyla sayıya çevirir.</summary>
        private static float[] Values<T>(T tuning) where T : struct
        {
            FieldInfo[] fields = typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance);
            var values = new float[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                values[i] = Convert.ToSingle(fields[i].GetValue(tuning));
            }

            return values;
        }

        /// <summary>Tek alanı <paramref name="scale"/> ile çarpılmış kopya; diğerleri aynı kalır.</summary>
        private static T Scaled<T>(T tuning, FieldInfo field, float scale) where T : struct
        {
            object box = tuning;
            object value = field.GetValue(box);
            field.SetValue(box, value is int whole ? (object)(int)MathF.Round(whole * scale) : (float)value * scale);
            return (T)box;
        }

        /// <summary>Her alan için, çarpanlardan en az biri sonucu değiştirmelidir; değiştirmiyorsa sayı kullanılmıyordur.</summary>
        private static void AssertEveryFieldMatters<T>(T tuning, Func<T, long> run, params float[] scales) where T : struct
        {
            long original = run(tuning);
            Assert.That(run(tuning), Is.EqualTo(original), "Aynı ayar aynı sonucu vermeli.");
            foreach (FieldInfo field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                bool changed = false;
                for (int i = 0; i < scales.Length && !changed; i++)
                {
                    try
                    {
                        changed = run(Scaled(tuning, field, scales[i])) != original;
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        // Bu çarpan ayarı geçersiz yaptı (ör. en az > en çok); sıradaki çarpan denenir
                    }
                }

                Assert.That(changed, Is.True, typeof(T).Name + "." + field.Name + " oyunu değiştirmiyor");
            }
        }

        private static long Mix(long hash, float value) => (hash * 31L) + BitConverter.ToInt32(BitConverter.GetBytes(value), 0);

        private static ShipChain Train(params ModuleKind[] kinds)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), 3.5f, 0f, new FlightVector2(0f, 0f), East);
            foreach (ModuleKind kind in kinds)
            {
                chain.AddModuleLast(new ModuleSpec(1, kind, 10f, 20, maxIntegrity: 400f));
            }

            MoveTo(chain, 0f);
            return chain;
        }

        private static void MoveTo(ShipChain chain, float x) => chain.UpdateFollow(new FlightVector2(x, 0f), East, x);

        private static long HashScene(long hash, CorridorCombatSimulation combat, ShipChain chain)
        {
            for (int i = 0; i < combat.MaxThreats; i++)
            {
                ref readonly SideThreatState t = ref combat.GetThreatSlot(i);
                if (t.IsActive)
                {
                    hash = Mix(Mix(Mix(Mix(Mix(hash, t.Position.X), t.Position.Z), t.HitPoints), t.SizeScale), t.Damage);
                }
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                hash = Mix(hash, n.Value.Integrity);
            }

            for (int s = 0; s < chain.MaxDetachedSegmentSlots; s++)
            {
                if (chain.IsDetachedSegmentActive(s))
                {
                    hash = Mix(hash, chain.GetDetachedSegment(s).Head.Value.Position.X);
                }
            }

            return hash;
        }

        // ------------------------------------------------------------------ Asset değerleri eskisiyle aynı

        [Test]
        public void TurretAsset_HoldsTheGameValues()
        {
            ModuleDefinition turret = Load<ModuleDefinition>("TurretModuleDef");
            Assert.That(Values(turret.Turret), Is.EqualTo(new[] { 7f, 30f, 0.45f, 25f }));
            Assert.That(turret.ToSpec(4).TurretAmmo, Is.EqualTo(25));
        }

        [Test]
        public void AsteroidAsset_KeepsTheOldValues()
        {
            WaveDefinition waves = Load<WaveDefinition>("AsteroidWaveDef");
            float[] old =
            {
                1.3f, 0.78f, 0.9f, 2.15f, 1.8f, 0.85f, 0.6f, 0.35f,
                0.65f, 0.8f, 0.55f, 1.15f, 0.75f, 0.5f, 1.2f, 0.7f, 0.55f,
                0.7f, // taşın görünen yarıçapı
                0.14f, 0.15f, 0.78f, 1.22f, 10f, 0.85f,
                8f, // değen taşların yana kayma hızı
                0.6f, 1.5f,
                0.4f, 0.9f, 120f,
            };
            Assert.That(Values(waves.Asteroid), Is.EqualTo(old));
            Assert.That(Values(AsteroidTuning.Default), Is.EqualTo(old));
            Assert.That(
                new[] { waves.ShowerEarliestStart, waves.ShowerLatestStart, waves.SkippedTurn, waves.StationClearDistance },
                Is.EqualTo(new[] { 0.2f, 0.6f, 3f, 60f }));
        }

        [Test]
        public void RaiderAsset_KeepsTheOldValues()
        {
            RaiderWaveDefinition raids = Load<RaiderWaveDefinition>("RaiderWaveDef");
            float[] old = { 14f, 16f, 2f, 0.5f, 6f, 0.6f, 1.3f, 1.5f, 1.5f, 2.5f, 0.5f, 3f };
            Assert.That(Values(raids.ToSettings(1f).Flight), Is.EqualTo(old));
            Assert.That(Values(RaiderFlight.Default), Is.EqualTo(old));
            Assert.That(new[] { raids.EarliestStart, raids.LatestStart }, Is.EqualTo(new[] { 0.1f, 0.45f }));
        }

        [Test]
        public void GameRulesAsset_KeepsTheOldValues()
        {
            GameRulesDefinition rules = Load<GameRulesDefinition>("GameRules");
            Assert.That(Values(rules.Wagons), Is.EqualTo(new[] { 12f, 5f, 30f, 2f }));
            Assert.That(rules.Wagons, Is.EqualTo(WagonTuning.Default));
            Assert.That(Values(rules.Tanker), Is.EqualTo(new[] { 4f, 2f, 3f, 42f, 55f }));
            Assert.That(Values(rules.Wreck), Is.EqualTo(new[] { 40f, 70f, 25f, 20f, 20f, 20f, 50f }));
            Assert.That(Values(rules.Salvage), Is.EqualTo(new[] { 3f, 1f, 5f, 3f, 60f, 4f, 80f, 2f }));
            Assert.That(Values(rules.PassengerPatience), Is.EqualTo(new[] { 120f, 0.75f, 1f, 1.25f, 1.5f }));
            Assert.That(Values(rules.Alerts), Is.EqualTo(new[] { 25f, 30f, 20f, 20f, 5f, 6f }));
            Assert.That(new[] { rules.RepairSeconds, rules.RewindHoldSeconds, rules.RewindSpeed }, Is.EqualTo(new[] { 5f, 0.25f, 3f }));

            Assert.That(Values(rules.HullRescue), Is.EqualTo(new[] { 2f, 4f, 4f, 3f, 42f, 55f }));
            Assert.That(rules.HullRescue, Is.EqualTo(HullRescueTuning.Default));
            Assert.That(rules.Tanker, Is.EqualTo(TankerTuning.Default));
            Assert.That(rules.Wreck, Is.EqualTo(WreckTuning.Default));
            Assert.That(rules.Salvage, Is.EqualTo(SalvageTuning.Default));
            Assert.That(rules.PassengerPatience, Is.EqualTo(PassengerPatience.Default));
            Assert.That(rules.Alerts, Is.EqualTo(AlertTuning.Default));
        }

        /// <summary>Patlama ve alev görüntüsü onaylanan boylarda; asset ile koddaki varsayılan aynı.</summary>
        [Test]
        public void EffectAssets_HoldTheApprovedSizes()
        {
            BlastSettings rock = Load<WaveDefinition>("AsteroidWaveDef").Blast;
            BlastSettings raider = Load<RaiderWaveDefinition>("RaiderWaveDef").Blast;
            GameRulesDefinition rules = Load<GameRulesDefinition>("GameRules");
            Assert.That(Values(rock), Is.EqualTo(new[] { 1.45f, 0.5f, 9f }));
            Assert.That(Values(raider), Is.EqualTo(new[] { 2.1f, 0.7f, 14f }));
            Assert.That(Values(rules.WagonBlast), Is.EqualTo(new[] { 3.2f, 1f, 22f }));
            Assert.That(Values(rules.Thrusters), Is.EqualTo(new[] { 0.13f, 0.42f, 0.78f, 0.75f, 1.3f, 0.6f, 1.6f, 0.5f, 3f, 0.08f, 38f }));
            Assert.That(rock, Is.EqualTo(BlastSettings.Rock));
            Assert.That(raider, Is.EqualTo(BlastSettings.Raider));
            Assert.That(rules.WagonBlast, Is.EqualTo(BlastSettings.Wagon));
            Assert.That(rules.Thrusters, Is.EqualTo(ThrusterTuning.Default));
        }

        [Test]
        public void EconomyAsset_HoldsTheGameValues()
        {
            EconomyRules economy = Load<EconomyDefinition>("Economy").ToRules();
            Assert.That(economy.SpecialtyBonusPercent, Is.EqualTo(25));
            Assert.That(economy.SpecialtyFactor, Is.EqualTo(1.25f));
            Assert.That(economy.FallbackValuePerUnit, Is.EqualTo(15f));
            Assert.That(economy.StartPayPercent, Is.EqualTo(60));
            Assert.That(economy.DeliveryPayPercent, Is.EqualTo(100));
        }

        [Test]
        public void FlightAsset_KeepsTheOldValues()
        {
            ShipFlightConfig config = Load<ShipFlightConfig>("DefaultShipFlightConfig");
            ShipFlightSpec spec = config.ToSpec();
            Assert.That(
                new[] { spec.FuelBurnPerSecond, spec.BoostFuelMultiplier, spec.IdleFuelBurnPerSecond, spec.ReferenceMass, spec.MaxMassScale, spec.MassInfluence },
                Is.EqualTo(new[] { 2.5f, 2f, 0.4f, 25f, 1.5f, 0.11f }));
            Assert.That(config.ToHullSpec(), Is.EqualTo(ModuleSpec.CreateHull()));
            Assert.That(
                new[] { config.ToHullSpec().Mass, config.ToHullSpec().MaxIntegrity, config.ToHullSpec().FuelCapacity, config.ToHullSpec().Spacing },
                Is.EqualTo(new[] { 25f, 200f, 100f, 2.5f }));
        }

        // ------------------------------------------------------------------ Her sayı gerçekten kullanılıyor

        private static void SpawnBigStone(CorridorCombatSimulation combat, float x, float z, float hitPoints)
            => combat.SpawnSideThreat(
                ThreatKind.SingleAsteroid, z > 0f ? ThreatSide.Top : ThreatSide.Bottom, new FlightVector2(x, z),
                new FlightVector2(0f, z > 0f ? -6f : 6f), warningSeconds: 0f, lifetimeSeconds: hitPoints / 20f, hitPoints: hitPoints,
                damage: hitPoints * 0.4f, sizeScale: 1.3f);

        /// <summary>Taşların önüne duran 10 birimlik istasyon duvarı.</summary>
        private static StationFootprint Wall()
        {
            var wall = new StationFootprint(-5f, 0f, 5f, 0f);
            wall.AddTriangle(new ModelPoint(-5f, -3f, 0f), new ModelPoint(5f, -3f, 0f), new ModelPoint(0f, 6f, 0f));
            return wall;
        }

        private static long FlyThroughAsteroids(AsteroidTuning tuning)
        {
            long hash = 17;
            for (uint seed = 1; seed <= 6; seed++)
            {
                ShipChain chain = Train(ModuleKind.Turret, ModuleKind.Freight, ModuleKind.Freight, ModuleKind.Freight, ModuleKind.Freight);
                var combat = new CorridorCombatSimulation(maxThreats: 64, turretRange: 7f, turretDamage: 30f, turretFireInterval: 0.45f);
                combat.SetLateralSpawnBounds(24f, 14f, 22f, 12f);
                combat.ConfigureAsteroids(in tuning);
                combat.Stations = new StationObstacles(1);
                combat.Stations.Place(0, Wall(), 70f, 9f);
                float x = 0f;
                for (int i = 0; i < 1000; i++)
                {
                    x += 0.1f;
                    MoveTo(chain, x);
                    chain.StepDetached(Dt);
                    if (i % 500 == 0)
                    {
                        combat.TriggerAsteroidShower(
                            x, 0f, hazardFactor: 2f, trainSpeed: i == 0 ? 5f : 60f, isShortcutRoute: true, zoneHalfWidth: 5f, seed: seed + (uint)i);
                    }

                    if (i % 200 == 50)
                    {
                        // Trenin önünde kafa kafaya gelen iki büyük taş: çarpışır ve seker
                        SpawnBigStone(combat, x + 25f, 6f, 60f * seed);
                        SpawnBigStone(combat, x + 25.3f, -6f, 20f * seed);
                    }

                    if (i == 300)
                    {
                        // Trenle aynı hızda ilerleyen taş, son vagonun ön bağlantısına değer
                        float coupling = chain.Attached.Tail.Value.Position.X + 0.9f;
                        combat.SpawnSideThreat(
                            ThreatKind.SingleAsteroid, ThreatSide.Top, new FlightVector2(coupling, 0.2f), new FlightVector2(5f, -0.1f),
                            warningSeconds: 0f, lifetimeSeconds: 2f, hitPoints: 500f, damage: 5f, hitRadius: 1f);
                    }

                    combat.Step(chain, Dt);
                    hash = HashScene(hash, combat, chain);
                }
            }

            return hash;
        }

        [Test]
        public void EveryAsteroidNumber_ChangesTheFlight()
            => AssertEveryFieldMatters(AsteroidTuning.Default, FlyThroughAsteroids, 0.5f, 0.8f, 1.2f, 3f, 0.2f);

        private static long BurnThrusters(ThrusterTuning tuning)
        {
            var flame = new ThrusterFlame(in tuning);
            long hash = 17;
            for (int i = 0; i < 900; i++)
            {
                // Duruş, yavaş kayma, ileri, Shift, geri
                float speed = i < 100 ? 0f : i < 250 ? 0.6f : i < 650 ? 10f : -10f;
                flame.Step(speed, i > 450 && i < 650, Dt);
                hash = Mix(Mix(Mix(hash, flame.Length), flame.Width), flame.Brightness);
            }

            return hash;
        }

        [Test]
        public void EveryThrusterNumber_ChangesTheFlame()
            => AssertEveryFieldMatters(ThrusterTuning.Default, BurnThrusters, 0.5f, 0.8f, 1.2f, 3f);

        private static long FlyThroughRaid(RaiderFlight flight)
        {
            long hash = 17;
            for (int fast = 0; fast < 2; fast++)
            {
                ShipChain chain = Train(ModuleKind.Freight, ModuleKind.Freight, ModuleKind.Freight);
                RaiderSettings settings = RaiderSettings.Default;
                settings.HitsToDetach = 2;
                settings.Flight = flight;
                var combat = new CorridorCombatSimulation(maxThreats: 16);
                combat.ConfigureRaiders(in settings);
                combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 0.4f, 0f);
                combat.QueueRaider(RaiderType.Hunter, ThreatSide.Top, 0.4f, 0.4f);
                float x = 0f;
                for (int i = 0; i < 1200; i++)
                {
                    if (i == 700)
                    {
                        combat.WithdrawRaiders();
                    }

                    // İkinci turda tren ağır korsandan hızlıdır: geride kalan korsan hızlanıp yetişir
                    x += (fast == 0 ? 4f : 9f) * Dt;
                    MoveTo(chain, x);
                    chain.StepDetached(Dt);
                    combat.Step(chain, Dt);
                    hash = HashScene(hash, combat, chain);
                }
            }

            return hash;
        }

        [Test]
        public void EveryRaiderFlightNumber_ChangesTheRaid()
            => AssertEveryFieldMatters(RaiderFlight.Default, FlyThroughRaid, 0.2f, 0.5f, 2f);

        private static long PullWrecks(SalvageTuning tuning)
        {
            long hash = 17;
            foreach (float ahead in new[] { 0f, 2.5f, 4f })
            {
                ShipChain chain = Train(ModuleKind.Freight, ModuleKind.Freight);
                chain.ConfigureService(5f, in tuning);
                var spec = new ModuleSpec(9, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);
                DLNode<ShipModuleState> wreck = chain.SpawnWreckInLane(
                    in spec, new FlightVector2(0f, 0f), East, ahead, DerelictRevealOutcome.SparePartsFreight, DerelictHintKind.HeavyMetal);
                hash = (hash * 31L) + (int)chain.TryStartSalvage(0f);

                // Çekme 2,5 saniyede yarıda kalır, enkaz şeridine döner; sonra baştan çekilip bağlanır
                for (int i = 0; i < 400; i++)
                {
                    if (i == 200)
                    {
                        chain.TryStartSalvage(0f);
                    }

                    chain.StepSalvage(Dt, i == 125 ? 1f : 0f);
                    hash = Mix(Mix(Mix(hash, wreck.Value.Position.X), wreck.Value.Position.Z), wreck.Value.Integrity);
                }

                chain.InspectDerelictsOnDock();
                hash = (hash * 31L) + chain.RepairKits;
            }

            // Geride kalan enkaz ne zaman kaldırılıyor
            ShipChain moving = Train(ModuleKind.Freight);
            moving.ConfigureService(5f, in tuning);
            var left = new ModuleSpec(9, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);
            moving.SpawnWreckInLane(
                in left, new FlightVector2(0f, 0f), East, 0f, DerelictRevealOutcome.None, DerelictHintKind.HeavyMetal);
            for (int x = 0; x < 200; x++)
            {
                MoveTo(moving, x);
                moving.StepSalvage(Dt, 10f);
                hash = (hash * 31L) + (moving.FreeWreck != null ? 1 : 0);
            }

            return hash;
        }

        [Test]
        public void EverySalvageNumber_ChangesThePull()
            => AssertEveryFieldMatters(SalvageTuning.Default, PullWrecks, 0.5f, 1.2f);

        private static long DrawWrecks(WreckTuning tuning)
        {
            var schedule = new WreckSchedule(7u, in tuning);
            long hash = 17;
            for (int leg = 0; leg < 400; leg++)
            {
                schedule.BeginLeg(0.8f, 300f);
                hash = (hash * 31L) + (int)schedule.Outcome;
                hash = (hash * 31L) + (schedule.IsTopLane ? 1 : 0);
                for (float progress = 0f; progress < 300f; progress += 10f)
                {
                    hash = schedule.TrySpawn(progress, out float ahead) ? Mix(hash, ahead) : hash * 31L;
                }
            }

            return hash;
        }

        [Test]
        public void EveryWreckNumber_ChangesTheDraw() => AssertEveryFieldMatters(WreckTuning.Default, DrawWrecks, 0.5f);

        [Test]
        public void WreckOutcomes_KeepTheOldLimits()
        {
            // Eski kodun sınırları: 0,25 / 0,45 / 0,65 / 0,85
            var rng = new XorShift32(7u);
            var schedule = new WreckSchedule(7u);
            for (int leg = 0; leg < 20000; leg++)
            {
                bool expected = rng.NextFloat01() < 1f;
                rng.NextRange(70f, 230f);
                float roll = rng.NextFloat01();
                DerelictRevealOutcome old = roll < 0.25f ? DerelictRevealOutcome.IntactBioCargo
                    : roll < 0.45f ? DerelictRevealOutcome.SpoiledBioCargo
                    : roll < 0.65f ? DerelictRevealOutcome.SurvivingPassengers
                    : roll < 0.85f ? DerelictRevealOutcome.SparePartsFreight
                    : DerelictRevealOutcome.None;
                schedule.BeginLeg(1f, 300f);
                Assert.That(schedule.HasWreck, Is.EqualTo(expected));
                Assert.That(schedule.Outcome, Is.EqualTo(old));
            }
        }

        private static long CallTanker(TankerTuning tuning)
        {
            var rescue = new FuelRescue(TankerPricing.Default, in tuning);
            rescue.TryOffer(isStranded: true, missingFuel: 100f);
            rescue.TryAccept(new CreditWallet(1000), TankerOption.FullTank);
            long hash = 17;
            for (int i = 0; i < 700; i++)
            {
                hash = Mix(hash, rescue.Step(Dt));
                hash = Mix(Mix(hash, rescue.TankerOffset), rescue.Proximity);
                hash = (hash * 31L) + (int)rescue.Phase;
            }

            return hash;
        }

        [Test]
        public void EveryTankerNumber_ChangesTheRescue() => AssertEveryFieldMatters(TankerTuning.Default, CallTanker, 0.5f);

        private static long SellFuel(TankerPricing pricing)
        {
            var rescue = new FuelRescue(in pricing, TankerTuning.Default);
            rescue.TryOffer(isStranded: true, missingFuel: 250f);
            long hash = rescue.PriceOf(TankerOption.FullTank);
            hash = (hash * 31L) + rescue.PriceOf(TankerOption.EmergencyPack);
            rescue.TryAccept(new CreditWallet(1000), TankerOption.EmergencyPack);
            for (int i = 0; i < 500; i++)
            {
                hash = Mix(hash, rescue.Step(Dt));
            }

            return hash;
        }

        [Test]
        public void EveryTankerPrice_ChangesTheOffer() => AssertEveryFieldMatters(TankerPricing.Default, SellFuel, 0.5f);

        private static long CallRepairShip(HullRescueTuning tuning)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            chain.ApplyDamage(chain.Hull, 100000f);
            var rescue = new HullRescue(in tuning);
            rescue.SetRepairPrice(40);
            rescue.TryOffer(chain, isDocked: false);
            rescue.TryAccept(new CreditWallet(1000));
            long hash = rescue.Price;
            for (int i = 0; i < 800; i++)
            {
                rescue.Step(Dt, chain);
                hash = Mix(Mix(Mix(hash, rescue.Offset), rescue.Proximity), chain.Hull.Value.Integrity);
            }

            return hash;
        }

        [Test]
        public void EveryRepairShipNumber_ChangesTheRescue()
            => AssertEveryFieldMatters(HullRescueTuning.Default, CallRepairShip, 0.5f);

        [Test]
        public void TankerProximity_FollowsTheExitDistance()
        {
            var rescue = new FuelRescue(TankerPricing.Default, TankerTuning.Default);
            Assert.That(rescue.Proximity, Is.EqualTo(1f));
            rescue.TryOffer(isStranded: true, missingFuel: 100f);
            rescue.TryAccept(new CreditWallet(1000), TankerOption.FullTank);
            Assert.That(rescue.Proximity, Is.EqualTo(1f - (42f / 55f)).Within(1e-5f));
        }

        private static long WatchAlerts(AlertTuning tuning)
        {
            var alerts = new SystemAlerts(in tuning);
            long hash = 17;
            for (int step = 0; step <= 100; step++)
            {
                // Her uyarı ayrı trende denenir; en çok üç uyarı görünür
                for (int which = 0; which < 4; which++)
                {
                    ShipChain chain = Train(which == 1 ? ModuleKind.BioCargo : ModuleKind.Turret);
                    ref ShipModuleState wagon = ref chain.Attached.Tail.Value;
                    chain.LoadPayload(chain.Attached.Tail, which == 1 ? 5 : 0);
                    wagon.RemainingDecaySeconds = which == 1 ? step * 0.5f : 60f;
                    wagon.Integrity = which == 2 ? 4f * step + 1f : 400f;
                    wagon.ShotsFired = which == 3 ? Math.Min(step, 60) : 0;
                    alerts.Clear();
                    alerts.Evaluate(chain, which == 0 ? step : 100f, 100f, 0f);
                    hash = (hash * 31L) + alerts.VisibleCount;
                }
            }

            alerts.Clear();
            alerts.NotifyMassRaid();
            alerts.NotifyWagonDestroyed(3, ModuleKind.Freight);
            for (int i = 0; i < 400; i++)
            {
                alerts.Evaluate(null, 100f, 100f, 0.05f);
                hash = (hash * 31L) + alerts.VisibleCount;
            }

            return hash;
        }

        [Test]
        public void EveryAlertNumber_ChangesTheAlerts() => AssertEveryFieldMatters(AlertTuning.Default, WatchAlerts, 0.5f);

        [Test]
        public void AlertTexts_UseTheSameNumbersAsTheAlerts()
        {
            var kinds = new[] { "Kokpit", "Biyo" };
            var tuning = new AlertTuning { LowFuelPercent = 11, LowHealthPercent = 12, LowAmmoPercent = 13, LowBioSeconds = 14 };
            var banners = new AlertBanners(kinds, in tuning);
            string Text(SystemAlertKind kind) => banners.TextOf(new SystemAlertEntry(kind, 1, ModuleKind.BioCargo, 1));
            Assert.That(Text(SystemAlertKind.FuelLow), Is.EqualTo("YAKIT KRİTİK: %11 altı!"));
            Assert.That(Text(SystemAlertKind.WagonHealthCritical), Is.EqualTo("#1 Biyo: Can %12 altı!"));
            Assert.That(Text(SystemAlertKind.TurretAmmoLow), Is.EqualTo("#1 Biyo: Mermi %13 altı!"));
            Assert.That(Text(SystemAlertKind.BioCargoExpiring), Is.EqualTo("#1 Biyo: Süre 14 sn altı!"));
        }

        [TestCase(PassengerRole.Medic, 90f)]
        [TestCase(PassengerRole.Engineer, 120f)]
        [TestCase(PassengerRole.Scientist, 150f)]
        [TestCase(PassengerRole.Colonist, 180f)]
        public void PassengerPatience_KeepsTheOldSeconds(PassengerRole role, float seconds)
        {
            PassengerPatience patience = PassengerPatience.Default;
            Assert.That(patience.SecondsFor(role), Is.EqualTo(seconds));
            Assert.That(patience.FactorOf(role), Is.EqualTo(PassengerTicket.PatienceFactor(role)));
            patience.Seconds = 60f;
            Assert.That(patience.SecondsFor(role), Is.EqualTo(seconds * 0.5f));
        }

        // ------------------------------------------------------------------ Taret, tamir, para, zamanlama

        [Test]
        public void TurretAmmo_FollowsTheSpec_AlsoInRefillAndReadout()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> turret = chain.AddModuleLast(
                new ModuleSpec(4, ModuleKind.Turret, 12f, 20, maxIntegrity: 100f, turretAmmo: 10));
            Assert.That(turret.Value.AmmoCapacity, Is.EqualTo(10));
            Assert.That(turret.Value.AmmoLeft, Is.EqualTo(10));

            turret.Value.ShotsFired = 4;
            Assert.That(StationServices.CountMissingAmmo(chain), Is.EqualTo(4));
            float fuel = 0f;
            WagonReadout readout = WagonReadout.Read(in turret.Value, repairing: false, ref fuel);
            Assert.That(readout.Amount, Is.EqualTo(6));
            Assert.That(readout.Ratio, Is.EqualTo(0.6f).Within(1e-5f));

            var wallet = new CreditWallet(1000);
            StationServices.RefillAmmo(true, wallet, chain, new ReputationModel(100f), out int added, out _);
            Assert.That(added, Is.EqualTo(4));
            Assert.That(turret.Value.AmmoLeft, Is.EqualTo(10));

            turret.Value.ShotsFired = 25;
            Assert.That(turret.Value.AmmoLeft, Is.EqualTo(0));
            Assert.That(WagonPanelTexts.CapacityText(ModuleKind.Turret, 20, 0f, 0f, 10), Is.EqualTo("Kapasite: 10 mermi"));
        }

        [Test]
        public void ConfigureTurrets_ChangesRangeDamageAndInterval()
        {
            var combat = new CorridorCombatSimulation(maxThreats: 8);
            combat.ConfigureTurrets(new TurretSpec { Range = 3f, Damage = 4f, FireInterval = 5f });
            Assert.That(new[] { combat.TurretRange, combat.TurretDamage, combat.TurretFireInterval }, Is.EqualTo(new[] { 3f, 4f, 5f }));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => combat.ConfigureTurrets(new TurretSpec { Range = 0f, Damage = 4f, FireInterval = 5f }));
            Assert.That(combat.TurretRange, Is.EqualTo(3f));
        }

        [Test]
        public void RepairSeconds_FollowTheRules()
        {
            ShipChain chain = Train(ModuleKind.Freight);
            chain.ConfigureService(2f, SalvageTuning.Default);
            chain.TryAddRepairKit();
            chain.Attached.Tail.Value.Integrity = 10f;
            Assert.That(chain.TryStartRepair(0f).Succeeded, Is.True);
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(2f));
            Assert.That(chain.StepRepair(1.9f, 0f, out _), Is.False);
            Assert.That(chain.StepRepair(0.2f, 0f, out _), Is.True);
        }

        [Test]
        public void SpecialtyBonusAndFallbackValue_FollowTheRules()
        {
            var economy = new EconomyRules(150, 300, 60, 15, 40, 25, specialtyBonusPercent: 50, fallbackValuePerUnit: 7);
            Assert.That(StationContracts.GetReward(StationContracts.VegaColony, ModuleKind.Passenger, 200f, economy), Is.EqualTo(300f));
            Assert.That(StationContracts.GetReward(StationContracts.AlphaDock, ModuleKind.Passenger, 200f, economy), Is.EqualTo(200f));

            var market = new StationMarket(economy: economy);
            market.Open(StationContracts.HeliosBioLab);
            market.AddContract(
                new StationContract("Cargo_BioPlasma", StationContracts.AlphaDock), new CargoOffer(1, "Plazma", 200f, 1f, requiredModuleKind: ModuleKind.BioCargo));
            Assert.That(market.Board[0].Value, Is.EqualTo(300f));

            ShipChain chain = Train(ModuleKind.Freight);
            chain.LoadPayload(chain.Attached.Tail, 10);
            TripEconomy.EstimateWagon(in chain.Attached.Tail.Value, out _, out float full, economy);
            Assert.That(full, Is.EqualTo(70f));
        }

        [Test]
        public void StartWindows_FollowTheConstructorNumbers()
        {
            var showers = new ShowerSettings { SpawnIntervalSeconds = 1f, StormSpawnIntervalScale = 1f, SafeChance = 1f };
            var raids = new RaidSettings { SafeChance = 1f, MaxShips = 1 };
            for (uint seed = 1; seed <= 50; seed++)
            {
                var shower = new ShowerSchedule(seed, 1f, 0.7f, 0.8f);
                shower.BeginLeg(false, in showers);
                Assert.That(shower.TryStart(0.69f, 100f, false, in showers, out _), Is.False);
                Assert.That(shower.TryStart(0.81f, 100f, false, in showers, out _), Is.True);

                var raid = new RaidSchedule(seed, 0.7f, 0.8f);
                raid.BeginLeg(false, in raids);
                Assert.That(raid.TryStart(69f, 100f, 0f, 100f, false, in raids), Is.False);
                Assert.That(raid.TryStart(81f, 100f, 0f, 100f, false, in raids), Is.True);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => new ShowerSchedule(1u, 1f, skippedTurn: 0));
        }

        [Test]
        public void BadNumbers_AreRejected()
        {
            var combat = new CorridorCombatSimulation(maxThreats: 8);
            AsteroidTuning asteroid = AsteroidTuning.Default;
            asteroid.SlideSpeed = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => combat.ConfigureAsteroids(in asteroid));
            asteroid = AsteroidTuning.Default;
            asteroid.BodyRadius = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => combat.ConfigureAsteroids(in asteroid));

            RaiderSettings raider = RaiderSettings.Default;
            raider.Flight.PatrolSeconds = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => combat.ConfigureRaiders(in raider));
            raider = RaiderSettings.Default;
            raider.Flight.CatchUpSpeed = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => combat.ConfigureRaiders(in raider));

            SalvageTuning salvage = SalvageTuning.Default;
            salvage.DockSeconds = salvage.PullSeconds + 1f;
            Assert.Throws<ArgumentOutOfRangeException>(() => Train().ConfigureService(5f, in salvage));

            WreckTuning wreck = WreckTuning.Default;
            wreck.PassengersPercent = 90;
            Assert.Throws<ArgumentOutOfRangeException>(() => new WreckSchedule(1u, in wreck));

            TankerTuning tanker = TankerTuning.Default;
            tanker.RefuelSeconds = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => new FuelRescue(TankerPricing.Default, in tanker));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new ModuleSpec(1, ModuleKind.Turret, 1f, 0, maxIntegrity: 1f, turretAmmo: 0));
        }

        // ------------------------------------------------------------------ Vagon sınırı, kit sınırı, arıza

        private static WagonTuning Wagons(int wagons = 12, int kits = 5, int malfunction = 30, float decay = 2f) => new WagonTuning
        {
            MaxWagons = wagons, MaxRepairKits = kits, MalfunctionPercent = malfunction, FaultyDecayRate = decay,
        };

        [Test]
        public void WagonLimit_FollowsTheRules_AlsoWhenRecoupling()
        {
            ShipChain chain = Train(ModuleKind.Freight, ModuleKind.Freight, ModuleKind.Freight);
            chain.ConfigureWagons(Wagons(wagons: 4));
            Assert.That(chain.WagonLimit, Is.EqualTo(4));
            Assert.That(chain.HasRoomForModule, Is.False);
            var extra = new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);
            Assert.That(chain.AddModuleLast(in extra), Is.Null);

            // Kopan vagon dolu trene geri kenetlenemez
            chain.TryBreakAfter(chain.Attached.Tail.Prev);
            Assert.That(chain.AddModuleLast(in extra), Is.Not.Null);
            Assert.That(chain.TryRecouple(), Is.False);
            chain.ConfigureWagons(Wagons(wagons: 5));
            Assert.That(chain.TryRecouple(), Is.True);

            Assert.That(
                WagonMessages.Buy(StationServiceStatus.ChainFull, "Taret", 0, 4), Is.EqualTo("Tren dolu (en fazla 4 vagon): yeni vagon alınamadı."));
        }

        [Test]
        public void RepairKitLimit_FollowsTheRules_InBuyingWrecksRewindAndTexts()
        {
            ShipChain chain = Train(ModuleKind.Freight);
            chain.ConfigureWagons(Wagons(kits: 7));
            Assert.That(chain.TryAddRepairKit(7), Is.True);
            Assert.That(chain.TryAddRepairKit(), Is.False);
            Assert.That(chain.CanAddRepairKit, Is.False);
            var wallet = new CreditWallet(1000);
            Assert.That(chain.TryBuyRepairKit(true, wallet), Is.EqualTo(StationServiceStatus.NothingToDo));
            Assert.That(MarketActions.BuyRepairKit(chain, true, wallet), Is.EqualTo("Tamir kiti stoğu dolu (en fazla 7 adet)."));
            Assert.That(StationServices.CheckBuyRepairKit(6, 1000, null, 7), Is.EqualTo(StationServiceStatus.Success));
            Assert.That(StationServices.CheckBuyRepairKit(7, 1000, null, 7), Is.EqualTo(StationServiceStatus.NothingToDo));
            Assert.That(new HudTexts(7).Kits(7), Is.EqualTo("7/7"));

            // Geri sarma 5'e kırpmaz
            var recorder = new BlackBoxRecorder();
            var flight = new ShipFlightState(new FlightVector2(0f, 0f), default, East, 0f, 50f, 100f);
            recorder.Record(chain, in flight, 0f);
            recorder.TryRewind(chain, 1, out _, out _);
            Assert.That(chain.RepairKits, Is.EqualTo(7));

            // Enkazdan çıkan kitler sınırı aşmaz
            var spec = new ModuleSpec(9, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);
            chain.SpawnWreckInLane(
                in spec, new FlightVector2(0f, 0f), East, 0f, DerelictRevealOutcome.SparePartsFreight, DerelictHintKind.HeavyMetal);
            chain.TryStartSalvage(0f);
            for (int i = 0; i < 200; i++)
            {
                chain.StepSalvage(Dt, 0f);
            }

            Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(1));
            Assert.That(chain.RepairKits, Is.EqualTo(7));
        }

        [Test]
        public void MalfunctionPercent_AppliesToOldNewAndDetachedWagons()
        {
            ShipChain chain = Train(ModuleKind.Freight, ModuleKind.Freight);
            DLNode<ShipModuleState> attached = chain.Attached.Tail.Prev;
            DLNode<ShipModuleState> detached = chain.Attached.Tail;
            chain.TryBreakAfter(attached);
            attached.Value.Integrity = detached.Value.Integrity = 200f; // %50
            Assert.That(attached.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));

            chain.ConfigureWagons(Wagons(malfunction: 50));
            var spec = new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);
            DLNode<ShipModuleState> added = chain.AddModuleLast(in spec);
            added.Value.Integrity = 50f;
            Assert.That(attached.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(detached.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(added.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            added.Value.Integrity = 51f;
            Assert.That(added.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));

            Assert.That(
                WagonMessages.Repair(StationServiceStatus.NothingToDo, 0, 0, 50), Is.EqualTo("Arızalı (<= %50) vagon bulunmuyor."));
        }

        [TestCase(2f)]
        [TestCase(4f)]
        public void FaultyDecayRate_FollowsTheRules(float rate)
        {
            ShipChain chain = Train();
            chain.ConfigureWagons(Wagons(decay: rate));
            DLNode<ShipModuleState> bio = chain.AddModuleLast(
                new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 100f, baseDecaySeconds: 60f));
            chain.LoadPayload(bio, 5);
            float start = bio.Value.RemainingDecaySeconds;
            bio.Value.Integrity = 30f;
            chain.TickCargoDecay(1f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(start - rate).Within(1e-4f));
        }

        [Test]
        public void RouteSuggestion_UsesTheSameFaultyDecayRate()
        {
            // Yol 10 saniye, yükün ömrü 15 saniye: 1 katta sağlam varır, 2 katta yolda bozulur (ücretin %25'i)
            float Income(float rate)
            {
                var map = new StarMap(2, 2);
                map.AddNode(new StarNode(1, "A", 0f, 0f));
                map.AddNode(new StarNode(2, "B", 1f, 0f));
                map.AddEdge(new RouteEdge(1, 1, 2, RouteEdgeKind.Safe, 100f, 1f));
                map.AddEdge(new RouteEdge(2, 2, 1, RouteEdgeKind.Safe, 100f, 1f));
                ShipChain chain = Train();
                chain.ConfigureWagons(Wagons(decay: rate));
                DLNode<ShipModuleState> bio = chain.AddModuleLast(
                    new ModuleSpec(1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 100f, baseDecaySeconds: 60f));
                chain.LoadPayload(bio, 10);
                bio.Value.CargoValue = 4000f;
                bio.Value.CargoDestinationId = 2;
                bio.Value.Integrity = 30f;
                bio.Value.RemainingDecaySeconds = 15f;
                var costs = new RouteCostModel(0.1f, 0f, 1f, 100f);
                var planner = new RoutePlanner(map);
                Assert.That(planner.FindTopRoutes(1, chain, new ReputationModel(100f), in costs), Is.GreaterThan(0));
                return planner.GetSuggestion(0).Income;
            }

            Assert.That(Income(1f), Is.EqualTo(Income(2f) * 4f).Within(0.1f));
        }

        private static float Cruise(in ShipFlightSpec spec, float mass, int thrusters)
        {
            ModuleSpec engine = Load<ModuleDefinition>("ThrusterModuleDef").ToSpec(1);
            float thrust = 1f + (thrusters * engine.ExtraThrust / spec.MainThrust);
            float top = 1f + (thrusters * engine.MaxSpeedBonus / spec.MaxSpeed);
            float estimate = TravelEstimator.CruiseSpeed(in spec, mass, thrust, top);

            // Rota tahmini gerçek uçuşla aynı hızı vermeli
            var flight = new ShipFlightSimulation(spec, new ShipFlightState(default, default, East, 0f, 100000f, 100000f));
            for (int i = 0; i < 1000; i++)
            {
                flight.Step(new ShipFlightInput(1f), Dt, mass, thrust, top);
            }

            Assert.That(flight.State.Speed, Is.EqualTo(estimate).Within(0.01f));
            return estimate;
        }

        [Test]
        public void HeaviestTrain_KeepsHalfTheSpeed_AndEveryThrusterHelps()
        {
            ShipFlightConfig config = Load<ShipFlightConfig>("DefaultShipFlightConfig");
            ShipFlightSpec spec = config.ToSpec();
            float hull = config.ToHullSpec().Mass;
            float freight = Load<ModuleDefinition>("FreightModuleDef").ToSpec(1).Mass;
            float engine = Load<ModuleDefinition>("ThrusterModuleDef").ToSpec(1).Mass;

            float empty = Cruise(in spec, hull, 0);
            float last = empty;
            for (int wagons = 1; wagons <= 11; wagons++)
            {
                float speed = Cruise(in spec, hull + (wagons * freight), 0);
                Assert.That(speed, Is.LessThan(last), "Her vagon biraz yavaşlatır.");
                last = speed;
            }

            Assert.That(last, Is.GreaterThanOrEqualTo(empty * 0.5f));
            float one = Cruise(in spec, hull + (10 * freight) + engine, 1);
            float two = Cruise(in spec, hull + (9 * freight) + (2 * engine), 2);
            Assert.That(one, Is.GreaterThan(last * 1.5f));
            Assert.That(two, Is.GreaterThan(one * 1.25f));
        }

        [Test]
        public void MassInfluence_CountsOnlyThatShareOfTheExtraWeight()
        {
            ShipFlightSpec Spec(float influence)
                => new ShipFlightSpec(18f, 10f, 2.8f, 500f, 0.5f, referenceMass: 25f, massInfluence: influence);

            Assert.That(Spec(1f).MassScale(100f), Is.EqualTo(0.25f));
            Assert.That(new ShipFlightSpec(18f, 10f, 2.8f, 500f, 0.5f).MassScale(100f), Is.EqualTo(0.25f), "Verilmezse tam ağırlık.");
            Assert.That(Spec(0f).MassScale(100f), Is.EqualTo(1f));
            Assert.That(Spec(1f / 3f).MassScale(100f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(Spec(0.1f).MassScale(25f), Is.EqualTo(1f));
            Assert.That(Spec(0.1f).MassScale(20f), Is.EqualTo(1.25f), "Hafif tren kuralı değişmez.");
            Assert.That(Spec(0.1f).MassScale(0f), Is.EqualTo(1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Spec(-0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Spec(1.1f));
        }

        [Test]
        public void MaxMassScale_LimitsTheLightShip_InFlightAndEstimate()
        {
            float SpeedAfterOneSecond(float limit)
            {
                var spec = new ShipFlightSpec(18f, 10f, 2.8f, 100f, 0.5f, referenceMass: 100f, maxMassScale: limit);
                var flight = new ShipFlightSimulation(spec, new ShipFlightState(default, default, East, 0f, 100f, 100f));
                for (int i = 0; i < 50; i++)
                {
                    flight.Step(new ShipFlightInput(1f), Dt, 10f);
                }

                return flight.State.Speed;
            }

            Assert.That(SpeedAfterOneSecond(3f) / SpeedAfterOneSecond(1.5f), Is.EqualTo(2f).Within(0.01f));
            var slow = new ShipFlightSpec(18f, 10f, 2.8f, 500f, 0.5f, referenceMass: 100f);
            var quick = new ShipFlightSpec(18f, 10f, 2.8f, 500f, 0.5f, referenceMass: 100f, maxMassScale: 3f);
            Assert.That(TravelEstimator.CruiseSpeed(in quick, 10f, 1f, 1f), Is.EqualTo(2f * TravelEstimator.CruiseSpeed(in slow, 10f, 1f, 1f)));
        }

        [TestCase(1, 5, 30, 2f)]
        [TestCase(13, 5, 30, 2f)]
        [TestCase(12, -1, 30, 2f)]
        [TestCase(12, 5, 0, 2f)]
        [TestCase(12, 5, 100, 2f)]
        [TestCase(12, 5, 30, -1f)]
        public void BadWagonNumbers_AreRejected(int wagons, int kits, int malfunction, float decay)
            => Assert.Throws<ArgumentOutOfRangeException>(() => Train().ConfigureWagons(Wagons(wagons, kits, malfunction, decay)));

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void FlightWithAssetNumbers_DoesNotAllocate()
        {
            ShipChain chain = Train(ModuleKind.Turret, ModuleKind.Freight, ModuleKind.Freight);
            var combat = new CorridorCombatSimulation(maxThreats: 32);
            var alerts = new SystemAlerts(AlertTuning.Default);
            var rescue = new FuelRescue(new TankerPricing { PackPrice = 1, PackFuel = 50f, FillPricePerUnit = 0.01f }, TankerTuning.Default);
            var wrecks = new WreckSchedule(3u, WreckTuning.Default);
            var wallet = new CreditWallet(1000);
            AsteroidTuning asteroid = AsteroidTuning.Default;
            asteroid.CouplingZone = 5f; // tren kopmasın
            RaiderSettings raider = RaiderSettings.Default;
            raider.HitsToDetach = 1000;
            float x = 0f;
            TestDelegate flight = () =>
            {
                combat.ConfigureAsteroids(in asteroid);
                combat.ConfigureRaiders(in raider);
                combat.ConfigureTurrets(TurretSpec.Default);
                chain.ConfigureService(5f, SalvageTuning.Default);
                chain.ConfigureWagons(WagonTuning.Default);
                combat.TriggerAsteroidShower(x, 0f, damage: 0f, seed: 5u);
                combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 0.4f, 0f);
                wrecks.BeginLeg(1f, 300f);
                rescue.TryOffer(isStranded: true, missingFuel: 100f);
                rescue.TryAccept(wallet, TankerOption.FullTank);
                for (int i = 0; i < 600; i++)
                {
                    x += 0.1f;
                    MoveTo(chain, x);
                    combat.Step(chain, Dt);
                    alerts.Evaluate(chain, 20f, 100f, Dt);
                    rescue.Step(Dt);
                    wrecks.TrySpawn(i, out _);
                }
            };

            flight();
            Assert.That(flight, Is.Not.AllocatingGCMemory());
        }
    }
}
