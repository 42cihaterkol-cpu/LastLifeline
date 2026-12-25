using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Güvenli yol bulma, toplu rota ekleme ve yakıt tahmini testleri.</summary>
    public sealed class RoutePlanningTests
    {
        private static StarMap Triangle()
        {
            var map = new StarMap(3, 6);
            map.AddNode(new StarNode(1, "X", 0f, 0f));
            map.AddNode(new StarNode(2, "Y", 1f, 1f));
            map.AddNode(new StarNode(3, "Z", 2f, 0f));
            map.AddEdge(new RouteEdge(12, 1, 2, RouteEdgeKind.Safe, 100f));
            map.AddEdge(new RouteEdge(23, 2, 3, RouteEdgeKind.Safe, 100f));
            map.AddEdge(new RouteEdge(13, 1, 3, RouteEdgeKind.Shortcut, 150f, 2f));
            return map;
        }

        [Test]
        public void SafePath_GoesThroughMiddleStation_AndUndoRemovesBothLegs()
        {
            StarMap map = Triangle();
            var buffer = new int[4];
            int count = new SafePathFinder(map).Find(1, 3, buffer);
            Assert.That(count, Is.EqualTo(2));
            Assert.That(buffer[0], Is.EqualTo(12));
            Assert.That(buffer[1], Is.EqualTo(23));

            var plan = new RoutePlan(map, startNodeId: 1);
            var history = new RouteEditHistory(8);
            history.Do(new AddPathCommand(plan, buffer, count));
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(3));
            history.Undo();
            Assert.That(plan.EdgeCount, Is.EqualTo(0));
        }

        [Test]
        public void Estimate_IsCloseToRealFlight()
        {
            ShipFlightSpec spec = ShipFlightSpec.Default;
            var flight = new ShipFlightSimulation(spec);
            var input = new ShipFlightInput(1f, turn: 0f, boost: false);
            while (flight.State.CorridorDistance < 150f)
            {
                flight.Step(in input, 0.02f, totalMass: 30f);
            }

            float used = flight.State.MaxFuel - flight.State.Fuel;
            float estimate = TravelEstimator.Estimate(in spec, 150f, 30f, 1f, 1f, 1f, out _);
            Assert.That(estimate > used - 2f && estimate < used + 2f, Is.True);
        }
    }
}
