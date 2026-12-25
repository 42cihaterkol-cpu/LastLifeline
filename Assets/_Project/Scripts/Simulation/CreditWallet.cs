using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyuncunun tam sayı kredi bakiyesini yöneten saf C# cüzdan modeli.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Bakiye asla negatife inmez; yetersiz bakiyede <see cref="TrySpend"/> <c>false</c> döner
    /// ve bakiye değişmez.
    /// </para>
    /// <para>
    /// Karmaşıklık: Tüm işlemler O(1) zaman, O(1) alan, 0 GC.
    /// </para>
    /// </summary>
    public sealed class CreditWallet
    {
        public const int DefaultStartingCredits = 1000;

        private int _balance;
        private int _cargoEarnings;

        /// <summary>Mevcut tam sayı kredi bakiyesi (<c>&gt;= 0</c>). O(1).</summary>
        public int Balance => _balance;

        /// <summary>Bu oyunda yük ve yolcudan kazanılan toplam kredi; harcama düşürmez, vagon satışı sayılmaz. O(1).</summary>
        public int CargoEarnings => _cargoEarnings;

        /// <summary>Verilen başlangıç bakiyesiyle cüzdan oluşturur (varsayılan 1000). O(1).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="initialBalance"/> negatifse.</exception>
        public CreditWallet(int initialBalance = DefaultStartingCredits)
        {
            if (initialBalance < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialBalance), initialBalance, "Başlangıç kredisi negatif olamaz.");
            }

            _balance = initialBalance;
        }

        /// <summary>Belirtilen tutarı karşılayacak bakiye varsa <c>true</c> döner. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        public bool CanAfford(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Tutar negatif olamaz.");
            }

            return _balance >= amount;
        }

        /// <summary>
        /// Bakiye yeterliyse <paramref name="amount"/> kadar kredi düşer ve <c>true</c> döner;
        /// yetersizse bakiye değişmeden <c>false</c> döner. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        public bool TrySpend(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Harcama tutarı negatif olamaz.");
            }

            if (amount > _balance)
            {
                return false;
            }

            _balance -= amount;
            return true;
        }

        /// <summary>Cüzdana <paramref name="amount"/> kadar kredi ekler. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        public void Earn(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Kazanılan kredi negatif olamaz.");
            }

            _balance += amount;
        }

        /// <summary>Yük ücretini cüzdana ekler ve <see cref="CargoEarnings"/> toplamına yazar. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        public void EarnFromCargo(int amount)
        {
            Earn(amount);
            _cargoEarnings += amount;
        }
    }
}
