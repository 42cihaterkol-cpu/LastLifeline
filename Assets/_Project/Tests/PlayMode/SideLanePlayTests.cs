using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Yardım gemileri ve enkazlar gerçek istasyon modellerinin içine girmez; iki yandan da doğru çalışırlar.</summary>
    public sealed class SideLanePlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator EveryStation_LeavesTheChosenSideFree()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            Vector3 place = Ship.transform.position;
            float heading = Ship.CurrentState.HeadingRadians;
            for (int id = 1; id <= StationContracts.StationCount; id++)
            {
                stations.Dock(place, id);
                yield return null;
                yield return null;
                Assert.That(stations.IsPlaced(id), Is.True, "İstasyon yok: " + id);
                for (float x = -70f; x <= 70f; x += 7f)
                {
                    var at = new FlightVector2(place.x + x, place.z);
                    bool top = SideLane.PickTop(stations.Obstacles, null, at, heading, FuelTankerView.LaneOffset, 44f, 58f, true);
                    Assert.That(
                        stations.Obstacles.TouchesPath(
                            SideLane.PointAt(at, heading, FuelTankerView.LaneOffset, top, -44f),
                            SideLane.PointAt(at, heading, FuelTankerView.LaneOffset, top, 58f), SideLane.HalfWidth),
                        Is.False, "Gemi istasyondan geçer: " + id + ", x = " + x);
                    if (x == 0f)
                    {
                        Assert.That(top, Is.False, "İstasyon üstteyken gemi alttan gelmeli: " + id);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator RepairShip_ComesFromBelowAtTheStation_AndFromAboveInTheOpen()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            Depart(threats: false);
            yield return WaitSteps(5);
            yield return RepairAndWatch(stations.Obstacles, fromTop: false);

            for (int i = 0; i < StationContracts.StationCount; i++)
            {
                stations.Obstacles.Remove(i);
            }

            yield return RepairAndWatch(stations.Obstacles, fromTop: true);
        }

        /// <summary>Tankerin borusu iki yandan da kokpitte biter.</summary>
        [UnityTest]
        public IEnumerator Tanker_FromAbove_ReachesTheCockpitToo()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            Depart(threats: false);
            yield return WaitSteps(5);
            for (int i = 0; i < StationContracts.StationCount; i++)
            {
                stations.Obstacles.Remove(i);
            }

            ShipFlightState empty = Ship.CurrentState;
            empty.Fuel = 0f;
            Ship.Simulation.Reset(empty);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!(Hud.ScreenStack.TryPeek(out GameScreen top) && top == GameScreen.FuelRescue) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Hud.AcceptRescue(TankerOption.FullTank);
            deadline = Time.realtimeSinceStartup + 20f;
            while (!Hud.IsFuelHoseConnected && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(Hud.IsFuelHoseConnected, Is.True, "Boru bağlanmadı.");
            Assert.That(GameObject.Find("FuelTanker").transform.position.z, Is.GreaterThan(Ship.transform.position.z + 3f));
            Vector3 gap = GameObject.Find(FuelHose.NozzleName).transform.position - Ship.transform.position;
            Assert.That(new Vector2(gap.x, gap.z).magnitude, Is.LessThan(0.3f), "Boru kokpitin üstünde bitmeli.");
        }

        [UnityTest]
        public IEnumerator WreckAbove_IsPulledIn_ButNeverAppearsInsideTheStation()
        {
            yield return LoadGame();
            var stations = Object.FindAnyObjectByType<StationBackdrop>();
            Depart(threats: false);
            yield return WaitSteps(5);
            ModuleDefinition freight = Station.FindPurchasable(ModuleKind.Freight);

            DLNode<ShipModuleState> wreck = Wagons.SpawnWreck(
                freight, 0f, DerelictRevealOutcome.None, preferTop: true, stations.Obstacles);
            Assert.That(wreck.Value.IsInTopLane, Is.False, "Üstte istasyon varken enkaz altta çıkmalı.");
            Assert.That(stations.Obstacles.Touches(wreck.Value.Position.X, wreck.Value.Position.Z, SideLane.HalfWidth), Is.False);
            Chain.RemoveFreeWreck();
            yield return null;

            int wagons = Chain.AttachedCount;
            wreck = Wagons.SpawnWreck(freight, 0f, DerelictRevealOutcome.None, preferTop: true);
            Assert.That(wreck.Value.Position.Z, Is.GreaterThan(Chain.Hull.Value.Position.Z + 3f));
            Assert.That(Chain.TryStartSalvage(Ship.CurrentState.Speed), Is.EqualTo(SalvageBlock.None));
            float deadline = Time.time + 10f;
            while (Chain.AttachedCount == wagons && Time.time < deadline)
            {
                yield return FixedStep;
            }

            Assert.That(Chain.AttachedCount, Is.EqualTo(wagons + 1), "Üstteki enkaz bağlanmadı.");
            yield return null;
            AssertTrainIsWhole("Üstten çekilen enkaz");
        }

        /// <summary>Hasarlı vagonu R'nin yaptığı gibi onartır; gemi gelirken, çalışırken ve giderken yerini denetler.</summary>
        private IEnumerator RepairAndWatch(StationObstacles stations, bool fromTop)
        {
            DLNode<ShipModuleState> wagon = Chain.Hull.Next;
            Chain.ApplyDamage(wagon, wagon.Value.MaxIntegrity * 0.8f);
            Chain.TryAddRepairKit(1);
            ShipFlightState still = Ship.CurrentState;
            still.Velocity = default;
            Ship.Simulation.Reset(still);
            Assert.That(Chain.TryStartRepair(0f).Succeeded, Is.True, "Tamir başlamadı.");
            bool gripped = false;
            float deadline = Time.time + 15f;
            yield return null;
            Assert.That(Hud.IsRepairShipHere, Is.True, "Gemi gelmedi.");
            Transform ship = GameObject.Find("RepairShip").transform;
            while (Hud.IsRepairShipHere && Time.time < deadline)
            {
                Vector3 place = ship.position;
                Assert.That(place.z > wagon.Value.Position.Z, Is.EqualTo(fromTop), "Gemi yanlış yanda.");
                Assert.That(stations.Touches(place.x, place.z, SideLane.HalfWidth), Is.False, "Gemi istasyonun içinde, x = " + place.x);
                if (Hud.AreRepairArmsGripping && !gripped)
                {
                    gripped = true;
                    float sides = 1f;
                    foreach (Transform part in ship.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == RepairArm.GripperName)
                        {
                            Assert.That(Mathf.Abs(part.position.z - wagon.Value.Position.Z), Is.LessThan(1.1f), "Kol vagona yetişmedi.");
                            sides *= part.position.z - wagon.Value.Position.Z;
                        }
                    }

                    Assert.That(sides, Is.LessThan(0f), "Kollar vagonu iki yandan tutmalı.");
                }

                yield return null;
            }

            Assert.That(gripped, Is.True, "Kollar vagonu tutmadı.");
            Assert.That(Hud.IsRepairShipHere, Is.False, "Gemi gitmedi.");
        }
    }
}
