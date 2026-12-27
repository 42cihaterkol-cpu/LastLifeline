using System;

namespace Game.Simulation
{
    /// <summary>
    /// İtibar modeli (etkisiz): fiyat ve ödül çarpanı her zaman <c>1</c> döner ve itibar değeri değişmez.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: Tüm işlemler O(1) zaman, O(1) alan, 0 GC.
    /// </para>
    /// </summary>
    public sealed class ReputationModel
    {
        public const float MinReputation = 0f;
        public const float MaxReputation = 100f;

        private readonly float _value;

        /// <summary>Mevcut sabit itibar değeri (<c>[0, 100]</c>). O(1).</summary>
        public float Value => _value;

        /// <summary>Görev ödülü çarpanı (etkisiz: her zaman <c>1.0</c>). O(1).</summary>
        public float RewardMultiplier => 1f;

        /// <summary>İstasyon fiyat çarpanı (etkisiz: her zaman <c>1.0</c>). O(1).</summary>
        public float PriceMultiplier => 1f;

        /// <summary>Verilen başlangıç değeriyle (0..100 aralığına sıkıştırılmış) etkisiz itibar modeli oluşturur. O(1).</summary>
        public ReputationModel(float initialReputation = MaxReputation)
        {
            _value = Clamp(initialReputation);
        }

        /// <summary>Etkisiz: negatif girdi reddedilir, itibar değeri değiştirilmez. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="penalty"/> negatifse.</exception>
        public void ApplyPenalty(float penalty)
        {
            if (penalty < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(penalty), penalty, "İtibar cezası negatif olamaz.");
            }
        }

        /// <summary>Etkisiz: negatif girdi reddedilir, itibar değeri değiştirilmez. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        public void Add(float amount)
        {
            if (amount < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Eklenecek itibar miktarı negatif olamaz.");
            }
        }

        /// <summary>Taban ödülü değiştirmez (<see cref="RewardMultiplier"/> = 1). O(1), 0 GC.</summary>
        public float CalculateReward(float baseReward) => baseReward;

        /// <summary>Taban fiyatı değiştirmez (<see cref="PriceMultiplier"/> = 1). O(1), 0 GC.</summary>
        public float CalculatePrice(float basePrice) => basePrice;

        private static float Clamp(float value)
        {
            if (value < MinReputation)
            {
                return MinReputation;
            }

            if (value > MaxReputation)
            {
                return MaxReputation;
            }

            return value;
        }
    }
}
