using System;
using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Kokpit canı bitince gelen acil yardım gemisinin testleri.</summary>
    public class HullRescueTests
    {
        private const float Step = 0.02f;
        private const int StationRepair = 40;

        private static ShipChain BrokenTrain()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f));
            chain.ApplyDamage(chain.Hull, 100000f);
            return chain;
        }

        private static HullRescue Rescue()
        {
            var rescue = new HullRescue(HullRescueTuning.Default);
            rescue.SetRepairPrice(StationRepair);
            return rescue;
        }

        [Test]
        public void HullLost_OnlyInFlight_AndOnlyAtZero()
        {
            Assert.That(GameOverRules.IsHullLost(isDocked: false, hullIntegrity: 0f), Is.True);
            Assert.That(GameOverRules.IsHullLost(isDocked: false, hullIntegrity: 0.5f), Is.False);
            Assert.That(GameOverRules.IsHullLost(isDocked: true, hullIntegrity: 0f), Is.False);
        }

        [Test]
        public void Offer_OpensOnceWhenTheHullIsGone()
        {
            HullRescue rescue = Rescue();
            ShipChain chain = BrokenTrain();
            Assert.That(rescue.TryOffer(new ShipChain(ModuleSpec.CreateHull()), false), Is.False, "Sağlam kokpit için gemi gelmez.");
            Assert.That(rescue.TryOffer(chain, isDocked: true), Is.False, "İstasyonda gemi gelmez.");
            Assert.That(rescue.TryOffer(null, false), Is.False);
            Assert.That(rescue.TryOffer(chain, false), Is.True);
            Assert.That(rescue.HoldsShip, Is.True);
            Assert.That(rescue.TryOffer(chain, false), Is.False);
        }

        [TestCase(40, 80)]
        [TestCase(50, 100)]
        [TestCase(0, 0)]
        public void Price_IsTwiceTheStationRepair(int station, int expected)
        {
            var rescue = new HullRescue(HullRescueTuning.Default);
            rescue.SetRepairPrice(station);
            Assert.That(rescue.Price, Is.EqualTo(expected));
        }

        [Test]
        public void StationRepairPrice_FollowsTheReputation_LikeTheRepairButton()
        {
            foreach (float reputation in new[] { 10f, 50f, 80f, 100f })
            {
                var rep = new ReputationModel(reputation);
                ShipChain chain = BrokenTrain();
                StationServices.RepairAllMalfunctioning(true, new CreditWallet(1000), chain, rep, out _, out int spent);
                Assert.That(StationServices.RepairPrice(rep), Is.EqualTo(spent), "İtibar " + reputation);
            }
        }

        [Test]
        public void Accept_NeedsTheWholePrice()
        {
            HullRescue rescue = Rescue();
            ShipChain chain = BrokenTrain();
            var poor = new CreditWallet(79);
            Assert.That(rescue.TryAccept(new CreditWallet(1000)), Is.False, "Soru açılmadan ödenmez.");

            rescue.TryOffer(chain, false);
            Assert.That(rescue.TryAccept(poor), Is.False);
            Assert.That(poor.Balance, Is.EqualTo(79));
            Assert.That(rescue.Phase, Is.EqualTo(RescuePhase.Offer));

            var enough = new CreditWallet(80);
            Assert.That(rescue.TryAccept(enough), Is.True);
            Assert.That(enough.Balance, Is.EqualTo(0));
            Assert.That(rescue.Phase, Is.EqualTo(RescuePhase.Approaching));
        }

        [Test]
        public void Decline_ClosesTheOffer_WithoutRepairing()
        {
            HullRescue rescue = Rescue();
            ShipChain chain = BrokenTrain();
            rescue.TryOffer(chain, false);
            rescue.Decline();
            Assert.That(rescue.IsActive, Is.False);
            Assert.That(rescue.Step(100f, chain), Is.False);
            Assert.That(chain.Hull.Value.Integrity, Is.EqualTo(0f));
        }

        [Test]
        public void Visit_RepairsTheHullFully_ThenLetsTheTrainGo()
        {
            HullRescue rescue = Rescue();
            ShipChain chain = BrokenTrain();
            chain.ApplyDamage(chain.Attached.Tail, 80f);
            rescue.TryOffer(chain, false);
            rescue.TryAccept(new CreditWallet(1000));
            Assert.That(rescue.Offset, Is.EqualTo(-HullRescueTuning.Default.StartDistance));

            int repairs = 0;
            float time = 0f;
            float repairedAt = 0f;
            while (rescue.IsActive && time < 60f)
            {
                bool held = rescue.HoldsShip;
                time += Step;
                if (rescue.Step(Step, chain))
                {
                    repairs++;
                    repairedAt = time;
                    Assert.That(held, Is.True);
                    Assert.That(rescue.HoldsShip, Is.False, "Tamir bitince sefer sürer.");
                }
                else if (rescue.HoldsShip)
                {
                    Assert.That(chain.Hull.Value.Integrity, Is.EqualTo(0f), "Tamir bitmeden can gelmez.");
                }
            }

            Assert.That(repairs, Is.EqualTo(1));
            Assert.That(repairedAt, Is.EqualTo(8f).Within(0.05f), "4 sn geliş + 4 sn tamir");
            Assert.That(time, Is.EqualTo(11f).Within(0.08f), "+ 3 sn gidiş");
            Assert.That(chain.Hull.Value.Integrity, Is.EqualTo(chain.Hull.Value.MaxIntegrity));
            Assert.That(chain.Attached.Tail.Value.Integrity, Is.EqualTo(20f).Within(0.01f), "Yalnızca kokpit onarılır.");
        }

        [Test]
        public void Ship_SlowsDownWhileComing_AndSpeedsUpWhileLeaving()
        {
            var visit = new RescueVisit(4f, 2f, 3f, startDistance: 40f, exitDistance: 60f);
            visit.TryOffer(true);
            visit.TryAccept(new CreditWallet(0), 0);
            visit.Step(2f);
            Assert.That(visit.Offset, Is.EqualTo(-10f).Within(1e-4f), "Yarı sürede yolun dörtte biri kalır.");
            Assert.That(visit.Step(3f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(visit.Offset, Is.EqualTo(0f));
            Assert.That(visit.Step(2.5f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(visit.Offset, Is.EqualTo(15f).Within(1e-4f), "Yarı sürede yolun dörtte biri gidilir.");
        }

        [Test]
        public void OneHugeStep_StillRepairs()
        {
            HullRescue rescue = Rescue();
            ShipChain chain = BrokenTrain();
            rescue.TryOffer(chain, false);
            rescue.TryAccept(new CreditWallet(1000));
            Assert.That(rescue.Step(1000f, chain), Is.True);
            Assert.That(rescue.IsActive, Is.False);
            Assert.That(chain.Hull.Value.Integrity, Is.EqualTo(chain.Hull.Value.MaxIntegrity));
        }

        [Test]
        public void BothRescues_ShareTheSameMovement()
        {
            HullRescueTuning tuning = HullRescueTuning.Default;
            tuning.RepairSeconds = TankerTuning.Default.RefuelSeconds;
            var hull = new HullRescue(in tuning);
            var fuel = new FuelRescue(TankerPricing.Default, TankerTuning.Default);
            ShipChain chain = BrokenTrain();
            hull.TryOffer(chain, false);
            fuel.TryOffer(true, 100f);
            hull.TryAccept(new CreditWallet(0));
            fuel.TryAccept(new CreditWallet(200), TankerOption.FullTank);
            for (int i = 0; i < 500; i++)
            {
                hull.Step(Step, chain);
                fuel.Step(Step);
                Assert.That((int)fuel.Phase, Is.EqualTo((int)hull.Phase));
                Assert.That(fuel.TankerOffset, Is.EqualTo(hull.Offset));
                Assert.That(fuel.Proximity, Is.EqualTo(hull.Proximity));
            }
        }

        [Test]
        public void TimeCompass_BringsTheHullBack()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var recorder = new BlackBoxRecorder();
            var flight = new ShipFlightState(new FlightVector2(0f, 0f), new FlightVector2(0f, 0f), 0f);
            recorder.Record(chain, in flight, 0f);
            chain.ApplyDamage(chain.Hull, 15f);
            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.True);
            Assert.That(chain.Hull.Value.Integrity, Is.EqualTo(chain.Hull.Value.MaxIntegrity));
        }

        [Test]
        public void PhaseNumbers_MatchTheTanker()
        {
            Assert.That((int)FuelRescuePhase.Offer, Is.EqualTo((int)RescuePhase.Offer));
            Assert.That((int)FuelRescuePhase.Approaching, Is.EqualTo((int)RescuePhase.Approaching));
            Assert.That((int)FuelRescuePhase.Refueling, Is.EqualTo((int)RescuePhase.Working));
            Assert.That((int)FuelRescuePhase.Leaving, Is.EqualTo((int)RescuePhase.Leaving));
        }

        [Test]
        public void InvalidValues_Throw()
        {
            HullRescueTuning negative = HullRescueTuning.Default;
            negative.PriceFactor = -1;
            Assert.Throws<ArgumentOutOfRangeException>(() => new HullRescue(in negative));
            HullRescueTuning instant = HullRescueTuning.Default;
            instant.RepairSeconds = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => new HullRescue(in instant));
            Assert.Throws<ArgumentOutOfRangeException>(() => Rescue().SetRepairPrice(-1));
            Assert.Throws<ArgumentNullException>(() => Rescue().Step(Step, null));
            Assert.Throws<ArgumentNullException>(() => Rescue().TryAccept(null));
        }

        [Test]
        public void Screens_NameTheRealCause()
        {
            var fuel = new FuelOfferScreen(null, 250);
            Assert.That(fuel.AcceptText, Is.EqualTo("Evet, çağır (250 kr)"));
            fuel.SetPrice(80);
            Assert.That(fuel.PriceText, Is.EqualTo("80 kr"));
            Assert.That(fuel.AcceptText, Is.EqualTo("Evet, çağır (80 kr)"));

            Assert.That(GameOverScreen.StatusOf(GameOverCause.FuelEmpty), Is.EqualTo("Yakıt tükendi"));
            Assert.That(GameOverScreen.DetailOf(GameOverCause.FuelEmpty), Is.EqualTo("Mekik uzayda yakıtsız kaldı."));
            Assert.That(GameOverScreen.StatusOf(GameOverCause.HullLost), Is.EqualTo("Kokpit parçalandı"));
            Assert.That(GameOverScreen.DetailOf(GameOverCause.HullLost), Is.EqualTo("Mekik uzayda patladı."));
        }

        [Test]
        public void FullRescue_DoesNotAllocate()
        {
            HullRescue rescue = Rescue();
            ShipChain chain = BrokenTrain();
            var wallet = new CreditWallet(100000);
            TestDelegate run = () =>
            {
                chain.ApplyDamage(chain.Hull, 100000f);
                rescue.TryOffer(chain, false);
                rescue.TryAccept(wallet);
                while (rescue.IsActive)
                {
                    rescue.Step(Step, chain);
                    _ = rescue.Offset + rescue.Proximity;
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
