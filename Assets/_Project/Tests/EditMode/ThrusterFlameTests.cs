using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. İtici alevi gidişin tersine çıkar, dururken kısılır, Shift ile güçlenir.</summary>
    public sealed class ThrusterFlameTests
    {
        private const float Dt = 1f / 60f;

        private static ThrusterTuning Steady
        {
            get
            {
                ThrusterTuning tuning = ThrusterTuning.Default;
                tuning.FlickerShare = 0f;
                return tuning;
            }
        }

        private static void Run(ThrusterFlame flame, float speed, bool boosting, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                flame.Step(speed, boosting, Dt);
            }
        }

        [Test]
        public void Forward_PointsBack_AndReverse_PointsAhead()
        {
            ThrusterTuning tuning = Steady;
            var flame = new ThrusterFlame(in tuning);
            Run(flame, 10f, false, 1f);
            Assert.That(flame.Length, Is.EqualTo(tuning.CruiseLength).Within(1e-4f));
            Run(flame, -4f, false, 1f);
            Assert.That(flame.Length, Is.EqualTo(-tuning.CruiseLength).Within(1e-4f));
            Run(flame, 3f, false, 1f);
            Assert.That(flame.Length, Is.EqualTo(tuning.CruiseLength).Within(1e-4f));
        }

        [Test]
        public void Standing_IsDim_AndStaysOnTheLastSide()
        {
            ThrusterTuning tuning = Steady;
            var flame = new ThrusterFlame(in tuning);
            Assert.That(flame.Length, Is.EqualTo(tuning.IdleLength));
            Run(flame, 10f, false, 1f);
            float bright = flame.Brightness;
            Run(flame, 0f, false, 1f);
            Assert.That(flame.Length, Is.EqualTo(tuning.IdleLength).Within(1e-4f));
            Assert.That(flame.Brightness, Is.LessThan(bright).And.GreaterThan(0f), "Dururken kısık yanmalı, sönmemeli.");
            Run(flame, -10f, false, 1f);
            Run(flame, -0.2f, false, 1f);
            Assert.That(flame.Length, Is.EqualTo(-tuning.IdleLength).Within(1e-4f));
        }

        [Test]
        public void Shift_MakesItLongerWiderAndBrighter_OnlyWhileMoving()
        {
            ThrusterTuning tuning = Steady;
            var flame = new ThrusterFlame(in tuning);
            Run(flame, 10f, false, 1f);
            float length = flame.Length;
            float width = flame.Width;
            float bright = flame.Brightness;
            Assert.That(width, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(bright, Is.EqualTo(1f).Within(1e-4f));
            Run(flame, 10f, true, 1f);
            Assert.That(flame.Length, Is.GreaterThan(length * 1.5f));
            Assert.That(flame.Width, Is.EqualTo(tuning.BoostWidth).Within(1e-4f).And.GreaterThan(width));
            Assert.That(flame.Brightness, Is.EqualTo(tuning.BoostBrightness).Within(1e-4f).And.GreaterThan(bright));
            Run(flame, 0f, true, 1f);
            Assert.That(flame.Length, Is.EqualTo(tuning.IdleLength).Within(1e-4f));
        }

        [Test]
        public void TurningAround_ShrinksThroughZero_WithoutJumping()
        {
            ThrusterTuning tuning = Steady;
            var flame = new ThrusterFlame(in tuning);
            Run(flame, 10f, true, 1f);
            float last = flame.Length;
            bool smallSeen = false;
            for (int i = 0; i < 120; i++)
            {
                flame.Step(-10f, false, Dt);
                Assert.That(MathF.Abs(flame.Length - last), Is.LessThanOrEqualTo((tuning.ChangePerSecond * Dt) + 1e-4f));
                smallSeen |= MathF.Abs(flame.Length) < tuning.IdleLength;
                last = flame.Length;
            }

            Assert.That(smallSeen, Is.True);
            Assert.That(last, Is.EqualTo(-tuning.CruiseLength).Within(1e-4f));
        }

        [Test]
        public void Flicker_StaysSmall_AndNeverTurnsTheFlameAround()
        {
            ThrusterTuning tuning = ThrusterTuning.Default;
            var flame = new ThrusterFlame(in tuning);
            Run(flame, 10f, false, 1f);
            float shortest = float.MaxValue;
            float longest = 0f;
            for (int i = 0; i < 600; i++)
            {
                flame.Step(10f, false, Dt);
                shortest = MathF.Min(shortest, flame.Length);
                longest = MathF.Max(longest, flame.Length);
            }

            float share = tuning.FlickerShare * 1.001f;
            Assert.That(shortest, Is.InRange(tuning.CruiseLength * (1f - share), tuning.CruiseLength * 0.95f));
            Assert.That(longest, Is.InRange(tuning.CruiseLength * 1.05f, tuning.CruiseLength * (1f + share)));
        }

        [Test]
        public void PausedGame_DoesNotMoveTheFlame()
        {
            ThrusterTuning tuning = ThrusterTuning.Default;
            var flame = new ThrusterFlame(in tuning);
            Run(flame, 10f, false, 0.3f);
            float length = flame.Length;
            flame.Step(-10f, true, 0f);
            flame.Step(-10f, true, -1f);
            Assert.That(flame.Length, Is.EqualTo(length));
        }

        [Test]
        public void BadNumbers_AreRejected()
        {
            var changes = new Func<ThrusterTuning, ThrusterTuning>[]
            {
                t => { t.IdleLength = 0f; return t; },
                t => { t.CruiseLength = t.IdleLength; return t; },
                t => { t.BoostLength = t.CruiseLength; return t; },
                t => { t.IdleWidth = 0f; return t; },
                t => { t.BoostWidth = -1f; return t; },
                t => { t.IdleBrightness = -0.1f; return t; },
                t => { t.BoostBrightness = float.NaN; return t; },
                t => { t.MoveSpeed = -1f; return t; },
                t => { t.ChangePerSecond = 0f; return t; },
                t => { t.FlickerShare = 1f; return t; },
                t => { t.FlickerSpeed = -1f; return t; },
            };
            foreach (Func<ThrusterTuning, ThrusterTuning> change in changes)
            {
                ThrusterTuning bad = change(ThrusterTuning.Default);
                Assert.Throws<ArgumentOutOfRangeException>(() => new ThrusterFlame(in bad));
            }
        }

        [Test]
        public void Flame_DoesNotAllocate()
        {
            ThrusterTuning tuning = ThrusterTuning.Default;
            var flame = new ThrusterFlame(in tuning);
            TestDelegate flight = () =>
            {
                for (int i = 0; i < 300; i++)
                {
                    flame.Step(i < 150 ? 10f : -10f, i % 40 < 20, Dt);
                }
            };
            flight();
            Assert.That(flight, Is.Not.AllocatingGCMemory());
        }
    }
}
