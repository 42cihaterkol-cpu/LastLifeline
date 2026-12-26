using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Hikâye: giriş yazısı yeni oyunda bir kez çıkar; enkaz kayıtları istasyonda art arda okunur, geri sarılan enkaz sayılmaz.</summary>
    public sealed class StoryPlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator Intro_OpensOnce_AndHoldsTheGameUntilClosed()
        {
            SceneManager.LoadScene(GameScene);
            yield return null;
            yield return null;
            FindGameObjects();
            Assert.That(Top(), Is.EqualTo(GameScreen.Intro));
            Assert.That(Time.timeScale, Is.EqualTo(0f), "Yazı okunurken zaman durmalı.");

            Input.Press(Keys.dKey);
            yield return null;
            Input.Release(Keys.dKey);
            Assert.That(Top(), Is.EqualTo(GameScreen.Intro), "Gaz tuşu girişi kapatmamalı.");

            Hud.HandleBackOrPause();
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.FlightHud));
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // Kalkıp aynı istasyona dönmek yeni oyun değildir
            Depart(threats: false);
            yield return SailToTheStation();
            Assert.That(Top(), Is.Not.EqualTo(GameScreen.Intro));
        }

        [UnityTest]
        public IEnumerator TwoWrecks_ShowTheirNotesAtTheStation_OneAfterTheOther()
        {
            yield return LoadGame();
            Depart(threats: false);
            yield return WaitSteps(5);
            yield return AttachWreck(DerelictRevealOutcome.SparePartsFreight);
            yield return AttachWreck(DerelictRevealOutcome.None);
            Assert.That(Hud.StoryLog.Found, Is.EqualTo(0), "Kayıt yolda açılmamalı.");
            Assert.That(Top(), Is.EqualTo(GameScreen.FlightHud));

            yield return SailToTheStation();
            Assert.That(Top(), Is.EqualTo(GameScreen.StoryNote));
            Assert.That(Hud.StoryLog.Found, Is.EqualTo(2));
            Assert.That(Hud.StoryLog.Current, Is.EqualTo(0));
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0f), "Not okunurken zaman durmalı.");

            Hud.HandleBackOrPause();
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.StoryNote), "İkinci not ilkinin ardından gelmeli.");
            Assert.That(Hud.StoryLog.Current, Is.EqualTo(1));

            Hud.HandleBackOrPause();
            yield return null;
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.FlightHud));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator RewoundWreck_GivesNoNote()
        {
            yield return LoadGame();
            var compass = Object.FindAnyObjectByType<TimeCompassController>();
            Depart(threats: false);
            yield return WaitSteps(60);
            int wagons = Chain.AttachedCount;
            yield return AttachWreck(DerelictRevealOutcome.SparePartsFreight);
            Assert.That(Chain.AttachedCount, Is.EqualTo(wagons + 1));

            // Sefer 10 saniyeden kısa: Z basılı kalınca kalkış anına, yani enkazdan öncesine dönülür
            Input.Press(Keys.zKey);
            float deadline = Time.time + 10f;
            while (!compass.IsRewinding && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(compass.IsRewinding, Is.True, "Geri sarma başlamadı.");
            while (compass.IsRewinding && Time.time < deadline)
            {
                yield return null;
            }

            Input.Release(Keys.zKey);
            Assert.That(Chain.AttachedCount, Is.EqualTo(wagons));

            yield return SailToTheStation();
            Assert.That(Hud.StoryLog.Found, Is.EqualTo(0));
            Assert.That(Top(), Is.EqualTo(GameScreen.FlightHud));
        }

        private IEnumerator AttachWreck(DerelictRevealOutcome outcome)
        {
            int wagons = Chain.AttachedCount;
            ModuleDefinition definition = Station.FindPurchasable(WreckSchedule.KindOf(outcome));
            Assert.That(Wagons.SpawnWreck(definition, 0f, outcome) != null, "Enkaz bırakılamadı.");
            Assert.That(Chain.TryStartSalvage(Ship.CurrentState.Speed), Is.EqualTo(SalvageBlock.None));
            float deadline = Time.time + 10f;
            while (Chain.AttachedCount == wagons && Time.time < deadline)
            {
                yield return FixedStep;
            }

            Assert.That(Chain.AttachedCount, Is.EqualTo(wagons + 1), "Enkaz bağlanmadı.");
        }

        /// <summary>Uzun yol beklenmez: tren etabın sonuna alınır, varış oyunun kendi akışıyla olur.</summary>
        private IEnumerator SailToTheStation()
        {
            Hud.RestoreVoyage(100000f, Ship.CurrentState.CorridorDistance);
            Input.Press(Keys.dKey);
            float deadline = Time.time + 5f;
            while (Hud.IsVoyageActive && Time.time < deadline)
            {
                yield return null;
            }

            Input.Release(Keys.dKey);
            Assert.That(Hud.Plan.IsDocked, Is.True, "Tren istasyona yanaşamadı.");
        }

        private GameScreen Top()
        {
            Assert.That(Hud.ScreenStack.TryPeek(out GameScreen top), Is.True);
            return top;
        }
    }
}
