using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>İstasyonun, yük taşıyamaz hâle gelen oyuncuya verdiği bedava yardım. Katman: <c>Game.Simulation</c>.</summary>
    public enum AidKind
    {
        None = 0,

        /// <summary>Arızalı yük taşıyan vagon onarılır.</summary>
        RepairWagon = 1,

        /// <summary>Trene yeni bir yük vagonu eklenir.</summary>
        FreightWagon = 2,
    }

    /// <summary>
    /// Oyuncu tıkanmasın: çalışan yük taşıyan vagonu ve onu alacak parası yoksa istasyon yardım eder. Yalnızca varışta
    /// sorulur; vagonunu satan oyuncu aynı istasyonda bedava vagon alamaz. Katman: <c>Game.Simulation</c> (saf C#). O(n), 0 GC.
    /// </summary>
    public static class StationAid
    {
        /// <param name="chain">İstasyona varan tren.</param>
        /// <param name="credits">Teslimattan sonraki kredi.</param>
        /// <param name="freightPrice">Bir yük vagonunun ücreti.</param>
        /// <param name="repairPrice">Bir vagonu onarmanın ücreti.</param>
        /// <param name="broken">Onarılacak vagon; yalnızca <see cref="AidKind.RepairWagon"/> için dolu.</param>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        public static AidKind Check(
            ShipChain chain, int credits, int freightPrice, int repairPrice, out DLNode<ShipModuleState> broken)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            broken = null;
            for (DLNode<ShipModuleState> n = chain.Hull.Next; n != null; n = n.Next)
            {
                if (!MarketRules.CarriesCargo(n.Value.Kind))
                {
                    continue;
                }

                if (n.Value.IsOperational)
                {
                    broken = null;
                    return AidKind.None;
                }

                broken ??= n;
            }

            if (broken != null)
            {
                if (credits < repairPrice)
                {
                    return AidKind.RepairWagon;
                }

                broken = null;
                return AidKind.None;
            }

            return credits < freightPrice && chain.HasRoomForModule ? AidKind.FreightWagon : AidKind.None;
        }
    }
}
