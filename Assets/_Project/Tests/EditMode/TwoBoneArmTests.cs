using System;
using NUnit.Framework;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Tamir kolunun eklem hesabı.</summary>
    public sealed class TwoBoneArmTests
    {
        private static float Distance(float ax, float ay, float bx, float by)
            => MathF.Sqrt(((ax - bx) * (ax - bx)) + ((ay - by) * (ay - by)));

        [TestCase(3.9f, 0.62f)]
        [TestCase(1.25f, 1.3f)]
        [TestCase(-2f, 0.5f)]
        [TestCase(0.1f, 2f)]
        public void Elbow_KeepsBothLengths_AndBendsUp(float x, float y)
        {
            float wristX = x;
            float wristY = y;
            new TwoBoneArm(2.2f, 2.2f).Solve(0f, 0.9f, ref wristX, ref wristY, out float elbowX, out float elbowY);

            Assert.That(wristX, Is.EqualTo(x).Within(1e-3f), "Yetişilen hedef yerinde kalmalı.");
            Assert.That(wristY, Is.EqualTo(y).Within(1e-3f));
            Assert.That(Distance(0f, 0.9f, elbowX, elbowY), Is.EqualTo(2.2f).Within(1e-3f));
            Assert.That(Distance(elbowX, elbowY, wristX, wristY), Is.EqualTo(2.2f).Within(1e-3f));
            Assert.That(elbowY, Is.GreaterThan((0.9f + wristY) * 0.5f), "Dirsek yukarı bakmalı.");
        }

        [Test]
        public void FarTarget_PullsTheWristBack_InsteadOfStretchingTheArm()
        {
            float x = 30f;
            float y = 0f;
            new TwoBoneArm(2f, 1.5f).Solve(0f, 0f, ref x, ref y, out float elbowX, out float elbowY);
            Assert.That(x, Is.EqualTo(3.5f).Within(0.01f));
            Assert.That(Distance(0f, 0f, elbowX, elbowY), Is.EqualTo(2f).Within(1e-3f));
            Assert.That(Distance(elbowX, elbowY, x, y), Is.EqualTo(1.5f).Within(1e-3f));
        }

        [Test]
        public void TargetOnTheShoulder_GivesNumbers()
        {
            float x = 1f;
            float y = 1f;
            new TwoBoneArm(2f, 1.5f).Solve(1f, 1f, ref x, ref y, out float elbowX, out float elbowY);
            Assert.That(float.IsNaN(x + y + elbowX + elbowY), Is.False);
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, -1f)]
        [TestCase(float.NaN, 1f)]
        public void LengthsMustBePositive(float upper, float lower)
            => Assert.Throws<ArgumentOutOfRangeException>(() => new TwoBoneArm(upper, lower));
    }
}
