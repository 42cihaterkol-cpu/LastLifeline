using NUnit.Framework;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Satış, hurda ve yük bırakma onayı: iki tıklama, süre sınırı, yüklü vagonda soru.
    /// </summary>
    public class ConfirmTimerTests
    {
        private const int Wagon = 3;

        [TestCase(ConfirmKind.Sell)]
        [TestCase(ConfirmKind.Scrap)]
        public void EmptyWagon_NeedsTwoClicks(ConfirmKind kind)
        {
            var timer = new ConfirmTimer();
            Assert.That(timer.PressTrade(Wagon, kind, false, 10f), Is.EqualTo(ConfirmStep.Wait));
            Assert.That(timer.IsArmed(Wagon, kind), Is.True);
            Assert.That(timer.PressTrade(Wagon, kind, false, 11f), Is.EqualTo(ConfirmStep.Execute));
            Assert.That(timer.IsWaiting, Is.False);
        }

        [TestCase(ConfirmKind.Sell)]
        [TestCase(ConfirmKind.Scrap)]
        public void LoadedWagon_IsAlwaysAsked(ConfirmKind kind)
        {
            var timer = new ConfirmTimer();
            Assert.That(timer.PressTrade(Wagon, kind, true, 10f), Is.EqualTo(ConfirmStep.Ask));
            Assert.That(timer.PressTrade(Wagon, kind, true, 11f), Is.EqualTo(ConfirmStep.Ask));

            timer.PressTrade(Wagon, kind, false, 12f);
            Assert.That(timer.PressTrade(Wagon, kind, true, 13f), Is.EqualTo(ConfirmStep.Ask));
            Assert.That(timer.IsWaiting, Is.False);
        }

        [Test]
        public void SellAndScrap_DoNotConfirmEachOther()
        {
            var timer = new ConfirmTimer();
            timer.PressTrade(Wagon, ConfirmKind.Sell, false, 10f);
            Assert.That(timer.PressTrade(Wagon, ConfirmKind.Scrap, false, 11f), Is.EqualTo(ConfirmStep.Wait));
            Assert.That(timer.IsArmed(Wagon, ConfirmKind.Sell), Is.False);
            Assert.That(timer.IsArmed(Wagon, ConfirmKind.Scrap), Is.True);
        }

        [Test]
        public void AnotherWagon_StartsOver()
        {
            var timer = new ConfirmTimer();
            timer.PressTrade(Wagon, ConfirmKind.Sell, false, 10f);
            Assert.That(timer.PressTrade(Wagon + 1, ConfirmKind.Sell, false, 11f), Is.EqualTo(ConfirmStep.Wait));
            Assert.That(timer.PressTrade(Wagon, ConfirmKind.Sell, false, 12f), Is.EqualTo(ConfirmStep.Wait));
        }

        [Test]
        public void Confirmation_ExpiresAfterFourSeconds()
        {
            var timer = new ConfirmTimer();
            Assert.That(timer.HasExpired(100f), Is.False);
            timer.PressTrade(Wagon, ConfirmKind.Sell, false, 10f);
            Assert.That(ConfirmTimer.Seconds, Is.EqualTo(4f));
            Assert.That(timer.HasExpired(14f), Is.False);
            Assert.That(timer.HasExpired(14.1f), Is.True);

            timer.Clear();
            Assert.That(timer.HasExpired(100f), Is.False);
            Assert.That(timer.PressTrade(Wagon, ConfirmKind.Sell, false, 101f), Is.EqualTo(ConfirmStep.Wait));
        }

        [Test]
        public void DroppingCargo_NeedsTwoClicks()
        {
            var timer = new ConfirmTimer();
            Assert.That(timer.Press(Wagon, ConfirmKind.Drop, 10f), Is.EqualTo(ConfirmStep.Wait));
            Assert.That(timer.IsArmed(Wagon, ConfirmKind.Sell), Is.False);
            Assert.That(timer.Press(Wagon, ConfirmKind.Drop, 11f), Is.EqualTo(ConfirmStep.Execute));
        }
    }
}
