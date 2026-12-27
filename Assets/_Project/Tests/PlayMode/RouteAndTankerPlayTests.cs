using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Rota haritada seçildiği anda kilitlenir ve bedavadır; yakıt tankeri depoyu yalnız borusu bağlıyken doldurur.</summary>
    public sealed class RouteAndTankerPlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator ChosenRoute_LeavesTheMapOpen_CostsNothing_AndDeparts()
        {
            yield return LoadGame();
            int credits = Hud.Credits;
            Hud.ToggleStarMapScreen();
            yield return null;
            AddStop(StationContracts.TitanRelay);
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(Top(), Is.EqualTo(GameScreen.StarMapEditor), "Harita kendiliğinden kapanmamalı.");

            // Kalkıştan önce rota değişir
            Hud.History.Undo();
            AddStop(StationContracts.CeresOutpost);
            yield return null;
            Assert.That(Hud.Plan.EdgeCount, Is.EqualTo(1));
            Hud.ToggleStarMapScreen();
            yield return null;
            Assert.That(Hud.Credits, Is.EqualTo(credits), "Rota seçmek ve değiştirmek bedava olmalı.");

            Hud.DepartStation();
            if (Hud.Plan.IsDocked)
            {
                Hud.DepartStation(); // yakıt uyarısı çıktıysa ikinci gaz
            }

            Assert.That(Hud.IsVoyageActive, Is.True);
            Assert.That(Hud.Credits, Is.EqualTo(credits));
        }

        [UnityTest]
        public IEnumerator Tanker_FillsTheTank_OnlyWhileItsHoseIsOnTheCockpit()
        {
            yield return LoadGame();
            Hud.Wallet.TrySpend(Hud.Credits); // parası yetmeyene yardım kuralı da sınanır
            Depart(threats: false);
            yield return WaitSteps(5);
            ShipFlightState empty = Ship.CurrentState;
            empty.Fuel = 0f;
            Ship.Simulation.Reset(empty);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Top() != GameScreen.FuelRescue && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(Top(), Is.EqualTo(GameScreen.FuelRescue), "Yakıt sorusu açılmadı.");
            Hud.AcceptRescue(TankerOption.FullTank);
            bool connected = false;
            float fuel = Ship.CurrentState.Fuel;
            deadline = Time.realtimeSinceStartup + 20f;
            while (Hud.IsWaitingForTanker && Time.realtimeSinceStartup < deadline)
            {
                bool before = Hud.IsFuelHoseConnected;
                yield return null;
                float now = Ship.CurrentState.Fuel;
                if (now > fuel)
                {
                    Assert.That(before || Hud.IsFuelHoseConnected, Is.True, "Boru bağlı değilken yakıt doldu.");
                }

                if (Hud.IsFuelHoseConnected)
                {
                    connected = true;
                    GameObject nozzle = GameObject.Find(FuelHose.NozzleName);
                    Assert.That(nozzle != null, "Boru görünmüyor.");
                    Vector3 gap = nozzle.transform.position - Ship.transform.position;
                    Assert.That(new Vector2(gap.x, gap.z).magnitude, Is.LessThan(0.3f), "Boru kokpitin üstünde bitmeli.");
                }

                fuel = now;
            }

            Assert.That(connected, Is.True, "Boru hiç bağlanmadı.");
            Assert.That(Hud.IsWaitingForTanker, Is.False, "Tanker treni bırakmadı.");
            Assert.That(Ship.CurrentState.Fuel, Is.EqualTo(Hud.Rules.BrokeHelpFuel).Within(1f));
            Assert.That(Hud.IsGameOver, Is.False);
        }

        private void AddStop(int station)
        {
            Assert.That(Hud.Map.TryFindEdge(Hud.Plan.CurrentEndNodeId, station, RouteEdgeKind.Safe, out RouteEdge edge), Is.True);
            Hud.History.Do(new AddStopCommand(Hud.Plan, edge.EdgeId));
        }

        private GameScreen Top()
        {
            Assert.That(Hud.ScreenStack.TryPeek(out GameScreen top), Is.True);
            return top;
        }
    }
}
