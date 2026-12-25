using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyunun kazanma hedefi: yeterli sayıda farklı istasyona teslimat ve teslimatlardan yeterli kazanç.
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

        private ulong _visited;

        /// <summary>Hedefi kurar. O(1).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Sayılardan biri pozitif değilse veya istasyon sayısı çok büyükse.</exception>
        public VictoryRules(int requiredStations, int requiredEarnings)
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

            RequiredStations = requiredStations;
            RequiredEarnings = requiredEarnings;
        }

        public int RequiredStations { get; }

        public int RequiredEarnings { get; }

        /// <summary>En az bir teslimat yapılan farklı istasyon sayısı.</summary>
        public int StationsServed { get; private set; }

        /// <summary>Teslimatlardan kazanılan toplam kredi.</summary>
        public int Earnings { get; private set; }

        /// <summary>İki hedef de dolduysa <c>true</c>.</summary>
        public bool IsComplete => StationsServed >= RequiredStations && Earnings >= RequiredEarnings;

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
