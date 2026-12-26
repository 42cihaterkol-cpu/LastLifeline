using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// PDF "Zero-GC target": sefer sırasında scriptlerin <c>Update</c>, <c>FixedUpdate</c> ve <c>LateUpdate</c>
    /// çağrıları bellek ayırmaz.
    /// </summary>
    public sealed class FlightGcAllocTests : SectorFlightFixture
    {
        private const int WarmUpSteps = 75;
        private const float MeasureSeconds = 5f;

        // Son 60 metrede varış istasyonu sahneye kurulur; ölçüm ondan önce biter
        private const float MeasureUntilProgress = 55f;

        private ScriptGcProbe _probe;

        /// <summary>Her <c>Update</c>'te bilerek bellek ayırır; ölçerin çalıştığını kanıtlar.</summary>
        private sealed class DeliberateAllocator : MonoBehaviour
        {
            public byte[] Sink;

            private void Update() => Sink = new byte[64];
        }

        [TearDown]
        public void StopProbe()
        {
            _probe?.Dispose();
            _probe = null;
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator Probe_ReadsZeroWhenIdle_AndCatchesRealAllocation()
        {
            _probe = new ScriptGcProbe();
            yield return WaitFrames(30);
            string idle = _probe.Report();
            Assert.That(_probe.Frames, Is.GreaterThan(0), idle);
            Assert.That(_probe.Total, Is.EqualTo(0), "Oyun kapalıyken de ayırma var; ölçüm güvenilmez. " + idle);
            _probe.Dispose();

            var allocator = new GameObject("DeliberateAllocator").AddComponent<DeliberateAllocator>();
            yield return null;
            _probe = new ScriptGcProbe();
            yield return WaitFrames(30);
            string busy = _probe.Report();
            Object.Destroy(allocator.gameObject);

            Assert.That(_probe.InUpdate, Is.GreaterThanOrEqualTo(_probe.Frames), "Ölçer ayırmayı kaçırdı. " + busy);
        }

        [UnityTest]
        public IEnumerator CalmFlight_ScriptsDoNotAllocate()
        {
            yield return MeasureFlight(threats: false);
        }

        [UnityTest]
        public IEnumerator FlightUnderAsteroids_ScriptsDoNotAllocate()
        {
            // Vagon patlarsa oyun bilerek LogError yazar; bu testin konusu değildir
            LogAssert.ignoreFailingMessages = true;
            yield return MeasureFlight(threats: true);
        }

        /// <summary>
        /// İlk telgraf uçuş sırasında gelince de ayırma olmaz. Metotların ilk derlenmesini de yakalasın diye önce çalışır;
        /// başka bir test telgrafı daha önce gösterdiyse ilk derleme artık ölçülemez.
        /// </summary>
        [UnityTest, Order(0)]
        public IEnumerator FirstTelegraphInFlight_ScriptsDoNotAllocate()
        {
            yield return MeasureFlight(threats: false, telegraph: true);
        }

        private IEnumerator MeasureFlight(bool threats, bool telegraph = false)
        {
            yield return LoadGame();
            Depart(threats);
            Input.Press(Keys.dKey);
            if (threats)
            {
                // Biri üstten, biri alttan iki asteroit hemen yola çıkar; sonrakileri oyun kendisi üretir
                Defense.SpawnSideThreatWave();
                Defense.SpawnSideThreatWave();
            }

            yield return WaitSteps(WarmUpSteps);
            yield return null;

            float startProgress = Hud.VoyageProgress;
            float until = Time.time + MeasureSeconds;
            RadioSignalFeed radio = telegraph ? Object.FindAnyObjectByType<RadioSignalFeed>() : null;
            _probe = new ScriptGcProbe();
            if (telegraph)
            {
                // Korsan duyurusu hemen, enkaz duyurusu sıradaki mesaj olarak gösterilir
                radio.PublishSignal(SignalPriority.Hazard, 0,
                    TelegraphCode.Encode(TelegraphKind.Raider, (int)ThreatSide.Top));
                radio.PublishSignal(SignalPriority.Trade, 0,
                    TelegraphCode.Encode(TelegraphKind.WreckRevealed, (int)DerelictRevealOutcome.IntactBioCargo));
            }

            while (Time.time < until && Hud.VoyageProgress < MeasureUntilProgress)
            {
                yield return null;
            }

            string report = (telegraph ? "Telgraflı sefer, " : threats ? "Asteroitli sefer, " : "Sakin sefer, ")
                + (Hud.VoyageProgress - startProgress).ToString("F0") + " metre, " + _probe.Report();
            int frames = _probe.Frames;
            int total = _probe.Total;
            _probe.Dispose();
            _probe = null;
            Debug.Log("[GC ölçümü] " + report);

            Assert.That(Hud.IsVoyageActive, Is.True, "Ölçüm sırasında sefer bitti.");
            Assert.That(frames, Is.GreaterThan(30), "Ölçüm için yeterli kare yok. " + report);
            if (telegraph)
            {
                Assert.That(radio.Channel.PendingCount, Is.EqualTo(0), "Telgraflar ölçüm sırasında gösterilmedi. " + report);
            }

            Assert.That(total, Is.EqualTo(0), report);
        }

        private static IEnumerator WaitFrames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }
    }
}
