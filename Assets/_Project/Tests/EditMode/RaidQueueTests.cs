using System;
using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Korsan baskınının kuyrukla yönetilmesi: sıra, aralık ve temizlenme.</summary>
    public sealed class RaidQueueTests
    {
        private const float Dt = 0.02f;

        private static ShipChain Train()
            => new ShipChain(ModuleSpec.CreateHull(), initialHeadingRadians: MathF.PI * 0.5f);

        private static void Run(CorridorCombatSimulation combat, ShipChain chain, float seconds)
        {
            for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++)
            {
                combat.Step(chain, Dt);
            }
        }

        [Test]
        public void Queue_ReturnsShipsInOrder_AfterTheirDelay()
        {
            var raid = new RaidQueue(2);
            raid.Enqueue(new RaidOrder(RaiderType.Heavy, ThreatSide.Top, 3f, 0f));
            raid.Enqueue(new RaidOrder(RaiderType.Hunter, ThreatSide.Bottom, 3f, 1f));

            Assert.That(raid.Step(Dt, out RaidOrder first), Is.True);
            Assert.That(first.Type, Is.EqualTo(RaiderType.Heavy));
            Assert.That(raid.Step(0.5f, out _), Is.False);
            Assert.That(raid.Step(0.6f, out RaidOrder second), Is.True);
            Assert.That(second.Type, Is.EqualTo(RaiderType.Hunter));
            Assert.That(raid.PendingCount, Is.EqualTo(0));
        }

        [Test]
        public void Simulation_SpawnsSecondRaiderAfterStagger()
        {
            var combat = new CorridorCombatSimulation();
            ShipChain chain = Train();
            combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 3f, 0f);
            combat.QueueRaider(RaiderType.Hunter, ThreatSide.Bottom, 3f, 1f);

            Run(combat, chain, 0.1f);
            Assert.That(combat.CountRaiders(), Is.EqualTo(1));
            Assert.That(combat.PendingRaiderCount, Is.EqualTo(1));

            Run(combat, chain, 1.2f);
            Assert.That(combat.CountRaiders(), Is.EqualTo(2));
            Assert.That(combat.PendingRaiderCount, Is.EqualTo(0));
        }

        [Test]
        public void ClearAndWithdraw_DropWaitingShips()
        {
            var combat = new CorridorCombatSimulation();
            combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 3f, 0f);
            combat.Clear();
            Assert.That(combat.PendingRaiderCount, Is.EqualTo(0));

            combat.QueueRaider(RaiderType.Heavy, ThreatSide.Top, 3f, 0f);
            combat.WithdrawRaiders();
            Assert.That(combat.PendingRaiderCount, Is.EqualTo(0));
        }
    }
}
