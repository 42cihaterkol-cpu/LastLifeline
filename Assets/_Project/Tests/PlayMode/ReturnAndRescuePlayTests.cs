using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Collections;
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

        /// <summary>Yeni yük vagonu alabilecek oyuncuya istasyon yardım etmez: geride kalan vagonlar gider, tren kısa kalır.</summary>
        [UnityTest]
        public IEnumerator WagonsLeftBehind_DisappearAtTheStation()
        {
            yield return LoadGame();
            SetCredits(FreightPrice);
            int lostId = Chain.Attached.Tail.Value.ModuleId;
            yield return LeaveBehindAndDock(Chain.Hull.Next);

            Assert.That(Chain.AttachedCount, Is.EqualTo(2));
            Assert.That(Hud.Credits, Is.EqualTo(FreightPrice));
            yield return null;
            AssertGone(lostId);
        }

        /// <summary>Tek yük vagonunu geride bırakan ve yenisini alamayan oyuncu: eskisi yine gider, yerine boş bir vagon gelir.</summary>
        [UnityTest]
        public IEnumerator LastCargoWagonLeftBehind_IsReplacedOnce_IfThePlayerCannotBuyOne()
        {
            yield return LoadGame();
            SetCredits(FreightPrice - 1);
            int turretId = Chain.Hull.Next.Value.ModuleId;
            int lostId = Chain.Attached.Tail.Value.ModuleId;
            yield return LeaveBehindAndDock(Chain.Hull.Next);

            Assert.That(Chain.AttachedCount, Is.EqualTo(3), "Yalnızca bir vagon verilmeli.");
            Assert.That(Chain.Hull.Next.Value.ModuleId, Is.EqualTo(turretId));
            ShipModuleState given = Chain.Attached.Tail.Value;
            Assert.That(given.Kind, Is.EqualTo(ModuleKind.Freight));
            Assert.That(given.ModuleId, Is.Not.EqualTo(lostId), "Geride kalan vagon geri gelmemeli.");
            Assert.That(given.HasPayload, Is.False, "Geride kalan yük geri gelmemeli.");
            Assert.That(Hud.Credits, Is.EqualTo(FreightPrice - 1), "Vagon bedava, kaybolan yük ücretsiz olmalı.");
            yield return WaitSteps(50);
            Assert.That(Chain.AttachedCount, Is.EqualTo(3), "İstasyonda beklerken yeni vagon gelmemeli.");
            AssertGone(lostId);
        }

        /// <summary>Trende çalışan bir yük vagonu kaldıysa, oyuncunun parası olmasa da istasyon vagon vermez.</summary>
        [UnityTest]
        public IEnumerator BrokePlayer_WithACargoWagonLeft_GetsNoWagon()
        {
            yield return LoadGame();
            Wagons.AttachModuleLast(Station.FindPurchasable(ModuleKind.Freight));
            SetCredits(0);
            DLNode<ShipModuleState> kept = Chain.Hull.Next.Next;
            int keptId = kept.Value.ModuleId;
            int lostId = Chain.Attached.Tail.Value.ModuleId;
            Assert.That(keptId, Is.Not.EqualTo(lostId));
            yield return LeaveBehindAndDock(kept);

            Assert.That(Chain.AttachedCount, Is.EqualTo(3));
            Assert.That(Chain.Attached.Tail.Value.ModuleId, Is.EqualTo(keptId));
            yield return null;
            AssertGone(lostId);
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

        private int FreightPrice => Station.FindPurchasable(ModuleKind.Freight).BasePrice;

        private void SetCredits(int credits)
        {
            Assert.That(Hud.Wallet.TrySpend(Hud.Credits), Is.True);
            Hud.Wallet.Earn(credits);
            Assert.That(Hud.Credits, Is.EqualTo(credits));
        }

        /// <summary>Kalkar, verilen vagonun arkasını koparıp geride bırakır ve istasyona varır.</summary>
        private IEnumerator LeaveBehindAndDock(DLNode<ShipModuleState> lastKept)
        {
            Depart(threats: false);
            yield return WaitSteps(5);
            Assert.That(Chain.TryBreakAfter(lastKept), Is.True);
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
        }

        private void AssertGone(int moduleId)
        {
            Assert.That(Chain.ContainsModule(moduleId), Is.False, "Geride kalan vagon hâlâ zincirde.");
            Assert.That(Wagons.GetView(moduleId).gameObject.activeSelf, Is.False, "Kaybolan vagonun modeli hâlâ görünüyor.");
        }
    }
}
