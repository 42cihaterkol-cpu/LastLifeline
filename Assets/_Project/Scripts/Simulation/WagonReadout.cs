using System;

namespace Game.Simulation
{
    /// <summary>Vagon çubuğunda vagonun altında yazan bilginin türü.</summary>
    public enum WagonInfo
    {
        None = 0,
        Fuel = 1,
        Ammo = 2,
        Seconds = 3,
        Load = 4,
        Spoiled = 5,
        Lost = 6,
        Repair = 7,

        /// <summary>Enkazdan geldi; içeriği istasyonda açılacak.</summary>
        Sealed = 8,
    }

    /// <summary>
    /// Bir vagonun çubukta göstereceği en önemli bilgi: türü, sayısı ve varsa doluluk oranı. Katman:
    /// <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct WagonReadout
    {
        private const float NoGauge = -1f;

        public readonly WagonInfo Info;
        public readonly int Amount;

        /// <summary>Doluluk (0..1); <see cref="HasGauge"/> değilse anlamsızdır.</summary>
        public readonly float Ratio;

        private WagonReadout(WagonInfo info, int amount, float ratio)
        {
            Info = info;
            Amount = amount;
            Ratio = ratio;
        }

        /// <summary>Doluluk çizgisi çizilecek mi.</summary>
        public bool HasGauge => Ratio >= 0f;

        /// <summary>
        /// Vagonun bilgisini seçer. Yakıt tek depodur; vagonlar baştan sona okunurken <paramref name="fuelLeft"/> önce kokpite,
        /// sonra öndeki tanklara paylaştırılır, yani arkadaki tank önce boşalır.
        /// </summary>
        /// <param name="state">Bağlı vagon.</param>
        /// <param name="repairing">Vagon şu an tamir ediliyorsa <c>true</c>; bilgi yerine tamir yazar, doluluk kalır.</param>
        /// <param name="fuelLeft">Öndeki vagonlardan artan yakıt; bu vagonun payı düşülür.</param>
        public static WagonReadout Read(in ShipModuleState state, bool repairing, ref float fuelLeft)
        {
            WagonReadout readout = Read(in state, ref fuelLeft);
            return repairing ? new WagonReadout(WagonInfo.Repair, readout.Amount, readout.Ratio) : readout;
        }

        private static WagonReadout Read(in ShipModuleState state, ref float fuelLeft)
        {
            bool faulty = state.HealthStage == ModuleHealthStage.Malfunctioning;
            if (state.Kind == ModuleKind.Hull || (state.Kind == ModuleKind.FuelCryo && state.IsOperational))
            {
                float capacity = state.FuelCapacity;
                float share = fuelLeft < capacity ? fuelLeft : capacity;
                fuelLeft -= share;
                return new WagonReadout(WagonInfo.Fuel, (int)Math.Round((double)share), capacity > 0f ? share / capacity : 0f);
            }

            if (state.Kind == ModuleKind.Turret && state.IsOperational)
            {
                return new WagonReadout(WagonInfo.Ammo, state.AmmoLeft, state.AmmoLeft / (float)ShipModuleState.TurretAmmoCapacity);
            }

            if (state.HasDecayTimer && state.HasPayload)
            {
                float ratio = state.BaseDecaySeconds > 0f ? Clamp01(state.RemainingDecaySeconds / state.BaseDecaySeconds) : 0f;
                return state.IsSpoiled
                    ? new WagonReadout(WagonInfo.Spoiled, 0, ratio)
                    : new WagonReadout(WagonInfo.Seconds, (int)Math.Ceiling(state.RemainingDecaySeconds), ratio);
            }

            if (state.Kind == ModuleKind.Passenger && state.HasPayload && faulty)
            {
                return state.IsCriticalLost
                    ? new WagonReadout(WagonInfo.Lost, 0, NoGauge)
                    : new WagonReadout(WagonInfo.Seconds, (int)Math.Ceiling(state.RemainingCriticalSeconds), NoGauge);
            }

            if (faulty)
            {
                return new WagonReadout(WagonInfo.Repair, 0, NoGauge);
            }

            if (state.IsUninspectedDerelict)
            {
                return new WagonReadout(WagonInfo.Sealed, 0, NoGauge);
            }

            return state.CargoCapacity > 0 && state.Kind != ModuleKind.Turret
                ? new WagonReadout(WagonInfo.Load, state.CurrentLoad, NoGauge)
                : new WagonReadout(WagonInfo.None, 0, NoGauge);
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
