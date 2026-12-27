using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Vagon panelindeki işlemlerin sonucunu anlatan, ekranın altında görünen cümleler. Katman: <c>Game.Runtime</c>.
    /// Yalnızca tıklamada çağrılır; O(1).
    /// </summary>
    public static class WagonMessages
    {
        /// <param name="unprotected">Hiçbir taretin yetişemediği vagon sayısı.</param>
        public static string TacticalOrder(int unprotected) => unprotected == 0
            ? "Vagonlar dizildi: hepsi taret menzilinde."
            : "Vagonlar dizildi: " + unprotected + " vagon taret menzili dışında.";

        public static string Move(bool towardFront)
            => towardFront ? "Vagon bir sıra öne alındı." : "Vagon bir sıra arkaya alındı.";

        public static string Buy(
            StationServiceStatus status, string name, int spent, int maxWagons = ShipChain.MaxChainLength) => status switch
        {
            StationServiceStatus.Success => name + " satın alındı (-" + spent + " kr).",
            StationServiceStatus.ChainFull => "Tren dolu (en fazla " + maxWagons + " vagon): yeni vagon alınamadı.",
            StationServiceStatus.InsufficientCredits => "Yetersiz kredi: vagon satın alınamadı.",
            StationServiceStatus.NotDocked => "Vagon alımı yalnızca istasyonda yapılabilir.",
            _ => "Geçersiz vagon seçimi.",
        };

        public static string Refuel(StationServiceStatus status, float added, int spent) => status switch
        {
            StationServiceStatus.Success =>
                "Depo tamamen dolduruldu (+" + Mathf.RoundToInt(added) + " yakıt, -" + spent + " kr).",
            StationServiceStatus.Partial =>
                "Kısmi yakıt ikmali (+" + Mathf.RoundToInt(added) + " yakıt, -" + spent + " kr).",
            StationServiceStatus.NothingToDo => "Yakıt deposu zaten dolu.",
            StationServiceStatus.InsufficientCredits => "Yakıt ikmali için yetersiz kredi.",
            _ => "Yakıt ikmali yalnızca istasyonda yapılabilir.",
        };

        public static string Ammo(StationServiceStatus status, int rounds, int spent) => status switch
        {
            StationServiceStatus.Success => "Cephane: +" + rounds + " mermi, -" + spent + " kr",
            StationServiceStatus.Partial => "Cephane: +" + rounds + " mermi, -" + spent + " kr",
            StationServiceStatus.NothingToDo => "Cephane zaten dolu.",
            _ => "Cephane için kredi yetersiz.",
        };

        /// <param name="status">Onarımın sonucu.</param>
        /// <param name="repaired">Onarılan vagon sayısı, kokpit dahil.</param>
        /// <param name="spent">Ödenen kredi.</param>
        /// <param name="malfunctionPercent">Vagonun arızalı sayıldığı can yüzdesi.</param>
        /// <param name="hullRepaired">Onarılanlardan biri kokpit mi.</param>
        public static string Repair(
            StationServiceStatus status, int repaired, int spent, int malfunctionPercent = 30, bool hullRepaired = false) => status switch
        {
            StationServiceStatus.Success when hullRepaired => HullAnd(repaired) + " onarıldı (-" + spent + " kr).",
            StationServiceStatus.Success => repaired + " arızalı vagon onarıldı (-" + spent + " kr).",
            StationServiceStatus.Partial when hullRepaired =>
                "Kısmi onarım: " + HullAnd(repaired) + " onarıldı (-" + spent + " kr).",
            StationServiceStatus.Partial => "Kısmi onarım: " + repaired + " vagon onarıldı (-" + spent + " kr).",
            StationServiceStatus.NothingToDo => "Arızalı (<= %" + malfunctionPercent + ") vagon bulunmuyor.",
            StationServiceStatus.InsufficientCredits => "Onarım için yetersiz kredi.",
            _ => "Onarım yalnızca istasyonda yapılabilir.",
        };

        /// <param name="status">Tek vagon onarımının sonucu.</param>
        /// <param name="name">Vagonun adı.</param>
        /// <param name="spent">Ödenen kredi.</param>
        /// <param name="malfunctionPercent">Vagonun arızalı sayıldığı can yüzdesi.</param>
        public static string RepairOne(StationServiceStatus status, string name, int spent, int malfunctionPercent = 30)
            => status == StationServiceStatus.Success ? name + " onarıldı (-" + spent + " kr)."
                : status == StationServiceStatus.NothingToDo ? name + " arızalı değil (<= %" + malfunctionPercent + ")."
                : Repair(status, 0, 0, malfunctionPercent);

        /// <summary>Kopup geride kalan vagonlar istasyona yanaşınca silindi.</summary>
        public static string Lost(int wagons) => wagons + " vagon geride kaldı ve yüküyle kayboldu.";

        private static string HullAnd(int repaired) => repaired > 1 ? "Kokpit ve " + (repaired - 1) + " vagon" : "Kokpit";

        public static string Trade(StationServiceStatus status, ModuleTradeResult result, bool isScrap, int earned)
        {
            if (status == StationServiceStatus.Success)
            {
                return (isScrap ? "Vagon hurdaya ayrıldı (+" : "Vagon satıldı (+") + earned + " kr).";
            }

            if (status == StationServiceStatus.NotDocked)
            {
                return "Sat/Hurda yalnızca istasyonda yapılabilir.";
            }

            return result switch
            {
                ModuleTradeResult.NotIntact => "Hasarlı/bozuk vagon satılamaz; Hurda kullanın.",
                ModuleTradeResult.PassengersAboard => "İçinde yolcu bulunan vagon çıkarılamaz.",
                ModuleTradeResult.HullNotTradable => "Kokpit satılamaz veya hurdaya ayrılamaz.",
                _ => "Vagon işleme alınamadı.",
            };
        }
    }
}
