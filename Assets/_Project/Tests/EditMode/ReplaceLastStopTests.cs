using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary><see cref="ReplaceLastStopCommand"/> testleri.</summary>
    public sealed class ReplaceLastStopTests
    {
        [Test]
        public void Replace_SwapsLastStop_AndUndoRestores()
        {
            var map = new StarMap(3, 4);
            map.AddNode(new StarNode(1, "A", 0f, 0f));
            map.AddNode(new StarNode(2, "B", 1f, 0f));
            map.AddNode(new StarNode(3, "C", 2f, 0f));
            map.AddEdge(new RouteEdge(12, 1, 2, RouteEdgeKind.Safe, 100f));
            map.AddEdge(new RouteEdge(13, 1, 3, RouteEdgeKind.Safe, 120f));
            var plan = new RoutePlan(map, startNodeId: 1);
            var history = new RouteEditHistory(8);
            history.Do(new AddStopCommand(plan, 12));

            history.Do(new ReplaceLastStopCommand(plan, 13));
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(3));
            Assert.That(plan.EdgeCount, Is.EqualTo(1));

            history.Undo();
            Assert.That(plan.CurrentEndNodeId, Is.EqualTo(2));
        }
    }
}
