using System;

namespace Game.Simulation
{
    /// <summary>Bir istasyonun sattığı tek yük işi: hangi yük, hangi istasyona. Katman: <c>Game.Simulation</c>.</summary>
    public readonly struct StationContract
    {
        /// <summary>Kargo katalog varlığının adı (ör. <c>Cargo_BioSeeds</c>).</summary>
        public readonly string CargoKey;

        public readonly int DestinationNodeId;

        public StationContract(string cargoKey, int destinationNodeId)
        {
            CargoKey = cargoKey;
            DestinationNodeId = destinationNodeId;
        }
    }

    /// <summary>
    /// İstasyonların yük işi listeleri. İçeriği <c>StationDefinition</c> asset'lerinden <c>Game.Runtime</c> doldurur;
    /// Unity'ye bağımlı değildir. Katman: <c>Game.Simulation</c> (saf C#). Sorgular O(1), 0 GC; alan O(iş sayısı).
    /// </summary>
    public sealed class StationContractBook
    {
        private readonly StationContract[][] _byStation = new StationContract[StationContracts.StationCount][];

        /// <summary>İstasyonun iş listesini sırasıyla kaydeder. O(k).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="contracts"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException">İstasyon veya bir hedef 1..6 dışındaysa.</exception>
        /// <exception cref="ArgumentException">Yük adı boşsa, hedef istasyonun kendisiyse veya istasyon iki kez kaydedilirse.</exception>
        public void SetStation(int stationNodeId, StationContract[] contracts)
        {
            if (contracts == null)
            {
                throw new ArgumentNullException(nameof(contracts));
            }

            if (!IsStation(stationNodeId))
            {
                throw new ArgumentOutOfRangeException(nameof(stationNodeId), stationNodeId, "Bilinmeyen istasyon.");
            }

            if (_byStation[stationNodeId - 1] != null)
            {
                throw new ArgumentException("İstasyon iki kez tanımlandı: " + stationNodeId, nameof(stationNodeId));
            }

            for (int i = 0; i < contracts.Length; i++)
            {
                if (!IsStation(contracts[i].DestinationNodeId))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(contracts), contracts[i].DestinationNodeId, "İşin hedefi bilinmeyen istasyon.");
                }

                if (string.IsNullOrEmpty(contracts[i].CargoKey) || contracts[i].DestinationNodeId == stationNodeId)
                {
                    throw new ArgumentException("İşin yükü boş veya hedefi kendi istasyonu.", nameof(contracts));
                }
            }

            _byStation[stationNodeId - 1] = contracts;
        }

        /// <summary>İstasyonun iş sayısı; tanımsız istasyonda 0. O(1), 0 GC.</summary>
        public int GetCount(int stationNodeId)
            => IsStation(stationNodeId) && _byStation[stationNodeId - 1] != null ? _byStation[stationNodeId - 1].Length : 0;

        /// <summary>İstasyonun <paramref name="index"/> numaralı (0 tabanlı) işi. O(1), 0 GC.</summary>
        public StationContract Get(int stationNodeId, int index) => _byStation[stationNodeId - 1][index];

        private static bool IsStation(int nodeId) => nodeId >= 1 && nodeId <= StationContracts.StationCount;
    }

    /// <summary>
    /// İstasyon kimlikleri, çıkış istasyonu primi ve yolcu rolleri. Katman: <c>Game.Simulation</c> (saf C#).
    /// Tüm sorgular O(1), 0 GC. İş listeleri <see cref="StationContractBook"/> içindedir.
    /// </summary>
    public static class StationContracts
    {
        public const int AlphaDock = 1;
        public const int CeresOutpost = 2;
        public const int HeliosBioLab = 3;
        public const int KeplerRefinery = 4;
        public const int VegaColony = 5;
        public const int TitanRelay = 6;

        public const int StationCount = 6;

        /// <summary>Varsayılan uzmanlık primi (yüzde): Vega yolcusu ve Helios biyo yükü. Oyunda <see cref="EconomyRules"/> geçerlidir.</summary>
        public const int SpecialtyBonusPercent = 25;

        private const string Medics = "Cargo_PassengerMedics";
        private const string Engineers = "Cargo_PassengerEngineers";
        private const string Scientists = "Cargo_PassengerScientists";
        private const string Biologists = "Cargo_PassengerBiologists";
        private const string Miners = "Cargo_PassengerMiners";

        /// <summary>Yolcu yükünün perondaki rolü; bekleme süresini belirler. O(1), 0 GC.</summary>
        public static PassengerRole GetPassengerRole(string cargoKey) => cargoKey switch
        {
            Medics => PassengerRole.Medic,
            Engineers => PassengerRole.Engineer,
            Miners => PassengerRole.Engineer,
            Scientists => PassengerRole.Scientist,
            Biologists => PassengerRole.Scientist,
            _ => PassengerRole.Colonist,
        };

        /// <summary>Bu istasyondan alınan bu tür yük primli mi. O(1), 0 GC.</summary>
        public static bool HasSpecialtyBonus(int originNodeId, ModuleKind kind)
        {
            return (originNodeId == VegaColony && kind == ModuleKind.Passenger)
                || (originNodeId == HeliosBioLab && kind == ModuleKind.BioCargo);
        }

        /// <summary>Teslim ücreti: taban değerin <see cref="EconomyRules.DeliveryPayPercent"/> kadarı, primliyse prim eklenir. O(1), 0 GC.</summary>
        public static float GetReward(int originNodeId, ModuleKind kind, float baseValue, EconomyRules economy = null)
            => GetReward(originNodeId, kind, baseValue, economy ?? EconomyRules.Default, (economy ?? EconomyRules.Default).DeliveryPayPercent);

        /// <summary>Teslim ücreti: taban değerin <paramref name="payPercent"/> kadarı, primliyse prim eklenir. O(1), 0 GC.</summary>
        public static float GetReward(int originNodeId, ModuleKind kind, float baseValue, EconomyRules economy, int payPercent)
        {
            float pay = baseValue * payPercent / 100f;
            return HasSpecialtyBonus(originNodeId, kind) ? pay * economy.SpecialtyFactor : pay;
        }
    }
}
