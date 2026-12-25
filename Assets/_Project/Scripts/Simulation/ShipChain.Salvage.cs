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
        public const float SalvageSeconds = 3f;

        /// <summary>Enkaz şeridinin tren eksenine uzaklığı (m). Alt taraftadır; yakıt tankeri üst taraftan gelir.</summary>
        public const float SalvageLaneOffset = 5f;

        /// <summary>Trenin iki ucundan bu kadar taşan enkaz da hizada sayılır (m).</summary>
        public const float SalvageAlignMargin = 3f;

        /// <summary>Enkaz trenin sonundan bu kadar geride kalınca kaldırılır (m).</summary>
        public const float WreckLeaveDistance = 60f;

        private const float StationarySpeed = 0.05f;
        private const float DockSeconds = 1f;
        private const float LaneReturnSpeed = 4f;

        /// <summary>Henüz bağlanmamış enkaz; yoksa <c>null</c>. O(S), 0 GC.</summary>
        public DLNode<ShipModuleState> FreeWreck
        {
            get
            {
                int slot = FindWreckSlot();
                return slot >= 0 ? _detachedSlots[slot].List.Head : null;
            }
        }

        /// <summary>Kokpitin <paramref name="ahead"/> metre önüne, yan şeride enkaz bırakır. O(S).</summary>
        /// <returns>Sahada zaten enkaz varsa veya boş yuva yoksa <c>null</c>.</returns>
        public DLNode<ShipModuleState> SpawnWreckInLane(
            in ModuleSpec spec, FlightVector2 hullPosition, float hullHeadingRadians, float ahead,
            DerelictRevealOutcome outcome, DerelictHintKind hint)
        {
            if (FindWreckSlot() >= 0)
            {
                return null;
            }

            var position = new FlightVector2(
                hullPosition.X + (MathF.Sin(hullHeadingRadians) * ahead),
                hullPosition.Z + (MathF.Cos(hullHeadingRadians) * ahead) - SalvageLaneOffset);
            DLNode<ShipModuleState> node = SpawnDerelictWagon(in spec, position, hullHeadingRadians, outcome, hint);
            if (node != null)
            {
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

            if (AheadOf(_attached.Head, wreck) > SalvageAlignMargin || AheadOf(_attached.Tail, wreck) < -SalvageAlignMargin)
            {
                return SalvageBlock.NotAligned;
            }

            if (MathF.Abs(shipSpeed) > StationarySpeed)
            {
                return SalvageBlock.ShipMoving;
            }

            return HasRoomForModule ? SalvageBlock.None : SalvageBlock.TrainFull;
        }

        /// <summary>Engel yoksa <see cref="SalvageSeconds"/> süren çekmeyi başlatır. O(S), 0 GC.</summary>
        public SalvageBlock TryStartSalvage(float shipSpeed)
        {
            SalvageBlock block = CheckSalvage(shipSpeed);
            if (block == SalvageBlock.None)
            {
                FreeWreck.Value.SalvageRemaining = SalvageSeconds;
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
                if (AheadOf(_attached.Tail, wreck) < -WreckLeaveDistance)
                {
                    RemoveFreeWreck();
                    return SalvageStep.None;
                }

                float lane = _attached.Head.Value.Position.Z - SalvageLaneOffset;
                float step = LaneReturnSpeed * deltaTime;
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
            float alongShare = Share(deltaTime, state.SalvageRemaining - DockSeconds);
            float acrossShare = state.SalvageRemaining - deltaTime < DockSeconds ? Share(deltaTime, state.SalvageRemaining) : 0f;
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
