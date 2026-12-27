using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>Enkazın şu an neden çekilemediği. Katman: <c>Game.Simulation</c>.</summary>
    public enum SalvageBlock
    {
        None = 0,
        NoWreck = 1,
        NotAligned = 2,
        ShipMoving = 3,
        TrainFull = 4,
        InProgress = 5,
    }

    /// <summary>Çekmenin bu adımdaki sonucu. Katman: <c>Game.Simulation</c>.</summary>
    public enum SalvageStep
    {
        None = 0,
        Attached = 1,

        /// <summary>Tren hareket etti; enkaz şeridine döner, yeniden denenebilir.</summary>
        Cancelled = 2,
    }

    /// <summary>
    /// Yan şeritteki enkazı (<c>Salvage</c>) bırakma, çekip bağlama ve geride kalınca kaldırma kısmı. Sahada aynı anda en
    /// fazla bir enkaz durur. Kalan çekme süresi vagonun kendi durumundadır; bu yüzden Zaman Pusulası onu da geri alır.
    /// </summary>
    public sealed partial class ShipChain
    {
        // Bu dört sayı yalnızca varsayılandır; oyunda asset'ten gelen SalvageTuning geçerlidir
        public const float SalvageSeconds = 3f;

        /// <summary>Enkaz şeridinin tren eksenine uzaklığı (m). Enkaz üstte de altta da durabilir.</summary>
        public const float SalvageLaneOffset = 5f;

        /// <summary>Trenin iki ucundan bu kadar taşan enkaz da hizada sayılır (m).</summary>
        public const float SalvageAlignMargin = 3f;

        /// <summary>Enkaz trenin sonundan bu kadar geride kalınca kaldırılır (m).</summary>
        public const float WreckLeaveDistance = 60f;

        private const float StationarySpeed = 0.05f;

        private SalvageTuning _salvage = SalvageTuning.Default;

        /// <summary>Enkaz çekmenin geçerli süreleri ve mesafeleri. O(1).</summary>
        public SalvageTuning Salvage => _salvage;

        /// <summary>Bir tamirin süresi (sn). O(1).</summary>
        public float RepairSeconds { get; private set; } = RepairDurationSeconds;

        private float _malfunctionRatio = ShipModuleState.DefaultMalfunctionRatio;

        /// <summary>Trende izin verilen en fazla vagon (kokpit dahil). O(1).</summary>
        public int WagonLimit { get; private set; } = MaxChainLength;

        /// <summary>Taşınabilecek en fazla tamir kiti. O(1).</summary>
        public int KitLimit { get; private set; } = MaxRepairKits;

        /// <summary>Arızalı vagonda biyo yükün bozulma hızı çarpanı. O(1).</summary>
        public float FaultyDecayRate { get; private set; } = WagonTuning.Default.FaultyDecayRate;

        /// <summary>
        /// Vagon ve kit sınırını, arıza sınırını ve arızalı bozulma hızını asset'ten alır; bağlı ve kopuk bütün vagonlara
        /// uygular. Oyun açılırken bir kez çağrılır. O(n + S), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Vagon sınırı 2-12, arıza yüzdesi 1-99 dışındaysa veya kit ya da hız negatifse.</exception>
        public void ConfigureWagons(in WagonTuning wagons)
        {
            if (wagons.MaxWagons < 2 || wagons.MaxWagons > MaxChainLength || wagons.MaxRepairKits < 0
                || wagons.MalfunctionPercent < 1 || wagons.MalfunctionPercent > 99 || !(wagons.FaultyDecayRate >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(wagons), "Vagon ayarları geçersiz.");
            }

            WagonLimit = wagons.MaxWagons;
            KitLimit = wagons.MaxRepairKits;
            FaultyDecayRate = wagons.FaultyDecayRate;
            _malfunctionRatio = wagons.MalfunctionPercent / 100f;
            ApplyMalfunctionRatio(_attached);
            for (int s = 0; s < _detachedSlots.Length; s++)
            {
                ApplyMalfunctionRatio(_detachedSlots[s].List);
            }
        }

        private void ApplyMalfunctionRatio(DoublyLinkedList<ShipModuleState> list)
        {
            for (DLNode<ShipModuleState> n = list.Head; n != null; n = n.Next)
            {
                n.Value.MalfunctionRatio = _malfunctionRatio;
            }
        }

        /// <summary>Tamir ve enkaz çekme değerlerini asset'ten alır; oyun açılırken bir kez çağrılır. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Süre, can veya hız pozitif değilse ya da mesafe negatifse.</exception>
        public void ConfigureService(float repairSeconds, in SalvageTuning salvage)
        {
            if (!(repairSeconds > 0f && salvage.PullSeconds > 0f && salvage.DockSeconds > 0f && salvage.DockSeconds <= salvage.PullSeconds
                && salvage.AlignMargin >= 0f && salvage.LeaveDistance > 0f && salvage.LaneReturnSpeed > 0f)
                || salvage.HealthPercent < 1 || salvage.HealthPercent > 100 || salvage.RepairKits < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(salvage), "Tamir veya enkaz ayarları geçersiz.");
            }

            RepairSeconds = repairSeconds;
            _salvage = salvage;
        }

        /// <summary>Henüz bağlanmamış enkaz; yoksa <c>null</c>. O(S), 0 GC.</summary>
        public DLNode<ShipModuleState> FreeWreck
        {
            get
            {
                int slot = FindWreckSlot();
                return slot >= 0 ? _detachedSlots[slot].List.Head : null;
            }
        }

        /// <summary>Boştaki enkazın kokpite göre yeri; enkaz yoksa <c>false</c>. O(S), 0 GC.</summary>
        /// <param name="ahead">Kokpitin ne kadar ilerisinde (m); gerideyse eksi.</param>
        /// <param name="isTop">Üst şeritte mi.</param>
        public bool TryGetWreckPlace(out float ahead, out bool isTop)
        {
            DLNode<ShipModuleState> wreck = FreeWreck;
            ahead = wreck != null ? AheadOf(_attached.Head, wreck) : 0f;
            isTop = wreck != null && wreck.Value.IsInTopLane;
            return wreck != null;
        }

        /// <summary>Kokpitin <paramref name="ahead"/> metre önüne, yan şeride enkaz bırakır. O(S).</summary>
        /// <param name="spec">Enkazın vagon türü.</param>
        /// <param name="hullPosition">Kokpitin yeri.</param>
        /// <param name="hullHeadingRadians">Kokpitin yönü.</param>
        /// <param name="ahead">Kokpitin ne kadar önüne (m).</param>
        /// <param name="outcome">İstasyona kadar gizli kalan içerik.</param>
        /// <param name="hint">Ekranda görünen ipucu.</param>
        /// <param name="isTop">Üst şeride mi konacak.</param>
        /// <returns>Sahada zaten enkaz varsa veya boş yuva yoksa <c>null</c>.</returns>
        public DLNode<ShipModuleState> SpawnWreckInLane(
            in ModuleSpec spec, FlightVector2 hullPosition, float hullHeadingRadians, float ahead,
            DerelictRevealOutcome outcome, DerelictHintKind hint, bool isTop = false)
        {
            if (FindWreckSlot() >= 0)
            {
                return null;
            }

            var position = new FlightVector2(
                hullPosition.X + (MathF.Sin(hullHeadingRadians) * ahead),
                hullPosition.Z + (MathF.Cos(hullHeadingRadians) * ahead) + LaneOf(isTop));
            DLNode<ShipModuleState> node = SpawnDerelictWagon(in spec, position, hullHeadingRadians, outcome, hint);
            if (node != null)
            {
                node.Value.IsInTopLane = isTop;

                // Yanından geçerken kendiliğinden kenetlenmesin; yalnızca StepSalvage bağlar
                _detachedSlots[FindWreckSlot()].CooldownRemaining = float.PositiveInfinity;
            }

            return node;
        }

        /// <summary>Çekmeye engel olan ilk neden. Hiçbir şeyi değiştirmez. O(S), 0 GC.</summary>
        public SalvageBlock CheckSalvage(float shipSpeed)
        {
            DLNode<ShipModuleState> wreck = FreeWreck;
            if (wreck == null)
            {
                return SalvageBlock.NoWreck;
            }

            if (wreck.Value.SalvageRemaining > 0f)
            {
                return SalvageBlock.InProgress;
            }

            if (AheadOf(_attached.Head, wreck) > _salvage.AlignMargin || AheadOf(_attached.Tail, wreck) < -_salvage.AlignMargin)
            {
                return SalvageBlock.NotAligned;
            }

            if (MathF.Abs(shipSpeed) > StationarySpeed)
            {
                return SalvageBlock.ShipMoving;
            }

            return HasRoomForModule ? SalvageBlock.None : SalvageBlock.TrainFull;
        }

        /// <summary>Engel yoksa <see cref="SalvageTuning.PullSeconds"/> süren çekmeyi başlatır. O(S), 0 GC.</summary>
        public SalvageBlock TryStartSalvage(float shipSpeed)
        {
            SalvageBlock block = CheckSalvage(shipSpeed);
            if (block == SalvageBlock.None)
            {
                FreeWreck.Value.SalvageRemaining = _salvage.PullSeconds;
            }

            return block;
        }

        /// <summary>
        /// Çekilen enkazı önce kendi şeridinde trenin arkasına, son saniyede eksene getirir ve kuyruğa bağlar. Çekilmeyen
        /// enkaz şeridinde bekler, çok geride kalınca kaldırılır. O(S), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public SalvageStep StepSalvage(float deltaTime, float shipSpeed)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            int slot = FindWreckSlot();
            if (slot < 0 || deltaTime == 0f)
            {
                return SalvageStep.None;
            }

            DLNode<ShipModuleState> wreck = _detachedSlots[slot].List.Head;
            ref ShipModuleState state = ref wreck.Value;
            if (state.SalvageRemaining <= 0f)
            {
                if (AheadOf(_attached.Tail, wreck) < -_salvage.LeaveDistance)
                {
                    RemoveFreeWreck();
                    return SalvageStep.None;
                }

                float lane = _attached.Head.Value.Position.Z + LaneOf(state.IsInTopLane);
                float step = _salvage.LaneReturnSpeed * deltaTime;
                float gap = Math.Clamp(lane - state.Position.Z, -step, step);
                state.Position = new FlightVector2(state.Position.X, state.Position.Z + gap);
                return SalvageStep.None;
            }

            if (MathF.Abs(shipSpeed) > StationarySpeed || !HasRoomForModule)
            {
                state.SalvageRemaining = 0f;
                return SalvageStep.Cancelled;
            }

            ref ShipModuleState tail = ref _attached.Tail.Value;
            FlightVector2 forward = tail.Forward;
            var target = new FlightVector2(
                tail.Position.X - (forward.X * state.Spacing), tail.Position.Z - (forward.Z * state.Spacing));

            // Kalan süreye bölmek, adım boyu ne olursa olsun hedefe tam zamanında ulaştırır
            float alongShare = Share(deltaTime, state.SalvageRemaining - _salvage.DockSeconds);
            float acrossShare = state.SalvageRemaining - deltaTime < _salvage.DockSeconds ? Share(deltaTime, state.SalvageRemaining) : 0f;
            state.Position = new FlightVector2(
                state.Position.X + ((target.X - state.Position.X) * alongShare),
                state.Position.Z + ((target.Z - state.Position.Z) * acrossShare));
            state.SalvageRemaining -= deltaTime;
            if (state.SalvageRemaining > 0f)
            {
                return SalvageStep.None;
            }

            state.SalvageRemaining = 0f;
            state.Position = target;
            state.HeadingRadians = tail.HeadingRadians;
            state.Velocity = FlightVector2.Zero;
            _attached.Concat(_detachedSlots[slot].List);
            _detachedSlots[slot].CooldownRemaining = 0f;
            _detachedSlots[slot].IsDerelict = false;
            SegmentRecoupled?.Invoke();
            return SalvageStep.Attached;
        }

        /// <summary>Bağlanmamış enkazı sahadan kaldırır (geride kaldı veya sefer bitti); yoksa etkisizdir. O(S), 0 GC.</summary>
        public void RemoveFreeWreck()
        {
            int slot = FindWreckSlot();
            if (slot < 0)
            {
                return;
            }

            DLNode<ShipModuleState> wreck = _detachedSlots[slot].List.Head;
            _detachedSlots[slot].List.Remove(wreck);
            _detachedSlots[slot].CooldownRemaining = 0f;
            _detachedSlots[slot].IsDerelict = false;
            ModuleRemoved?.Invoke(wreck);
            RecycleNode(wreck);
        }

        private float LaneOf(bool isTop) => isTop ? _salvage.LaneOffset : -_salvage.LaneOffset;

        private int FindWreckSlot()
        {
            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (IsDetachedSegmentDerelict(i))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Enkazın verilen vagona göre koridor boyunca ileri (+) veya geri (-) uzaklığı.</summary>
        private float AheadOf(DLNode<ShipModuleState> wagon, DLNode<ShipModuleState> wreck)
        {
            FlightVector2 forward = _attached.Head.Value.Forward;
            return ((wreck.Value.Position.X - wagon.Value.Position.X) * forward.X)
                + ((wreck.Value.Position.Z - wagon.Value.Position.Z) * forward.Z);
        }

        private static float Share(float deltaTime, float remaining) => remaining <= deltaTime ? 1f : deltaTime / remaining;
    }
}
