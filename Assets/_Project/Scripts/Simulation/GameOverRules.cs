namespace Game.Simulation
{
    /// <summary>
    /// Uzayda yakıt tükenmesine bağlı Game Over kuralını tanımlayan saf C# yardımcı.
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
    }
}
