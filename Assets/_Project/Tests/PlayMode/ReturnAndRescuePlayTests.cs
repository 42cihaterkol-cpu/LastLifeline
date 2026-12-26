using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Kalkıştan sonra aynı istasyona dönüş, geride kalan vagonların silinmesi ve kokpit canı bitince açılan yardım sorusu.</summary>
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
        public IEnumerator WagonsLeftBehind_DisappearAtTheStation()
        {
            yield return LoadGame();
            Assert.That(Chain.AttachedCount, Is.GreaterThan(2), "Bu test en az 2 vagon ister.");
            Depart(threats: false);
            yield return WaitSteps(5);
            int lostId = Chain.Attached.Tail.Value.ModuleId;
            Assert.That(Chain.TryBreakAfter(Chain.Hull.Next), Is.True);
            Input.Press(Keys.dKey);
            yield return WaitSteps(50);
            Assert.That(Chain.HasDetachedSegment, Is.True, "Vagonlar istasyondan önce kaybolmamalı.");

            // Uzun yol beklenmez: tren etabın sonuna alınır, varış oyunun kendi akışıyla olur
            Hud.RestoreVoyage(100000f, Ship.CurrentState.CorridorDistance);
            float deadline = Time.time + 5f;
            while (Hud.IsVoyageActive && Time.time < deadline)
            {
                yield return null;
            }

            Input.Release(Keys.dKey);
            Assert.That(Hud.Plan.IsDocked, Is.True, "Tren istasyona yanaşamadı.");
            Assert.That(Chain.HasDetachedSegment, Is.False, "Geride kalan vagonlar silinmedi.");
            Assert.That(Chain.AttachedCount, Is.EqualTo(2));
            yield return null;
            Assert.That(Wagons.GetView(lostId).gameObject.activeSelf, Is.False, "Kaybolan vagonun modeli hâlâ görünüyor.");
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
