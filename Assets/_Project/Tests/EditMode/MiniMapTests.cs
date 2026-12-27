using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Mini harita: istasyonların ve geminin yeri, kilitli istasyonlar, hangi ekranda
    /// göründüğü ve diğer panellerle üst üste binmemesi.
    /// </summary>
    public class MiniMapTests
    {
        private const float East = (float)Math.PI * 0.5f;

        private static readonly StarNode[] Stations =
        {
            new StarNode(1, "Alpha Dock", -8f, 0.5f), new StarNode(2, "Ceres Outpost", -5.5f, 6f),
            new StarNode(3, "Helios BioLab", 3.5f, 6.8f), new StarNode(4, "Kepler Refinery", 7.8f, 3f),
            new StarNode(5, "Vega Colony", 2.5f, -2f), new StarNode(6, "Titan Relay", -4f, -5f),
        };

        private static readonly bool[] Locks = { false, false, true, true, true, false };

        private static StarMap Map() => StarMap.CreateRing(Stations, 22f, 2.3f);

        private static Voyage Depart(StarMap map, RoutePlan plan, int from, int to)
        {
            Assert.That(map.TryFindEdge(from, to, RouteEdgeKind.Safe, out RouteEdge edge), Is.True);
            plan.AddStop(edge.EdgeId);
            var voyage = new Voyage(plan);
            Assert.That(voyage.TryDepart(), Is.True);
            return voyage;
        }

        // ------------------------------------------------------------------ Yerler

        [Test]
        public void Stations_FitTheArea_AndKeepTheBigMapsShape()
        {
            const float Width = 174f, Height = 122f;
            var projection = new MapProjection(Map(), Width, Height);
            float scale = 0f;
            for (int a = 1; a <= 6; a++)
            {
                FlightVector2 p = projection.StationPoint(a);
                Assert.That(p.X, Is.InRange(-0.01f, Width + 0.01f));
                Assert.That(p.Z, Is.InRange(-0.01f, Height + 0.01f));
                for (int b = a + 1; b <= 6; b++)
                {
                    FlightVector2 q = projection.StationPoint(b);
                    float real = Mathf.Sqrt(Square(Stations[a - 1].MapX - Stations[b - 1].MapX) + Square(Stations[a - 1].MapY - Stations[b - 1].MapY));
                    float drawn = Mathf.Sqrt(Square(p.X - q.X) + Square(p.Z - q.Z));
                    scale = scale == 0f ? drawn / real : scale;
                    Assert.That(drawn / real, Is.EqualTo(scale).Within(0.001f), "Harita bir yönde ezilmemeli.");
                }
            }

            Assert.That(projection.StationPoint(2).Z, Is.LessThan(projection.StationPoint(6).Z), "Ceres, Titan'ın üstündedir.");
            Assert.That(projection.StationPoint(1).X, Is.LessThan(projection.StationPoint(4).X), "Alpha, Kepler'in solundadır.");
        }

        [Test]
        public void Ship_MovesFromOriginToDestination_AndBackWhenRewound()
        {
            StarMap map = Map();
            var projection = new MapProjection(map, 174f, 122f);
            var plan = new RoutePlan(map, 1);
            Assert.That(projection.TryGetShipPoint(new Voyage(plan), out _), Is.False, "İstasyondayken gemi çizilmez.");

            Voyage voyage = Depart(map, plan, 1, 2);
            FlightVector2 from = projection.StationPoint(1);
            FlightVector2 to = projection.StationPoint(2);
            AssertShip(projection, voyage, from.X, from.Z);
            voyage.Advance(voyage.LegLength * 0.5f);
            AssertShip(projection, voyage, (from.X + to.X) * 0.5f, (from.Z + to.Z) * 0.5f);
            voyage.RestoreProgress(voyage.LegLength * 0.25f);
            AssertShip(projection, voyage, from.X + ((to.X - from.X) * 0.25f), from.Z + ((to.Z - from.Z) * 0.25f));
        }

        /// <summary>Çizgi haritada sola da gitse, trenin üstündeki enkaz işaretin yukarısında durur.</summary>
        [TestCase(1, 2)]
        [TestCase(2, 1)]
        [TestCase(5, 6)]
        [TestCase(3, 4)]
        public void Wreck_IsAboveTheLineWhenItIsAboveTheTrain(int from, int to)
        {
            const float Distance = 13f;
            StarMap map = Map();
            var projection = new MapProjection(map, 174f, 122f);
            Assert.That(projection.TryGetSidePoint(new Voyage(new RoutePlan(map, 1)), 0f, true, Distance, out _), Is.False);

            Voyage voyage = Depart(map, new RoutePlan(map, from), from, to);
            voyage.Advance(voyage.LegLength * 0.5f);
            projection.TryGetShipPoint(voyage, out FlightVector2 ship);
            Assert.That(projection.TryGetSidePoint(voyage, 0f, true, Distance, out FlightVector2 top), Is.True);
            projection.TryGetSidePoint(voyage, 0f, false, Distance, out FlightVector2 bottom);
            Assert.That(top.Z, Is.LessThan(ship.Z), "Haritada yukarı eksi Z'dir.");
            Assert.That(bottom.Z, Is.GreaterThan(ship.Z));
            Assert.That(Mathf.Sqrt(Square(top.X - ship.X) + Square(top.Z - ship.Z)), Is.EqualTo(Distance).Within(0.01f));

            // İlerideki enkaz hedefe daha yakındır; hedefi geçen nokta istasyonda kalır
            FlightVector2 target = projection.StationPoint(to);
            projection.TryGetSidePoint(voyage, voyage.LegLength * 0.2f, true, 0f, out FlightVector2 ahead);
            Assert.That(Mathf.Sqrt(Square(target.X - ahead.X) + Square(target.Z - ahead.Z)),
                Is.LessThan(Mathf.Sqrt(Square(target.X - ship.X) + Square(target.Z - ship.Z))));
            projection.TryGetSidePoint(voyage, 100000f, true, 0f, out FlightVector2 end);
            Assert.That(end.X, Is.EqualTo(target.X).Within(0.01f));
        }

        [Test]
        public void WreckMark_FollowsTheWreckOfTheTrain()
        {
            StarMap map = Map();
            var plan = new RoutePlan(map, 1);
            Voyage voyage = Depart(map, plan, 1, 2);
            voyage.Advance(100f);
            var panel = new MiniMapPanel(map, plan, new TrackNetwork(map, Locks, 1, EconomyRules.Default), voyage);
            var chain = new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: East);
            Assert.That(panel.TryGetWreck(null, out _), Is.False);
            Assert.That(panel.TryGetWreck(chain, out _), Is.False, "Enkaz yokken işaret çizilmez.");

            panel.TryGetShip(out Vector2 ship);
            foreach (bool isTop in new[] { true, false })
            {
                chain.SpawnWreckInLane(
                    new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f), new FlightVector2(0f, 0f), East, 0f,
                    DerelictRevealOutcome.None, DerelictHintKind.HeavyMetal, isTop);
                Assert.That(panel.TryGetWreck(chain, out Vector2 wreck), Is.True);
                Assert.That(wreck.y < ship.y, Is.EqualTo(isTop));
                chain.RemoveFreeWreck();
            }
        }

        [Test]
        public void SingleStation_DoesNotBreakTheMap_AndBadInputThrows()
        {
            var map = new StarMap(1, 0);
            Assert.Throws<ArgumentException>(() => new MapProjection(map, 10f, 10f));
            map.AddNode(new StarNode(1, "Tek", 5f, 5f));
            FlightVector2 point = new MapProjection(map, 100f, 50f).StationPoint(1);
            Assert.That(point.X, Is.EqualTo(50f));
            Assert.That(point.Z, Is.EqualTo(25f));
            Assert.Throws<ArgumentNullException>(() => new MapProjection(null, 10f, 10f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MapProjection(map, 0f, 10f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MapProjection(map, 10f, 10f).StationPoint(9));
        }

        // ------------------------------------------------------------------ Panel

        [Test]
        public void LockedStations_AreQuestionMarks_UntilTheirTrackIsBought()
        {
            StarMap map = Map();
            var tracks = new TrackNetwork(map, Locks, 1, EconomyRules.Default);
            var plan = new RoutePlan(map, 1);
            var panel = new MiniMapPanel(map, plan, tracks, new Voyage(plan));
            Assert.That(panel.LabelOf(1), Is.EqualTo("Alpha"));
            Assert.That(panel.LabelOf(3), Is.EqualTo("?"));
            Assert.That(panel.LabelOf(5), Is.EqualTo("?"));

            Assert.That(tracks.TryBuy(3, true, new CreditWallet(100000)), Is.EqualTo(TrackPurchaseResult.Success));
            Assert.That(panel.LabelOf(3), Is.EqualTo("Helios"));
            Assert.That(panel.LabelOf(5), Is.EqualTo("?"));
        }

        [TestCase(GameScreen.FlightHud, false, false, true)]
        [TestCase(GameScreen.FlightHud, true, false, false)]
        [TestCase(GameScreen.FlightHud, false, true, false)]
        [TestCase(GameScreen.StarMapEditor, false, false, false)]
        [TestCase(GameScreen.PauseMenu, false, false, false)]
        [TestCase(GameScreen.Station, false, false, false)]
        [TestCase(GameScreen.Leaderboard, false, false, false)]
        [TestCase(GameScreen.Victory, false, false, false)]
        [TestCase(GameScreen.FuelRescue, false, false, false)]
        [TestCase(GameScreen.Intro, false, false, false)]
        [TestCase(GameScreen.StoryNote, false, false, false)]
        public void Map_IsShownOnlyInFlight_WithNoOtherScreen(GameScreen screen, bool docked, bool gameOver, bool shown)
            => Assert.That(MiniMapPanel.IsShownOn(screen, docked, gameOver), Is.EqualTo(shown));

        [Test]
        public void Map_StaysInsideTheScreen_AndClearOfTheWagonBarAndAlerts()
        {
            foreach (float width in new[] { 700f, 800f, 1024f, 1200f, 1280f, 1440f, 1600f, 2100f, 2800f })
            {
                foreach (float height in new[] { 600f, 720f, 900f })
                {
                    for (int count = 1; count <= 16; count++)
                    {
                        Rect bar = new WagonBarLayout(width, height, count, count > 12).Panel;
                        for (int alerts = 0; alerts <= SystemAlerts.MaxVisibleAlerts; alerts++)
                        {
                            // Uyarı şeritleri: her biri 26 yüksek, aralarında 3 boşluk
                            float alertBottom = alerts == 0 ? bar.yMax : bar.yMax + 6f + (alerts * 29f) - 3f;
                            var alert = new Rect((width - AlertBanners.Width) * 0.5f, bar.yMax, AlertBanners.Width, alertBottom - bar.yMax);
                            Rect map = MiniMapPanel.Place(width, bar.x, bar.yMax, alertBottom);
                            string where = width + "x" + height + ", " + count + " vagon, " + alerts + " uyarı";
                            Assert.That(Overlaps(map, bar), Is.False, where + ": vagon çubuğu");
                            Assert.That(alerts > 0 && Overlaps(map, alert), Is.False, where + ": kırmızı uyarı");
                            Assert.That(map.x, Is.GreaterThanOrEqualTo(10f));
                            Assert.That(map.xMax, Is.LessThan(width - FlightHudScreen.CreditPanelWidth - 10f), where + ": kredi paneli");
                        }
                    }
                }
            }
        }

        [TestCase(1600f)]
        [TestCase(1280f)]
        public void Map_SitsInTheTopLeftCorner_WithAFullTrain(float width)
        {
            Rect bar = new WagonBarLayout(width, width * 9f / 16f, ShipChain.MaxChainLength, false).Panel;
            Assert.That(MiniMapPanel.Place(width, bar.x, bar.yMax, bar.yMax).y, Is.EqualTo(8f));
        }

        [Test]
        public void ThreatLabels_SlideUnderTheMap()
        {
            var map = new Rect(10f, 8f, MiniMapPanel.Width, MiniMapPanel.Height);
            Assert.That(MiniMapPanel.KeepClear(new Rect(50f, 106f, 102f, 24f), map), Is.GreaterThanOrEqualTo(map.yMax));
            Assert.That(MiniMapPanel.KeepClear(new Rect(50f, 400f, 102f, 24f), map), Is.EqualTo(400f));
            Assert.That(MiniMapPanel.KeepClear(new Rect(600f, 106f, 102f, 24f), map), Is.EqualTo(106f));
            Assert.That(MiniMapPanel.KeepClear(new Rect(10f, 106f, 102f, 24f), default), Is.EqualTo(106f), "Harita gizliyken yazı kaymaz.");
        }

        [Test]
        public void Colors_AreNavyAndCyan_NeverYellow()
        {
            foreach (Color color in new[] { MiniMapPanel.Background, MiniMapPanel.SafeLine, MiniMapPanel.ShortcutLine, MiniMapPanel.RouteLine, MiniMapPanel.WreckMark })
            {
                Assert.That(color.b, Is.GreaterThan(color.r), "Mavi, kırmızıdan baskın olmalı.");
            }
        }

        [Test]
        public void Queries_DoNotAllocate()
        {
            StarMap map = Map();
            var tracks = new TrackNetwork(map, Locks, 1, EconomyRules.Default);
            var plan = new RoutePlan(map, 1);
            Voyage voyage = Depart(map, plan, 1, 2);
            var panel = new MiniMapPanel(map, plan, tracks, voyage);
            var chain = new ShipChain(ModuleSpec.CreateHull());
            chain.SpawnWreckInLane(
                new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f), new FlightVector2(0f, 0f), 0f, 5f, DerelictRevealOutcome.None,
                DerelictHintKind.HeavyMetal);
            TestDelegate run = () =>
            {
                panel.TryGetShip(out _);
                panel.TryGetWreck(chain, out _);
                panel.LabelOf(2);
                panel.LabelOf(4);
                MiniMapPanel.Place(1600f, 300f, 80f, 80f);
            };
            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }

        private static float Square(float value) => value * value;

        private static bool Overlaps(Rect a, Rect b) => a.x < b.xMax && b.x < a.xMax && a.y < b.yMax && b.y < a.yMax;

        private static void AssertShip(MapProjection projection, Voyage voyage, float x, float z)
        {
            Assert.That(projection.TryGetShipPoint(voyage, out FlightVector2 ship), Is.True);
            Assert.That(ship.X, Is.EqualTo(x).Within(0.01f));
            Assert.That(ship.Z, Is.EqualTo(z).Within(0.01f));
        }
    }
}
