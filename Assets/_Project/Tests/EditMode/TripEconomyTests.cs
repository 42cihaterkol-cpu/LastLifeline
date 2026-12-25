using Game.Collections;
using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class TripEconomyTests
    {
        private static ShipChain ChainWithBio(out DLNode<ShipModuleState> bio)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            bio = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.BioCargo, 12f, 20, 100f, 0f, 90f, 0f, 2.5f));
            chain.LoadPayload(bio, 10);
            bio.Value.CargoValue = 400f;
            return chain;
        }

        [Test]
        public void Estimate_DropsWithDamageAndSpoil()
        {
            ShipChain chain = ChainWithBio(out DLNode<ShipModuleState> bio);
            TripEconomy.Estimate(chain, out float current, out float full);
            Assert.That(current, Is.EqualTo(400f));
            Assert.That(full, Is.EqualTo(400f));

            chain.ApplyDamage(bio, 50f);
            TripEconomy.Estimate(chain, out current, out _);
            Assert.That(current, Is.EqualTo(200f));

            chain.TickCargoDecay(500f);
            TripEconomy.Estimate(chain, out current, out _);
            Assert.That(current, Is.EqualTo(50f));
        }

        [Test]
        public void Deliver_PaysOnceAndUnloads()
        {
            ShipChain chain = ChainWithBio(out DLNode<ShipModuleState> bio);
            var wallet = new CreditWallet(100);
            var reputation = new ReputationModel(100f);

            int pay = TripEconomy.Deliver(chain, wallet, reputation, 1);

            Assert.That(pay, Is.GreaterThan(0));
            Assert.That(wallet.Balance, Is.EqualTo(100 + pay));
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(TripEconomy.Deliver(chain, wallet, reputation, 1), Is.EqualTo(0));
        }

        [Test]
        public void Deliver_KeepsCargoForOtherStations()
        {
            ShipChain chain = ChainWithBio(out DLNode<ShipModuleState> bio);
            bio.Value.CargoDestinationId = 3;
            var wallet = new CreditWallet(0);
            var reputation = new ReputationModel(100f);

            Assert.That(TripEconomy.Deliver(chain, wallet, reputation, 2), Is.EqualTo(0));
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(10));

            int full = (int)System.Math.Round(reputation.CalculateReward(400f));
            Assert.That(TripEconomy.Deliver(chain, wallet, reputation, 3), Is.EqualTo(full));
            Assert.That(bio.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(bio.Value.CargoDestinationId, Is.EqualTo(0));
        }

        [Test]
        public void DropCargo_PaysFortyPercent_AndNothingAtOrigin()
        {
            ShipChain chain = ChainWithBio(out DLNode<ShipModuleState> bio);
            bio.Value.CargoDestinationId = 3;
            bio.Value.CargoOriginId = 1;
            bio.Value.CargoOriginValue = 400f;
            var wallet = new CreditWallet(0);
            var reputation = new ReputationModel(100f);

            Assert.That(TripEconomy.GetDropPay(in bio.Value, 1, reputation), Is.EqualTo(0));
            int expected = (int)System.Math.Round(reputation.CalculateReward(160f));
            Assert.That(TripEconomy.DropCargo(chain, bio, wallet, reputation, 2), Is.EqualTo(expected));
            Assert.That(wallet.Balance, Is.EqualTo(expected));
            Assert.That(bio.Value.HasPayload, Is.False);
            Assert.That(TripEconomy.DropCargo(chain, bio, wallet, reputation, 2), Is.EqualTo(0));
        }

        [Test]
        public void RefillAmmo_ChargesPerRound_AndFillsPartially()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> turret = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Turret, 12f, 20, 100f, 0f, 0f, 0f, 2.5f));
            Assert.That(turret.Value.AmmoLeft, Is.EqualTo(60));
            turret.Value.ShotsFired = 60;

            var reputation = new ReputationModel(100f);
            var poor = new CreditWallet(10);
            StationServices.RefillAmmo(true, poor, chain, reputation, out int rounds, out int spent);
            Assert.That(rounds, Is.GreaterThan(0));
            Assert.That(spent, Is.LessThanOrEqualTo(10));
            Assert.That(turret.Value.AmmoLeft, Is.EqualTo(rounds));

            var rich = new CreditWallet(1000);
            StationServiceStatus status = StationServices.RefillAmmo(true, rich, chain, reputation, out _, out _);
            Assert.That(status, Is.EqualTo(StationServiceStatus.Success));
            Assert.That(turret.Value.AmmoLeft, Is.EqualTo(60));
        }
    }
}
