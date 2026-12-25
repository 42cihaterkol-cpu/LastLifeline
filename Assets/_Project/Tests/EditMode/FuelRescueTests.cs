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

        private static CreditWallet Wallet(int credits) => new CreditWallet(credits);

        private static float Run(FuelRescue rescue, float maxFuel, FuelRescuePhase until, float step = Step)
        {
            float fuel = 0f;
            for (int i = 0; i < 10000 && rescue.Phase != until; i++)
            {
                fuel += rescue.Step(step, maxFuel);
            }

            Assert.That(rescue.Phase, Is.EqualTo(until));
            return fuel;
        }

        [Test]
        public void Offer_OpensOnlyWhenStranded_AndOnlyOnce()
        {
            var rescue = new FuelRescue(500, 1f);

            Assert.That(rescue.TryOffer(false), Is.False);
            Assert.That(rescue.TryOffer(true), Is.True);
            Assert.That(rescue.TryOffer(true), Is.False);
            Assert.That(rescue.HoldsShip, Is.True);
            Assert.That(rescue.Step(10f, 100f), Is.Zero, "Cevap verilmeden tanker yola çıkmaz.");
            Assert.That(rescue.Phase, Is.EqualTo(FuelRescuePhase.Offer));
        }

        [Test]
        public void Accept_TakesPriceOnce_AndSendsTanker()
        {
            var rescue = new FuelRescue(500, 1f);
            CreditWallet wallet = Wallet(1200);

            Assert.That(rescue.TryAccept(wallet), Is.False, "Teklif yokken ücret alınmaz.");
            rescue.TryOffer(true);
            Assert.That(rescue.TryAccept(wallet), Is.True);
            Assert.That(rescue.TryAccept(wallet), Is.False);

            Assert.That(wallet.Balance, Is.EqualTo(700));
            Assert.That(rescue.Phase, Is.EqualTo(FuelRescuePhase.Approaching));
            Assert.That(rescue.TankerOffset, Is.EqualTo(-FuelRescue.StartDistance));
        }

        [TestCase(499, false)]
        [TestCase(500, true)]
        public void Accept_NeedsFullPrice(int credits, bool accepted)
        {
            var rescue = new FuelRescue(500, 1f);
            CreditWallet wallet = Wallet(credits);
            rescue.TryOffer(true);

            Assert.That(rescue.TryAccept(wallet), Is.EqualTo(accepted));
            Assert.That(wallet.Balance, Is.EqualTo(accepted ? 0 : credits));
            Assert.That(rescue.Phase, Is.EqualTo(accepted ? FuelRescuePhase.Approaching : FuelRescuePhase.Offer));
        }

        [Test]
        public void Decline_ClosesOffer_ButCannotCancelPaidTanker()
        {
            var rescue = new FuelRescue(500, 1f);
            rescue.TryOffer(true);
            rescue.Decline();
            Assert.That(rescue.IsActive, Is.False);

            rescue.TryOffer(true);
            rescue.TryAccept(Wallet(500));
            rescue.Decline();
            Assert.That(rescue.Phase, Is.EqualTo(FuelRescuePhase.Approaching));
        }

        [TestCase(1f, 0.02f, 200f)]
        [TestCase(0.5f, 0.02f, 100f)]
        [TestCase(1f, 0.7f, 200f)]
        [TestCase(1f, 60f, 200f)]
        public void Refuel_FillsConfiguredShare_AtAnyStepSize(float ratio, float step, float expected)
        {
            var rescue = new FuelRescue(500, ratio);
            rescue.TryOffer(true);
            rescue.TryAccept(Wallet(500));

            Assert.That(Run(rescue, 200f, FuelRescuePhase.None, step), Is.EqualTo(expected).Within(0.05f));
        }

        [Test]
        public void Tanker_ComesFromBehind_StopsBeside_ThenLeavesAhead()
        {
            var rescue = new FuelRescue(500, 1f);
            rescue.TryOffer(true);
            rescue.TryAccept(Wallet(500));

            float last = rescue.TankerOffset;
            while (rescue.Phase == FuelRescuePhase.Approaching)
            {
                rescue.Step(Step, 100f);
                Assert.That(rescue.TankerOffset, Is.GreaterThanOrEqualTo(last));
                last = rescue.TankerOffset;
            }

            Assert.That(rescue.TankerOffset, Is.Zero);
            Assert.That(rescue.HoldsShip, Is.True);
            Run(rescue, 100f, FuelRescuePhase.Leaving);
            Assert.That(rescue.HoldsShip, Is.False, "Depo dolunca sefer hemen sürer.");
            rescue.Step(FuelRescue.LeaveSeconds * 0.5f, 100f);
            Assert.That(rescue.TankerOffset, Is.GreaterThan(0f));
            Run(rescue, 100f, FuelRescuePhase.None);

            Assert.That(rescue.TryOffer(true), Is.True, "Yakıt yeniden biterse tanker yeniden çağrılabilir.");
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FuelRescue(-1, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FuelRescue(500, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FuelRescue(500, 1.1f));
            Assert.Throws<ArgumentNullException>(() => new FuelRescue(500, 1f).TryAccept(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FuelRescue(500, 1f).Step(-1f, 100f));
        }

        [Test]
        public void FullRescue_DoesNotAllocate()
        {
            var rescue = new FuelRescue(1, 1f);
            CreditWallet wallet = Wallet(100000);
            TestDelegate run = () =>
            {
                rescue.TryOffer(true);
                rescue.TryAccept(wallet);
                while (rescue.IsActive)
                {
                    rescue.Step(Step, 100f);
                    _ = rescue.TankerOffset;
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
