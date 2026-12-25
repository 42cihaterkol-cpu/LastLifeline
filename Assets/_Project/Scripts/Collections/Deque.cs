using System;
using System.Runtime.CompilerServices;

namespace Game.Collections
{
    /// <summary>
    /// Sabit kapasiteli halka tampon üzerinde iki uçlu kuyruk (deque). Dolunca büyümez: sona eklenen kayıt en eskiyi
    /// ezer. Kullanım yeri: <c>BlackBoxRecorder</c> (son 10 saniye). Katman: <c>Game.Collections</c> (saf C#).
    /// <para>
    /// Karmaşıklık: <see cref="PushBack"/>, <see cref="TryPopBack"/>, <see cref="TryPopFront"/>,
    /// <see cref="TryPeekBack"/> ve <see cref="TryPeekFront"/> O(1); <see cref="Clear"/> referans içeren tiplerde O(n),
    /// diğerlerinde O(1). Alan O(kapasite); bellek yalnızca kurucuda ayrılır, sonrası 0 GC.
    /// </para>
    /// </summary>
    /// <typeparam name="T">Eleman tipi; büyük <c>struct</c> kopyasını azaltmak için <c>in</c>/<c>out</c> ile taşınır.</typeparam>
    public sealed class Deque<T>
    {
        private readonly T[] _buffer;
        private int _head;
        private int _count;

        /// <summary>Tüm belleğini baştan ayıran boş deque oluşturur. O(capacity).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> pozitif değilse.</exception>
        public Deque(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite pozitif olmalıdır.");
            }

            _buffer = new T[capacity];
        }

        /// <summary>Kayıt sayısı. O(1).</summary>
        public int Count => _count;

        /// <summary>Değişmeyen en fazla kayıt sayısı. O(1).</summary>
        public int Capacity => _buffer.Length;

        public bool IsEmpty => _count == 0;

        /// <summary>Doluysa sıradaki <see cref="PushBack"/> en eski kaydı ezer. O(1).</summary>
        public bool IsFull => _count == _buffer.Length;

        /// <summary>Sona ekler; doluysa en eski kaydın yerine yazar. O(1), 0 GC.</summary>
        /// <returns>En eski kayıt ezildiyse <c>true</c>.</returns>
        public bool PushBack(in T item)
        {
            if (_count == _buffer.Length)
            {
                _buffer[_head] = item;
                _head = Wrap(_head + 1);
                return true;
            }

            _buffer[Wrap(_head + _count)] = item;
            _count++;
            return false;
        }

        /// <summary>En yeni kaydı çıkarır. Boşsa <c>false</c>. O(1), 0 GC.</summary>
        public bool TryPopBack(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }

            Take(Wrap(_head + _count - 1), out item);
            _count--;
            return true;
        }

        /// <summary>En eski kaydı çıkarır. Boşsa <c>false</c>. O(1), 0 GC.</summary>
        public bool TryPopFront(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }

            Take(_head, out item);
            _head = Wrap(_head + 1);
            _count--;
            return true;
        }

        /// <summary>En yeni kaydı çıkarmadan verir. O(1), 0 GC.</summary>
        public bool TryPeekBack(out T item)
        {
            item = _count > 0 ? _buffer[Wrap(_head + _count - 1)] : default;
            return _count > 0;
        }

        /// <summary>En eski kaydı çıkarmadan verir. O(1), 0 GC.</summary>
        public bool TryPeekFront(out T item)
        {
            item = _count > 0 ? _buffer[_head] : default;
            return _count > 0;
        }

        /// <summary>Tüm kayıtları siler, kapasiteyi korur. Referans içeren tiplerde O(n), diğerlerinde O(1); 0 GC.</summary>
        public void Clear()
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                Array.Clear(_buffer, 0, _buffer.Length);
            }

            _head = 0;
            _count = 0;
        }

        private void Take(int index, out T item)
        {
            item = _buffer[index];
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                _buffer[index] = default; // referansı serbest bırak
            }
        }

        // İndeks en fazla bir tur taşar; bölme yerine tek çıkarma yeter
        private int Wrap(int index) => index >= _buffer.Length ? index - _buffer.Length : index;
    }
}
