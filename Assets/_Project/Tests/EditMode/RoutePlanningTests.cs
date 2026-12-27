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
        public void CreateRing_GivesSameLinesAsTheOldMap()
        {
            // Koddan asset'e taşınan harita: konumlar ve o zamanki yuvarlanmış mesafeler
            var ring = new[]
            {
                new StarNode(1, "A", -8f, 0.5f), new StarNode(2, "B", -5.5f, 6f), new StarNode(3, "C", 3.5f, 6.8f),
                new StarNode(4, "D", 7.8f, 3f), new StarNode(5, "E", 2.5f, -2f), new StarNode(6, "F", -4f, -5f),
            };
            int[,] expected =
            {
                { 0, 133, 288, 352, 237, 150 }, { 133, 0, 199, 300, 249, 244 }, { 288, 199, 0, 126, 195, 308 },
                { 352, 300, 126, 0, 160, 314 }, { 237, 249, 195, 160, 0, 157 }, { 150, 244, 308, 314, 157, 0 },
            };

            StarMap map = StarMap.CreateRing(ring, unitsPerMapUnit: 22f, shortcutHazard: 2.3f);

            Assert.That(map.NodeCount, Is.EqualTo(6));
            Assert.That(map.EdgeCount, Is.EqualTo(30));
            for (int a = 1; a <= 6; a++)
            {
                for (int b = 1; b <= 6; b++)
                {
                    if (a == b)
                    {
                        continue;
                    }

                    int gap = System.Math.Abs(a - b);
                    bool safe = gap == 1 || gap == 5;
                    Assert.That(map.TryFindEdge(a, b, safe ? RouteEdgeKind.Safe : RouteEdgeKind.Shortcut, out RouteEdge edge), Is.True);
                    Assert.That(edge.EdgeId, Is.EqualTo((a * 100) + (b * 10) + (safe ? 1 : 2)));
                    Assert.That(edge.Distance, Is.EqualTo((float)expected[a - 1, b - 1]));
                    Assert.That(edge.HazardFactor, Is.EqualTo(safe ? 1f : 2.3f));
                    Assert.That(edge.HasDerelictSignal, Is.EqualTo(!safe));
                }
            }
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
