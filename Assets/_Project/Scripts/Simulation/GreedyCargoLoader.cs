using System;
using System.Collections.Generic;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Açgözlü otomatik kargo yükleme sonucu. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct GreedyLoadResult
    {
        public readonly int LoadedOfferCount;
        public readonly int TotalLoadedUnits;
        public readonly float TotalLoadedValue;
        public readonly float TotalLoadedMass;

        public GreedyLoadResult(int loadedOfferCount, int totalLoadedUnits, float totalLoadedValue, float totalLoadedMass)
        {
            LoadedOfferCount = loadedOfferCount;
            TotalLoadedUnits = totalLoadedUnits;
            TotalLoadedValue = totalLoadedValue;
            TotalLoadedMass = totalLoadedMass;
        }
    }

    /// <summary>Bir teklifin trene alınıp alınamayacağı. Katman: <c>Game.Simulation</c>.</summary>
    public enum CargoFit
    {
        Ok = 0,

        /// <summary>Trende bu yükü taşıyan sağlam vagon yok.</summary>
        NoWagon = 1,

        /// <summary>Uygun vagonlarda yeterli boş yer yok.</summary>
        NoRoom = 2,

        /// <summary>Yer var ama vagonlar başka hedefe yük taşıyor.</summary>
        OtherDestination = 3,

        /// <summary>Yolcu grubu peron kuyruğunda başta değil.</summary>
        Waiting = 4,
    }

    /// <summary>
    /// Galaktik Pazar tekliflerini azalan <c>Value / Mass</c> oranıyla, bağlı vagonların tipine
    /// (<see cref="CargoOffer.RequiredModuleKind"/>) ve kalan kapasitesine uyarak <see cref="ShipChain.LoadPayload"/>
    /// üzerinden açgözlü (greedy) yükleyen yardımcı. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item>Sıralama: O(k log k) (<see cref="StableMergeSort"/> + önceden ayrılmış tampon).</item>
    /// <item>Yükleme geçişi: O(k * m) (<c>k</c> teklif sayısı, <c>m</c> bağlı vagon sayısı; max 12).</item>
    /// <item>Alan: Yapıcıda önceden ayrılmış O(maxOffers) tampon; çalışma anında 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class GreedyCargoLoader
    {
        private readonly CargoOffer[] _workOffers;
        private readonly CargoOffer[] _mergeBuffer;
        private readonly bool[] _taken;
        private readonly ValuePerMassDescComparer _ratioComparer = new ValuePerMassDescComparer();

        /// <summary>Tek seferde işlenebilecek azami teklif kapasitesi. O(1).</summary>
        public int MaxOffers => _workOffers.Length;

        /// <summary>Verilen azami teklif kapasitesiyle Zero-GC çalışma tamponlarını ayırır. O(maxOffers) alan.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxOffers"/> negatifse.</exception>
        public GreedyCargoLoader(int maxOffers)
        {
            if (maxOffers < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxOffers), maxOffers, "maxOffers negatif olamaz.");
            }

            _workOffers = maxOffers == 0 ? Array.Empty<CargoOffer>() : new CargoOffer[maxOffers];
            _mergeBuffer = maxOffers == 0 ? Array.Empty<CargoOffer>() : new CargoOffer[maxOffers];
            _taken = maxOffers == 0 ? Array.Empty<bool>() : new bool[maxOffers];
        }

        /// <summary>
        /// <paramref name="board"/> tekliflerini kopyalayıp azalan değer/kütle oranıyla sıralar ve
        /// <paramref name="chain"/> üzerindeki uygun sağlam vagonlara <see cref="ShipChain.LoadPayload"/> ile yükler.
        /// Yüklenen teklifler tahtadan çıkarılır; kalanların sırası korunur.
        /// O(k log k + k * (m + k)) zaman, 0 GC.
        /// </summary>
        /// <param name="chain">Yükleme yapılacak tren zinciri.</param>
        /// <param name="board">Teklif kaynağı pazar tahtası (yüklenen teklifler silinir).</param>
        /// <param name="loadedOffersOut">İsteğe bağlı: yüklenen tekliflerin sırayla yazılacağı önceden ayrılmış dizi.</param>
        /// <param name="platform">
        /// Verilirse yolcular oranına göre değil peron sırasıyla biner; baştaki grup sığmıyorsa arkadakiler de bekler.
        /// Biyo ve ağır yük etkilenmez.
        /// </param>
        /// <param name="tracks">
        /// Verilirse açık olmayan istasyona giden teklifler atlanır; böyle bir yolcu grubu peronda baştaysa arkadakiler bekler.
        /// </param>
        public GreedyLoadResult AutoLoad(
            ShipChain chain, MarketBoard board, CargoOffer[] loadedOffersOut = null, DockQueue platform = null,
            TrackNetwork tracks = null)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            int offerCount = board.Count;
            if (offerCount == 0)
            {
                return default;
            }

            if (offerCount > _workOffers.Length)
            {
                throw new ArgumentException(
                    $"Pazar teklif sayısı ({offerCount}) yükleyici kapasitesini ({_workOffers.Length}) aşıyor.",
                    nameof(board));
            }

            board.CopyOffersTo(_workOffers);
            return ExecuteGreedyLoad(chain, offerCount, loadedOffersOut, board, platform, tracks);
        }

        /// <summary>
        /// Verilen teklif dizisinin ilk <paramref name="offerCount"/> elemanını azalan değer/kütle oranıyla
        /// <paramref name="chain"/> üzerindeki uygun vagonlara <see cref="ShipChain.LoadPayload"/> ile yükler.
        /// Dizi değiştirilmez; yüklenen teklifleri <paramref name="loadedOffersOut"/> üzerinden tüketmek çağıranın işidir.
        /// O(k log k + k * m) zaman, 0 GC.
        /// </summary>
        public GreedyLoadResult AutoLoad(ShipChain chain, CargoOffer[] offers, int offerCount, CargoOffer[] loadedOffersOut = null)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (offers == null)
            {
                throw new ArgumentNullException(nameof(offers));
            }

            if (offerCount < 0 || offerCount > offers.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offerCount), offerCount,
                    $"offerCount 0 ile offers.Length ({offers.Length}) arasında olmalıdır.");
            }

            if (offerCount == 0)
            {
                return default;
            }

            if (offerCount > _workOffers.Length)
            {
                throw new ArgumentException(
                    $"Teklif sayısı ({offerCount}) yükleyici kapasitesini ({_workOffers.Length}) aşıyor.",
                    nameof(offerCount));
            }

            Array.Copy(offers, 0, _workOffers, 0, offerCount);
            return ExecuteGreedyLoad(chain, offerCount, loadedOffersOut, board: null, platform: null, tracks: null);
        }

        private GreedyLoadResult ExecuteGreedyLoad(
            ShipChain chain, int offerCount, CargoOffer[] loadedOffersOut, MarketBoard board, DockQueue platform,
            TrackNetwork tracks)
        {
            if (offerCount > 1)
            {
                StableMergeSort.Sort(_workOffers, _mergeBuffer, offerCount, _ratioComparer);
            }

            int loadedOfferCount = 0;
            int totalLoadedUnits = 0;
            float totalLoadedValue = 0f;
            float totalLoadedMass = 0f;

            DLNode<ShipModuleState> firstWagon = chain.Attached.Head != null ? chain.Attached.Head.Next : null;

            Array.Clear(_taken, 0, offerCount);
            for (int i = 0; i < offerCount; i++)
            {
                if (_taken[i])
                {
                    continue;
                }

                CargoOffer offer = _workOffers[i];
                if (!IsAtFront(in offer, platform) || (tracks != null && !tracks.IsOpen(offer.DestinationNodeId)))
                {
                    continue;
                }

                DLNode<ShipModuleState> target = FindEligibleWagon(firstWagon, in offer, out _);
                if (target == null)
                {
                    continue;
                }

                int loaded = LoadInto(chain, target, in offer);
                if (loaded <= 0)
                {
                    continue;
                }

                if (loadedOffersOut != null && loadedOfferCount < loadedOffersOut.Length)
                {
                    loadedOffersOut[loadedOfferCount] = offer;
                }

                _taken[i] = true;
                board?.TryRemoveOffer(offer.OfferId);
                loadedOfferCount++;
                totalLoadedUnits += loaded;
                totalLoadedValue += offer.Value;
                totalLoadedMass += offer.Mass;

                if (BoardFront(in offer, platform))
                {
                    // Yeni baştaki grup listede daha önce atlanmış olabilir
                    i = -1;
                }
            }

            return new GreedyLoadResult(loadedOfferCount, totalLoadedUnits, totalLoadedValue, totalLoadedMass);
        }

        /// <summary>Yolcu değilse, peron yoksa veya peronda sıra bu gruptaysa <c>true</c>. Amortize O(1), 0 GC.</summary>
        public static bool IsAtFront(in CargoOffer offer, DockQueue platform)
            => platform == null || offer.RequiredModuleKind != ModuleKind.Passenger || platform.IsNext(offer.OfferId);

        /// <summary>Yüklenen teklif baştaki yolcu grubuysa onu perondan düşürür. Amortize O(1), 0 GC.</summary>
        public static bool BoardFront(in CargoOffer offer, DockQueue platform)
            => platform != null && offer.RequiredModuleKind == ModuleKind.Passenger && platform.TryBoardNext(out _);

        /// <summary>Teklifin şu an alınıp alınamayacağını, alınamıyorsa nedenini döndürür. O(m), 0 GC.</summary>
        public static CargoFit CheckFit(ShipChain chain, in CargoOffer offer)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            FindEligibleWagon(chain.Attached.Head != null ? chain.Attached.Head.Next : null, in offer, out CargoFit fit);
            return fit;
        }

        /// <summary>Tek bir teklifi uygun vagona yükler ve tahtadan (yolcuysa perondan da) çıkarır. O(m + k), 0 GC.</summary>
        public static CargoFit LoadOffer(ShipChain chain, MarketBoard board, int offerId, DockQueue platform = null)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            if (!board.TryGetOffer(offerId, out CargoOffer offer))
            {
                return CargoFit.NoWagon;
            }

            if (!IsAtFront(in offer, platform))
            {
                return CargoFit.Waiting;
            }

            DLNode<ShipModuleState> target = FindEligibleWagon(
                chain.Attached.Head != null ? chain.Attached.Head.Next : null, in offer, out CargoFit fit);
            if (target != null && LoadInto(chain, target, in offer) > 0)
            {
                board.TryRemoveOffer(offerId);
                BoardFront(in offer, platform);
            }

            return fit;
        }

        /// <summary>
        /// Teklifin yalnızca verilen vagona sığıp sığmadığını, sığmıyorsa nedenini döndürür;
        /// <see cref="CheckFit"/> kurallarının tek vagonluk hâli. O(1), 0 GC.
        /// </summary>
        public static CargoFit CheckWagonFit(in ShipModuleState wagon, in CargoOffer offer)
        {
            if (wagon.Kind != offer.RequiredModuleKind || !wagon.IsOperational || wagon.IsUninspectedDerelict
                || wagon.IsSpoiled || wagon.IsCriticalLost)
            {
                return CargoFit.NoWagon;
            }

            if (wagon.CargoCapacity - wagon.CurrentLoad < offer.Volume)
            {
                return CargoFit.NoRoom;
            }

            return wagon.HasPayload && wagon.CargoDestinationId != offer.DestinationNodeId
                ? CargoFit.OtherDestination
                : CargoFit.Ok;
        }

        /// <summary>
        /// Tek bir teklifi oyuncunun seçtiği vagona yükler ve tahtadan (yolcuysa perondan da) çıkarır; başka vagon denenmez.
        /// Yüklenemezse hiçbir şey değişmez. O(k), 0 GC.
        /// </summary>
        public static CargoFit LoadOfferInto(
            ShipChain chain, DLNode<ShipModuleState> wagon, MarketBoard board, int offerId, DockQueue platform = null)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (wagon == null)
            {
                throw new ArgumentNullException(nameof(wagon));
            }

            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            if (!board.TryGetOffer(offerId, out CargoOffer offer))
            {
                return CargoFit.NoWagon;
            }

            CargoFit fit = IsAtFront(in offer, platform) ? CheckWagonFit(in wagon.Value, in offer) : CargoFit.Waiting;
            if (fit != CargoFit.Ok)
            {
                return fit;
            }

            if (LoadInto(chain, wagon, in offer) <= 0)
            {
                return CargoFit.NoRoom;
            }

            board.TryRemoveOffer(offerId);
            BoardFront(in offer, platform);
            return CargoFit.Ok;
        }

        private static int LoadInto(ShipChain chain, DLNode<ShipModuleState> target, in CargoOffer offer)
        {
            int loaded = chain.LoadPayload(target, offer.Volume);
            if (loaded <= 0)
            {
                return 0;
            }

            float value = offer.Value * loaded / offer.Volume;
            if (target.Value.CargoOriginId != offer.OriginNodeId)
            {
                target.Value.CargoOriginId = offer.OriginNodeId;
                target.Value.CargoOriginValue = 0f;
            }

            target.Value.CargoValue += value;
            target.Value.CargoOriginValue += value;
            target.Value.CargoDestinationId = offer.DestinationNodeId;
            return loaded;
        }

        /// <summary>Önce aynı hedefe yük taşıyan, yoksa boş olan ilk uygun vagonu bulur. O(m), 0 GC.</summary>
        private static DLNode<ShipModuleState> FindEligibleWagon(
            DLNode<ShipModuleState> firstWagon, in CargoOffer offer, out CargoFit fit)
        {
            fit = CargoFit.NoWagon;
            DLNode<ShipModuleState> empty = null;
            for (DLNode<ShipModuleState> node = firstWagon; node != null; node = node.Next)
            {
                if (node.Value.Kind != offer.RequiredModuleKind
                    || !node.Value.IsOperational || node.Value.IsUninspectedDerelict
                    || node.Value.IsSpoiled || node.Value.IsCriticalLost)
                {
                    continue;
                }

                if (node.Value.CargoCapacity - node.Value.CurrentLoad < offer.Volume)
                {
                    if (fit == CargoFit.NoWagon)
                    {
                        fit = CargoFit.NoRoom;
                    }

                    continue;
                }

                if (!node.Value.HasPayload)
                {
                    empty = empty ?? node;
                }
                else if (node.Value.CargoDestinationId == offer.DestinationNodeId)
                {
                    fit = CargoFit.Ok;
                    return node;
                }
                else
                {
                    fit = CargoFit.OtherDestination;
                }
            }

            if (empty != null)
            {
                fit = CargoFit.Ok;
            }

            return empty;
        }

        private sealed class ValuePerMassDescComparer : IComparer<CargoOffer>
        {
            public int Compare(CargoOffer x, CargoOffer y)
            {
                // Azalan değer/kütle oranı (yüksek oran önce gelir); eşitlikte kararlı sıra korunur.
                return y.ValuePerMass.CompareTo(x.ValuePerMass);
            }
        }
    }
}
