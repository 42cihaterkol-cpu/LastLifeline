using System;
using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="RadioSignalChannel"/> telgraf akışını sahneye bağlayan ince <c>MonoBehaviour</c> köprüsü: mesajlar
    /// <c>RingQueue</c> içinde bekler ve teker teker abonelere iletilir. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <c>SendMessage</c> veya string tabanlı event kullanmaz; <c>OnEnable</c>/<c>OnDisable</c> çiftinde
    /// C# <c>event</c> aboneliği açıp kapatır.
    /// </para>
    /// </summary>
    public sealed class RadioSignalFeed : MonoBehaviour
    {
        [Tooltip("Sırada mesaj varken ekrandaki mesajın en az kalma süresi (sn).")]
        [SerializeField, Min(0.5f)] private float secondsPerMessage = 2.5f;
        [SerializeField, Min(4)] private int queueCapacity = 16;
        [Tooltip("Menü açıkken bundan uzun bekleyen mesaj artık gösterilmez (sn).")]
        [SerializeField, Min(1f)] private float maxMessageAge = 30f;

        private RadioSignalChannel _channel;
        private int _nextSignalId = 1;
        private bool _paused;

        /// <summary>Sırası gelen mesajı bildirir (HUD abone olur).</summary>
        public event Action<RadioSignal> OnSignalReceived;

        /// <summary>Arka plandaki saf C# telsiz kanalı. O(1).</summary>
        public RadioSignalChannel Channel => _channel ??= new RadioSignalChannel(secondsPerMessage, queueCapacity);

        private void OnEnable()
        {
            Channel.SignalDispatched += HandleSignalDispatched;
        }

        private void FixedUpdate()
        {
            if (!_paused)
            {
                Channel.Step(Time.fixedDeltaTime);
            }
        }

        private void OnDisable()
        {
            Channel.SignalDispatched -= HandleSignalDispatched;
        }

        /// <summary>
        /// Mesajı kuyruğun sonuna ekler. Kuyruk doluysa mesaj atlanır; tampon uçuşta büyümez. O(1), 0 GC.
        /// </summary>
        public void PublishSignal(SignalPriority priority, int senderSectorId, int messageCode)
        {
            if (Channel.PendingCount >= queueCapacity)
            {
                return;
            }

            var signal = new RadioSignal(_nextSignalId++, priority, senderSectorId, messageCode, Time.time);
            Channel.Publish(in signal);
        }

        /// <summary>Mesajın görünmeyeceği ekranlarda akışı bekletir; devam ederken bayatlamış mesajları atar. O(n), 0 GC.</summary>
        public void SetPaused(bool paused)
        {
            if (_paused == paused)
            {
                return;
            }

            _paused = paused;
            if (!paused)
            {
                Channel.RemoveOutside(Time.time - maxMessageAge, float.PositiveInfinity);
            }
        }

        /// <summary>Geri sarılan sürede gelen, henüz gösterilmemiş mesajları siler. O(n), 0 GC.</summary>
        public void DropNewerThan(float timestamp) => Channel.RemoveOutside(float.NegativeInfinity, timestamp);

        private void HandleSignalDispatched(RadioSignal signal) => OnSignalReceived?.Invoke(signal);
    }
}
