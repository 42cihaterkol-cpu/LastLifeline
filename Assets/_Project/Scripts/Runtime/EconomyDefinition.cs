using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Oyunun genel fiyat ve ödeme oranları. İstasyona göre değişen fiyatlar <see cref="StationDefinition"/>, vagon fiyatları
    /// <see cref="ModuleDefinition"/> içindedir. Katman: <c>Game.Runtime</c>. Çalışma zamanında yalnızca okunur. O(1).
    /// </summary>
    [CreateAssetMenu(fileName = "Economy", menuName = "Last Lifeline/Economy")]
    public sealed class EconomyDefinition : ScriptableObject
    {
        [Header("Fiyatlar (kr)")]
        [SerializeField, Min(0)] private int repairKitPrice = ShipChain.RepairKitPrice;
        [Tooltip("Zaman Pusulası'nın bir kullanımı.")]
        [SerializeField, Min(0)] private int rewindPrice = RewindCharge.Price;

        [Header("Vagon Satışı (alış fiyatının yüzdesi)")]
        [SerializeField, Range(0, 100)] private int sellRatePercent = ShipChain.SellRatePercent;
        [SerializeField, Range(0, 100)] private int scrapRatePercent = ShipChain.ScrapRatePercent;

        [Header("Yük Ödemesi (tam ücretin yüzdesi)")]
        [Tooltip("Oyunun başında pazardaki her yükün ve VIP'nin ücreti; yükün kendi değerinin yüzdesi. Delivery Pay Percent'i aşamaz.")]
        [SerializeField, Range(0, 200)] private int startPayPercent = 60;
        [Tooltip("Tren ve görevler büyüyünce ulaşılan ücret. Aradaki artışın hızı GameRules > Growth içindedir.")]
        [SerializeField, Range(0, 200)] private int deliveryPayPercent = 100;
        [Tooltip("Yük, hedefi olmayan istasyonda bırakılınca.")]
        [SerializeField, Range(0, 100)] private int wrongStationPercent = 40;
        [Tooltip("Biyo yük bozulunca.")]
        [SerializeField, Range(0, 100)] private int spoiledCargoPercent = 25;
        [Tooltip("Vega yolcusu ve Helios biyo yükü bu kadar fazla öder (yüzde).")]
        [SerializeField, Range(0, 200)] private int specialtyBonusPercent = StationContracts.SpecialtyBonusPercent;
        [Tooltip("Değeri yazılmamış yükün (enkazdan gelen, başlangıç yükü) birim ücreti (kr).")]
        [SerializeField, Min(0)] private int fallbackValuePerUnit = 15;

        [Header("Hat Satın Alma (kr, alınma sırasıyla)")]
        [SerializeField, Min(0)] private int firstTrackPrice = 800;
        [SerializeField, Min(0)] private int secondTrackPrice = 1200;
        [SerializeField, Min(0)] private int thirdTrackPrice = 1600;

        /// <summary>Değerleri simülasyonun okuduğu değişmez kurallara çevirir; oyun açılırken bir kez çağrılır. O(1).</summary>
        public EconomyRules ToRules() => new EconomyRules(
            repairKitPrice, rewindPrice, sellRatePercent, scrapRatePercent, wrongStationPercent, spoiledCargoPercent,
            firstTrackPrice, secondTrackPrice, thirdTrackPrice, specialtyBonusPercent, fallbackValuePerUnit, deliveryPayPercent,
            Mathf.Min(startPayPercent, deliveryPayPercent));
    }
}
