using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Küçük trenle kolay başlama: ücret ve tehlike kademesi.</summary>
    public class JourneyGrowthTests
    {
        private static readonly GrowthTuning Tuning = GrowthTuning.Default;

        private static EconomyRules Economy(int start = 60, int full = 100)
            => new EconomyRules(150, 300, 60, 15, 40, 25, deliveryPayPercent: full, startPayPercent: start);

        [Test]
        public void Pay_GrowsStepByStep_WithWagonsAndMissions()
        {
            var growth = new JourneyGrowth(in Tuning, Economy());
            Assert.That(growth.PayPercent, Is.EqualTo(60));
            Assert.That(growth.RecordArrival(2, 0f), Is.False, "Başlangıç treni ücreti artırmaz.");
            Assert.That(growth.RecordArrival(3, 0f), Is.True);
            Assert.That(growth.PayPercent, Is.EqualTo(65));
            growth.RecordArrival(4, 0.25f);
            Assert.That(growth.PayPercent, Is.EqualTo(75));
            growth.RecordArrival(6, 1f);
            Assert.That(growth.PayPercent, Is.EqualTo(100));
            Assert.That(growth.RecordArrival(11, 1f), Is.False, "Ücret üst sınırı aşmaz.");
            Assert.That(growth.PayPercent, Is.EqualTo(100));
        }

        [Test]
        public void LosingWagons_KeepsThePay_ButLowersTheDanger()
        {
            var growth = new JourneyGrowth(in Tuning, Economy());
            growth.RecordArrival(6, 0f);
            Assert.That(growth.DangerLevel(6), Is.EqualTo(0.5f));
            Assert.That(growth.RecordArrival(1, 0f), Is.False);
            Assert.That(growth.PayPercent, Is.EqualTo(80));
            Assert.That(growth.DangerLevel(1), Is.EqualTo(0f));
        }

        [Test]
        public void Start_IsEasier_AndTheFullGameIsUntouched()
        {
            var raids = new RaidSettings { SafeChance = 0.1f, ShortcutChance = 0.4f, MaxShips = 2, MassChance = 0.3f, MassShips = 3, HeavyShare = 0.7f };
            var showers = new ShowerSettings { SpawnIntervalSeconds = 4f, SafeChance = 0.2f, ShortcutChance = 0.7f, StormChance = 0.9f, GraceSeconds = 10f };

            RaidSettings easyRaids = Tuning.Ease(raids, 0f);
            Assert.That(easyRaids.SafeChance, Is.EqualTo(0.05f).Within(1e-5f));
            Assert.That(easyRaids.ShortcutChance, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(easyRaids.MaxShips, Is.EqualTo(1));
            Assert.That(easyRaids.MassChance, Is.EqualTo(0f));
            ShowerSettings easyShowers = Tuning.Ease(showers, 0f);
            Assert.That(easyShowers.SafeChance, Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(easyShowers.ShortcutChance, Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(easyShowers.StormChance, Is.EqualTo(0.675f).Within(1e-5f));
            Assert.That(easyShowers.SpawnIntervalSeconds, Is.EqualTo(6f).Within(1e-5f));
            Assert.That(Tuning.WaveStones(3, 0f), Is.EqualTo(2));

            Assert.That(Tuning.Ease(raids, 1f), Is.EqualTo(raids));
            Assert.That(Tuning.Ease(showers, 1f), Is.EqualTo(showers));
            Assert.That(Tuning.WaveStones(3, 1f), Is.EqualTo(3));
            Assert.That(Tuning.WaveStones(1, 0f), Is.EqualTo(1), "Başlangıç, tam oyundan zor olamaz.");
        }

        [Test]
        public void Danger_NeverFalls_WhenTheTrainGrows()
        {
            var raids = new RaidSettings { SafeChance = 0.1f, ShortcutChance = 0.4f, MaxShips = 4, MassChance = 0.3f };
            var last = default(RaidSettings);
            for (int wagons = 0; wagons <= 11; wagons++)
            {
                RaidSettings now = Tuning.Ease(raids, Tuning.Level(wagons, 0.3f));
                Assert.That(now.SafeChance, Is.GreaterThanOrEqualTo(last.SafeChance));
                Assert.That(now.MassChance, Is.GreaterThanOrEqualTo(last.MassChance));
                Assert.That(now.MaxShips, Is.GreaterThanOrEqualTo(last.MaxShips));
                last = now;
            }
        }

        [Test]
        public void Economy_WithoutAStartPay_PaysTheSameAllGame()
        {
            var economy = new EconomyRules(150, 300, 60, 15, 40, 25, deliveryPayPercent: 80);
            Assert.That(economy.PayPercentAt(0f), Is.EqualTo(80));
            Assert.That(economy.PayPercentAt(1f), Is.EqualTo(80));
            Assert.Throws<ArgumentOutOfRangeException>(() => Economy(start: 101));
            Assert.Throws<ArgumentNullException>(() => new JourneyGrowth(in Tuning, null));
        }

        [Test]
        public void Market_PaysTheCurrentPercent_ToCargoAndVip()
        {
            var market = new StationMarket(economy: Economy());
            Assert.That(market.PayPercent, Is.EqualTo(100));
            market.PayPercent = 60;
            market.Open(StationContracts.AlphaDock);
            market.AddContract(
                new StationContract("Cargo_FreightTools", StationContracts.CeresOutpost),
                new CargoOffer(1, "Alet", 150f, 5f, requiredModuleKind: ModuleKind.Freight));
            Assert.That(market.Board[0].Value, Is.EqualTo(90f));
            market.SyncVip(
                true, StationContracts.AlphaDock, StationContracts.CeresOutpost, "VIP", 1.5f,
                new CargoOffer(StationMarket.VipOfferId, "Diplomat", 600f, 1.5f, 2, ModuleKind.Passenger));
            Assert.That(market.GetRow(0).Value, Is.EqualTo(540f));
        }

        [Test]
        public void MissionProgress_IsTheAverage_AndSkipsMissingGoals()
        {
            var rules = new VictoryRules(6, 10000, 3, 5);
            Assert.That(rules.AverageProgress, Is.EqualTo(0f));
            rules.RecordOpening();
            rules.RecordDelivery(2, 5000);
            Assert.That(rules.AverageProgress, Is.EqualTo(((1f / 3f) + (1f / 6f) + 0.5f) / 4f).Within(1e-5f));
            rules.RecordDelivery(2, 50000);
            Assert.That(rules.AverageProgress, Is.LessThan(0.5f), "Fazla kazanç diğer görevlerin yerini tutmaz.");

            var two = new VictoryRules(1, 100);
            two.RecordDelivery(1, 50);
            Assert.That(two.AverageProgress, Is.EqualTo(0.75f));
        }

        [Test]
        public void Growth_DoesNotAllocate()
        {
            var growth = new JourneyGrowth(in Tuning, Economy());
            float sum = 0f;
            Assert.That(() =>
            {
                growth.RecordArrival(4, 0.5f);
                sum += Tuning.Ease(default(RaidSettings), growth.DangerLevel(3)).SafeChance;
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
