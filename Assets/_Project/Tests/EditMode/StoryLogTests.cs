using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Enkaz kayıtları: istasyona ulaşan enkaz sayısı kadar, sırayla ve art arda okunur,
    /// sonuncudan sonra tekrar etmez. Ulaşmayan enkaz ve oyuncunun kendi kopan vagonu sayılmaz.
    /// </summary>
    public class StoryLogTests
    {
        private const float East = 1.5707964f;

        private static ModuleSpec Freight() => new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);

        private static ShipChain Train(int wagons)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < wagons; i++)
            {
                chain.AddModuleLast(Freight());
            }

            chain.UpdateFollow(new FlightVector2(0f, 0f), East, 0f);
            return chain;
        }

        private static void Attach(ShipChain chain, DerelictRevealOutcome outcome)
        {
            Assert.That(chain.SpawnWreckInLane(Freight(), new FlightVector2(0f, 0f), East, 0f, outcome, WreckSchedule.HintOf(outcome)),
                Is.Not.Null);
            Assert.That(chain.TryStartSalvage(0f), Is.EqualTo(SalvageBlock.None));
            for (int i = 0; i < 500; i++)
            {
                if (chain.StepSalvage(0.02f, 0f) == SalvageStep.Attached)
                {
                    chain.UpdateFollow(new FlightVector2(0f, 0f), East, 0f);
                    return;
                }
            }

            Assert.Fail("Enkaz bağlanmadı.");
        }

        // ------------------------------------------------------------------ Sıra

        [Test]
        public void Logs_ComeInOrder_AndNeverRepeat()
        {
            var log = new StoryLog(5);
            Assert.That(log.HasNote, Is.False);
            Assert.That(log.Current, Is.EqualTo(-1));
            for (int i = 0; i < 5; i++)
            {
                Assert.That(log.Deliver(DerelictRevealOutcome.None), Is.True);
                Assert.That(log.Current, Is.EqualTo(i));
                Assert.That(log.Close(), Is.False);
                Assert.That(log.HasNote, Is.False);
            }

            Assert.That(log.Deliver(DerelictRevealOutcome.IntactBioCargo), Is.False, "5. kayıttan sonra yeni kayıt yok.");
            Assert.That(log.HasNote, Is.False);
            Assert.That(log.Found, Is.EqualTo(5));
        }

        [Test]
        public void TwoWrecksAtOnce_AreReadOneAfterTheOther_WithTheirOwnSource()
        {
            var log = new StoryLog(5);
            log.Deliver(DerelictRevealOutcome.SurvivingPassengers);
            log.Close();
            log.Deliver(DerelictRevealOutcome.SpoiledBioCargo);
            log.Deliver(DerelictRevealOutcome.SparePartsFreight);

            Assert.That(log.Current, Is.EqualTo(1));
            Assert.That(log.Source, Is.EqualTo(DerelictRevealOutcome.SpoiledBioCargo));
            Assert.That(log.Close(), Is.True, "İkinci not bekliyor.");
            Assert.That(log.Current, Is.EqualTo(2));
            Assert.That(log.Source, Is.EqualTo(DerelictRevealOutcome.SparePartsFreight));
            Assert.That(log.Close(), Is.False);
        }

        [Test]
        public void ThreeWrecks_WithOneLogLeft_ShowOnlyThatOne()
        {
            var log = new StoryLog(5);
            for (int i = 0; i < 4; i++)
            {
                log.Deliver(DerelictRevealOutcome.None);
                log.Close();
            }

            log.Deliver(DerelictRevealOutcome.IntactBioCargo);
            log.Deliver(DerelictRevealOutcome.None);
            log.Deliver(DerelictRevealOutcome.None);
            Assert.That(log.Current, Is.EqualTo(4));
            Assert.That(log.Source, Is.EqualTo(DerelictRevealOutcome.IntactBioCargo));
            Assert.That(log.Close(), Is.False);
        }

        [Test]
        public void ClosingNothing_IsHarmless_AndBadTotalThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new StoryLog(-1));
            var log = new StoryLog(0);
            Assert.That(log.Close(), Is.False);
            Assert.That(log.Deliver(DerelictRevealOutcome.None), Is.False);
            Assert.That(log.Source, Is.EqualTo(DerelictRevealOutcome.None));
        }

        [Test]
        public void StoryLog_DoesNotAllocate()
        {
            var log = new StoryLog(100000);
            TestDelegate run = () =>
            {
                log.Deliver(DerelictRevealOutcome.None);
                log.Deliver(DerelictRevealOutcome.None);
                log.Close();
                log.Close();
            };
            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }

        // ------------------------------------------------------------------ Hangi enkaz sayılır

        [Test]
        public void OnlyAttachedWrecks_ReachTheStation()
        {
            ShipChain chain = Train(2);
            Attach(chain, DerelictRevealOutcome.None);
            Attach(chain, DerelictRevealOutcome.SparePartsFreight);
            Assert.That(chain.SpawnWreckInLane(Freight(), new FlightVector2(0f, 0f), East, 0f, DerelictRevealOutcome.None,
                DerelictHintKind.HeavyMetal), Is.Not.Null);
            Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(2), "Bağlanmayan enkaz sayılmaz.");
            Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(0), "Aynı enkaz sonraki istasyonda yeniden sayılmaz.");
        }

        [Test]
        public void OwnBrokenWagon_RecoupledLater_IsNotAWreck()
        {
            ShipChain chain = Train(3);
            Assert.That(chain.TryBreakAfter(chain.Hull.Next), Is.True);
            chain.StepDetached(2f, 1f);
            Assert.That(chain.TryRecouple(), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(4));
            Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(0));
        }

        [Test]
        public void WreckBrokenOffAndLeftBehind_IsNotCounted()
        {
            ShipChain chain = Train(1);
            Attach(chain, DerelictRevealOutcome.IntactBioCargo);
            Assert.That(chain.TryBreakAfter(chain.Hull.Next), Is.True);
            Assert.That(chain.AbandonDetached(), Is.EqualTo(1));
            Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(0));
        }

        [Test]
        public void Rewind_BeforeTheAttach_TakesTheWreckOutOfTheCount()
        {
            ShipChain chain = Train(1);
            var flight = new ShipFlightState(default, default, East, 0f, 50f, 100f);
            var recorder = new BlackBoxRecorder();
            recorder.Record(chain, in flight, 1f);
            Attach(chain, DerelictRevealOutcome.None);
            recorder.Record(chain, in flight, 2f);

            Assert.That(recorder.TryRewind(chain, 2, out _, out _), Is.True);
            chain.RemoveFreeWreck();
            Assert.That(chain.InspectDerelictsOnDock(), Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ Ekran

        [Test]
        public void Screens_KeepTheirStoryText()
        {
            Assert.That(new IntroScreen(new MenuWindow(), "giriş").Text, Is.EqualTo("giriş"));
            Assert.That(new VictoryScreen(new MenuWindow(), "zafer").StoryText, Is.EqualTo("zafer"));
            Assert.That(new VictoryScreen(new MenuWindow()).StoryText, Is.Empty);
        }
    }
}
