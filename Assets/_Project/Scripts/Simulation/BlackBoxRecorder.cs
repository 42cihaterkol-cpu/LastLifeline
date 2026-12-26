using System;
using System.Runtime.InteropServices;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Bir kayıttaki tek vagon: durumu ve bağlı mı, hangi kopuk parçada mı olduğu. Katman: <c>Game.Simulation</c>.</summary>
    public struct BlackBoxModule
    {
        /// <summary><see cref="Slot"/> değeri: vagon ana trene bağlı.</summary>
        public const int Attached = -1;

        public ShipModuleState State;

        /// <summary>Kopuk parça yuvası; <see cref="Attached"/> = ana tren.</summary>
        public int Slot;
        public float SlotCooldown;
        public bool SlotIsDerelict;
    }

    /// <summary>
    /// Trenin tek fizik adımındaki tam görüntüsü: uçuş (konum, hız, yakıt), etapta alınan yol, olay saati (fırtına, VIP) ve
    /// tüm vagonlar (hasar, yük, süreler). Referans tutmaz. Katman: <c>Game.Simulation</c> (saf C# <c>struct</c>).
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BlackBoxFrame
    {
        /// <summary>Kayda sığan en fazla vagon (bağlı ve kopuk toplamı).</summary>
        public const int MaxModules = 32;

        public ShipFlightState Flight;
        public float VoyageProgress;
        public int ModuleCount;

        /// <summary><see cref="Events"/> doluysa <c>true</c>.</summary>
        public bool HasEvents;
        public WorldEventsState Events;

        // Dizi yerine art arda alanlar: kayıt tek parça struct kalır ve bellek ayırmaz
#pragma warning disable CS0169 // yalnızca ModulesOf üzerinden okunur
        private BlackBoxModule _m00, _m01, _m02, _m03, _m04, _m05, _m06, _m07;
        private BlackBoxModule _m08, _m09, _m10, _m11, _m12, _m13, _m14, _m15;
        private BlackBoxModule _m16, _m17, _m18, _m19, _m20, _m21, _m22, _m23;
        private BlackBoxModule _m24, _m25, _m26, _m27, _m28, _m29, _m30, _m31;
#pragma warning restore CS0169

        /// <summary>Kaydın vagon yuvaları; önce bağlılar baştan sona, sonra kopuk parçalar. O(1), 0 GC.</summary>
        public static Span<BlackBoxModule> ModulesOf(ref BlackBoxFrame frame)
            => MemoryMarshal.CreateSpan(ref frame._m00, MaxModules);
    }

    /// <summary>
    /// Zaman Pusulası kaydı (PDF adı <c>TimeCompass</c>): son 10 saniyeyi sabit kapasiteli <see cref="Deque{T}"/>
    /// içinde tutar ve en yeniden eskiye doğru trene geri yükler. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık (n = vagon ≤ 32, S = kopuk parça yuvası): <see cref="Record"/> O(n + S), <see cref="TryRewind"/>
    /// k kayıt için O(k + n² + S), <see cref="Clear"/> O(1). Alan O(500 kayıt), 4 MB altı; kurucudan sonra 0 GC.
    /// </para>
    /// </summary>
    public sealed class BlackBoxRecorder
    {
        public const int RecordsPerSecond = 50;
        public const int Seconds = 10;
        public const int Capacity = RecordsPerSecond * Seconds;

        private readonly Deque<BlackBoxFrame> _frames = new Deque<BlackBoxFrame>(Capacity);
        private BlackBoxFrame _scratch;

        /// <summary>Tutulan kayıt sayısı (en fazla <see cref="Capacity"/>). O(1).</summary>
        public int Count => _frames.Count;

        /// <summary>Geri sarılabilecek süre (sn). O(1).</summary>
        public float SecondsRecorded => _frames.Count / (float)RecordsPerSecond;

        /// <summary>
        /// Fizik adımının sonundaki durumu kaydeder; doluysa en eski kaydı ezer. O(n + S), 0 GC.
        /// </summary>
        /// <returns>
        /// Sahada <see cref="BlackBoxFrame.MaxModules"/> üzerinde vagon varsa <c>false</c>: eksik kayıt vagon
        /// kaybettireceği için eldeki kayıtlar da silinir.
        /// </returns>
        /// <param name="events">Verilirse fırtına ve VIP saati de kaydedilir.</param>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        public bool Record(ShipChain chain, in ShipFlightState flight, float voyageProgress, WorldEvents events = null)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            _scratch.HasEvents = events != null;
            if (!chain.TryCapture(ref _scratch) || (events != null && !events.TryCapture(ref _scratch.Events)))
            {
                _frames.Clear();
                return false;
            }

            _scratch.Flight = flight;
            _scratch.VoyageProgress = voyageProgress;
            _frames.PushBack(in _scratch);
            return true;
        }

        /// <summary>
        /// En yeni <paramref name="records"/> kaydı <c>TryPopBack</c> ile çıkarır ve sonuncusunu trene yükler; uçuş
        /// durumunu ve yolu çağıran uygular. Kalan kayıt azsa eldekinin en eskisine gider. O(k + n² + S), 0 GC.
        /// </summary>
        /// <param name="events">Verilirse fırtına ve VIP saati de kayıttaki ana döner.</param>
        /// <returns>Kayıt kalmadıysa <c>false</c>; hiçbir şey değişmez.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="records"/> pozitif değilse.</exception>
        public bool TryRewind(
            ShipChain chain, int records, out ShipFlightState flight, out float voyageProgress, WorldEvents events = null)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (records <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(records), records, "Kayıt sayısı pozitif olmalıdır.");
            }

            if (_frames.IsEmpty)
            {
                flight = default;
                voyageProgress = 0f;
                return false;
            }

            for (int i = Math.Min(records, _frames.Count); i > 0; i--)
            {
                _frames.TryPopBack(out _scratch);
            }

            chain.Restore(ref _scratch);
            if (events != null && _scratch.HasEvents)
            {
                events.Restore(ref _scratch.Events);
            }

            flight = _scratch.Flight;
            voyageProgress = _scratch.VoyageProgress;
            return true;
        }

        /// <summary>Tüm kayıtları siler (yeni sefer). O(1), 0 GC.</summary>
        public void Clear() => _frames.Clear();
    }

    /// <summary>Geri sarmanın neden başlayamadığı. Katman: <c>Game.Simulation</c>.</summary>
    public enum RewindBlock
    {
        None = 0,
        GameOver = 1,
        Docked = 2,
        AlreadyUsed = 3,
        TooShort = 4,
        NotEnoughCredits = 5,
    }

    /// <summary>
    /// Zaman Pusulası hakkı: sefer başına bir kullanım, ücreti cüzdandan düşer, istasyonda yenilenir.
    /// Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1), 0 GC.
    /// </summary>
    public sealed class RewindCharge
    {
        /// <summary>Varsayılan ücret; oyunda <see cref="EconomyRules.RewindPrice"/> okunur.</summary>
        public const int Price = 300;

        /// <summary>Hakkın boşa gitmemesi için gereken en az kayıt (1 sn).</summary>
        public const int MinRecords = BlackBoxRecorder.RecordsPerSecond;

        /// <param name="cost">Bir geri sarmanın ücreti (kr).</param>
        public RewindCharge(int cost = Price) => Cost = cost;

        /// <summary>Bir geri sarmanın ücreti (kr). O(1).</summary>
        public int Cost { get; }

        /// <summary>Bu seferin hakkı duruyorsa <c>true</c>. O(1).</summary>
        public bool IsReady { get; private set; } = true;

        /// <summary>İstasyona kenetlenince hakkı yeniler. O(1), 0 GC.</summary>
        public void Renew() => IsReady = true;

        /// <summary>Şu an geri sarmaya engel olan ilk neden. Hiçbir şeyi değiştirmez. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public RewindBlock Check(bool isGameOver, bool isDocked, int recordCount, CreditWallet wallet)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (isGameOver)
            {
                return RewindBlock.GameOver;
            }

            if (isDocked)
            {
                return RewindBlock.Docked;
            }

            if (!IsReady)
            {
                return RewindBlock.AlreadyUsed;
            }

            if (recordCount < MinRecords)
            {
                return RewindBlock.TooShort;
            }

            return wallet.CanAfford(Cost) ? RewindBlock.None : RewindBlock.NotEnoughCredits;
        }

        /// <summary>Engel yoksa <see cref="Cost"/> krediyi düşer ve hakkı harcar; varsa hiçbir şey değişmez. O(1), 0 GC.</summary>
        public RewindBlock TryUse(bool isGameOver, bool isDocked, int recordCount, CreditWallet wallet)
        {
            RewindBlock block = Check(isGameOver, isDocked, recordCount, wallet);
            if (block == RewindBlock.None)
            {
                wallet.TrySpend(Cost);
                IsReady = false;
            }

            return block;
        }
    }
}
