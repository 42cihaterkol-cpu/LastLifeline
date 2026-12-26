using NUnit.Framework;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Vagon çubuğunda hangi vagonun altında ne yazdığı ve yakıtın vagonlara paylaşımı.
    /// </summary>
    public class WagonReadoutTests
    {
        private static ShipModuleState Wagon(ModuleKind kind, int load = 0, float integrity = 100f, float fuelCapacity = 0f) => new ShipModuleState
        {
            Kind = kind,
            CargoCapacity = 20,
            CurrentLoad = load,
            Integrity = integrity,
            MaxIntegrity = 100f,
            FuelCapacity = fuelCapacity,
            BaseDecaySeconds = kind == ModuleKind.BioCargo ? 90f : 0f,
            RemainingDecaySeconds = kind == ModuleKind.BioCargo ? 90f : 0f,
            BaseCriticalSeconds = 15f,
            RemainingCriticalSeconds = 15f,
        };

        private static WagonReadout Read(ShipModuleState state, bool repairing = false)
        {
            float fuel = 0f;
            return WagonReadout.Read(in state, repairing, ref fuel);
        }

        private static void AssertReadout(WagonReadout readout, WagonInfo info, int amount)
        {
            Assert.That(readout.Info, Is.EqualTo(info));
            Assert.That(readout.Amount, Is.EqualTo(amount));
        }

        [TestCase(250f, 100, 150)]
        [TestCase(130f, 100, 30)]
        [TestCase(40f, 40, 0)]
        [TestCase(0f, 0, 0)]
        public void Fuel_FillsTheCockpitFirst_SoTheRearTankEmptiesFirst(float total, int cockpitShare, int tankShare)
        {
            ShipModuleState cockpit = Wagon(ModuleKind.Hull, fuelCapacity: 100f);
            ShipModuleState tank = Wagon(ModuleKind.FuelCryo, fuelCapacity: 150f);
            float left = total;

            WagonReadout first = WagonReadout.Read(in cockpit, false, ref left);
            WagonReadout second = WagonReadout.Read(in tank, false, ref left);

            AssertReadout(first, WagonInfo.Fuel, cockpitShare);
            AssertReadout(second, WagonInfo.Fuel, tankShare);
            Assert.That(first.Ratio, Is.EqualTo(cockpitShare / 100f).Within(0.001f));
            Assert.That(second.Ratio, Is.EqualTo(tankShare / 150f).Within(0.001f));
            Assert.That(left, Is.EqualTo(total - cockpitShare - tankShare).Within(0.001f));
        }

        [Test]
        public void FaultyTank_TakesNoFuel_AndAsksForRepair()
        {
            ShipModuleState tank = Wagon(ModuleKind.FuelCryo, integrity: 30f, fuelCapacity: 150f);
            float left = 80f;
            WagonReadout readout = WagonReadout.Read(in tank, false, ref left);
            Assert.That(readout.Info, Is.EqualTo(WagonInfo.Repair));
            Assert.That(left, Is.EqualTo(80f));
        }

        [Test]
        public void TankWithoutCapacity_ShowsAnEmptyGauge()
        {
            WagonReadout readout = Read(Wagon(ModuleKind.Hull));
            Assert.That(readout.HasGauge, Is.True);
            Assert.That(readout.Ratio, Is.EqualTo(0f));
        }

        [Test]
        public void Turret_ShowsAmmo_UntilItIsFaulty()
        {
            ShipModuleState turret = Wagon(ModuleKind.Turret);
            turret.ShotsFired = 10;
            WagonReadout readout = Read(turret);
            AssertReadout(readout, WagonInfo.Ammo, ShipModuleState.TurretAmmoCapacity - 10);
            Assert.That(readout.Ratio, Is.EqualTo((ShipModuleState.TurretAmmoCapacity - 10f) / ShipModuleState.TurretAmmoCapacity).Within(0.001f));

            turret.Integrity = 30f;
            AssertReadout(Read(turret), WagonInfo.Repair, 0);
        }

        [Test]
        public void LoadedBioWagon_CountsDown_ThenSpoils()
        {
            ShipModuleState bio = Wagon(ModuleKind.BioCargo, load: 5);
            bio.RemainingDecaySeconds = 44.2f;
            WagonReadout readout = Read(bio);
            AssertReadout(readout, WagonInfo.Seconds, 45);
            Assert.That(readout.Ratio, Is.EqualTo(44.2f / 90f).Within(0.001f));

            bio.RemainingDecaySeconds = 0f;
            readout = Read(bio);
            AssertReadout(readout, WagonInfo.Spoiled, 0);
            Assert.That(readout.Ratio, Is.EqualTo(0f));
        }

        [Test]
        public void EmptyBioWagon_ShowsItsLoad()
        {
            WagonReadout readout = Read(Wagon(ModuleKind.BioCargo));
            AssertReadout(readout, WagonInfo.Load, 0);
            Assert.That(readout.HasGauge, Is.False);
        }

        [Test]
        public void PassengersInAFaultyWagon_CountDown_ThenAreLost()
        {
            ShipModuleState passenger = Wagon(ModuleKind.Passenger, load: 4);
            AssertReadout(Read(passenger), WagonInfo.Load, 4);

            passenger.Integrity = 30f;
            passenger.RemainingCriticalSeconds = 9.1f;
            AssertReadout(Read(passenger), WagonInfo.Seconds, 10);

            passenger.IsCriticalLost = true;
            AssertReadout(Read(passenger), WagonInfo.Lost, 0);
        }

        [Test]
        public void Wreck_StaysSealed_UnlessFaulty()
        {
            ShipModuleState wreck = Wagon(ModuleKind.Freight);
            wreck.IsUninspectedDerelict = true;
            AssertReadout(Read(wreck), WagonInfo.Sealed, 0);

            wreck.Integrity = 30f;
            AssertReadout(Read(wreck), WagonInfo.Repair, 0);
        }

        [Test]
        public void WagonWithoutCargoSpace_ShowsNothing()
        {
            ShipModuleState thruster = Wagon(ModuleKind.Thruster);
            thruster.CargoCapacity = 0;
            AssertReadout(Read(thruster), WagonInfo.None, 0);
        }

        [Test]
        public void Repair_ReplacesTheText_ButKeepsTheGauge()
        {
            ShipModuleState bio = Wagon(ModuleKind.BioCargo, load: 5, integrity: 30f);
            bio.RemainingDecaySeconds = 45f;
            WagonReadout readout = Read(bio, repairing: true);
            Assert.That(readout.Info, Is.EqualTo(WagonInfo.Repair));
            Assert.That(readout.Ratio, Is.EqualTo(0.5f).Within(0.001f));
        }
    }
}
