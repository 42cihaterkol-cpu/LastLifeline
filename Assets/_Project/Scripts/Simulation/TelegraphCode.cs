using System;

namespace Game.Simulation
{
    /// <summary>Telgraf mesajının türü. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum TelegraphKind
    {
        None = 0,

        /// <summary>Ek bilgi: <see cref="ThreatSide"/>.</summary>
        Asteroid = 1,
        AsteroidShower = 2,

        /// <summary>Ek bilgi: <see cref="ThreatSide"/>.</summary>
        Raider = 3,

        /// <summary>Ek bilgi: alana en yakın istasyon.</summary>
        StormWarning = 4,
        StormStarted = 5,
        StormEnded = 6,

        /// <summary>Ek bilgi: istasyon kimliği.</summary>
        VipArrived = 7,
        VipLeft = 8,

        /// <summary>Ek bilgi: kopan parçanın ilk vagonunun <see cref="ModuleKind"/> değeri.</summary>
        WagonDetached = 9,

        /// <summary>Ek bilgi: ödenen kredi; istasyon <see cref="RadioSignal.SenderSectorId"/> içindedir.</summary>
        Delivery = 10,

        WreckSighted = 11,

        /// <summary>Ek bilgi: <see cref="DerelictRevealOutcome"/>.</summary>
        WreckRevealed = 12,
    }

    /// <summary>
    /// Mesaj türünü ve tek sayılık ek bilgiyi <see cref="RadioSignal.MessageCode"/> içine sığdırır; böylece kuyrukta yazı
    /// taşınmaz. Katman: <c>Game.Simulation</c> (saf C#). Tüm işlemler O(1), 0 GC.
    /// </summary>
    public static class TelegraphCode
    {
        public const int MaxArgument = 999999;
        private const int KindStep = MaxArgument + 1;

        /// <summary>Kodu kurar; ek bilgi <c>0 .. MaxArgument</c> aralığına sıkıştırılır.</summary>
        public static int Encode(TelegraphKind kind, int argument = 0)
            => ((int)kind * KindStep) + Math.Max(0, Math.Min(MaxArgument, argument));

        /// <summary>Kodu türüne ve ek bilgisine ayırır.</summary>
        public static TelegraphKind Decode(int code, out int argument)
        {
            argument = code % KindStep;
            return (TelegraphKind)(code / KindStep);
        }
    }
}
