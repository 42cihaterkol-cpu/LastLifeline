using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Korsan isabetlerinin vagon bağlantısını koparması: aynı vagona <see cref="RaiderHitLimit"/> isabet gelince o vagon
    /// ve arkasındakiler <see cref="TryBreakAfter"/> ile kopar. Sayaç vagonun kendi durumunda (<see
    /// cref="ShipModuleState.RaiderHits"/>) durur; böylece Zaman Pusulası kaydıyla birlikte geri alınır.
    /// </summary>
    public sealed partial class ShipChain
    {
        /// <summary>Bağlantıyı koparan varsayılan isabet sayısı; oyunda değer <c>RaiderWaveDefinition</c> asset'inden gelir.</summary>
        public const int DefaultRaiderHitLimit = 3;

        /// <summary>Bir vagonun bağlantısını koparan isabet sayısı (en az 1). O(1).</summary>
        public int RaiderHitLimit { get; private set; } = DefaultRaiderHitLimit;

        /// <summary>
        /// Bağlı bir vagona korsan isabeti sayar; sınıra ulaşılırsa vagonu arkasındakilerle birlikte koparır. Kokpitin
        /// isabeti sayılmaz. Kopuk parça yuvası boş değilse sayı sınırda kalır ve sonraki isabet yeniden dener.
        /// O(S), 0 GC.
        /// </summary>
        /// <param name="node">Vurulan vagon; patlayıp zincirden çıktıysa hiçbir şey olmaz.</param>
        /// <param name="hitLimit">Koparan isabet sayısı; 1'den küçükse 1 sayılır.</param>
        /// <param name="driftVelocity">Kopan parçanın sürüklenme hızı.</param>
        /// <returns>Bu isabet bağlantıyı kopardıysa <c>true</c>.</returns>
        public bool RegisterRaiderHit(DLNode<ShipModuleState> node, int hitLimit, FlightVector2 driftVelocity = default)
        {
            RaiderHitLimit = hitLimit < 1 ? 1 : hitLimit;
            if (node == null || node.Prev == null || !node.IsLinked || ReferenceEquals(node, _attached.Head))
            {
                return false;
            }

            if (node.Value.RaiderHits < RaiderHitLimit)
            {
                node.Value.RaiderHits++;
            }

            if (node.Value.RaiderHits < RaiderHitLimit || !TryBreakAfter(node.Prev, driftVelocity))
            {
                return false;
            }

            node.Value.RaiderHits = 0;
            return true;
        }

        /// <summary>Sonraki korsan isabeti bu vagonu koparacaksa <c>true</c>. O(1), 0 GC.</summary>
        public bool IsCouplingAtRisk(in ShipModuleState module)
            => module.RaiderHits > 0 && module.RaiderHits >= RaiderHitLimit - 1;

        /// <summary>Baskın bitince bağlı ve kopuk bütün vagonların isabet sayılarını sıfırlar. O(n + S), 0 GC.</summary>
        public void ResetRaiderHits()
        {
            ResetRaiderHits(_attached.Head);
            for (int s = 0; s < _detachedSlots.Length; s++)
            {
                ResetRaiderHits(_detachedSlots[s].List.Head);
            }
        }

        private static void ResetRaiderHits(DLNode<ShipModuleState> head)
        {
            for (DLNode<ShipModuleState> n = head; n != null; n = n.Next)
            {
                n.Value.RaiderHits = 0;
            }
        }
    }
}
