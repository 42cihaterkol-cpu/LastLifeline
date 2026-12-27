using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Olay seslerinin mesafeyle kısılması ve ses ayarının adımları; <c>GameRules</c> asset'inden gelir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    [Serializable]
    public struct SoundTuning
    {
        /// <summary>Trene bu kadar yakın olay tam sesle duyulur (m).</summary>
        public float NearDistance;

        /// <summary>Ses bu uzaklıkta en kısık hâline iner (m).</summary>
        public float FarDistance;

        /// <summary>Uzak olayın sesi (0..1).</summary>
        public float FarVolume;

        /// <summary>Oyun ilk açıldığındaki ses (yüzde).</summary>
        public int StartPercent;

        /// <summary>ESC menüsünde bir basışın değiştirdiği yüzde.</summary>
        public int StepPercent;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static SoundTuning Default => new SoundTuning
        {
            NearDistance = 8f,
            FarDistance = 35f,
            FarVolume = 0.15f,
            StartPercent = 100,
            StepPercent = 10,
        };

        /// <summary>Trenden <paramref name="distance"/> uzaktaki olayın ses çarpanı (<see cref="FarVolume"/>..1). O(1), 0 GC.</summary>
        public readonly float VolumeAt(float distance)
        {
            float t = Math.Clamp((distance - NearDistance) / Math.Max(0.01f, FarDistance - NearDistance), 0f, 1f);
            return 1f + ((FarVolume - 1f) * t);
        }

        /// <summary>Noktanın trenin en yakın bağlı parçasına uzaklığı (m); tren yoksa 0. O(n), 0 GC.</summary>
        public static float DistanceToTrain(ShipChain chain, FlightVector2 point)
        {
            if (chain == null || chain.Attached.Head == null)
            {
                return 0f;
            }

            float nearest = float.MaxValue;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                float dx = n.Value.Position.X - point.X;
                float dz = n.Value.Position.Z - point.Z;
                nearest = Math.Min(nearest, (dx * dx) + (dz * dz));
            }

            return MathF.Sqrt(nearest);
        }
    }
}
