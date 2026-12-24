using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>
    /// Koridor tehdit veya asteroid yağmuru dalgasının statik tanım varlığı (<c>ScriptableObject</c>).
    /// Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Play Mode'da <c>ScriptableObject</c> üzerine yazılan değerler kalıcı olduğu için çalışma zamanı
    /// sayaçları burada tutulmaz; değerler yalnızca salt-okunur parametre kaynağı olarak okunur.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "WaveDefinition", menuName = "Last Lifeline/Wave Definition")]
    public sealed class WaveDefinition : ScriptableObject
    {
        [SerializeField] private string waveName = "Standard Asteroid Shower";
        [SerializeField] private ThreatKind threatKind = ThreatKind.ShowerAsteroid;
        [SerializeField] private bool isShortcutRoute;
        [SerializeField, Min(1)] private int waveCount = 3;
        [SerializeField, Min(1)] private int asteroidsPerWave = 4;
        [SerializeField, Min(0.5f)] private float waveIntervalSeconds = 3f;
        [SerializeField, Min(0.5f)] private float threatSpeed = 7.5f;
        [SerializeField, Min(1f)] private float threatHitPoints = 60f;
        [SerializeField, Min(1f)] private float threatDamage = 45f;
        [SerializeField, Min(0.5f)] private float hazardFactor = 1.5f;

        public string WaveName => waveName;
        public ThreatKind ThreatKind => threatKind;
        public bool IsShortcutRoute => isShortcutRoute;
        public int WaveCount => waveCount;
        public int AsteroidsPerWave => asteroidsPerWave;
        public float WaveIntervalSeconds => waveIntervalSeconds;
        public float ThreatSpeed => threatSpeed;
        public float ThreatHitPoints => threatHitPoints;
        public float ThreatDamage => threatDamage;
        public float HazardFactor => hazardFactor;
    }
}
