using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Haritada gezen fırtına alanı: trene ne zaman değer, nereye gidebilir, geri sarılınca
    /// ne olur ve ekranda nasıl hissedilir.
    /// </summary>
    public sealed class StormFieldTests
    {
        // Oyunun haritası ve onaylı sayılar
        private const float Radius = 3f;
        private const float Speed = 0.1f;
        private static readonly StarNode[] Stations =
        {
            new StarNode(1, "Alpha", -8f, 0.5f), new StarNode(2, "Ceres", -5.5f, 6f), new StarNode(3, "Helios", 3.5f, 6.8f),
            new StarNode(4, "Kepler", 7.8f, 3f), new StarNode(5, "Vega", 2.5f, -2f), new StarNode(6, "Titan", -4f, -5f),
        };

        private static StarMap Map() => StarMap.CreateRing(Stations, 22f, 2.3f);

        private static bool[] Locks(int open) => new[] { false, false, open < 4, open < 5, open < 6, false };

        private static void Put(StormField field, float x, float y) => field.Restore(x, y, x, y);

        private static WorldEventSettings Settings()
        {
            WorldEventSettings settings = WorldEventSettings.Default;
            settings.FirstStormDelay = 5f;
            return settings;
        }

        private static Voyage Fly(StarMap map, int from, int to, float share)
        {
            var plan = new RoutePlan(map, from);
            Assert.That(map.TryFindEdge(from, to, RouteEdgeKind.Safe, out RouteEdge edge), Is.True);
            plan.AddStop(edge.EdgeId);
            var voyage = new Voyage(plan);
            Assert.That(voyage.TryDepart(), Is.True);
            voyage.Advance(voyage.LegLength * share);
            return voyage;
        }

        // ------------------------------------------------------------------ Tren ve alan

        [Test]
        public void Train_IsInTheStorm_OnlyWhileBothAreThere()
        {
            StarMap map = Map();
            var events = new WorldEvents(map, Settings(), 3u);
            Voyage voyage = Fly(map, 1, 2, 0.5f);
            Put(events.Field, -6.75f, 3.25f);
            Assert.That(events.IsTrainInStorm(voyage), Is.False, "Fırtına yokken alan etkisizdir.");

            events.Tick(6f, 2);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.Warning));
            Put(events.Field, -6.75f, 3.25f);
            Assert.That(events.IsTrainInStorm(voyage), Is.False, "Beliren alan zararsızdır.");

            events.Tick(8f, 2);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.Active));
            Put(events.Field, -6.75f, 3.25f);
            Assert.That(events.IsTrainInStorm(voyage), Is.True);
            Put(events.Field, -6.75f + Radius + 0.1f, 3.25f);
            Assert.That(events.IsTrainInStorm(voyage), Is.False, "Alan çekilince fırtına biter.");
            Put(events.Field, -6.75f, 3.25f);
            Assert.That(events.IsTrainInStorm(new Voyage(new RoutePlan(map, 1))), Is.False, "İstasyondaki tren etkilenmez.");

            events.Tick(80f, 2);
            Assert.That(events.IsTrainInStorm(voyage) && events.Storm != StormPhase.Active, Is.False);
        }

        [Test]
        public void Line_IsTouched_WhenTheCircleReachesIt_NotItsExtension()
        {
            var field = new StormField(Map(), null, Radius, Speed);
            Put(field, -6.75f, 3.25f);
            Assert.That(field.TouchesLine(1, 2) && field.TouchesLine(2, 1), Is.True);
            Assert.That(field.TouchesLine(3, 4), Is.False);
            Assert.That(field.TouchesLine(1, 1) || field.TouchesLine(1, 99), Is.False);

            // Titan - Alpha doğrultusunun uzantısında ama hattın dışında
            Put(field, -11f, 4.6f);
            Assert.That(field.TouchesLine(6, 1), Is.False);
            Assert.That(field.NearestStation(), Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ Gezme

        /// <summary>
        /// Uzun oyunda alan ne kadar gezerse gezsin, değmediği hatlarla açık bütün istasyonlara gidilebilir: Önerilen Rota hiçbir
        /// an çaresiz kalmaz. Alan yine de hep bir hattın üstündedir ve saniyede en çok hızı kadar kayar.
        /// </summary>
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void Storm_NeverClosesEveryWay_AndStaysOnTheLines(int open)
        {
            const float Dt = 0.1f;
            StarMap map = Map();
            var tracks = new TrackNetwork(map, Locks(open), 1);
            var events = new WorldEvents(map, Settings(), 77u + (uint)open, tracks);
            StormField field = events.Field;
            int active = 0;
            int storms = 0;
            int touching = 0;
            var last = StormPhase.None;
            float lastX = 0f;
            float lastY = 0f;
            for (int i = 0; i < 36000; i++)
            {
                events.Tick(Dt, 1 + (i / 600 % 2));
                if (events.Storm != StormPhase.None)
                {
                    active++;
                    storms += last == StormPhase.None ? 1 : 0;
                    Assert.That(field.LeavesWayAround(field.X, field.Y), Is.True, "Temiz yol kalmadı, adım " + i);
                    touching += TouchesOpenLine(events, tracks) ? 1 : 0;
                    if (last != StormPhase.None)
                    {
                        float moved = MathF.Sqrt(((field.X - lastX) * (field.X - lastX)) + ((field.Y - lastY) * (field.Y - lastY)));
                        Assert.That(moved, Is.LessThanOrEqualTo((Speed * Dt) + 1e-4f), "Alan sıçramamalı.");
                    }
                }

                last = events.Storm;
                lastX = field.X;
                lastY = field.Y;
            }

            Assert.That(storms, Is.GreaterThan(30), "Fırtına ara ara kaybolup yeniden belirmeli.");
            Assert.That(touching, Is.GreaterThan(active * 0.8f), "Alan boşlukta gezmemeli.");
        }

        private static bool TouchesOpenLine(WorldEvents events, TrackNetwork tracks)
        {
            for (int a = 1; a <= 6; a++)
            {
                for (int b = a + 1; b <= 6; b++)
                {
                    if (tracks.HasLine(a, b) && events.IsStormLine(a, b))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Önerilen Rota, alan nerede olursa olsun ona değmeyen bir yol bulur.</summary>
        [Test]
        public void Planner_AlwaysFindsAPathOutsideTheStorm()
        {
            StarMap map = Map();
            var tracks = new TrackNetwork(map, Locks(3), 1);
            var planner = new RoutePlanner(map, null, tracks);
            var events = new WorldEvents(map, Settings(), 5u, tracks);
            planner.SetStorm(events.Field, 8f);
            var edges = new int[6];
            int detours = 0;
            for (int i = 0; i < 3000; i++)
            {
                events.Tick(0.5f, 1);
                if (events.Storm == StormPhase.None)
                {
                    continue;
                }

                foreach ((int from, int to) in new[] { (1, 2), (1, 6), (2, 6) })
                {
                    int count = planner.FindFastestPath(from, to, edges, out _);
                    Assert.That(count, Is.GreaterThan(0));
                    for (int e = 0; e < count; e++)
                    {
                        map.TryGetEdge(edges[e], out RouteEdge edge);
                        Assert.That(events.IsStormLine(edge.FromNodeId, edge.ToNodeId), Is.False, "Öneri alandan geçiyor.");
                    }

                    detours += count > 1 ? 1 : 0;
                }
            }

            Assert.That(detours, Is.GreaterThan(100), "Alan bazen doğrudan yolu kapatmalı.");
        }

        [Test]
        public void NewTrackInsideTheStorm_MovesTheStorm()
        {
            StarMap map = Map();
            for (uint seed = 1; seed <= 60; seed++)
            {
                var tracks = new TrackNetwork(map, Locks(3), 1);
                var events = new WorldEvents(map, Settings(), seed, tracks);
                events.Tick(6f, 1);
                Put(events.Field, 2.5f, -2f); // kilitli Vega'nın üstü
                Assert.That(tracks.TryBuy(5, true, new CreditWallet(100000)), Is.EqualTo(TrackPurchaseResult.Success));
                events.Tick(0.02f, 1);
                Assert.That(events.Field.LeavesWayAround(events.Field.X, events.Field.Y), Is.True);
            }
        }

        /// <summary>Hat almadan önceki kayda dönülürse alan yeni istasyonun üstünde kalmaz.</summary>
        [Test]
        public void RewindToBeforeTheNewTrack_AlsoMovesTheStorm()
        {
            StarMap map = Map();
            var tracks = new TrackNetwork(map, Locks(3), 1);
            var events = new WorldEvents(map, Settings(), 4u, tracks);
            events.Tick(6f, 1);
            Put(events.Field, 2.5f, -2f);
            var before = new WorldEventsState();
            Assert.That(events.TryCapture(ref before), Is.True);
            tracks.TryBuy(5, true, new CreditWallet(100000));
            events.Tick(0.02f, 1);

            events.Restore(ref before);
            events.Tick(0.02f, 1);
            Assert.That(events.Field.LeavesWayAround(events.Field.X, events.Field.Y), Is.True);
        }

        [Test]
        public void LinesChanged_IsRaised_WhenTheStormReachesOrLeavesALine()
        {
            StarMap map = Map();
            var events = new WorldEvents(map, Settings(), 3u);
            int changes = 0;
            events.StormLinesChanged += () => changes++;
            events.Tick(6f, 1);
            Assert.That(changes, Is.EqualTo(1), "Belirince");
            Put(events.Field, 50f, 50f);
            events.Tick(0.01f, 1);
            Assert.That(changes, Is.EqualTo(2), "Çekilince");
            events.Tick(0.01f, 1);
            Assert.That(changes, Is.EqualTo(2), "Değişmeyince susar.");
        }

        // ------------------------------------------------------------------ Geri sarma

        /// <summary>Kayda dönünce alan aynı yere ve hedefe gelir; aynı süre yeniden oynanınca aynı yoldan gider.</summary>
        [Test]
        public void Rewind_ReturnsTheStorm_AndItTakesTheSamePathAgain()
        {
            StarMap map = Map();
            var events = new WorldEvents(map, Settings(), 21u);
            events.Tick(20f, 1);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.Active));
            var state = new WorldEventsState();
            Assert.That(events.TryCapture(ref state), Is.True);
            var path = new float[4000];
            float left = events.StormSecondsLeft;
            for (int run = 0; run < 2; run++)
            {
                Assert.That(events.StormSecondsLeft, Is.EqualTo(left).Within(1e-3f));
                for (int i = 0; i < path.Length; i++)
                {
                    events.Tick(0.05f, 1);
                    float key = events.Storm == StormPhase.None ? 0f : (events.Field.X * 100f) + events.Field.Y;
                    if (run == 0)
                    {
                        path[i] = key;
                    }
                    else
                    {
                        Assert.That(key, Is.EqualTo(path[i]));
                    }
                }

                events.Restore(ref state);
            }
        }

        // ------------------------------------------------------------------ His

        [Test]
        public void Show_FadesInAndOut_AndAnnouncesEveryEntryOnce()
        {
            StormShowTuning tuning = StormShowTuning.Default;
            var show = new StormShow(in tuning);
            Assert.That(show.Tick(0.1f, inside: false, announce: true), Is.False);
            Assert.That(show.Strength + show.NoticeAlpha + show.Volume, Is.EqualTo(0f));

            Assert.That(show.Tick(0.1f, inside: true, announce: true), Is.True);
            Assert.That(show.Tick(0.1f, inside: true, announce: true), Is.False);
            Assert.That(show.NoticeAlpha, Is.EqualTo(1f));
            show.Tick(tuning.FadeSeconds, true, true);
            Assert.That(show.Strength, Is.EqualTo(1f));
            Assert.That(show.Volume, Is.EqualTo(tuning.Volume));
            show.Tick(tuning.NoticeSeconds, true, true);
            Assert.That(show.NoticeAlpha, Is.EqualTo(0f), "Uyarı kısa sürmeli.");

            show.Tick(tuning.FadeSeconds * 0.5f, false, true);
            Assert.That(show.Strength, Is.EqualTo(0.5f).Within(1e-3f));
            show.Tick(tuning.FadeSeconds, false, true);
            Assert.That(show.Strength, Is.EqualTo(0f));
            Assert.That(show.Tick(0.1f, inside: true, announce: false), Is.False, "Geri sararken duyurulmaz.");
            Assert.That(show.NoticeAlpha, Is.EqualTo(0f));
        }

        [Test]
        public void Shake_IsSmall_Smooth_AndOnlyInTheStorm()
        {
            StormShowTuning tuning = StormShowTuning.Default;
            var show = new StormShow(in tuning);
            show.Tick(1f, false, true);
            show.Shake(out float x, out float y);
            Assert.That(x == 0f && y == 0f, Is.True);
            show.Tick(5f, true, true);
            float biggest = 0f;
            show.Shake(out float lastX, out _);
            for (int i = 0; i < 600; i++)
            {
                show.Tick(1f / 60f, true, true);
                show.Shake(out x, out y);
                biggest = Math.Max(biggest, Math.Max(Math.Abs(x), Math.Abs(y)));
                Assert.That(Math.Abs(x - lastX), Is.LessThan(tuning.ShakeMetres * 0.25f), "Titreşim sıçramamalı.");
                lastX = x;
            }

            Assert.That(biggest, Is.InRange(tuning.ShakeMetres * 0.5f, tuning.ShakeMetres));
        }

        // ------------------------------------------------------------------ Sınırlar

        [Test]
        public void BadNumbers_AreRejected()
        {
            StarMap map = Map();
            Assert.Throws<ArgumentNullException>(() => new StormField(null, null, 1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StormField(map, null, 0f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StormField(map, null, 1f, float.NaN));
            Assert.Throws<ArgumentNullException>(() => new StormField(map, null, 1f, 1f).ContainsTrain(null));
            StormShowTuning tuning = StormShowTuning.Default;
            tuning.ShakeMetres = -1f;
            Assert.Throws<ArgumentOutOfRangeException>(() => new StormShow(in tuning));
        }

        [Test]
        public void Storm_AllocatesNothing_WhileItWanders()
        {
            StarMap map = Map();
            var tracks = new TrackNetwork(map, Locks(6), 1);
            var events = new WorldEvents(map, Settings(), 9u, tracks);
            Voyage voyage = Fly(map, 1, 2, 0.5f);
            var show = new StormShow(StormShowTuning.Default);
            TestDelegate run = () =>
            {
                for (int i = 0; i < 4000; i++)
                {
                    events.Tick(0.1f, 1);
                    show.Tick(0.1f, events.IsTrainInStorm(voyage), true);
                    show.Shake(out _, out _);
                    events.Field.NearestStation();
                }
            };
            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
