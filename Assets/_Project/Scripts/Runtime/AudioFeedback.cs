using UnityEngine;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Tek seferlik ses efekti türleri (<c>Resources/Audio</c>). Katman: <c>Game.Runtime</c>.</summary>
    public enum SfxKind
    {
        TurretShot = 0,
        Impact = 1,
        WagonDetach = 2,
        Warning = 3,
        Money = 4,
        RepairDone = 5,
        Click = 6,
        Explosion = 7,
        Alert = 8,
        TowDock = 9,
        EnemyShot = 10,
        AsteroidBreak = 11,
    }

    /// <summary>
    /// <c>Resources/Audio</c> altındaki 8 sesi önceden ayrılmış <see cref="AudioSource"/> havuzuyla çalan Zero-GC ses
    /// yöneticisi. Katman: <c>Game.Runtime</c>.
    /// <para>
    /// Kurulumda (<c>Awake</c>) tüm klipler yüklenir ve 1 döngülü motor kaynağı + 8 efekt kaynağı tek seferde oluşturulur.
    /// Çalışma zamanında bellek ayırmaz (<c>0 GC</c>); aynı sesin üst üste binip gürültü yapmaması için tür bazlı
    /// bekleme süresi ve aynı tür ses yuvasını yeniden kullanma uygulanır.
    /// </para>
    /// </summary>
    public sealed class AudioFeedback : MonoBehaviour
    {
        private const int SfxCount = 12;
        private const int PoolSize = 10;

        private const string EngineClipPath = "Audio/Sfx_EngineLoop";
        private const string RepairLoopClipPath = "Audio/Sfx_RepairLoop";
        private const string TowLoopClipPath = "Audio/Sfx_TowLoop";
        private const string AsteroidLoopClipPath = "Audio/Sfx_AsteroidLoop";
        private const string StormLoopClipPath = "Audio/Sfx_StormLoop";
        private static readonly string[] ClipPaths =
        {
            "Audio/Sfx_TurretShot",
            "Audio/Sfx_Impact",
            "Audio/Sfx_WagonDetach",
            "Audio/Sfx_Warning",
            "Audio/Sfx_Money",
            "Audio/Sfx_RepairDone",
            "Audio/Sfx_Click",
            "Audio/Sfx_Explosion",
            "Audio/Sfx_Alert",
            "Audio/Sfx_TowDock",
            "Audio/Sfx_TurretShot",
            "Audio/Sfx_AsteroidBreak",
        };

        // Aynı sesin arka arkaya yığılıp gürültü yapmasını önleyen en kısa aralıklar (sn) ve ses düzeyleri.
        private static readonly float[] Cooldowns = { 0.09f, 0.10f, 0.25f, 0.45f, 0.12f, 0.25f, 0.05f, 0.18f, 0.40f, 0.25f, 0.09f, 0.08f };
        private static readonly float[] Volumes = { 0.42f, 0.62f, 0.78f, 0.65f, 0.70f, 0.72f, 0.45f, 0.80f, 0.68f, 0.78f, 0.30f, 0.62f };

        /// <summary>Asteroit yağmurundaki sabit kısık döngü ses düzeyi.</summary>
        public const float AsteroidShowerVolume = 0.35f;

        /// <summary>Tekil yakındaki asteroitlerde en yüksek ses düzeyi (yağmurdan daha kısık).</summary>
        public const float AsteroidNearbyMaxVolume = 0.22f;

        /// <summary>Yakındaki düşman gemileri için tek döngünün en yüksek ses düzeyi (bizim motordan kısık).</summary>
        public const float RaiderEngineMaxVolume = 0.20f;

        private const float EngineMinVolume = 0.16f;
        private const float EngineMaxVolume = 0.42f;
        private const float EngineMinPitch = 0.88f;
        private const float EngineMaxPitch = 1.18f;
        private const float EngineSmoothRate = 3.5f;
        private const float RepairLoopVolume = 0.50f;
        private const float TowLoopVolume = 0.50f;
        private const float AsteroidFadeRate = 1.2f;
        private const float RaiderEnginePitch = 0.94f;
        private const float RaiderFadeRate = 1.6f;
        private const float TankerEngineMinVolume = 0.06f;
        private const float TankerEngineMaxVolume = 0.28f;
        private const float TankerEngineMinPitch = 0.90f;
        private const float TankerEngineMaxPitch = 1.04f;
        private const float TankerFadeRate = 2.0f;

        // Oyuncunun ses ayarının kaydı (PlayerPrefs)
        public const string VolumeKey = "LastLifeline.Volume";
        public const string MutedKey = "LastLifeline.Muted";

        private readonly AudioClip[] _clips = new AudioClip[SfxCount];
        private readonly AudioSource[] _pool = new AudioSource[PoolSize];
        private readonly SfxKind[] _slotKinds = new SfxKind[PoolSize];
        private readonly float[] _lastPlayTimes = new float[SfxCount];
        private readonly float[] _lastVolumes = new float[SfxCount];
        private SoundTuning _tuning = SoundTuning.Default;
        private ShipChainController _train;

        private AudioSource _engineSource;
        private AudioSource _repairSource;
        private AudioSource _towSource;
        private AudioSource _asteroidSource;
        private AudioSource _stormSource;
        private AudioSource _raiderEngineSource;
        private AudioSource _tankerEngineSource;
        private int _nextPoolIndex;
        private bool _muted;
        private bool _paused;

        /// <summary>Sahnedeki aktif ses yöneticisi; yoksa <c>null</c>. O(1).</summary>
        public static AudioFeedback Current { get; private set; }

        /// <summary>Tüm sesler kapalıysa <c>true</c>. O(1).</summary>
        public bool IsMuted => _muted;

        /// <summary>Oyuncunun ses ayarı; değiştirince <see cref="ApplyVolume"/> çağrılır. O(1).</summary>
        public VolumeSetting Volume { get; private set; } = new VolumeSetting(
            SoundTuning.Default.StartPercent, muted: false, SoundTuning.Default.StepPercent);

        /// <summary>Mesafe ayarını ve treni alır, kayıtlı ses düzeyini geri yükler. Oyun açılırken bir kez çağrılır.</summary>
        public void Configure(in SoundTuning tuning, ShipChainController train)
        {
            _tuning = tuning;
            _train = train;
            Volume = new VolumeSetting(
                PlayerPrefs.GetInt(VolumeKey, tuning.StartPercent), PlayerPrefs.GetInt(MutedKey, 0) != 0, tuning.StepPercent);
            ApplyVolume();
        }

        /// <summary><see cref="Volume"/> düzeyini bütün seslere uygular. O(P), 0 GC.</summary>
        public void ApplyVolume()
        {
            AudioListener.volume = Volume.Percent / (float)VolumeSetting.MaxPercent;
            SetMuted(Volume.IsMuted);
        }

        /// <summary>Ses düzeyini sonraki açılış için kaydeder; yalnızca menüde değişince çağrılır.</summary>
        public void SaveVolume()
        {
            PlayerPrefs.SetInt(VolumeKey, Volume.Percent);
            PlayerPrefs.SetInt(MutedKey, Volume.IsMuted ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Trenden bu kadar uzaktaki olayın ses çarpanı. O(1), 0 GC.</summary>
        public float VolumeAt(float distance) => _tuning.VolumeAt(distance);

        private void Awake()
        {
            Current = this;

            for (int i = 0; i < SfxCount; i++)
            {
                _clips[i] = Resources.Load<AudioClip>(ClipPaths[i]);
                _lastPlayTimes[i] = -10f;
            }

            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                _pool[i] = src;
            }

            _engineSource = gameObject.AddComponent<AudioSource>();
            _engineSource.playOnAwake = false;
            _engineSource.loop = true;
            _engineSource.spatialBlend = 0f;
            _engineSource.clip = Resources.Load<AudioClip>(EngineClipPath);
            _engineSource.volume = EngineMinVolume;
            _engineSource.pitch = EngineMinPitch;

            _repairSource = gameObject.AddComponent<AudioSource>();
            _repairSource.playOnAwake = false;
            _repairSource.loop = true;
            _repairSource.spatialBlend = 0f;
            _repairSource.clip = Resources.Load<AudioClip>(RepairLoopClipPath);
            _repairSource.volume = RepairLoopVolume;

            _towSource = gameObject.AddComponent<AudioSource>();
            _towSource.playOnAwake = false;
            _towSource.loop = true;
            _towSource.spatialBlend = 0f;
            _towSource.clip = Resources.Load<AudioClip>(TowLoopClipPath);
            _towSource.volume = TowLoopVolume;

            _asteroidSource = gameObject.AddComponent<AudioSource>();
            _asteroidSource.playOnAwake = false;
            _asteroidSource.loop = true;
            _asteroidSource.spatialBlend = 0f;
            _asteroidSource.clip = Resources.Load<AudioClip>(AsteroidLoopClipPath);
            _asteroidSource.volume = 0f;

            _stormSource = gameObject.AddComponent<AudioSource>();
            _stormSource.playOnAwake = false;
            _stormSource.loop = true;
            _stormSource.spatialBlend = 0f;
            _stormSource.clip = Resources.Load<AudioClip>(StormLoopClipPath);
            _stormSource.volume = 0f;

            _raiderEngineSource = gameObject.AddComponent<AudioSource>();
            _raiderEngineSource.playOnAwake = false;
            _raiderEngineSource.loop = true;
            _raiderEngineSource.spatialBlend = 0f;
            _raiderEngineSource.clip = _engineSource.clip;
            _raiderEngineSource.volume = 0f;
            _raiderEngineSource.pitch = RaiderEnginePitch;

            _tankerEngineSource = gameObject.AddComponent<AudioSource>();
            _tankerEngineSource.playOnAwake = false;
            _tankerEngineSource.loop = true;
            _tankerEngineSource.spatialBlend = 0f;
            _tankerEngineSource.clip = _engineSource.clip;
            _tankerEngineSource.volume = 0f;
            _tankerEngineSource.pitch = TankerEngineMinPitch;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(Current, this))
            {
                Current = null;
            }
        }

        /// <summary>Ses açık/kapalı durumunu değiştirir; kapanınca motor ve aktif efektler hemen susar. O(P), 0 GC.</summary>
        public void SetMuted(bool muted)
        {
            if (_muted == muted)
            {
                return;
            }

            _muted = muted;
            if (_muted)
            {
                StopEngine();
                StopRepairLoop();
                StopTowLoop();
                StopAsteroidLoop();
                StopStormLoop();
                StopRaiderEngineLoop();
                StopTankerEngineLoop();
                for (int i = 0; i < PoolSize; i++)
                {
                    if (_pool[i] != null && _pool[i].isPlaying)
                    {
                        _pool[i].Stop();
                    }
                }
            }
        }

        /// <summary>Oyun duraklatıldığında döngüdeki tüm sesleri anında susturur. O(1), 0 GC.</summary>
        public void SetPaused(bool paused)
        {
            _paused = paused;
            if (_paused)
            {
                StopEngine();
                StopRepairLoop();
                StopTowLoop();
                StopAsteroidLoop();
                StopStormLoop();
                StopRaiderEngineLoop();
                StopTankerEngineLoop();
            }
        }

        /// <summary>
        /// Yakındaki düşman gemileri için tek <c>Sfx_EngineLoop</c> döngüsünü yönetir (birden fazla düşmanda üst üste
        /// binmez; bizden kısık). Duraklatma, sessiz, istasyon veya geri sarmada anında susar. O(1), 0 GC.
        /// </summary>
        public void UpdateRaiderEngineLoop(bool inFlight, float targetVolume, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !inFlight || _raiderEngineSource == null || _raiderEngineSource.clip == null)
            {
                StopRaiderEngineLoop();
                return;
            }

            float clampedTarget = Mathf.Clamp(targetVolume, 0f, RaiderEngineMaxVolume);
            float step = Time.unscaledDeltaTime * RaiderFadeRate;

            if (clampedTarget > 0.001f)
            {
                if (!_raiderEngineSource.isPlaying)
                {
                    _raiderEngineSource.volume = 0f;
                    _raiderEngineSource.pitch = RaiderEnginePitch;
                    _raiderEngineSource.Play();
                }

                _raiderEngineSource.volume = Mathf.MoveTowards(_raiderEngineSource.volume, clampedTarget, step);
                return;
            }

            if (_raiderEngineSource.isPlaying)
            {
                float next = Mathf.MoveTowards(_raiderEngineSource.volume, 0f, step);
                _raiderEngineSource.volume = next;
                if (next <= 0.001f)
                {
                    _raiderEngineSource.Stop();
                }
            }
        }

        /// <summary>
        /// Yakıt tankeri yaklaşırken veya ayrılırken <c>Sfx_EngineLoop</c> döngüsünü çalar; dolumda, duraklatmada,
        /// sessizde, istasyonda ve geri sarmada susar. O(1), 0 GC.
        /// </summary>
        public void UpdateTankerEngineLoop(bool moving, float proximity01, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !moving || _tankerEngineSource == null || _tankerEngineSource.clip == null)
            {
                StopTankerEngineLoop();
                return;
            }

            float p = Mathf.Clamp01(proximity01);
            float targetVolume = Mathf.Lerp(TankerEngineMinVolume, TankerEngineMaxVolume, p);
            float targetPitch = Mathf.Lerp(TankerEngineMinPitch, TankerEngineMaxPitch, p);
            float step = Time.unscaledDeltaTime * TankerFadeRate;

            if (!_tankerEngineSource.isPlaying)
            {
                _tankerEngineSource.volume = targetVolume;
                _tankerEngineSource.pitch = targetPitch;
                _tankerEngineSource.Play();
                return;
            }

            _tankerEngineSource.volume = Mathf.MoveTowards(_tankerEngineSource.volume, targetVolume, step);
            _tankerEngineSource.pitch = Mathf.MoveTowards(_tankerEngineSource.pitch, targetPitch, step);
        }

        /// <summary>
        /// Enkaz çekilirken <c>Sfx_TowLoop</c> döngüsünü çalar; bağlanma, iptal, duraklatma, istasyon, geri sarma
        /// veya sessizde hemen keser. O(1), 0 GC.
        /// </summary>
        public void UpdateTowLoop(bool towing, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !towing || _towSource == null || _towSource.clip == null)
            {
                StopTowLoop();
                return;
            }

            if (!_towSource.isPlaying)
            {
                _towSource.volume = TowLoopVolume;
                _towSource.Play();
            }
        }

        /// <summary>
        /// Asteroit yağmurunda (<see cref="AsteroidShowerVolume"/>) veya yakındaki asteroitlerde mesafeye göre daha
        /// kısık döngü sesini yumuşak açıp kapatır; duraklatma, sessiz, istasyon veya geri sarmada anında susar.
        /// O(1), 0 GC.
        /// </summary>
        public void UpdateAsteroidLoop(bool inFlight, float targetVolume, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !inFlight || _asteroidSource == null || _asteroidSource.clip == null)
            {
                StopAsteroidLoop();
                return;
            }

            float clampedTarget = Mathf.Clamp(targetVolume, 0f, AsteroidShowerVolume);
            float step = Time.unscaledDeltaTime * AsteroidFadeRate;

            if (clampedTarget > 0.001f)
            {
                if (!_asteroidSource.isPlaying)
                {
                    _asteroidSource.volume = 0f;
                    _asteroidSource.Play();
                }

                _asteroidSource.volume = Mathf.MoveTowards(_asteroidSource.volume, clampedTarget, step);
                return;
            }

            if (_asteroidSource.isPlaying)
            {
                float next = Mathf.MoveTowards(_asteroidSource.volume, 0f, step);
                _asteroidSource.volume = next;
                if (next <= 0.001f)
                {
                    _asteroidSource.Stop();
                }
            }
        }

        /// <summary>
        /// Fırtınanın içinde cızırtılı rüzgâr döngüsünü verilen düzeyde çalar; düzey 0'da, duraklatmada ve sessizde susar.
        /// O(1), 0 GC.
        /// </summary>
        public void UpdateStormLoop(float volume, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !(volume > 0f) || _stormSource == null || _stormSource.clip == null)
            {
                StopStormLoop();
                return;
            }

            _stormSource.volume = Mathf.Clamp01(volume);
            if (!_stormSource.isPlaying)
            {
                _stormSource.Play();
            }
        }

        /// <summary>
        /// Tamir sürerken <c>Sfx_RepairLoop</c> döngüsünü çalar; iptal, bitiş, duraklatma veya sessizde hemen keser.
        /// O(1), 0 GC.
        /// </summary>
        public void UpdateRepairLoop(bool repairing, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !repairing || _repairSource == null || _repairSource.clip == null)
            {
                StopRepairLoop();
                return;
            }

            if (!_repairSource.isPlaying)
            {
                _repairSource.volume = RepairLoopVolume;
                _repairSource.Play();
            }
        }

        /// <summary>
        /// Sefer motor döngüsünü hıza göre yumuşak ses ve perde artışıyla günceller; istasyonda, duraklatmada,
        /// geri sarmada veya ses kapalıyken motor susar. O(1), 0 GC.
        /// </summary>
        public void UpdateEngine(bool inFlight, float speed, float maxSpeed, bool paused)
        {
            _paused = paused;
            if (_muted || _paused || !inFlight || _engineSource == null || _engineSource.clip == null)
            {
                StopEngine();
                return;
            }

            float speed01 = maxSpeed > 0.01f ? Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed) : 0f;
            float targetVolume = Mathf.Lerp(EngineMinVolume, EngineMaxVolume, speed01);
            float targetPitch = Mathf.Lerp(EngineMinPitch, EngineMaxPitch, speed01);
            float step = Time.unscaledDeltaTime * EngineSmoothRate;

            if (!_engineSource.isPlaying)
            {
                _engineSource.volume = targetVolume;
                _engineSource.pitch = targetPitch;
                _engineSource.Play();
                return;
            }

            _engineSource.volume = Mathf.MoveTowards(_engineSource.volume, targetVolume, step);
            _engineSource.pitch = Mathf.MoveTowards(_engineSource.pitch, targetPitch, step);
        }

        /// <summary>
        /// Verilen efekt sesini önceden ayrılmış havuzdan çalar. Aynı ses bekleme süresindeyse atlanır, hâlâ
        /// çalıyorsa kendi yuvasında yeniden başlatılarak üst üste yığılma engellenir. Mesafeye bakmaz: arayüz sesleri
        /// ve uyarılar içindir. O(P), 0 GC.
        /// </summary>
        public void Play(SfxKind kind) => Play(kind, 1f);

        /// <summary>Uçuş düzlemindeki bir olayın sesini, trenin en yakın parçasına uzaklığına göre kısarak çalar. O(P + n), 0 GC.</summary>
        public void PlayAt(SfxKind kind, FlightVector2 position)
            => Play(kind, _tuning.VolumeAt(SoundTuning.DistanceToTrain(_train != null ? _train.Chain : null, position)));

        private void Play(SfxKind kind, float scale)
        {
            if (_muted)
            {
                return;
            }

            int idx = (int)kind;
            if ((uint)idx >= SfxCount)
            {
                return;
            }

            AudioClip clip = _clips[idx];
            if (clip == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            float volume = Volumes[idx] * scale;

            // Uzaktaki kısık ses, hemen ardından gelen yakındaki sesi bekletmez
            if (now - _lastPlayTimes[idx] < Cooldowns[idx] && volume <= _lastVolumes[idx])
            {
                return;
            }

            _lastPlayTimes[idx] = now;
            _lastVolumes[idx] = volume;

            int chosen = -1;
            int freeSlot = -1;
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource src = _pool[i];
                if (src == null)
                {
                    continue;
                }

                if (src.isPlaying && _slotKinds[i] == kind && src.volume <= volume)
                {
                    chosen = i;
                    break;
                }

                if (freeSlot < 0 && !src.isPlaying)
                {
                    freeSlot = i;
                }
            }

            if (chosen < 0)
            {
                chosen = freeSlot >= 0 ? freeSlot : _nextPoolIndex;
                _nextPoolIndex = (chosen + 1) % PoolSize;
            }

            AudioSource target = _pool[chosen];
            if (target == null)
            {
                return;
            }

            _slotKinds[chosen] = kind;
            target.Stop();
            target.clip = clip;
            target.volume = volume;
            target.pitch = 1f;
            target.Play();
        }

        private void StopEngine()
        {
            if (_engineSource != null && _engineSource.isPlaying)
            {
                _engineSource.Pause();
            }
        }

        private void StopRepairLoop()
        {
            if (_repairSource != null && _repairSource.isPlaying)
            {
                _repairSource.Stop();
            }
        }

        private void StopTowLoop()
        {
            if (_towSource != null && _towSource.isPlaying)
            {
                _towSource.Stop();
            }
        }

        private void StopStormLoop()
        {
            if (_stormSource != null && _stormSource.isPlaying)
            {
                _stormSource.Stop();
            }
        }

        private void StopAsteroidLoop()
        {
            if (_asteroidSource != null)
            {
                _asteroidSource.volume = 0f;
                if (_asteroidSource.isPlaying)
                {
                    _asteroidSource.Stop();
                }
            }
        }

        private void StopRaiderEngineLoop()
        {
            if (_raiderEngineSource != null)
            {
                _raiderEngineSource.volume = 0f;
                if (_raiderEngineSource.isPlaying)
                {
                    _raiderEngineSource.Stop();
                }
            }
        }

        private void StopTankerEngineLoop()
        {
            if (_tankerEngineSource != null)
            {
                _tankerEngineSource.volume = 0f;
                if (_tankerEngineSource.isPlaying)
                {
                    _tankerEngineSource.Stop();
                }
            }
        }
    }
}
