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

        private readonly TankerTuning _tuning;
        private float _elapsed;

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
            if (!(tuning.ApproachSeconds > 0f && tuning.RefuelSeconds > 0f && tuning.LeaveSeconds > 0f
                && tuning.StartDistance > 0f && tuning.ExitDistance > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "Tankerin süreleri ve mesafeleri pozitif olmalıdır.");
            }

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
            _tuning = tuning;
        }

        public int Price { get; }

        /// <summary>Azami yakıtın doldurulan oranı (0..1].</summary>
        public float FillRatio { get; }

        /// <summary>Tankerin yakınlığı (0..1): yanımızdayken 1, kaybolduğu uzaklıkta 0. Motor sesi buna göre kısılır.</summary>
        public float Proximity => 1f - Math.Clamp(Math.Abs(TankerOffset) / _tuning.ExitDistance, 0f, 1f);

        public FuelRescuePhase Phase { get; private set; }

        public bool IsActive => Phase != FuelRescuePhase.None;

        /// <summary>Tanker sorulurken, yaklaşırken ve doldururken tren yerinde bekler.</summary>
        public bool HoldsShip => Phase != FuelRescuePhase.None && Phase != FuelRescuePhase.Leaving;

        /// <summary>Tankerin trene göre ileri (+) veya geri (-) uzaklığı (m); yavaşlayarak gelir, hızlanarak gider.</summary>
        public float TankerOffset
        {
            get
            {
                switch (Phase)
                {
                    case FuelRescuePhase.Approaching:
                        float left = 1f - (_elapsed / _tuning.ApproachSeconds);
                        return -_tuning.StartDistance * left * left;
                    case FuelRescuePhase.Leaving:
                        float gone = _elapsed / _tuning.LeaveSeconds;
                        return _tuning.ExitDistance * gone * gone;
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>Yakıt bittiyse ve süren bir tanker yoksa teklifi açar; yalnızca açtığı çağrıda <c>true</c> döner.</summary>
        public bool TryOffer(bool isStranded)
        {
            if (!isStranded || IsActive)
            {
                return false;
            }

            Phase = FuelRescuePhase.Offer;
            return true;
        }

        /// <summary>Ücreti düşer ve tankeri yola çıkarır. Teklif açık değilse veya kredi yetmezse hiçbir şey değişmez.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public bool TryAccept(CreditWallet wallet)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (Phase != FuelRescuePhase.Offer || !wallet.TrySpend(Price))
            {
                return false;
            }

            Phase = FuelRescuePhase.Approaching;
            _elapsed = 0f;
            return true;
        }

        /// <summary>Teklifi geri çevirir; açık teklif yoksa etkisizdir.</summary>
        public void Decline()
        {
            if (Phase == FuelRescuePhase.Offer)
            {
                Phase = FuelRescuePhase.None;
            }
        }

        /// <summary>
        /// Tankeri ilerletir ve bu adımda depoya eklenecek yakıtı döndürür. Büyük adımda bile yakıt eksik kalmaz.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Parametrelerden biri negatifse.</exception>
        public float Step(float deltaTime, float maxFuel)
        {
            if (deltaTime < 0f || maxFuel < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), "Süre ve azami yakıt negatif olamaz.");
            }

            if (Phase == FuelRescuePhase.None || Phase == FuelRescuePhase.Offer)
            {
                return 0f;
            }

            _elapsed += deltaTime;
            if (Phase == FuelRescuePhase.Approaching)
            {
                if (_elapsed < _tuning.ApproachSeconds)
                {
                    return 0f;
                }

                deltaTime = _elapsed -= _tuning.ApproachSeconds;
                Phase = FuelRescuePhase.Refueling;
            }

            float fuel = 0f;
            if (Phase == FuelRescuePhase.Refueling)
            {
                float before = _elapsed - deltaTime;
                fuel = (Math.Min(_elapsed, _tuning.RefuelSeconds) - before) / _tuning.RefuelSeconds * FillRatio * maxFuel;
                if (_elapsed < _tuning.RefuelSeconds)
                {
                    return fuel;
                }

                _elapsed -= _tuning.RefuelSeconds;
                Phase = FuelRescuePhase.Leaving;
            }

            if (_elapsed >= _tuning.LeaveSeconds)
            {
                Phase = FuelRescuePhase.None;
                _elapsed = 0f;
            }

            return fuel;
        }
    }
}
