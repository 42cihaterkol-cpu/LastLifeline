using System;
using System.Collections.Generic;
using Game.Collections;

    /// <summary>Yükün bulunma sıklığı; pazar tablosunda sıralama anahtarıdır (büyük = daha nadir).</summary>
    public enum CargoRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
    }

namespace Game.Simulation
{
    /// <summary>Galaktik Pazar koloni kriz etiketi. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum ColonyCrisisTag
    {
        None = 0,

        /// <summary>"Salgın Uyarısı" — Biyo-Kargo talebi yüksek.</summary>
        OutbreakAlert = 1,

        /// <summary>"İnşaat Seferberliği" — Ağır yük/malzeme talebi yüksek.</summary>
        ConstructionDrive = 2,

        /// <summary>"Yakıt Kıtlığı" — Enerji ve kriyo ikmal talebi yüksek.</summary>
        FuelShortage = 3,

        /// <summary>"Tahliye Emri" — Kolonist/yolcu taşıma talebi yüksek.</summary>
        EvacuationOrder = 4,
    }

    /// <summary>Galaktik Pazar sıralama sütunu. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum MarketSortColumn
    {
        Name = 0,
        Value = 1,
        Mass = 2,
        ValuePerMass = 3,
        CrisisTag = 4,
        Destination = 5,
        Rarity = 6,
    }

    /// <summary>
    /// Galaktik Pazar'daki tek bir kargo teklifini temsil eden salt-okunur değer tipi (<c>struct</c>, 0 GC).
    /// <c>CargoDefinition</c> ScriptableObject varlığından kopyalanır. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public readonly struct CargoOffer
    {
        public readonly int OfferId;
        public readonly string Name;
        public readonly float Value;
        public readonly float Mass;
        public readonly int Volume;
        public readonly ModuleKind RequiredModuleKind;
        public readonly ColonyCrisisTag CrisisTag;

        /// <summary>Tam ücretin ödendiği istasyon; 0 = hedefsiz (her yerde tam ücret).</summary>
        public readonly int DestinationNodeId;

        /// <summary>Teklifin alındığı istasyon; 0 = bilinmiyor.</summary>
        public readonly int OriginNodeId;

        public readonly CargoRarity Rarity;

        /// <summary>Birim kütle başına kredi değeri (açgözlü yükleme önceliği). O(1).</summary>
        public float ValuePerMass => Mass > 0f ? Value / Mass : 0f;

        public CargoOffer(
            int offerId,
            string name,
            float value,
            float mass,
            int volume = 1,
            ModuleKind requiredModuleKind = ModuleKind.Freight,
            ColonyCrisisTag crisisTag = ColonyCrisisTag.None,
            int destinationNodeId = 0,
            int originNodeId = 0,
            CargoRarity rarity = CargoRarity.Common)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            if (value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Kargo değeri negatif olamaz.");
            }

            if (mass <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(mass), mass, "Kargo kütlesi pozitif olmalıdır.");
            }

