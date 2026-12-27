using System;
using NUnit.Framework;
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Kenetlenme bağlantısının iki modülün arasına oturması.</summary>
    public sealed class WagonGapTests
    {
        private static ShipModuleState Wagon(float x, float z, float heading)
            => new ShipModuleState { Position = new FlightVector2(x, z), HeadingRadians = heading };

        [Test]
        public void StraightTrain_FillsExactlyTheEmptySpace()
        {
            float east = MathF.PI * 0.5f;
            var gap = new WagonGap(Wagon(10f, 3f, east), Wagon(7.5f, 3f, east));
            Assert.That(gap.Length, Is.EqualTo(2.5f - (2f * WagonGap.BodyHalfLength)).Within(1e-4f));
            Assert.That(gap.Center.X, Is.EqualTo(8.75f).Within(1e-4f));
            Assert.That(gap.Center.Z, Is.EqualTo(3f).Within(1e-4f));
            Assert.That(gap.HeadingRadians, Is.EqualTo(east).Within(1e-4f));
            Assert.That(gap.IsBridged, Is.True);
        }

        [Test]
        public void Turn_TouchesBothEnds()
        {
            ShipModuleState front = Wagon(0f, 0f, 1.2f);
            ShipModuleState rear = Wagon(-2.2f, -1.1f, 1.6f);
            var gap = new WagonGap(in front, in rear);
            float frontX = gap.Center.X + (MathF.Sin(gap.HeadingRadians) * gap.Length * 0.5f);
            float frontZ = gap.Center.Z + (MathF.Cos(gap.HeadingRadians) * gap.Length * 0.5f);
            Assert.That(frontX, Is.EqualTo(-MathF.Sin(1.2f) * WagonGap.BodyHalfLength).Within(1e-4f));
            Assert.That(frontZ, Is.EqualTo(-MathF.Cos(1.2f) * WagonGap.BodyHalfLength).Within(1e-4f));
        }

        [TestCase(0.5f)]
        [TestCase(6f)]
        public void OverlappingOrFarWagons_AreNotBridged(float spacing)
        {
            var gap = new WagonGap(Wagon(spacing, 0f, MathF.PI * 0.5f), Wagon(0f, 0f, MathF.PI * 0.5f));
            Assert.That(gap.IsBridged, Is.False);
        }

        [TestCase(2.5f, true)]
        [TestCase(3.3f, true)]
        [TestCase(3.4f, false)]
        public void Link_ReachesIntoBothHulls_AndBreaksWhenTheyDriftApart(float spacing, bool bridged)
        {
            const float HullEnd = 1.2f; // modelin ucu (Tools/Blender/build_shell_modules.py)
            var gap = new WagonGap(Wagon(spacing, 0f, MathF.PI * 0.5f), Wagon(0f, 0f, MathF.PI * 0.5f));
            Assert.That(gap.Length, Is.GreaterThan(spacing - (2f * HullEnd)), "Bağlantı iki gövdenin de içine girmeli.");
            Assert.That(gap.IsBridged, Is.EqualTo(bridged));
        }

        [Test]
        public void EveryNeighbourInARealTrain_IsBridged()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            for (int i = 0; i < 4; i++)
            {
                chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Freight, 10f, 20, 100f));
            }

            for (DLNode<ShipModuleState> n = chain.Hull; n.Next != null; n = n.Next)
            {
                Assert.That(new WagonGap(in n.Value, in n.Next.Value).IsBridged, Is.True);
            }
        }
    }
}
