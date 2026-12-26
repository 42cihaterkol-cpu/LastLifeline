namespace Game.Simulation
{
    /// <summary>İki kez tıklama isteyen istasyon işlemleri.</summary>
    public enum ConfirmKind
    {
        Sell = 0,
        Scrap = 1,

        /// <summary>Yükü hedefi olmayan istasyonda bırakma.</summary>
        Drop = 2,

        /// <summary>Kilitli istasyonun hattını satın alma; kimlik vagon değil istasyon numarasıdır.</summary>
        BuyTrack = 3,
    }

    /// <summary>Düğmeye basınca yapılacak şey.</summary>
    public enum ConfirmStep
    {
        /// <summary>İlk tıklama: ikinci tıklama beklenir.</summary>
        Wait = 0,

        /// <summary>Süresinde gelen ikinci tıklama: işlem yapılır.</summary>
        Execute = 1,

        /// <summary>Vagon yüklü: işlem yapılmaz, oyuncuya pencerede sorulur.</summary>
        Ask = 2,
    }

    /// <summary>
    /// Satış, hurda ve yük bırakma onayı: aynı düğmeye <see cref="Seconds"/> içinde ikinci kez basılmalıdır. Aynı anda tek onay
    /// bekler; başka vagon veya başka işlem seçilince öncekinin yerini alır. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public sealed class ConfirmTimer
    {
        /// <summary>İkinci tıklama için tanınan süre (sn).</summary>
        public const float Seconds = 4f;

        private const int NoModule = -1;

        private int _moduleId = NoModule;
        private ConfirmKind _kind;
        private float _until;

        public bool IsWaiting => _moduleId != NoModule;

        /// <summary>Bu vagonun bu işlemi ikinci tıklamayı bekliyorsa <c>true</c>.</summary>
        public bool IsArmed(int moduleId, ConfirmKind kind) => IsWaiting && _moduleId == moduleId && _kind == kind;

        /// <summary>Bekleyen onayın süresi dolduysa <c>true</c>.</summary>
        public bool HasExpired(float now) => IsWaiting && now > _until;

        /// <summary>Satış veya hurda düğmesine basıldı; yüklü vagonda iki tıklama yetmez, pencerede sorulur.</summary>
        /// <param name="moduleId">Vagonun kimliği.</param>
        /// <param name="kind">Basılan düğme.</param>
        /// <param name="isLoaded">Vagonda yük veya yolcu varsa <c>true</c>.</param>
        /// <param name="now">Şimdiki zaman (sn).</param>
        public ConfirmStep PressTrade(int moduleId, ConfirmKind kind, bool isLoaded, float now)
        {
            if (isLoaded)
            {
                Clear();
                return ConfirmStep.Ask;
            }

            return Press(moduleId, kind, now);
        }

        /// <summary>İki tıklamalı bir düğmeye basıldı.</summary>
        public ConfirmStep Press(int moduleId, ConfirmKind kind, float now)
        {
            if (IsArmed(moduleId, kind))
            {
                Clear();
                return ConfirmStep.Execute;
            }

            _moduleId = moduleId;
            _kind = kind;
            _until = now + Seconds;
            return ConfirmStep.Wait;
        }

        /// <summary>Bekleyen onayı iptal eder.</summary>
        public void Clear() => _moduleId = NoModule;
    }
}
