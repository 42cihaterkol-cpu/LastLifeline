using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Patlama parçaları çepeçevre, farklı hız ve dönüşlerle saçılır.</summary>
    public sealed class DebrisPatternTests
    {
        private static DebrisSettings[] Kinds => new[] { DebrisSettings.Rock, DebrisSettings.Metal };

        [Test]
        public void Pieces_FlyInEveryDirection_WithinTheirLimits()
        {
            foreach (DebrisSettings settings in Kinds)
            {
                for (uint seed = 0; seed < 200; seed++)
                {
                    float sumX = 0f;
                    float sumZ = 0f;
                    for (int i = 0; i < settings.Pieces; i++)
                    {
                        DebrisPiece piece = DebrisPattern.Create(i, seed, in settings);
                        float length = MathF.Sqrt((piece.DirectionX * piece.DirectionX) + (piece.DirectionZ * piece.DirectionZ));
                        Assert.That(length, Is.EqualTo(1f).Within(0.001f));
                        Assert.That(piece.Speed, Is.InRange(settings.SpeedMin, settings.SpeedMax));
                        Assert.That(MathF.Abs(piece.Lift), Is.LessThanOrEqualTo(settings.LiftMax));
                        Assert.That(piece.Lifetime, Is.InRange(settings.LifetimeMin, settings.LifetimeMax));
                        Assert.That(MathF.Abs(piece.SpinX), Is.InRange(settings.SpinMin, settings.SpinMax));
                        Assert.That(MathF.Abs(piece.SpinY), Is.InRange(settings.SpinMin, settings.SpinMax));
                        Assert.That(MathF.Abs(piece.SpinZ), Is.InRange(settings.SpinMin, settings.SpinMax));
                        sumX += piece.DirectionX;
                        sumZ += piece.DirectionZ;
                    }

                    float lean = MathF.Sqrt((sumX * sumX) + (sumZ * sumZ)) / settings.Pieces;
                    Assert.That(lean, Is.LessThan(0.35f), "Parçalar tek yana yığılmamalı.");
                }
            }
        }

        [Test]
        public void Neighbours_NeverFlyOnTopOfEachOther()
        {
            DebrisSettings settings = DebrisSettings.Rock;
            for (uint seed = 0; seed < 200; seed++)
            {
                for (int i = 0; i < settings.Pieces; i++)
                {
                    DebrisPiece a = DebrisPattern.Create(i, seed, in settings);
                    DebrisPiece b = DebrisPattern.Create((i + 1) % settings.Pieces, seed, in settings);
                    float dot = (a.DirectionX * b.DirectionX) + (a.DirectionZ * b.DirectionZ);
                    Assert.That(dot, Is.LessThan(0.97f), "Komşu parçalar en az 15 derece ayrılmalı.");
                }
            }
        }

        [Test]
        public void SameSeed_RepeatsTheBurst_AnotherSeedChangesIt()
        {
            DebrisSettings settings = DebrisSettings.Metal;
            Assert.That(DebrisPattern.Create(2, 9u, in settings), Is.EqualTo(DebrisPattern.Create(2, 9u, in settings)));
            for (uint seed = 0; seed < 50; seed++)
            {
                DebrisPiece now = DebrisPattern.Create(0, seed, in settings);
                DebrisPiece next = DebrisPattern.Create(0, seed + 1u, in settings);
                DebrisPiece neighbour = DebrisPattern.Create(1, seed, in settings);
                Assert.That(next.Speed, Is.Not.EqualTo(now.Speed));
                Assert.That(neighbour.Speed, Is.Not.EqualTo(now.Speed));
                Assert.That(neighbour.SpinX, Is.Not.EqualTo(now.SpinX));
            }
        }

        [Test]
        public void Pattern_DoesNotAllocate()
        {
            DebrisSettings settings = DebrisSettings.Rock;
            TestDelegate burst = () =>
            {
                for (int i = 0; i < settings.Pieces; i++)
                {
                    DebrisPattern.Create(i, 4u, in settings);
                }
            };

            burst();
            Assert.That(burst, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Assets_ScatterFiveOrSixPieces()
        {
            var rocks = AssetDatabase.LoadAssetAtPath<WaveDefinition>("Assets/_Project/Data/AsteroidWaveDef.asset");
            var raiders = AssetDatabase.LoadAssetAtPath<RaiderWaveDefinition>("Assets/_Project/Data/RaiderWaveDef.asset");
            foreach (DebrisSettings settings in new[] { rocks.Debris, raiders.Debris })
            {
                Assert.That(settings.Pieces, Is.InRange(5, 6));
                Assert.That(settings.Scale, Is.GreaterThan(0f));
                Assert.That(settings.SpeedMax, Is.GreaterThan(settings.SpeedMin));
                Assert.That(settings.LifetimeMin, Is.GreaterThan(0f));
                Assert.That(settings.ShrinkShare, Is.InRange(0.1f, 1f));
            }
        }
    }
}
