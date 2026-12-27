using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Game.Simulation;
using Is = NUnit.Framework.Is;

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. Patlama ışığı: üç boy, süre ve renkler.</summary>
    public sealed class BlastSettingsTests
    {
        private const string Effects = "Assets/_Project/Resources/Effects/";

        /// <summary>Kamera ile patlama arasında istasyon varsa patlama görünmez: ışık derinliğe bakarak çizilir.</summary>
        [TestCase("LL_Blast_Rock")]
        [TestCase("LL_Blast_Raider")]
        [TestCase("LL_Blast_Wagon")]
        [TestCase("LL_Repair_Weld")]
        [TestCase("LL_Repair_Ring")]
        public void Blasts_StayBehindTheStation(string material)
        {
            string text = File.ReadAllText(Effects + material + ".mat");
            Assert.That(text.Contains("- _ZTest: 4\n") || text.Contains("- _ZTest: 4\r\n"), Is.True, "4 = önündeki nesne örter; 8 = her şeyin üstüne çizilir.");
        }

        [Test]
        public void Wagon_IsTheBiggest_AndRockTheSmallest()
        {
            BlastSettings rock = BlastSettings.Rock;
            BlastSettings raider = BlastSettings.Raider;
            BlastSettings wagon = BlastSettings.Wagon;
            Assert.That(raider.Radius, Is.GreaterThan(rock.Radius * 1.25f));
            Assert.That(wagon.Radius, Is.GreaterThan(raider.Radius * 1.25f));
            Assert.That(raider.Seconds, Is.GreaterThan(rock.Seconds));
            Assert.That(wagon.Seconds, Is.GreaterThan(raider.Seconds));
            Assert.That(raider.Sparks, Is.GreaterThan(rock.Sparks));
            Assert.That(wagon.Sparks, Is.GreaterThan(raider.Sparks));
            Assert.That(wagon.Sparks, Is.LessThanOrEqualTo(BlastSettings.MaxSparks));
            Assert.That(wagon.Seconds, Is.LessThanOrEqualTo(1f), "Patlama kısa olmalı.");
        }

        [TestCase(-1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(0.25f, 0.5f)]
        [TestCase(0.5f, 1f)]
        [TestCase(9f, 1f)]
        public void Progress_GoesFromZeroToOne_AndStops(float elapsed, float expected)
            => Assert.That(BlastSettings.Rock.Progress(elapsed), Is.EqualTo(expected).Within(1e-5f));

        [TestCase(0f)]
        [TestCase(-2f)]
        [TestCase(float.NaN)]
        public void BlastWithoutTime_EndsAtOnce(float seconds)
        {
            BlastSettings settings = BlastSettings.Rock;
            settings.Seconds = seconds;
            Assert.That(settings.Progress(0f), Is.EqualTo(1f));
        }

        /// <summary>Sarı yalnızca arızalı vagondadır; patlama ve alev renkleri sarı olamaz.</summary>
        [TestCase("LL_Blast_Rock")]
        [TestCase("LL_Blast_Raider")]
        [TestCase("LL_Blast_Wagon")]
        [TestCase("LL_Thruster_Flame")]
        [TestCase("LL_Repair_Weld")]
        [TestCase("LL_Repair_Ring")]
        public void EffectColors_AreNeverYellow(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Effects + name + ".mat");
            Assert.That(material != null, Is.True, name + " bulunamadı");
            foreach (string property in new[] { "_CoreColor", "_RingColor", "_SparkColor", "_SmokeColor" })
            {
                Color color = material.GetColor(property);
                bool yellow = color.r > 0.4f && color.g > color.r * 0.6f && color.b < color.g * 0.6f;
                Assert.That(yellow, Is.False, name + "." + property + " sarı.");
            }
        }
    }
}
