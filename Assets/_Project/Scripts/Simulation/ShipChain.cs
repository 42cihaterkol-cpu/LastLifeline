using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Modüler mekik gövde zincirini yöneten saf C# simülasyon sınıfı. Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Arka planda <see cref="DoublyLinkedList{T}"/> kullanır: baş düğüm (<see cref="Hull"/>) daima ana gövdedir;
    /// araya bölme ekleme (<see cref="InsertModuleAfter"/>), darbede bölme kopması (<see cref="TryBreakAfter"/>) ve
    /// yeniden kenetlenme (<see cref="TryRecouple"/>) O(1) bağlantı düzenlemesi ile çalışır.
    /// </para>
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>AddModuleLast</c> / <c>RemoveModule</c> / <c>TryBreakAfter</c> / <c>ApplyDamage</c> / <c>TryRecouple</c>: O(1) (0 GC; yeni modül düğümü ekleme hariç).</item>
    /// <item><c>InsertModuleAfter</c>: O(1) bağlantı düzenleme + arkasındaki modülleri hizalama için O(n).</item>
    /// <item><c>UpdateFollow</c> / <c>ReverseModules</c> / <c>CalculateTotalMass</c> / <c>CalculateTotalCargoCapacity</c>: O(n), 0 GC.</item>
    /// <item><c>StepDetached</c> / <c>AbandonDetached</c>: O(k) (k = kopan parça modül sayısı), 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class ShipChain
    {
        private readonly DoublyLinkedList<ShipModuleState> _attached = new DoublyLinkedList<ShipModuleState>();
        private readonly DoublyLinkedList<ShipModuleState> _detached = new DoublyLinkedList<ShipModuleState>();
        private readonly DoublyLinkedList<ShipModuleState> _reverseScratch = new DoublyLinkedList<ShipModuleState>();

        private readonly float _recoupleDistance;
        private readonly float _recoupleCooldown;
        private float _recoupleCooldownRemaining;
        private int _nextModuleId = 1;

        /// <summary>Yeni bir modül zincire eklendiğinde tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleAttached;

        /// <summary>Bir modül zincirden kalıcı olarak çıkarıldığında tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleRemoved;

        /// <summary>Darbe veya manuel ayırma sonucu arka parça koptuğunda kopan parçanın baş düğümüyle tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> SegmentDetached;

        /// <summary>Kopan parça yeniden ana zincire kenetlendiğinde tetiklenir.</summary>
        public event Action SegmentRecoupled;

        /// <summary>Gövde arkasındaki modüllerin sırası ters çevrildiğinde tetiklenir.</summary>
        public event Action ModulesReversed;

        /// <summary>Ana gövde (<see cref="Hull"/>) ile modül zincirini başlatır. O(1).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="recoupleDistance"/> pozitif değilse veya <paramref name="recoupleCooldown"/> negatifse.</exception>
        public ShipChain(
            ModuleSpec hullSpec,
            float recoupleDistance = 3.5f,
            float recoupleCooldown = 0.75f,
            FlightVector2 initialPosition = default,
            float initialHeadingRadians = 0f)
        {
            if (recoupleDistance <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(recoupleDistance), recoupleDistance, "Kenetlenme mesafesi pozitif olmalıdır.");
            }

            if (recoupleCooldown < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(recoupleCooldown), recoupleCooldown, "Kenetlenme bekleme süresi negatif olamaz.");
            }

            _recoupleDistance = recoupleDistance;
            _recoupleCooldown = recoupleCooldown;

            var hullState = new ShipModuleState
            {
                ModuleId = 0,
                DefinitionId = hullSpec.DefinitionId,
                Kind = ModuleKind.Hull,
                Mass = hullSpec.Mass,
                CargoCapacity = hullSpec.CargoCapacity,
                CurrentLoad = 0,
                Integrity = hullSpec.MaxIntegrity,
                MaxIntegrity = hullSpec.MaxIntegrity,
                ShieldCapacity = hullSpec.ShieldCapacity,
                Spacing = hullSpec.Spacing,
                CorridorDistance = 0f,
                Position = initialPosition,
                Velocity = FlightVector2.Zero,
                HeadingRadians = initialHeadingRadians,
            };

            _attached.AddLast(hullState);
        }

        /// <summary>Ana gövdeye bağlı modül zinciri. O(1).</summary>
        public DoublyLinkedList<ShipModuleState> Attached => _attached;

        /// <summary>Kopmuş ve uzayda sürüklenen arka parça zinciri. O(1).</summary>
        public DoublyLinkedList<ShipModuleState> Detached => _detached;

        /// <summary>Daima zincirin başındaki ana gövde düğümü. O(1).</summary>
        public DLNode<ShipModuleState> Hull => _attached.Head;

        /// <summary>Bağlı modül sayısı (gövde dahil). O(1) (bölme sonrası ilk erişimde O(n)).</summary>
        public int AttachedCount => _attached.Count;

        /// <summary>Kopmuş parçadaki modül sayısı. O(1) (bölme sonrası ilk erişimde O(k)).</summary>
        public int DetachedCount => _detached.Count;

        /// <summary>Aktif kopmuş bir arka parça varsa <c>true</c>. O(1).</summary>
        public bool HasDetachedSegment => !_detached.IsEmpty;

        /// <summary>Yeniden kenetlenme için gereken azami mesafe. O(1).</summary>
        public float RecoupleDistance => _recoupleDistance;

        /// <summary>Yeniden kenetlenme için kalan bekleme süresi (sn). O(1).</summary>
        public float RecoupleCooldownRemaining => _recoupleCooldownRemaining;

        /// <summary>
        /// Kopmuş parça varsa, bekleme süresi dolmuşsa ve bağlı son modül ile kopmuş parçanın başı
        /// kenetlenme menzilindeyse <c>true</c>. O(1).
        /// </summary>
        public bool CanRecouple
        {
            get
            {
                if (_detached.IsEmpty || _recoupleCooldownRemaining > 0f)
                {
                    return false;
                }

                FlightVector2 tailPos = _attached.Tail.Value.Position;
                FlightVector2 detachedHeadPos = _detached.Head.Value.Position;
                float dx = tailPos.X - detachedHeadPos.X;
                float dz = tailPos.Z - detachedHeadPos.Z;
                return (dx * dx) + (dz * dz) <= (_recoupleDistance * _recoupleDistance);
            }
        }

        /// <summary>Zincirin sonuna yeni bir modül ekler. O(1).</summary>
        public DLNode<ShipModuleState> AddModuleLast(in ModuleSpec spec)
        {
            DLNode<ShipModuleState> tail = _attached.Tail;
            ShipModuleState state = CreateTrailingState(_nextModuleId, in spec, in tail.Value);
            DLNode<ShipModuleState> node = _attached.AddLast(state);
            _nextModuleId++;

            ModuleAttached?.Invoke(node);
            return node;
        }

        /// <summary>
        /// Belirtilen bağlı modülün hemen arkasına yeni bir modül ekler (araya kalkan/kargo ekleme).
        /// Bağlantı düzenlemesi O(1); arkadaki modülleri hizalamak O(n).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="afterNode"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="afterNode"/> bağlı zincire ait değilse.</exception>
        public DLNode<ShipModuleState> InsertModuleAfter(DLNode<ShipModuleState> afterNode, in ModuleSpec spec)
        {
            if (afterNode == null)
            {
                throw new ArgumentNullException(nameof(afterNode));
            }

            ShipModuleState state = CreateTrailingState(_nextModuleId, in spec, in afterNode.Value);
            var newNode = new DLNode<ShipModuleState>(state);
            _attached.InsertAfter(afterNode, newNode);
            _nextModuleId++;

            SnapFollowingPositions(newNode);
            ModuleAttached?.Invoke(newNode);
            return newNode;
        }

        /// <summary>Belirtilen modülü zincirden çıkarır. Ana gövde (<see cref="Hull"/>) çıkarılamaz. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> ana gövde ise veya bu zincire ait değilse.</exception>
        public void RemoveModule(DLNode<ShipModuleState> node)
        {
            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            if (ReferenceEquals(node, _attached.Head))
            {
                throw new InvalidOperationException("Ana gövde (Hull) zincirden çıkarılamaz.");
            }

            _attached.Remove(node);
            ModuleRemoved?.Invoke(node);
        }

        /// <summary>
        /// <paramref name="afterNode"/> sonrasındaki tüm modülleri O(1) bağlantı kesimiyle koparır (0 GC).
        /// Düğüm kuyruksa veya halihazırda kopuk parça varsa <c>false</c> döner.
        /// </summary>
        public bool TryBreakAfter(DLNode<ShipModuleState> afterNode, FlightVector2 detachedDriftVelocity = default)
        {
            if (afterNode == null || ReferenceEquals(afterNode, _attached.Tail) || !_detached.IsEmpty)
            {
                return false;
            }

            _attached.SplitAfter(afterNode, _detached);
            _detached.Head.Value.Velocity = detachedDriftVelocity;
            _recoupleCooldownRemaining = _recoupleCooldown;

            SegmentDetached?.Invoke(_detached.Head);
            return true;
        }

        /// <summary>
        /// Hedef modüle hasar uygular; gövde dışındaki bir modülün bütünlüğü 0'a inerse ve aktif kopuk parça yoksa
        /// modülün önündeki bağlantıdan (<c>Prev</c>) zinciri koparır. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="targetNode"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="damage"/> negatifse.</exception>
        public ModuleDamageResult ApplyDamage(
            DLNode<ShipModuleState> targetNode,
            float damage,
            FlightVector2 detachedDriftVelocity = default)
        {
            if (targetNode == null)
            {
                throw new ArgumentNullException(nameof(targetNode));
            }

            if (damage < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(damage), damage, "Hasar negatif olamaz.");
            }

            float remaining = MathF.Max(0f, targetNode.Value.Integrity - damage);
            targetNode.Value.Integrity = remaining;

            bool detached = false;
            if (!ReferenceEquals(targetNode, _attached.Head)
                && remaining <= 0f
                && _detached.IsEmpty
                && targetNode.Prev != null)
            {
                detached = TryBreakAfter(targetNode.Prev, detachedDriftVelocity);
            }

            return new ModuleDamageResult(detached, remaining);
        }

        /// <summary>
        /// Bekleme süresi dolmuş ve menzile girilmişse kopan parçayı O(1) <c>Concat</c> ile zincirin arkasına yeniden kenetler (0 GC).
        /// </summary>
        public bool TryRecouple()
        {
            if (!CanRecouple)
            {
                return false;
            }

            _detached.Head.Value.Velocity = FlightVector2.Zero;
            _attached.Concat(_detached);
            _recoupleCooldownRemaining = 0f;

            SegmentRecoupled?.Invoke();
            return true;
        }

        /// <summary>Kopmuş parçayı terk edip temizler. O(k), 0 GC.</summary>
        public void AbandonDetached()
        {
            _detached.Clear();
            _recoupleCooldownRemaining = 0f;
        }

        /// <summary>
        /// Ana gövde (<see cref="Hull"/>) başta kalacak şekilde arkasındaki bağlı modüllerin sırasını ters çevirir. O(n), 0 GC.
        /// </summary>
        public void ReverseModules()
        {
            if (_attached.Head.Next == null)
            {
                return;
            }

            _attached.SplitAfter(_attached.Head, _reverseScratch);
            _reverseScratch.Reverse();
            _attached.Concat(_reverseScratch);

            SnapFollowingPositions(_attached.Head);
            ModulesReversed?.Invoke();
        }

        /// <summary>
        /// Ana gövdenin konum, yönelim ve koridor mesafesini günceller; bağlı tüm modülleri <c>Prev</c> bağlantısı üzerinden
        /// takip ettirir (<c>LateUpdate</c> takip döngüsü). O(n), 0 GC.
        /// </summary>
        public void UpdateFollow(FlightVector2 hullPosition, float hullHeadingRadians, float hullCorridorDistance)
        {
            DLNode<ShipModuleState> head = _attached.Head;
            head.Value.Position = hullPosition;
            head.Value.HeadingRadians = hullHeadingRadians;
            head.Value.CorridorDistance = hullCorridorDistance;

            FollowChainFromHead(head);
        }

        /// <summary>
        /// Kenetlenme bekleme süresini azaltır ve varsa kopmuş parçanın sürüklenme fiziğini ilerletir. O(k), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> veya <paramref name="linearDrag"/> negatifse.</exception>
        public void StepDetached(float deltaTime, float linearDrag = 1.5f)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (linearDrag < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(linearDrag), linearDrag, "Sönümleme negatif olamaz.");
            }

            if (deltaTime == 0f)
            {
                return;
            }

            _recoupleCooldownRemaining = MathF.Max(0f, _recoupleCooldownRemaining - deltaTime);

            if (_detached.IsEmpty)
            {
                return;
            }

            DLNode<ShipModuleState> detachedHead = _detached.Head;
            if (linearDrag > 0f)
            {
                float damping = 1f / (1f + (linearDrag * deltaTime));
                detachedHead.Value.Velocity *= damping;
            }

            detachedHead.Value.Position += detachedHead.Value.Velocity * deltaTime;
            FollowChainFromHead(detachedHead);
        }

        /// <summary>Bağlı zincirdeki toplam kütleyi hesaplar. O(n), 0 GC.</summary>
        public float CalculateTotalMass()
        {
            float total = 0f;
            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                total += n.Value.Mass;
            }

            return total;
        }

        /// <summary>Bağlı zincirdeki toplam kargo kapasitesini hesaplar. O(n), 0 GC.</summary>
        public int CalculateTotalCargoCapacity()
        {
            int total = 0;
            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                total += n.Value.CargoCapacity;
            }

            return total;
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static ShipModuleState CreateTrailingState(int moduleId, in ModuleSpec spec, in ShipModuleState previous)
        {
            FlightVector2 prevForward = previous.Forward;
            return new ShipModuleState
            {
                ModuleId = moduleId,
                DefinitionId = spec.DefinitionId,
                Kind = spec.Kind,
                Mass = spec.Mass,
                CargoCapacity = spec.CargoCapacity,
                CurrentLoad = 0,
                Integrity = spec.MaxIntegrity,
                MaxIntegrity = spec.MaxIntegrity,
                ShieldCapacity = spec.ShieldCapacity,
                Spacing = spec.Spacing,
                CorridorDistance = previous.CorridorDistance - spec.Spacing,
                Position = new FlightVector2(
                    previous.Position.X - (prevForward.X * spec.Spacing),
                    previous.Position.Z - (prevForward.Z * spec.Spacing)),
                Velocity = FlightVector2.Zero,
                HeadingRadians = previous.HeadingRadians,
            };
        }

        /// <summary>Başlangıç veya araya ekleme sonrası tüm takipçi modülleri <c>Prev</c> arkasında hizalar. O(n), 0 GC.</summary>
        private static void SnapFollowingPositions(DLNode<ShipModuleState> startNode)
        {
            for (DLNode<ShipModuleState> n = startNode.Next; n != null; n = n.Next)
            {
                ref ShipModuleState prev = ref n.Prev.Value;
                FlightVector2 prevForward = prev.Forward;
                float spacing = n.Value.Spacing;

                n.Value.CorridorDistance = prev.CorridorDistance - spacing;
                n.Value.Position = new FlightVector2(
                    prev.Position.X - (prevForward.X * spacing),
                    prev.Position.Z - (prevForward.Z * spacing));
                n.Value.HeadingRadians = prev.HeadingRadians;
            }
        }

        /// <summary>Her düğümü <c>Prev</c> bağlantısı üzerinden sabit aralıkla takip ettirir. O(n), 0 GC.</summary>
        private static void FollowChainFromHead(DLNode<ShipModuleState> head)
        {
            for (DLNode<ShipModuleState> n = head.Next; n != null; n = n.Next)
            {
                ref ShipModuleState prev = ref n.Prev.Value;
                float spacing = n.Value.Spacing;
                n.Value.CorridorDistance = prev.CorridorDistance - spacing;

                float dx = prev.Position.X - n.Value.Position.X;
                float dz = prev.Position.Z - n.Value.Position.Z;
                float distSq = (dx * dx) + (dz * dz);

                if (distSq > 1e-8f)
                {
                    float invDist = 1f / MathF.Sqrt(distSq);
                    float dirX = dx * invDist;
                    float dirZ = dz * invDist;
                    n.Value.Position = new FlightVector2(
                        prev.Position.X - (dirX * spacing),
                        prev.Position.Z - (dirZ * spacing));
                    n.Value.HeadingRadians = MathF.Atan2(dirX, dirZ);
                }
                else
                {
                    FlightVector2 prevForward = prev.Forward;
                    n.Value.Position = new FlightVector2(
                        prev.Position.X - (prevForward.X * spacing),
                        prev.Position.Z - (prevForward.Z * spacing));
                    n.Value.HeadingRadians = prev.HeadingRadians;
                }
            }
        }
    }
}
