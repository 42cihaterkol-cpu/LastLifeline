using System;

namespace Game.Simulation
{
    /// <summary>
    /// Tamirin görüntü ayarları: geminin gelişi, kolların hızı, kaynak ışığı ve halka. Tamirin süresini, ücretini ve kit
    /// harcamasını etkilemez. <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct RepairShowTuning
    {
        /// <summary>Geminin R ile yapılan vagon tamirine geliş süresi (sn); tamir süresinin içindedir.</summary>
        public float ApproachSeconds;

        /// <summary>Kolların uzanma süresi (sn).</summary>
        public float ReachSeconds;

        /// <summary>Tamirden sonra geminin uzaklaşma süresi (sn); treni bekletmez.</summary>
        public float LeaveSeconds;

        /// <summary>Geminin geldiği uzaklık (m).</summary>
        public float StartDistance;

        /// <summary>Geminin kaybolduğu uzaklık (m).</summary>
        public float ExitDistance;

        /// <summary>İki kaynak parlaması arasındaki süre (sn).</summary>
        public float WeldInterval;

        /// <summary>Kaynak parlaması ve kırmızı kıvılcımları.</summary>
        public BlastSettings Weld;

        /// <summary>Tamir bitince çıkan turkuaz halka.</summary>
        public BlastSettings Ring;

        /// <summary>Vagon Bakım listesinde onarılan satırın çerçevesinin süresi (sn).</summary>
        public float RowFlashSeconds;

        /// <summary>Çerçevenin bu sürede kaç kez yanıp söndüğü.</summary>
        public int RowFlashBlinks;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static RepairShowTuning Default => new RepairShowTuning
        {
            ApproachSeconds = 1.2f,
            ReachSeconds = 0.7f,
            LeaveSeconds = 2.2f,
            StartDistance = 26f,
            ExitDistance = 40f,
            WeldInterval = 0.09f,
            Weld = new BlastSettings { Radius = 0.55f, Seconds = 0.4f, Sparks = 8 },
            Ring = new BlastSettings { Radius = 2f, Seconds = 0.9f, Sparks = 0 },
            RowFlashSeconds = 1.2f,
            RowFlashBlinks = 2,
        };
    }

    /// <summary>
    /// Yolda R ile yapılan vagon tamirine gelen geminin hareketi. Yalnızca görüntüdür: tamiri <see cref="ShipChain"/> yürütür,
    /// gemi onu izler. Tamir biter veya iptal olursa gemi kolları toplayıp gider. Katman: <c>Game.Simulation</c> (saf C#).
    /// Tüm işlemler O(1) zaman ve alan, 0 GC.
    /// </summary>
    public sealed class RepairVisit
    {
        private enum Phase
        {
            None,
            Approaching,
            Working,
            Packing,
            Leaving,
        }

        private readonly RepairShowTuning _tuning;
        private Phase _phase;
        private float _elapsed;
        private bool _abandoned;

        /// <exception cref="ArgumentOutOfRangeException">Sürelerden biri negatifse.</exception>
        public RepairVisit(in RepairShowTuning tuning)
        {
            if (!(tuning.ApproachSeconds >= 0f) || !(tuning.ReachSeconds >= 0f) || !(tuning.LeaveSeconds >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(tuning), "Süreler negatif olamaz.");
            }

            _tuning = tuning;
        }

        /// <summary>Gemi görünüyor mu.</summary>
        public bool IsActive => _phase != Phase.None;

        /// <summary>Gemi süren bir tamire geliyor veya onun başında; değilse yeni tamir için yeniden çağrılmalıdır.</summary>
        public bool IsAttending => !_abandoned && (_phase == Phase.Approaching || _phase == Phase.Working);

        /// <summary>Gemi vagonun yanında duruyor, kollar uzanmalı.</summary>
        public bool WantsArms => _phase == Phase.Working && !_abandoned;

        /// <summary>Geminin durduğu noktaya uzaklığı (m): gelirken eksi, giderken artı.</summary>
        public float Offset
        {
            get
            {
                float left = 1f - Share(_tuning.ApproachSeconds);
                float gone = Share(_tuning.LeaveSeconds);
                return _phase == Phase.Approaching ? -_tuning.StartDistance * left * left
                    : _phase == Phase.Leaving ? _tuning.ExitDistance * gone * gone
                    : 0f;
            }
        }

        /// <summary>Motor sesi için yakınlık (0..1); gemi yoksa veya duruyorsa 0.</summary>
        public float Proximity
            => _phase == Phase.Approaching ? 1f - (-Offset / Math.Max(0.01f, _tuning.StartDistance))
                : _phase == Phase.Leaving ? 1f - (Offset / Math.Max(0.01f, _tuning.ExitDistance))
                : 0f;

        /// <summary>Yeni tamir başladı; gemi gelir.</summary>
        public void Begin()
        {
            _abandoned = false;
            Enter(Phase.Approaching);
        }

        /// <summary>Gemiyi hemen kaldırır (istasyona varıldı veya gemi kokpite çağrıldı).</summary>
        public void Stop() => Enter(Phase.None);

        /// <summary>Gemiyi ilerletir.</summary>
        /// <param name="deltaTime">Zaman adımı (sn).</param>
        /// <param name="repairing">Tamir hâlâ sürüyor mu.</param>
        public void Step(float deltaTime, bool repairing)
        {
            _elapsed += deltaTime;
            _abandoned |= !repairing;
            switch (_phase)
            {
                case Phase.Approaching:
                    if (_elapsed >= _tuning.ApproachSeconds)
                    {
                        Enter(Phase.Working);
                    }

                    break;
                case Phase.Working:
                    if (_abandoned)
                    {
                        Enter(Phase.Packing);
                    }

                    break;
                case Phase.Packing:
                    if (_elapsed >= _tuning.ReachSeconds)
                    {
                        Enter(Phase.Leaving);
                    }

                    break;
                case Phase.Leaving:
                    if (_elapsed >= _tuning.LeaveSeconds)
                    {
                        Enter(Phase.None);
                    }

                    break;
            }
        }

        private void Enter(Phase phase)
        {
            _phase = phase;
            _elapsed = 0f;
        }

        private float Share(float seconds) => seconds > 0f ? Math.Clamp(_elapsed / seconds, 0f, 1f) : 1f;
    }
}
