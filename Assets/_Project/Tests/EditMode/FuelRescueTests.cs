using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Acil yakıt tankeri: teklif, ödeme, dolum, ayrılma ve 0 GC testleri.</summary>
    public class FuelRescueTests
    {
        private const float Step = 0.02f;

        // 250 eksik yakıt x 2 kr = 500 kr
        private const float Missing = 250f;
        private const TankerOption Full = TankerOption.FullTank;
        private const TankerOption Pack = TankerOption.EmergencyPack;

        private static FuelRescue Rescue() => new FuelRescue(TankerPricing.Default, TankerTuning.Default);

        private static CreditWallet Wallet(int credits) => new CreditWallet(credits);

        private static float Run(FuelRescue rescue, FuelRescuePhase until, float step = Step)
        {
            float fuel = 0f;
            for (int i = 0; i < 10000 && rescue.Phase != until; i++)
            {
                fuel += rescue.Step(step);
            }

            Assert.That(rescue.Phase, Is.EqualTo(until));
            return fuel;
        }

        [Test]
        public void Offer_OpensOnlyWhenStranded_AndOnlyOnce()
        {
            FuelRescue rescue = Rescue();

            Assert.That(rescue.TryOffer(false, Missing), Is.False);
            Assert.That(rescue.TryOffer(true, Missing), Is.True);
            Assert.That(rescue.TryOffer(true, Missing), Is.False);
            Assert.That(rescue.HoldsShip, Is.True);
            Assert.That(rescue.Step(10f), Is.Zero, "Cevap verilmeden tanker yola çıkmaz.");
            Assert.That(rescue.Phase, Is.EqualTo(FuelRescuePhase.Offer));
        }

        [Test]
        public void Accept_TakesPriceOnce_AndSendsTanker()
        {
            FuelRescue rescue = Rescue();
            CreditWallet wallet = Wallet(1200);

            Assert.That(rescue.TryAccept(wallet, Full), Is.False, "Teklif yokken ücret alınmaz.");
            rescue.TryOffer(true, Missing);
            Assert.That(rescue.TryAccept(wallet, Full), Is.True);
            Assert.That(rescue.TryAccept(wallet, Full), Is.False);

            Assert.That(wallet.Balance, Is.EqualTo(700));
            Assert.That(rescue.Phase, Is.EqualTo(FuelRescuePhase.Approaching));
            Assert.That(rescue.TankerOffset, Is.EqualTo(-FuelRescue.StartDistance));
        }

        [TestCase(499, false)]
        [TestCase(500, true)]
        public void Accept_NeedsFullPrice(int credits, bool accepted)
        {
            FuelRescue rescue = Rescue();
            CreditWallet wallet = Wallet(credits);
            rescue.TryOffer(true, Missing);

            Assert.That(rescue.TryAccept(wallet, Full), Is.EqualTo(accepted));
            Assert.That(wallet.Balance, Is.EqualTo(accepted ? 0 : credits));
            Assert.That(rescue.Phase, Is.EqualTo(accepted ? FuelRescuePhase.Approaching : FuelRescuePhase.Offer));
        }

        [Test]
        public void Decline_ClosesOffer_ButCannotCancelPaidTanker()
        {
            FuelRescue rescue = Rescue();
            rescue.TryOffer(true, Missing);
            rescue.Decline();
            Assert.That(rescue.IsActive, Is.False);

            rescue.TryOffer(true, Missing);
            rescue.TryAccept(Wallet(500), Full);
            rescue.Decline();
            Assert.That(rescue.Phase, Is.EqualTo(FuelRescuePhase.Approaching));
        }

        [TestCase(TankerOption.FullTank, 0.02f, 250f)]
        [TestCase(TankerOption.EmergencyPack, 0.02f, 150f)]
        [TestCase(TankerOption.FullTank, 0.7f, 250f)]
        [TestCase(TankerOption.EmergencyPack, 0.7f, 150f)]
        [TestCase(TankerOption.FullTank, 60f, 250f)]
        [TestCase(TankerOption.EmergencyPack, 60f, 150f)]
        public void Refuel_GivesTheBoughtFuel_AtAnyStepSize(TankerOption option, float step, float expected)
        {
            FuelRescue rescue = Rescue();
            rescue.TryOffer(true, Missing);
            Assert.That(rescue.TryAccept(Wallet(500), option), Is.True);
            Assert.That(rescue.FuelOf(option), Is.EqualTo(expected));

            Assert.That(Run(rescue, FuelRescuePhase.None, step), Is.EqualTo(expected).Within(0.05f));
        }

        [TestCase(100f, false)]
        [TestCase(150f, false)]
        [TestCase(150.5f, true)]
        [TestCase(250f, true)]
        public void Pack_IsOffered_OnlyWhenMoreFuelIsMissing(float missing, bool offered)
        {
            FuelRescue rescue = Rescue();
            rescue.TryOffer(true, missing);
            CreditWallet wallet = Wallet(1000);

            Assert.That(rescue.IsOffered(Pack), Is.EqualTo(offered));
            Assert.That(rescue.IsOffered(Full), Is.True);
            Assert.That(rescue.TryAccept(wallet, Pack), Is.EqualTo(offered), "Sunulmayan paket alınamaz.");
            Assert.That(wallet.Balance, Is.EqualTo(offered ? 700 : 1000));
        }

        [TestCase(100f, 200)]
        [TestCase(250f, 500)]
        [TestCase(400f, 800)]
        [TestCase(99.6f, 200)]
        [TestCase(0f, 0)]
        public void FullTank_CostsTwoCreditsPerMissingUnit(float missing, int price)
        {
            FuelRescue rescue = Rescue();
            rescue.TryOffer(true, missing);
            Assert.That(rescue.PriceOf(Full), Is.EqualTo(price));
            Assert.That(rescue.FillPrice(missing), Is.EqualTo(price));
            Assert.That(rescue.PriceOf(Pack), Is.EqualTo(300));
        }

        [TestCase(299, false, false)]
        [TestCase(300, true, false)]
        [TestCase(499, true, false)]
        [TestCase(500, true, true)]
        public void EachOption_NeedsItsOwnPrice(int credits, bool packBought, bool fullBought)
        {
            foreach (TankerOption option in new[] { Pack, Full })
            {
                FuelRescue rescue = Rescue();
                rescue.TryOffer(true, Missing);
                CreditWallet wallet = Wallet(credits);
                bool bought = option == Pack ? packBought : fullBought;
                Assert.That(rescue.TryAccept(wallet, option), Is.EqualTo(bought));
                Assert.That(wallet.Balance, Is.EqualTo(bought ? credits - rescue.PriceOf(option) : credits));
                Assert.That(rescue.Phase, Is.EqualTo(bought ? FuelRescuePhase.Approaching : FuelRescuePhase.Offer));
            }
        }

        [Test]
        public void EveryOffer_IsPricedForItsOwnTank()
        {
            FuelRescue rescue = Rescue();
            rescue.TryOffer(true, 250f);
            rescue.TryOffer(true, 100f); // teklif açıkken ücret değişmez
            Assert.That(rescue.PriceOf(Full), Is.EqualTo(500));
            rescue.TryAccept(Wallet(1000), Pack);
            Run(rescue, FuelRescuePhase.None);

            rescue.TryOffer(true, 100f); // yolda yakıt vagonu koptu
            Assert.That(rescue.PriceOf(Full), Is.EqualTo(200));
            Assert.That(rescue.IsOffered(Pack), Is.False);
            rescue.TryAccept(Wallet(200), Full);
            Assert.That(Run(rescue, FuelRescuePhase.None), Is.EqualTo(100f).Within(0.05f));
        }

        [Test]
        public void Tanker_ComesFromBehind_StopsBeside_ThenLeavesAhead()
        {
            FuelRescue rescue = Rescue();
            rescue.TryOffer(true, Missing);
            rescue.TryAccept(Wallet(500), Full);

            float last = rescue.TankerOffset;
            while (rescue.Phase == FuelRescuePhase.Approaching)
            {
                rescue.Step(Step);
                Assert.That(rescue.TankerOffset, Is.GreaterThanOrEqualTo(last));
                last = rescue.TankerOffset;
            }

            Assert.That(rescue.TankerOffset, Is.Zero);
            Assert.That(rescue.HoldsShip, Is.True);
            Run(rescue, FuelRescuePhase.Leaving);
            Assert.That(rescue.HoldsShip, Is.False, "Depo dolunca sefer hemen sürer.");
            rescue.Step(FuelRescue.LeaveSeconds * 0.5f);
            Assert.That(rescue.TankerOffset, Is.GreaterThan(0f));
            Run(rescue, FuelRescuePhase.None);

            Assert.That(rescue.TryOffer(true, Missing), Is.True, "Yakıt yeniden biterse tanker yeniden çağrılabilir.");
        }

        /// <summary>Boru uzanırken ve toplanırken depoya yakıt girmez; toplam yakıt ve dolum süresi değişmez.</summary>
        [TestCase(TankerOption.FullTank, 500, 250f)]
        [TestCase(TankerOption.EmergencyPack, 300, 150f)]
        [TestCase(TankerOption.BrokeHelp, 10, 60f)]
        public void Fuel_FlowsOnlyWhileTheHoseIsConnected(TankerOption option, int credits, float expected)
        {
            var rescue = new FuelRescue(TankerPricing.Default, TankerTuning.Default, brokeFuel: 60f, hoseSeconds: 0.8f);
            rescue.TryOffer(true, Missing);
            Assert.That(rescue.TryAccept(Wallet(credits), option), Is.True);
            float total = 0f;
            float flowing = 0f;
            float held = 0f;
            bool wasOut = false;
            while (rescue.HoldsShip)
            {
                bool before = rescue.IsHoseConnected;
                float fuel = rescue.Step(0.01f);
                held += 0.01f;
                total += fuel;
                if (fuel > 0f)
                {
                    flowing += 0.01f;
                    Assert.That(before || rescue.IsHoseConnected, Is.True, "Boru bağlı değilken yakıt aktı.");
                }

                Assert.That(rescue.HoseExtension, Is.InRange(0f, 1f));
                Assert.That(rescue.Phase == FuelRescuePhase.Refueling || rescue.HoseExtension == 0f, Is.True, "Tanker yürürken boru toplu olmalı.");
                wasOut |= rescue.HoseExtension > 0.4f && rescue.HoseExtension < 0.6f;
            }

            Assert.That(wasOut, Is.True, "Boru birden belirmemeli, uzamalı.");
            Assert.That(total, Is.EqualTo(expected).Within(0.05f));
            Assert.That(flowing, Is.EqualTo(2f).Within(0.05f));
            Assert.That(held, Is.EqualTo(4f + 0.8f + 2f + 0.8f).Within(0.05f));
        }

        [TestCase(0.7f)]
        [TestCase(60f)]
        public void HoseNeverLosesFuel_AtBigSteps(float step)
        {
            var rescue = new FuelRescue(TankerPricing.Default, TankerTuning.Default, hoseSeconds: 0.8f);
            for (int visit = 0; visit < 2; visit++)
            {
                rescue.TryOffer(true, 100f);
                Assert.That(rescue.TryAccept(Wallet(200), Full), Is.True);
                Assert.That(Run(rescue, FuelRescuePhase.None, step), Is.EqualTo(100f).Within(0.05f));
            }

            Assert.Throws<ArgumentOutOfRangeException>(
                () => new FuelRescue(TankerPricing.Default, TankerTuning.Default, hoseSeconds: -1f));
        }

        private static FuelRescue Priced(int pack, float fuel, float unit) => new FuelRescue(
            new TankerPricing { PackPrice = pack, PackFuel = fuel, FillPricePerUnit = unit }, TankerTuning.Default);

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Priced(-1, 150f, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Priced(300, 0f, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Priced(300, 150f, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => Rescue().TryOffer(true, -1f));
            Assert.Throws<ArgumentNullException>(() => Rescue().TryAccept(null, Full));
            Assert.Throws<ArgumentOutOfRangeException>(() => Rescue().Step(-1f));
        }

        [Test]
        public void FullRescue_DoesNotAllocate()
        {
            FuelRescue rescue = Priced(1, 150f, 0.01f);
            CreditWallet wallet = Wallet(100000);
            TestDelegate run = () =>
            {
                rescue.TryOffer(true, Missing);
                rescue.TryAccept(wallet, rescue.IsOffered(Pack) ? Pack : Full);
                while (rescue.IsActive)
                {
                    rescue.Step(Step);
                    _ = rescue.TankerOffset;
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
