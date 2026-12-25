using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Collections;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// PDF "rewind consistency": <c>Z</c> ile geri sarılan her adım, o anda gerçekten yaşanmış durumla birebir aynıdır.
    /// </summary>
    public sealed class RewindPlayTests : SectorFlightFixture
    {
        private const int DamageStep = 50;
        private const int BreakStep = 75;
        private const int RewindKeyStep = 100;

        /// <summary>Tek fizik adımının sonundaki durum; testin kendi kaydı.</summary>
        private sealed class Moment
        {
            public float Distance;
            public float Speed;
            public float Fuel;
            public float Progress;
            public int[] WagonIds;
            public float[] Integrity;
            public float[] Decay;
        }

        [UnityTest]
        public IEnumerator HoldingZ_ReplaysRecordedMoments_AndRestoresBrokenWagons()
        {
            yield return LoadGame();
            var compass = Object.FindAnyObjectByType<TimeCompassController>();
            Assert.That(compass != null, "Sahnede TimeCompassController yok.");

            int[] original = AttachedIds();
            Assert.That(original.Length, Is.GreaterThan(2), "Bu test en az 2 vagon ister.");
            int credits = Hud.Credits;

            Depart(threats: false);
            Input.Press(Keys.dKey);

            var history = new List<Moment>();
            int rewoundTo = int.MaxValue;
            int rewindSteps = 0;
            float deadline = Time.time + 30f;
            while (true)
            {
                yield return FixedStep;
                Assert.That(Time.time, Is.LessThan(deadline), "Geri sarma başlamadı veya bitmedi.");

                if (compass.IsRewinding)
                {
                    rewindSteps++;
                    int match = FindSame(history, Capture(), Mathf.Min(rewoundTo, history.Count) - 1);
                    Assert.That(match, Is.GreaterThanOrEqualTo(0),
                        "Geri sarmanın " + rewindSteps + ". adımındaki durum seferde hiç yaşanmamış.");
                    rewoundTo = match;
                    continue;
                }

                if (rewindSteps > 0)
                {
                    break;
                }

                history.Add(Capture());
                if (history.Count == DamageStep)
                {
                    Chain.ApplyDamage(Chain.Hull.Next, 5f);
                }
                else if (history.Count == BreakStep)
                {
                    Assert.That(Chain.TryBreakAfter(Chain.Hull.Next), Is.True);
                }
                else if (history.Count == RewindKeyStep)
                {
                    Input.Press(Keys.zKey);
                }
            }

            Input.Release(Keys.zKey);

            // Sefer 10 saniyeden kısa: geri sarma kalkış anına kadar gider
            Assert.That(rewoundTo, Is.EqualTo(0), "Geri sarma ilk kayda ulaşmadı.");
            Assert.That(Chain.HasDetachedSegment, Is.False, "Kopan vagonlar geri dönmedi.");
            Assert.That(AttachedIds(), Is.EqualTo(original));
            Assert.That(Hud.Credits, Is.EqualTo(credits - RewindCharge.Price));
            Assert.That(compass.IsReady, Is.False, "Sefer başına tek hak harcanmadı.");

            // Oyun kaldığı yerden sağlam devam eder
            yield return WaitSteps(50);
            yield return null;
            Assert.That(Hud.IsVoyageActive, Is.True);
            AssertTrainIsWhole("Geri sarma sonrası");
        }

        private Moment Capture()
        {
            ShipFlightState flight = Ship.CurrentState;
            var moment = new Moment
            {
                Distance = flight.CorridorDistance,
                Speed = flight.Speed,
                Fuel = flight.Fuel,
                Progress = Hud.VoyageProgress,
                WagonIds = AttachedIds(),
                Integrity = new float[Chain.AttachedCount],
                Decay = new float[Chain.AttachedCount],
            };

            int i = 0;
            for (DLNode<ShipModuleState> n = Chain.Attached.Head; n != null; n = n.Next, i++)
            {
                moment.Integrity[i] = n.Value.Integrity;
                moment.Decay[i] = n.Value.RemainingDecaySeconds;
            }

            return moment;
        }

        private static int FindSame(List<Moment> history, Moment now, int from)
        {
            for (int i = from; i >= 0; i--)
            {
                Moment then = history[i];
                if (then.Distance == now.Distance && then.Speed == now.Speed && then.Fuel == now.Fuel
                    && then.Progress == now.Progress && Same(then.WagonIds, now.WagonIds)
                    && Same(then.Integrity, now.Integrity) && Same(then.Decay, now.Decay))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool Same<T>(T[] a, T[] b) where T : struct, System.IEquatable<T>
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (!a[i].Equals(b[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
