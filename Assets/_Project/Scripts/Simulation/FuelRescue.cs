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

        /// <summary>Yakıt verildi; sefer sürerken tanker uzaklaşıyor.</summary>
        Leaving = 4,
    }

    /// <summary>Tankerden alınabilecek yakıt. Katman: <c>Game.Simulation</c>.</summary>
    public enum TankerOption
    {
        /// <summary>Eksik yakıtın tamamı; ücreti eksik yakıta göre değişir.</summary>
        FullTank = 0,

        /// <summary>Sabit ücretli, sabit miktarlı acil paket.</summary>
        EmergencyPack = 1,

        /// <summary>Parası hiçbir seçeneğe yetmeyen oyuncuya, kalan parasına verilen az yakıt.</summary>
        BrokeHelp = 2,
    }

    /// <summary>
    /// Seferde yakıt bitince çağrılan ücretli yakıt tankerinin kuralı: iki seçenekli teklif, ödeme, yaklaşma, dolum ve ayrılma.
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
        private readonly TankerPricing _pricing;
        private readonly float _brokeFuel;
        private readonly float _hoseSeconds;
        private readonly float _workSeconds;
        private float _orderedFuel;
        private float _workDone;

        /// <param name="pricing">Asset'ten gelen ücretler ve paket miktarı.</param>
        /// <param name="tuning">Asset'ten gelen süreler ve mesafeler.</param>
        /// <param name="brokeFuel">Parası yetmeyen oyuncuya verilen yakıt; 0 ise yardım yoktur.</param>
        /// <param name="hoseSeconds">Borunun bağlanması ve ayrılması için dolumdan önce ve sonra geçen süre (sn).</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Ücretlerden biri negatifse veya paket yakıtı, süre ya da mesafe pozitif değilse.
        /// </exception>
        public FuelRescue(in TankerPricing pricing, in TankerTuning tuning, float brokeFuel = 0f, float hoseSeconds = 0f)
        {
            if (!(hoseSeconds >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(hoseSeconds), hoseSeconds, "Boru süresi negatif olamaz.");
            }

            if (!(brokeFuel >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(brokeFuel), brokeFuel, "Yardım yakıtı negatif olamaz.");
            }

            if (pricing.PackPrice < 0 || !(pricing.FillPricePerUnit >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(pricing), "Tanker ücretleri negatif olamaz.");
            }

            if (!(pricing.PackFuel > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(pricing), "Acil paketin yakıtı pozitif olmalıdır.");
            }

            _pricing = pricing;
            _brokeFuel = brokeFuel;
            _hoseSeconds = hoseSeconds;
            _workSeconds = tuning.RefuelSeconds + (2f * hoseSeconds);
            _visit = new RescueVisit(
                tuning.ApproachSeconds, _workSeconds, tuning.LeaveSeconds, tuning.StartDistance, tuning.ExitDistance);
        }

        /// <summary>Teklif açıldığında depoda eksik olan yakıt; ücret ve miktar buna göre sabitlenir.</summary>
        public float MissingFuel { get; private set; }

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
        /// <param name="isStranded">Tren seferde yakıtsız mı.</param>
        /// <param name="missingFuel">Deponun dolması için gereken yakıt.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="missingFuel"/> negatifse.</exception>
        public bool TryOffer(bool isStranded, float missingFuel)
        {
            if (!(missingFuel >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(missingFuel), missingFuel, "Eksik yakıt negatif olamaz.");
            }

            if (!_visit.TryOffer(isStranded))
            {
                return false;
            }

            MissingFuel = missingFuel;
            return true;
        }

        /// <summary>Seçenek bu teklifte sunuluyor mu: acil paket yalnızca eksik yakıt paketten fazlaysa görünür.</summary>
        public bool IsOffered(TankerOption option)
            => option == TankerOption.FullTank || (option == TankerOption.EmergencyPack && MissingFuel > _pricing.PackFuel);

        /// <summary>Oyuncunun parası sunulan hiçbir seçeneğe yetmiyor ve tanker yine de yardım ediyor mu.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public bool HelpsWhenBroke(CreditWallet wallet)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            return _brokeFuel > 0f && !wallet.CanAfford(PriceOf(TankerOption.FullTank))
                && !(IsOffered(TankerOption.EmergencyPack) && wallet.CanAfford(PriceOf(TankerOption.EmergencyPack)));
        }

        /// <summary>Seçenekle depoya girecek yakıt.</summary>
        public float FuelOf(TankerOption option) => option switch
        {
            TankerOption.EmergencyPack => _pricing.PackFuel,
            TankerOption.BrokeHelp => Math.Min(_brokeFuel, MissingFuel),
            _ => MissingFuel,
        };

        /// <summary>Seçeneğin ücreti (kr); depoyu doldurmanın küsuratı yukarı yuvarlanır. Yardımın sabit ücreti yoktur, kalan para alınır.</summary>
        public int PriceOf(TankerOption option)
            => option == TankerOption.EmergencyPack ? _pricing.PackPrice : FillPrice(MissingFuel);

        /// <summary>Verilen eksik yakıtı tamamlamanın ücreti (kr).</summary>
        public int FillPrice(float missingFuel) => (int)MathF.Ceiling(missingFuel * _pricing.FillPricePerUnit);

        /// <summary>Seçeneğin ücretini düşer ve tankeri yola çıkarır. Teklif açık değilse, seçenek sunulmuyorsa veya kredi
        /// yetmezse hiçbir şey değişmez.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public bool TryAccept(CreditWallet wallet, TankerOption option)
        {
            bool isHelp = option == TankerOption.BrokeHelp;
            if (isHelp ? !HelpsWhenBroke(wallet) : !IsOffered(option))
            {
                return false;
            }

            if (!_visit.TryAccept(wallet, isHelp ? wallet.Balance : PriceOf(option)))
            {
                return false;
            }

            _orderedFuel = FuelOf(option);
            _workDone = 0f;
            return true;
        }

        /// <summary>Teklifi geri çevirir; açık teklif yoksa etkisizdir.</summary>
        public void Decline() => _visit.Decline();

        /// <summary>
        /// Tankeri ilerletir ve bu adımda depoya eklenecek yakıtı döndürür. Büyük adımda bile yakıt eksik kalmaz.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public float Step(float deltaTime)
        {
            float before = Poured;
            _workDone += _visit.Step(deltaTime);
            if (_visit.Phase == RescuePhase.Leaving || _visit.Phase == RescuePhase.None)
            {
                _workDone = 1f;
            }

            return (Poured - before) * _orderedFuel;
        }

        /// <summary>Boru kokpite ne kadar uzandı: 0 toplu, 1 bağlı.</summary>
        public float HoseExtension
        {
            get
            {
                if (_visit.Phase != RescuePhase.Working)
                {
                    return 0f;
                }

                float time = _workDone * _workSeconds;
                return _hoseSeconds <= 0f ? 1f : Math.Clamp(Math.Min(time, _workSeconds - time) / _hoseSeconds, 0f, 1f);
            }
        }

        /// <summary>Boru bağlı mı; yakıt yalnızca o zaman dolar.</summary>
        public bool IsHoseConnected => HoseExtension >= 1f;

        /// <summary>Siparişin bugüne kadar depoya giren payı (0..1).</summary>
        private float Poured
            => Math.Clamp(((_workDone * _workSeconds) - _hoseSeconds) / (_workSeconds - (2f * _hoseSeconds)), 0f, 1f);
    }
}
