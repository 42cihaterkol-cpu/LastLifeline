using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Yan yana uçan korsan gemisinin türü. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum RaiderType
    {
        /// <summary>Korsan değil ya da düz hatta uçan eski tehdit.</summary>
        None = 0,

        /// <summary>Ağır akıncı: hızlanan trenin gerisinde kalır.</summary>
        Heavy = 1,

        /// <summary>Hızlı avcı: hızlanan trene de yetişir.</summary>
        Hunter = 2,
    }

    /// <summary>Korsan gemisinin davranış aşaması. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum RaiderStage
    {
        Approach = 0,
        Escort = 1,
        Withdraw = 2,
    }

    /// <summary>Korsan baskınının ayarları; Inspector değerleri buradan aktarılır. Katman: <c>Game.Simulation</c>.</summary>
    public struct RaiderSettings
    {
        public int MaxShips;

        /// <summary>Korsanı düşüren taret mermisi; taretin hasarından bağımsızdır.</summary>
        public int TurretHitsToKill;

        /// <summary>
        /// Vurulan korsan bu süre (sn) yeniden hedef alınamaz. Taret sayısı ne olursa olsun korsan trenin yanında en az
        /// (<see cref="TurretHitsToKill"/> - 1) bekleme kadar kalır.
        /// </summary>
        public float HitPauseSeconds;
        public float ShotDamage;
        public float FireInterval;
        public float FireRange;
        public float DurationSeconds;
        public float SideDistance;

        /// <summary>Aynı yandaki ikinci geminin fazladan uzaklığı.</summary>
        public float LaneGap;
        public float ApproachSpeed;
        public float HeavyMaxSpeed;
        public float HunterMaxSpeed;
        public float HeavySizeScale;
        public float HunterSizeScale;

        /// <summary>Aynı vagona bu kadar isabet gelince vagon arkasındakilerle kopar.</summary>
        public int HitsToDetach;

        /// <summary>Geminin ivmesi, süzülmesi ve çekilmesi.</summary>
        public RaiderFlight Flight;

        /// <summary>Varsayılan baskın ayarları. O(1).</summary>
        public static RaiderSettings Default => new RaiderSettings
        {
            MaxShips = 2,
            TurretHitsToKill = 3,
            HitPauseSeconds = 1.3f,
            ShotDamage = 8f,
            FireInterval = 2f,
            FireRange = 7f,
            DurationSeconds = 20f,
            SideDistance = 4.5f,
            LaneGap = 1.6f,
            ApproachSpeed = 12f,
            HeavyMaxSpeed = 6f,
            HunterMaxSpeed = 10f,
            HeavySizeScale = 1.25f,
            HunterSizeScale = 0.85f,
            HitsToDetach = ShipChain.DefaultRaiderHitLimit,
            Flight = RaiderFlight.Default,
        };
    }

    /// <summary>Korsanın bir vagona ateş etme olayı. Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.</summary>
    public readonly struct RaiderShotEvent
    {
        public readonly int ThreatId;
        public readonly int HitModuleId;
        public readonly FlightVector2 Origin;
        public readonly FlightVector2 Target;
        public readonly bool SegmentDetached;

        public RaiderShotEvent(int threatId, int hitModuleId, FlightVector2 origin, FlightVector2 target, bool segmentDetached)
        {
            ThreatId = threatId;
            HitModuleId = hitModuleId;
            Origin = origin;
            Target = target;
            SegmentDetached = segmentDetached;
        }
    }

    /// <summary>
    /// Korsan baskını: gemiler yandan yaklaşır, trenle yan yana uçar, vagonlara ateş eder ve süre dolunca çekilir.
    /// Trene çarpmazlar. Taretler ve Tıkla-Odaklan diğer tehditlerle aynı yoldan çalışır. <c>Step</c> payı O(R × M), 0 GC.
    /// </summary>
    public sealed partial class CorridorCombatSimulation
    {
        private RaiderSettings _raiderSettings = RaiderSettings.Default;
        private float _lastHullX;
        private bool _hasLastHullX;
        private float _trainVelocityX;

        /// <summary>Bir korsan vagona ateş ettiğinde tetiklenir.</summary>
        private readonly RaidQueue _raid = new RaidQueue();

        public event Action<RaiderShotEvent> RaiderFired;

        /// <summary>Kuyrukta sırasını bekleyen korsan gemisi sayısı. O(1).</summary>
        public int PendingRaiderCount => _raid.PendingCount;

        /// <summary>Baskın gemisini kuyruğa ekler; <paramref name="delaySeconds"/> öncekinden sonraki bekleme. O(1), 0 GC.</summary>
        public void QueueRaider(RaiderType type, ThreatSide side, float warningSeconds, float delaySeconds)
            => _raid.Enqueue(new RaidOrder(type, side, warningSeconds, delaySeconds));

        /// <summary>Son adımda ölçülen tren hızı (+X). O(1).</summary>
        public float TrainVelocityX => _trainVelocityX;

        /// <summary>Baskın ayarlarını günceller; sahadaki gemilere de uygulanır. O(1), 0 GC.</summary>
        public void ConfigureRaiders(in RaiderSettings settings)
        {
            if (settings.TurretHitsToKill < 1 || settings.HitPauseSeconds < 0f || settings.LaneGap < 0f || settings.ShotDamage < 0f || settings.FireInterval <= 0f
                || settings.DurationSeconds <= 0f || settings.HeavySizeScale <= 0f || settings.HunterSizeScale <= 0f
                || settings.HitsToDetach < 1 || !(settings.Flight.PatrolSeconds > 0f && settings.Flight.WithdrawSeconds > 0f
                    && settings.Flight.Acceleration > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(settings), "Korsan ayarları geçersiz.");
            }

            _raiderSettings = settings;
        }

        /// <summary>Sahadaki (uyarı aşaması dahil) korsan gemisi sayısı. O(C), 0 GC.</summary>
        public int CountRaiders()
        {
            int count = 0;
            for (int i = 0; i < _threats.Length; i++)
            {
                if (_threats[i].IsActive && _threats[i].Raider != RaiderType.None)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Trenin yanında, ekran dışında bir korsan gemisi üretir. Gemi sınırı dolduysa, yağmur sürüyorsa veya
        /// yer yoksa <c>0</c> döner. O(C + M), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="chain"/> null ise.</exception>
        public int SpawnRaider(ShipChain chain, RaiderType type, ThreatSide side, float warningSeconds)
        {
            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (type == RaiderType.None || _shower.IsActive || CountRaiders() >= _raiderSettings.MaxShips)
            {
                return 0;
            }

            MeasureTrain(chain, out float minX, out float maxX);
            float spawnDistance = side == ThreatSide.Top ? _topSpawnDistance : _bottomSpawnDistance;
            float sideSign = side == ThreatSide.Top ? 1f : -1f;
            var position = new FlightVector2((minX + maxX) * 0.5f, chain.Hull.Value.Position.Z + (sideSign * spawnDistance));

            int id = SpawnSideThreat(
                ThreatKind.Pirate,
                side,
                position,
                new FlightVector2(_trainVelocityX, 0f),
                warningSeconds: warningSeconds,
                lifetimeSeconds: MaxThreatLifetimeSeconds,
                hitPoints: _raiderSettings.TurretHitsToKill,
                damage: _raiderSettings.ShotDamage,
                sizeScale: type == RaiderType.Heavy ? _raiderSettings.HeavySizeScale : _raiderSettings.HunterSizeScale,
                canFragment: false);

            int lane = NearLaneIsTaken(side, id) ? 1 : 0;
            for (int i = 0; id != 0 && i < _threats.Length; i++)
            {
                if (_threats[i].ThreatId != id)
                {
                    continue;
                }

                ref SideThreatState raider = ref _threats[i];
                raider.Raider = type;
                raider.Stage = RaiderStage.Approach;
                raider.StageTimer = _raiderSettings.DurationSeconds;

                // İkinci sıradaki gemi trenin öbür ucuna doğru süzülür; aynı yandakiyle üst üste binmez
                raider.Lane = lane;
                raider.PatrolTime = lane * _raiderSettings.Flight.PatrolSeconds * 0.5f;
                break;
            }

            return id;
        }

        /// <summary>Bu yanda yakın sırada uçan başka bir korsan var mı. O(C), 0 GC.</summary>
        private bool NearLaneIsTaken(ThreatSide side, int newId)
        {
            for (int i = 0; i < _threats.Length; i++)
            {
                ref readonly SideThreatState t = ref _threats[i];
                if (t.IsActive && t.Raider != RaiderType.None && t.ThreatId != newId && t.Side == side && t.Lane == 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Taretler bu tehdide ateş edebilir mi. Korsan trene yanaşırken ve her vuruştan hemen sonra hedef alınamaz; mermi de
        /// harcanmaz. Diğer tehditler her zaman vurulabilir. O(1), 0 GC.
        /// </summary>
        private static bool CanTurretsHit(in SideThreatState threat)
            => threat.Raider == RaiderType.None || (threat.Stage != RaiderStage.Approach && threat.HitPause <= 0f);

        /// <summary>Merminin götüreceği canı verir: korsanda her mermi bir vuruştur, diğerlerinde taret hasarı. O(1), 0 GC.</summary>
        private float TakeTurretHit(ref SideThreatState target)
        {
            if (target.Raider == RaiderType.None)
            {
                return _turretDamage;
            }

            target.HitPause = _raiderSettings.HitPauseSeconds;
            return 1f;
        }

        /// <summary>Sahadaki korsanları geri çeker; henüz görünmeyenleri siler (istasyona yaklaşırken). O(C), 0 GC.</summary>
        public void WithdrawRaiders()
        {
            _raid.Clear();

            for (int i = 0; i < _threats.Length; i++)
            {
                ref SideThreatState threat = ref _threats[i];
                if (!threat.IsActive || threat.Raider == RaiderType.None)
                {
                    continue;
                }

                if (threat.Phase == ThreatPhase.Warning)
                {
                    DeactivateThreat(i);
                }
                else
                {
                    BeginWithdraw(ref threat);
                }
            }
        }

        private void StepRaidQueue(ShipChain chain, float deltaTime)
        {
            if (_raid.Step(deltaTime, out RaidOrder order))
            {
                SpawnRaider(chain, order.Type, order.Side, order.WarningSeconds);
            }
        }

        /// <summary>Sahada ve kuyrukta korsan kalmadıysa vagonların isabet sayılarını sıfırlar. O(C + n + S), 0 GC.</summary>
        private void ResetHitsWhenRaidEnds(ShipChain chain)
        {
            if (_raid.PendingCount == 0 && CountRaiders() == 0)
            {
                chain.ResetRaiderHits();
            }
        }

        private void BeginWithdraw(ref SideThreatState raider)
        {
            if (raider.Stage != RaiderStage.Withdraw)
            {
                raider.Stage = RaiderStage.Withdraw;
                raider.StageTimer = _raiderSettings.Flight.WithdrawSeconds;
            }
        }

        private static void MeasureTrain(ShipChain chain, out float minX, out float maxX)
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                minX = MathF.Min(minX, n.Value.Position.X);
                maxX = MathF.Max(maxX, n.Value.Position.X);
            }
        }

        private void TrackTrainVelocity(FlightVector2 hullPosition, float deltaTime)
        {
            _trainVelocityX = _hasLastHullX ? (hullPosition.X - _lastHullX) / deltaTime : 0f;
            _lastHullX = hullPosition.X;
            _hasLastHullX = true;
        }

        private void StepRaider(ShipChain chain, int slotIndex, float deltaTime)
        {
            ref SideThreatState raider = ref _threats[slotIndex];
            FlightVector2 hull = chain.Hull.Value.Position;
            float sideSign = raider.Side == ThreatSide.Top ? 1f : -1f;

            if (raider.Phase == ThreatPhase.Warning)
            {
                // Uyarı süresince ekran dışında trenle birlikte ilerler
                raider.Position = new FlightVector2(raider.Position.X + (_trainVelocityX * deltaTime), raider.Position.Z);
                raider.Velocity = new FlightVector2(_trainVelocityX, 0f);
                raider.WarningRemaining -= deltaTime;
                if (raider.WarningRemaining <= 0f)
                {
                    raider.WarningRemaining = 0f;
                    raider.Phase = ThreatPhase.Attacking;
                    ThreatLaunched?.Invoke(raider);
                }

                return;
            }

            MeasureTrain(chain, out float minX, out float maxX);
            raider.StageTimer -= deltaTime;
            raider.HitPause = MathF.Max(0f, raider.HitPause - deltaTime);

            ref readonly RaiderFlight flight = ref _raiderSettings.Flight;
            if (raider.Stage != RaiderStage.Withdraw && (raider.StageTimer <= 0f || raider.Position.X < minX - flight.LostDistance))
            {
                BeginWithdraw(ref raider);
            }

            float approach = _raiderSettings.ApproachSpeed;
            float maxSpeed = raider.Raider == RaiderType.Heavy ? _raiderSettings.HeavyMaxSpeed : _raiderSettings.HunterMaxSpeed;
            float desiredX;
            float desiredZ;

            if (raider.Stage == RaiderStage.Withdraw)
            {
                desiredX = _trainVelocityX * flight.WithdrawForwardScale;
                desiredZ = sideSign * approach * flight.WithdrawSideScale;
                float edge = raider.Side == ThreatSide.Top ? _topSpawnDistance : _bottomSpawnDistance;
                if (raider.StageTimer <= 0f || MathF.Abs(raider.Position.Z - hull.Z) >= edge)
                {
                    DeactivateThreat(slotIndex);
                    return;
                }
            }
            else
            {
                // Trenin boyunca yavaşça ileri geri süzülür; böylece taretlerin menziline de girer
                raider.PatrolTime += deltaTime;
                float along = 0.5f + (0.5f * MathF.Sin(raider.PatrolTime * (2f * MathF.PI / flight.PatrolSeconds)));
                float targetX = minX + ((maxX - minX) * along);
                desiredX = _trainVelocityX + Clamp((targetX - raider.Position.X) * flight.AlongGain, approach);

                float gapZ = hull.Z + (sideSign * (_raiderSettings.SideDistance + (raider.Lane * _raiderSettings.LaneGap))) - raider.Position.Z;
                desiredZ = Clamp(gapZ * flight.SideGain, approach);
                if (raider.Stage == RaiderStage.Approach && MathF.Abs(gapZ) < flight.ArriveDistance)
                {
                    raider.Stage = RaiderStage.Escort;
                    raider.FireCooldown = flight.FirstShotDelay;
                }
            }

            float maxDelta = flight.Acceleration * deltaTime;
            float velocityX = raider.Velocity.X + Clamp(desiredX - raider.Velocity.X, maxDelta);
            float velocityZ = raider.Velocity.Z + Clamp(desiredZ - raider.Velocity.Z, maxDelta);
            raider.Velocity = new FlightVector2(Clamp(velocityX, maxSpeed), velocityZ);
            raider.Position = new FlightVector2(
                raider.Position.X + (raider.Velocity.X * deltaTime),
                raider.Position.Z + (raider.Velocity.Z * deltaTime));

            if (raider.Stage == RaiderStage.Escort)
            {
                raider.FireCooldown -= deltaTime;
                if (raider.FireCooldown <= 0f)
                {
                    raider.FireCooldown = TryFireRaider(chain, in raider)
                        ? raider.FireCooldown + _raiderSettings.FireInterval
                        : 0f;
                }
            }
        }

        /// <summary>
        /// Menzildeki en yakın vagona ateş eder; kokpit yalnızca başka hedef yoksa vurulur. Hasardan sonra isabet sayılır
        /// ve sınırdaki vagon arkasındakilerle kopar. O(M + S), 0 GC.
        /// </summary>
        private bool TryFireRaider(ShipChain chain, in SideThreatState raider)
        {
            DLNode<ShipModuleState> target = null;
            float best = _raiderSettings.FireRange * _raiderSettings.FireRange;
            for (DLNode<ShipModuleState> n = chain.Hull.Next ?? chain.Hull; n != null; n = n.Next)
            {
                float dx = n.Value.Position.X - raider.Position.X;
                float dz = n.Value.Position.Z - raider.Position.Z;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq <= best)
                {
                    best = distSq;
                    target = n;
                }
            }

            if (target == null)
            {
                return false;
            }

            int moduleId = target.Value.ModuleId;
            FlightVector2 targetPosition = target.Value.Position;
            FlightVector2 forward = target.Value.Forward;
            float driftSpeed = _raiderSettings.Flight.CutDrift;
            var drift = new FlightVector2(-forward.X * driftSpeed, -forward.Z * driftSpeed);
            ModuleDamageResult result = chain.ApplyDamage(target, _raiderSettings.ShotDamage, drift);
            bool cut = !result.Destroyed && chain.RegisterRaiderHit(target, _raiderSettings.HitsToDetach, drift);
            RaiderFired?.Invoke(new RaiderShotEvent(raider.ThreatId, moduleId, raider.Position, targetPosition, result.Detached || cut));
            return true;
        }

        private static float Clamp(float value, float limit) => MathF.Max(-limit, MathF.Min(limit, value));
    }
}
