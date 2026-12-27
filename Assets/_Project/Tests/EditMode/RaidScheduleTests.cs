using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="RaidSchedule"/>: rastgele sayıların çekilme sırası, baskının
    /// olasılığı ve zamanı, gemi sayısı, yanı, türü, iptali ve Zero-GC.
    /// </summary>
    public class RaidScheduleTests
    {
        private const uint Seed = 12345u;
        private const float LegLength = 170f;
        private const float StationDistance = 60f;

        /// <summary>170 - 60 - 10: korsanlar bu noktada çekilir.</summary>
        private const float RaidLength = 100f;

        /// <summary>Oyundaki asset değerleri.</summary>
        private static RaidSettings Settings(float safe = 0.1f, float shortcut = 0.4f, int maxShips = 2, float heavy = 0.7f)
            => new RaidSettings
            {
                SafeChance = safe,
                ShortcutChance = shortcut,
                MaxShips = maxShips,
                HeavyShare = heavy,
                GraceSeconds = 2.5f,
                StationMargin = 10f,
                WarningSeconds = 1.2f,
                ShipStaggerSeconds = 0.6f,
            };

        private static bool TryStart(
            RaidSchedule schedule, float progress, in RaidSettings settings, float legSeconds = 60f, bool raining = false)
            => schedule.TryStart(progress, LegLength, StationDistance, legSeconds, raining, in settings);

        private static RaidSchedule WithPendingRaid(uint seed = Seed)
        {
            var schedule = new RaidSchedule(seed);
            schedule.BeginLeg(false, Settings(safe: 1f));
            Assert.That(schedule.IsPending, Is.True);
            return schedule;
        }

        // ------------------------------------------------------------------ Rastgele sayı sırası ve olasılık

        [Test]
        public void RandomNumbers_AreDrawnInTheOldOrder()
        {
            // Eski kod: kalkışta olasılık ve başlangıç noktası; baskında gemi sayısı, ilk yan, sonra gemi başına tür
            var schedule = new RaidSchedule(Seed);
            var rng = new XorShift32(Seed);
            RaidSettings settings = Settings(safe: 0.3f, shortcut: 0.6f, maxShips: 4);
            int raids = 0;

            for (int leg = 0; leg < 300; leg++)
            {
                bool shortcut = leg % 2 == 1;
                bool pending = rng.NextFloat01() < (shortcut ? 0.6f : 0.3f);
                float startsAt = rng.NextRange(0.1f, 0.45f) * RaidLength;
                schedule.BeginLeg(shortcut, in settings);
                Assert.That(schedule.IsPending, Is.EqualTo(pending), "etap " + leg);
                Assert.That(TryStart(schedule, startsAt - 0.01f, in settings), Is.False, "erken, etap " + leg);
                Assert.That(TryStart(schedule, startsAt + 0.01f, in settings), Is.EqualTo(pending), "etap " + leg);
                if (!pending)
                {
                    continue;
                }

                raids++;
                int ships = 1 + (int)(rng.NextFloat01() * 4);
                bool top = rng.NextBool();
                for (int i = 0; i < ships; i++)
                {
                    RaiderType type = rng.NextFloat01() < 0.7f ? RaiderType.Heavy : RaiderType.Hunter;
                    Assert.That(schedule.TryNextShip(in settings, out RaidOrder ship), Is.True);
                    Assert.That(ship.Type, Is.EqualTo(type));
                    Assert.That(ship.Side, Is.EqualTo(top == (i % 2 == 0) ? ThreatSide.Top : ThreatSide.Bottom));
                }

                Assert.That(schedule.TryNextShip(in settings, out _), Is.False);
            }

            Assert.That(raids, Is.GreaterThan(50));
        }

        [TestCase(false, 0.1f)]
        [TestCase(true, 0.4f)]
        public void Raids_ComeAsOftenAsTheAssetSays(bool shortcut, float expected)
        {
            const int Legs = 20000;
            var schedule = new RaidSchedule(Seed);
            RaidSettings settings = Settings();
            int raids = 0;
            for (int i = 0; i < Legs; i++)
            {
                schedule.BeginLeg(shortcut, in settings);
                raids += schedule.IsPending ? 1 : 0;
            }

            Assert.That((float)raids / Legs, Is.EqualTo(expected).Within(0.02f));
        }

        // ------------------------------------------------------------------ Zaman

        [Test]
        public void Raid_StartsOnce_AfterGraceAndWithoutRain()
        {
            RaidSchedule schedule = WithPendingRaid();
            RaidSettings settings = Settings();
            Assert.That(TryStart(schedule, 9.9f, in settings), Is.False, "yolun ilk onda birinde");
            Assert.That(TryStart(schedule, 50f, in settings, legSeconds: 2.4f), Is.False, "kalkıştan hemen sonra");
            Assert.That(TryStart(schedule, 50f, in settings, raining: true), Is.False, "yağmur sürerken");
            Assert.That(schedule.IsPending, Is.True, "bekleyen baskın kaybolmamalı");

            Assert.That(TryStart(schedule, 50f, in settings, legSeconds: 2.5f), Is.True);
            Assert.That(schedule.IsPending, Is.False);
            Assert.That(TryStart(schedule, 60f, in settings), Is.False, "ikinci kez");
        }

        [Test]
        public void Raid_AlwaysStartsBetweenTenAndFortyFivePercent()
        {
            RaidSettings settings = Settings();
            for (uint seed = 1; seed <= 500; seed++)
            {
                RaidSchedule schedule = WithPendingRaid(seed);
                Assert.That(TryStart(schedule, 9.99f, in settings), Is.False, "tohum " + seed);
                Assert.That(TryStart(schedule, 45.01f, in settings), Is.True, "tohum " + seed);
            }
        }

        [Test]
        public void Raid_SurvivesWaiting_AndGoingBackBeforeItsStart()
        {
            // Z ile geri sarınca yol azalır; bekleyen baskın silinmez ve yeni sayı çekilmez
            RaidSchedule rewound = WithPendingRaid();
            RaidSchedule untouched = WithPendingRaid();
            RaidSettings settings = Settings(maxShips: 4);
            for (float progress = 9f; progress > 0f; progress -= 0.5f)
            {
                Assert.That(TryStart(rewound, progress, in settings), Is.False);
            }

            Assert.That(TryStart(rewound, 50f, in settings), Is.True);
            Assert.That(TryStart(untouched, 50f, in settings), Is.True);
            AssertSameShips(rewound, untouched, in settings);
        }

        [Test]
        public void StartedRaid_DoesNotComeBack_AfterRewind()
        {
            RaidSchedule schedule = WithPendingRaid();
            RaidSettings settings = Settings();
            Assert.That(TryStart(schedule, 50f, in settings), Is.True);
            Assert.That(TryStart(schedule, 5f, in settings), Is.False);
            Assert.That(TryStart(schedule, 50f, in settings), Is.False);
        }

        // ------------------------------------------------------------------ İstasyon ve iptal

        [Test]
        public void NearStation_EndsThePendingRaid()
        {
            RaidSchedule schedule = WithPendingRaid();
            RaidSettings settings = Settings();
            Assert.That(schedule.TryEndNearStation(RaidLength - 0.1f, LegLength, StationDistance, in settings), Is.False);
            Assert.That(schedule.IsPending, Is.True);

            Assert.That(schedule.TryEndNearStation(RaidLength, LegLength, StationDistance, in settings), Is.True);
            Assert.That(schedule.IsPending, Is.False);
            Assert.That(schedule.TryEndNearStation(RaidLength + 5f, LegLength, StationDistance, in settings), Is.True,
                "sahadaki korsanlar her karede çekilmeye devam eder");
        }

        [Test]
        public void LegShorterThanTheStationZone_NeverHasRaids()
        {
            RaidSchedule schedule = WithPendingRaid();
            Assert.That(schedule.TryEndNearStation(0f, 50f, StationDistance, Settings()), Is.True);
            Assert.That(schedule.IsPending, Is.False);
        }

        [Test]
        public void Cancel_DropsTheRaid_UntilTheNextLeg()
        {
            RaidSchedule schedule = WithPendingRaid();
            RaidSettings settings = Settings(safe: 1f);
            schedule.Cancel();
            Assert.That(TryStart(schedule, 50f, in settings), Is.False);

            schedule.BeginLeg(false, in settings);
            Assert.That(TryStart(schedule, 50f, in settings), Is.True);
        }

        // ------------------------------------------------------------------ Gemiler

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        public void ShipCount_CoversOneToMax(int maxShips)
        {
            var seen = new int[maxShips + 1];
            RaidSettings settings = Settings(maxShips: maxShips);
            for (uint seed = 1; seed <= 400; seed++)
            {
                RaidSchedule schedule = WithPendingRaid(seed);
                Assert.That(TryStart(schedule, 50f, in settings), Is.True);
                int ships = 0;
                while (schedule.TryNextShip(in settings, out _))
                {
                    ships++;
                }

                Assert.That(ships, Is.InRange(1, maxShips));
                seen[ships]++;
            }

            for (int ships = 1; ships <= maxShips; ships++)
            {
                Assert.That(seen[ships], Is.GreaterThan(0), ships + " gemili baskın hiç çıkmadı");
            }
        }

        [Test]
        public void Ships_AlternateSides_AndOnlyLaterOnesWait()
        {
            RaidSettings settings = Settings(maxShips: 4);
            bool sawTopFirst = false;
            bool sawBottomFirst = false;
            for (uint seed = 1; seed <= 200; seed++)
            {
                RaidSchedule schedule = WithPendingRaid(seed);
                Assert.That(TryStart(schedule, 50f, in settings), Is.True);
                Assert.That(schedule.TryNextShip(in settings, out RaidOrder previous), Is.True);
                Assert.That(previous.DelaySeconds, Is.EqualTo(0f));
                Assert.That(previous.WarningSeconds, Is.EqualTo(1.2f));
                sawTopFirst |= previous.Side == ThreatSide.Top;
                sawBottomFirst |= previous.Side == ThreatSide.Bottom;

                while (schedule.TryNextShip(in settings, out RaidOrder ship))
                {
                    Assert.That(ship.Side, Is.Not.EqualTo(previous.Side), "karşı yandan gelmeli");
                    Assert.That(ship.DelaySeconds, Is.EqualTo(0.6f));
                    Assert.That(ship.WarningSeconds, Is.EqualTo(1.2f));
                    previous = ship;
                }
            }

            Assert.That(sawTopFirst && sawBottomFirst, Is.True);
        }

        [TestCase(0f, RaiderType.Hunter)]
        [TestCase(1f, RaiderType.Heavy)]
        public void HeavyShare_DecidesTheType(float heavyShare, RaiderType expected)
        {
            RaidSettings settings = Settings(maxShips: 4, heavy: heavyShare);
            for (uint seed = 1; seed <= 100; seed++)
            {
                RaidSchedule schedule = WithPendingRaid(seed);
                Assert.That(TryStart(schedule, 50f, in settings), Is.True);
                while (schedule.TryNextShip(in settings, out RaidOrder ship))
                {
                    Assert.That(ship.Type, Is.EqualTo(expected));
                }
            }
        }

        [Test]
        public void NoShips_BeforeARaidStarts()
        {
            Assert.That(WithPendingRaid().TryNextShip(Settings(), out _), Is.False);
        }

        // ------------------------------------------------------------------ Zero-GC

        [Test]
        public void WholeLeg_DoesNotAllocate()
        {
            var schedule = new RaidSchedule(Seed);
            RaidSettings settings = Settings(safe: 1f, maxShips: 4);
            int ships = 0;
            TestDelegate leg = () =>
            {
                schedule.BeginLeg(false, in settings);
                for (float progress = 0f; progress < 110f; progress += 1f)
                {
                    if (schedule.TryEndNearStation(progress, LegLength, StationDistance, in settings)
                        || !TryStart(schedule, progress, in settings))
                    {
                        continue;
                    }

                    while (schedule.TryNextShip(in settings, out _))
                    {
                        ships++;
                    }
                }
            };

            leg();
            Assert.That(ships, Is.GreaterThan(0));
            Assert.That(leg, Is.Not.AllocatingGCMemory());
        }

        private static void AssertSameShips(RaidSchedule a, RaidSchedule b, in RaidSettings settings)
        {
            bool more;
            do
            {
                more = a.TryNextShip(in settings, out RaidOrder left);
                Assert.That(b.TryNextShip(in settings, out RaidOrder right), Is.EqualTo(more));
                Assert.That(left.Type, Is.EqualTo(right.Type));
                Assert.That(left.Side, Is.EqualTo(right.Side));
            }
            while (more);
        }
    }
}
