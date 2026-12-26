using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;

namespace Game.Tests.PlayMode
{
    /// <summary>Liderlik tablosu Esc menüsünden açılır, sefer durmaya devam eder ve kapanınca Esc menüsüne dönülür.</summary>
    public sealed class PauseLeaderboardPlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator Leaderboard_OpensOverThePauseMenu_AndGoesBackToIt()
        {
            yield return LoadGame();
            Depart(threats: false);
            yield return WaitSteps(5);

            Hud.HandleBackOrPause();
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.PauseMenu));
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            Hud.OpenLeaderboard();
            yield return null;
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.Leaderboard));
            Assert.That(Time.timeScale, Is.EqualTo(0f), "Tabloya bakarken sefer durmalı.");

            Hud.HandleBackOrPause();
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.PauseMenu));

            Hud.HandleBackOrPause();
            yield return null;
            yield return null;
            Assert.That(Top(), Is.EqualTo(GameScreen.FlightHud));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private GameScreen Top()
        {
            Assert.That(Hud.ScreenStack.TryPeek(out GameScreen top), Is.True);
            return top;
        }
    }
}
