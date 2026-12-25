using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>PDF "physics": vagon eklenince, kopunca ve yeniden kenetlenince zincir sahnede doğru kalır.</summary>
    public sealed class WagonChainPlayTests : SectorFlightFixture
    {
        [UnityTest]
        public IEnumerator AttachedWagon_JoinsTail_AndFollowsInFlight()
        {
            yield return LoadGame();
            int before = Chain.AttachedCount;
            ModuleDefinition freight = Station.FindPurchasable(ModuleKind.Freight);
            Assert.That(freight != null, "İstasyonda satılan yük vagonu yok.");

            DLNode<ShipModuleState> added = Wagons.AttachModuleLast(freight);

            Assert.That(added, Is.Not.Null);
            Assert.That(Chain.AttachedCount, Is.EqualTo(before + 1));
            Assert.That(Chain.Attached.Tail, Is.SameAs(added));

            Depart(threats: false);
            Input.Press(Keys.dKey);
            yield return WaitSteps(75);
            yield return null;

            Assert.That(Ship.CurrentState.CorridorDistance, Is.GreaterThan(1f), "Tren ilerlemedi.");
            Assert.That(Chain.Attached.Tail, Is.SameAs(added));
            AssertTrainIsWhole("Ekleme sonrası");
        }

        [UnityTest]
        public IEnumerator BrokenWagons_StayBehind_ThenRecoupleInSameOrder()
        {
            yield return LoadGame();
            int[] original = AttachedIds();
            Assert.That(original.Length, Is.GreaterThan(2), "Bu test en az 2 vagon ister.");

            Depart(threats: false);
            Input.Press(Keys.dKey);
            yield return WaitSteps(75);

            // İlk vagonun arkası kopar
            DLNode<ShipModuleState> lastKept = Chain.Hull.Next;
            DLNode<ShipModuleState> firstLost = lastKept.Next;
            Assert.That(Chain.TryBreakAfter(lastKept), Is.True);

            Assert.That(Chain.AttachedCount, Is.EqualTo(2));
            Assert.That(Chain.Attached.Tail, Is.SameAs(lastKept));
            Assert.That(firstLost.Prev, Is.Null, "Kopan parça trene bağlı kaldı.");
            Assert.That(Chain.DetachedSegmentCount, Is.EqualTo(1));
            Assert.That(Chain.TotalDetachedModuleCount, Is.EqualTo(original.Length - 2));

            // Gaz sürerken fark açılır, kopan vagonlar sahnede kalır
            yield return WaitSteps(50);
            yield return null;
            AssertTrainIsWhole("Kopma sonrası");
            float gap = lastKept.Value.Position.X - firstLost.Value.Position.X;
            Assert.That(gap, Is.GreaterThan(Chain.RecoupleDistance), "Kopan vagonlar geride kalmadı.");
            for (DLNode<ShipModuleState> n = firstLost; n != null; n = n.Next)
            {
                Assert.That(Wagons.GetView(n.Value.ModuleId).gameObject.activeInHierarchy, "Kopan vagon görünmüyor.");
            }

            // Oyuncu gibi A ile geri gelinir
            Input.Release(Keys.dKey);
            Input.Press(Keys.aKey);
            float deadline = Time.time + 30f;
            while (Chain.HasDetachedSegment && Time.time < deadline)
            {
                yield return FixedStep;
            }

            Input.Release(Keys.aKey);
            Assert.That(Chain.HasDetachedSegment, Is.False, "Vagonlar 30 saniyede kenetlenmedi.");
            yield return WaitSteps(10);
            yield return null;

            Assert.That(AttachedIds(), Is.EqualTo(original), "Kenetlenince vagon sırası değişti.");
            AssertTrainIsWhole("Kenetlenme sonrası");
        }
    }
}
