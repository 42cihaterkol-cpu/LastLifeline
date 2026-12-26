using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Kopup geride kalan vagonlar istasyona yanaşınca yükleriyle silinir, uyarısı kalkar
    /// ve geri sarma onları geri getirmez.
    /// </summary>
    public class LostWagonTests
    {
        private static ShipChain Train(int wagons)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < wagons; i++)
            {
                DLNode<ShipModuleState> wagon = chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f));
                chain.LoadPayload(wagon, 10);
                wagon.Value.CargoValue = 100f;
                wagon.Value.CargoDestinationId = 2;
            }

            return chain;
        }

        private static ShipFlightState Flight(float x)
            => new ShipFlightState(new FlightVector2(x, 0f), new FlightVector2(5f, 0f), 1.5f, x, 80f, 100f);

        [Test]
        public void Abandon_RemovesEveryLostWagon_WithItsCargo()
        {
            ShipChain chain = Train(5);
            int removed = 0;
            chain.ModuleRemoved += _ => removed++;
            chain.TryBreakAfter(chain.Attached.Tail.Prev); // 1 vagon
            chain.TryBreakAfter(chain.Hull.Next.Next);     // 2 vagon daha
            Assert.That(chain.DetachedSegmentCount, Is.EqualTo(2));

            Assert.That(chain.AbandonDetached(), Is.EqualTo(3));
            Assert.That(removed, Is.EqualTo(3), "Her vagonun modeli gizlenmeli.");
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.TotalDetachedModuleCount, Is.EqualTo(0));
            Assert.That(chain.AttachedCount, Is.EqualTo(3), "Bağlı vagonlar yerinde kalır.");
            Assert.That(chain.TryRecouple(), Is.False);

            var wallet = new CreditWallet(0);
            Assert.That(TripEconomy.Deliver(chain, wallet, new ReputationModel(), 2), Is.EqualTo(200), "Kaybolan yük ödenmez.");
            Assert.That(chain.AbandonDetached(), Is.EqualTo(0));
            Assert.That(removed, Is.EqualTo(3));
        }

        [Test]
        public void UnattachedWreck_IsRemoved_ButIsNotALoss()
        {
            ShipChain chain = Train(2);
            var spec = new ModuleSpec(9, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f);
            chain.SpawnWreckInLane(
                in spec, new FlightVector2(0f, 0f), 1.5f, 5f, DerelictRevealOutcome.SparePartsFreight, DerelictHintKind.HeavyMetal);
            Assert.That(chain.AbandonDetached(), Is.EqualTo(0));
            Assert.That(chain.FreeWreck, Is.Null);

            chain.TryBreakAfter(chain.Hull.Next);
            Assert.That(chain.AbandonDetached(), Is.EqualTo(1), "Enkazın yuvasına düşen vagon yine kayıptır.");
        }

        [Test]
        public void DetachedAlert_DisappearsWithTheWagons()
        {
            ShipChain chain = Train(3);
            var alerts = new SystemAlerts();
            chain.TryBreakAfter(chain.Hull.Next);
            alerts.Evaluate(chain, 80f, 100f, 0.02f);
            Assert.That(alerts.VisibleCount, Is.EqualTo(1));
            Assert.That(alerts.GetVisible(0).Kind, Is.EqualTo(SystemAlertKind.WagonDetached));

            chain.AbandonDetached();
            alerts.Evaluate(chain, 80f, 100f, 0.02f);
            Assert.That(alerts.VisibleCount, Is.EqualTo(0));
        }

        [Test]
        public void Rewind_CannotBringThemBack()
        {
            ShipChain chain = Train(3);
            int lostId = chain.Attached.Tail.Value.ModuleId;
            var recorder = new BlackBoxRecorder();
            recorder.Record(chain, Flight(1f), 1f);
            chain.TryBreakAfter(chain.Hull.Next);
            recorder.Record(chain, Flight(2f), 2f);

            // Oyunda istasyona yanaşma sırası: önce kayıtlar, sonra vagonlar silinir
            recorder.Clear();
            chain.AbandonDetached();
            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.False);

            recorder.Record(chain, Flight(3f), 3f);
            chain.ApplyDamage(chain.Attached.Tail, 40f);
            Assert.That(recorder.TryRewind(chain, 1, out _, out _), Is.True);
            Assert.That(chain.AttachedCount, Is.EqualTo(2));
            Assert.That(chain.HasDetachedSegment, Is.False);
            Assert.That(chain.ContainsModule(lostId), Is.False);
        }

        [Test]
        public void Repair_OnALostWagon_IsCancelled()
        {
            ShipChain chain = Train(2);
            chain.TryAddRepairKit(1);
            chain.ApplyDamage(chain.Attached.Tail, 50f);
            Assert.That(chain.TryStartRepair(0f).Succeeded, Is.True);
            chain.TryBreakAfter(chain.Hull.Next);
            chain.AbandonDetached();
            Assert.That(chain.IsRepairing, Is.False);
            Assert.That(chain.RepairKits, Is.EqualTo(1));
        }

        [TestCase(1, "1 vagon geride kaldı ve yüküyle kayboldu.")]
        [TestCase(4, "4 vagon geride kaldı ve yüküyle kayboldu.")]
        public void Message_SaysHowManyWereLost(int wagons, string expected)
            => Assert.That(WagonMessages.Lost(wagons), Is.EqualTo(expected));

        [Test]
        public void Abandon_DoesNotAllocate()
        {
            ShipChain chain = Train(4);
            TestDelegate abandon = () => chain.AbandonDetached();
            chain.TryBreakAfter(chain.Attached.Tail.Prev);
            abandon(); // JIT ısınması
            chain.TryBreakAfter(chain.Hull.Next);
            Assert.That(abandon, Is.Not.AllocatingGCMemory());
            Assert.That(chain.HasDetachedSegment, Is.False);
        }
    }
}
