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
    /// başlangıç gövde garantisi, sona/araya modül ekleme, çıkarma, <c>Prev</c> üzerinden takip,
    /// darbede bölme kopması, hasar eşiği, sürüklenme + bekleme süresi + yeniden kenetlenme,
    /// ters çevirme ve Zero-GC doğrulaması.
    /// </summary>
    public class ShipChainTests
    {
        private const float FixedDt = 0.02f;

        private static ModuleSpec CargoSpec(int defId = 1, float mass = 12f, int cap = 20, float integrity = 100f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Cargo, mass, cap, integrity, 0f, spacing);

        private static ModuleSpec ShieldSpec(int defId = 2, float mass = 10f, float shield = 50f, float integrity = 120f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Shield, mass, 0, integrity, shield, spacing);

        private static ModuleSpec TurretSpec(int defId = 3, float mass = 15f, float integrity = 90f, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Turret, mass, 0, integrity, 0f, spacing);

        private static ShipChain CreateThreeModuleChain()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 3.5f, recoupleCooldown: 0.5f);
            chain.AddModuleLast(CargoSpec(1));
            chain.AddModuleLast(ShieldSpec(2));
            chain.AddModuleLast(TurretSpec(3));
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
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 4f, recoupleCooldown: 0.5f);

            Assert.That(chain.AttachedCount, Is.EqualTo(1));
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.DetachedCount, Is.EqualTo(0));
            Assert.That(chain.Hull, Is.Not.Null);
            Assert.That(chain.Hull.Value.Kind, Is.EqualTo(ModuleKind.Hull));
            Assert.That(chain.Hull.Value.ModuleId, Is.EqualTo(0));
            Assert.That(chain.RecoupleDistance, Is.EqualTo(4f));

            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipChain(ModuleSpec.CreateHull(), recoupleCooldown: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.Cargo, 0f, 10, 50f, 0f, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.Cargo, 10f, -1, 50f, 0f, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.Cargo, 10f, 10, 0f, 0f, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.Cargo, 10f, 10, 50f, -1f, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModuleSpec(1, ModuleKind.Cargo, 10f, 10, 50f, 0f, 0f));
        }

        // ------------------------------------------------------------------ Ekleme / Araya Ekleme / Çıkarma

        [Test]
        public void AddLastAndInsertAfter_MaintainOrderAndTotals()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(mass: 25f));
            DLNode<ShipModuleState> cargo1 = chain.AddModuleLast(CargoSpec(1, mass: 12f, cap: 20));
            chain.AddModuleLast(TurretSpec(3, mass: 15f));

            // Kargo ile taret arasına kalkan ekle
            DLNode<ShipModuleState> shield = chain.InsertModuleAfter(cargo1, ShieldSpec(2, mass: 10f));

            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.Cargo,
                ModuleKind.Shield,
                ModuleKind.Turret
            }));
            Assert.That(shield.Prev, Is.SameAs(cargo1));
            Assert.That(chain.CalculateTotalMass(), Is.EqualTo(62f).Within(1e-4f));
            Assert.That(chain.CalculateTotalCargoCapacity(), Is.EqualTo(20));
        }

        [Test]
        public void RemoveModule_RemovesTrailing_AndRejectsHullOrNull()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> shieldNode = chain.Hull.Next.Next;

            chain.RemoveModule(shieldNode);

            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.Cargo,
                ModuleKind.Turret
            }));
            Assert.Throws<InvalidOperationException>(() => chain.RemoveModule(chain.Hull));
            Assert.Throws<ArgumentNullException>(() => chain.RemoveModule(null));
        }

        // ------------------------------------------------------------------ Takip (Prev)

        [Test]
        public void UpdateFollow_PositionsEachModuleAtSpacingBehindPrevious()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f));
            DLNode<ShipModuleState> m1 = chain.AddModuleLast(CargoSpec(spacing: 2.5f));
            DLNode<ShipModuleState> m2 = chain.AddModuleLast(ShieldSpec(spacing: 3.0f));

            // Gövde +Z yönünde 20m ilerlesin
            for (int step = 1; step <= 20; step++)
            {
                chain.UpdateFollow(new FlightVector2(0f, step), 0f, step);
            }

            Assert.That(chain.Hull.Value.Position.Z, Is.EqualTo(20f).Within(1e-4f));
            Assert.That(m1.Value.Position.Z, Is.EqualTo(17.5f).Within(1e-4f));
            Assert.That(m2.Value.Position.Z, Is.EqualTo(14.5f).Within(1e-4f));
            Assert.That(m1.Value.CorridorDistance, Is.EqualTo(17.5f).Within(1e-4f));
            Assert.That(m2.Value.CorridorDistance, Is.EqualTo(14.5f).Within(1e-4f));

            // Gövde +X yönüne dönüp ilerlediğinde aralıklar korunmalı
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
            DLNode<ShipModuleState> cargo = chain.Hull.Next;

            // Kuyruktan sonra kopma yok
            Assert.That(chain.TryBreakAfter(chain.Attached.Tail), Is.False);
            Assert.That(chain.TryBreakAfter(null), Is.False);

            // Ortadan kopma: Hull -> Cargo | Shield -> Turret
            bool broke = chain.TryBreakAfter(cargo, new FlightVector2(0f, -2f));
            Assert.That(broke, Is.True);
            Assert.That(chain.HasDetachedSegment, Is.True);
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.Cargo }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.Shield, ModuleKind.Turret }));

            // Aktif kopuk parça varken ikinci kopma reddedilir
            Assert.That(chain.TryBreakAfter(chain.Hull), Is.False);

            // Terk edildikten sonra gövdenin hemen arkasından yeni kopma yapılabilir
            chain.AbandonDetached();
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.TryBreakAfter(chain.Hull), Is.True);
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.Cargo }));
        }

        [Test]
        public void ApplyDamage_BreaksAtPrevWhenModuleIntegrityHitsZero_NeverDetachesHull()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> shield = chain.Hull.Next.Next;

            ModuleDamageResult partial = chain.ApplyDamage(shield, 40f);
            Assert.That(partial.Detached, Is.False);
            Assert.That(partial.RemainingIntegrity, Is.EqualTo(80f).Within(1e-4f));

            ModuleDamageResult lethal = chain.ApplyDamage(shield, 100f, new FlightVector2(0f, -1f));
            Assert.That(lethal.Detached, Is.True);
            Assert.That(lethal.RemainingIntegrity, Is.EqualTo(0f));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.Cargo }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.Shield, ModuleKind.Turret }));

            // Ana gövde yıkılsa bile kendi kendini koparmaz
            ModuleDamageResult hullHit = chain.ApplyDamage(chain.Hull, 999f);
            Assert.That(hullHit.Detached, Is.False);
            Assert.That(hullHit.RemainingIntegrity, Is.EqualTo(0f));
        }

        // ------------------------------------------------------------------ Sürüklenme ve Yeniden Kenetlenme

        [Test]
        public void StepDetachedAndTryRecouple_EnforcesCooldownAndDistance_ThenRestoresChain()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), recoupleDistance: 3.0f, recoupleCooldown: 0.5f);
            DLNode<ShipModuleState> cargo = chain.AddModuleLast(CargoSpec(spacing: 2.5f));
            chain.AddModuleLast(ShieldSpec(spacing: 2.5f));
            chain.AddModuleLast(TurretSpec(spacing: 2.5f));

            // Kopma anında cooldown aktif -> yakınken bile kenetlenemez
            Assert.That(chain.TryBreakAfter(cargo, new FlightVector2(0f, -6f)), Is.True);
            Assert.That(chain.CanRecouple, Is.False);
            Assert.That(chain.TryRecouple(), Is.False);

            // 1 saniye sürüklenme + gövde ileri uzaklaşma: menzil dışı
            for (int i = 0; i < 50; i++)
            {
                chain.UpdateFollow(new FlightVector2(0f, i * 0.2f), 0f, i * 0.2f);
                chain.StepDetached(FixedDt, linearDrag: 1.5f);
            }

            Assert.That(chain.RecoupleCooldownRemaining, Is.EqualTo(0f));
            Assert.That(chain.CanRecouple, Is.False, "Menzil dışındayken kenetlenememeli.");
            Assert.That(chain.Detached.Head.Value.Velocity.Z, Is.GreaterThan(-6f).And.LessThan(0f), "Sönümleme hızı azaltmalı.");

            // Kopan parçadaki alt modül (Turret), Shield arkasında takip etmeyi sürdürmeli
            float detachedSpacing = (chain.Detached.Head.Value.Position - chain.Detached.Tail.Value.Position).Length;
            Assert.That(detachedSpacing, Is.EqualTo(2.5f).Within(1e-3f));

            // Geri manevra: gövdeyi kopan parçanın önüne sürekli adımlarla yanaştır (ışınlanmadan)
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
                ModuleKind.Cargo,
                ModuleKind.Shield,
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
                ModuleKind.Shield,
                ModuleKind.Cargo
            }));
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void UpdateFollowBreakStepRecoupleReverse_AllocateZeroGC()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> cargo = chain.Hull.Next;

            TestDelegate hotCycle = () =>
            {
                for (int frame = 0; frame < 30; frame++)
                {
                    chain.UpdateFollow(new FlightVector2(0f, frame * 0.1f), 0f, frame * 0.1f);
                }

                chain.TryBreakAfter(cargo, new FlightVector2(0f, -0.5f));
                for (int tick = 0; tick < 50; tick++)
                {
                    chain.StepDetached(FixedDt, 1.5f);
                    chain.UpdateFollow(new FlightVector2(0f, 3f), 0f, 3f);
                }

                // Yaklaş ve yeniden kenetlen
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
