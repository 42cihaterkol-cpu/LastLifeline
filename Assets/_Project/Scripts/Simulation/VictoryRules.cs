using System;

namespace Game.Simulation
{
    /// <summary>Oyuncunun görevleri; hepsi bitince oyun kazanılır. Katman: <c>Game.Simulation</c>.</summary>
    public enum Mission
    {
        /// <summary>Kilitli istasyonlara ilk kez varmak.</summary>
        OpenStations = 0,

        /// <summary>Farklı istasyonlara yük teslim etmek.</summary>
        ServeStations = 1,

        /// <summary>Teslimatlardan kredi kazanmak.</summary>
        EarnCredits = 2,

        /// <summary>Yolda bulunan enkazları trene bağlı olarak istasyona ulaştırmak.</summary>
        DeliverWrecks = 3,
    }

    /// <summary>
    /// Oyunun görevleri ve kazanma hedefi: açılan kilitli istasyonlar, teslimat yapılan farklı istasyonlar,
    /// teslimat kazancı ve ulaştırılan enkazlar.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Yalnızca hedef istasyonda ücreti ödenen yük teslimat sayılır; yarı yolda bırakılan yük sayılmaz.
    /// Tüm işlemler O(1) zaman ve alan, 0 GC (istasyonlar tek bir <c>ulong</c> içinde bit olarak tutulur).
    /// </para>
    /// </summary>
    public sealed class VictoryRules
    {
        /// <summary>Verilebilecek en büyük istasyon kimliği.</summary>
        public const int MaxStationId = 63;

        /// <summary><see cref="Mission"/> değerlerinin sayısı.</summary>
        public const int MissionCount = 4;

        private ulong _visited;

        /// <summary>Hedefi kurar. O(1).</summary>
        /// <param name="requiredStations">Teslimat yapılması gereken farklı istasyon sayısı.</param>
        /// <param name="requiredEarnings">Teslimatlardan kazanılması gereken kredi.</param>
        /// <param name="requiredOpenings">Açılması gereken kilitli istasyon sayısı; 0 ise bu görev baştan bitmiştir.</param>
        /// <param name="requiredWrecks">İstasyona ulaştırılması gereken enkaz sayısı; 0 ise bu görev baştan bitmiştir.</param>
        /// <exception cref="ArgumentOutOfRangeException">Sayılardan biri aralık dışındaysa.</exception>
        public VictoryRules(int requiredStations, int requiredEarnings, int requiredOpenings = 0, int requiredWrecks = 0)
        {
            if (requiredStations <= 0 || requiredStations > MaxStationId)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(requiredStations), requiredStations, "İstasyon hedefi 1 ile 63 arasında olmalıdır.");
            }

            if (requiredEarnings <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredEarnings), requiredEarnings, "Kazanç hedefi pozitif olmalıdır.");
            }

            if (requiredOpenings < 0 || requiredOpenings > MaxStationId)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(requiredOpenings), requiredOpenings, "Açılacak istasyon sayısı 0 ile 63 arasında olmalıdır.");
            }

            if (requiredWrecks < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredWrecks), requiredWrecks, "Enkaz hedefi negatif olamaz.");
            }

            RequiredWrecks = requiredWrecks;
            RequiredOpenings = requiredOpenings;
            RequiredStations = requiredStations;
            RequiredEarnings = requiredEarnings;
        }

        public int RequiredOpenings { get; }

        public int RequiredStations { get; }

        public int RequiredEarnings { get; }

        public int RequiredWrecks { get; }

        /// <summary>İlk kez varılıp açılan kilitli istasyon sayısı.</summary>
        public int StationsOpened { get; private set; }

        /// <summary>En az bir teslimat yapılan farklı istasyon sayısı.</summary>
        public int StationsServed { get; private set; }

        /// <summary>Teslimatlardan kazanılan toplam kredi.</summary>
        public int Earnings { get; private set; }

        /// <summary>İstasyona ulaştırılan enkaz sayısı.</summary>
        public int WrecksDelivered { get; private set; }

        /// <summary>Görevlerin hepsi bittiyse <c>true</c>.</summary>
        public bool IsComplete => IsDone(Mission.OpenStations) && IsDone(Mission.ServeStations) && IsDone(Mission.EarnCredits)
            && IsDone(Mission.DeliverWrecks);

        /// <summary>Görevin şu anki değeri; hedefi aşabilir. O(1), 0 GC.</summary>
        public int ProgressOf(Mission mission) => mission switch
        {
            Mission.OpenStations => StationsOpened,
            Mission.ServeStations => StationsServed,
            Mission.DeliverWrecks => WrecksDelivered,
            _ => Earnings,
        };

        /// <summary>Görevin hedefi. O(1), 0 GC.</summary>
        public int TargetOf(Mission mission) => mission switch
        {
            Mission.OpenStations => RequiredOpenings,
            Mission.ServeStations => RequiredStations,
            Mission.DeliverWrecks => RequiredWrecks,
            _ => RequiredEarnings,
        };

        /// <summary>Dört görevin ortalama ilerlemesi (0..1); hedefi 0 olan görev sayılmaz. O(1), 0 GC.</summary>
        public float AverageProgress
        {
            get
            {
                float sum = 0f;
                int counted = 0;
                for (int i = 0; i < MissionCount; i++)
                {
                    int target = TargetOf((Mission)i);
                    if (target > 0)
                    {
                        sum += Math.Min(1f, ProgressOf((Mission)i) / (float)target);
                        counted++;
                    }
                }

                return sum / counted;
            }
        }

        /// <summary>Görev bitti mi. O(1), 0 GC.</summary>
        public bool IsDone(Mission mission) => ProgressOf(mission) >= TargetOf(mission);

        /// <summary>Kilitli bir istasyonun ilk varışta açıldığını işler; her istasyon için bir kez çağrılır. O(1), 0 GC.</summary>
        /// <returns>Yalnızca son görevi bitiren açılışta <c>true</c>.</returns>
        public bool RecordOpening()
        {
            bool wasComplete = IsComplete;
            StationsOpened++;
            return !wasComplete && IsComplete;
        }

        /// <summary>Trene bağlı bir enkazın istasyona ulaştığını işler. O(1), 0 GC.</summary>
        /// <returns>Yalnızca son görevi bitiren enkazda <c>true</c>.</returns>
        public bool RecordWreck()
        {
            bool wasComplete = IsComplete;
            WrecksDelivered++;
            return !wasComplete && IsComplete;
        }

        /// <summary>Teslimatı işler. Ücretsiz (0 kr) teslimat hedefe sayılmaz. O(1), 0 GC.</summary>
        /// <returns>Yalnızca hedefi dolduran teslimatta <c>true</c>; sonraki teslimatlarda yine <c>false</c>.</returns>
        /// <exception cref="ArgumentOutOfRangeException">İstasyon kimliği 1..63 dışındaysa veya ücret negatifse.</exception>
        public bool RecordDelivery(int stationId, int pay)
        {
            if (stationId < 1 || stationId > MaxStationId)
            {
                throw new ArgumentOutOfRangeException(nameof(stationId), stationId, "Geçersiz istasyon kimliği.");
            }

            if (pay < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pay), pay, "Teslim ücreti negatif olamaz.");
            }

            if (pay == 0)
            {
                return false;
            }

            bool wasComplete = IsComplete;
            ulong bit = 1UL << stationId;
            if ((_visited & bit) == 0)
            {
                _visited |= bit;
                StationsServed++;
            }

            Earnings += pay;
            return !wasComplete && IsComplete;
        }
    }
}
