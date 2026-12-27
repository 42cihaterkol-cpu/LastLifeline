using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Görevler: üçü birden bitince zafer, panel yazıları ve seferdeki alt panellerin
    /// üst üste binmemesi.
    /// </summary>
    public class MissionTests
    {
        private static VictoryRules GameRules() => new VictoryRules(6, 10000, 3);

        // ------------------------------------------------------------------ Kural

        [Test]
        public void Victory_NeedsAllThreeMissions_WhicheverComesLast()
        {
            VictoryRules rules = GameRules();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(rules.RecordOpening(), Is.False);
            }

            Assert.That(rules.IsDone(Mission.OpenStations), Is.True);
            for (int station = 1; station <= 6; station++)
            {
                Assert.That(rules.RecordDelivery(station, 1000), Is.False);
            }

            Assert.That(rules.IsDone(Mission.ServeStations), Is.True);
            Assert.That(rules.IsDone(Mission.EarnCredits), Is.False);
            Assert.That(rules.RecordDelivery(1, 3999), Is.False);
            Assert.That(rules.RecordDelivery(1, 1), Is.True);
            Assert.That(rules.IsComplete, Is.True);
            Assert.That(rules.RecordDelivery(1, 500), Is.False, "Zafer bir kez bildirilir.");
            Assert.That(rules.RecordOpening(), Is.False);
        }

        [Test]
        public void LastOpening_CanCompleteTheGame()
        {
            var rules = new VictoryRules(1, 100, 2);
            rules.RecordOpening();
            Assert.That(rules.RecordDelivery(1, 100), Is.False);
            Assert.That(rules.IsComplete, Is.False);
            Assert.That(rules.RecordOpening(), Is.True);
        }

        [Test]
        public void ProgressAndTargets_MatchTheMissions()
        {
            VictoryRules rules = GameRules();
            rules.RecordOpening();
            rules.RecordDelivery(4, 300);
            rules.RecordDelivery(4, 200);
            Assert.That(rules.ProgressOf(Mission.OpenStations), Is.EqualTo(1));
            Assert.That(rules.ProgressOf(Mission.ServeStations), Is.EqualTo(1));
            Assert.That(rules.ProgressOf(Mission.EarnCredits), Is.EqualTo(500));
            Assert.That(rules.TargetOf(Mission.OpenStations), Is.EqualTo(3));
            Assert.That(rules.TargetOf(Mission.ServeStations), Is.EqualTo(6));
            Assert.That(rules.TargetOf(Mission.EarnCredits), Is.EqualTo(10000));
            Assert.That(Enum.GetValues(typeof(Mission)).Length, Is.EqualTo(VictoryRules.MissionCount));
        }

        [Test]
        public void Victory_AlsoNeedsTheWrecks_AndTheLastWreckCanCompleteIt()
        {
            var rules = new VictoryRules(1, 100, 0, 5);
            Assert.That(rules.RecordDelivery(1, 100), Is.False, "Enkazlar eksikken zafer olmaz.");
            for (int i = 0; i < 4; i++)
            {
                Assert.That(rules.RecordWreck(), Is.False);
            }

            Assert.That(rules.ProgressOf(Mission.DeliverWrecks), Is.EqualTo(4));
            Assert.That(rules.TargetOf(Mission.DeliverWrecks), Is.EqualTo(5));
            Assert.That(rules.IsComplete, Is.False);
            Assert.That(rules.RecordWreck(), Is.True);
            Assert.That(rules.RecordWreck(), Is.False, "Zafer bir kez bildirilir.");
        }

        [Test]
        public void WrecksFirst_ThenMoney_CompletesOnTheDelivery()
        {
            var rules = new VictoryRules(1, 100, 0, 1);
            Assert.That(rules.RecordWreck(), Is.False);
            Assert.That(rules.RecordDelivery(1, 100), Is.True);
        }

        [Test]
        public void BadWreckTarget_IsRejected()
            => Assert.Throws<ArgumentOutOfRangeException>(() => new VictoryRules(6, 100, 3, -1));

        [TestCase(-1)]
        [TestCase(64)]
        public void BadOpeningTarget_IsRejected(int openings)
            => Assert.Throws<ArgumentOutOfRangeException>(() => new VictoryRules(6, 100, openings));

        // ------------------------------------------------------------------ Panel

        [Test]
        public void Panel_NamesTheMissions_AndStartsEmpty()
        {
            var panel = new MissionPanel(GameRules());
            Assert.That(panel.TitleOf(Mission.OpenStations), Is.EqualTo("Kilitli istasyonları aç"));
            Assert.That(panel.TitleOf(Mission.ServeStations), Is.EqualTo("Her istasyona yük teslim et"));
            Assert.That(panel.TitleOf(Mission.EarnCredits), Is.EqualTo("Teslimatlardan toplam 10.000 kr kazan"));
            Assert.That(panel.ProgressOf(Mission.OpenStations), Is.EqualTo("0/3"));
            Assert.That(panel.ProgressOf(Mission.ServeStations), Is.EqualTo("0/6"));
            Assert.That(panel.ProgressOf(Mission.EarnCredits), Is.EqualTo("0/10.000"));
            Assert.That(panel.IsDone(Mission.OpenStations), Is.False);
        }

        [Test]
        public void Panel_ShowsTheWreckMission()
        {
            var rules = new VictoryRules(6, 10000, 3, 5);
            var panel = new MissionPanel(rules);
            Assert.That(panel.TitleOf(Mission.DeliverWrecks), Is.EqualTo("5 enkaz bul ve istasyona ulaştır"));
            Assert.That(panel.ProgressOf(Mission.DeliverWrecks), Is.EqualTo("0/5"));
            for (int i = 0; i < 6; i++)
            {
                rules.RecordWreck();
            }

            panel.Refresh(rules);
            Assert.That(panel.ProgressOf(Mission.DeliverWrecks), Is.EqualTo("5/5"));
            Assert.That(panel.IsDone(Mission.DeliverWrecks), Is.True);
        }

        [Test]
        public void EveryRow_FitsInsideThePanel()
            => Assert.That(MissionPanel.ContentHeight, Is.LessThanOrEqualTo(FlightHudLayout.SideHeight));

        [Test]
        public void Panel_FollowsTheProgress_AndStopsAtTheTarget()
        {
            VictoryRules rules = GameRules();
            var panel = new MissionPanel(rules);
            rules.RecordDelivery(2, 1250);
            Assert.That(panel.ProgressOf(Mission.EarnCredits), Is.EqualTo("0/10.000"), "Yazı yalnızca Refresh ile değişir.");
            panel.Refresh(rules);
            Assert.That(panel.ProgressOf(Mission.EarnCredits), Is.EqualTo("1.250/10.000"));
            Assert.That(panel.ProgressOf(Mission.ServeStations), Is.EqualTo("1/6"));

            rules.RecordDelivery(2, 9000);
            panel.Refresh(rules);
            Assert.That(panel.ProgressOf(Mission.EarnCredits), Is.EqualTo("10.000/10.000"));
            Assert.That(panel.IsDone(Mission.EarnCredits), Is.True);
            Assert.That(panel.IsDone(Mission.ServeStations), Is.False);
        }

        [Test]
        public void Refresh_WithoutProgress_DoesNotAllocate()
        {
            VictoryRules rules = GameRules();
            rules.RecordDelivery(2, 1250);
            var panel = new MissionPanel(rules);
            string before = panel.ProgressOf(Mission.EarnCredits);
            TestDelegate refresh = () => panel.Refresh(rules);
            refresh();
            Assert.That(refresh, Is.Not.AllocatingGCMemory());
            Assert.That(panel.ProgressOf(Mission.EarnCredits), Is.SameAs(before));
        }

        // ------------------------------------------------------------------ Yerleşim

        [TestCase(700f)]
        [TestCase(800f)]
        [TestCase(1024f)]
        [TestCase(1125f)]
        [TestCase(1200f)]
        [TestCase(1280f)]
        [TestCase(1440f)]
        [TestCase(1600f)]
        [TestCase(2100f)]
        [TestCase(2800f)]
        public void FlightPanels_NeverOverlap_AndStayOnTheScreen(float width)
        {
            const float Height = 900f;
            var layout = new FlightHudLayout(width, Height);
            Rect[] rects = { layout.Keys, layout.Center, layout.Missions, layout.Footer };
            for (int i = 0; i < rects.Length; i++)
            {
                Assert.That(rects[i].x, Is.GreaterThanOrEqualTo(9.99f));
                Assert.That(rects[i].x + rects[i].width, Is.LessThanOrEqualTo(width - 9.99f));
                Assert.That(rects[i].y + rects[i].height, Is.LessThanOrEqualTo(Height - 7.99f));
                for (int j = i + 1; j < rects.Length; j++)
                {
                    bool apart = rects[i].x + rects[i].width <= rects[j].x || rects[j].x + rects[j].width <= rects[i].x
                        || rects[i].y + rects[i].height <= rects[j].y || rects[j].y + rects[j].height <= rects[i].y;
                    Assert.That(apart, Is.True, "Panel " + i + " ile " + j + " çakışıyor.");
                }
            }

            Assert.That(layout.Keys.x, Is.LessThan(layout.Center.x));
            Assert.That(layout.Center.x, Is.LessThan(layout.Missions.x));
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1280f, 720f)]
        [TestCase(1024f, 768f)]
        [TestCase(2560f, 1440f)]
        public void ThreatLabels_StayAboveThePanels(float width, float height)
        {
            float scale = FlightHudLayout.ScaleFor(height);
            var layout = new FlightHudLayout(width / scale, height / scale);
            float top = FlightHudLayout.TopInPixels(width, height);
            Assert.That(top, Is.LessThanOrEqualTo((layout.Keys.y * scale) + 0.01f));
            Assert.That(top, Is.LessThanOrEqualTo((layout.Footer.y * scale) + 0.01f));
            Assert.That(top, Is.GreaterThan(height * 0.6f), "Yazılar ekranın ortasına çıkmamalı.");
        }
    }
}
