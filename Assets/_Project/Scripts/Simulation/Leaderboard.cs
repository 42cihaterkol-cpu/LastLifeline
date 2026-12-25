using System;
using System.Collections.Generic;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Liderlik tablosunun tek satırı (<c>struct</c>). Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public readonly struct LeaderboardEntry
    {
        /// <summary>Oyuncunun satırındaki <see cref="CaptainId"/>.</summary>
        public const int PlayerId = 0;

        public readonly int CaptainId;

        /// <summary>Kazanç (kredi).</summary>
        public readonly int Earnings;

        public LeaderboardEntry(int captainId, int earnings)
        {
            CaptainId = captainId;
            Earnings = earnings;
        }

        public bool IsPlayer => CaptainId == PlayerId;
    }

    /// <summary>
    /// 10.000+ satırlık liderlik tablosu: rakipler sabit tohumla üretilir, satırlar kazanca göre
    /// <see cref="HybridQuickSort"/> ile büyükten küçüğe sıralanır. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık (n = satır): kurucu ve <see cref="SetPlayerEarnings"/> ortalama O(n log n), <see cref="PlayerRank"/>
    /// ve satır okuma O(1), <see cref="GetName"/> O(1). Alan O(n); bellek yalnızca kurucuda ayrılır, sıralama 0 GC.
    /// </para>
    /// <para>
    /// Hızlı sıralama kararlı değildir; eşit kazançta sıra kaptan kimliğine göre belirlendiği için sonuç hep aynıdır
    /// (oyuncu eşitlikte öndedir).
    /// </para>
    /// </summary>
    public sealed class Leaderboard
    {
        public const int DefaultRivalCount = 10000;
        public const uint DefaultSeed = 20261225u;

        /// <summary>Rakiplerin ulaşabileceği en yüksek kazanç.</summary>
        public const int MaxRivalEarnings = 25000;

        private static readonly string[] FirstNames =
        {
            "Deniz", "Mira", "Kaan", "Selin", "Baran", "Lara", "Poyraz", "Defne",
            "Atlas", "Rüya", "Toprak", "Nova", "Ural", "Ece", "Doruk", "Yaren",
            "Orion", "Asya", "Tuna", "Lina", "Bora", "Vera", "Ekin",
        };

        private static readonly string[] LastNames =
        {
            "Yıldıztozu", "Karadelik", "Kuyruklu", "Göktaşı", "Yörünge", "Bulutsu", "Güneşyeli", "Uzakyol",
            "Demirkanat", "Aykıran", "Işıkhızı", "Boşlukçu", "Kervancı", "Gezgin", "Samanyolu", "Tutulma",
            "Sonsefer", "Sessizmotor", "Buzhalka", "Kızılgezer", "Mavinokta", "Tozbulut", "Uzunmenzil", "Derinuzay",
            "Fırtınakıran", "Yalnızmekik", "Parlakiz", "Yükçeken", "Sondurak",
        };

        private readonly LeaderboardEntry[] _rows;
        private int _playerIndex;

        /// <summary>Rakipleri sabit tohumla üretir, oyuncuyu 0 kazançla ekler ve sıralar. Ortalama O(n log n).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="rivalCount"/> negatifse.</exception>
        public Leaderboard(int rivalCount = DefaultRivalCount, uint seed = DefaultSeed)
        {
            if (rivalCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rivalCount), rivalCount, "Rakip sayısı negatif olamaz.");
            }

            _rows = new LeaderboardEntry[rivalCount + 1];
            _rows[0] = new LeaderboardEntry(LeaderboardEntry.PlayerId, 0);
            var rng = new XorShift32(seed);
            for (int i = 1; i <= rivalCount; i++)
            {
                // Küp eğrisi: çoğu kaptan düşük, azı yüksek kazançlı
                float roll = rng.NextFloat01();
                _rows[i] = new LeaderboardEntry(i, (int)(roll * roll * roll * MaxRivalEarnings));
            }

            Sort();
        }

        /// <summary>Oyuncu dahil satır sayısı. O(1).</summary>
        public int Count => _rows.Length;

        /// <summary>Sıralı satır; <paramref name="index"/> 0 birincidir. O(1).</summary>
        public LeaderboardEntry this[int index] => _rows[index];

        /// <summary>Oyuncunun 1 tabanlı sırası. O(1).</summary>
        public int PlayerRank => _playerIndex + 1;

        public int PlayerEarnings => _rows[_playerIndex].Earnings;

        /// <summary>Oyuncunun kazancını günceller; değiştiyse tabloyu yeniden sıralar. Ortalama O(n log n), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="earnings"/> negatifse.</exception>
        public void SetPlayerEarnings(int earnings)
        {
            if (earnings < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(earnings), earnings, "Kazanç negatif olamaz.");
            }

            if (earnings == PlayerEarnings)
            {
                return;
            }

            _rows[_playerIndex] = new LeaderboardEntry(LeaderboardEntry.PlayerId, earnings);
            Sort();
        }

        /// <summary>Rakibin kimliğinden türetilen uydurma adı; her açılışta aynıdır. O(1), yeni yazı kurar.</summary>
        public static string GetName(int captainId)
        {
            if (captainId == LeaderboardEntry.PlayerId)
            {
                return "SEN";
            }

            // 23 ve 29 aralarında asal: ilk 667 kaptanın adı birbirinden farklıdır
            return FirstNames[captainId % FirstNames.Length] + " " + LastNames[captainId % LastNames.Length];
        }

        private void Sort()
        {
            HybridQuickSort.Sort(_rows, _rows.Length, EarningsDescending.Instance);
            for (int i = 0; i < _rows.Length; i++)
            {
                if (_rows[i].IsPlayer)
                {
                    _playerIndex = i;
                    return;
                }
            }
        }

        private sealed class EarningsDescending : IComparer<LeaderboardEntry>
        {
            public static readonly EarningsDescending Instance = new EarningsDescending();

            public int Compare(LeaderboardEntry x, LeaderboardEntry y)
            {
                int order = y.Earnings.CompareTo(x.Earnings);
                return order != 0 ? order : x.CaptainId.CompareTo(y.CaptainId);
            }
        }
    }
}
