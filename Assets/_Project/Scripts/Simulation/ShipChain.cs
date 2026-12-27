using System;
using System.Collections.Generic;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Modüler mekik gövde zincirini yöneten saf C# simülasyon sınıfı. Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Arka planda <see cref="DoublyLinkedList{T}"/> kullanır: baş düğüm (<see cref="Hull"/>) daima ana kokpittir;
    /// araya vagon ekleme (<see cref="InsertModuleAfter"/>), iki tür <c>SplitAfter</c> kopması (uç bağlantı darbesi ve
    /// orta vagon patlaması), sabit boyutlu kopuk/enkaz zincir dizisiyle <b>zincirleme bölünme</b>,
    /// <see cref="TryRecouple"/> (<c>Concat</c>), 3 aşamalı vagon hasarı (<c>Active</c>/<c>Malfunctioning</c>/<c>Destroyed</c>),
    /// sabit durarak <c>Freight</c> yedek parçasıyla tamir ve gizli içerikli enkaz avcılığı (<c>Salvage</c>) desteklenir.
    /// </para>
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>AddModuleLast</c> / <c>RemoveModule</c> / <c>GetBioCargoDecayRateMultiplier</c>: O(1).</item>
    /// <item><c>TryBreakAfter</c> / <c>ApplyDamage</c> / <c>TryRecouple</c>: O(S) (S = sabit kopuk slot sayısı, varsayılan 8), 0 GC.</item>
    /// <item><c>InsertModuleAfter</c>: O(1) bağlantı + O(n) hizalama.</item>
    /// <item><c>UpdateFollow</c> / <c>TickCargoDecay</c> / <c>TryStartRepair</c> / <c>StepRepair</c> / <c>InspectDerelictsOnDock</c> / toplamlar: O(n), 0 GC.</item>
    /// <item><c>StepDetached</c> / <c>AbandonDetached</c>: O(S + k), 0 GC.</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed partial class ShipChain
    {
        private struct DetachedSegmentSlot
        {
            public DoublyLinkedList<ShipModuleState> List;
            public float CooldownRemaining;
            public bool IsDerelict;
        }

        private readonly DoublyLinkedList<ShipModuleState> _attached = new DoublyLinkedList<ShipModuleState>();
        private readonly DetachedSegmentSlot[] _detachedSlots;
        private readonly DoublyLinkedList<ShipModuleState> _reverseScratch = new DoublyLinkedList<ShipModuleState>();
        private readonly int[] _telemetrySlotOrderBuffer;
        private readonly float[] _telemetrySlotProjBuffer;

        /// <summary>Ekranların ve dizilerin kurulduğu en uzun tren (kokpit dahil); geçerli sınır <see cref="WagonLimit"/>.</summary>
        public const int MaxChainLength = 12;

        /// <summary>Sağlam vagon satış bedeli, taban değerin yüzdesi; varsayılan, oyunda <see cref="EconomyRules.SellRatePercent"/> okunur.</summary>
        public const int SellRatePercent = 60;

        /// <summary>Hurdaya ayırma bedeli, taban değerin yüzdesi; varsayılan, oyunda <see cref="EconomyRules.ScrapRatePercent"/> okunur.</summary>
        public const int ScrapRatePercent = 15;

        /// <summary>Varsayılan tamir kiti sınırı; oyunda asset'ten gelen <see cref="KitLimit"/> geçerlidir.</summary>
        public const int MaxRepairKits = 5;

        /// <summary>Tek bir tamir kitinin bedeli (kr); varsayılan, oyunda <see cref="EconomyRules.RepairKitPrice"/> okunur.</summary>
        public const int RepairKitPrice = 150;

        /// <summary>Yedek parça taşıyan enkazdan çıkan tamir kiti.</summary>
        public const int WreckRepairKits = 2;

        /// <summary>Durarak tamir işleminin süresi (sn).</summary>
        public const float RepairDurationSeconds = 5f;

        private readonly float _recoupleDistance;
        private readonly float _recoupleCooldown;
        private int _nextModuleId = 1;
        private int _repairKits;
        private DLNode<ShipModuleState> _repairTarget;
        private float _repairRemainingSeconds;
        private int _repairKitCost;

        /// <summary>Yeni bir vagon zincire eklendiğinde tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleAttached;

        /// <summary>Bir vagon zincirden kalıcı olarak çıkarıldığında tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleRemoved;

        /// <summary>Darbe veya patlama sonucu arka parça koptuğunda kopan parçanın baş düğümüyle tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> SegmentDetached;

        /// <summary>Kopan veya enkaz bir parça yeniden ana zincire kenetlendiğinde tetiklenir.</summary>
        public event Action SegmentRecoupled;

        /// <summary>Kokpit arkasındaki vagonların sırası ters çevrildiğinde tetiklenir.</summary>
        public event Action ModulesReversed;

        /// <summary>Taktiksel Diz sonrasında tetiklenir.</summary>
        public event Action ModulesReordered;

        /// <summary><see cref="WagonLimit"/> dolu olduğu için vagon ekleme reddedildiğinde tetiklenir.</summary>
        public event Action AttachBlocked;

        /// <summary>Bir <see cref="ModuleKind.BioCargo"/> vagonunun bozulma sayacı 0'a indiğinde tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> BioCargoSpoiled;

        /// <summary>Bir vagon &lt;= %30 bütünlüğe düşüp Sarı Arıza (<see cref="ModuleHealthStage.Malfunctioning"/>) aşamasına geçtiğinde tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleMalfunctioned;

        /// <summary>Bir vagon %0 bütünlüğe inip patladığında (<see cref="DoublyLinkedList{T}.Remove"/> sonrası) tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleDestroyed;

        /// <summary>Sabit durarak tamir ile bir vagon yeniden aktif aşamaya alındığında tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleRepaired;

        /// <summary>Arızalı <c>BioCargo</c> veya <c>Passenger</c> kritik geri sayımı sıfıra ulaştığında tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> ModuleCriticalLoss;

        /// <summary>İstasyona kenetlenildiğinde bağlı bir gizli enkazın içeriği açığa çıktığında tetiklenir.</summary>
        public event Action<DLNode<ShipModuleState>> DerelictInspected;

        /// <summary>Ana kokpit (<see cref="Hull"/>) ile vagon zincirini başlatır. O(maxDetachedSegments) alan, çalışma zamanında 0 GC.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Parametrelerden biri geçersizse.</exception>
        public ShipChain(
            ModuleSpec hullSpec,
            float recoupleDistance = 3.5f,
            float recoupleCooldown = 0.75f,
            FlightVector2 initialPosition = default,
            float initialHeadingRadians = 0f,
            int maxDetachedSegments = 8)
        {
            if (recoupleDistance <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(recoupleDistance), recoupleDistance, "Kenetlenme mesafesi pozitif olmalıdır.");
            }

            if (recoupleCooldown < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(recoupleCooldown), recoupleCooldown, "Kenetlenme bekleme süresi negatif olamaz.");
            }

            if (maxDetachedSegments <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxDetachedSegments), maxDetachedSegments, "Kopuk parça slot sayısı pozitif olmalıdır.");
            }

            _recoupleDistance = recoupleDistance;
            _recoupleCooldown = recoupleCooldown;
            _detachedSlots = new DetachedSegmentSlot[maxDetachedSegments];
            _telemetrySlotOrderBuffer = new int[maxDetachedSegments];
            _telemetrySlotProjBuffer = new float[maxDetachedSegments];
            for (int i = 0; i < maxDetachedSegments; i++)
            {
                _detachedSlots[i] = new DetachedSegmentSlot
                {
                    List = new DoublyLinkedList<ShipModuleState>(),
                    CooldownRemaining = 0f,
                    IsDerelict = false,
                };
            }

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
                FuelCapacity = hullSpec.FuelCapacity,
                BaseDecaySeconds = 0f,
                RemainingDecaySeconds = 0f,
                CryoCoolingFactor = 0f,
                ExtraThrust = 0f,
                MaxSpeedBonus = 0f,
                FuelBurnMultiplier = 0f,
                SpareParts = hullSpec.SpareParts,
                CryoExplosionSplashDamage = 0f,
                BaseCriticalSeconds = hullSpec.CriticalCountdownSeconds,
                RemainingCriticalSeconds = hullSpec.CriticalCountdownSeconds,
                Spacing = hullSpec.Spacing,
                CorridorDistance = 0f,
                Position = initialPosition,
                Velocity = FlightVector2.Zero,
                HeadingRadians = initialHeadingRadians,
            };

            _attached.AddLast(hullState);
        }

        /// <summary>Ana kokpite bağlı vagon zinciri. O(1).</summary>
        public DoublyLinkedList<ShipModuleState> Attached => _attached;

        /// <summary>İlk aktif kopuk/enkaz zincirini döndürür (yoksa boş liste). O(S), 0 GC.</summary>
        public DoublyLinkedList<ShipModuleState> Detached
        {
            get
            {
                for (int i = 0; i < _detachedSlots.Length; i++)
                {
                    if (!_detachedSlots[i].List.IsEmpty)
                    {
                        return _detachedSlots[i].List;
                    }
                }

                return _detachedSlots[0].List;
            }
        }

        /// <summary>Daima zincirin başındaki ana kokpit düğümü. O(1).</summary>
        public DLNode<ShipModuleState> Hull => _attached.Head;

        /// <summary>Bağlı vagon sayısı (kokpit dahil). O(1) (bölme sonrası ilk erişimde O(n)).</summary>
        public int AttachedCount => _attached.Count;

        /// <summary>İlk aktif kopmuş parçadaki vagon sayısı. O(S) (+ lazy count).</summary>
        public int DetachedCount => Detached.Count;

        /// <summary>Sabit boyutlu kopuk/enkaz parça slot kapasitesi. O(1).</summary>
        public int MaxDetachedSegmentSlots => _detachedSlots.Length;

        /// <summary>Şu anda sahada bulunan bağımsız kopuk/enkaz parça sayısı. O(S), 0 GC.</summary>
        public int DetachedSegmentCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _detachedSlots.Length; i++)
                {
                    if (!_detachedSlots[i].List.IsEmpty)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Tüm kopuk/enkaz parçalarındaki toplam vagon sayısı. O(S + k), 0 GC.</summary>
        public int TotalDetachedModuleCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _detachedSlots.Length; i++)
                {
                    if (!_detachedSlots[i].List.IsEmpty)
                    {
                        total += _detachedSlots[i].List.Count;
                    }
                }

                return total;
            }
        }

        /// <summary>Aktif kopmuş bir arka parça veya enkaz varsa <c>true</c>. O(S), 0 GC.</summary>
        public bool HasDetachedSegment => FindFirstOccupiedSlotIndex() >= 0;

        /// <summary>Yeniden kenetlenme için gereken azami mesafe. O(1).</summary>
        public float RecoupleDistance => _recoupleDistance;

        /// <summary>İlk aktif kopmuş parça için kalan kenetlenme bekleme süresi (sn). O(S).</summary>
        public float RecoupleCooldownRemaining
        {
            get
            {
                int idx = FindFirstOccupiedSlotIndex();
                return idx >= 0 ? _detachedSlots[idx].CooldownRemaining : 0f;
            }
        }

        /// <summary>
        /// Bekleme süresi dolmuş ve bağlı son vagonun kenetlenme menziline girmiş en az bir kopuk/enkaz parça
        /// varsa <c>true</c>. O(S), 0 GC.
        /// </summary>
        public bool CanRecouple => FindBestRecoupleSlotIndex(onlyFitting: true) >= 0;

        /// <summary>
        /// Menzilde kopuk/enkaz parça var ama hiçbiri <see cref="WagonLimit"/> sınırına sığmıyorsa <c>true</c>.
        /// O(S), 0 GC (parça uzunluğu ilk okumada O(k)).
        /// </summary>
        public bool IsRecoupleBlockedByLength => !CanRecouple && FindBestRecoupleSlotIndex(onlyFitting: false) >= 0;

        /// <summary>Ana trende en az bir vagonluk yer varsa <c>true</c>. O(1).</summary>
        public bool HasRoomForModule => _attached.Count < WagonLimit;

        /// <summary>Envanterdeki tamir kiti sayısı (vagona yük girmez, en fazla <see cref="KitLimit"/>). O(1).</summary>
        public int RepairKits => _repairKits;

        /// <summary>Envantere yeni tamir kiti eklenebilirse <c>true</c>. O(1).</summary>
        public bool CanAddRepairKit => _repairKits < KitLimit;

        /// <summary>Şu anda devam eden bir tamir işlemi varsa <c>true</c>. O(1).</summary>
        public bool IsRepairing => _repairTarget != null;

        /// <summary>Tamir edilen vagonun kimliği; aktif tamir yoksa <c>-1</c>. O(1).</summary>
        public int RepairingModuleId => _repairTarget != null ? _repairTarget.Value.ModuleId : -1;

        /// <summary>Devam eden tamirin bitmesine kalan süre (sn); aktif tamir yoksa <c>0</c>. O(1).</summary>
        public float RepairRemainingSeconds => _repairTarget != null ? _repairRemainingSeconds : 0f;

        /// <summary>Devam eden tamir işlemini kit harcamadan iptal eder. O(1), 0 GC.</summary>
        /// <returns>Aktif bir tamir iptal edildiyse <c>true</c>.</returns>
        public bool CancelRepair()
        {
            if (_repairTarget == null)
            {
                return false;
            }

            _repairTarget = null;
            _repairRemainingSeconds = 0f;
            _repairKitCost = 0;
            return true;
        }

        /// <summary>
        /// Envantere <paramref name="count"/> adet tamir kiti ekler; <see cref="KitLimit"/> aşılırsa değişiklik
        /// yapmadan <c>false</c> döner. O(1), 0 GC.
        /// </summary>
        public bool TryAddRepairKit(int count = 1)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Tamir kiti adedi pozitif olmalıdır.");
            }

            if (_repairKits + count > KitLimit)
            {
                return false;
            }

            _repairKits += count;
            return true;
        }

        /// <summary>
        /// İstasyondayken envantere 1 tamir kiti (<paramref name="price"/> kr, en fazla <see cref="KitLimit"/>)
        /// satın alır. Vagona yük olarak girmez; başarısızsa cüzdan değişmez. O(1), 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="wallet"/> null ise.</exception>
        public StationServiceStatus TryBuyRepairKit(bool isDocked, CreditWallet wallet, int price = RepairKitPrice)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (!isDocked)
            {
                return StationServiceStatus.NotDocked;
            }

            if (_repairKits >= KitLimit)
            {
                return StationServiceStatus.NothingToDo;
            }

            if (!wallet.TrySpend(price))
            {
                return StationServiceStatus.InsufficientCredits;
            }

            _repairKits++;
            return StationServiceStatus.Success;
        }

        /// <summary>Belirtilen slot indeksindeki kopuk/enkaz listesini döndürür. O(1).</summary>
        public DoublyLinkedList<ShipModuleState> GetDetachedSegment(int slotIndex) => _detachedSlots[slotIndex].List;

        /// <summary>Belirtilen slot şu anda aktif kopuk/enkaz vagon içeriyorsa <c>true</c>. O(1).</summary>
        public bool IsDetachedSegmentActive(int slotIndex) => !_detachedSlots[slotIndex].List.IsEmpty;

        /// <summary>Belirtilen slot sahipsiz bir enkaz (<c>Salvage</c>) vagonu içeriyorsa <c>true</c>. O(1).</summary>
        public bool IsDetachedSegmentDerelict(int slotIndex) => _detachedSlots[slotIndex].IsDerelict && !_detachedSlots[slotIndex].List.IsEmpty;

        /// <summary>Zincirin sonuna yeni bir vagon ekler. O(1).</summary>
        public DLNode<ShipModuleState> AddModuleLast(in ModuleSpec spec)
        {
            if (!HasRoomForModule)
            {
                AttachBlocked?.Invoke();
                return null;
            }

            DLNode<ShipModuleState> tail = _attached.Tail;
            ShipModuleState state = CreateTrailingState(_nextModuleId, in spec, in tail.Value);
            DLNode<ShipModuleState> node = _attached.AddLast(state);
            _nextModuleId++;

            ModuleAttached?.Invoke(node);
            return node;
        }

        /// <summary>
        /// Belirtilen bağlı vagonun hemen arkasına yeni bir vagon ekler (araya taret/kriyo/kargo ekleme).
        /// Bağlantı düzenlemesi O(1); arkadaki vagonları hizalamak O(n).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="afterNode"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="afterNode"/> bağlı zincire ait değilse.</exception>
        public DLNode<ShipModuleState> InsertModuleAfter(DLNode<ShipModuleState> afterNode, in ModuleSpec spec)
        {
            if (afterNode == null)
            {
                throw new ArgumentNullException(nameof(afterNode));
            }

            if (!HasRoomForModule)
            {
                AttachBlocked?.Invoke();
                return null;
            }

            ShipModuleState state = CreateTrailingState(_nextModuleId, in spec, in afterNode.Value);
            var newNode = new DLNode<ShipModuleState>(state);
            _attached.InsertAfter(afterNode, newNode);
            _nextModuleId++;

            SnapFollowingPositions(newNode);
            ModuleAttached?.Invoke(newNode);
            return newNode;
        }

        /// <summary>Belirtilen vagonu zincirden çıkarır. Ana kokpit (<see cref="Hull"/>) çıkarılamaz. O(1), 0 GC.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> ana kokpit ise veya bu zincire ait değilse.</exception>
        public void RemoveModule(DLNode<ShipModuleState> node)
        {
            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            if (ReferenceEquals(node, _attached.Head))
            {
                throw new InvalidOperationException("Ana kokpit (Hull) zincirden çıkarılamaz.");
            }

            if (ReferenceEquals(node, _repairTarget))
            {
                CancelRepair();
            }

            _attached.Remove(node);
            ModuleRemoved?.Invoke(node);
        }

        /// <summary>
        /// İstasyondayken sağlam bir vagonu taban değerinin <paramref name="ratePercent"/> yüzdesine satar.
        /// Bağlılık denetimi O(n), çıkarma O(1), arkadakileri hizalama O(n); 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseValue"/> negatifse.</exception>
        public ModuleTradeResult TrySellModule(
            DLNode<ShipModuleState> node, bool isDocked, int baseValue, out int credits, int ratePercent = SellRatePercent)
        {
            return TryTradeModule(node, isDocked, baseValue, ratePercent, requireIntact: true, out credits);
        }

        /// <summary>
        /// İstasyondayken herhangi bir (hasarlı/bozulmuş dahil) vagonu taban değerinin <paramref name="ratePercent"/> yüzdesi hurda bedeliyle
        /// zincirden çıkarır. Bağlılık denetimi O(n), çıkarma O(1), hizalama O(n); 0 GC.
        /// </summary>
        public ModuleTradeResult TryScrapModule(
            DLNode<ShipModuleState> node, bool isDocked, int baseValue, out int credits, int ratePercent = ScrapRatePercent)
        {
            return TryTradeModule(node, isDocked, baseValue, ratePercent, requireIntact: false, out credits);
        }

        private ModuleTradeResult TryTradeModule(
            DLNode<ShipModuleState> node, bool isDocked, int baseValue, int ratePercent, bool requireIntact, out int credits)
        {
            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            if (baseValue < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseValue), baseValue, "Taban değer negatif olamaz.");
            }

            credits = 0;
            if (!isDocked)
            {
                return ModuleTradeResult.NotDocked;
            }

            if (ReferenceEquals(node, _attached.Head))
            {
                return ModuleTradeResult.HullNotTradable;
            }

            DLNode<ShipModuleState> current = _attached.Head;
            while (current != null && !ReferenceEquals(current, node))
            {
                current = current.Next;
            }

            if (current == null)
            {
                return ModuleTradeResult.NotAttached;
            }

            if (node.Value.Kind == ModuleKind.Passenger && node.Value.HasPayload && !node.Value.IsCriticalLost)
            {
                return ModuleTradeResult.PassengersAboard;
            }

            if (requireIntact
                && (node.Value.HealthStage != ModuleHealthStage.Active || node.Value.IsSpoiled || node.Value.IsCriticalLost))
            {
                return ModuleTradeResult.NotIntact;
            }

            credits = (int)((long)baseValue * ratePercent / 100L);
            RemoveModule(node);
            SnapFollowingPositions(_attached.Head);
            return ModuleTradeResult.Success;
        }

        /// <summary>
        /// <paramref name="afterNode"/> sonrasındaki tüm vagonları O(1) bağlantı kesimiyle boş bir kopuk slota ayırır (0 GC).
        /// Sabit boyutlu kopuk/enkaz dizisi sayesinde <b>zincirleme bölünmeyi</b> destekler.
        /// Düğüm kuyruksa veya boş slot kalmadıysa <c>false</c> döner.
        /// </summary>
        public bool TryBreakAfter(DLNode<ShipModuleState> afterNode, FlightVector2 detachedDriftVelocity = default)
        {
            if (afterNode == null || ReferenceEquals(afterNode, _attached.Tail))
            {
                return false;
            }

            int freeSlot = FindFirstEmptySlotIndex();
            if (freeSlot < 0)
            {
                return false;
            }

            _attached.SplitAfter(afterNode, _detachedSlots[freeSlot].List);
            if (_repairTarget != null && !IsAttached(_repairTarget))
            {
                CancelRepair();
            }

            _detachedSlots[freeSlot].List.Head.Value.Velocity = detachedDriftVelocity;
            _detachedSlots[freeSlot].CooldownRemaining = _recoupleCooldown;
            _detachedSlots[freeSlot].IsDerelict = false;

            SegmentDetached?.Invoke(_detachedSlots[freeSlot].List.Head);
            return true;
        }

        /// <summary>
        /// 3 aşamalı hasar uygular (<c>Active</c> → <c>Malfunctioning &lt;= %30</c> → <c>Destroyed %0</c>).
        /// <para>
        /// Kokpit dışındaki bir vagon %0'a inip patladığında arkasındaki sağlam vagonlar <c>SplitAfter</c> ile kopar,
        /// patlayan vagon <see cref="DoublyLinkedList{T}.Remove"/> ile silinir ve <see cref="ModuleKind.FuelCryo"/>
        /// patlamalarında bitişik (<c>Prev</c>/<c>Next</c>) vagonlara alan hasarı uygulanır. O(S), 0 GC.
        /// </para>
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

            ModuleHealthStage oldStage = targetNode.Value.HealthStage;
            float remaining = MathF.Max(0f, targetNode.Value.Integrity - damage);
            targetNode.Value.Integrity = remaining;
            ModuleHealthStage newStage = targetNode.Value.HealthStage;

            bool enteredMalfunction = oldStage == ModuleHealthStage.Active && newStage == ModuleHealthStage.Malfunctioning;
            if (enteredMalfunction)
            {
                targetNode.Value.RemainingCriticalSeconds = targetNode.Value.BaseCriticalSeconds;
                ModuleMalfunctioned?.Invoke(targetNode);
            }

            bool detached = false;
            bool destroyed = false;

            if (!ReferenceEquals(targetNode, _attached.Head)
                && newStage == ModuleHealthStage.Destroyed
                && targetNode.IsLinked)
            {
                DLNode<ShipModuleState> prev = targetNode.Prev;
                DLNode<ShipModuleState> next = targetNode.Next;
                bool isCryo = targetNode.Value.Kind == ModuleKind.FuelCryo;
                float splash = targetNode.Value.CryoExplosionSplashDamage;

                // Önce patlayan vagonun arkasındaki sağlam vagonları kopuk zincire ayır
                if (next != null)
                {
                    detached = TryBreakAfter(targetNode, detachedDriftVelocity);
                }

                // Patlayan vagonu O(1) DoublyLinkedList.Remove ile zincirden sil
                if (ReferenceEquals(targetNode, _repairTarget))
                {
                    CancelRepair();
                }

                _attached.Remove(targetNode);
                destroyed = true;
                ModuleDestroyed?.Invoke(targetNode);
                RecycleNode(targetNode);

                // FuelCryo patlarsa bitişik Prev ve Next vagonlara alan hasarı uygula
                if (isCryo && splash > 0f)
                {
                    if (prev != null && prev.IsLinked)
                    {
                        ApplyDamage(prev, splash, detachedDriftVelocity);
                    }

                    if (next != null)
                    {
                        int detachedSlot = FindSlotIndexByHead(next);
                        if (detachedSlot >= 0)
                        {
                            ApplyDamageToDetachedModule(detachedSlot, next, splash);
                        }
                        else
                        {
                            ApplySplashToDetachedHead(next, splash);
                        }
                    }
                }
            }

            return new ModuleDamageResult(detached, destroyed, enteredMalfunction, remaining, newStage);
        }

        /// <summary>
        /// <c>_detachedSlots</c> içindeki kopuk veya sürüklenen bir vagon zincirindeki <paramref name="targetNode"/>
        /// düğümüne darbe uygular. O(1) (+ <c>FuelCryo</c> komşu sıçraması), 0 GC.
        /// <para>
        /// Sadeleştirme kuralı gereği kopuk parçalar uzayda hasar alıp arızalanabilir (<c>&lt;= %30</c>) veya
        /// <c>%0</c> canda <see cref="DoublyLinkedList{T}.Remove"/> ile yok olabilir (<c>FuelCryo</c> aynı
        /// slottaki <c>Prev</c>/<c>Next</c> komşularına alan hasarı uygular), ancak kendi içinde tekrar
        /// <see cref="DoublyLinkedList{T}.SplitAfter"/> yapmaz.
        /// </para>
        /// </summary>
        public ModuleDamageResult ApplyDamageToDetachedModule(
            int slotIndex,
            DLNode<ShipModuleState> targetNode,
            float damage)
        {
            if ((uint)slotIndex >= (uint)_detachedSlots.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Geçersiz kopuk parça slot indeksi.");
            }

            if (targetNode == null)
            {
                throw new ArgumentNullException(nameof(targetNode));
            }

            if (damage < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(damage), damage, "Hasar negatif olamaz.");
            }

            DoublyLinkedList<ShipModuleState> segment = _detachedSlots[slotIndex].List;
            if (segment.IsEmpty || !targetNode.IsLinked)
            {
                return new ModuleDamageResult(
                    false,
                    false,
                    false,
                    targetNode.Value.Integrity,
                    targetNode.Value.HealthStage);
            }

            ModuleHealthStage oldStage = targetNode.Value.HealthStage;
            float remaining = MathF.Max(0f, targetNode.Value.Integrity - damage);
            targetNode.Value.Integrity = remaining;
            ModuleHealthStage newStage = targetNode.Value.HealthStage;

            bool enteredMalfunction = oldStage == ModuleHealthStage.Active && newStage == ModuleHealthStage.Malfunctioning;
            if (enteredMalfunction)
            {
                targetNode.Value.RemainingCriticalSeconds = targetNode.Value.BaseCriticalSeconds;
                ModuleMalfunctioned?.Invoke(targetNode);
            }

            bool destroyed = false;

            if (newStage == ModuleHealthStage.Destroyed && targetNode.IsLinked)
            {
                DLNode<ShipModuleState> prev = targetNode.Prev;
                DLNode<ShipModuleState> next = targetNode.Next;
                bool isCryo = targetNode.Value.Kind == ModuleKind.FuelCryo;
                float splash = targetNode.Value.CryoExplosionSplashDamage;

                if (prev == null && next != null)
                {
                    next.Value.Velocity = targetNode.Value.Velocity;
                }

                segment.Remove(targetNode);
                destroyed = true;
                ModuleDestroyed?.Invoke(targetNode);
                RecycleNode(targetNode);

                if (segment.IsEmpty)
                {
                    _detachedSlots[slotIndex].CooldownRemaining = 0f;
                    _detachedSlots[slotIndex].IsDerelict = false;
                }

                if (isCryo && splash > 0f)
                {
                    if (prev != null && prev.IsLinked)
                    {
                        ApplyDamageToDetachedModule(slotIndex, prev, splash);
                    }

                    if (next != null && next.IsLinked)
                    {
                        ApplyDamageToDetachedModule(slotIndex, next, splash);
                    }
                }
            }

            return new ModuleDamageResult(false, destroyed, enteredMalfunction, remaining, newStage);
        }

        /// <summary>
        /// Bekleme süresi dolmuş ve menzile girmiş en yakın kopuk/enkaz parçayı O(1) <c>Concat</c> ile
        /// ana zincirin arkasına yeniden kenetler (0 GC).
        /// </summary>
        public bool TryRecouple()
        {
            int slotIndex = FindBestRecoupleSlotIndex(onlyFitting: true);
            if (slotIndex < 0)
            {
                return false;
            }

            DoublyLinkedList<ShipModuleState> segment = _detachedSlots[slotIndex].List;
            segment.Head.Value.Velocity = FlightVector2.Zero;
            _attached.Concat(segment);
            _detachedSlots[slotIndex].CooldownRemaining = 0f;
            _detachedSlots[slotIndex].IsDerelict = false;

            SegmentRecoupled?.Invoke();
            return true;
        }

        /// <summary>
        /// Kopup geride kalan vagonları yükleriyle, bağlanmamış enkazı da birlikte siler; istasyona yanaşınca çağrılır.
        /// Her vagon için <see cref="ModuleRemoved"/> tetiklenir. O(S + k), 0 GC.
        /// </summary>
        /// <returns>Kaybedilen vagon sayısı; bağlanmamış enkaz oyuncunun olmadığı için sayılmaz.</returns>
        public int AbandonDetached()
        {
            int lost = 0;
            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                DoublyLinkedList<ShipModuleState> segment = _detachedSlots[i].List;
                bool isWreck = _detachedSlots[i].IsDerelict;
                _detachedSlots[i].CooldownRemaining = 0f;
                _detachedSlots[i].IsDerelict = false;
                while (segment.Head != null)
                {
                    DLNode<ShipModuleState> wagon = segment.Head;
                    segment.Remove(wagon);
                    ModuleRemoved?.Invoke(wagon);
                    RecycleNode(wagon);
                    lost += isWreck ? 0 : 1;
                }
            }

            return lost;
        }

        private const int KeyFrontFreight = 0;
        private const int KeyFrontTurret = 1;
        private const int KeyMiddle = 1000; // BioCargo ve FuelCryo aralığı: 1000 .. 1999
        private const int KeyIdleCryo = 1999;
        private const int KeyPassenger = 2000;
        private const int KeyThruster = 3000;
        private const int KeyRearTurret = 4000;
        private const int KeyRearFreight = 5000;

        private sealed class TacticalKeyComparer : IComparer<ShipModuleState>
        {
            public static readonly TacticalKeyComparer Instance = new TacticalKeyComparer();

            public int Compare(ShipModuleState x, ShipModuleState y) => x.TacticalOrderKey.CompareTo(y.TacticalOrderKey);
        }

        // Taktiksel Diz çalışma tamponları (bir kez ayrılır, 0 GC)
        private const int MaxWagons = MaxChainLength - 1;
        private readonly DLNode<ShipModuleState>[] _tacticalNodes = new DLNode<ShipModuleState>[MaxWagons];
        private readonly DLNode<ShipModuleState>[] _tacticalResult = new DLNode<ShipModuleState>[MaxWagons];
        private readonly long[] _wagonWeights = new long[MaxWagons];
        private readonly int[] _atomStarts = new int[MaxWagons];
        private readonly int[] _atomLengths = new int[MaxWagons];
        private readonly int[] _freeSlots = new int[MaxWagons];
        private readonly int[] _slotCloseness = new int[MaxWagons];
        private readonly long[] _dpCover = new long[1 << MaxWagons];
        private readonly long[] _dpClose = new long[1 << MaxWagons];
        private readonly int[] _dpSize = new int[1 << MaxWagons];
        private readonly int[] _dpAtom = new int[1 << MaxWagons];

        /// <summary>
        /// Taktiksel Diz: vagonları taret korumasına göre dizer. Bir vagon, sağlam bir <c>Turret</c>'e uzaklığı
        /// <paramref name="turretRange"/> içindeyse korunur.
        /// <list type="number">
        /// <item>Taretler yetiyorsa her vagon korunur ve taretler aralıklı yerleşir.</item>
        /// <item>Yetmiyorsa teslim ücreti (<c>CargoValue</c>) en yüksek vagonlar önce korunur ve taretlere yakın durur.</item>
        /// </list>
        /// Kriyo-biyo soğutma zincirleri bölünmez. Sağlam taret yoksa sıra <c>Freight -> Turret -> Biyo/Kriyo ->
        /// Passenger -> Thruster</c> düzenine döner. Sonuç yalnızca vagonların durumuna bağlıdır; tekrar uygulamak
        /// dizilimi değiştirmez. İstasyon (<c>IsDocked</c>) şartını çağıran denetler. Vagonlar eşit aralıklı kabul edilir.
        /// O(C(n,k) · 2^(n-k) · n) zaman (n ≤ 11 vagon, k taret), 0 GC.
        /// </summary>
        /// <returns>Taret menzili dışında kalan vagon sayısı.</returns>
        public int ApplyTacticalOrder(float turretRange)
        {
            if (_attached.Head.Next == null)
            {
                return 0;
            }

            // 1) Mevcut sıradan bağımsız başlangıç dizilimi
            int count = 0;
            for (DLNode<ShipModuleState> n = _attached.Head.Next; n != null; n = n.Next)
            {
                int i = count++;
                while (i > 0 && CompareWagons(n.Value, _tacticalNodes[i - 1].Value) < 0)
                {
                    _tacticalNodes[i] = _tacticalNodes[i - 1];
                    i--;
                }

                _tacticalNodes[i] = n;
            }

            Relink(_tacticalNodes, count);

            // 2) Soğutma zincirlerini kur
            AssignTacticalKeys();
            _attached.SplitAfter(_attached.Head, _reverseScratch);
            _reverseScratch.SortInPlace(TacticalKeyComparer.Instance);
            _attached.Concat(_reverseScratch);

            // 3) Taretleri yerleştir
            float spacing = _attached.Head.Value.Spacing;
            int reach = turretRange > 0f && spacing > 0f ? (int)((turretRange + 0.001f) / spacing) : 0;
            int unprotected = PlaceTurrets(count, reach);

            SnapFollowingPositions(_attached.Head);
            ModulesReordered?.Invoke();
            return unprotected;
        }

        private static int TacticalGroup(ModuleKind kind)
        {
            switch (kind)
            {
                case ModuleKind.Freight: return 0;
                case ModuleKind.Turret: return 1;
                case ModuleKind.BioCargo: return 2;
                case ModuleKind.FuelCryo: return 3;
                case ModuleKind.Passenger: return 4;
                default: return 5;
            }
        }

        private static int CompareWagons(in ShipModuleState x, in ShipModuleState y)
        {
            int result = TacticalGroup(x.Kind).CompareTo(TacticalGroup(y.Kind));
            if (result == 0)
            {
                result = y.HasPayload.CompareTo(x.HasPayload);
            }

            if (result == 0)
            {
                result = y.CargoValue.CompareTo(x.CargoValue);
            }

            return result != 0 ? result : x.ModuleId.CompareTo(y.ModuleId);
        }

        private void Relink(DLNode<ShipModuleState>[] order, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _attached.Remove(order[i]);
                _attached.InsertAfter(_attached.Tail, order[i]);
            }
        }

        private static bool SharesCooling(in ShipModuleState a, in ShipModuleState b)
        {
            return (a.IsCryoActive && b.Kind == ModuleKind.BioCargo) || (b.IsCryoActive && a.Kind == ModuleKind.BioCargo);
        }

        /// <summary>
        /// Her taret yerleşimi için, kalan vagon gruplarını alt küme dinamik programlamasıyla en iyi sıraya koyar.
        /// </summary>
        private int PlaceTurrets(int count, int reach)
        {
            // Turret olmayan vagonlar, soğutma komşuluğu olanlar bitişik kalacak gruplara ayrılır
            int turrets = 0;
            int others = 0;
            int atoms = 0;
            for (DLNode<ShipModuleState> n = _attached.Head.Next; n != null; n = n.Next)
            {
                if (n.Value.IsTurretOperational)
                {
                    _tacticalResult[turrets++] = n;
                    continue;
                }

                if (others > 0 && SharesCooling(_tacticalNodes[others - 1].Value, n.Value))
                {
                    _atomLengths[atoms - 1]++;
                }
                else
                {
                    _atomStarts[atoms] = others;
                    _atomLengths[atoms] = 1;
                    atoms++;
                }

                _tacticalNodes[others++] = n;
            }

            if (turrets == 0 || reach <= 0)
            {
                return others;
            }

            // Daha yüksek her teslim ücreti, altındaki tüm vagonlardan ağır basar
            for (int i = 0; i < others; i++)
            {
                float value = _tacticalNodes[i].Value.CargoValue;
                long weight = 1;
                if (value > 0f)
                {
                    weight = MaxChainLength;
                    for (int j = 0; j < others; j++)
                    {
                        float lower = _tacticalNodes[j].Value.CargoValue;
                        if (lower > 0f && lower < value && IsFirstWithValue(j))
                        {
                            weight *= MaxChainLength;
                        }
                    }
                }

                _wagonWeights[i] = weight;
            }

            int full = (1 << atoms) - 1;
            int bestSlots = 0;
            long bestCover = -1;
            long bestClose = -1;
            int bestGaps = int.MaxValue;
            long total = 0;
            for (int i = 0; i < others; i++)
            {
                total += _wagonWeights[i];
            }

            for (int slots = 0; slots < (1 << count); slots++)
            {
                if (CountBits(slots) != turrets || !SolveOrder(slots, count, reach, atoms))
                {
                    continue;
                }

                long cover = _dpCover[full];
                long close = _dpClose[full];
                int gaps = GapCost(slots, count);
                // Herkes korunuyorsa önce taretler aralıklı olsun; korunmuyorsa önce değerli yük tarete yaklaşsın
                bool better = cover > bestCover
                    || (cover == bestCover && (cover == total
                        ? gaps < bestGaps || (gaps == bestGaps && close > bestClose)
                        : close > bestClose || (close == bestClose && gaps < bestGaps)));
                if (better)
                {
                    bestCover = cover;
                    bestClose = close;
                    bestGaps = gaps;
                    bestSlots = slots;
                }
            }

            SolveOrder(bestSlots, count, reach, atoms);

            // Turretler _tacticalResult başında duruyor; yerlerine sondan başlayarak taşınır
            int turret = turrets - 1;
            for (int slot = count - 1; slot >= 0; slot--)
            {
                if ((bestSlots & (1 << slot)) != 0)
                {
                    _tacticalResult[slot] = _tacticalResult[turret--];
                }
            }

            int unprotected = 0;
            for (int mask = full; mask != 0;)
            {
                int atom = _dpAtom[mask];
                mask &= ~(1 << atom);
                for (int j = 0; j < _atomLengths[atom]; j++)
                {
                    int slot = _freeSlots[_dpSize[mask] + j];
                    _tacticalResult[slot] = _tacticalNodes[_atomStarts[atom] + j];
                    if (_slotCloseness[slot] == 0)
                    {
                        unprotected++;
                    }
                }
            }

            Relink(_tacticalResult, count);
            return unprotected;
        }

        private bool IsFirstWithValue(int index)
        {
            for (int i = 0; i < index; i++)
            {
                if (_tacticalNodes[i].Value.CargoValue == _tacticalNodes[index].Value.CargoValue)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Taretler arasındaki boşlukların kareleri toplamı; küçük değer daha aralıklı dizilimdir. O(n).</summary>
        private static int GapCost(int turretSlots, int count)
        {
            int cost = 0;
            int gap = 0;
            for (int slot = 0; slot < count; slot++)
            {
                if ((turretSlots & (1 << slot)) != 0)
                {
                    cost += gap * gap;
                    gap = 0;
                }
                else
                {
                    gap++;
                }
            }

            return cost + (gap * gap);
        }

        private static int CountBits(int value)
        {
            int bits = 0;
            for (; value != 0; value &= value - 1)
            {
                bits++;
            }

            return bits;
        }

        /// <summary>Verilen taret yuvaları için grupların en iyi sırasını <c>_dp*</c> tamponlarına yazar.</summary>
        private bool SolveOrder(int turretSlots, int count, int reach, int atoms)
        {
            int free = 0;
            for (int slot = 0; slot < count; slot++)
            {
                int closeness = 0;
                for (int other = 0; other < count; other++)
                {
                    int distance = other > slot ? other - slot : slot - other;
                    if ((turretSlots & (1 << other)) != 0 && distance <= reach && reach + 1 - distance > closeness)
                    {
                        closeness = reach + 1 - distance;
                    }
                }

                _slotCloseness[slot] = closeness;
                if ((turretSlots & (1 << slot)) == 0)
                {
                    _freeSlots[free++] = slot;
                }
            }

            int states = 1 << atoms;
            for (int mask = 0; mask < states; mask++)
            {
                _dpCover[mask] = -1;
                _dpClose[mask] = -1;
            }

            _dpCover[0] = 0;
            _dpClose[0] = 0;
            _dpSize[0] = 0;
            for (int mask = 0; mask < states; mask++)
            {
                if (_dpCover[mask] < 0)
                {
                    continue;
                }

                int used = _dpSize[mask];
                for (int atom = 0; atom < atoms; atom++)
                {
                    int length = _atomLengths[atom];
                    // Grup, araya taret girmeden yan yana sığmalı
                    if ((mask & (1 << atom)) != 0 || _freeSlots[used + length - 1] - _freeSlots[used] != length - 1)
                    {
                        continue;
                    }

                    long cover = _dpCover[mask];
                    long close = _dpClose[mask];
                    for (int j = 0; j < length; j++)
                    {
                        int closeness = _slotCloseness[_freeSlots[used + j]];
                        if (closeness > 0)
                        {
                            long weight = _wagonWeights[_atomStarts[atom] + j];
                            cover += weight;
                            close += weight * closeness;
                        }
                    }

                    int next = mask | (1 << atom);
                    if (cover > _dpCover[next] || (cover == _dpCover[next] && close > _dpClose[next]))
                    {
                        _dpCover[next] = cover;
                        _dpClose[next] = close;
                        _dpSize[next] = used + length;
                        _dpAtom[next] = atom;
                    }
                }
            }

            return _dpCover[states - 1] >= 0;
        }

        /// <summary>İki O(n) geçiş: önce sayım, sonra anahtar atama.</summary>
        private void AssignTacticalKeys()
        {
            int freights = 0;
            int turrets = 0;
            int bios = 0;
            int loadedBios = 0;
            int cryos = 0;
            for (DLNode<ShipModuleState> n = _attached.Head.Next; n != null; n = n.Next)
            {
                switch (n.Value.Kind)
                {
                    case ModuleKind.Freight: freights++; break;
                    case ModuleKind.Turret: turrets++; break;
                    case ModuleKind.BioCargo:
                        bios++;
                        if (n.Value.HasPayload)
                        {
                            loadedBios++;
                        }

                        break;
                    case ModuleKind.FuelCryo:
                        if (n.Value.IsCryoActive)
                        {
                            cryos++;
                        }

                        break;
                }
            }

            int freightSeen = 0;
            int turretSeen = 0;
            int loadedSeen = 0;
            int emptySeen = 0;
            int gap = 0;
            for (DLNode<ShipModuleState> n = _attached.Head.Next; n != null; n = n.Next)
            {
                int key;
                switch (n.Value.Kind)
                {
                    case ModuleKind.Freight:
                        key = freightSeen++ < (freights + 1) / 2 ? KeyFrontFreight : KeyRearFreight;
                        break;
                    case ModuleKind.Turret:
                        key = turretSeen++ < (turrets + 1) / 2 ? KeyFrontTurret : KeyRearTurret;
                        break;
                    case ModuleKind.BioCargo:
                        int bioIndex = n.Value.HasPayload ? loadedSeen++ : loadedBios + emptySeen++;
                        key = KeyMiddle + (2 * bioIndex) + 1;
                        break;
                    case ModuleKind.FuelCryo:
                        if (!n.Value.IsCryoActive)
                        {
                            key = KeyIdleCryo;
                            break;
                        }

                        while (gap < bios && !IsCryoGapUsed(gap, bios, cryos))
                        {
                            gap++;
                        }

                        key = KeyMiddle + (2 * gap);
                        if (gap < bios)
                        {
                            gap++;
                        }

                        break;
                    case ModuleKind.Passenger:
                        key = KeyPassenger;
                        break;
                    default:
                        key = KeyThruster;
                        break;
                }

                n.Value.TacticalOrderKey = key;
            }
        }

        /// <summary>
        /// <paramref name="gap"/> numaralı aralığa (BioCargo <c>gap</c>'in önü) kriyo konacak mı. Öncelik:
        /// tek numaralı aralıklar (her kriyo iki yeni kargo soğutur), sonra 2, 4, ..., en son 0. O(1).
        /// </summary>
        private static bool IsCryoGapUsed(int gap, int bios, int cryos)
        {
            int oddCount = (bios + 1) / 2;
            int rank;
            if ((gap & 1) == 1)
            {
                rank = gap / 2;
            }
            else if (gap > 0)
            {
                rank = oddCount + (gap / 2) - 1;
            }
            else
            {
                rank = bios;
            }

            return rank < cryos;
        }

        /// <summary>
        /// Bağlı bir vagonu bir sıra öne (<paramref name="towardFront"/>) veya arkaya taşır. Yalnızca kenetliyken çalışır;
        /// kokpit yerinden oynamaz ve hiçbir vagon onun önüne geçemez. Düğüm aynen taşındığı için can, yük ve mermi
        /// vagonla birlikte gider. O(n), 0 GC.
        /// </summary>
        /// <returns>Sıra değiştiyse <c>true</c>.</returns>
        public bool TryMoveModule(DLNode<ShipModuleState> node, bool towardFront, bool isDocked)
        {
            if (!isDocked || node == null || node == _attached.Head)
            {
                return false;
            }

            DLNode<ShipModuleState> member = _attached.Head;
            while (member != null && member != node)
            {
                member = member.Next;
            }

            if (member == null)
            {
                return false;
            }

            DLNode<ShipModuleState> neighbour = towardFront ? node.Prev : node.Next;
            if (neighbour == null || neighbour == _attached.Head)
            {
                return false;
            }

            _attached.Remove(node);
            if (towardFront)
            {
                _attached.InsertBefore(neighbour, node);
            }
            else
            {
                _attached.InsertAfter(neighbour, node);
            }

            SnapFollowingPositions(_attached.Head);
            ModulesReordered?.Invoke();
            return true;
        }

        /// <summary>
        /// Ana kokpit (<see cref="Hull"/>) başta kalacak şekilde arkasındaki bağlı vagonların sırasını ters çevirir. O(n), 0 GC.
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
        /// Ana kokpitin konum, yönelim ve koridor mesafesini günceller; bağlı tüm vagonları <c>Prev</c> bağlantısı üzerinden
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
        /// Tüm aktif kopmuş/enkaz parçaların kenetlenme bekleme süresini azaltır ve sürüklenme fiziğini ilerletir. O(S + k), 0 GC.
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

            float damping = linearDrag > 0f ? 1f / (1f + (linearDrag * deltaTime)) : 1f;

            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (_detachedSlots[i].List.IsEmpty)
                {
                    continue;
                }

                _detachedSlots[i].CooldownRemaining = MathF.Max(0f, _detachedSlots[i].CooldownRemaining - deltaTime);

                DLNode<ShipModuleState> detachedHead = _detachedSlots[i].List.Head;
                if (linearDrag > 0f)
                {
                    detachedHead.Value.Velocity *= damping;
                }

                detachedHead.Value.Position += detachedHead.Value.Velocity * deltaTime;
                FollowChainFromHead(detachedHead);
            }
        }

        /// <summary>
        /// Verilen <see cref="ModuleKind.BioCargo"/> düğümünün bitişik (<c>Prev</c> ve <c>Next</c>)
        /// sağlam ve aktif (<c>&gt; %30</c>) <see cref="ModuleKind.FuelCryo"/> vagonlarından aldığı soğutma sonrası
        /// efektif bozulma hızı çarpanını hesaplar. O(1) zaman, O(1) alan, 0 GC.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        public float GetBioCargoDecayRateMultiplier(DLNode<ShipModuleState> node)
        {
            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            float multiplier = 1f;
            if (node.Prev != null && node.Prev.Value.IsCryoActive)
            {
                multiplier *= 1f - node.Prev.Value.CryoCoolingFactor;
            }

            if (node.Next != null && node.Next.Value.IsCryoActive)
            {
                multiplier *= 1f - node.Next.Value.CryoCoolingFactor;
            }

            return multiplier;
        }

        /// <summary>
        /// Bağlı ve kopmuş tüm vagonlardaki <see cref="ModuleKind.BioCargo"/> bozulma sayaçlarını ve arızalı
        /// (<c>&lt;= %30</c>) <c>BioCargo</c>/<c>Passenger</c> kritik geri sayımlarını ilerletir. O(n), 0 GC.
        /// </summary>
        /// <returns>Bu adımda bozulan <c>BioCargo</c> vagon sayısı.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public int TickCargoDecay(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            if (deltaTime == 0f)
            {
                return 0;
            }

            int spoiled = TickDecayInList(_attached.Head.Next, deltaTime);
            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (!_detachedSlots[i].List.IsEmpty)
                {
                    spoiled += TickDecayInList(_detachedSlots[i].List.Head, deltaTime);
                }
            }

            return spoiled;
        }

        /// <summary>
        /// Vagona kapasitesi kadar yük/yolcu yükler. Boş vagon yüklendiğinde bozulma ve kritik sayaçlar baştan başlar.
        /// O(1) zaman, O(1) alan, 0 GC.
        /// </summary>
        /// <returns>Gerçekte yüklenen miktar (kapasiteyle sınırlı).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="node"/> null ise.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> negatifse.</exception>
        /// <exception cref="InvalidOperationException">Vagon kokpit ise veya hiçbir zincire bağlı değilse.</exception>
        public int LoadPayload(DLNode<ShipModuleState> node, int amount)
        {
            ValidatePayloadTarget(node, amount);
            int loaded = Math.Min(amount, node.Value.CargoCapacity - node.Value.CurrentLoad);
            if (loaded <= 0)
            {
                return 0;
            }

            if (!node.Value.HasPayload)
            {
                ResetPayloadTimers(node);
            }

            node.Value.CurrentLoad += loaded;
            return loaded;
        }

        /// <summary>Vagondan yük/yolcu boşaltır; vagon tamamen boşalırsa sayaçlar sıfırlanır. O(1), 0 GC.</summary>
        /// <returns>Gerçekte boşaltılan miktar.</returns>
        public int UnloadPayload(DLNode<ShipModuleState> node, int amount)
        {
            ValidatePayloadTarget(node, amount);
            int removed = Math.Min(amount, node.Value.CurrentLoad);
            node.Value.CurrentLoad -= removed;
            if (removed > 0 && !node.Value.HasPayload)
            {
                node.Value.CargoValue = 0f;
                node.Value.CargoDestinationId = 0;
                node.Value.CargoOriginId = 0;
                node.Value.CargoOriginValue = 0f;
                ResetPayloadTimers(node);
            }

            return removed;
        }

        private static void ValidatePayloadTarget(DLNode<ShipModuleState> node, int amount)
        {
            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Yük miktarı negatif olamaz.");
            }

            if (!node.IsLinked || node.Value.Kind == ModuleKind.Hull)
            {
                throw new InvalidOperationException("Yalnızca bir zincire bağlı, kokpit olmayan vagonlar yüklenebilir.");
            }
        }

        private static void ResetPayloadTimers(DLNode<ShipModuleState> node)
        {
            node.Value.RemainingDecaySeconds = node.Value.BaseDecaySeconds;
            node.Value.RemainingCriticalSeconds = node.Value.BaseCriticalSeconds;
            node.Value.IsCriticalLost = false;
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

        /// <summary>Bağlı zincirdeki toplam kargo/yük/yolcu kapasitesini hesaplar. O(n), 0 GC.</summary>
        public int CalculateTotalCargoCapacity()
        {
            int total = 0;
            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                total += n.Value.CargoCapacity;
            }

            return total;
        }

        /// <summary>
        /// Bağlı zincirdeki toplam yakıt kapasitesini (<c>Hull</c> + aktif <c>&gt; %30</c> <c>FuelCryo</c> vagonları)
        /// hesaplar. Arızalı (<c>&lt;= %30</c>) <c>FuelCryo</c> yakıt sağlamaz. O(n), 0 GC.
        /// </summary>
        public float CalculateTotalFuelCapacity()
        {
            float total = 0f;
            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                if (n.Value.Kind == ModuleKind.Hull || n.Value.IsOperational)
                {
                    total += n.Value.FuelCapacity;
                }
            }

            return total;
        }

        /// <summary>Envanterdeki tamir kiti sayısı (<see cref="RepairKits"/> ile aynıdır). O(1), 0 GC.</summary>
        public int CalculateTotalSpareParts() => _repairKits;

        /// <summary>
        /// Bağlı zincirdeki toplam kütle, aktif yakıt ve aktif (<c>&gt; %30</c>) <see cref="ModuleKind.Thruster"/>
        /// vagonlarının ek itki, azami hız bonusu ve yakıt tüketim çarpanını tek geçişte hesaplar. O(n), 0 GC.
        /// </summary>
        public ShipPropulsionBonuses CalculatePropulsionBonuses()
        {
            float mass = 0f;
            float fuel = 0f;
            float extraThrust = 0f;
            float maxSpeedBonus = 0f;
            float burnMultiplier = 1f;

            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                ref readonly ShipModuleState s = ref n.Value;
                mass += s.Mass;
                if (s.Kind == ModuleKind.Hull || s.IsOperational)
                {
                    fuel += s.FuelCapacity;
                }

                if (s.IsThrusterActive)
                {
                    extraThrust += s.ExtraThrust;
                    maxSpeedBonus += s.MaxSpeedBonus;
                    burnMultiplier += s.FuelBurnMultiplier;
                }
            }

            return new ShipPropulsionBonuses(mass, fuel, extraThrust, maxSpeedBonus, burnMultiplier);
        }

        /// <summary>
        /// <b>Sabit Durarak Tamir Başlatma:</b> Yalnızca mekik dururken (<c>|currentSpeed| &lt;= 0.05</c>) ve
        /// başka bir tamir sürmüyorken bağlı vagonlar içindeki <b>en hasarlı</b> (can oranı en düşük, <c>%30</c> şartı
        /// olmadan) vagon için <see cref="RepairSeconds"/> saniyelik tamir başlatır. Kit tamir bitince harcanır.
        /// O(n), 0 GC.
        /// </summary>
        public RepairResult TryStartRepair(float currentSpeed, int sparePartCost = 1)
        {
            if (sparePartCost <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sparePartCost), "Tamir kiti maliyeti pozitif olmalıdır.");
            }

            if (_repairTarget != null)
            {
                return new RepairResult(false, _repairTarget.Value.ModuleId, _repairTarget.Value.Integrity, _repairKits, RepairFailReason.None);
            }

            if (MathF.Abs(currentSpeed) > 0.05f)
            {
                return new RepairResult(false, -1, 0f, _repairKits, RepairFailReason.ShipMoving);
            }

            DLNode<ShipModuleState> target = FindMostDamagedAttachedModule();
            if (target == null)
            {
                return new RepairResult(false, -1, 0f, _repairKits, RepairFailReason.NoMalfunctioningModule);
            }

            if (_repairKits < sparePartCost)
            {
                return new RepairResult(false, -1, 0f, _repairKits, RepairFailReason.NoSpareParts);
            }

            _repairTarget = target;
            _repairRemainingSeconds = RepairSeconds;
            _repairKitCost = sparePartCost;

            return new RepairResult(
                true,
                target.Value.ModuleId,
                target.Value.Integrity,
                _repairKits,
                RepairFailReason.None);
        }

        /// <summary>
        /// Devam eden <see cref="RepairSeconds"/> saniyelik tamir sayacını ilerletir.
        /// Tren hareket ederse veya hedef vagon koparsa/patlarsa tamir kit harcanmadan iptal edilir;
        /// süre dolduğunda 1 kit harcanır ve vagon <c>%100</c> onarılır. O(n), 0 GC.
        /// </summary>
        /// <returns>Tamir bu adımda başarıyla tamamlandıysa <c>true</c>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="deltaTime"/> negatifse.</exception>
        public bool StepRepair(float deltaTime, float currentSpeed, out RepairResult result)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Zaman adımı negatif olamaz.");
            }

            result = default;
            if (_repairTarget == null)
            {
                return false;
            }

            if (MathF.Abs(currentSpeed) > 0.05f)
            {
                CancelRepair();
                result = new RepairResult(false, -1, 0f, _repairKits, RepairFailReason.ShipMoving);
                return false;
            }

            if (!IsAttached(_repairTarget)
                || _repairTarget.Value.Integrity <= 0f
                || _repairTarget.Value.Integrity >= _repairTarget.Value.MaxIntegrity - 0.0001f)
            {
                CancelRepair();
                result = new RepairResult(false, -1, 0f, _repairKits, RepairFailReason.NoMalfunctioningModule);
                return false;
            }

            if (_repairKits < _repairKitCost)
            {
                CancelRepair();
                result = new RepairResult(false, -1, 0f, _repairKits, RepairFailReason.NoSpareParts);
                return false;
            }

            if (deltaTime == 0f)
            {
                return false;
            }

            _repairRemainingSeconds = MathF.Max(0f, _repairRemainingSeconds - deltaTime);
            if (_repairRemainingSeconds > 0f)
            {
                return false;
            }

            DLNode<ShipModuleState> target = _repairTarget;
            int cost = _repairKitCost;
            CancelRepair();

            _repairKits -= cost;
            target.Value.Integrity = target.Value.MaxIntegrity;
            target.Value.RemainingCriticalSeconds = target.Value.BaseCriticalSeconds;
            target.Value.IsCriticalLost = false;

            ModuleRepaired?.Invoke(target);
            result = new RepairResult(
                true,
                target.Value.ModuleId,
                target.Value.MaxIntegrity,
                _repairKits,
                RepairFailReason.None);
            return true;
        }

        private DLNode<ShipModuleState> FindMostDamagedAttachedModule()
        {
            DLNode<ShipModuleState> target = null;
            float lowestRatio = 1f;
            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                ref readonly ShipModuleState state = ref n.Value;
                if (state.Integrity <= 0f || state.Integrity >= state.MaxIntegrity - 0.0001f)
                {
                    continue;
                }

                float ratio = state.IntegrityRatio;
                if (target == null || ratio < lowestRatio)
                {
                    target = n;
                    lowestRatio = ratio;
                }
            }

            return target;
        }

        private bool IsAttached(DLNode<ShipModuleState> node)
        {
            if (node == null || !node.IsLinked)
            {
                return false;
            }

            for (DLNode<ShipModuleState> n = _attached.Head; n != null; n = n.Next)
            {
                if (ReferenceEquals(n, node))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// İstasyonda onarım gerekiyor mu: vagon arızalıysa, kokpit ise en ufak hasarda bile. Kokpit canı bitse de
        /// onarılabilir. O(1), 0 GC.
        /// </summary>
        public bool NeedsStationRepair(DLNode<ShipModuleState> node)
            => node != null && (ReferenceEquals(node, _attached.Head)
                ? node.Value.Integrity < node.Value.MaxIntegrity - 0.0001f
                : node.Value.HealthStage == ModuleHealthStage.Malfunctioning);

        /// <summary>
        /// Onarım gereken (<see cref="NeedsStationRepair"/>) tek bir bağlı vagonu veya kokpiti
        /// yedek parça harcamadan tam bütünlüğüne (<c>MaxIntegrity</c>) onarır. O(n), 0 GC.
        /// </summary>
        public bool RepairModuleFull(DLNode<ShipModuleState> node)
        {
            if (!NeedsStationRepair(node))
            {
                return false;
            }

            DLNode<ShipModuleState> current = _attached.Head;
            while (current != null && !ReferenceEquals(current, node))
            {
                current = current.Next;
            }

            if (current == null)
            {
                return false;
            }

            if (ReferenceEquals(node, _repairTarget))
            {
                CancelRepair();
            }

            node.Value.Integrity = node.Value.MaxIntegrity;
            node.Value.RemainingCriticalSeconds = node.Value.BaseCriticalSeconds;
            node.Value.IsCriticalLost = false;
            ModuleRepaired?.Invoke(node);
            return true;
        }

        /// <summary>
        /// Tehlikeli/Kestirme rotada içeriği istasyona yanaşana kadar gizli (<c>IsUninspectedDerelict == true</c>)
        /// ancak üzerine gelindiğinde tek kelimelik zayıf telemetri ipucu (<see cref="DerelictHintKind"/>) taşıyan
        /// sahipsiz bir enkaz vagonunu boş bir slota bırakır; oyuncu geri dönüp <c>Concat</c> ile çekebilir. O(S).
        /// </summary>
        public DLNode<ShipModuleState> SpawnDerelictWagon(
            in ModuleSpec spec,
            FlightVector2 position,
            float headingRadians,
            DerelictRevealOutcome hiddenOutcome,
            DerelictHintKind telemetryHint = DerelictHintKind.None)
        {
            int freeSlot = FindFirstEmptySlotIndex();
            if (freeSlot < 0)
            {
                return null;
            }

            DerelictHintKind resolvedHint = telemetryHint != DerelictHintKind.None
                ? telemetryHint
                : ResolveDerelictHint(hiddenOutcome);

            var state = new ShipModuleState
            {
                ModuleId = _nextModuleId++,
                DefinitionId = spec.DefinitionId,
                Kind = spec.Kind,
                Mass = spec.Mass,
                CargoCapacity = spec.CargoCapacity,
                TurretAmmo = spec.TurretAmmo,
                MalfunctionRatio = _malfunctionRatio,
                CurrentLoad = 0,
                Integrity = spec.MaxIntegrity * (_salvage.HealthPercent / 100f),
                MaxIntegrity = spec.MaxIntegrity,
                FuelCapacity = spec.FuelCapacity,
                BaseDecaySeconds = spec.BaseDecaySeconds,
                RemainingDecaySeconds = spec.BaseDecaySeconds,
                CryoCoolingFactor = spec.CryoCoolingFactor,
                ExtraThrust = spec.ExtraThrust,
                MaxSpeedBonus = spec.MaxSpeedBonus,
                FuelBurnMultiplier = spec.FuelBurnMultiplier,
                SpareParts = spec.SpareParts,
                CryoExplosionSplashDamage = spec.CryoExplosionSplashDamage,
                BaseCriticalSeconds = spec.CriticalCountdownSeconds,
                RemainingCriticalSeconds = spec.CriticalCountdownSeconds,
                IsUninspectedDerelict = true,
                DerelictHint = resolvedHint,
                HiddenDerelictOutcome = hiddenOutcome,
                RevealedDerelictOutcome = DerelictRevealOutcome.None,
                Spacing = spec.Spacing,
                CorridorDistance = 0f,
                Position = position,
                Velocity = FlightVector2.Zero,
                HeadingRadians = headingRadians,
            };

            _detachedSlots[freeSlot].CooldownRemaining = 0f;
            _detachedSlots[freeSlot].IsDerelict = true;
            return _detachedSlots[freeSlot].List.AddLast(state);
        }

        /// <summary>
        /// İstasyona yanaşıldığında (<c>IsDocked</c>) bağlı gizli enkaz vagonlarının içeriğini açığa çıkarır. O(n), 0 GC.
        /// </summary>
        public int InspectDerelictsOnDock()
        {
            int revealedCount = 0;
            for (DLNode<ShipModuleState> n = _attached.Head.Next; n != null; n = n.Next)
            {
                if (!n.Value.IsUninspectedDerelict)
                {
                    continue;
                }

                DerelictRevealOutcome outcome = n.Value.HiddenDerelictOutcome;
                n.Value.IsUninspectedDerelict = false;
                n.Value.RevealedDerelictOutcome = outcome;

                // Dolu içerikli enkaz: vagon yüklü sayılır, sayaçlar işlemeye başlar.
                if (outcome == DerelictRevealOutcome.IntactBioCargo
                    || outcome == DerelictRevealOutcome.SpoiledBioCargo
                    || outcome == DerelictRevealOutcome.SurvivingPassengers)
                {
                    n.Value.CurrentLoad = n.Value.CargoCapacity;
                }

                switch (outcome)
                {
                    case DerelictRevealOutcome.IntactBioCargo:
                        n.Value.RemainingDecaySeconds = MathF.Max(n.Value.RemainingDecaySeconds, n.Value.BaseDecaySeconds);
                        break;
                    case DerelictRevealOutcome.SpoiledBioCargo:
                        n.Value.RemainingDecaySeconds = 0f;
                        break;
                    case DerelictRevealOutcome.SurvivingPassengers:
                        n.Value.IsCriticalLost = false;
                        break;
                    case DerelictRevealOutcome.SparePartsFreight:
                        _repairKits = Math.Min(KitLimit, _repairKits + _salvage.RepairKits);
                        break;
                }

                revealedCount++;
                DerelictInspected?.Invoke(n);
            }

            return revealedCount;
        }

        /// <summary>
        /// Aktif kopuk/enkaz slot indekslerini dahili slot sırasına göre değil, koridor eksenindeki
        /// önden arkaya fiziksel tren sırasına (ana kuyruğa en yakın öndeki parçadan en arkadakine)
        /// göre sıralayıp <paramref name="destination"/> dizisine yazar. O(S²), 0 GC.
        /// </summary>
        public int GetOrderedDetachedSlotIndices(int[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int activeCount = SortActiveDetachedSlotsDescending();
            int toCopy = activeCount < destination.Length ? activeCount : destination.Length;
            for (int i = 0; i < toCopy; i++)
            {
                destination[i] = _telemetrySlotOrderBuffer[i];
            }

            return toCopy;
        }

        /// <summary>
        /// Üst HUD parçalı vagon telemetri çubuğunu kesin tren sırasıyla doldurur:
        /// 1) Önce bağlı tüm vagonlar tam <c>Head → Tail</c> sırasıyla,
        /// 2) Ardından trenden kopan parçalar koridor eksenindeki önden arkaya fiziksel sırasıyla.
        /// Yan şeritte duran, henüz bağlanmamış enkaz listeye girmez.
        /// O(n + S²), 0 GC.
        /// </summary>
        public int FillTelemetryOrder(WagonTelemetryEntry[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            int written = 0;
            int capacity = destination.Length;

            for (DLNode<ShipModuleState> n = _attached.Head; n != null && written < capacity; n = n.Next)
            {
                destination[written++] = new WagonTelemetryEntry(
                    n.Value.ModuleId,
                    n.Value.Kind,
                    n.Value.HealthStage,
                    n.Value.IntegrityRatio,
                    isDetached: false,
                    isUninspectedDerelict: n.Value.IsUninspectedDerelict,
                    detachedSlotIndex: -1,
                    derelictHint: n.Value.DerelictHint);
            }

            if (written >= capacity)
            {
                return written;
            }

            int activeSlots = SortActiveDetachedSlotsDescending();
            for (int i = 0; i < activeSlots && written < capacity; i++)
            {
                int slotIndex = _telemetrySlotOrderBuffer[i];
                if (IsDetachedSegmentDerelict(slotIndex))
                {
                    continue;
                }

                for (DLNode<ShipModuleState> n = _detachedSlots[slotIndex].List.Head; n != null && written < capacity; n = n.Next)
                {
                    destination[written++] = new WagonTelemetryEntry(
                        n.Value.ModuleId,
                        n.Value.Kind,
                        n.Value.HealthStage,
                        n.Value.IntegrityRatio,
                        isDetached: true,
                        isUninspectedDerelict: n.Value.IsUninspectedDerelict,
                        detachedSlotIndex: slotIndex,
                        derelictHint: n.Value.DerelictHint);
                }
            }

            return written;
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static DerelictHintKind ResolveDerelictHint(DerelictRevealOutcome outcome) => outcome switch
        {
            DerelictRevealOutcome.IntactBioCargo => DerelictHintKind.CoolingLeak,
            DerelictRevealOutcome.SpoiledBioCargo => DerelictHintKind.CoolingLeak,
            DerelictRevealOutcome.SurvivingPassengers => DerelictHintKind.FaintLifeSign,
            DerelictRevealOutcome.SparePartsFreight => DerelictHintKind.HeavyMetal,
            _ => DerelictHintKind.None,
        };

        private int SortActiveDetachedSlotsDescending()
        {
            FlightVector2 hullForward = _attached.Head.Value.Forward;
            int activeCount = 0;

            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (_detachedSlots[i].List.IsEmpty)
                {
                    continue;
                }

                FlightVector2 headPos = _detachedSlots[i].List.Head.Value.Position;
                float proj = (headPos.X * hullForward.X) + (headPos.Z * hullForward.Z);
                _telemetrySlotOrderBuffer[activeCount] = i;
                _telemetrySlotProjBuffer[activeCount] = proj;
                activeCount++;
            }

            // S <= 8 sabit kopuk slot üzerinde Insertion Sort (sıfır hazır API, 0 GC)
            for (int i = 1; i < activeCount; i++)
            {
                int keySlot = _telemetrySlotOrderBuffer[i];
                float keyProj = _telemetrySlotProjBuffer[i];
                int j = i - 1;

                while (j >= 0 && _telemetrySlotProjBuffer[j] < keyProj)
                {
                    _telemetrySlotOrderBuffer[j + 1] = _telemetrySlotOrderBuffer[j];
                    _telemetrySlotProjBuffer[j + 1] = _telemetrySlotProjBuffer[j];
                    j--;
                }

                _telemetrySlotOrderBuffer[j + 1] = keySlot;
                _telemetrySlotProjBuffer[j + 1] = keyProj;
            }

            return activeCount;
        }

        private int FindSlotIndexByHead(DLNode<ShipModuleState> head)
        {
            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (ReferenceEquals(_detachedSlots[i].List.Head, head))
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindFirstOccupiedSlotIndex()
        {
            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (!_detachedSlots[i].List.IsEmpty)
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindFirstEmptySlotIndex()
        {
            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                if (_detachedSlots[i].List.IsEmpty)
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindBestRecoupleSlotIndex(bool onlyFitting)
        {
            FlightVector2 tailPos = _attached.Tail.Value.Position;
            float maxDistSq = _recoupleDistance * _recoupleDistance;
            int bestIndex = -1;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < _detachedSlots.Length; i++)
            {
                ref readonly DetachedSegmentSlot slot = ref _detachedSlots[i];
                if (slot.List.IsEmpty || slot.CooldownRemaining > 0f)
                {
                    continue;
                }

                if (onlyFitting && _attached.Count + slot.List.Count > WagonLimit)
                {
                    continue;
                }

                FlightVector2 headPos = slot.List.Head.Value.Position;
                float dx = tailPos.X - headPos.X;
                float dz = tailPos.Z - headPos.Z;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq <= maxDistSq && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private void ApplySplashToDetachedHead(DLNode<ShipModuleState> detachedHead, float splash)
        {
            ModuleHealthStage oldStage = detachedHead.Value.HealthStage;
            detachedHead.Value.Integrity = MathF.Max(0f, detachedHead.Value.Integrity - splash);
            ModuleHealthStage newStage = detachedHead.Value.HealthStage;

            if (oldStage == ModuleHealthStage.Active && newStage == ModuleHealthStage.Malfunctioning)
            {
                detachedHead.Value.RemainingCriticalSeconds = detachedHead.Value.BaseCriticalSeconds;
                ModuleMalfunctioned?.Invoke(detachedHead);
            }
        }

        private int TickDecayInList(DLNode<ShipModuleState> startNode, float deltaTime)
        {
            int spoiled = 0;
            for (DLNode<ShipModuleState> n = startNode; n != null; n = n.Next)
            {
                if (n.Value.IsUninspectedDerelict || !n.Value.HasPayload)
                {
                    continue;
                }

                ModuleHealthStage stage = n.Value.HealthStage;

                if (n.Value.HasDecayTimer && !n.Value.IsSpoiled)
                {
                    // Arızalı BioCargo kriyo koruması olmadan hızlanarak bozulur
                    float rate = stage == ModuleHealthStage.Malfunctioning
                        ? FaultyDecayRate
                        : GetBioCargoDecayRateMultiplier(n);
                    float nextRemaining = MathF.Max(0f, n.Value.RemainingDecaySeconds - (deltaTime * rate));
                    n.Value.RemainingDecaySeconds = nextRemaining;

                    if (nextRemaining <= 0f)
                    {
                        spoiled++;
                        BioCargoSpoiled?.Invoke(n);
                    }
                }

                if (stage == ModuleHealthStage.Malfunctioning && n.Value.HasCriticalCountdown && !n.Value.IsCriticalLost)
                {
                    n.Value.RemainingCriticalSeconds = MathF.Max(0f, n.Value.RemainingCriticalSeconds - deltaTime);
                    if (n.Value.RemainingCriticalSeconds <= 0f)
                    {
                        n.Value.IsCriticalLost = true;
                        if (n.Value.HasDecayTimer && !n.Value.IsSpoiled)
                        {
                            n.Value.RemainingDecaySeconds = 0f;
                            spoiled++;
                            BioCargoSpoiled?.Invoke(n);
                        }

                        ModuleCriticalLoss?.Invoke(n);
                    }
                }
            }

            return spoiled;
        }

        private ShipModuleState CreateTrailingState(int moduleId, in ModuleSpec spec, in ShipModuleState previous)
        {
            FlightVector2 prevForward = previous.Forward;
            return new ShipModuleState
            {
                ModuleId = moduleId,
                DefinitionId = spec.DefinitionId,
                Kind = spec.Kind,
                Mass = spec.Mass,
                CargoCapacity = spec.CargoCapacity,
                TurretAmmo = spec.TurretAmmo,
                MalfunctionRatio = _malfunctionRatio,
                CurrentLoad = 0,
                Integrity = spec.MaxIntegrity,
                MaxIntegrity = spec.MaxIntegrity,
                FuelCapacity = spec.FuelCapacity,
                BaseDecaySeconds = spec.BaseDecaySeconds,
                RemainingDecaySeconds = spec.BaseDecaySeconds,
                CryoCoolingFactor = spec.CryoCoolingFactor,
                ExtraThrust = spec.ExtraThrust,
                MaxSpeedBonus = spec.MaxSpeedBonus,
                FuelBurnMultiplier = spec.FuelBurnMultiplier,
                SpareParts = spec.SpareParts,
                CryoExplosionSplashDamage = spec.CryoExplosionSplashDamage,
                BaseCriticalSeconds = spec.CriticalCountdownSeconds,
                RemainingCriticalSeconds = spec.CriticalCountdownSeconds,
                Spacing = spec.Spacing,
                CorridorDistance = previous.CorridorDistance - spec.Spacing,
                Position = new FlightVector2(
                    previous.Position.X - (prevForward.X * spec.Spacing),
                    previous.Position.Z - (prevForward.Z * spec.Spacing)),
                Velocity = FlightVector2.Zero,
                HeadingRadians = previous.HeadingRadians,
            };
        }

        /// <summary>Başlangıç veya araya ekleme sonrası tüm takipçi vagonları <c>Prev</c> arkasında hizalar. O(n), 0 GC.</summary>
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
