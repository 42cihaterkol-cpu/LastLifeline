using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Pazardaki tekliflerin ekranda görünen adı ve ikonu; teklif kimliğiyle bulunur. Veri dosyasındaki <c>displayName</c>
    /// pazar sıralamasında karşılaştırıldığı için değiştirilmez, burada Türkçeye eşlenir. Katman: <c>Game.Runtime</c>.
    /// O(1), 0 GC; ikon yalnızca <see cref="Set"/> içinde yüklenir.
    /// </summary>
    public sealed class OfferLabels
    {
        public const string VipName = "VIP Vali";

        private readonly CargoDefinition[] _sources = new CargoDefinition[StationMarket.MaxOffers];
        private readonly Texture2D[] _icons = new Texture2D[StationMarket.MaxOffers];

        /// <summary>Teklifin yük tanımını kaydeder; tanım yoksa ad ve ikon boş kalır.</summary>
        public void Set(int offerId, CargoDefinition source)
        {
            _sources[offerId - 1] = source;
            _icons[offerId - 1] = source != null ? Resources.Load<Texture2D>("Icons/" + source.name) : null;
        }

        public bool Has(int offerId) => IsKnown(offerId) && _sources[offerId - 1] != null;

        public Texture2D IconOf(int offerId) => IsKnown(offerId) ? _icons[offerId - 1] : null;

        public string NameOf(in CargoOffer offer)
        {
            if (offer.OfferId == StationMarket.VipOfferId)
            {
                return VipName;
            }

            return Has(offer.OfferId) ? Translate(_sources[offer.OfferId - 1].name, offer.Name) : offer.Name;
        }

        /// <summary>Yük asset'inin Türkçe adı; listede yoksa <paramref name="fallback"/>.</summary>
        public static string Translate(string assetName, string fallback) => assetName switch
        {
            "Cargo_BioOrgans" => "Kriyo Doku Kapsülü",
            "Cargo_BioSeeds" => "Hidroponik Tohumlar",
            "Cargo_BioVaccine" => "Antiviral Serum",
            "Cargo_FreightAlloy" => "Titanyum Kirişler",
            "Cargo_FreightReactor" => "Reaktör Parçaları",
            "Cargo_FreightTools" => "Endüstri Dronları",
            "Cargo_PassengerEvac" => "Koloni Tahliyecileri",
            "Cargo_PassengerMedics" => "Revir Ekibi",
            _ => fallback,
        };

        private bool IsKnown(int offerId) => offerId >= 1 && offerId <= _sources.Length;
    }
}
