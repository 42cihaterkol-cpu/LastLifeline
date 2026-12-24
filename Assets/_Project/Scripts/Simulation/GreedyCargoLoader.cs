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
        public GreedyLoadResult AutoLoad(ShipChain chain, MarketBoard board, CargoOffer[] loadedOffersOut = null)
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
            return ExecuteGreedyLoad(chain, offerCount, loadedOffersOut, board);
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
            return ExecuteGreedyLoad(chain, offerCount, loadedOffersOut, board: null);
        }

        private GreedyLoadResult ExecuteGreedyLoad(
            ShipChain chain, int offerCount, CargoOffer[] loadedOffersOut, MarketBoard board)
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

            for (int i = 0; i < offerCount; i++)
            {
                CargoOffer offer = _workOffers[i];
                DLNode<ShipModuleState> target = FindEligibleWagon(firstWagon, offer.RequiredModuleKind, offer.Volume);
                if (target == null)
                {
                    continue;
                }

                int loaded = chain.LoadPayload(target, offer.Volume);
                if (loaded <= 0)
                {
                    continue;
                }

                if (loadedOffersOut != null && loadedOfferCount < loadedOffersOut.Length)
                {
                    loadedOffersOut[loadedOfferCount] = offer;
                }

                board?.TryRemoveOffer(offer.OfferId);
                loadedOfferCount++;
                totalLoadedUnits += loaded;
                totalLoadedValue += offer.Value;
                totalLoadedMass += offer.Mass;
            }

            return new GreedyLoadResult(loadedOfferCount, totalLoadedUnits, totalLoadedValue, totalLoadedMass);
        }

        private static DLNode<ShipModuleState> FindEligibleWagon(
            DLNode<ShipModuleState> firstWagon,
            ModuleKind requiredKind,
            int requiredVolume)
        {
            for (DLNode<ShipModuleState> node = firstWagon; node != null; node = node.Next)
            {
                if (node.Value.Kind != requiredKind)
                {
                    continue;
                }

                if (!node.Value.IsOperational || node.Value.IsUninspectedDerelict
                    || node.Value.IsSpoiled || node.Value.IsCriticalLost)
                {
                    continue;
                }

                int remainingCapacity = node.Value.CargoCapacity - node.Value.CurrentLoad;
                if (remainingCapacity >= requiredVolume)
                {
                    return node;
                }
            }

            return null;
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
