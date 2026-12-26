using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Collections;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Kilitli istasyonların oyundaki bağlantısı: hat satın alınır, keşif seferine çıkılır, istasyon ilk varışta açılır ve
    /// oraya giden yük tam ücretle teslim edilir.
    /// </summary>
    public sealed class ExpeditionPlayTests : SectorFlightFixture
    {
        private const int Alpha = StationContracts.AlphaDock;
        private const int Helios = StationContracts.HeliosBioLab;

        [UnityTest]
        public IEnumerator BoughtStation_OpensOnFirstArrival_AndTakesItsCargo()
        {
            yield return LoadGame();
            Assert.That(Hud.Tracks.StateOf(Alpha), Is.EqualTo(TrackState.Open));
            Assert.That(Hud.Tracks.StateOf(Helios), Is.EqualTo(TrackState.Locked));
            Assert.That(Hud.Tracks.StateOf(StationContracts.KeplerRefinery), Is.EqualTo(TrackState.Locked));
            Assert.That(Hud.Tracks.StateOf(StationContracts.VegaColony), Is.EqualTo(TrackState.Locked));

            Hud.Wallet.Earn(Hud.Tracks.NextPrice); // başlangıç parası ilk hatta yetmez
            int credits = Hud.Credits;
            int price = Hud.Tracks.NextPrice;
            Assert.That(Hud.BuyTrack(Helios), Is.EqualTo(TrackPurchaseResult.Success));
            Assert.That(Hud.Credits, Is.EqualTo(credits - price));
            Assert.That(Hud.Tracks.StateOf(Helios), Is.EqualTo(TrackState.Connected));

            DLNode<ShipModuleState> loaded = Chain.Hull.Next;
            while (loaded != null && !loaded.Value.HasPayload)
            {
                loaded = loaded.Next;
            }

            Assert.That(loaded, Is.Not.Null, "Başlangıç yükü yok.");
            loaded.Value.CargoDestinationId = Helios;

            Assert.That(Hud.Map.TryFindEdge(Alpha, Helios, RouteEdgeKind.Shortcut, out RouteEdge edge), Is.True);
            Hud.History.Do(new AddStopCommand(Hud.Plan, edge.EdgeId));
            Hud.DepartStation();
            if (Hud.Plan.IsDocked)
            {
                // Yakıt uyarısı çıktıysa oyuncu gibi ikinci kez gaz verilir
                Hud.DepartStation();
            }

            Assert.That(Hud.IsVoyageActive, Is.True, "Sefer başlamadı.");
            Defense.SetSheltered(true);
            Assert.That(Hud.Tracks.StateOf(Helios), Is.EqualTo(TrackState.Connected), "Varmadan açılmamalı.");
            credits = Hud.Credits;

            // Uzun yol beklenmez: tren son birkaç metreye alınır, varış oyunun kendi akışıyla olur
            Hud.RestoreVoyage(edge.Distance - 3f, Ship.CurrentState.CorridorDistance);
            Input.Press(Keys.dKey);
            float deadline = Time.time + 20f;
            while (Hud.IsVoyageActive && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(Hud.IsVoyageActive, Is.False, "Tren 20 saniyede varamadı.");
            Assert.That(Hud.Plan.StartNodeId, Is.EqualTo(Helios));
            Assert.That(Hud.Tracks.StateOf(Helios), Is.EqualTo(TrackState.Open));
            Assert.That(loaded.Value.HasPayload, Is.False, "Yük teslim edilmedi.");
            Assert.That(Hud.Credits, Is.GreaterThan(credits));
        }
    }
}
