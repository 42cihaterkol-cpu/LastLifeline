using System;

namespace Game.Simulation
{
    /// <summary>
    /// Asteroit sıklığı ve yağmur olasılıkları; <c>WaveDefinition</c> asset'inden aktarılır. Olasılıklar etap başınadır (0..1).
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public struct ShowerSettings
    {
        /// <summary>İki tekil asteroit sırası arasındaki süre (sn).</summary>
        public float SpawnIntervalSeconds;

        /// <summary>Fırtınada aralık bu oranla kısalır.</summary>
        public float StormSpawnIntervalScale;

        public float SafeChance;
        public float ShortcutChance;
        public float StormChance;

        /// <summary>Kalkıştan sonra yağmurun başlayamayacağı süre (sn).</summary>
        public float GraceSeconds;

        /// <summary>Fırtına yağmurunun, tren alana girdikten ne kadar sonra başladığı (sn).</summary>
        public float StormGraceSeconds;
    }

    /// <summary>
    /// Asteroit yağmurunun ve tekil asteroitlerin zamanı: etapta yağmur çıkacak mı, yolun neresinde başlayacak, fırtına
    /// bunu nasıl değiştirir, sıradaki tekil asteroit ne zaman ve hangi yandan gelir. Asteroitleri kendisi üretmez.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Rastgele sayılar yalnızca kalkışta (iki tane) ve yağmur beklemeyen etapta fırtına başlayınca (bir tane) çekilir.
    /// Geri sarma hiç sayı çekmez.
    /// </para>
    /// <para>Tüm işlemler O(1), alan O(1), 0 GC.</para>
    /// </summary>
    public sealed class ShowerSchedule
    {
        // Yağmur, ilk taşların istasyondan önce yetişebileceği son andan bu kadar (yolun payı) önce başlatılır
        private const float ArrivalMargin = 0.1f;

        private readonly float _earliestStart;
        private readonly float _latestStart;
        private readonly int _skippedTurn;
        private XorShift32 _rng;
        private bool _onShortcut;
        private float _startsAt;
        private bool _fromStorm;

        // Alana girildiğinde etabın süresi; dışarıdayken eksi
        private float _stormSince = -1f;
        private float _spawnTimer;
        private int _spawnTurn;

        /// <param name="seed">Rastgele sayı tohumu.</param>
        /// <param name="firstSpawnSeconds">İlk tekil asteroide kadar geçecek süre.</param>
        /// <param name="earliestStart">Yağmur yolun en erken bu oranında başlar (0..1).</param>
        /// <param name="latestStart">Yağmur yolun en geç bu oranında başlar (0..1).</param>
        /// <param name="skippedTurn">Her kaçıncı tekil asteroit sırası boş geçilir.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="skippedTurn"/> pozitif değilse.</exception>
        public ShowerSchedule(
            uint seed, float firstSpawnSeconds, float earliestStart = 0.2f, float latestStart = 0.6f, int skippedTurn = 3)
        {
            if (skippedTurn <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(skippedTurn), skippedTurn, "Boş sıra aralığı pozitif olmalıdır.");
            }

            _earliestStart = earliestStart;
            _latestStart = Math.Max(earliestStart, latestStart);
            _skippedTurn = skippedTurn;
            _rng = new XorShift32(seed);
            _spawnTimer = firstSpawnSeconds;
        }

        /// <summary>Bu etapta başlamayı bekleyen yağmur var mı. O(1).</summary>
        public bool IsPending { get; private set; }

        /// <summary>Son başlayan yağmur fırtınadan mıydı; öyleyse fırtına bitince o da kesilir. O(1).</summary>
        public bool StartedFromStorm { get; private set; }

        /// <summary>Tren fırtınanın içinde mi. O(1).</summary>
        public bool IsStormy { get; private set; }

        /// <summary>Yağmur olasılığı (yüzde); fırtına riski hattın kendi riskinden düşük olamaz. O(1), 0 GC.</summary>
        public static int ChancePercent(bool shortcut, bool storm, in ShowerSettings settings)
        {
            float chance = LineChance(shortcut, in settings);
            return (int)Math.Round((storm ? Math.Max(settings.StormChance, chance) : chance) * 100f);
        }

        /// <summary>Kalkış: bu etapta yağmur çıkıp çıkmayacağını ve yolun neresinde başlayacağını çeker. O(1), 0 GC.</summary>
        public void BeginLeg(bool shortcut, in ShowerSettings settings)
        {
            IsStormy = false;
            _fromStorm = false;
            _stormSince = -1f;
            _onShortcut = shortcut;
            IsPending = _rng.NextFloat01() < LineChance(shortcut, in settings);
            _startsAt = _rng.NextRange(_earliestStart, _latestStart);
        }

