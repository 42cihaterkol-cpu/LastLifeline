using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="TelegraphDisplay"/>: mesaj süresi, gizli ekranda bekleme, teslimat
    /// tutarı, geri sarma ve Zero-GC.
    /// </summary>
    public class TelegraphDisplayTests
    {
        private static RadioSignal Signal(
            TelegraphKind kind, int argument = 0, int station = 0, SignalPriority priority = SignalPriority.Trade)
            => new RadioSignal(1, priority, station, TelegraphCode.Encode(kind, argument), 0f);

        [Test]
        public void Message_StaysFourSeconds()
        {
            var display = new TelegraphDisplay();
            Assert.That(display.IsVisible, Is.False);
            display.Show(Signal(TelegraphKind.Raider, priority: SignalPriority.Hazard));
            Assert.That(display.Priority, Is.EqualTo(SignalPriority.Hazard));

            display.Tick(true, 3.9f);
            Assert.That(display.IsVisible, Is.True);
            display.Tick(true, 0.2f);
            Assert.That(display.IsVisible, Is.False);
        }

        [Test]
        public void Message_WaitsWhileItsScreenIsHidden()
        {
            var display = new TelegraphDisplay();
            display.Show(Signal(TelegraphKind.Raider));
            display.Tick(false, 60f);
            Assert.That(display.IsVisible, Is.True);
            display.Tick(true, 4f);
            Assert.That(display.IsVisible, Is.False);
        }

        [Test]
        public void NewMessage_ReplacesTheOldOne_AndRestartsTheTime()
        {
            var display = new TelegraphDisplay();
            display.Show(Signal(TelegraphKind.Delivery, 250, 3));
            display.Tick(true, 3.5f);
            display.Show(Signal(TelegraphKind.StormEnded));
            display.Tick(true, 3.5f);
            Assert.That(display.IsVisible, Is.True);
            Assert.That(display.TryTakeDelivery(out _, out _), Is.False, "eski teslimatın tutarı kalmamalı");
        }

        [Test]
        public void DeliveryAmount_IsGivenOnce()
        {
            var display = new TelegraphDisplay();
            display.Show(Signal(TelegraphKind.Delivery, 250, 3));
            Assert.That(display.TryTakeDelivery(out int station, out int pay), Is.True);
            Assert.That(station, Is.EqualTo(3));
            Assert.That(pay, Is.EqualTo(250));
            Assert.That(display.TryTakeDelivery(out _, out _), Is.False);
        }

        [Test]
        public void Rewind_HidesTheMessage_AndRemembersWhereItWentBackTo()
        {
            var display = new TelegraphDisplay();
            display.Show(Signal(TelegraphKind.Raider));
            display.BeginRewind(50f);
            Assert.That(display.IsVisible, Is.False);
            Assert.That(display.RewoundTo(7.5f), Is.EqualTo(42.5f));

            display.Show(Signal(TelegraphKind.Raider));
            Assert.That(display.IsVisible, Is.True, "yeniden yaşanan olay yeniden duyurulur");
        }

        [Test]
        public void WholeMessage_DoesNotAllocate()
        {
            var display = new TelegraphDisplay();
            RadioSignal signal = Signal(TelegraphKind.Delivery, 250, 3);
            TestDelegate message = () =>
            {
                display.Show(in signal);
                display.TryTakeDelivery(out _, out _);
                display.Tick(true, 1f);
                display.BeginRewind(10f);
            };

            message();
            Assert.That(message, Is.Not.AllocatingGCMemory());
        }
    }
}
