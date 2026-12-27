using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>Tamir gemisi, robot kollar, arıza rengi ve vagonların arasındaki körüklü geçişler.</summary>
    public sealed class RepairAndBellowsPlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator RepairInFlight_BringsTheShip_KeepsTheWagonYellow_AndCostsOneKitAndTheSameTime()
        {
            yield return LoadGame();
            Depart(threats: false);
            yield return WaitSteps(5);
            DLNode<ShipModuleState> wagon = Chain.Hull.Next;
            Chain.ApplyDamage(wagon, wagon.Value.MaxIntegrity * 0.8f);
            StopShip();
            if (Chain.RepairKits == 0)
            {
                Chain.TryAddRepairKit(1);
            }

            yield return null;
            Material yellow = LookOf(wagon);
            int kits = Chain.RepairKits;

            yield return PressRepair();
            Assert.That(Chain.IsRepairing, Is.True, "Tamir başlamadı.");
            float started = Time.time;
            bool gripped = false;
            while (Chain.IsRepairing && Time.time - started < 10f)
            {
                yield return null;
                if (Chain.IsRepairing)
                {
                    Assert.That(LookOf(wagon), Is.SameAs(yellow), "Tamir bitmeden renk dönmemeli.");
                }

                if (Hud.AreRepairArmsGripping && !gripped)
                {
                    gripped = true;
                    AssertGrips(wagon);
                }
            }

            Assert.That(gripped, Is.True, "Kollar vagonu tutmadı.");
            Assert.That(Time.time - started, Is.EqualTo(Hud.Rules.RepairSeconds).Within(0.3f), "Tamir süresi değişti.");
            Assert.That(Chain.RepairKits, Is.EqualTo(kits - 1));
            yield return null;
            Assert.That(LookOf(wagon), Is.Not.SameAs(yellow), "Onarılan vagon normale dönmeli.");

            yield return new WaitForSeconds(Hud.Rules.RepairShow.ReachSeconds + Hud.Rules.RepairShow.LeaveSeconds + 0.5f);
            Assert.That(Hud.IsRepairShipHere, Is.False, "Gemi gitmedi.");
        }

        [UnityTest]
        public IEnumerator RepairAtTheStation_ShowsOnlyTheRing()
        {
            yield return LoadGame();
            int rings = 0;
            Wagons.ModuleRepaired += _ => rings++;
            DLNode<ShipModuleState> wagon = Chain.Hull.Next;
            Chain.ApplyDamage(wagon, wagon.Value.MaxIntegrity * 0.8f);
            yield return null;
            Material yellow = LookOf(wagon);

            // Oyun kitsiz başlar: kit yokken R tamiri başlatmaz, halka da çıkmaz
            Assert.That(Chain.RepairKits, Is.EqualTo(0));
            yield return PressRepair();
            Assert.That(Chain.IsRepairing, Is.False, "Kit yokken tamir başlamamalı.");
            Assert.That(rings, Is.EqualTo(0));

            // Kit istasyondan alınınca aynı tuş tamiri başlatır
            Assert.That(Chain.TryBuyRepairKit(true, Hud.Wallet), Is.EqualTo(StationServiceStatus.Success));
            yield return PressRepair();
            Assert.That(Chain.IsRepairing, Is.True, "Tamir başlamadı.");
            float started = Time.time;
            while (Chain.IsRepairing && Time.time - started < 10f)
            {
                Assert.That(Hud.IsRepairShipHere, Is.False, "İstasyonda gemi gelmemeli.");
                Assert.That(IsRingShown(), Is.False, "Halka tamir bitmeden çıkmamalı.");
                yield return null;
            }

            Assert.That(wagon.Value.Integrity, Is.EqualTo(wagon.Value.MaxIntegrity), "Tamir bitmedi.");
            Assert.That(Time.time - started, Is.EqualTo(Hud.Rules.RepairSeconds).Within(0.3f));
            Assert.That(Chain.RepairKits, Is.EqualTo(0), "Bir kit harcanmalı.");
            Assert.That(rings, Is.EqualTo(1));
            Assert.That(IsRingShown(), Is.True, "Halka görünmüyor.");
            Assert.That(Hud.IsRepairShipHere, Is.False);
            yield return null;
            Assert.That(LookOf(wagon), Is.Not.SameAs(yellow), "Onarılan vagon normale dönmeli.");

            yield return new WaitForSeconds(Hud.Rules.RepairShow.Ring.Seconds + 0.2f);
            Assert.That(IsRingShown(), Is.False, "Halka sönmeli.");
        }

        [UnityTest]
        public IEnumerator RepairButtonOfOneWagon_RepairsOnlyIt_AndOpensTheRingThere()
        {
            yield return LoadGame();
            DLNode<ShipModuleState> first = Chain.Hull.Next;
            DLNode<ShipModuleState> second = first.Next;
            Chain.ApplyDamage(first, first.Value.MaxIntegrity * 0.8f);
            Chain.ApplyDamage(second, second.Value.MaxIntegrity * 0.8f);
            yield return null;
            Material yellow = LookOf(first);
            Assert.That(LookOf(second), Is.SameAs(yellow));
            Vector3 ring = default;
            int rings = 0;
            Wagons.ModuleRepaired += place =>
            {
                ring = place;
                rings++;
            };
            int credits = Hud.Credits;
            int all = StationServices.QuoteRepair(Chain, credits, Hud.ReputationModel, out int broken, out _, Station.Prices).Cost;
            Assert.That(broken, Is.EqualTo(2));

            Station.RepairWagon(second);
            yield return null;
            Assert.That(credits - Hud.Credits, Is.EqualTo(all / 2), "İki tek onarım, toplu onarım kadar tutmalı.");
            Assert.That(LookOf(second), Is.Not.SameAs(yellow));
            Assert.That(LookOf(first), Is.SameAs(yellow), "Öbür vagon arızalı kalmalı.");
            Assert.That(rings, Is.EqualTo(1));
            Assert.That(ring.x, Is.EqualTo(second.Value.Position.X).Within(0.01f), "Halka onarılan vagonda çıkmalı.");
            Assert.That(ring.z, Is.EqualTo(second.Value.Position.Z).Within(0.01f));
            Assert.That(IsRingShown(), Is.True);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(Station.RowFlashOf(second.Value.ModuleId), Is.GreaterThan(0f), "Onarılan satır yanmalı.");
            Assert.That(Station.RowFlashOf(first.Value.ModuleId), Is.EqualTo(0f), "Öbür satır yanmamalı.");

            Station.RepairWagon(second);
            Assert.That(credits - Hud.Credits, Is.EqualTo(all / 2), "Sağlam vagon para düşürmemeli.");

            // Toplu onarım, onardığı bütün satırları yakar
            yield return new WaitForSecondsRealtime(Hud.Rules.RepairShow.RowFlashSeconds);
            Assert.That(Station.RowFlashOf(second.Value.ModuleId), Is.EqualTo(0f), "Çerçeve sönmeli.");
            Chain.ApplyDamage(second, second.Value.MaxIntegrity * 0.8f);
            StationServices.RepairAllMalfunctioning(
                true, Hud.Wallet, Chain, Hud.ReputationModel, out int repaired, out _, Station.Prices);
            Assert.That(repaired, Is.EqualTo(2));
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(Station.RowFlashOf(first.Value.ModuleId), Is.GreaterThan(0f));
            Assert.That(Station.RowFlashOf(second.Value.ModuleId), Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator BrokenCockpit_StaysYellow_UntilTheRescueShipIsDone()
        {
            yield return LoadGame();
            Depart(threats: false);
            yield return WaitSteps(5);
            Renderer cockpit = Ship.GetComponentInChildren<MeshRenderer>();
            Material normal = cockpit.sharedMaterial;
            Chain.ApplyDamage(Chain.Hull, 100000f);
            yield return null;
            yield return null;
            Material yellow = cockpit.sharedMaterial;
            Assert.That(yellow, Is.Not.SameAs(normal), "Parçalanan kokpit arızalı görünmeli.");

            Hud.AcceptRescue(TankerOption.FullTank);
            float deadline = Time.realtimeSinceStartup + 20f;
            bool gripped = false;
            while (Chain.Hull.Value.Integrity <= 0f && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(cockpit.sharedMaterial, Is.SameAs(yellow));
                gripped |= Hud.AreRepairArmsGripping;
                yield return null;
            }

            yield return null;
            Assert.That(gripped, Is.True, "Kollar kokpiti tutmadı.");
            Assert.That(cockpit.sharedMaterial, Is.SameAs(normal), "Onarılan kokpit normale dönmeli.");
        }

        [UnityTest]
        public IEnumerator Bellows_FollowBreaksExplosionsAndNewOrder()
        {
            yield return LoadGame();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(Wagons.AttachModuleLast(Station.FindPurchasable(ModuleKind.Freight)), Is.Not.Null);
            }

            Depart(threats: false);
            yield return WaitSteps(5);
            yield return null;
            int count = Chain.AttachedCount;
            Assert.That(Wagons.Bellows.ShownCount, Is.EqualTo(count - 1), "Her komşu çiftin arasında bir geçiş olmalı.");

            Chain.ReverseModules();
            yield return null;
            yield return null;
            Assert.That(Wagons.Bellows.ShownCount, Is.EqualTo(count - 1));

            // Kopan yerde geçiş kalmaz, iki parçanın kendi içindekiler durur
            Assert.That(Chain.TryBreakAfter(Chain.Hull.Next), Is.True);
            yield return null;
            yield return null;
            Assert.That(Wagons.Bellows.ShownCount, Is.EqualTo(count - 2));

            Chain.ApplyDamage(Chain.Hull.Next, 100000f);
            yield return null;
            yield return null;
            Assert.That(Wagons.Bellows.ShownCount, Is.EqualTo(count - 3), "Patlayan vagonun geçişi kalkmalı.");
        }

        private IEnumerator PressRepair()
        {
            Input.Press(Keys.rKey);
            yield return null;
            Input.Release(Keys.rKey);
            yield return WaitSteps(2);
        }

        private static bool IsRingShown()
        {
            foreach (MeshRenderer light in GameObject.Find("RepairEffects").GetComponentsInChildren<MeshRenderer>())
            {
                if (light.enabled && light.sharedMaterial.name == "LL_Repair_Ring")
                {
                    return true;
                }
            }

            return false;
        }

        private void StopShip()
        {
            ShipFlightState state = Ship.CurrentState;
            state.Velocity = default;
            Ship.Simulation.Reset(state);
        }

        private Material LookOf(DLNode<ShipModuleState> wagon)
            => Wagons.GetView(wagon.Value.ModuleId).GetComponentInChildren<MeshRenderer>().sharedMaterial;

        private static void AssertGrips(DLNode<ShipModuleState> wagon)
        {
            int count = 0;
            float sides = 1f;
            foreach (Transform part in GameObject.Find("RepairShip").GetComponentsInChildren<Transform>())
            {
                if (part.name != RepairArm.GripperName)
                {
                    continue;
                }

                count++;
                float dx = part.position.x - wagon.Value.Position.X;
                float dz = part.position.z - wagon.Value.Position.Z;
                Assert.That(Mathf.Sqrt((dx * dx) + (dz * dz)), Is.LessThan(1.1f), "Kol vagonun yanında bitmeli.");
                sides *= dz;
            }

            Assert.That(count, Is.EqualTo(RepairArm.Count));
            Assert.That(sides, Is.LessThan(0f), "Kollar vagonu iki yandan tutmalı.");
        }
    }
}
