using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Uzaktaki olayın kısılması ve oyuncunun ses ayarı.</summary>
    public class SoundSettingsTests
    {
        private const float East = MathF.PI * 0.5f;

        private static ShipChain Train(int wagons)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull(), 3.5f, 0f, new FlightVector2(0f, 0f), East);
            for (int i = 0; i < wagons; i++)
            {
                chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, maxIntegrity: 100f));
            }

            chain.UpdateFollow(new FlightVector2(0f, 0f), East, 0f);
            return chain;
        }

        [Test]
        public void NearEvents_AreFull_FarOnesAreQuiet_AndNothingInBetweenJumps()
        {
            SoundTuning sound = SoundTuning.Default;
            Assert.That(sound.VolumeAt(0f), Is.EqualTo(1f));
            Assert.That(sound.VolumeAt(sound.NearDistance), Is.EqualTo(1f));
            Assert.That(sound.VolumeAt(sound.FarDistance), Is.EqualTo(sound.FarVolume).Within(1e-5f));
            Assert.That(sound.VolumeAt(10000f), Is.EqualTo(sound.FarVolume).Within(1e-5f), "Uzaktaki kısık da olsa duyulur.");
            float last = 1f;
            for (float d = sound.NearDistance + 1f; d <= sound.FarDistance; d += 1f)
            {
                float now = sound.VolumeAt(d);
                Assert.That(now, Is.LessThan(last));
                Assert.That(last - now, Is.LessThan(0.05f));
                last = now;
            }
        }

        [Test]
        public void Distance_IsMeasuredFromTheNearestWagon()
        {
            ShipChain chain = Train(4); // vagonlar 2,5 m arayla batıya uzanır
            Assert.That(SoundTuning.DistanceToTrain(chain, new FlightVector2(6f, 8f)), Is.EqualTo(10f).Within(0.01f));
            Assert.That(SoundTuning.DistanceToTrain(chain, new FlightVector2(-10f, 3f)), Is.EqualTo(3f).Within(0.01f));
            Assert.That(SoundTuning.DistanceToTrain(null, new FlightVector2(50f, 0f)), Is.EqualTo(0f));

            float sum = 0f;
            Assert.That(() => { sum += SoundTuning.DistanceToTrain(chain, new FlightVector2(1f, 2f)); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void DetachedWagon_DoesNotBringTheListenerCloser()
        {
            ShipChain chain = Train(3);
            Assert.That(chain.TryBreakAfter(chain.Hull.Next), Is.True);
            chain.UpdateFollow(new FlightVector2(60f, 0f), East, 60f);
            Assert.That(SoundTuning.DistanceToTrain(chain, new FlightVector2(-5f, 0f)), Is.GreaterThan(50f));
        }

        [Test]
        public void Volume_StepsDownToOff_AndBackUp()
        {
            var volume = new VolumeSetting(20, muted: false, step: 10);
            volume.Lower();
            Assert.That(volume.Percent, Is.EqualTo(10));
            Assert.That(volume.Output, Is.EqualTo(0.1f));
            volume.Lower();
            Assert.That(volume.IsMuted, Is.True);
            Assert.That(volume.Output, Is.EqualTo(0f));
            Assert.That(volume.CanLower, Is.False);
            volume.Lower();
            Assert.That(volume.Percent, Is.EqualTo(10));

            volume.Raise();
            Assert.That(volume.IsMuted, Is.False);
            Assert.That(volume.Percent, Is.EqualTo(10), "İlk basış yalnızca sesi açar.");
            for (int i = 0; i < 20; i++)
            {
                volume.Raise();
            }

            Assert.That(volume.Percent, Is.EqualTo(100));
            Assert.That(volume.CanRaise, Is.False);
        }

        [Test]
        public void Muting_RemembersTheLevel()
        {
            var volume = new VolumeSetting(70, muted: false, step: 10);
            volume.ToggleMuted();
            Assert.That(volume.Output, Is.EqualTo(0f));
            Assert.That(volume.Percent, Is.EqualTo(70));
            volume.ToggleMuted();
            Assert.That(volume.Output, Is.EqualTo(0.7f));
        }

        [TestCase(-50, 10)]
        [TestCase(0, 10)]
        [TestCase(64, 60)]
        [TestCase(66, 70)]
        [TestCase(5000, 100)]
        public void BrokenSave_IsPulledToAValidStep(int saved, int expected)
        {
            Assert.That(new VolumeSetting(saved, muted: false, step: 10).Percent, Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(-10)]
        [TestCase(30)]
        public void Step_MustDivideTheRange(int step)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new VolumeSetting(100, false, step));
        }
    }
}
