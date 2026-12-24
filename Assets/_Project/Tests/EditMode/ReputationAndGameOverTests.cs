using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="ReputationModel"/> çarpan uç değerleri,
    /// sınırlama (clamp), geçersiz argümanlar, <see cref="GameOverRules.IsStranded"/> dört durumu
    /// ve Zero-GC testleri.
    /// </summary>
    public class ReputationAndGameOverTests
    {
        // ------------------------------------------------------------------ ReputationModel

        [Test]
        public void ReputationModel_AtZero_HasMinimumRewardAndMaximumPriceMultipliers()
        {
            var rep = new ReputationModel(0f);

            Assert.That(rep.Value, Is.EqualTo(0f));
            Assert.That(rep.RewardMultiplier, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(rep.PriceMultiplier, Is.EqualTo(1.50f).Within(0.0001f));
            Assert.That(rep.CalculateReward(400f), Is.EqualTo(300f).Within(0.001f));
            Assert.That(rep.CalculatePrice(100f), Is.EqualTo(150f).Within(0.001f));
        }

        [Test]
        public void ReputationModel_AtHundred_HasMaximumRewardAndBasePriceMultipliers()
        {
            var rep = new ReputationModel(100f);

            Assert.That(rep.Value, Is.EqualTo(100f));
            Assert.That(rep.RewardMultiplier, Is.EqualTo(1.25f).Within(0.0001f));
            Assert.That(rep.PriceMultiplier, Is.EqualTo(1.00f).Within(0.0001f));
            Assert.That(rep.CalculateReward(400f), Is.EqualTo(500f).Within(0.001f));
            Assert.That(rep.CalculatePrice(100f), Is.EqualTo(100f).Within(0.001f));
        }

        [Test]
        public void ReputationModel_AtFifty_InterpolatesLinearly()
        {
            var rep = new ReputationModel(50f);

            Assert.That(rep.RewardMultiplier, Is.EqualTo(1.00f).Within(0.0001f));
            Assert.That(rep.PriceMultiplier, Is.EqualTo(1.25f).Within(0.0001f));
        }

        [Test]
        public void ReputationModel_ClampsConstructorPenaltyAndAdd()
        {
            var low = new ReputationModel(-25f);
            Assert.That(low.Value, Is.EqualTo(0f));

            var high = new ReputationModel(150f);
            Assert.That(high.Value, Is.EqualTo(100f));

            high.ApplyPenalty(130f);
            Assert.That(high.Value, Is.EqualTo(0f));

            high.Add(40f);
            Assert.That(high.Value, Is.EqualTo(40f));

            high.Add(90f);
            Assert.That(high.Value, Is.EqualTo(100f));
        }

        [Test]
        public void ReputationModel_NegativeDelta_Throws()
        {
            var rep = new ReputationModel(50f);

            Assert.Throws<ArgumentOutOfRangeException>(() => rep.ApplyPenalty(-1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => rep.Add(-1f));
        }

        // ------------------------------------------------------------------ GameOverRules

        [TestCase(true, 50f, false)]
        [TestCase(true, 0f, false)]
        [TestCase(false, 50f, false)]
        [TestCase(false, 0f, true)]
        [TestCase(false, -5f, true)]
        public void GameOverRules_IsStranded_CoversAllDockedAndFuelCombinations(bool isDocked, float fuel, bool expectedStranded)
        {
            Assert.That(GameOverRules.IsStranded(isDocked, fuel), Is.EqualTo(expectedStranded));
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void ReputationAndGameOver_ZeroGC_DoesNotAllocate()
        {
            var rep = new ReputationModel(80f);

            // Warm-up (JIT)
            rep.ApplyPenalty(10f);
            rep.Add(10f);
            float r = rep.CalculateReward(500f);
            float p = rep.CalculatePrice(100f);
            bool s = GameOverRules.IsStranded(false, 0f);
            Assert.That(r > 0f && p > 0f && s, Is.True);

            Assert.That(() =>
            {
                rep.ApplyPenalty(5f);
                rep.Add(5f);
                _ = rep.RewardMultiplier;
                _ = rep.PriceMultiplier;
                _ = rep.CalculateReward(500f);
                _ = rep.CalculatePrice(100f);
                _ = GameOverRules.IsStranded(false, 0f);
                _ = GameOverRules.IsStranded(true, 0f);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
