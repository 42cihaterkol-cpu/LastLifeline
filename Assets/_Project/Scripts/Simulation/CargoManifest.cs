using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Bir vagona yüklenmiş tek yük kalemi. <typeparamref name="TLabel"/> ekranın yüke iliştirdiği bilgidir (ad, ikon);
    /// burada yalnızca taşınır, okunmaz. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public readonly struct CargoManifestEntry<TLabel>
    {
        public readonly int ModuleId;
        public readonly float Value;
        public readonly int Volume;
        public readonly TLabel Label;

        public CargoManifestEntry(int moduleId, float value, int volume, TLabel label)
        {
            ModuleId = moduleId;
            Value = value;
            Volume = volume;
            Label = label;
        }
    }

    /// <summary>
    /// Hangi yükün hangi vagonda olduğunu tutar; <see cref="ShipChain"/> vagon başına yalnızca toplam yükü bilir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Kullanım: yüklemeden önce <see cref="BeginLoading"/>, sonra <see cref="EndLoading"/>. Vagon, yüklemeden önceki ve
    /// sonraki yük farkından bulunur.
    /// </para>
    /// <para>
    /// Karmaşıklık (<c>k</c> kalem, <c>n</c> vagon): <see cref="BeginLoading"/>, <see cref="EndLoading"/> ve
    /// <see cref="Prune"/> O(k × n); diziler kurucuda ayrılır, alan O(kapasite), sonrası 0 GC.
    /// </para>
    /// </summary>
    public sealed class CargoManifest<TLabel>
    {
        private readonly CargoManifestEntry<TLabel>[] _entries;
        private readonly int[] _loadsBefore = new int[ShipChain.MaxChainLength];
        private readonly int[] _loadsLeft = new int[ShipChain.MaxChainLength];

        /// <summary>En fazla <paramref name="capacity"/> kalem tutar; fazlası kaydedilmez. O(capacity) alan.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> negatifse.</exception>
        public CargoManifest(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite negatif olamaz.");
            }

            _entries = new CargoManifestEntry<TLabel>[capacity];
        }

        /// <summary>Kayıtlı kalem sayısı. O(1).</summary>
        public int Count { get; private set; }

        /// <summary>Yükleme sırasıyla <paramref name="index"/> numaralı kalem. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> kayıtlı kalemlerin dışındaysa.</exception>
        public ref readonly CargoManifestEntry<TLabel> this[int index]
        {
            get
            {
                if (index < 0 || index >= Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), index, "Kalem yok.");
                }

                return ref _entries[index];
            }
        }

        /// <summary>Yüklemeden hemen önce çağrılır: eski kalemleri atar ve vagonların yükünü not eder. O(k × n), 0 GC.</summary>
        public void BeginLoading(ShipChain chain)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            Prune(chain);
            int slot = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null && slot < _loadsBefore.Length; n = n.Next)
            {
                _loadsBefore[slot++] = n.Value.CurrentLoad;
            }
        }

        /// <summary>
        /// Yeni yüklerin hangi vagona girdiğini, yükleyicinin seçim sırasını (önce aynı hedefli dolu vagon, sonra boş vagon)
        /// yük farklarına uygulayarak kaydeder. O(k × n), 0 GC.
        /// </summary>
        /// <param name="chain"><see cref="BeginLoading"/> çağrısındaki zincir.</param>
        /// <param name="offers">Yüklenen teklifler, yüklenme sırasıyla.</param>
        /// <param name="labels">Tekliflerin ekran bilgisi; <paramref name="offers"/> ile aynı sırada.</param>
        /// <param name="count">Yüklenen teklif sayısı.</param>
        public void EndLoading(ShipChain chain, CargoOffer[] offers, TLabel[] labels, int count)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (offers == null)
            {
                throw new ArgumentNullException(nameof(offers));
            }

            if (labels == null)
            {
                throw new ArgumentNullException(nameof(labels));
            }

            int slot = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null && slot < _loadsLeft.Length; n = n.Next)
            {
                _loadsLeft[slot] = n.Value.CurrentLoad - _loadsBefore[slot];
                slot++;
            }

            for (int i = 0; i < count && Count < _entries.Length; i++)
            {
                ref readonly CargoOffer offer = ref offers[i];
                DLNode<ShipModuleState> target = FindTarget(chain, in offer, out int targetSlot);
                if (target == null)
                {
                    continue;
                }

                _loadsLeft[targetSlot] -= offer.Volume;
                _entries[Count++] = new CargoManifestEntry<TLabel>(
                    target.Value.ModuleId, offer.Value, offer.Volume, labels[i]);
            }
        }

        /// <summary>
        /// Boşalan, satılan veya kopan vagonların kalemlerini atar; kalanların sırası değişmez.
        /// <paramref name="chain"/> <c>null</c> ise hepsi atılır. O(k × n), 0 GC.
        /// </summary>
        public void Prune(ShipChain chain)
        {
            int kept = 0;
            for (int i = 0; i < Count; i++)
            {
                if (IsStillLoaded(chain, _entries[i].ModuleId))
                {
                    _entries[kept++] = _entries[i];
                }
            }

            for (int i = kept; i < Count; i++)
            {
                _entries[i] = default;
            }

            Count = kept;
        }

        private DLNode<ShipModuleState> FindTarget(ShipChain chain, in CargoOffer offer, out int targetSlot)
        {
            DLNode<ShipModuleState> target = null;
            targetSlot = -1;
            int slot = 0;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null && slot < _loadsLeft.Length; n = n.Next, slot++)
            {
                if (n.Value.Kind != offer.RequiredModuleKind || n.Value.CargoDestinationId != offer.DestinationNodeId
                    || _loadsLeft[slot] < offer.Volume)
                {
                    continue;
                }

                // Henüz kaydedilmemiş farkın üstünde yük varsa vagon bu teklif gelirken doluydu; yükleyici onu seçer
                if (n.Value.CurrentLoad > _loadsLeft[slot])
                {
                    targetSlot = slot;
                    return n;
                }

                if (target == null)
                {
                    target = n;
                    targetSlot = slot;
                }
            }

            return target;
        }

        private static bool IsStillLoaded(ShipChain chain, int moduleId)
        {
            if (chain == null || chain.Attached.Head == null)
            {
                return false;
            }

            for (DLNode<ShipModuleState> n = chain.Attached.Head.Next; n != null; n = n.Next)
            {
                if (n.Value.ModuleId == moduleId)
                {
                    return n.Value.HasPayload;
                }
            }

            return false;
        }
    }
}
