namespace Game.Simulation
{
    /// <summary>Oyunun neden bittiği. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum GameOverCause
    {
        /// <summary>Yakıt bitti, tanker çağrılmadı.</summary>
        FuelEmpty = 0,

        /// <summary>Kokpit parçalandı, yardım gemisi çağrılmadı.</summary>
        HullLost = 1,
    }

    /// <summary>
    /// Uzayda yakıtın veya kokpit canının bitmesine bağlı Game Over kurallarını tanımlayan saf C# yardımcı.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Karmaşıklık: O(1) zaman, O(1) alan, 0 GC.
    /// </para>
    /// </summary>
    public static class GameOverRules
    {
        /// <summary>
        /// Mekiğin uzayda yakıtsız kalarak mahsur olup olmadığını döndürür; o zaman <see cref="FuelRescue"/> teklif edilir.
        /// Yalnızca seferdeyken (<c>!isDocked</c>) ve <c>fuel &lt;= 0</c> iken <c>true</c> döner;
        /// istasyona kenetlenmiş gemide yakıt 0 olsa bile <c>false</c> döner.
        /// O(1), 0 GC.
        /// </summary>
        public static bool IsStranded(bool isDocked, float fuel) => !isDocked && fuel <= 0f;

        /// <summary>
        /// Kokpitin canı seferde bittiyse <c>true</c>; o zaman <see cref="HullRescue"/> teklif edilir. İstasyonda kokpit
        /// onarılabildiği için <c>false</c> döner. O(1), 0 GC.
        /// </summary>
        public static bool IsHullLost(bool isDocked, float hullIntegrity) => !isDocked && hullIntegrity <= 0f;
    }
}
