using System;
using NUnit.Framework;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. R tamirine gelen geminin hareketi; tamirin süresine karışmaz.</summary>
    public sealed class RepairVisitTests
    {
        private const float Step = 0.02f;

        private static RepairVisit Visit() => new RepairVisit(RepairShowTuning.Default);

        private static void Run(RepairVisit visit, float seconds, bool repairing)
        {
            int steps = (int)MathF.Round(seconds / Step);
            for (int i = 0; i < steps; i++)
            {
                visit.Step(Step, repairing);
            }
        }

        [Test]
        public void ShipArrives_HoldsTheWagon_AndWeldsInsideTheRepairTime()
        {
            RepairShowTuning tuning = RepairShowTuning.Default;
            Assert.That(tuning.ApproachSeconds + tuning.ReachSeconds, Is.LessThan(ShipChain.RepairDurationSeconds - 2f),
                "Kaynağa en az iki saniye kalmalı.");

            RepairVisit visit = Visit();
            Assert.That(visit.IsActive, Is.False);
            visit.Begin();
            Assert.That(visit.Offset, Is.EqualTo(-tuning.StartDistance));
            Assert.That(visit.WantsArms, Is.False, "Kollar gemi durmadan uzanmamalı.");

            Run(visit, tuning.ApproachSeconds + 0.1f, repairing: true);
            Assert.That(visit.Offset, Is.EqualTo(0f));
            Assert.That(visit.WantsArms, Is.True);

            Run(visit, 60f, repairing: true);
            Assert.That(visit.WantsArms, Is.True, "Gemi tamir bitmeden gitmemeli.");
        }

        [Test]
        public void ShipComesCloser_NeverJumps()
        {
            RepairVisit visit = Visit();
            visit.Begin();
            float last = visit.Offset;
            for (int i = 0; i < 500; i++)
            {
                visit.Step(Step, repairing: i < 200);
                if (!visit.IsActive)
                {
                    return;
                }

                Assert.That(visit.Offset, Is.GreaterThanOrEqualTo(last), "Gemi hep ileri gitmeli.");
                Assert.That(visit.Offset - last, Is.LessThan(1.5f), "Gemi sıçramamalı.");
                last = visit.Offset;
            }

            Assert.Fail("Gemi gitmedi.");
        }

        [Test]
        public void FinishedRepair_FoldsTheArmsFirst_ThenLeaves()
        {
            RepairShowTuning tuning = RepairShowTuning.Default;
            RepairVisit visit = Visit();
            visit.Begin();
            Run(visit, 5f, repairing: true);
            Run(visit, tuning.ReachSeconds * 0.5f, repairing: false);
            Assert.That(visit.WantsArms, Is.False);
            Assert.That(visit.Offset, Is.EqualTo(0f), "Kollar toplanmadan gemi kalkmamalı.");

            Run(visit, tuning.ReachSeconds + (tuning.LeaveSeconds * 0.5f), repairing: false);
            Assert.That(visit.Offset, Is.GreaterThan(0f));
            Run(visit, tuning.LeaveSeconds, repairing: false);
            Assert.That(visit.IsActive, Is.False);
        }

        /// <summary>Oyuncu gaz verip tamiri bozar ve hemen başka vagona R derse gemi eski vagona gitmemeli.</summary>
        [Test]
        public void CancelledRepair_IsNotAttended_EvenIfAnotherStartsAtOnce()
        {
            RepairVisit visit = Visit();
            visit.Begin();
            visit.Step(Step, repairing: true);
            Assert.That(visit.IsAttending, Is.True);
            visit.Step(Step, repairing: false);
            Assert.That(visit.IsAttending, Is.False);
            Run(visit, RepairShowTuning.Default.ApproachSeconds + 0.1f, repairing: true);
            Assert.That(visit.WantsArms, Is.False);

            visit.Begin();
            Assert.That(visit.IsAttending, Is.True);
        }

        [Test]
        public void Stop_RemovesTheShipAtOnce()
        {
            RepairVisit visit = Visit();
            visit.Begin();
            visit.Stop();
            Assert.That(visit.IsActive, Is.False);
            Assert.That(visit.IsAttending, Is.False);
            Assert.That(visit.Proximity, Is.EqualTo(0f));
        }

        [Test]
        public void NegativeTimes_AreRejected()
        {
            RepairShowTuning tuning = RepairShowTuning.Default;
            tuning.LeaveSeconds = -1f;
            Assert.Throws<ArgumentOutOfRangeException>(() => new RepairVisit(in tuning));
        }
    }
}
