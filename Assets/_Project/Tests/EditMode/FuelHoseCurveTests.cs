using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Yakıt borusunun şekli.</summary>
    public class FuelHoseCurveTests
    {
        private static readonly FuelHoseCurve Curve = new FuelHoseCurve(4.5f, 0.9f, 0.8f, 1.1f);

        [Test]
        public void Hose_StartsAtTheTanker_AndEndsOnTheCockpit()
        {
            Curve.PointAt(0f, out float across, out float height);
            Assert.That(across, Is.EqualTo(0f));
            Assert.That(height, Is.EqualTo(0.9f).Within(1e-5f));
            Curve.PointAt(1f, out across, out height);
            Assert.That(across, Is.EqualTo(4.5f));
            Assert.That(height, Is.EqualTo(0.8f).Within(1e-5f));
            Curve.PointAt(2f, out across, out _);
            Assert.That(across, Is.EqualTo(4.5f), "Boru kokpiti aşmaz.");
        }

        [Test]
        public void Hose_AlwaysReachesForward_AndNeverSinksBelowItsEnds()
        {
            float last = -1f;
            for (int i = 0; i <= 50; i++)
            {
                Curve.PointAt(i / 50f, out float across, out float height);
                Assert.That(across, Is.GreaterThan(last));
                Assert.That(height, Is.GreaterThanOrEqualTo(0.8f - 1e-5f));
                last = across;
            }

            Assert.That(() => { Curve.PointAt(0.5f, out _, out _); }, Is.Not.AllocatingGCMemory());
        }
    }
}
