using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyuncunun koloni itibarını (<c>[0, 100]</c>) ve buna bağlı görev ödülü / istasyon fiyat
    /// çarpanlarını yöneten saf C# model. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Çarpanlar:
    /// <list type="bullet">
    /// <item><see cref="RewardMultiplier"/>: <c>0.75 + 0.5 * (Value / 100)</c> (<c>[0.75, 1.25]</c>).</item>
    /// <item><see cref="PriceMultiplier"/>: <c>1.5 - 0.5 * (Value / 100)</c> (<c>[1.5, 1.0]</c>; düşük itibar zam yapar).</item>
    /// </list>
    /// </para>
    /// <para>
    /// Karmaşıklık: Tüm işlemler O(1) zaman, O(1) alan, 0 GC.
    /// </para>
    /// </summary>
    public sealed class ReputationModel
    {
        public const float MinReputation = 0f;
        public const float MaxReputation = 100f;

        private float _value;

        /// <summary>Mevcut itibar değeri (<c>[0, 100]</c>). O(1).</summary>
        public float Value => _value;

        /// <summary>Görev ödülü çarpanı (<c>0.75 .. 1.25</c>). O(1).</summary>
        public float RewardMultiplier => 0.75f + (0.5f * (_value / MaxReputation));

        /// <summary>İstasyon yakıt/yedek parça fiyat çarpanı (<c>1.5 .. 1.0</c>; düşük itibar zam uygular). O(1).</summary>
        public float PriceMultiplier => 1.5f - (0.5f * (_value / MaxReputation));

        /// <summary>Verilen başlangıç değeriyle (0..100 aralığına sıkıştırılmış) itibar modeli oluşturur. O(1).</summary>
        public ReputationModel(float initialReputation = MaxReputation)
        {
            _value = Clamp(initialReputation);
        }

        /// <summary>İtibardan ceza düşer; sonuç <c>0</c>'ın altına inmez. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="penalty"/> negatifse.</exception>
        public void ApplyPenalty(float penalty)
        {
            if (penalty < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(penalty), penalty, "İtibar cezası negatif olamaz.");
            }

            _value = Clamp(_value - penalty);
        }

        /// <summary>İtibara puan ekler; sonuç <c>100</c>'ü aşmaz. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        public void Add(float amount)
        {
            if (amount < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Eklenecek itibar miktarı negatif olamaz.");
            }

            _value = Clamp(_value + amount);
        }

        /// <summary>Taban ödülü mevcut <see cref="RewardMultiplier"/> ile ölçekler. O(1), 0 GC.</summary>
        public float CalculateReward(float baseReward) => baseReward * RewardMultiplier;

        /// <summary>Taban istasyon fiyatını mevcut <see cref="PriceMultiplier"/> ile ölçekler. O(1), 0 GC.</summary>
        public float CalculatePrice(float basePrice) => basePrice * PriceMultiplier;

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
