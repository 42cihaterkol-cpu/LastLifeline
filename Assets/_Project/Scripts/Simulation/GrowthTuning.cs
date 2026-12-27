using System;

namespace Game.Simulation
{
    /// <summary>
    /// Oyunun küçük trenle kolay başlayıp büyüdükçe zorlaşması. Kademe 0 = başlangıç, 1 = tam oyun; asteroit ve korsan
    /// asset'lerindeki sayılar tam oyunun sayılarıdır. <c>GameRules</c> asset'inden gelir. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Tüm işlemler O(1), 0 GC.</para>
    /// </summary>
    [Serializable]
    public struct GrowthTuning
    {
        /// <summary>Oyunun başındaki vagon sayısı (kokpit hariç); buraya kadar vagon kademeyi artırmaz.</summary>
        public int StartWagons;

        /// <summary>Vagon payının dolduğu tren boyu (kokpit hariç).</summary>
        public int FullWagons;

        /// <summary>Kademenin vagonlardan gelen payı (0..1); kalanı görevlerden gelir.</summary>
        public float WagonShare;

        /// <summary>Başlangıçta baskın ve yağmur olasılığı, tam oyundakinin bu katıdır.</summary>
        public float StartChance;

        /// <summary>Başlangıçta fırtına yağmurunun olasılığı, tam oyundakinin bu katıdır.</summary>
        public float StartStormChance;

        /// <summary>Başlangıçta tek asteroitlerin arası, tam oyundakinin bu katıdır.</summary>
        public float StartInterval;

        /// <summary>Başlangıçta bir baskındaki en çok gemi.</summary>
        public int StartRaidShips;

        /// <summary>Başlangıçta yağmurun bir dalgasındaki taş.</summary>
        public int StartWaveStones;

        /// <summary>Başlangıç yükünün birimi; ücreti <see cref="EconomyRules.FallbackValuePerUnit"/> ile çarpılır.</summary>
        public int StartCargoUnits;

        /// <summary>Oyunun değerleri. O(1).</summary>
        public static GrowthTuning Default => new GrowthTuning
        {
            StartWagons = 2,
            FullWagons = 6,
            WagonShare = 0.5f,
            StartChance = 0.5f,
            StartStormChance = 0.75f,
            StartInterval = 1.5f,
            StartRaidShips = 1,
            StartWaveStones = 2,
            StartCargoUnits = 10,
        };

        /// <summary>Kademe (0..1).</summary>
        /// <param name="wagons">Kokpit hariç vagon sayısı.</param>
        /// <param name="missionProgress">Görevlerin ortalama ilerlemesi (0..1).</param>
        public readonly float Level(int wagons, float missionProgress)
        {
            float size = Math.Clamp((wagons - StartWagons) / (float)Math.Max(1, FullWagons - StartWagons), 0f, 1f);
            return Lerp(Math.Clamp(missionProgress, 0f, 1f), size, Math.Clamp(WagonShare, 0f, 1f));
        }

        /// <summary>Baskını kademeye göre hafifletir; kademe 0'da TOPLU BASKIN çıkmaz.</summary>
        public readonly RaidSettings Ease(RaidSettings full, float level)
        {
            float chance = Lerp(StartChance, 1f, level);
            full.SafeChance *= chance;
            full.ShortcutChance *= chance;
            full.MassChance *= level;
            full.MaxShips = LerpCount(StartRaidShips, full.MaxShips, level);
            return full;
        }

        /// <summary>Yağmuru ve tek asteroitlerin sıklığını kademeye göre hafifletir.</summary>
        public readonly ShowerSettings Ease(ShowerSettings full, float level)
        {
            float chance = Lerp(StartChance, 1f, level);
            full.SafeChance *= chance;
            full.ShortcutChance *= chance;
            full.StormChance *= Lerp(StartStormChance, 1f, level);
            full.SpawnIntervalSeconds *= Lerp(StartInterval, 1f, level);
            return full;
        }

        /// <summary>Yağmurun bir dalgasındaki taş sayısı.</summary>
        public readonly int WaveStones(int full, float level) => LerpCount(StartWaveStones, full, level);

        /// <summary>Başlangıç sayısı tam oyunun sayısını hiç aşmaz.</summary>
        private static int LerpCount(int start, int full, float level)
            => (int)MathF.Round(Lerp(Math.Min(start, full), full, level), MidpointRounding.AwayFromZero);

        private static float Lerp(float from, float to, float t) => from + ((to - from) * t);
    }
}
