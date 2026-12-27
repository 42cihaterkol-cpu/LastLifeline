using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="ShowerSchedule"/>: rastgele sayıların çekilme sırası, yağmur
    /// olasılığı ve zamanı, fırtına, geri sarma, tekil asteroit sıklığı ve Zero-GC.
    /// </summary>
    public class ShowerScheduleTests
    {
        private const uint Seed = 12345u;
        private const float Interval = 4f;

        /// <summary>Oyundaki asset değerleri.</summary>
        private static ShowerSettings Settings(float safe = 0.2f, float shortcut = 0.7f, float storm = 0.9f) => new ShowerSettings
        {
            SpawnIntervalSeconds = Interval,
            StormSpawnIntervalScale = 0.5f,
            SafeChance = safe,
            ShortcutChance = shortcut,
            StormChance = storm,
            GraceSeconds = 10f,
            StormGraceSeconds = 1f,
        };

        private static bool TryStart(ShowerSchedule schedule, float travelled, float legSeconds = 60f, bool raiders = false)
            => schedule.TryStart(travelled, legSeconds, raiders, Settings(), out _);

        private static ShowerSchedule WithPendingShower(bool shortcut = false)
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            schedule.BeginLeg(shortcut, Settings(safe: 1f, shortcut: 1f));
            Assert.That(schedule.IsPending, Is.True);
            return schedule;
        }

        /// <summary>Kalkışta yağmur çıkmaz, fırtına başlayınca kesin çıkar.</summary>
        private static ShowerSchedule WithStormShower()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            ShowerSettings settings = Settings(safe: 0f, storm: 1f);
            schedule.BeginLeg(false, in settings);
            Assert.That(schedule.IsPending, Is.False);
            schedule.SetStorm(true, isRaining: false, in settings);
            Assert.That(schedule.IsPending, Is.True);
            return schedule;
        }

        // ------------------------------------------------------------------ Rastgele sayı sırası ve olasılık

        [Test]
        public void RandomNumbers_AreDrawnInTheOldOrder()
        {
            // Eski kod: kalkışta önce olasılık, sonra başlangıç noktası; fırtınada yalnızca yağmur beklemiyorsa bir sayı
            var schedule = new ShowerSchedule(Seed, Interval);
            var rng = new XorShift32(Seed);
            ShowerSettings settings = Settings();
            int storms = 0;

            for (int leg = 0; leg < 200; leg++)
            {
                bool shortcut = leg % 2 == 1;
                float chance = shortcut ? 0.7f : 0.2f;
                bool pending = rng.NextFloat01() < chance;
                float startsAt = rng.NextRange(0.2f, 0.6f);
                schedule.BeginLeg(shortcut, in settings);
                Assert.That(schedule.IsPending, Is.EqualTo(pending), "etap " + leg);

                bool fromStorm = leg % 3 == 0 && !pending;
                if (leg % 3 == 0)
                {
                    schedule.SetStorm(true, isRaining: false, in settings);
                    if (!pending)
                    {
                        pending = rng.NextFloat01() < (0.9f - chance) / (1f - chance);
                        storms++;
                    }

                    Assert.That(schedule.IsPending, Is.EqualTo(pending), "fırtınalı etap " + leg);
                }

                // Fırtına yağmuru çekilen noktayı değil, alana girişten sonraki kısa süreyi bekler
                Assert.That(TryStart(schedule, startsAt - 0.001f, legSeconds: 60f), Is.False);
                Assert.That(TryStart(schedule, startsAt, legSeconds: fromStorm ? 60.9f : 60f), Is.EqualTo(pending && !fromStorm));
                Assert.That(TryStart(schedule, startsAt, legSeconds: 61f), Is.EqualTo(pending && fromStorm));
            }

            Assert.That(storms, Is.GreaterThan(10));
        }

        [TestCase(false, false, 20)]
        [TestCase(true, false, 70)]
        [TestCase(false, true, 90)]
        [TestCase(true, true, 90)]
        public void ChancePercent_IsWhatTheMapShows(bool shortcut, bool storm, int expected)
        {
            Assert.That(ShowerSchedule.ChancePercent(shortcut, storm, Settings()), Is.EqualTo(expected));
        }

        [Test]
        public void ChancePercent_StormNeverLowersTheRisk()
        {
            Assert.That(ShowerSchedule.ChancePercent(true, true, Settings(shortcut: 0.7f, storm: 0.3f)), Is.EqualTo(70));
        }

        [TestCase(false, false, 0.2f)]
        [TestCase(true, false, 0.7f)]
        [TestCase(false, true, 0.9f)]
        [TestCase(true, true, 0.9f)]
        public void Showers_ComeAsOftenAsPromised(bool shortcut, bool storm, float expected)
        {
            const int Legs = 20000;
            var schedule = new ShowerSchedule(Seed, Interval);
            ShowerSettings settings = Settings();
            int showers = 0;
            for (int i = 0; i < Legs; i++)
            {
                schedule.BeginLeg(shortcut, in settings);
                schedule.SetStorm(storm, isRaining: false, in settings);
                showers += schedule.IsPending ? 1 : 0;
            }

            Assert.That((float)showers / Legs, Is.EqualTo(expected).Within(0.02f));
        }

        // ------------------------------------------------------------------ Başlama

        /// <summary>Alan yolun sonuna yakın bile gelse yağmur, girişten bir saniye sonra başlar ve fırtınadan sayılır.</summary>
        [Test]
        public void StormShower_StartsSoonAfterEntering_AnywhereOnTheLine()
        {
            ShowerSchedule schedule = WithStormShower();
            Assert.That(TryStart(schedule, 0.05f, legSeconds: 3f), Is.False);
            Assert.That(TryStart(schedule, 0.06f, legSeconds: 3.9f), Is.False);
            Assert.That(TryStart(schedule, 0.07f, legSeconds: 4f), Is.True, "Kalkış beklemesi ve başlangıç noktası aranmaz.");
            Assert.That(schedule.StartedFromStorm, Is.True);

            ShowerSchedule normal = WithPendingShower();
            Assert.That(TryStart(normal, 0.7f), Is.True);
            Assert.That(normal.StartedFromStorm, Is.False, "Hattın kendi yağmuru fırtınayla kesilmez.");
        }

        [Test]
        public void Shower_StartsOnce_AfterGraceAndWithoutRaiders()
        {
            ShowerSchedule schedule = WithPendingShower();
            Assert.That(TryStart(schedule, 0.1f), Is.False, "yolun başında");
            Assert.That(TryStart(schedule, 0.7f, legSeconds: 9.9f), Is.False, "kalkıştan hemen sonra");
            Assert.That(TryStart(schedule, 0.7f, raiders: true), Is.False, "korsan varken");
            Assert.That(schedule.IsPending, Is.True);

            Assert.That(TryStart(schedule, 0.7f, legSeconds: 10f), Is.True);
            Assert.That(TryStart(schedule, 0.8f), Is.False, "ikinci kez");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Shower_KnowsWhichLineItIsOn(bool shortcut)
        {
            ShowerSchedule schedule = WithPendingShower(shortcut);
            Assert.That(schedule.TryStart(0.7f, 60f, false, Settings(), out bool onShortcut), Is.True);
            Assert.That(onShortcut, Is.EqualTo(shortcut));
        }

        private static bool TryStart(ShowerSchedule schedule, float travelled, float latest)
            => schedule.TryStart(travelled, 60f, false, Settings(), out _, latest);

        /// <summary>Taşları yetişmeyecek yağmur başlamaz (uyarı da çıkmaz); tren yavaşlayıp yetişir olunca başlar.</summary>
        [Test]
        public void Shower_NeverStarts_WhenItsStonesCannotArrive()
        {
            ShowerSchedule schedule = WithPendingShower();
            Assert.That(TryStart(schedule, 0.7f, latest: 0.69f), Is.False);
            Assert.That(TryStart(schedule, 0.95f, latest: 0.4f), Is.False);
            Assert.That(schedule.IsPending, Is.True);
            Assert.That(TryStart(schedule, 0.95f, latest: 1f), Is.True);
        }

        /// <summary>Hangi nokta çekilmiş olursa olsun yağmur, yetişebileceği son andan önce başlar ve kaçırılmaz.</summary>
        [Test]
        public void Shower_StartsEarlier_SoThatItsStonesArrive()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                var schedule = new ShowerSchedule(seed * 0x9E3779B9u, Interval);
                ShowerSettings always = Settings();
                always.SafeChance = 1f;
                schedule.BeginLeg(false, in always);
                float started = -1f;
                for (float travelled = 0f; travelled <= 1f && started < 0f; travelled += 0.01f)
                {
                    if (schedule.TryStart(travelled, 60f, false, in always, out _, latestTravelled: 0.45f))
                    {
                        started = travelled;
                    }
                }

                Assert.That(started, Is.InRange(0.19f, 0.45f), "tohum " + seed);
            }
        }

        [Test]
        public void Shower_IsCancelled_AtTheEndOfTheLeg()
        {
            ShowerSchedule docked = WithStormShower();
            docked.EndLeg();
            Assert.That(docked.IsPending, Is.False);
            Assert.That(docked.IsStormy, Is.False);
        }

        // ------------------------------------------------------------------ Fırtına ve geri sarma

        [Test]
        public void Storm_Ending_CancelsOnlyItsOwnShower()
        {
            ShowerSchedule fromStorm = WithStormShower();
            fromStorm.SetStorm(false, isRaining: false, Settings());
            Assert.That(fromStorm.IsPending, Is.False);

            ShowerSchedule fromDeparture = WithPendingShower();
            fromDeparture.SetStorm(true, isRaining: false, Settings());
            fromDeparture.SetStorm(false, isRaining: false, Settings());
            Assert.That(fromDeparture.IsPending, Is.True);
        }

        [Test]
        public void Storm_WhileRaining_DoesNotAddAnotherShower()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            ShowerSettings settings = Settings(safe: 0f, storm: 1f);
            schedule.BeginLeg(false, in settings);
            schedule.SetStorm(true, isRaining: true, in settings);
            Assert.That(schedule.IsStormy, Is.True);
            Assert.That(schedule.IsPending, Is.False);
        }

        [Test]
        public void Rewind_DrawsNoRandomNumber_AndGivesNoNewChance()
        {
            ShowerSettings settings = Settings(safe: 0f, storm: 1f);
            var rewound = new ShowerSchedule(Seed, Interval);
            rewound.BeginLeg(false, in settings);
            rewound.RestoreStorm(true); // fırtınanın ortasına dönüş
            Assert.That(rewound.IsStormy, Is.True);
            Assert.That(rewound.IsPending, Is.False);
            rewound.SetStorm(true, isRaining: false, in settings); // fırtına zaten sürüyor
            Assert.That(rewound.IsPending, Is.False);
            rewound.RestoreStorm(false);

            // Sonraki kalkışlar, hiç geri sarmamış oyunla aynı sayıları çeker
            var untouched = new ShowerSchedule(Seed, Interval);
            untouched.BeginLeg(false, in settings);
            for (int leg = 0; leg < 50; leg++)
            {
                rewound.BeginLeg(true, Settings());
                untouched.BeginLeg(true, Settings());
                Assert.That(rewound.IsPending, Is.EqualTo(untouched.IsPending));
                Assert.That(TryStart(rewound, 0.4f), Is.EqualTo(TryStart(untouched, 0.4f)));
            }
        }

        [Test]
        public void Rewind_BeforeTheStorm_CancelsItsShower_AndTheStormDrawsAgain()
        {
            ShowerSchedule schedule = WithStormShower();
            schedule.RestoreStorm(false);
            Assert.That(schedule.IsPending, Is.False);

            schedule.SetStorm(true, isRaining: false, Settings(safe: 0f, storm: 1f));
            Assert.That(schedule.IsPending, Is.True);
        }

        [Test]
        public void Rewind_KeepsTheShowerDrawnAtDeparture()
        {
            ShowerSchedule schedule = WithPendingShower();
            schedule.RestoreStorm(true);
            schedule.RestoreStorm(false);
            Assert.That(schedule.IsPending, Is.True);
        }

        // ------------------------------------------------------------------ Tekil asteroitler

        private static int CountSteps(ShowerSchedule schedule, float step)
        {
            int steps = 1;
            while (!schedule.StepSpawn(step, Settings()))
            {
                steps++;
            }

            return steps;
        }

        [Test]
        public void Spawn_ComesEveryInterval_AndTwiceAsOftenInAStorm()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            Assert.That(CountSteps(schedule, 0.5f), Is.EqualTo(8));
            Assert.That(CountSteps(schedule, 0.5f), Is.EqualTo(8));

            schedule.SetStorm(true, isRaining: true, Settings()); // bekleyen süre de kısalır
            Assert.That(CountSteps(schedule, 0.5f), Is.EqualTo(4));
            Assert.That(CountSteps(schedule, 0.5f), Is.EqualTo(4));
        }

        [Test]
        public void Spawn_StormDoesNotDelayAnAsteroidThatIsAlmostHere()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            schedule.StepSpawn(3.5f, Settings());
            schedule.SetStorm(true, isRaining: true, Settings());
            Assert.That(CountSteps(schedule, 0.5f), Is.EqualTo(1));
        }

        [Test]
        public void Spawn_AfterRewind_WaitsTheFullInterval()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            schedule.StepSpawn(3.5f, Settings());
            schedule.RestartSpawnTimer(Settings());
            Assert.That(CountSteps(schedule, 0.5f), Is.EqualTo(8));
        }

        [Test]
        public void Spawn_SidesAndColumnsRepeatInTheOldPattern_AndEveryThirdTurnIsEmpty()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            for (int turn = 1; turn <= 12; turn++)
            {
                bool spawns = schedule.TryNextSpawn(out ThreatSide side, out int column);
                Assert.That(spawns, Is.EqualTo(turn % 3 != 0), "sıra " + turn);
                if (spawns)
                {
                    Assert.That(side, Is.EqualTo(turn % 2 == 0 ? ThreatSide.Top : ThreatSide.Bottom), "sıra " + turn);
                    Assert.That(column, Is.EqualTo((turn % 3) - 1), "sıra " + turn);
                }
            }
        }

        [Test]
        public void ZeroGC_AWholeLegDoesNotAllocate()
        {
            var schedule = new ShowerSchedule(Seed, Interval);
            ShowerSettings settings = Settings();

            void FlyLeg()
            {
                schedule.BeginLeg(true, in settings);
                schedule.SetStorm(true, false, in settings);
                schedule.StepSpawn(5f, in settings);
                schedule.TryNextSpawn(out _, out _);
                schedule.TryStart(0.9f, 60f, false, in settings, out _);
                schedule.RestoreStorm(false);
                schedule.RestartSpawnTimer(in settings);
                schedule.EndLeg();
                ShowerSchedule.ChancePercent(true, true, in settings);
            }

            FlyLeg(); // Warm-up (JIT)
            Assert.That(() => { FlyLeg(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
