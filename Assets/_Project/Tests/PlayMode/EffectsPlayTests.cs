using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.PlayMode
{
    /// <summary>Patlama ışığı ve itici alevleri: havuz, bellek, yön, arıza ve kopma.</summary>
    public sealed class EffectsPlayTests : SectorFlightFixture
    {
        private static GameObject FlameOf(Transform wagon)
        {
            Transform flame = wagon.Find(TrainThrusters.FlameName);
            Assert.That(flame != null, wagon.name + " alevsiz.");
            return flame.gameObject;
        }

        private GameObject FlameOf(DLNode<ShipModuleState> wagon) => FlameOf(Wagons.GetView(wagon.Value.ModuleId).transform);

        [UnityTest]
        public IEnumerator Blasts_ComeFromThePool_Vanish_AndDoNotAllocate()
        {
            yield return LoadGame();
            var pools = Object.FindAnyObjectByType<SectorPoolManager>();
            BlastSettings settings = BlastSettings.Wagon;
            uint seed = 1u;
            TestDelegate bursts = () =>
            {
                pools.SpawnBlast(BlastKind.Rock, Vector3.zero, Vector3.zero, in settings, seed++);
                pools.SpawnBlast(BlastKind.Raider, Vector3.zero, Vector3.right, in settings, seed++);
                pools.SpawnBlast(BlastKind.Wagon, Vector3.zero, Vector3.right, in settings, seed++);
            };

            bursts();
            Assert.That(pools.ActiveBlastCount, Is.EqualTo(3));
            Assert.That(bursts, Is.Not.AllocatingGCMemory());

            int children = pools.transform.childCount;
            for (int i = 0; i < 20; i++)
            {
                bursts();
            }

            Assert.That(pools.ActiveBlastCount, Is.EqualTo(pools.BlastPoolSize), "Havuz dolunca yeni nesne üretilmemeli.");
            Assert.That(pools.transform.childCount, Is.EqualTo(children));
            yield return new WaitForSeconds(settings.Seconds + 0.3f);
            Assert.That(pools.ActiveBlastCount, Is.EqualTo(0), "Patlamalar kaybolup havuza dönmeli.");
        }

        [UnityTest]
        public IEnumerator DestroyedWagon_ExplodesWithDebris()
        {
            yield return LoadGame();
            var pools = Object.FindAnyObjectByType<SectorPoolManager>();
            Depart(threats: false);
            yield return WaitSteps(5);
            Assert.That(pools.ActiveBlastCount, Is.EqualTo(0));
            DLNode<ShipModuleState> last = Chain.Attached.Tail;
            Chain.ApplyDamage(last, 100000f, default);
            Assert.That(pools.ActiveBlastCount, Is.EqualTo(1));
            Assert.That(pools.ActiveDebrisCount, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator Flames_PointAgainstTheMovement_AndGrowWithShift()
        {
            yield return LoadGame();
            Depart(threats: false);
            Defense.SetSheltered(true);
            yield return null;
            FlameOf(Ship.transform);
            for (DLNode<ShipModuleState> n = Chain.Hull.Next; n != null; n = n.Next)
            {
                Assert.That(FlameOf(n).activeInHierarchy, "Sağlam vagonun alevi yanmalı.");
            }

            ThrusterFlame flame = Wagons.Thrusters.Flame;
            float idle = Mathf.Abs(flame.Length);
            Input.Press(Keys.dKey);
            yield return new WaitForSeconds(1.5f);
            float cruise = flame.Length;
            Assert.That(cruise, Is.GreaterThan(idle * 1.5f), "İleri giderken alev arkaya uzamalı.");
            Input.Press(Keys.leftShiftKey);
            yield return new WaitForSeconds(0.6f);
            Assert.That(flame.Length, Is.GreaterThan(cruise * 1.3f), "Shift alevi uzatmalı.");
            Input.Release(Keys.leftShiftKey);
            Input.Release(Keys.dKey);
            Input.Press(Keys.aKey);
            float end = Time.time + 12f;
            while (Time.time < end && flame.Length > -idle * 1.5f)
            {
                yield return null;
            }

            Input.Release(Keys.aKey);
            Assert.That(flame.Length, Is.LessThan(-idle * 1.5f), "Geri giderken alev öne çıkmalı.");
        }

        [UnityTest]
        public IEnumerator FaultyAndDetachedWagons_HaveNoFlame_UntilTheyRecover()
        {
            yield return LoadGame();
            yield return null;
            DLNode<ShipModuleState> faulty = Chain.Hull.Next;
            float full = faulty.Value.Integrity;
            faulty.Value.Integrity = faulty.Value.MaxIntegrity * 0.2f;
            Assert.That(faulty.Value.HealthStage, Is.EqualTo(ModuleHealthStage.Malfunctioning));
            yield return null;
            Assert.That(FlameOf(faulty).activeSelf, Is.False, "Arızalı vagonun alevi sönmeli.");
            faulty.Value.Integrity = full;
            yield return null;
            Assert.That(FlameOf(faulty).activeSelf, Is.True, "Onarılan vagonun alevi yeniden yanmalı.");

            DLNode<ShipModuleState> last = Chain.Attached.Tail;
            Assert.That(Chain.TryBreakAfter(last.Prev), Is.True);
            yield return null;
            Assert.That(FlameOf(last).activeSelf, Is.False, "Kopan vagonun alevi sönmeli.");
        }

        [UnityTest]
        public IEnumerator Backdrop_HasNoTrackUnderTheTrain()
        {
            yield return LoadGame();
            foreach (MeshRenderer part in Object.FindAnyObjectByType<CorridorBackdropController>().GetComponentsInChildren<MeshRenderer>(true))
            {
                Assert.That(part.name, Does.StartWith("StarTile").Or.EqualTo("Nebula"));
            }
        }
    }
}