            if (volume <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(volume), volume, "Kargo hacmi (birim kapasitesi) pozitif olmalıdır.");
            }

            OfferId = offerId;
            Name = name;
            Value = value;
            Mass = mass;
            Volume = volume;
            RequiredModuleKind = requiredModuleKind;
            CrisisTag = crisisTag;
            DestinationNodeId = destinationNodeId;
            OriginNodeId = originNodeId;
            Rarity = rarity;
        }
    }

    /// <summary>
    /// Koloni kriz etiketli çoklu sütunlu Galaktik Pazar tahtası. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Sıralama stratejisi:
    /// <list type="bullet">
    /// <item>Çoklu sütun sıralama (<see cref="SortBy(MarketSortColumn, bool)"/>): Önceden ayrılmış tamponla <see cref="StableMergeSort"/> — O(n log n) zaman, 0 GC, kararlı (stable).</item>
    /// <item>Tekli ekleme (<see cref="TryAddOffer"/>): Aktif sıralama varsa <see cref="InsertionSort"/> — neredeyse sıralı veride O(n) zaman, O(1) alan, 0 GC, kararlı.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class MarketBoard
    {
        private readonly CargoOffer[] _offers;
        private readonly CargoOffer[] _mergeBuffer;
        private readonly OfferComparer _comparer = new OfferComparer();

        private int _count;
        private bool _hasActiveSort;

        /// <summary>Tahtadaki mevcut teklif sayısı. O(1).</summary>
        public int Count => _count;

        /// <summary>Tahtanın önceden ayrılmış azami teklif kapasitesi. O(1).</summary>
        public int Capacity => _offers.Length;

        /// <summary>Verilen sabit kapasiteyle pazar tahtası ve önceden ayrılmış birleştirme tamponu oluşturur. O(capacity) alan.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> negatifse.</exception>
        public MarketBoard(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Pazar kapasitesi negatif olamaz.");
            }

            _offers = capacity == 0 ? Array.Empty<CargoOffer>() : new CargoOffer[capacity];
            _mergeBuffer = capacity == 0 ? Array.Empty<CargoOffer>() : new CargoOffer[capacity];
        }

        /// <summary>Belirtilen sıradaki teklifi döndürür. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> geçerli aralık dışındaysa.</exception>
        public CargoOffer this[int index]
        {
            get
            {
                if (index < 0 || index >= _count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), index, $"Geçerli aralık: [0, {_count}).");
                }

                return _offers[index];
            }
        }

        /// <summary>
        /// Tek bir kargo teklifini ekler. Tahtada aktif bir sıralama kuralı varsa <see cref="InsertionSort"/> ile
        /// neredeyse sıralı diziyi O(n) sürede kararlı biçimde günceller. 0 GC.
        /// </summary>
        /// <returns>Kapasite uygunsa <c>true</c>, tahta doluysa <c>false</c>.</returns>
        public bool TryAddOffer(in CargoOffer offer)
        {
            if (_count >= _offers.Length)
            {
                return false;
            }

            _offers[_count++] = offer;

            if (_hasActiveSort && _count > 1)
            {
                InsertionSort.Sort(_offers, _count, _comparer);
            }

            return true;
        }

        /// <summary>
        /// Teklifi sıralama uygulamadan sona ekler (toplu yükleme sonrası <see cref="SortBy(MarketSortColumn, bool)"/>
        /// çağırırken kullanılır). O(1), 0 GC.
        /// </summary>
        public bool TryAddOfferUnsorted(in CargoOffer offer)
        {
            if (_count >= _offers.Length)
            {
                return false;
            }

            _offers[_count++] = offer;
            return true;
        }

        /// <summary>
        /// Verilen kimlikli ilk teklifi tahtadan çıkarır; kalanların sırası korunur. O(n), 0 GC.
        /// </summary>
        /// <returns>Teklif bulunduysa <c>true</c>.</returns>
        public bool TryRemoveOffer(int offerId)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_offers[i].OfferId != offerId)
                {
                    continue;
                }

                _count--;
                Array.Copy(_offers, i + 1, _offers, i, _count - i);
                _offers[_count] = default;
                _mergeBuffer[_count] = default;
                return true;
            }

            return false;
        }

        /// <summary>Verilen kimlikli teklifi arar. O(n), 0 GC.</summary>
        public bool TryGetOffer(int offerId, out CargoOffer offer)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_offers[i].OfferId == offerId)
                {
                    offer = _offers[i];
                    return true;
                }
            }

            offer = default;
            return false;
        }

        /// <summary>Tüm teklifleri temizler (referans alanları serbest bırakılır). O(n), 0 GC.</summary>
        public void Clear()
        {
            if (_count > 0)
            {
                Array.Clear(_offers, 0, _count);
                Array.Clear(_mergeBuffer, 0, _count);
                _count = 0;
            }
        }

        /// <summary>
        /// Teklifleri tek sütuna göre önceden ayrılmış tamponla <see cref="StableMergeSort"/> kullanarak kararlı biçimde sıralar.
        /// O(n log n) zaman, 0 GC. Ardışık çağrılar önceki sütun sırasını korur.
        /// </summary>
        public void SortBy(MarketSortColumn primary, bool descending = false)
        {
            _comparer.Configure(primary, descending, hasSecondary: false, secondary: primary, secondaryDescending: false);
            _hasActiveSort = true;

            if (_count > 1)
            {
                StableMergeSort.Sort(_offers, _mergeBuffer, _count, _comparer);
            }
        }

        /// <summary>
        /// Teklifleri birincil ve ikincil sütuna göre <see cref="StableMergeSort"/> ile kararlı biçimde sıralar.
        /// O(n log n) zaman, 0 GC.
        /// </summary>
        public void SortBy(
            MarketSortColumn primary,
            bool primaryDescending,
            MarketSortColumn secondary,
            bool secondaryDescending)
        {
            _comparer.Configure(primary, primaryDescending, hasSecondary: true, secondary: secondary, secondaryDescending: secondaryDescending);
            _hasActiveSort = true;

            if (_count > 1)
            {
                StableMergeSort.Sort(_offers, _mergeBuffer, _count, _comparer);
            }
        }

        /// <summary>Mevcut teklifleri çağıranın önceden ayırdığı diziye kopyalar. O(n), 0 GC.</summary>
        /// <returns>Kopyalanan eleman sayısı.</returns>
        public int CopyOffersTo(CargoOffer[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (destination.Length < _count)
            {
                throw new ArgumentException(
                    $"Hedef dizi uzunluğu ({destination.Length}) mevcut teklif sayısından ({_count}) küçük olamaz.",
                    nameof(destination));
            }

            if (_count > 0)
            {
                Array.Copy(_offers, 0, destination, 0, _count);
            }

            return _count;
        }

        private sealed class OfferComparer : IComparer<CargoOffer>
        {
            private MarketSortColumn _primary;
            private bool _primaryDescending;
            private bool _hasSecondary;
            private MarketSortColumn _secondary;
            private bool _secondaryDescending;

            public void Configure(
                MarketSortColumn primary,
                bool primaryDescending,
                bool hasSecondary,
                MarketSortColumn secondary,
                bool secondaryDescending)
            {
                _primary = primary;
                _primaryDescending = primaryDescending;
                _hasSecondary = hasSecondary;
                _secondary = secondary;
                _secondaryDescending = secondaryDescending;
            }

            public int Compare(CargoOffer x, CargoOffer y)
            {
                int cmp = CompareColumn(in x, in y, _primary);
                if (_primaryDescending)
                {
                    cmp = -cmp;
                }

                if (cmp != 0 || !_hasSecondary)
                {
                    return cmp;
                }

                int sec = CompareColumn(in x, in y, _secondary);
                return _secondaryDescending ? -sec : sec;
            }

            private static int CompareColumn(in CargoOffer x, in CargoOffer y, MarketSortColumn column)
            {
                switch (column)
                {
                    case MarketSortColumn.Name:
                        return string.CompareOrdinal(x.Name, y.Name);
                    case MarketSortColumn.Value:
                        return x.Value.CompareTo(y.Value);
                    case MarketSortColumn.Mass:
                        return x.Mass.CompareTo(y.Mass);
                    case MarketSortColumn.ValuePerMass:
                        return x.ValuePerMass.CompareTo(y.ValuePerMass);
                    case MarketSortColumn.CrisisTag:
                        return ((int)x.CrisisTag).CompareTo((int)y.CrisisTag);
                    case MarketSortColumn.Destination:
                        return x.DestinationNodeId.CompareTo(y.DestinationNodeId);
                    case MarketSortColumn.Rarity:
                        return ((int)x.Rarity).CompareTo((int)y.Rarity);
                    default:
                        return 0;
                }
            }
        }
    }
}
