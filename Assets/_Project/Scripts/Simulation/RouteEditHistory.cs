using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Yıldız haritası rota düzenleme hamlesi için Command deseni sözleşmesi. Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public interface INavigationCommand
    {
        /// <summary>Komutu uygular (Do / Redo).</summary>
        void Execute();

        /// <summary>Komutun etkisini geri alır (Undo).</summary>
        void Undo();
    }

    /// <summary>
    /// Rota planına belirtilen hat üzerinden yeni bir durak ekleyen komut. Katman: <c>Game.Simulation</c>.
    /// <c>Execute</c> O(E), <c>Undo</c> O(1), kapasite içinde 0 GC.
    /// </summary>
    public sealed class AddStopCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private readonly int _edgeId;

        public AddStopCommand(RoutePlan plan, int edgeId)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _edgeId = edgeId;
        }

        public void Execute() => _plan.AddStop(_edgeId);

        public void Undo() => _plan.RemoveLastStop(out _, out _);
    }

    /// <summary>
    /// Rota planındaki son durağı çıkaran komut; <c>Undo</c> sırasında aynı hat üzerinden durağı geri ekler.
    /// Katman: <c>Game.Simulation</c>. <c>Execute</c> O(1), <c>Undo</c> O(E), 0 GC.
    /// </summary>
    public sealed class RemoveLastStopCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private int _removedEdgeId;
        private bool _hasRemoved;

        public RemoveLastStopCommand(RoutePlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
        }

        public void Execute()
        {
            if (!_plan.RemoveLastStop(out int edgeId, out _))
            {
                throw new InvalidOperationException("Çıkarılacak durak yok (yalnızca başlangıç durağı mevcut).");
            }

            _removedEdgeId = edgeId;
            _hasRemoved = true;
        }

        public void Undo()
        {
            if (!_hasRemoved)
            {
                throw new InvalidOperationException("Komut henüz çalıştırılmadı.");
            }

            _plan.AddStop(_removedEdgeId);
        }
    }

    /// <summary>
    /// Rotadaki son durağı tek hamlede başka bir hatla değiştiren komut (tek Undo adımı).
    /// Katman: <c>Game.Simulation</c>. <c>Execute</c> / <c>Undo</c> O(E), 0 GC.
    /// </summary>
    public sealed class ReplaceLastStopCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private readonly int _newEdgeId;
        private int _previousEdgeId;
        private bool _hasExecuted;

        public ReplaceLastStopCommand(RoutePlan plan, int newEdgeId)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _newEdgeId = newEdgeId;
        }

        public void Execute()
        {
            if (!_plan.RemoveLastStop(out _previousEdgeId, out _))
            {
                throw new InvalidOperationException("Değiştirilecek durak yok.");
            }

            try
            {
                _plan.AddStop(_newEdgeId);
            }
            catch
            {
                _plan.AddStop(_previousEdgeId);
                throw;
            }

            _hasExecuted = true;
        }

        public void Undo()
        {
            if (!_hasExecuted)
            {
                throw new InvalidOperationException("Komut henüz çalıştırılmadı.");
            }

            _plan.RemoveLastStop(out _, out _);
            _plan.AddStop(_previousEdgeId);
        }
    }

    /// <summary>
    /// Seçili bir etaptaki hattı güvenli/kestirme alternatifiyle değiştiren komut.
    /// Katman: <c>Game.Simulation</c>. <c>Execute</c> / <c>Undo</c> O(E), 0 GC.
    /// </summary>
    public sealed class SwitchRouteEdgeCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private readonly int _legIndex;
        private readonly int _newEdgeId;
        private int _previousEdgeId;
        private bool _hasExecuted;

        public SwitchRouteEdgeCommand(RoutePlan plan, int legIndex, int newEdgeId)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _legIndex = legIndex;
            _newEdgeId = newEdgeId;
        }

        public void Execute()
        {
            _plan.SetLegEdge(_legIndex, _newEdgeId, out _previousEdgeId);
            _hasExecuted = true;
        }

        public void Undo()
        {
            if (!_hasExecuted)
            {
                throw new InvalidOperationException("Komut henüz çalıştırılmadı.");
            }

            _plan.SetLegEdge(_legIndex, _previousEdgeId, out _);
        }
    }

    /// <summary>
    /// Rota planındaki tüm durakları tek hamlede temizler; <c>Undo</c> sırasında önceki rotayı birebir geri getirir.
    /// Yalnızca istasyonda (<see cref="RoutePlan.IsDocked"/>) çalışır. Katman: <c>Game.Simulation</c>.
    /// <c>Execute</c> O(L), <c>Undo</c> O(L · E), çalıştırma ve geri almada 0 GC.
    /// </summary>
    public sealed class ClearRouteCommand : INavigationCommand
    {
        private readonly RoutePlan _plan;
        private readonly int[] _previousEdgeIds;

        public ClearRouteCommand(RoutePlan plan)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _previousEdgeIds = new int[plan.EdgeCount];
            plan.CopyEdgesTo(_previousEdgeIds);
        }

        public void Execute()
        {
            if (!_plan.IsDocked)
            {
                throw new InvalidOperationException("Sefer sırasında rota temizlenemez; yalnızca istasyonda (IsDocked) değiştirilebilir.");
            }

            while (_plan.RemoveLastStop(out _, out _))
            {
            }
        }

        public void Undo()
        {
            if (!_plan.IsDocked)
            {
                throw new InvalidOperationException("Sefer sırasında rota düzenlenemez; yalnızca istasyonda (IsDocked) değiştirilebilir.");
            }

            while (_plan.RemoveLastStop(out _, out _))
            {
            }

            for (int i = 0; i < _previousEdgeIds.Length; i++)
            {
                _plan.AddStop(_previousEdgeIds[i]);
            }
        }
    }

    /// <summary>
    /// İki <see cref="ArrayStack{T}"/> yığını ile çalışan rota düzenleme Undo/Redo geçmişi (<c>Ctrl+Z</c> / <c>Ctrl+Y</c>).
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık:
    /// <list type="bullet">
    /// <item><c>Do</c>: amortize O(1) (+ <c>_redo.Clear()</c> O(r), r = temizlenen redo sayısı).</item>
    /// <item><c>Undo</c> / <c>Redo</c>: O(1) yığın işlemi + komut maliyeti, 0 GC.</item>
    /// <item><c>Clear</c>: O(n).</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class RouteEditHistory
    {
        private readonly ArrayStack<INavigationCommand> _undo;
        private readonly ArrayStack<INavigationCommand> _redo;

        /// <summary>Geçmiş durumu (Do/Undo/Redo/Clear) değiştiğinde tetiklenir.</summary>
        public event Action HistoryChanged;

        public RouteEditHistory(int initialCapacity = 64)
        {
            _undo = new ArrayStack<INavigationCommand>(initialCapacity);
            _redo = new ArrayStack<INavigationCommand>(initialCapacity);
        }

        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;
        public bool CanUndo => !_undo.IsEmpty;
        public bool CanRedo => !_redo.IsEmpty;

        /// <summary>
        /// Yeni bir navigasyon komutunu uygular, <c>_undo</c> yığınına iter ve yeni bir dal başladığı için
        /// <c>_redo</c> yığınını temizler. Amortize O(1) (+ redo temizliği).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="command"/> null ise.</exception>
        public void Do(INavigationCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            command.Execute();
            _undo.Push(command);
            _redo.Clear();
            HistoryChanged?.Invoke();
        }

        /// <summary>Son uygulanan komutu geri alır ve <c>_redo</c> yığınına taşır. O(1) yığın işlemi, 0 GC.</summary>
        public bool Undo()
        {
            if (!_undo.TryPop(out INavigationCommand cmd))
            {
                return false;
            }

            cmd.Undo();
            _redo.Push(cmd);
            HistoryChanged?.Invoke();
            return true;
        }

        /// <summary>Son geri alınan komutu yeniden uygular ve <c>_undo</c> yığınına taşır. O(1) yığın işlemi, 0 GC.</summary>
        public bool Redo()
        {
            if (!_redo.TryPop(out INavigationCommand cmd))
            {
                return false;
            }

            cmd.Execute();
            _undo.Push(cmd);
            HistoryChanged?.Invoke();
            return true;
        }

        /// <summary>Tüm Undo ve Redo geçmişini temizler (referanslar sıfırlanır). O(n).</summary>
        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
            HistoryChanged?.Invoke();
        }
    }
}
