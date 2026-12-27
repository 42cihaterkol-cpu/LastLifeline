using System;
using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Bir sektör istasyonunun statik tanım varlığı (<c>ScriptableObject</c>).
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode'da <c>ScriptableObject</c> üzerine yazılan değerler kalıcı olduğu için çalışma zamanı
    /// durumları burada tutulmaz; <see cref="ToStarNode"/> ile saf C# <see cref="StarNode"/> değer tipine aktarılır.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "StationDefinition", menuName = "Last Lifeline/Station Definition")]
    public sealed class StationDefinition : ScriptableObject
    {
        /// <summary>İstasyonun sattığı tek yük işi.</summary>
        [Serializable]
        private struct ContractEntry
        {
            public CargoDefinition cargo;

            [Tooltip("Tam ücretin ödendiği istasyon.")]
            public StationDefinition destination;
        }

        [Tooltip("Haritadaki istasyon numarası (1-6).")]
        [SerializeField, Range(1, StationContracts.StationCount)] private int nodeId = 1;
        [SerializeField] private string stationName = "Alpha Dock";
        [SerializeField] private Vector2 mapPosition;
        [SerializeField] private bool hasDerelictSignal;
        [Tooltip("Oyuna kilitli başlar; hattı satın alınıp ilk kez varılınca açılır.")]
        [SerializeField] private bool startsLocked;
        [Tooltip("Bu istasyonda yakıt biriminin fiyatı (kr).")]
        [SerializeField, Min(1)] private int fuelPricePerUnit = StationPriceList.BaseFuelPricePerUnit;
        [Tooltip("Bu istasyonda arızalı vagon başına onarım fiyatı (kr).")]
        [SerializeField, Min(0)] private int repairPricePerModule = StationPriceList.BaseRepairPricePerModule;
        [Tooltip("Pazarda satılan işler. Yolcular peronda bu sırayla bekler. Biyo yükü en fazla iki durak uzağa gönder.")]
        [SerializeField] private ContractEntry[] contracts = Array.Empty<ContractEntry>();

        public int NodeId => nodeId;
        public string StationName => stationName;
        public Vector2 MapPosition => mapPosition;
        public bool HasDerelictSignal => hasDerelictSignal;
        public bool StartsLocked => startsLocked;
        public int FuelPricePerUnit => fuelPricePerUnit;
        public int RepairPricePerModule => repairPricePerModule;

        /// <summary>
        /// İş listesini saf C# <see cref="StationContract"/> dizisine çevirir; yükü veya hedefi boş satırları atlar. O(k).
        /// </summary>
        public StationContract[] ToContracts()
        {
            int valid = 0;
            for (int i = 0; i < contracts.Length; i++)
            {
                if (contracts[i].cargo != null && contracts[i].destination != null)
                {
                    valid++;
                }
            }

            if (valid < contracts.Length)
            {
                Debug.LogWarning("[StationDefinition] Yükü veya hedefi boş iş atlandı: " + name, this);
            }

            var result = new StationContract[valid];
            int count = 0;
            for (int i = 0; i < contracts.Length; i++)
            {
                if (contracts[i].cargo != null && contracts[i].destination != null)
                {
                    result[count++] = new StationContract(contracts[i].cargo.name, contracts[i].destination.nodeId);
                }
            }

            return result;
        }

        /// <summary>Verilen istasyon asset'lerinden iş defterini kurar; boş yuvaları atlar. O(istasyon × iş).</summary>
        public static StationContractBook BuildBook(StationDefinition[] stations)
        {
            var book = new StationContractBook();
            for (int i = 0; stations != null && i < stations.Length; i++)
            {
                if (stations[i] != null)
                {
                    book.SetStation(stations[i].nodeId, stations[i].ToContracts());
                }
            }

            return book;
        }

        /// <summary>Statik istasyon verisini saf C# <see cref="StarNode"/> değer tipine dönüştürür. O(1), 0 GC.</summary>
        public StarNode ToStarNode() => new StarNode(
            nodeId,
            string.IsNullOrEmpty(stationName) ? name : stationName,
            mapPosition.x,
            mapPosition.y,
            hasDerelictSignal);

        /// <summary>
        /// Haritanın istasyonlarını numara sırasıyla (1-6) asset'lerden kurar. O(istasyon).
        /// </summary>
        /// <exception cref="InvalidOperationException">Bir istasyonun asset'i bağlı değilse; haritasız oyun başlatılamaz.</exception>
        public static StarNode[] BuildNodes(StationDefinition[] stations)
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; stations != null && i < stations.Length; i++)
            {
                if (stations[i] != null)
                {
                    nodes[stations[i].nodeId - 1] = stations[i].ToStarNode();
                }
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].NodeId == 0)
                {
                    throw new InvalidOperationException("İstasyon asset'i bağlı değil, numara: " + (i + 1));
                }
            }

            return nodes;
        }

        /// <summary>
        /// Kilitli başlayan istasyonları numara sırasıyla (1-6) <see cref="TrackNetwork"/> için listeler; boş yuva açık
        /// sayılır. O(istasyon).
        /// </summary>
        public static bool[] BuildLocks(StationDefinition[] stations)
        {
            var locks = new bool[StationContracts.StationCount];
            for (int i = 0; stations != null && i < stations.Length; i++)
            {
                if (stations[i] != null)
                {
                    locks[stations[i].nodeId - 1] = stations[i].startsLocked;
                }
            }

            return locks;
        }

        /// <summary>
        /// Her istasyonun fiyat listesini kurar (dizin = istasyon numarası, 0 boş). Vagon fiyatları
        /// <paramref name="wagons"/>, yakıt ve onarım fiyatı istasyon asset'inden gelir. O(istasyon × vagon türü).
        /// </summary>
        public static StationPrices[] BuildPrices(StationDefinition[] stations, ModuleDefinition[] wagons)
        {
            var values = new int[StationPrices.KindCount];
            for (int i = 0; wagons != null && i < wagons.Length; i++)
            {
                if (wagons[i] != null)
                {
                    values[(int)wagons[i].Kind] = wagons[i].BasePrice;
                }
            }

            var prices = new StationPrices[StationContracts.StationCount + 1];
            for (int i = 0; stations != null && i < stations.Length; i++)
            {
                if (stations[i] != null)
                {
                    prices[stations[i].nodeId] = new StationPrices(
                        values, stations[i].fuelPricePerUnit, stations[i].repairPricePerModule);
                }
            }

            return prices;
        }
    }
}
