using System;

namespace Game.Simulation
{
    /// <summary>Acil yakıt tankerinin aşaması. Katman: <c>Game.Simulation</c>.</summary>
    public enum FuelRescuePhase
    {
        None = 0,

        /// <summary>Oyun durdu, oyuncuya soruluyor.</summary>
        Offer = 1,

        /// <summary>Ücret ödendi, tanker yan şeritten yaklaşıyor.</summary>
        Approaching = 2,
        Refueling = 3,

        /// <summary>Depo doldu; sefer sürerken tanker uzaklaşıyor.</summary>
        Leaving = 4,
    }

    /// <summary>
    /// Seferde yakıt bitince çağrılan ücretli yakıt tankerinin kuralı: teklif, ödeme, yaklaşma, dolum ve ayrılma.
    /// Geliş ve gidişi <see cref="RescueVisit"/> yürütür; burası ücreti ve yakıtı bilir.
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class FuelRescue
    {
        // Bu sayılar yalnızca varsayılandır; oyunda asset'ten gelen TankerTuning geçerlidir
        public const float ApproachSeconds = 4f;
        public const float RefuelSeconds = 2f;
        public const float LeaveSeconds = 3f;

        /// <summary>Tankerin geride belirdiği ve önde kaybolduğu uzaklık (m); ikisi de ekran dışıdır.</summary>
        public const float StartDistance = 42f;
        public const float ExitDistance = 55f;

        private readonly RescueVisit _visit;

        /// <summary>Varsayılan süre ve mesafelerle kurar. O(1).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Ücret negatifse veya dolum oranı 0-1 dışındaysa.</exception>
        public FuelRescue(int price, float fillRatio)
            : this(price, fillRatio, TankerTuning.Default)
        {
        }

        /// <param name="price">Tankerin ücreti (kr).</param>
        /// <param name="fillRatio">Azami yakıtın doldurulan oranı (0..1].</param>
        /// <param name="tuning">Asset'ten gelen süreler ve mesafeler.</param>
        /// <exception cref="ArgumentOutOfRangeException">Ücret negatifse, oran 0-1 dışındaysa veya süre/mesafe pozitif değilse.</exception>
        public FuelRescue(int price, float fillRatio, in TankerTuning tuning)
        {
            if (price < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(price), price, "Tanker ücreti negatif olamaz.");
            }

            if (!(fillRatio > 0f && fillRatio <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(fillRatio), fillRatio, "Dolum oranı 0 ile 1 arasında olmalıdır.");
            }

            Price = price;
            FillRatio = fillRatio;
            _visit = new RescueVisit(
                tuning.ApproachSeconds, tuning.RefuelSeconds, tuning.LeaveSeconds, tuning.StartDistance, tuning.ExitDistance);
        }

        public int Price { get; }

        /// <summary>Azami yakıtın doldurulan oranı (0..1].</summary>
        public float FillRatio { get; }

        /// <summary>Tankerin yakınlığı (0..1): yanımızdayken 1, kaybolduğu uzaklıkta 0. Motor sesi buna göre kısılır.</summary>
        public float Proximity => _visit.Proximity;

        /// <summary>Aşama; değerleri <see cref="RescuePhase"/> ile aynıdır.</summary>
        public FuelRescuePhase Phase => (FuelRescuePhase)_visit.Phase;

        public bool IsActive => _visit.IsActive;

        /// <summary>Tanker sorulurken, yaklaşırken ve doldururken tren yerinde bekler.</summary>
        public bool HoldsShip => _visit.HoldsShip;

        /// <summary>Tankerin trene göre ileri (+) veya geri (-) uzaklığı (m); yavaşlayarak gelir, hızlanarak gider.</summary>
        public float TankerOffset => _visit.Offset;

        /// <summary>Yakıt bittiyse ve süren bir tanker yoksa teklifi açar; yalnızca açtığı çağrıda <c>true</c> döner.</summary>
        public bool TryOffer(bool isStranded) => _visit.TryOffer(isStranded);

        /// <summary>Ücreti düşer ve tankeri yola çıkarır. Teklif açık değilse veya kredi yetmezse hiçbir şey değişmez.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public bool TryAccept(CreditWallet wallet) => _visit.TryAccept(wallet, Price);

        /// <summary>Teklifi geri çevirir; açık teklif yoksa etkisizdir.</summary>
        public void Decline() => _visit.Decline();

        /// <summary>
        /// Tankeri ilerletir ve bu adımda depoya eklenecek yakıtı döndürür. Büyük adımda bile yakıt eksik kalmaz.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Parametrelerden biri negatifse.</exception>
        public float Step(float deltaTime, float maxFuel)
        {
            if (maxFuel < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxFuel), maxFuel, "Azami yakıt negatif olamaz.");
            }

            return _visit.Step(deltaTime) * FillRatio * maxFuel;
        }
    }
}
