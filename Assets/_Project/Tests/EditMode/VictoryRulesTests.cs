using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. <see cref="VictoryRules"/> kazanma hedefi testleri.</summary>
    public class VictoryRulesTests
    {
        [Test]
        public void AllStationsButTooLittleMoney_IsNotComplete_UntilEarningsReached()
        {
            var rules = new VictoryRules(6, 5000);
            for (int station = 1; station <= 6; station++)
            {
                Assert.That(rules.RecordDelivery(station, 800), Is.False);
            }

            Assert.That(rules.StationsServed, Is.EqualTo(6));
            Assert.That(rules.Earnings, Is.EqualTo(4800));
            Assert.That(rules.IsComplete, Is.False);
            Assert.That(rules.RecordDelivery(3, 200), Is.True); // tam 5000 yeter
            Assert.That(rules.IsComplete, Is.True);
        }

        [Test]
        public void EnoughMoneyButMissingStation_IsNotComplete_UntilLastStation()
        {
            var rules = new VictoryRules(6, 5000);
            for (int station = 1; station <= 5; station++)
            {
                Assert.That(rules.RecordDelivery(station, 2000), Is.False);
            }

            Assert.That(rules.IsComplete, Is.False);
            Assert.That(rules.RecordDelivery(6, 1), Is.True);
        }

        [Test]
        public void SameStation_CountsOnce_ButEarningsAddUp()
        {
            var rules = new VictoryRules(2, 100);
            rules.RecordDelivery(4, 60);
            rules.RecordDelivery(4, 70);
            Assert.That(rules.StationsServed, Is.EqualTo(1));
            Assert.That(rules.Earnings, Is.EqualTo(130));
            Assert.That(rules.IsComplete, Is.False);
        }

        [Test]
        public void Completion_IsReportedOnlyOnce()
        {
            var rules = new VictoryRules(1, 100);
            Assert.That(rules.RecordDelivery(1, 100), Is.True);
            Assert.That(rules.RecordDelivery(1, 100), Is.False);
            Assert.That(rules.RecordDelivery(2, 5000), Is.False);
            Assert.That(rules.IsComplete, Is.True);
            Assert.That(rules.Earnings, Is.EqualTo(5200));
        }

        [Test]
        public void UnpaidDelivery_DoesNotCount()
        {
            var rules = new VictoryRules(1, 1);
            Assert.That(rules.RecordDelivery(1, 0), Is.False);
            Assert.That(rules.StationsServed, Is.EqualTo(0));
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new VictoryRules(0, 100));
            Assert.Throws<ArgumentOutOfRangeException>(() => new VictoryRules(64, 100));
            Assert.Throws<ArgumentOutOfRangeException>(() => new VictoryRules(6, 0));
            var rules = new VictoryRules(6, 100);
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.RecordDelivery(0, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.RecordDelivery(64, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.RecordDelivery(1, -1));
        }

        [Test]
        public void RecordDelivery_DoesNotAllocate()
        {
            var rules = new VictoryRules(6, 5000);
            TestDelegate run = () =>
            {
                for (int station = 1; station <= 6; station++)
                {
                    rules.RecordDelivery(station, 10);
                }
            };
            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
