using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// <see cref="ArrayStack{T}"/> tabanlı menü ve ekran geçiş yığını (Geri / Back tuşu her zaman önceki ekrana döner).
    /// Katman: <c>Game.Simulation</c> (<c>noEngineReferences: true</c>).
    /// <para>
    /// Karmaşıklık: <c>Push</c> amortize O(1); <c>Pop</c> / <c>TryPop</c> / <c>Peek</c> / <c>TryPeek</c> O(1);
    /// <c>Clear</c> O(n). Kapasite dahilinde 0 GC.
    /// </para>
    /// </summary>
    /// <typeparam name="TScreen">Ekran kimliği (ör. enum veya ekran denetleyici tipi).</typeparam>
    public sealed class UIScreenStack<TScreen>
    {
        private readonly ArrayStack<TScreen> _stack;

        /// <summary>Yeni bir ekran yığına itildiğinde tetiklenir.</summary>
        public event Action<TScreen> ScreenPushed;

        /// <summary>Tepedeki ekran yığından çıkarıldığında tetiklenir.</summary>
        public event Action<TScreen> ScreenPopped;

        /// <summary>Aktif (en üstteki) ekran değiştiğinde yeni üst ekranla tetiklenir (yığın boşsa tetiklenmez).</summary>
        public event Action<TScreen> TopScreenChanged;

        public UIScreenStack(int initialCapacity = 8)
        {
            _stack = new ArrayStack<TScreen>(initialCapacity);
        }

        /// <summary>Yığındaki açık ekran sayısı. O(1).</summary>
        public int Count => _stack.Count;

        /// <summary>Yığın boşsa <c>true</c>. O(1).</summary>
        public bool IsEmpty => _stack.IsEmpty;

        /// <summary>Geri dönülebilecek bir önceki ekran varsa (<c>Count &gt; 1</c>) <c>true</c>. O(1).</summary>
        public bool CanGoBack => _stack.Count > 1;

        /// <summary>Yeni ekranı en üste iter. Amortize O(1), kapasite içinde 0 GC.</summary>
        public void Push(TScreen screen)
        {
            _stack.Push(screen);
            ScreenPushed?.Invoke(screen);
            TopScreenChanged?.Invoke(screen);
        }

        /// <summary>Tepedeki ekranı çıkarır ve döndürür. O(1), 0 GC.</summary>
        /// <exception cref="InvalidOperationException">Yığın boşsa.</exception>
        public TScreen Pop()
        {
            if (!TryPop(out TScreen popped))
            {
                throw new InvalidOperationException("Boş ekran yığınından Pop yapılamaz.");
            }

            return popped;
        }

        /// <summary>Tepedeki ekranı çıkarır; boşsa <c>false</c> döner. O(1), 0 GC.</summary>
        public bool TryPop(out TScreen popped)
        {
            if (!_stack.TryPop(out popped))
            {
                return false;
            }

            ScreenPopped?.Invoke(popped);
            if (_stack.TryPeek(out TScreen newTop))
            {
                TopScreenChanged?.Invoke(newTop);
            }

            return true;
        }

        /// <summary>En üstteki aktif ekranı çıkarmadan döndürür. O(1), 0 GC.</summary>
        /// <exception cref="InvalidOperationException">Yığın boşsa.</exception>
        public TScreen Peek() => _stack.Peek();

        /// <summary>En üstteki aktif ekranı çıkarmadan döndürür; boşsa <c>false</c>. O(1), 0 GC.</summary>
        public bool TryPeek(out TScreen current) => _stack.TryPeek(out current);

        /// <summary>Tüm ekranları kapatıp yığını temizler (referanslar sıfırlanır). O(n).</summary>
        public void Clear() => _stack.Clear();
    }
}
