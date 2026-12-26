using Game.Simulation;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Sefer ve varış testleri.</summary>
    public class VoyageTests
    {
        private static RoutePlan TwoLegPlan()
        {
            var map = new StarMap(4, 4);
            map.AddNode(new StarNode(1, "A", 0f, 0f));
            map.AddNode(new StarNode(2, "B", 10f, 0f));
            map.AddNode(new StarNode(3, "C", 20f, 0f));
            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, 100f));
            map.AddEdge(new RouteEdge(201, 2, 3, RouteEdgeKind.Safe, 80f));
            var plan = new RoutePlan(map, startNodeId: 1, initialCapacity: 8, isDocked: true);
            plan.AddStop(101);
            plan.AddStop(201);
            return plan;
        }

        [Test]
        public void Arrival_DocksAtNextStop_AndKeepsRemainingRoute()
        {
            RoutePlan plan = TwoLegPlan();
            var voyage = new Voyage(plan);

            Assert.That(voyage.TryDepart(), Is.True);
            Assert.That(plan.IsDocked, Is.False);
            Assert.That(voyage.Advance(99f), Is.False);
            Assert.That(voyage.Advance(5f), Is.True);

            Assert.That(plan.IsDocked, Is.True);
            Assert.That(plan.StartNodeId, Is.EqualTo(2));
            Assert.That(plan.EdgeCount, Is.EqualTo(1));
            Assert.That(voyage.TryDepart(), Is.True);
            Assert.That(voyage.DestinationNodeId, Is.EqualTo(3));
        }

        [Test]
        public void DockedOrWithoutRoute_DoesNothing()
        {
            RoutePlan plan = TwoLegPlan();
            var voyage = new Voyage(plan);
            Assert.That(voyage.Advance(1000f), Is.False);
            Assert.That(plan.EdgeCount, Is.EqualTo(2));

            plan.RemoveLastStop(out _, out _);
            plan.RemoveLastStop(out _, out _);
            Assert.That(voyage.TryDepart(), Is.False);
            Assert.That(plan.IsDocked, Is.True);
        }

        [Test]
        public void Advance_ClampsReverseThrust_AndDoesNotAllocate()
        {
            var voyage = new Voyage(TwoLegPlan());
            voyage.TryDepart();
            voyage.Advance(-20f);
            Assert.That(voyage.Progress, Is.Zero);

            Assert.That(() => { voyage.Advance(0.5f); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Return_DocksAtTheOrigin_KeepsTheRoute_AndCanDepartAgain()
        {
            RoutePlan plan = TwoLegPlan();
            var voyage = new Voyage(plan);
            Assert.That(voyage.TryReturn(-5f), Is.False, "Sefer yokken dönülmez.");
            voyage.TryDepart();
            Assert.That(voyage.TryReturn(0f), Is.False, "Kalkış anında duran tren geri kenetlenmez.");
            voyage.Advance(10f);
            Assert.That(voyage.TryReturn(-9f), Is.False);
            Assert.That(voyage.Progress, Is.EqualTo(10f), "Dönülmediyse yol değişmez.");
            Assert.That(voyage.TryReturn(3f), Is.False);
            Assert.That(plan.IsDocked, Is.False);

            Assert.That(voyage.TryReturn(-10f), Is.True);
            Assert.That(voyage.IsActive, Is.False);
            Assert.That(plan.IsDocked, Is.True);
            Assert.That(plan.StartNodeId, Is.EqualTo(1));
            Assert.That(plan.EdgeCount, Is.EqualTo(2));
            Assert.That(voyage.TryReturn(-10f), Is.False, "Yalnızca bir kez bildirilir.");

            Assert.That(voyage.TryDepart(), Is.True);
            Assert.That(voyage.DestinationNodeId, Is.EqualTo(2));
            Assert.That(voyage.Progress, Is.EqualTo(0f));
        }

        [Test]
        public void NearbyStation_ShowsTheOriginAgain_WhenComingBack()
        {
            var voyage = new Voyage(TwoLegPlan()); // 100 m
            Assert.That(voyage.NearbyStation(30f), Is.EqualTo(0));
            voyage.TryDepart();
            Assert.That(voyage.NearbyStation(30f), Is.EqualTo(1));
            voyage.Advance(50f);
            Assert.That(voyage.NearbyStation(30f), Is.EqualTo(0));
            voyage.Advance(20f);
            Assert.That(voyage.NearbyStation(30f), Is.EqualTo(2));
            voyage.Advance(-40f);
            Assert.That(voyage.NearbyStation(30f), Is.EqualTo(1));
            Assert.That(voyage.NearbyStation(80f), Is.EqualTo(2), "İkisi de yakınsa hedef görünür.");
        }

        [Test]
        public void ReturnAndDepart_DoNotAllocate()
        {
            var voyage = new Voyage(TwoLegPlan());
            TestDelegate trip = () =>
            {
                voyage.TryDepart();
                voyage.Advance(5f);
                voyage.NearbyStation(60f);
                voyage.TryReturn(-5f);
            };

            trip();
            Assert.That(trip, Is.Not.AllocatingGCMemory());
        }
    }
}
