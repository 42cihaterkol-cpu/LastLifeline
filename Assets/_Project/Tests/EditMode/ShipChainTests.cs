using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="ShipChain"/> birim testleri:
    /// 6 vagon tipi (<c>Hull</c>, <c>BioCargo</c>, <c>Passenger</c>, <c>Freight</c>, <c>Turret</c>, <c>FuelCryo</c>),
    /// başlangıç kokpit garantisi, sona/araya ekleme, çıkarma, <c>Prev</c> takibi, darbede kopma, hasar eşiği,
    /// sürüklenme + yeniden kenetlenme, ters çevirme, <c>BioCargo</c> bozulma sayacı, <c>FuelCryo</c> O(1) komşu
    /// soğutma bonusu ve Zero-GC doğrulaması.
    /// </summary>
    public class ShipChainTests
    {
        private const float FixedDt = 0.02f;

        private static ModuleSpec BioCargoSpec(int defId = 1, float mass = 10f, int cap = 20, float integrity = 80f, float decaySeconds = 60f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.BioCargo, mass, cap, integrity, fuelCapacity: 0f, baseDecaySeconds: decaySeconds, cryoCoolingFactor: 0f, spacing: spacing);

        private static ModuleSpec PassengerSpec(int defId = 2, float mass = 12f, int cap = 15, float integrity = 100f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Passenger, mass, cap, integrity, fuelCapacity: 0f, baseDecaySeconds: 0f, cryoCoolingFactor: 0f, spacing: spacing);

        private static ModuleSpec FreightSpec(int defId = 3, float mass = 28f, int cap = 50, float integrity = 140f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Freight, mass, cap, integrity, fuelCapacity: 0f, baseDecaySeconds: 0f, cryoCoolingFactor: 0f, spacing: spacing);

        private static ModuleSpec TurretSpec(int defId = 4, float mass = 15f, float integrity = 110f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Turret, mass, 0, integrity, fuelCapacity: 0f, baseDecaySeconds: 0f, cryoCoolingFactor: 0f, spacing: spacing);

        private static ModuleSpec FuelCryoSpec(int defId = 5, float mass = 14f, float integrity = 90f, float fuel = 80f, float coolingFactor = 0.5f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.FuelCryo, mass, 0, integrity, fuelCapacity: fuel, baseDecaySeconds: 0f, cryoCoolingFactor: coolingFactor, spacing: spacing);

        private static ModuleSpec ThrusterSpec(int defId = 6, float mass = 16f, float integrity = 100f, float extraThrust = 9f, float maxSpeedBonus = 6f, float burnMult = 0.35f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Thruster, mass, 0, integrity, fuelCapacity: 0f, baseDecaySeconds: 0f, cryoCoolingFactor: 0f, spacing: spacing, extraThrust: extraThrust, maxSpeedBonus: maxSpeedBonus, fuelBurnMultiplier: burnMult);

        private static ShipChain CreateThreeModuleChain()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 3.5f, recoupleCooldown: 0.5f);
            chain.AddModuleLast(BioCargoSpec(1));
            chain.AddModuleLast(FuelCryoSpec(5));
            chain.AddModuleLast(TurretSpec(4));
            return chain;
        }

        private static ModuleKind[] SnapshotKinds(DoublyLinkedList<ShipModuleState> list)
        {
            var kinds = new ModuleKind[list.Count];
            int i = 0;
            for (DLNode<ShipModuleState> n = list.Head; n != null; n = n.Next)
            {
                kinds[i++] = n.Value.Kind;
            }

            return kinds;
        }

        // ------------------------------------------------------------------ Başlangıç ve doğrulamalar

        [Test]
        public void Constructor_InitializesWithHullAsHead_AndValidatesArguments()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(fuelCapacity: 100f), recoupleDistance: 4f, recoupleCooldown: 0.5f);

            Assert.That(chain.AttachedCount, Is.EqualTo(1));
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.DetachedCount, Is.EqualTo(0));
            Assert.That(chain.Hull, Is.Not.Null);
            Assert.That(chain.Hull.Value.Kind, Is.EqualTo(ModuleKind.Hull));
            Assert.That(chain.Hull.Value.ModuleId, Is.EqualTo(0));
            Assert.That(chain.RecoupleDistance, Is.EqualTo(4f));
            Assert.That(chain.CalculateTotalFuelCapacity(), Is.EqualTo(100f).Within(1e-4f));

            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipChain(ModuleSpec.CreateHull(), recoupleCooldown: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.BioCargo, mass: 0f, 10, 50f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.BioCargo, 10f, cargoCapacity: -1, 50f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.BioCargo, 10f, 10, maxIntegrity: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.FuelCryo, 10f, 0, 50f, fuelCapacity: -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.BioCargo, 10f, 10, 50f, baseDecaySeconds: -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.FuelCryo, 10f, 0, 50f, cryoCoolingFactor: 1.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.BioCargo, 10f, 10, 50f, spacing: 0f));
        }

        // ------------------------------------------------------------------ 6 Vagon Tipi, Ekleme, Çıkarma ve Toplamlar

        [Test]
        public void SixWagonTypes_AddInsertAndTotals_ComputeMassCargoAndFuel()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(mass: 25f, fuelCapacity: 100f));
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(1, mass: 10f, cap: 20));
            chain.AddModuleLast(PassengerSpec(2, mass: 12f, cap: 15));
            chain.AddModuleLast(FreightSpec(3, mass: 28f, cap: 50));
            chain.AddModuleLast(TurretSpec(4, mass: 15f));

            // Biyo-Kargo arkasına Yakıt/Kriyo vagonunu araya ekle
            DLNode<ShipModuleState> cryo = chain.InsertModuleAfter(bio, FuelCryoSpec(5, mass: 14f, fuel: 80f, coolingFactor: 0.5f));

            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.BioCargo,
                ModuleKind.FuelCryo,
                ModuleKind.Passenger,
                ModuleKind.Freight,
                ModuleKind.Turret
            }));
            Assert.That(cryo.Prev, Is.SameAs(bio));
            Assert.That(chain.CalculateTotalMass(), Is.EqualTo(104f).Within(1e-4f));
            Assert.That(chain.CalculateTotalCargoCapacity(), Is.EqualTo(85));
            Assert.That(chain.CalculateTotalFuelCapacity(), Is.EqualTo(180f).Within(1e-4f));
        }

        [Test]
        public void RemoveModule_RemovesTrailing_AndRejectsHullOrNull()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> cryoNode = chain.Hull.Next.Next;

            chain.RemoveModule(cryoNode);

            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.BioCargo,
                ModuleKind.Turret
            }));
            Assert.Throws<InvalidOperationException>(() => chain.RemoveModule(chain.Hull));
            Assert.Throws<ArgumentNullException>(() => chain.RemoveModule(null));
        }

        // ------------------------------------------------------------------ 7. Vagon: Thruster İtki/Hız/Yakıt + Kopma Etkisi

        [Test]
        public void ThrusterModule_BoostsThrustSpeedAndFuelBurn_DropsOnSplitAfter_RestoresOnConcat()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(mass: 25f, fuelCapacity: 100f), recoupleDistance: 4f, recoupleCooldown: 0f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(1, mass: 10f));
            chain.AddModuleLast(ThrusterSpec(6, mass: 16f, extraThrust: 9f, maxSpeedBonus: 6f, burnMult: 0.35f));

            ShipPropulsionBonuses full = chain.CalculatePropulsionBonuses();
            Assert.That(full.TotalExtraThrust, Is.EqualTo(9f).Within(1e-4f));
            Assert.That(full.TotalMaxSpeedBonus, Is.EqualTo(6f).Within(1e-4f));
            Assert.That(full.TotalFuelBurnMultiplier, Is.EqualTo(1.35f).Within(1e-4f));

            // Thruster koparsa itki/hız/yakıt bonusu anında düşmeli
            Assert.That(chain.TryBreakAfter(bio), Is.True);
            ShipPropulsionBonuses afterBreak = chain.CalculatePropulsionBonuses();
            Assert.That(afterBreak.TotalExtraThrust, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(afterBreak.TotalMaxSpeedBonus, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(afterBreak.TotalFuelBurnMultiplier, Is.EqualTo(1f).Within(1e-4f));

            // Yeniden kenetlenince bonus anında geri gelmeli
            Assert.That(chain.TryRecouple(), Is.True);
            ShipPropulsionBonuses restored = chain.CalculatePropulsionBonuses();
            Assert.That(restored.TotalExtraThrust, Is.EqualTo(9f).Within(1e-4f));
            Assert.That(restored.TotalMaxSpeedBonus, Is.EqualTo(6f).Within(1e-4f));
            Assert.That(restored.TotalFuelBurnMultiplier, Is.EqualTo(1.35f).Within(1e-4f));
        }

        // ------------------------------------------------------------------ Bozulma Sayacı ve O(1) Kriyo Komşu Soğutma

        [Test]
        public void TickCargoDecay_WithoutAdjacentCryo_DecaysAtFullRate_AndFreightNeverDecays()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(decaySeconds: 10f));
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec());
            DLNode<ShipModuleState> cryoFar = chain.AddModuleLast(FuelCryoSpec(coolingFactor: 0.5f));

            int spoiledEvents = 0;
            chain.BioCargoSpoiled += _ => spoiledEvents++;

            // FuelCryo arada Freight olduğu için bitişik değil -> çarpan 1.0
            Assert.That(cryoFar.Prev, Is.SameAs(freight));
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(1f).Within(1e-4f));

            Assert.That(chain.TickCargoDecay(4f), Is.EqualTo(0));
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(6f).Within(1e-4f));
            Assert.That(freight.Value.HasDecayTimer, Is.False);
            Assert.That(freight.Value.IsSpoiled, Is.False);

            // 6 sn daha -> bozulur ve event yalnızca bir kez tetiklenir
            Assert.That(chain.TickCargoDecay(6f), Is.EqualTo(1));
            Assert.That(bio.Value.IsSpoiled, Is.True);
            Assert.That(spoiledEvents, Is.EqualTo(1));
            Assert.That(chain.TickCargoDecay(5f), Is.EqualTo(0));
            Assert.That(spoiledEvents, Is.EqualTo(1));

            Assert.Throws<ArgumentOutOfRangeException>(() => chain.TickCargoDecay(-1f));
        }

        [Test]
        public void FuelCryo_AdjacentPrevAndNext_SlowsBioCargoDecayInO1_AndBreaksOnDetachOrDestroy()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 4f, recoupleCooldown: 0f);
            DLNode<ShipModuleState> cryoLeft = chain.AddModuleLast(FuelCryoSpec(coolingFactor: 0.5f));
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(decaySeconds: 100f));
            DLNode<ShipModuleState> cryoRight = chain.AddModuleLast(FuelCryoSpec(coolingFactor: 0.5f));

            // Her iki yanında sağlam FuelCryo -> 0.5 * 0.5 = 0.25x bozulma hızı
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(0.25f).Within(1e-4f));
            chain.TickCargoDecay(20f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(95f).Within(1e-4f));

            // Sağdaki FuelCryo vurulup koparılırsa (Integrity == 0) yalnızca soldaki aktif kalır -> 0.5x
            chain.ApplyDamage(cryoRight, 999f);
            Assert.That(chain.HasDetachedSegment, Is.True);
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(0.5f).Within(1e-4f));
            chain.TickCargoDecay(10f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(90f).Within(1e-4f));

            // Kopan sağlam olmayan kriyoyu terk edip soldaki kriyodan sonra bio'yu kopar -> bio'nun Prev'i null -> 1.0x
            chain.AbandonDetached();
            Assert.That(chain.TryBreakAfter(cryoLeft), Is.True);
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(1.0f).Within(1e-4f));
            chain.TickCargoDecay(10f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(80f).Within(1e-4f));

            // Yeniden kenetlenince cryoLeft tekrar bio.Prev olur -> 0.5x soğutma anında geri gelir
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(0.5f).Within(1e-4f));
            chain.TickCargoDecay(10f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(75f).Within(1e-4f));
        }

        // ------------------------------------------------------------------ Takip (Prev)

        [Test]
        public void UpdateFollow_PositionsEachModuleAtSpacingBehindPrevious()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f));
            DLNode<ShipModuleState> m1 = chain.AddModuleLast(BioCargoSpec(spacing: 2.5f));
            DLNode<ShipModuleState> m2 = chain.AddModuleLast(FuelCryoSpec(spacing: 3.0f));

            for (int step = 1; step <= 20; step++)
            {
                chain.UpdateFollow(new FlightVector2(0f, step), 0f, step);
            }

            Assert.That(chain.Hull.Value.Position.Z, Is.EqualTo(20f).Within(1e-4f));
            Assert.That(m1.Value.Position.Z, Is.EqualTo(17.5f).Within(1e-4f));
            Assert.That(m2.Value.Position.Z, Is.EqualTo(14.5f).Within(1e-4f));
            Assert.That(m1.Value.CorridorDistance, Is.EqualTo(17.5f).Within(1e-4f));
            Assert.That(m2.Value.CorridorDistance, Is.EqualTo(14.5f).Within(1e-4f));

            for (int step = 1; step <= 10; step++)
            {
                chain.UpdateFollow(new FlightVector2(step, 20f), MathF.PI * 0.5f, 20f + step);
            }

            float d1 = (chain.Hull.Value.Position - m1.Value.Position).Length;
            float d2 = (m1.Value.Position - m2.Value.Position).Length;
            Assert.That(d1, Is.EqualTo(2.5f).Within(1e-3f));
            Assert.That(d2, Is.EqualTo(3.0f).Within(1e-3f));
        }

        // ------------------------------------------------------------------ Kopma ve Hasar

        [Test]
        public void TryBreakAfter_SplitsMiddleAndBehindHull_RejectsTailOrDoubleBreak()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> bio = chain.Hull.Next;

            Assert.That(chain.TryBreakAfter(chain.Attached.Tail), Is.False);
            Assert.That(chain.TryBreakAfter(null), Is.False);

            bool broke = chain.TryBreakAfter(bio, new FlightVector2(0f, -2f));
            Assert.That(broke, Is.True);
            Assert.That(chain.HasDetachedSegment, Is.True);
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.BioCargo }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.FuelCryo, ModuleKind.Turret }));

            Assert.That(chain.TryBreakAfter(chain.Hull), Is.False);

            chain.AbandonDetached();
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.TryBreakAfter(chain.Hull), Is.True);
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.BioCargo }));
        }

        [Test]
        public void ApplyDamage_BreaksAtPrevWhenModuleIntegrityHitsZero_NeverDetachesHull()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> cryo = chain.Hull.Next.Next;

            ModuleDamageResult partial = chain.ApplyDamage(cryo, 30f);
            Assert.That(partial.Detached, Is.False);
            Assert.That(partial.RemainingIntegrity, Is.EqualTo(60f).Within(1e-4f));

            ModuleDamageResult lethal = chain.ApplyDamage(cryo, 100f, new FlightVector2(0f, -1f));
            Assert.That(lethal.Detached, Is.True);
            Assert.That(lethal.RemainingIntegrity, Is.EqualTo(0f));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.BioCargo }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.FuelCryo, ModuleKind.Turret }));

            ModuleDamageResult hullHit = chain.ApplyDamage(chain.Hull, 999f);
            Assert.That(hullHit.Detached, Is.False);
            Assert.That(hullHit.RemainingIntegrity, Is.EqualTo(0f));
        }

        // ------------------------------------------------------------------ Sürüklenme ve Yeniden Kenetlenme

        [Test]
        public void StepDetachedAndTryRecouple_EnforcesCooldownAndDistance_ThenRestoresChain()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), recoupleDistance: 3.0f, recoupleCooldown: 0.5f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(spacing: 2.5f));
            chain.AddModuleLast(FuelCryoSpec(spacing: 2.5f));
            chain.AddModuleLast(TurretSpec(spacing: 2.5f));

            Assert.That(chain.TryBreakAfter(bio, new FlightVector2(0f, -6f)), Is.True);
            Assert.That(chain.CanRecouple, Is.False);
            Assert.That(chain.TryRecouple(), Is.False);

            for (int i = 0; i < 50; i++)
            {
                chain.UpdateFollow(new FlightVector2(0f, i * 0.2f), 0f, i * 0.2f);
                chain.StepDetached(FixedDt, linearDrag: 1.5f);
            }

            Assert.That(chain.RecoupleCooldownRemaining, Is.EqualTo(0f));
            Assert.That(chain.CanRecouple, Is.False, "Menzil dışındayken kenetlenememeli.");
            Assert.That(chain.Detached.Head.Value.Velocity.Z, Is.GreaterThan(-6f).And.LessThan(0f), "Sönümleme hızı azaltmalı.");

            float detachedSpacing = (chain.Detached.Head.Value.Position - chain.Detached.Tail.Value.Position).Length;
            Assert.That(detachedSpacing, Is.EqualTo(2.5f).Within(1e-3f));

            FlightVector2 detachedHeadPos = chain.Detached.Head.Value.Position;
            float targetHullZ = detachedHeadPos.Z + 4.5f;
            float currentHullZ = chain.Hull.Value.Position.Z;
            while (currentHullZ > targetHullZ)
            {
                currentHullZ = MathF.Max(targetHullZ, currentHullZ - 0.5f);
                chain.UpdateFollow(new FlightVector2(detachedHeadPos.X, currentHullZ), 0f, currentHullZ);
            }

            Assert.That(chain.CanRecouple, Is.True);
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.BioCargo,
                ModuleKind.FuelCryo,
                ModuleKind.Turret
            }));
        }

        // ------------------------------------------------------------------ Ters Çevirme

        [Test]
        public void ReverseModules_KeepsHullFirst_AndReversesTrailingOrder()
        {
            ShipChain chain = CreateThreeModuleChain();

            chain.ReverseModules();

            Assert.That(chain.Hull.Value.Kind, Is.EqualTo(ModuleKind.Hull));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.Turret,
                ModuleKind.FuelCryo,
                ModuleKind.BioCargo
            }));
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void UpdateFollowDecayBreakStepRecoupleReverse_AllocateZeroGC()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> bio = chain.Hull.Next;

            TestDelegate hotCycle = () =>
            {
                for (int frame = 0; frame < 30; frame++)
                {
                    chain.UpdateFollow(new FlightVector2(0f, frame * 0.1f), 0f, frame * 0.1f);
                    chain.TickCargoDecay(FixedDt);
                }

                _ = chain.CalculateTotalFuelCapacity();
                chain.TryBreakAfter(bio, new FlightVector2(0f, -0.5f));
                for (int tick = 0; tick < 50; tick++)
                {
                    chain.StepDetached(FixedDt, 1.5f);
                    chain.TickCargoDecay(FixedDt);
                    chain.UpdateFollow(new FlightVector2(0f, 3f), 0f, 3f);
                }

                FlightVector2 detachedPos = chain.Detached.Head.Value.Position;
                chain.UpdateFollow(new FlightVector2(detachedPos.X, detachedPos.Z + 4f), 0f, 0f);
                chain.TryRecouple();
                chain.ReverseModules();
                chain.ReverseModules();
            };
            hotCycle(); // JIT ısınması

            Assert.That(hotCycle, Is.Not.AllocatingGCMemory());
        }
    }
}
