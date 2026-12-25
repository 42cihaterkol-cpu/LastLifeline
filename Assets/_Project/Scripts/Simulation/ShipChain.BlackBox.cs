using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Vagon zincirinin kara kutu görüntüsünü alma ve geri yükleme kısmı (<see cref="BlackBoxRecorder"/>).
    /// Bellek: geri yüklemede patlamış vagonlar için hazır düğümler zincirle birlikte bir kez ayrılır.
    /// </summary>
    public sealed partial class ShipChain
    {
        private readonly DLNode<ShipModuleState>[] _spareNodes = CreateSpareNodes();
        private readonly DLNode<ShipModuleState>[] _liveNodes = new DLNode<ShipModuleState>[BlackBoxFrame.MaxModules];
        private int _spareCount = BlackBoxFrame.MaxModules;

        /// <summary>Bağlı veya kopuk vagonlar arasında verilen kimlik varsa <c>true</c>. O(n + S), 0 GC.</summary>
        public bool ContainsModule(int moduleId)
        {
            if (ContainsModule(_attached.Head, moduleId))
            {
                return true;
            }

            for (int s = 0; s < _detachedSlots.Length; s++)
            {
                if (ContainsModule(_detachedSlots[s].List.Head, moduleId))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Tüm bağlı ve kopuk vagonları kayda yazar. O(n + S), 0 GC.</summary>
        /// <returns>Vagonlar kayda sığmıyorsa <c>false</c>; kayıt o zaman kullanılmamalıdır.</returns>
        internal bool TryCapture(ref BlackBoxFrame frame)
        {
            Span<BlackBoxModule> modules = BlackBoxFrame.ModulesOf(ref frame);
            int count = 0;
            if (!TryCaptureList(_attached.Head, modules, ref count, BlackBoxModule.Attached, 0f, false))
            {
                return false;
            }

            for (int s = 0; s < _detachedSlots.Length; s++)
            {
                ref DetachedSegmentSlot slot = ref _detachedSlots[s];
                if (!TryCaptureList(slot.List.Head, modules, ref count, s, slot.CooldownRemaining, slot.IsDerelict))
                {
                    return false;
                }
            }

            // Envanterdeki tamir kiti sayısı, asla kopmayan kokpit kaydının (modules[0]) SpareParts alanında saklanır.
            if (count > 0)
            {
                modules[0].State.SpareParts = _repairKits;
            }

            frame.ModuleCount = count;
            return true;
        }

        /// <summary>
        /// Zinciri kayıttaki hâline getirir: kopan vagonlar yerine döner, patlayanlar yeniden belirir, kayıttan sonra
        /// gelenler çıkar. Duran vagonların düğümleri korunur; olay tetiklemez. O(n² + S), 0 GC.
        /// </summary>
        internal void Restore(ref BlackBoxFrame frame)
        {
            CancelRepair();
            int live = 0;
            CollectAndClear(_attached, ref live);
            for (int s = 0; s < _detachedSlots.Length; s++)
            {
                CollectAndClear(_detachedSlots[s].List, ref live);
                _detachedSlots[s].CooldownRemaining = 0f;
                _detachedSlots[s].IsDerelict = false;
            }

            Span<BlackBoxModule> modules = BlackBoxFrame.ModulesOf(ref frame);
            _repairKits = frame.ModuleCount > 0
                ? Math.Clamp(modules[0].State.SpareParts, 0, MaxRepairKits)
                : 0;
            for (int i = 0; i < frame.ModuleCount; i++)
            {
                ref BlackBoxModule module = ref modules[i];
                DLNode<ShipModuleState> node = TakeNode(module.State.ModuleId, live);
                node.Value = module.State;
                if (i == 0 && module.Slot == BlackBoxModule.Attached)
                {
                    node.Value.SpareParts = 0;
                }

                if (module.Slot == BlackBoxModule.Attached)
                {
                    _attached.AddLast(node);
                    continue;
                }

                ref DetachedSegmentSlot slot = ref _detachedSlots[module.Slot];
                slot.List.AddLast(node);
                slot.CooldownRemaining = module.SlotCooldown;
                slot.IsDerelict = module.SlotIsDerelict;
            }

            // Kayıtta olmayan vagonların düğümleri yedeğe döner
            for (int i = 0; i < live; i++)
            {
                if (_liveNodes[i] != null)
                {
                    RecycleNode(_liveNodes[i]);
                }

                _liveNodes[i] = null;
            }
        }

        /// <summary>Patlayan vagonun düğümünü, geri sarmada yeniden kullanmak üzere yedeğe ayırır. O(1), 0 GC.</summary>
        private void RecycleNode(DLNode<ShipModuleState> node)
        {
            if (_spareCount < _spareNodes.Length)
            {
                _spareNodes[_spareCount++] = node;
            }
        }

        private static DLNode<ShipModuleState>[] CreateSpareNodes()
        {
            var nodes = new DLNode<ShipModuleState>[BlackBoxFrame.MaxModules];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new DLNode<ShipModuleState>(default);
            }

            return nodes;
        }

        private static bool ContainsModule(DLNode<ShipModuleState> head, int moduleId)
        {
            for (DLNode<ShipModuleState> n = head; n != null; n = n.Next)
            {
                if (n.Value.ModuleId == moduleId)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryCaptureList(
            DLNode<ShipModuleState> head, Span<BlackBoxModule> modules, ref int count, int slot, float cooldown, bool derelict)
        {
            for (DLNode<ShipModuleState> n = head; n != null; n = n.Next)
            {
                if (count == modules.Length)
                {
                    return false;
                }

                ref BlackBoxModule module = ref modules[count++];
                module.State = n.Value;
                module.Slot = slot;
                module.SlotCooldown = cooldown;
                module.SlotIsDerelict = derelict;
            }

            return true;
        }

        private void CollectAndClear(DoublyLinkedList<ShipModuleState> list, ref int live)
        {
            for (DLNode<ShipModuleState> n = list.Head; n != null && live < _liveNodes.Length; n = n.Next)
            {
                _liveNodes[live++] = n;
            }

            list.Clear();
        }

        /// <summary>Vagon hâlâ sahadaysa kendi düğümünü, patladıysa yedek düğüm verir. O(n), yedek varken 0 GC.</summary>
        private DLNode<ShipModuleState> TakeNode(int moduleId, int live)
        {
            for (int i = 0; i < live; i++)
            {
                DLNode<ShipModuleState> node = _liveNodes[i];
                if (node != null && node.Value.ModuleId == moduleId)
                {
                    _liveNodes[i] = null;
                    return node;
                }
            }

            return _spareCount > 0 ? _spareNodes[--_spareCount] : new DLNode<ShipModuleState>(default);
        }
    }
}
