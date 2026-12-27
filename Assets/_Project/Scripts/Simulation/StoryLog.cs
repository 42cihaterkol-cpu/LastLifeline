using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Enkaz kayıtlarının sırası: istasyona ulaşan her enkaz sıradaki kaydı getirir. Aynı anda birden çok enkaz ulaşırsa
    /// kayıtlar <see cref="RingQueue{T}"/> içinde bekler ve oyuncu kapattıkça art arda okunur; hepsi okununca yenisi
    /// gelmez. Yazıları bilmez. Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>Tüm işlemler O(1), 0 GC. Alan O(kayıt sayısı), kurucuda ayrılır.</para>
    /// </summary>
    public sealed class StoryLog
    {
        private readonly RingQueue<DerelictRevealOutcome> _waiting;

        /// <param name="total">Kayıt sayısı.</param>
        /// <exception cref="ArgumentOutOfRangeException">Sayı negatifse.</exception>
        public StoryLog(int total)
        {
            if (total < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(total), total, "Kayıt sayısı negatif olamaz.");
            }

            Total = total;
            _waiting = new RingQueue<DerelictRevealOutcome>(total);
        }

        public int Total { get; }

        /// <summary>Şimdiye kadar gelen kayıt sayısı; okunmayı bekleyenler dahildir.</summary>
        public int Found { get; private set; }

        /// <summary>Okunmayı bekleyen kayıt var mı.</summary>
        public bool HasNote => _waiting.Count > 0;

        /// <summary>Okunan kaydın sırası (0'dan başlar); bekleyen kayıt yoksa <c>-1</c>.</summary>
        public int Current => HasNote ? Found - _waiting.Count : -1;

        /// <summary>Okunan kaydın çıktığı enkazın içeriği.</summary>
        public DerelictRevealOutcome Source => _waiting.TryPeek(out DerelictRevealOutcome source) ? source : DerelictRevealOutcome.None;

        /// <summary>Enkaz istasyona ulaştı: sıradaki kaydı okunacaklara ekler.</summary>
        /// <param name="source">Enkazın istasyonda açılan içeriği.</param>
        /// <returns>Yeni kayıt kalmadıysa <c>false</c>; hiçbir şey değişmez.</returns>
        public bool Deliver(DerelictRevealOutcome source)
        {
            if (Found >= Total)
            {
                return false;
            }

            Found++;
            _waiting.Enqueue(source);
            return true;
        }

        /// <summary>Oyuncu kaydı kapattı; varsa sıradaki kayda geçer.</summary>
        /// <returns>Okunacak başka kayıt varsa <c>true</c>.</returns>
        public bool Close()
        {
            _waiting.TryDequeue(out _);
            return HasNote;
        }
    }
}
