using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// <see cref="RadioSignalChannel"/> telsiz akışını sahneye bağlayan ince <c>MonoBehaviour</c> köprüsü.
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// <c>SendMessage</c> veya string tabanlı event kullanmaz; <c>OnEnable</c>/<c>OnDisable</c> çiftinde
    /// C# <c>event</c> aboneliği açıp kapatır.
    /// </para>
    /// </summary>
    public sealed class RadioSignalFeed : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float dispatchInterval = 1.5f;
        [SerializeField, Min(4)] private int queueCapacity = 16;
        [SerializeField] private bool enableDebugHotkeys = true;
        [SerializeField] private bool logSignals = true;

        private RadioSignalChannel _channel;
        private int _nextSignalId = 1;
        private int _nextPriorityIndex;
        private bool _publishTestRequested;

        /// <summary>HUD veya diğer sistemlerin abone olabileceği C# sinyal yayını olayı.</summary>
        public event Action<RadioSignal> OnSignalReceived;

        /// <summary>Arka plandaki saf C# telsiz kanalı. O(1).</summary>
        public RadioSignalChannel Channel => _channel;

        private void Awake()
        {
            _channel = new RadioSignalChannel(dispatchInterval, queueCapacity);
        }

        private void OnEnable()
        {
            if (_channel == null)
            {
                return;
            }

            _channel.SignalDispatched += HandleSignalDispatched;
        }

        private void Update()
        {
            if (!enableDebugHotkeys)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame)
            {
                _publishTestRequested = true;
            }
        }

        private void FixedUpdate()
        {
            if (_publishTestRequested)
            {
                _publishTestRequested = false;
                SignalPriority priority = (SignalPriority)(_nextPriorityIndex % 4);
                _nextPriorityIndex++;
                PublishSignal(priority, senderSectorId: 100 + (_nextPriorityIndex % 5), messageCode: 1000 + _nextSignalId);
            }

            _channel.Step(Time.fixedDeltaTime);
        }

        private void OnDisable()
        {
            if (_channel == null)
            {
                return;
            }

            _channel.SignalDispatched -= HandleSignalDispatched;
        }

        /// <summary>Yeni bir telsiz sinyalini FIFO kuyruğuna ekler. Kapasite içinde O(1), 0 GC.</summary>
        public void PublishSignal(SignalPriority priority, int senderSectorId, int messageCode)
        {
            var signal = new RadioSignal(_nextSignalId++, priority, senderSectorId, messageCode, Time.time);
            _channel.Publish(in signal);
        }

        private void HandleSignalDispatched(RadioSignal signal)
        {
            OnSignalReceived?.Invoke(signal);

            if (logSignals)
            {
                Debug.Log($"[RadioFeed] Sinyal #{signal.SignalId} | Öncelik: {signal.Priority} | Sektör: {signal.SenderSectorId} | Kod: {signal.MessageCode}");
            }
        }
    }
}
