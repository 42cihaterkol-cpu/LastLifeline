using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Trenin iki yanındaki şeritlerden boş olanı seçer: yardım gemileri ve enkazlar istasyon modelinin içine girmez. Üst taraf
    /// gidiş yönünün solu, ekranda yukarısıdır. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Seçim O(şeridin boyu), gemi çağrılırken veya enkaz çıkarken bir kez yapılır; 0 GC.</para>
    /// </summary>
    public static class SideLane
    {
        /// <summary>Şeritteki geminin veya vagonun, istasyona bu kadar yaklaşmasına izin verilmeyen yarı genişliği (m).</summary>
        public const float HalfWidth = StationFootprint.MaxRadius;

        // İstasyonun içinden geçmek, boşta duran enkaza değmekten kötüdür
        private const int StationCost = 2;
        private const int WreckCost = 1;

        /// <summary>Şeridin <paramref name="at"/> hizasındaki noktası.</summary>
        /// <param name="at">Trenin ekseni üzerindeki yer.</param>
        /// <param name="headingRadians">Trenin yönü.</param>
        /// <param name="lane">Şeridin eksene uzaklığı (m).</param>
        /// <param name="top">Üst taraf mı.</param>
        /// <param name="ahead">Bu yerden ne kadar ileride (m).</param>
        public static FlightVector2 PointAt(FlightVector2 at, float headingRadians, float lane, bool top, float ahead = 0f)
        {
            float forwardX = MathF.Sin(headingRadians);
            float forwardZ = MathF.Cos(headingRadians);
            float across = top ? lane : -lane;
            return new FlightVector2(
                at.X + (forwardX * ahead) - (forwardZ * across), at.Z + (forwardZ * ahead) + (forwardX * across));
        }

        /// <summary>Geçilecek yolun tamamı boş olan tarafı seçer; iki taraf eşitse istenen taraf kalır.</summary>
        /// <param name="stations">Sahnedeki istasyonlar; yoksa <c>null</c>.</param>
        /// <param name="wreck">Yan şeritte bekleyen enkaz; yoksa <c>null</c>.</param>
        /// <param name="at">Trenin ekseni üzerindeki yer.</param>
        /// <param name="headingRadians">Trenin yönü.</param>
        /// <param name="lane">Şeridin eksene uzaklığı (m).</param>
        /// <param name="back">Yolun bu yerin gerisinde kalan boyu (m).</param>
        /// <param name="ahead">Yolun bu yerin ilerisindeki boyu (m).</param>
        /// <param name="preferTop">İki taraf da uygunsa üst taraf mı.</param>
        /// <returns>Üst taraf seçildiyse <c>true</c>.</returns>
        public static bool PickTop(
            StationObstacles stations, DLNode<ShipModuleState> wreck, FlightVector2 at, float headingRadians, float lane,
            float back, float ahead, bool preferTop)
        {
            int preferred = Cost(stations, wreck, at, headingRadians, lane, back, ahead, preferTop);
            return preferred == 0 || preferred <= Cost(stations, wreck, at, headingRadians, lane, back, ahead, !preferTop)
                ? preferTop
                : !preferTop;
        }

        private static int Cost(
            StationObstacles stations, DLNode<ShipModuleState> wreck, FlightVector2 at, float headingRadians, float lane,
            float back, float ahead, bool top)
        {
            FlightVector2 from = PointAt(at, headingRadians, lane, top, -back);
            FlightVector2 to = PointAt(at, headingRadians, lane, top, ahead);
            int cost = stations != null && stations.TouchesPath(from, to, HalfWidth) ? StationCost : 0;
            if (wreck == null)
            {
                return cost;
            }

            float dx = wreck.Value.Position.X - at.X;
            float dz = wreck.Value.Position.Z - at.Z;
            float forwardX = MathF.Sin(headingRadians);
            float forwardZ = MathF.Cos(headingRadians);
            float along = (dx * forwardX) + (dz * forwardZ);
            float across = (dz * forwardX) - (dx * forwardZ);
            return along > -back && along < ahead && (across > 0f) == top ? cost + WreckCost : cost;
        }
    }
}
