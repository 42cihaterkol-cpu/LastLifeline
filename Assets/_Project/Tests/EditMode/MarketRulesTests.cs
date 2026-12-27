using NUnit.Framework;
using Game.Collections;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Pazar kararları: yük taşıyan vagonlar, teklifin alınabilmesi ve yükün getirisi.
    /// </summary>
    public class MarketRulesTests
    {
        private static ShipChain BuildTrain(params ModuleKind[] kinds)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < kinds.Length; i++)
            {
                chain.AddModuleLast(new ModuleSpec(i + 1, kinds[i], 12f, 10, 100f));
            }

            return chain;
        }

        private static CargoOffer Offer(ModuleKind kind, int volume = 4, int id = 1)
            => new CargoOffer(id, "Yük", 100f, 2f, volume, kind, destinationNodeId: 3);

        [TestCase(ModuleKind.BioCargo, true)]
        [TestCase(ModuleKind.Passenger, true)]
        [TestCase(ModuleKind.Freight, true)]
        [TestCase(ModuleKind.Turret, false)]
        [TestCase(ModuleKind.FuelCryo, false)]
        [TestCase(ModuleKind.Thruster, false)]
        [TestCase(ModuleKind.Hull, false)]
        public void OnlyCargoWagons_CarryCargo(ModuleKind kind, bool expected)
        {
            Assert.That(MarketRules.CarriesCargo(kind), Is.EqualTo(expected));
        }

        [Test]
        public void FindWagon_SkipsTheCockpit()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight, ModuleKind.Turret);
            DLNode<ShipModuleState> tail = chain.Attached.Tail;
            Assert.That(MarketRules.FindWagon(chain, tail.Value.ModuleId), Is.SameAs(tail));
            Assert.That(MarketRules.FindWagon(chain, chain.Hull.Value.ModuleId), Is.Null);
            Assert.That(MarketRules.FindWagon(chain, MarketRules.AllWagons), Is.Null);
            Assert.That(MarketRules.FindWagon(chain, 999), Is.Null);
            Assert.That(MarketRules.FindWagon(null, 1), Is.Null);
        }

        [Test]
        public void Fit_LooksAtTheWholeTrain_OrOnlyTheSelectedWagon()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight, ModuleKind.Freight);
            DLNode<ShipModuleState> first = chain.Attached.Head.Next;
            first.Value.CurrentLoad = 10;
            first.Value.CargoDestinationId = 3;
            CargoOffer offer = Offer(ModuleKind.Freight);

            Assert.That(MarketRules.CheckFit(chain, null, in offer, null), Is.EqualTo(CargoFit.Ok));
            Assert.That(MarketRules.CheckFit(chain, first, in offer, null), Is.EqualTo(CargoFit.NoRoom));
            Assert.That(MarketRules.CheckFit(chain, first.Next, in offer, null), Is.EqualTo(CargoFit.Ok));
            Assert.That(MarketRules.CheckFit(null, null, in offer, null), Is.EqualTo(CargoFit.NoWagon));
        }

        [Test]
        public void Passengers_WaitForTheirTurn_EvenWithoutAWagon()
        {
            var platform = new DockQueue();
            platform.Enqueue(new PassengerTicket(1, PassengerRole.Engineer, 60f));
            platform.Enqueue(new PassengerTicket(2, PassengerRole.Engineer, 60f));
            ShipChain chain = BuildTrain(ModuleKind.Passenger);
            CargoOffer first = Offer(ModuleKind.Passenger, id: 1);
            CargoOffer second = Offer(ModuleKind.Passenger, id: 2);

            Assert.That(MarketRules.CheckFit(chain, null, in first, platform), Is.EqualTo(CargoFit.Ok));
            Assert.That(MarketRules.CheckFit(chain, null, in second, platform), Is.EqualTo(CargoFit.Waiting));
            Assert.That(MarketRules.CheckFit(chain, chain.Attached.Tail, in second, platform), Is.EqualTo(CargoFit.Waiting));
            Assert.That(MarketRules.CheckFit(null, null, in second, platform), Is.EqualTo(CargoFit.Waiting));
        }

        [Test]
        public void RewardRate_SplitsTheWagonsPay()
        {
            ShipChain chain = BuildTrain(ModuleKind.Freight);
            ref ShipModuleState wagon = ref chain.Attached.Tail.Value;
            var reputation = new ReputationModel();
            Assert.That(MarketRules.GetRewardRate(in wagon, reputation, out _), Is.EqualTo(0f));

            wagon.CurrentLoad = 10;
            wagon.CargoValue = 200f;
            wagon.Integrity = 60f;
            float rate = MarketRules.GetRewardRate(in wagon, reputation, out float full);
            TripEconomy.EstimateWagon(in wagon, out float current, out _);
            Assert.That(full, Is.EqualTo(200f));
            Assert.That(rate * full, Is.EqualTo(reputation.CalculateReward(current)).Within(0.01f));
        }
    }
}