        /// <summary>
        /// Gidilen hatta fırtına olup olmadığını bildirir; her kare çağrılabilir. Başlayınca tekil asteroitler sıklaşır ve
        /// yağmur olasılığı fırtına değerine çıkar; bitince bekleyen fırtına yağmuru iptal olur. O(1), 0 GC.
        /// </summary>
        /// <param name="active">Fırtına sürüyor mu.</param>
        /// <param name="isRaining">Şu anda yağmur yağıyor mu; yağıyorsa yeni şans çekilmez.</param>
        /// <param name="settings">Asset değerleri.</param>
        public void SetStorm(bool active, bool isRaining, in ShowerSettings settings)
        {
            if (active == IsStormy)
            {
                return;
            }

            if (!active)
            {
                RestoreStorm(false);
                return;
            }

            IsStormy = true;
            _spawnTimer = Math.Min(_spawnTimer, SpawnInterval(in settings));
            if (IsPending || isRaining)
            {
                return;
            }

            // Kalkışta yağmur çıkmadıysa yalnızca aradaki fark kadar yeniden şans verilir
            float lineChance = LineChance(_onShortcut, in settings);
            float extra = lineChance >= 1f ? 0f : (settings.StormChance - lineChance) / (1f - lineChance);
            IsPending = _fromStorm = _rng.NextFloat01() < extra;
        }

        /// <summary>
        /// Zaman Pusulası sararken fırtına durumunu kayda uydurur; <see cref="SetStorm"/> gibi yeni yağmur şansı çekmez.
        /// Fırtınadan önceye dönülürse bekleyen fırtına yağmuru iptal olur. O(1), 0 GC.
        /// </summary>
        public void RestoreStorm(bool active)
        {
            IsStormy = active;
            if (!active)
            {
                _stormSince = -1f;
                IsPending &= !_fromStorm;
                _fromStorm = false;
            }
        }

        /// <summary>Etap bitti: bekleyen yağmur ve fırtına durumu silinir. O(1), 0 GC.</summary>
        public void EndLeg()
        {
            IsStormy = false;
            _fromStorm = false;
            _stormSince = -1f;
            IsPending = false;
        }

        /// <summary>
        /// Bekleyen yağmurun zamanı geldiyse onu başlatılmış sayar: yolun çekilen noktası geçilmiş, kalkış bekleme süresi
        /// dolmuş ve korsan kalmamış olmalıdır. İlk taşlar istasyondan önce yetişmeyecekse başlamaz, uyarısı da çıkmaz; yetişsin
        /// diye gerekirse çekilen noktadan erken başlar. Etap başına en çok bir kez <c>true</c> döner. O(1), 0 GC.
        /// </summary>
        /// <param name="travelled">Etabın tamamlanan oranı (0..1).</param>
        /// <param name="legSeconds">Kalkıştan beri geçen süre.</param>
        /// <param name="raidersPresent">Sahada veya sırada korsan var mı.</param>
        /// <param name="settings">Asset değerleri.</param>
        /// <param name="shortcut">Yağmur kestirme hattın yoğunluğunda mı olacak.</param>
        /// <param name="latestTravelled">Bu orandan sonra başlayan yağmurun taşları istasyondan önce yetişemez.</param>
        public bool TryStart(
            float travelled, float legSeconds, bool raidersPresent, in ShowerSettings settings, out bool shortcut,
            float latestTravelled = 1f)
        {
            shortcut = _onShortcut;
            if (IsStormy && _stormSince < 0f)
            {
                _stormSince = legSeconds;
            }

            // Fırtına yağmuru yolun neresinde olunduğuna bakmaz, alana girişi bekler
            float startsAt = Math.Max(_earliestStart, Math.Min(_startsAt, latestTravelled - ArrivalMargin));
            bool isDue = _fromStorm
                ? _stormSince >= 0f && legSeconds - _stormSince >= settings.StormGraceSeconds
                : legSeconds >= settings.GraceSeconds && travelled >= startsAt;
            if (!IsPending || !isDue || travelled > latestTravelled || raidersPresent)
            {
                return false;
            }

            IsPending = false;
            StartedFromStorm = _fromStorm;
            return true;
        }

        /// <summary>Tekil asteroit sayacını ilerletir; süre dolduysa yeniden kurar ve <c>true</c> döner. O(1), 0 GC.</summary>
        public bool StepSpawn(float deltaTime, in ShowerSettings settings)
        {
            _spawnTimer -= deltaTime;
            if (_spawnTimer > 0f)
            {
                return false;
            }

            RestartSpawnTimer(in settings);
            return true;
        }

        /// <summary>Geri sarmadan veya tankerden sonra ilk asteroit tam aralık sonra gelir. O(1), 0 GC.</summary>
        public void RestartSpawnTimer(in ShowerSettings settings) => _spawnTimer = SpawnInterval(in settings);

        /// <summary>
        /// Sıradaki tekil asteroidin yanını ve trene göre kaymasını verir. Her üçüncü sıra eskiden çarpan korsanındı;
        /// asteroit sıklığı aynı kalsın diye boş geçilir. O(1), 0 GC.
        /// </summary>
        /// <param name="side">Geleceği yan.</param>
        /// <param name="column">Kayma sütunu: 0 veya 1.</param>
        /// <returns>Bu sıra boşsa <c>false</c>.</returns>
        public bool TryNextSpawn(out ThreatSide side, out int column)
        {
            _spawnTurn++;
            side = (_spawnTurn % 2 == 0) ? ThreatSide.Top : ThreatSide.Bottom;
            column = (_spawnTurn % _skippedTurn) - 1;
            return column >= 0;
        }

        private float SpawnInterval(in ShowerSettings settings)
            => settings.SpawnIntervalSeconds * (IsStormy ? settings.StormSpawnIntervalScale : 1f);

        private static float LineChance(bool shortcut, in ShowerSettings settings)
            => shortcut ? settings.ShortcutChance : settings.SafeChance;
    }
}
