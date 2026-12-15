using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="ShipFlightSimulation"/> birim testleri:
    /// parametre doğrulama, ileri/geri itici, dönüş ve açı sarma, sönümleme, hız sınırı, boost,
    /// <c>Reset</c> ve 500 adımlık Zero-GC doğrulaması.
    /// </summary>
    public class ShipFlightSimulationTests
    {
        private const float FixedDt = 0.02f; // 50 Hz

        [Test]
        public void Spec_InvalidParameters_ThrowArgumentOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipFlightSpec(0f, 5f, 2f, 10f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipFlightSpec(10f, -1f, 2f, 10f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipFlightSpec(10f, 5f, 0f, 10f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipFlightSpec(10f, 5f, 2f, 0f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipFlightSpec(10f, 5f, 2f, 10f, -0.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShipFlightSpec(10f, 5f, 2f, 10f, 1f, 0.9f));
        }

        [Test]
        public void Input_OutOfRangeValues_AreClampedToUnitRange()
        {
            var input = new ShipFlightInput(throttle: 5f, turn: -3f, boost: true);

            Assert.That(input.Throttle, Is.EqualTo(1f));
            Assert.That(input.Turn, Is.EqualTo(-1f));
            Assert.That(input.Boost, Is.True);
        }

        [Test]
        public void Step_ZeroDeltaTime_IsNoOp_AndNegativeThrows()
        {
            var sim = new ShipFlightSimulation(ShipFlightSpec.Default);
            var input = new ShipFlightInput(1f, 1f);

            sim.Step(in input, 0f);
            Assert.That(sim.State.Position, Is.EqualTo(FlightVector2.Zero));
            Assert.That(sim.State.Speed, Is.EqualTo(0f));

            Assert.Throws<ArgumentOutOfRangeException>(() => sim.Step(in input, -0.02f));
        }

        [Test]
        public void Step_ForwardThrustAtZeroHeading_MovesAlongPositiveZ()
        {
            var sim = new ShipFlightSimulation(ShipFlightSpec.Default);
            var input = new ShipFlightInput(throttle: 1f, turn: 0f);

            for (int i = 0; i < 25; i++)
            {
                sim.Step(in input, FixedDt);
            }

            Assert.That(sim.State.Position.X, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(sim.State.Position.Z, Is.GreaterThan(0f));
            Assert.That(sim.State.Velocity.Z, Is.GreaterThan(0f));
        }

        [Test]
        public void Step_ReverseThrust_MovesAlongNegativeZ()
        {
            var sim = new ShipFlightSimulation(ShipFlightSpec.Default);
            var input = new ShipFlightInput(throttle: -1f, turn: 0f);

            for (int i = 0; i < 25; i++)
            {
                sim.Step(in input, FixedDt);
            }

            Assert.That(sim.State.Position.Z, Is.LessThan(0f));
            Assert.That(sim.State.Velocity.Z, Is.LessThan(0f));
        }

        [Test]
        public void Step_HorizontalCorridorHeading_IgnoresTurnAndMovesAlongPositiveX()
        {
            var spec = new ShipFlightSpec(
                mainThrust: 20f,
                reverseThrust: 10f,
                turnSpeedRadians: MathF.PI * 0.5f,
                maxSpeed: 50f,
                linearDrag: 0f);
            float horizontalHeading = MathF.PI * 0.5f; // +X yatay koridor ekseni
            var sim = new ShipFlightSimulation(spec, new ShipFlightState(
                FlightVector2.Zero, FlightVector2.Zero, horizontalHeading));

            // Turn girdisi verilse de koridor kilitli eksende yönelim değişmez
            var input = new ShipFlightInput(throttle: 1f, turn: 1f);
            for (int i = 0; i < 25; i++)
            {
                sim.Step(in input, FixedDt);
            }

            Assert.That(sim.State.HeadingRadians, Is.EqualTo(horizontalHeading).Within(1e-4f));
            Assert.That(sim.State.Velocity.X, Is.GreaterThan(0f));
            Assert.That(sim.State.Velocity.Z, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Step_SustainedTurnInput_KeepsCorridorHeadingLocked()
        {
            var sim = new ShipFlightSimulation(ShipFlightSpec.Default);
            var turnRight = new ShipFlightInput(0f, 1f);

            for (int i = 0; i < 100; i++)
            {
                sim.Step(in turnRight, FixedDt);
                Assert.That(sim.State.HeadingRadians, Is.EqualTo(0f).Within(1e-5f));
            }
        }

        [Test]
        public void Step_CoastingWithDrag_SlowsDownWithoutReversingDirection()
        {
            var spec = new ShipFlightSpec(20f, 10f, 2f, 30f, linearDrag: 2f);
            var sim = new ShipFlightSimulation(spec, new ShipFlightState(
                FlightVector2.Zero,
                new FlightVector2(0f, 10f),
                0f));

            var idle = new ShipFlightInput(0f, 0f);
            float previousSpeed = sim.State.Speed;

            for (int i = 0; i < 50; i++)
            {
                sim.Step(in idle, FixedDt);
                Assert.That(sim.State.Speed, Is.LessThan(previousSpeed));
                Assert.That(sim.State.Velocity.Z, Is.GreaterThan(0f));
                previousSpeed = sim.State.Speed;
            }
        }

        [Test]
        public void Step_SustainedThrust_ClampsToMaxSpeed_AndBoostRaisesCap()
        {
            var spec = new ShipFlightSpec(
                mainThrust: 50f,
                reverseThrust: 10f,
                turnSpeedRadians: 2f,
                maxSpeed: 12f,
                linearDrag: 0f,
                boostMultiplier: 1.5f);
            var sim = new ShipFlightSimulation(spec);

            var fullThrottle = new ShipFlightInput(1f, 0f, boost: false);
            for (int i = 0; i < 100; i++)
            {
                sim.Step(in fullThrottle, FixedDt);
            }

            Assert.That(sim.State.Speed, Is.EqualTo(12f).Within(1e-4f));

            var boosted = new ShipFlightInput(1f, 0f, boost: true);
            for (int i = 0; i < 100; i++)
            {
                sim.Step(in boosted, FixedDt);
            }

            Assert.That(sim.State.Speed, Is.EqualTo(18f).Within(1e-4f));
        }

        [Test]
        public void Reset_RestoresExactSnapshot()
        {
            var sim = new ShipFlightSimulation(ShipFlightSpec.Default);
            var snapshot = new ShipFlightState(
                new FlightVector2(12.5f, -4.25f),
                new FlightVector2(3f, 4f),
                0.75f);

            sim.Reset(snapshot);

            Assert.That(sim.State.Position, Is.EqualTo(snapshot.Position));
            Assert.That(sim.State.Velocity, Is.EqualTo(snapshot.Velocity));
            Assert.That(sim.State.HeadingRadians, Is.EqualTo(snapshot.HeadingRadians).Within(1e-5f));
        }

        [Test]
        public void Step_FiveHundredTicks_DoesNotAllocateGCMemory()
        {
            var sim = new ShipFlightSimulation(ShipFlightSpec.Default);
            var input = new ShipFlightInput(1f, 0.5f, boost: true);

            TestDelegate runTenSeconds = () =>
            {
                for (int i = 0; i < 500; i++)
                {
                    sim.Step(in input, FixedDt);
                }
            };
            runTenSeconds(); // JIT ısınması

            Assert.That(runTenSeconds, Is.Not.AllocatingGCMemory());
        }
    }
}
