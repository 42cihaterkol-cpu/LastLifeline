namespace Game.Simulation
{
    /// <summary>
    /// Ekrandaki telgraf mesajının durumu: ne kadar daha görüneceği, teslimat tutarı ve geri sarma sınırı. Yazıyı ve
    /// rengi ekran seçer. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Tüm işlemler O(1), 0 GC.</para>
    /// </summary>
    public sealed class TelegraphDisplay
    {
        /// <summary>Bir mesajın ekranda kaldığı süre (sn).</summary>
        public const float MessageSeconds = 4f;

        private float _secondsLeft;
        private float _rewindStartedAt;
        private int _deliveryPay;
        private int _deliveryStation;

        /// <summary>Ekranda mesaj var mı.</summary>
        public bool IsVisible => _secondsLeft > 0f;

        /// <summary>Son gösterilen mesajın önceliği.</summary>
        public SignalPriority Priority { get; private set; }

        /// <summary>Mesajı ekrana alır; önceki mesajın yerine geçer ve süresi baştan başlar.</summary>
        public void Show(in RadioSignal signal)
        {
            bool delivery = TelegraphCode.Decode(signal.MessageCode, out int amount) == TelegraphKind.Delivery;
            _deliveryPay = delivery ? amount : 0;
            _deliveryStation = signal.SenderSectorId;
            _secondsLeft = MessageSeconds;
            Priority = signal.Priority;
        }

        /// <summary>Süreyi işletir; mesajın görünmediği ekranda süre durur.</summary>
        public void Tick(bool onScreen, float deltaTime)
        {
            if (onScreen && _secondsLeft > 0f)
            {
                _secondsLeft -= deltaTime;
            }
        }

        /// <summary>Teslimat mesajının tutarını yalnızca bir kez verir; tutarlı yazı böylece bir kez kurulur.</summary>
        public bool TryTakeDelivery(out int stationId, out int pay)
        {
            stationId = _deliveryStation;
            pay = _deliveryPay;
            _deliveryPay = 0;
            return pay > 0;
        }

        /// <summary>Geri sarma başladı: ekrandaki mesajı kaldırır ve başlangıç anını saklar.</summary>
        public void BeginRewind(float now)
        {
            _secondsLeft = 0f;
            _rewindStartedAt = now;
        }

        /// <summary>Geri sarılan anın zamanı; bundan yeni mesajlar henüz yaşanmamış sayılır.</summary>
        public float RewoundTo(float rewoundSeconds) => _rewindStartedAt - rewoundSeconds;
    }
}
