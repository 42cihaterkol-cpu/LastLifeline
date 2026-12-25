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

        private static ModuleSpec FreightSpec(int defId = 3, float mass = 28f, int cap = 50, float integrity = 140f, int spareParts = 3, float spacing = 2.5f)
            => new ModuleSpec(defId, ModuleKind.Freight, mass, cap, integrity, fuelCapacity: 0f, baseDecaySeconds: 0f, cryoCoolingFactor: 0f, spacing: spacing, spareParts: spareParts);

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
            chain.LoadPayload(bio, 1);
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec());
            chain.LoadPayload(freight, 1);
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
            chain.LoadPayload(bio, 1);
            DLNode<ShipModuleState> cryoRight = chain.AddModuleLast(FuelCryoSpec(coolingFactor: 0.5f));

            // Her iki yanında sağlam FuelCryo -> 0.5 * 0.5 = 0.25x bozulma hızı
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(0.25f).Within(1e-4f));
            chain.TickCargoDecay(20f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(95f).Within(1e-4f));

            // Sağdaki FuelCryo <= %30 arızaya düşerse (Integrity: 90 -> 20) soğutması durur -> yalnızca soldaki aktif kalır -> 0.5x
            chain.ApplyDamage(cryoRight, 70f);
            Assert.That(cryoRight.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(chain.GetBioCargoDecayRateMultiplier(bio), Is.EqualTo(0.5f).Within(1e-4f));
            chain.TickCargoDecay(10f);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(90f).Within(1e-4f));

            // Soldaki kriyodan sonra bio'yu kopar -> bio'nun Prev'i null, sağdaki arızalı -> 1.0x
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

        [Test]
        public void TickCargoDecay_EmptyWagons_DoNotDecayOrCountDown()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(decaySeconds: 10f));
            chain.ApplyDamage(bio, 70f); // 10/80 -> arızalı

            Assert.That(chain.TickCargoDecay(100f), Is.EqualTo(0));
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(bio.Value.IsCriticalLost, Is.False);

            Assert.That(chain.LoadPayload(bio, 999), Is.EqualTo(20), "Kapasiteyle sınırlanmalı.");
            chain.TickCargoDecay(2f); // arızalı -> 2x hız
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(6f).Within(1e-4f));

            Assert.That(chain.UnloadPayload(bio, 999), Is.EqualTo(20));
            Assert.That(bio.Value.HasPayload, Is.False);
            Assert.That(bio.Value.RemainingDecaySeconds, Is.EqualTo(10f).Within(1e-4f));

            Assert.Throws<InvalidOperationException>(() => chain.LoadPayload(chain.Hull, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => chain.LoadPayload(bio, -1));
        }

        // ------------------------------------------------------------------ Taktiksel Diz

        private const float Range = 7f; // 2.5 m aralıkta taret iki yanındaki ikişer vagonu kapsar

        /// <summary>H=Hull, B=BioCargo, P=Passenger, F=Freight, T=Turret, C=FuelCryo, M=Thruster.</summary>
        private static ShipChain ChainFrom(string wagons)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            foreach (char c in wagons)
            {
                switch (c)
                {
                    case 'B': chain.LoadPayload(chain.AddModuleLast(BioCargoSpec()), 1); break;
                    case 'P': chain.AddModuleLast(PassengerSpec()); break;
                    case 'F': chain.AddModuleLast(FreightSpec()); break;
                    case 'T': chain.AddModuleLast(TurretSpec()); break;
                    case 'C': chain.AddModuleLast(FuelCryoSpec()); break;
                    case 'M': chain.AddModuleLast(ThrusterSpec()); break;
                }
            }

            return chain;
        }

        private static string Layout(ShipChain chain)
        {
            string result = string.Empty;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                result += "HBPFTCM"[(int)n.Value.Kind];
            }

            return result;
        }

        [TestCase("", "H")]
        [TestCase("MPTF", "HFTPM")]
        [TestCase("PTMFCBFTB", "HFPTBCBTMF")]
        [TestCase("FBBBBCC", "HFBCBBCB")]
        [TestCase("BCCC", "HCBCC")]
        [TestCase("BBCCC", "HCBCBC")]
        [TestCase("CPC", "HCCP")]
        [TestCase("FFFTTT", "HTFTFTF")]
        [TestCase("MPFTCBFTCBB", "HBCTFBCBTPMF")]
        public void ApplyTacticalOrder_ProducesExpectedLayout_AndIsRepeatable(string input, string expected)
        {
            ShipChain chain = ChainFrom(input);

            chain.ApplyTacticalOrder(Range);
            Assert.That(Layout(chain), Is.EqualTo(expected));
            Assert.That(chain.AttachedCount, Is.EqualTo(input.Length + 1));

            int[] ids = new int[chain.AttachedCount];
            int i = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                ids[i++] = n.Value.ModuleId;
            }

            chain.ApplyTacticalOrder(Range);
            i = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                Assert.That(n.Value.ModuleId, Is.EqualTo(ids[i++]), "İkinci uygulama vagonları yer değiştirmemeli.");
            }
        }

        [Test]
        public void ApplyTacticalOrder_CoolsLoadedBioFirst_AndIgnoresBrokenCryo()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> empty = chain.AddModuleLast(BioCargoSpec());
            chain.AddModuleLast(BioCargoSpec());
            DLNode<ShipModuleState> loaded = chain.AddModuleLast(BioCargoSpec());
            DLNode<ShipModuleState> broken = chain.AddModuleLast(FuelCryoSpec());
            DLNode<ShipModuleState> cryo = chain.AddModuleLast(FuelCryoSpec());
            chain.LoadPayload(loaded, 1);
            chain.ApplyDamage(broken, 70f);

            chain.ApplyTacticalOrder(Range);

            Assert.That(chain.Hull.Next, Is.SameAs(loaded));
            Assert.That(loaded.Next, Is.SameAs(cryo));
            Assert.That(cryo.Next, Is.SameAs(empty));
            Assert.That(chain.Attached.Tail, Is.SameAs(broken));
        }

        [TestCase("FFFFFFFFTT", 7f)]
        [TestCase("TTFFFFFFFFT", 7f)]
        [TestCase("PPPPPPPPTT", 7f)]
        [TestCase("BBPPPCTT", 7f)]
        [TestCase("FFFFFFTT", 5f)]
        public void ApplyTacticalOrder_EnoughTurrets_CoverEveryWagon(string input, float range)
        {
            ShipChain chain = ChainFrom(input);

            Assert.That(chain.ApplyTacticalOrder(range), Is.EqualTo(0));
            Assert.That(CountUncovered(chain, range), Is.EqualTo(0));
        }

        [Test]
        public void ApplyTacticalOrder_TooFewTurrets_ProtectsHighestValueWagons()
        {
            ShipChain chain = ChainFrom("FFFFFFFFFFT"); // 10 yük, 1 taret: en çok 4 yük korunur
            var values = new float[] { 10f, 900f, 20f, 800f, 30f, 700f, 40f, 600f, 50f, 60f };
            var wagons = new DLNode<ShipModuleState>[values.Length];
            DLNode<ShipModuleState> node = chain.Hull.Next;
            for (int i = 0; i < values.Length; i++, node = node.Next)
            {
                wagons[i] = node;
                chain.LoadPayload(node, 1);
                node.Value.CargoValue = values[i];
            }

            Assert.That(chain.ApplyTacticalOrder(Range), Is.EqualTo(6));
            foreach (int i in new[] { 1, 3, 5, 7 })
            {
                Assert.That(IsCovered(chain, wagons[i], Range), Is.True, "Değerli vagon korunmalı: " + values[i]);
            }

            DLNode<ShipModuleState> turret = chain.Hull.Next;
            while (turret.Value.Kind != ModuleKind.Turret)
            {
                turret = turret.Next;
            }

            float first = turret.Prev.Value.CargoValue;
            float second = turret.Next.Value.CargoValue;
            Assert.That(Math.Max(first, second), Is.EqualTo(900f), "En değerli vagon taretin yanında olmalı.");
            Assert.That(Math.Min(first, second), Is.EqualTo(800f));
        }

        [Test]
        public void ApplyTacticalOrder_KeepsCoolingAdjacency_WithTurrets()
        {
            ShipChain chain = ChainFrom("FBTBFCTCBBF");

            chain.ApplyTacticalOrder(Range);

            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.Kind == ModuleKind.BioCargo)
                {
                    Assert.That(chain.GetBioCargoDecayRateMultiplier(n), Is.LessThanOrEqualTo(0.5f), Layout(chain));
                }
            }
        }

        [Test]
        public void ApplyTacticalOrder_SameResultFromAnyStartingOrder()
        {
            ShipChain chain = ChainFrom("MPFTCBFTCBB");
            chain.ApplyTacticalOrder(Range);
            string first = Ids(chain);

            chain.ReverseModules();
            chain.ApplyTacticalOrder(Range);
            Assert.That(Ids(chain), Is.EqualTo(first));
            chain.ApplyTacticalOrder(Range);
            Assert.That(Ids(chain), Is.EqualTo(first));
        }

        private static string Ids(ShipChain chain)
        {
            string result = string.Empty;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                result += n.Value.ModuleId + " ";
            }

            return result;
        }

        private static bool IsCovered(ShipChain chain, DLNode<ShipModuleState> wagon, float range)
        {
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.Kind == ModuleKind.Turret
                    && Math.Abs(n.Value.CorridorDistance - wagon.Value.CorridorDistance) <= range)
                {
                    return true;
                }
            }

            return false;
        }

        private static int CountUncovered(ShipChain chain, float range)
        {
            int uncovered = 0;
            for (DLNode<ShipModuleState> n = chain.Hull.Next; n != null; n = n.Next)
            {
                if (!IsCovered(chain, n, range))
                {
                    uncovered++;
                }
            }

            return uncovered;
        }

        [Test]
        public void ApplyTacticalOrder_DoesNotAllocate()
        {
            ShipChain chain = ChainFrom("MPFTCBFTCBB"); // kokpitle 12 vagon
            TestDelegate cycle = () =>
            {
                chain.ReverseModules();
                chain.ApplyTacticalOrder(Range);
            };
            cycle(); // JIT ısınması

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ MaxChainLength ve Sell / Scrap

        [Test]
        public void MaxChainLength_AllowsTwelfth_RejectsThirteenth()
        {
            ShipChain chain = ChainFrom("FFFFFFFFFF"); // kokpit + 10
            int blocked = 0;
            chain.AttachBlocked += () => blocked++;

            Assert.That(chain.AddModuleLast(FreightSpec()), Is.Not.Null);
            Assert.That(chain.AttachedCount, Is.EqualTo(ShipChain.MaxChainLength));
            Assert.That(chain.AddModuleLast(FreightSpec()), Is.Null);
            Assert.That(chain.InsertModuleAfter(chain.Hull, FreightSpec()), Is.Null);
            Assert.That(chain.AttachedCount, Is.EqualTo(ShipChain.MaxChainLength));
            Assert.That(blocked, Is.EqualTo(2));
        }

        [Test]
        public void MaxChainLength_BlocksRecouple_AndKeepsSegment()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 100f, recoupleCooldown: 0f);
            for (int i = 0; i < 11; i++)
            {
                chain.AddModuleLast(FreightSpec());
            }

            Assert.That(chain.TryBreakAfter(chain.Attached.Tail.Prev.Prev), Is.True); // 2 vagon kopar
            chain.AddModuleLast(FreightSpec());
            chain.AddModuleLast(FreightSpec());

            Assert.That(chain.IsRecoupleBlockedByLength, Is.True);
            Assert.That(chain.TryRecouple(), Is.False);
            Assert.That(chain.HasDetachedSegment, Is.True);

            chain.RemoveModule(chain.Attached.Tail);
            chain.RemoveModule(chain.Attached.Tail);
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(ShipChain.MaxChainLength));
        }

        [Test]
        public void SellAndScrap_EnforceDockHullAndCondition()
        {
            ShipChain chain = ChainFrom("FTP");
            DLNode<ShipModuleState> freight = chain.Hull.Next;
            DLNode<ShipModuleState> turret = freight.Next;
            DLNode<ShipModuleState> passenger = turret.Next;

            Assert.That(chain.TrySellModule(freight, false, 200, out int credits), Is.EqualTo(ModuleTradeResult.NotDocked));
            Assert.That(chain.TrySellModule(chain.Hull, true, 200, out credits), Is.EqualTo(ModuleTradeResult.HullNotTradable));

            chain.LoadPayload(passenger, 1);
            Assert.That(chain.TryScrapModule(passenger, true, 200, out credits), Is.EqualTo(ModuleTradeResult.PassengersAboard));

            Assert.That(chain.TrySellModule(freight, true, 200, out credits), Is.EqualTo(ModuleTradeResult.Success));
            Assert.That(credits, Is.EqualTo(120));
            Assert.That(chain.Hull.Next, Is.SameAs(turret));
            Assert.That(chain.TrySellModule(freight, true, 200, out credits), Is.EqualTo(ModuleTradeResult.NotAttached));

            chain.ApplyDamage(turret, turret.Value.MaxIntegrity * 0.8f);
            Assert.That(chain.TrySellModule(turret, true, 200, out credits), Is.EqualTo(ModuleTradeResult.NotIntact));
            Assert.That(chain.TryScrapModule(turret, true, 200, out credits), Is.EqualTo(ModuleTradeResult.Success));
            Assert.That(credits, Is.EqualTo(30));
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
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
        public void TryBreakAfter_SupportsChainedSplitting_AndRejectsWhenSlotsFull()
        {
            ShipChain chain = CreateThreeModuleChain();
            DLNode<ShipModuleState> bio = chain.Hull.Next;

            Assert.That(chain.TryBreakAfter(chain.Attached.Tail), Is.False);
            Assert.That(chain.TryBreakAfter(null), Is.False);

            // 1. kopma: Hull -> BioCargo | FuelCryo -> Turret
            bool broke = chain.TryBreakAfter(bio, new FlightVector2(0f, -2f));
            Assert.That(broke, Is.True);
            Assert.That(chain.HasDetachedSegment, Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(1));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.BioCargo }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.FuelCryo, ModuleKind.Turret }));

            // Zincirleme bölünme: ana gövde arkasından 2. kopma da başarılı olmalı
            Assert.That(chain.TryBreakAfter(chain.Hull), Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(2));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull }));
            Assert.That(SnapshotKinds(chain.GetDetachedSegment(1)), Is.EqualTo(new[] { ModuleKind.BioCargo }));

            // Kapasitesi 1 olan zincirde ikinci bölme reddedilir
            var singleSlotChain = new ShipChain(ModuleSpec.CreateHull(), maxDetachedSegments: 1);
            DLNode<ShipModuleState> m1 = singleSlotChain.AddModuleLast(BioCargoSpec());
            singleSlotChain.AddModuleLast(TurretSpec());
            Assert.That(singleSlotChain.TryBreakAfter(m1), Is.True);
            Assert.That(singleSlotChain.TryBreakAfter(singleSlotChain.Hull), Is.False);
        }

        [Test]
        public void ThreeStageDamage_MalfunctioningStopsSystems_AndCriticalCountdownFires()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(fuelCapacity: 100f));
            DLNode<ShipModuleState> thruster = chain.AddModuleLast(ThrusterSpec(extraThrust: 10f, maxSpeedBonus: 6f, burnMult: 0.4f));
            DLNode<ShipModuleState> cryo = chain.AddModuleLast(FuelCryoSpec(integrity: 100f, fuel: 80f, coolingFactor: 0.5f));
            DLNode<ShipModuleState> bio = chain.AddModuleLast(new ModuleSpec(
                1, ModuleKind.BioCargo, 10f, 20, maxIntegrity: 100f, baseDecaySeconds: 60f, criticalCountdownSeconds: 5f));
            DLNode<ShipModuleState> passenger = chain.AddModuleLast(new ModuleSpec(
                2, ModuleKind.Passenger, 12f, 15, maxIntegrity: 100f, criticalCountdownSeconds: 4f));

            chain.LoadPayload(bio, 1);
            chain.LoadPayload(passenger, 1);

            int malfunctionEvents = 0;
            int criticalLossEvents = 0;
            chain.ModuleMalfunctioned += _ => malfunctionEvents++;
            chain.ModuleCriticalLoss += _ => criticalLossEvents++;

            // <= %30 Sarı Arıza: Thruster ve FuelCryo sistemleri durmalı
            ModuleDamageResult thrDmg = chain.ApplyDamage(thruster, 75f); // 100 -> 25 (%25)
            ModuleDamageResult cryoDmg = chain.ApplyDamage(cryo, 70f);    // 100 -> 30 (%30 sınır)
            Assert.That(thrDmg.EnteredMalfunction, Is.True);
            Assert.That(thrDmg.NewStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(cryoDmg.NewStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(malfunctionEvents, Is.EqualTo(2));

            ShipPropulsionBonuses bonuses = chain.CalculatePropulsionBonuses();
            Assert.That(bonuses.TotalExtraThrust, Is.EqualTo(0f));
            Assert.That(bonuses.TotalMaxSpeedBonus, Is.EqualTo(0f));
            Assert.That(bonuses.TotalFuelCapacity, Is.EqualTo(100f), "Arızalı FuelCryo ek yakıt sağlamamalı.");

            // BioCargo ve Passenger <= %30 olunca kritik geri sayıma girer
            chain.ApplyDamage(bio, 80f);       // 20/100
            chain.ApplyDamage(passenger, 80f); // 20/100
            Assert.That(malfunctionEvents, Is.EqualTo(4));

            chain.TickCargoDecay(4.1f);
            Assert.That(passenger.Value.IsCriticalLost, Is.True);
            Assert.That(bio.Value.IsCriticalLost, Is.False);
            Assert.That(criticalLossEvents, Is.EqualTo(1));

            chain.TickCargoDecay(1.0f);
            Assert.That(bio.Value.IsCriticalLost, Is.True);
            Assert.That(bio.Value.IsSpoiled, Is.True);
            Assert.That(criticalLossEvents, Is.EqualTo(2));
        }

        [Test]
        public void ExplosionAtZero_RemovesModule_DetachesTrailing_AndFuelCryoSplashesPrevNext()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(maxIntegrity: 200f), recoupleDistance: 4f, recoupleCooldown: 0f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(integrity: 80f));
            DLNode<ShipModuleState> cryo = chain.AddModuleLast(new ModuleSpec(
                5, ModuleKind.FuelCryo, 14f, 0, maxIntegrity: 90f, fuelCapacity: 80f, cryoCoolingFactor: 0.5f, cryoExplosionSplashDamage: 35f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec(integrity: 100f));

            int destroyedEvents = 0;
            chain.ModuleDestroyed += _ => destroyedEvents++;

            // FuelCryo %0 patlaması -> Remove ile silinir, Turret kopar, BioCargo ve Turret 35'er alan hasarı alır
            ModuleDamageResult boom = chain.ApplyDamage(cryo, 100f, new FlightVector2(0f, -1f));

            Assert.That(boom.Destroyed, Is.True);
            Assert.That(boom.Detached, Is.True);
            Assert.That(boom.NewStage, Is.EqualTo(ModuleHealthStage.Destroyed));
            Assert.That(destroyedEvents, Is.EqualTo(1));
            Assert.That(cryo.IsLinked, Is.False, "Patlayan FuelCryo DoublyLinkedList.Remove ile çıkarılmalı.");
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.BioCargo }));
            Assert.That(SnapshotKinds(chain.Detached), Is.EqualTo(new[] { ModuleKind.Turret }));
            Assert.That(bio.Value.Integrity, Is.EqualTo(45f).Within(1e-4f));
            Assert.That(turret.Value.Integrity, Is.EqualTo(65f).Within(1e-4f));

            // Ana kokpit %0'a inse bile asla silinmez veya kopmaz
            ModuleDamageResult hullHit = chain.ApplyDamage(chain.Hull, 999f);
            Assert.That(hullHit.Detached, Is.False);
            Assert.That(hullHit.Destroyed, Is.False);
            Assert.That(chain.Hull.IsLinked, Is.True);
        }

        [Test]
        public void ChainedSplitting_SupportsMultipleDetachedSegments_AndRecouplesBoth()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), recoupleDistance: 4.5f, recoupleCooldown: 0f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(spacing: 2.5f));
            DLNode<ShipModuleState> cryo = chain.AddModuleLast(FuelCryoSpec(spacing: 2.5f));
            chain.AddModuleLast(TurretSpec(spacing: 2.5f));

            // 1. kopma: cryo arkasından Turret kopar
            Assert.That(chain.TryBreakAfter(cryo), Is.True);
            // 2. kopma: bio arkasından cryo kopar
            Assert.That(chain.TryBreakAfter(bio), Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(2));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[] { ModuleKind.Hull, ModuleKind.BioCargo }));

            // İlk yakın olan cryo kenetlenir, ardından Turret de geri kenetlenir
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(1));
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(0));
            Assert.That(SnapshotKinds(chain.Attached), Is.EqualTo(new[]
            {
                ModuleKind.Hull,
                ModuleKind.BioCargo,
                ModuleKind.FuelCryo,
                ModuleKind.Turret
            }));
        }

        [Test]
        public void RepairKitInventory_BuyEnforcesDockPriceAndCap_WithoutLoadingWagons()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec(cap: 50, spareParts: 0));
            var wallet = new CreditWallet(1000);

            Assert.That(chain.RepairKits, Is.EqualTo(0));
            Assert.That(chain.TryBuyRepairKit(isDocked: false, wallet), Is.EqualTo(StationServiceStatus.NotDocked));
            Assert.That(wallet.Balance, Is.EqualTo(1000));

            for (int i = 1; i <= ShipChain.MaxRepairKits; i++)
            {
                Assert.That(chain.TryBuyRepairKit(isDocked: true, wallet), Is.EqualTo(StationServiceStatus.Success));
                Assert.That(chain.RepairKits, Is.EqualTo(i));
            }

            Assert.That(wallet.Balance, Is.EqualTo(1000 - (ShipChain.MaxRepairKits * ShipChain.RepairKitPrice)));
            Assert.That(freight.Value.CurrentLoad, Is.EqualTo(0), "Tamir kiti vagona yük olarak girmemeli.");
            Assert.That(chain.CanAddRepairKit, Is.False);

            // 6. kit reddedilmeli ve kredi düşmemeli
            int balanceAtCap = wallet.Balance;
            Assert.That(chain.TryBuyRepairKit(isDocked: true, wallet), Is.EqualTo(StationServiceStatus.NothingToDo));
            Assert.That(wallet.Balance, Is.EqualTo(balanceAtCap));
            Assert.That(chain.RepairKits, Is.EqualTo(ShipChain.MaxRepairKits));

            // Yetersiz kredi reddedilmeli
            var freshChain = new ShipChain(ModuleSpec.CreateHull());
            var poorWallet = new CreditWallet(ShipChain.RepairKitPrice - 1);
            Assert.That(freshChain.TryBuyRepairKit(isDocked: true, poorWallet), Is.EqualTo(StationServiceStatus.InsufficientCredits));
            Assert.That(freshChain.RepairKits, Is.EqualTo(0));
            Assert.That(poorWallet.Balance, Is.EqualTo(ShipChain.RepairKitPrice - 1));
        }

        [Test]
        public void StationaryRepair_TakesFiveSeconds_RepairsMostDamagedToFull_AndSpendsKitOnFinish()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(integrity: 100f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec(integrity: 100f));
            Assert.That(chain.TryAddRepairKit(2), Is.True);

            // İki vagon da %30 üstünde hasarlı: turret (%55) bio'dan (%80) daha hasarlı
            chain.ApplyDamage(bio, 20f);
            chain.ApplyDamage(turret, 45f);
            Assert.That(bio.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));
            Assert.That(turret.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Active));

            // Hareket halindeyken tamir başlamamalı ve kit harcanmamalı
            RepairResult moving = chain.TryStartRepair(currentSpeed: 4.0f);
            Assert.That(moving.Succeeded, Is.False);
            Assert.That(moving.FailReason, Is.EqualTo(RepairFailReason.ShipMoving));
            Assert.That(chain.IsRepairing, Is.False);
            Assert.That(chain.RepairKits, Is.EqualTo(2));

            // Dururken en hasarlı vagon (turret) için 5 sn tamir başlar; kit henüz harcanmaz
            int repairedEvents = 0;
            chain.ModuleRepaired += _ => repairedEvents++;
            RepairResult started = chain.TryStartRepair(currentSpeed: 0f);
            Assert.That(started.Succeeded, Is.True);
            Assert.That(chain.IsRepairing, Is.True);
            Assert.That(chain.RepairingModuleId, Is.EqualTo(turret.Value.ModuleId));
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(ShipChain.RepairDurationSeconds).Within(1e-4f));
            Assert.That(chain.RepairKits, Is.EqualTo(2));

            // Aynı anda ikinci tamir başlatılamaz, süre sıfırlanmaz
            Assert.That(chain.StepRepair(2f, currentSpeed: 0f, out _), Is.False);
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(3f).Within(1e-4f));
            RepairResult duplicate = chain.TryStartRepair(currentSpeed: 0f);
            Assert.That(duplicate.Succeeded, Is.False);
            Assert.That(chain.RepairingModuleId, Is.EqualTo(turret.Value.ModuleId));
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(3f).Within(1e-4f));
            Assert.That(chain.RepairKits, Is.EqualTo(2));

            // Duraklatma (dt = 0) sayacı ilerletmez
            Assert.That(chain.StepRepair(0f, currentSpeed: 0f, out _), Is.False);
            Assert.That(chain.RepairRemainingSeconds, Is.EqualTo(3f).Within(1e-4f));

            // Kalan 3 sn tamamlanınca 1 kit harcanır ve turret %100 olur
            Assert.That(chain.StepRepair(3f, currentSpeed: 0f, out RepairResult firstDone), Is.True);
            Assert.That(firstDone.Succeeded, Is.True);
            Assert.That(firstDone.RepairedModuleId, Is.EqualTo(turret.Value.ModuleId));
            Assert.That(firstDone.RemainingSpareParts, Is.EqualTo(1));
            Assert.That(chain.IsRepairing, Is.False);
            Assert.That(chain.RepairingModuleId, Is.EqualTo(-1));
            Assert.That(turret.Value.Integrity, Is.EqualTo(turret.Value.MaxIntegrity).Within(1e-4f));
            Assert.That(bio.Value.Integrity, Is.EqualTo(80f).Within(1e-4f));
            Assert.That(repairedEvents, Is.EqualTo(1));

            // İkinci tamir kalan hasarlı vagonu (bio) %100 onarır
            Assert.That(chain.TryStartRepair(currentSpeed: 0f).Succeeded, Is.True);
            Assert.That(chain.StepRepair(ShipChain.RepairDurationSeconds, currentSpeed: 0f, out RepairResult secondDone), Is.True);
            Assert.That(secondDone.RepairedModuleId, Is.EqualTo(bio.Value.ModuleId));
            Assert.That(secondDone.RemainingSpareParts, Is.EqualTo(0));
            Assert.That(bio.Value.Integrity, Is.EqualTo(bio.Value.MaxIntegrity).Within(1e-4f));

            // Hasarlı vagon yoksa tamir başlamaz
            RepairResult noDamaged = chain.TryStartRepair(currentSpeed: 0f);
            Assert.That(noDamaged.Succeeded, Is.False);
            Assert.That(noDamaged.FailReason, Is.EqualTo(RepairFailReason.NoMalfunctioningModule));

            // Kit kalmadığında yeni hasar için tamir başlamaz
            chain.ApplyDamage(turret, 75f);
            RepairResult noKits = chain.TryStartRepair(currentSpeed: 0f);
            Assert.That(noKits.Succeeded, Is.False);
            Assert.That(noKits.FailReason, Is.EqualTo(RepairFailReason.NoSpareParts));
        }

        [Test]
        public void StationaryRepair_CancelsWithoutSpendingKit_WhenShipMovesOrWagonDetaches()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(integrity: 100f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec(integrity: 100f));
            Assert.That(chain.TryAddRepairKit(2), Is.True);

            chain.ApplyDamage(turret, 60f); // 40/100

            // 1) Tren hareket ederse tamir iptal olur, kit harcanmaz
            Assert.That(chain.TryStartRepair(0f).Succeeded, Is.True);
            Assert.That(chain.StepRepair(2.5f, 0f, out _), Is.False);
            Assert.That(chain.StepRepair(0.1f, currentSpeed: 1.5f, out RepairResult moved), Is.False);
            Assert.That(moved.FailReason, Is.EqualTo(RepairFailReason.ShipMoving));
            Assert.That(chain.IsRepairing, Is.False);
            Assert.That(chain.RepairKits, Is.EqualTo(2));
            Assert.That(turret.Value.Integrity, Is.EqualTo(40f).Within(1e-4f));

            // 2) Tamir edilen vagon koparsa tamir iptal olur, kit harcanmaz
            Assert.That(chain.TryStartRepair(0f).Succeeded, Is.True);
            Assert.That(chain.StepRepair(1.5f, 0f, out _), Is.False);
            Assert.That(chain.TryBreakAfter(bio), Is.True);
            Assert.That(chain.IsRepairing, Is.False);
            Assert.That(chain.RepairingModuleId, Is.EqualTo(-1));
            Assert.That(chain.RepairKits, Is.EqualTo(2));
            Assert.That(turret.Value.Integrity, Is.EqualTo(40f).Within(1e-4f));
        }

        [Test]
        public void DerelictSalvage_TowsHiddenWagonWithConcat_AndInspectOnDockRevealsContents()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(spacing: 2.5f), recoupleDistance: 4.0f, recoupleCooldown: 0f);
            chain.UpdateFollow(new FlightVector2(0f, 10f), 0f, 10f);

            DLNode<ShipModuleState> derelict = chain.SpawnDerelictWagon(
                BioCargoSpec(decaySeconds: 40f),
                position: new FlightVector2(0f, 7.5f),
                headingRadians: 0f,
                hiddenOutcome: DerelictRevealOutcome.SpoiledBioCargo);

            Assert.That(derelict, Is.Not.Null);
            Assert.That(derelict.Value.IsUninspectedDerelict, Is.True);
            Assert.That(derelict.Value.DerelictHint, Is.EqualTo(DerelictHintKind.CoolingLeak));
            Assert.That(chain.IsDetachedSegmentDerelict(0), Is.True);

            var telemetryCheck = new WagonTelemetryEntry[4];
            int tCount = chain.FillTelemetryOrder(telemetryCheck);
            Assert.That(tCount, Is.EqualTo(1), "Bağlanmamış enkaz can barında görünmez.");

            // Seferde yaklaşıp Concat ile çekilir; istasyona varana kadar içerik gizli kalır ve bozulma işlemez
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(chain.FillTelemetryOrder(telemetryCheck), Is.EqualTo(2));
            Assert.That(telemetryCheck[1].Kind, Is.EqualTo(ModuleKind.BioCargo));
            Assert.That(telemetryCheck[1].IsDetached, Is.False);
            Assert.That(telemetryCheck[1].DerelictHint, Is.EqualTo(DerelictHintKind.CoolingLeak));
            chain.TickCargoDecay(15f);
            Assert.That(derelict.Value.IsUninspectedDerelict, Is.True);
            Assert.That(derelict.Value.RemainingDecaySeconds, Is.EqualTo(40f).Within(1e-4f));

            // İstasyona yanaşınca içerik açığa çıkar
            int inspectedEvents = 0;
            chain.DerelictInspected += _ => inspectedEvents++;
            int revealed = chain.InspectDerelictsOnDock();

            Assert.That(revealed, Is.EqualTo(1));
            Assert.That(inspectedEvents, Is.EqualTo(1));
            Assert.That(derelict.Value.IsUninspectedDerelict, Is.False);
            Assert.That(derelict.Value.RevealedDerelictOutcome, Is.EqualTo(DerelictRevealOutcome.SpoiledBioCargo));
            Assert.That(derelict.Value.IsSpoiled, Is.True);

            // Farklı enkaz türleri için tek kelimelik zayıf telemetri ipuçları (FaintLifeSign & HeavyMetal)
            DLNode<ShipModuleState> passengerDerelict = chain.SpawnDerelictWagon(
                PassengerSpec(),
                new FlightVector2(0f, -15f),
                0f,
                DerelictRevealOutcome.SurvivingPassengers);
            DLNode<ShipModuleState> freightDerelict = chain.SpawnDerelictWagon(
                FreightSpec(),
                new FlightVector2(0f, -25f),
                0f,
                DerelictRevealOutcome.SparePartsFreight);

            Assert.That(passengerDerelict.Value.DerelictHint, Is.EqualTo(DerelictHintKind.FaintLifeSign));
            Assert.That(freightDerelict.Value.DerelictHint, Is.EqualTo(DerelictHintKind.HeavyMetal));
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

        // ------------------------------------------------------------------ Kopuk Parça Hasar ve Telemetri Sıralaması

        [Test]
        public void ApplyDamageToDetachedModule_Malfunctions_DoesNotSubSplit_AndDestroysWithCryoSplash()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 3.5f, recoupleCooldown: 0.5f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec());
            DLNode<ShipModuleState> cryo = chain.AddModuleLast(new ModuleSpec(
                5, ModuleKind.FuelCryo, 14f, 0, maxIntegrity: 100f, fuelCapacity: 80f, cryoCoolingFactor: 0.5f, spacing: 2.5f, cryoExplosionSplashDamage: 40f));
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec(integrity: 100f));
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec(integrity: 30f));

            Assert.That(chain.TryBreakAfter(bio), Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(1));

            int malfunctionCount = 0;
            int destroyedCount = 0;
            chain.ModuleMalfunctioned += _ => malfunctionCount++;
            chain.ModuleDestroyed += _ => destroyedCount++;

            // 1. Kopuk parçadaki Freight gövdesine darbe -> <= %30 Sarı Arıza (alt-bölünme yok)
            ModuleDamageResult malf = chain.ApplyDamageToDetachedModule(0, freight, 75f);
            Assert.That(malf.EnteredMalfunction, Is.True);
            Assert.That(malf.Detached, Is.False);
            Assert.That(malf.NewStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            Assert.That(malfunctionCount, Is.EqualTo(1));

            // 2. Ortadaki Freight %0'a inip yok olur -> tekrar SplitAfter olmadan Remove edilir (Cryo -> Turret aynı slotta kalır)
            ModuleDamageResult freightDestroy = chain.ApplyDamageToDetachedModule(0, freight, 25f);
            Assert.That(freightDestroy.Destroyed, Is.True);
            Assert.That(freightDestroy.Detached, Is.False);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(1));
            Assert.That(SnapshotKinds(chain.GetDetachedSegment(0)), Is.EqualTo(new[] { ModuleKind.FuelCryo, ModuleKind.Turret }));

            // 3. Kopuk parçadaki FuelCryo %0'a inip patlar -> Turret alan hasarıyla %0 olur, slot 0 tamamen temizlenir
            ModuleDamageResult cryoDestroy = chain.ApplyDamageToDetachedModule(0, cryo, 100f);
            Assert.That(cryoDestroy.Destroyed, Is.True);
            Assert.That(destroyedCount, Is.EqualTo(3)); // Freight + Cryo + splash ile yok olan Turret
            Assert.That(chain.IsDetachedSegmentActive(0), Is.False);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(0));
            Assert.That(turret.IsLinked, Is.False);
        }

        [Test]
        public void FillTelemetryOrder_PreservesHeadToTail_AndFrontToBackDetachedOrder_AcrossSplitsAndRecouple_ZeroGC()
        {
            var chain = new ShipChain(
                ModuleSpec.CreateHull(spacing: 2.5f),
                recoupleDistance: 3.5f,
                recoupleCooldown: 0.2f,
                initialHeadingRadians: MathF.PI * 0.5f);

            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec(spacing: 2.5f));       // ID 1
            DLNode<ShipModuleState> cryo = chain.AddModuleLast(FuelCryoSpec(spacing: 2.5f));     // ID 2
            DLNode<ShipModuleState> freight = chain.AddModuleLast(FreightSpec(spacing: 2.5f));   // ID 3
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec(spacing: 2.5f));     // ID 4
            DLNode<ShipModuleState> thruster = chain.InsertModuleAfter(chain.Hull, ThrusterSpec(spacing: 2.5f)); // ID 5

            var entries = new WagonTelemetryEntry[8];
            int count = chain.FillTelemetryOrder(entries);
            Assert.That(count, Is.EqualTo(6));
            int[] expectedOrder =
            {
                chain.Hull.Value.ModuleId,
                thruster.Value.ModuleId,
                bio.Value.ModuleId,
                cryo.Value.ModuleId,
                freight.Value.ModuleId,
                turret.Value.ModuleId
            };
            for (int i = 0; i < count; i++)
            {
                Assert.That(entries[i].ModuleId, Is.EqualTo(expectedOrder[i]));
                Assert.That(entries[i].IsDetached, Is.False);
            }

            // Ana gövdeyi arkadan öne doğru 3 kez böl (slot 0: Turret, slot 1: Freight, slot 2: Cryo)
            // Dahili slot indeksi ters sırada olsa bile telemetri her zaman önden arkaya sıralamalıdır
            Assert.That(chain.TryBreakAfter(freight), Is.True);
            Assert.That(chain.TryBreakAfter(cryo), Is.True);
            Assert.That(chain.TryBreakAfter(bio), Is.True);
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(3));

            count = chain.FillTelemetryOrder(entries);
            Assert.That(count, Is.EqualTo(6));
            for (int i = 0; i < count; i++)
            {
                Assert.That(entries[i].ModuleId, Is.EqualTo(expectedOrder[i]));
                Assert.That(entries[i].IsDetached, Is.EqualTo(i >= 3));
            }

            // Bekleme süresi dolunca parçaları sırayla geri kenetle (Concat)
            chain.StepDetached(0.25f, linearDrag: 0f);
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.HasDetachedSegment, Is.False);

            count = chain.FillTelemetryOrder(entries);
            Assert.That(count, Is.EqualTo(6));
            for (int i = 0; i < count; i++)
            {
                Assert.That(entries[i].ModuleId, Is.EqualTo(expectedOrder[i]));
                Assert.That(entries[i].IsDetached, Is.False);
            }

            // Telemetri sıralama çağrısı 0 GC tahsis etmelidir
            TestDelegate fillOrder = () => chain.FillTelemetryOrder(entries);
            fillOrder();
            Assert.That(fillOrder, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void UpdateFollowDecayRepairBreakStepRecouple_AllocateZeroGC()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), recoupleDistance: 4f, recoupleCooldown: 0f);
            DLNode<ShipModuleState> bio = chain.AddModuleLast(BioCargoSpec());
            DLNode<ShipModuleState> turret = chain.AddModuleLast(TurretSpec(integrity: 100f));
            chain.AddModuleLast(FreightSpec());
            var wallet = new CreditWallet(100000);

            TestDelegate hotCycle = () =>
            {
                for (int frame = 0; frame < 30; frame++)
                {
                    chain.UpdateFollow(new FlightVector2(0f, frame * 0.1f), 0f, frame * 0.1f);
                    chain.TickCargoDecay(FixedDt);
                }

                _ = chain.CalculatePropulsionBonuses();
                _ = chain.CalculateTotalSpareParts();
                chain.TryBuyRepairKit(isDocked: true, wallet);
                chain.ApplyDamage(turret, 35f);
                chain.TryStartRepair(0f);
                chain.StepRepair(2.5f, 0f, out _);
                chain.StepRepair(2.5f, 0f, out _);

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
                chain.InspectDerelictsOnDock();
                chain.ReverseModules();
                chain.ReverseModules();
            };
            hotCycle(); // JIT ısınması

            Assert.That(hotCycle, Is.Not.AllocatingGCMemory());
        }
    }
}
