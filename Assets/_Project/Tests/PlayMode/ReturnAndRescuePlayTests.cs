using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Kalkıştan sonra aynı istasyona dönüş ve kokpit canı bitince açılan yardım sorusu.</summary>
    public sealed class ReturnAndRescuePlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator ReversingToTheOrigin_DocksThere_AndTheRouteStays()
        {
            yield return LoadGame();
            int origin = Hud.Plan.StartNodeId;
            Depart(threats: false);
            Hud.RestoreVoyage(3f, Ship.CurrentState.CorridorDistance);

            Input.Press(Keys.aKey);
            float deadline = Time.time + 20f;
            while (Hud.IsVoyageActive && Time.time < deadline)
            {
                yield return null;
            }

            Input.Release(Keys.aKey);
            Assert.That(Hud.IsVoyageActive, Is.False, "Tren 20 saniyede geri dönemedi.");
            Assert.That(Hud.Plan.IsDocked, Is.True);
            Assert.That(Hud.Plan.StartNodeId, Is.EqualTo(origin));
            Assert.That(Hud.Plan.EdgeCount, Is.EqualTo(1), "Rota silinmemeli.");
            yield return null;

            Hud.DepartStation();
            if (Hud.Plan.IsDocked)
            {
                Hud.DepartStation();
            }

            Assert.That(Hud.IsVoyageActive, Is.True, "Yeniden kalkılamadı.");
        }

        [UnityTest]
        public IEnumerator LostHull_StopsTheGame_AndAsksForHelp()
        {
            yield return LoadGame();
            Depart(threats: false);
            yield return WaitSteps(5);
            Chain.ApplyDamage(Chain.Hull, 100000f);
            yield return null;
            yield return null;

            Assert.That(Hud.IsGameOver, Is.False, "Oyuncuya sorulmadan oyun bitmemeli.");
            Assert.That(Hud.IsWaitingForTanker, Is.True);
            Assert.That(Hud.CanUseTimeCompass, Is.False);
            Assert.That(Hud.ScreenStack.TryPeek(out GameScreen top) && top == GameScreen.FuelRescue, Is.True, "Soru açılmadı.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
        }
    }
}
