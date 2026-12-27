using System;
using NUnit.Framework;
using Game.Collections;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Oyuncu tıkanmaz: yük vagonunu kaybeden istasyonda, parası biten yolda yardım alır.
    /// </summary>
    public class StationAidTests
    {
        private const int FreightPrice = 350;
        private const int RepairPrice = 40;

        private static ShipChain Train(params ModuleKind[] kinds)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            foreach (ModuleKind kind in kinds)
            {
                chain.AddModuleLast(new ModuleSpec(1, kind, 10f, 20, maxIntegrity: 100f));
            }

            return chain;
        }

        private static AidKind Check(ShipChain chain, int credits, out DLNode<ShipModuleState> broken)
            => StationAid.Check(chain, credits, FreightPrice, RepairPrice, out broken);

        [TestCase(0, AidKind.FreightWagon)]
        [TestCase(349, AidKind.FreightWagon)]
        [TestCase(350, AidKind.None)]
        public void WithoutACargoWagon_AWagonIsGiven_OnlyIfItCannotBeBought(int credits, AidKind expected)
        {
            Assert.That(Check(Train(ModuleKind.Turret), credits, out DLNode<ShipModuleState> broken), Is.EqualTo(expected));
            Assert.That(broken, Is.Null);
        }

        [TestCase(ModuleKind.Freight)]
        [TestCase(ModuleKind.BioCargo)]
        [TestCase(ModuleKind.Passenger)]
        public void AWorkingCargoWagon_NeedsNoAid(ModuleKind kind)
        {
            Assert.That(Check(Train(ModuleKind.Turret, kind), 0, out _), Is.EqualTo(AidKind.None));
        }

        [TestCase(39, AidKind.RepairWagon)]
        [TestCase(40, AidKind.None)]
        public void AFaultyCargoWagon_IsRepaired_OnlyIfTheRepairCannotBePaid(int credits, AidKind expected)
        {
            ShipChain chain = Train(ModuleKind.Turret, ModuleKind.Freight);
            chain.Attached.Tail.Value.Integrity = 10f;
            Assert.That(Check(chain, credits, out DLNode<ShipModuleState> broken), Is.EqualTo(expected));
            Assert.That(broken, expected == AidKind.None ? Is.Null : Is.SameAs(chain.Attached.Tail));
            if (broken != null)
            {
                Assert.That(chain.RepairModuleFull(broken), Is.True);
                Assert.That(Check(chain, credits, out _), Is.EqualTo(AidKind.None), "Yardım bir kez yeter.");
            }
        }

        [Test]
        public void OneWorkingWagon_IsEnough_EvenIfAnotherIsFaulty()
        {
            ShipChain chain = Train(ModuleKind.Freight, ModuleKind.Freight);
            chain.Hull.Next.Value.Integrity = 10f;
            Assert.That(Check(chain, 0, out DLNode<ShipModuleState> broken), Is.EqualTo(AidKind.None));
            Assert.That(broken, Is.Null);
            Assert.Throws<ArgumentNullException>(() => Check(null, 0, out _));
        }

        /// <summary>Oyunun varış sırası: geride kalan silinir, sonra yardım sorulur. 300 kr başlangıç parası vagona yetmez.</summary>
        [TestCase(300, AidKind.FreightWagon)]
        [TestCase(350, AidKind.None)]
        public void WagonLeftBehind_IsGone_BeforeTheAidIsDecided(int credits, AidKind expected)
        {
            ShipChain chain = Train(ModuleKind.Turret, ModuleKind.Freight);
            int lostId = chain.Attached.Tail.Value.ModuleId;
            Assert.That(chain.TryBreakAfter(chain.Hull.Next), Is.True);
            Assert.That(chain.AbandonDetached(), Is.EqualTo(1));
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.ContainsModule(lostId), Is.False);
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(Check(chain, credits, out _), Is.EqualTo(expected));

            DLNode<ShipModuleState> given = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f));
            Assert.That(given.Value.ModuleId, Is.Not.EqualTo(lostId));
            Assert.That(given.Value.HasPayload, Is.False);
            Assert.That(Check(chain, credits, out _), Is.EqualTo(AidKind.None), "İkinci vagon verilmez.");
        }

        // ------------------------------------------------------------------ Yolda parası biten oyuncu

        private static FuelRescue Stranded(float missing, float brokeFuel = 60f)
        {
            var rescue = new FuelRescue(TankerPricing.Default, TankerTuning.Default, brokeFuel);
            rescue.TryOffer(true, missing);
            return rescue;
        }

        [TestCase(0)]
        [TestCase(199)]
        public void BrokePlayer_GetsAShortFill_ForAllThatIsLeft(int credits)
        {
            FuelRescue rescue = Stranded(100f);
            var wallet = new CreditWallet(credits);
            Assert.That(rescue.TryAccept(wallet, TankerOption.FullTank), Is.False);
            Assert.That(rescue.HelpsWhenBroke(wallet), Is.True);
            Assert.That(rescue.TryAccept(wallet, TankerOption.BrokeHelp), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(0));
            Assert.That(rescue.Step(100f), Is.EqualTo(60f));
        }

        [Test]
        public void Help_IsClosed_WhenAnythingIsAffordable_OrTheAssetTurnsItOff()
        {
            Assert.That(Stranded(100f).HelpsWhenBroke(new CreditWallet(200)), Is.False);
            Assert.That(Stranded(250f).HelpsWhenBroke(new CreditWallet(300)), Is.False, "Acil pakete para yetiyor.");
            Assert.That(Stranded(250f).HelpsWhenBroke(new CreditWallet(299)), Is.True);
            FuelRescue off = Stranded(100f, brokeFuel: 0f);
            Assert.That(off.HelpsWhenBroke(new CreditWallet(0)), Is.False);
            Assert.That(off.TryAccept(new CreditWallet(0), TankerOption.BrokeHelp), Is.False);
            Assert.That(Stranded(100f).IsOffered(TankerOption.BrokeHelp), Is.False, "Yardım ücretli seçenek değildir.");
            Assert.That(Stranded(30f).FuelOf(TankerOption.BrokeHelp), Is.EqualTo(30f), "Depo taşmaz.");
            Assert.Throws<ArgumentOutOfRangeException>(() => Stranded(1f, -1f));
        }

        [TestCase(0, 0)]
        [TestCase(50, 50)]
        [TestCase(500, 80)]
        public void BrokenCockpit_CostsAtMostWhatIsLeft(int credits, int paid)
        {
            var rescue = new HullRescue(HullRescueTuning.Default, helpsWhenBroke: true);
            rescue.SetRepairPrice(RepairPrice);
            ShipChain chain = Train(ModuleKind.Freight);
            chain.Hull.Value.Integrity = 0f;
            Assert.That(rescue.TryOffer(chain, isDocked: false), Is.True);
            var wallet = new CreditWallet(credits);
            Assert.That(rescue.PriceFor(wallet), Is.EqualTo(paid));
            Assert.That(rescue.TryAccept(wallet), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(credits - paid));
        }
    }
}
