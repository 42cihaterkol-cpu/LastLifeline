using NUnit.Framework;
using Game.Runtime;
using Game.Simulation;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Menü ekranlarının hazır yazıları: liderlik satırları, tanker ücreti, zafer
    /// kazancı ve duraklatma düğmeleri.
    /// </summary>
    public class MenuScreenTests
    {
        [TestCase(0)]
        [TestCase(5000)]
        [TestCase(Leaderboard.MaxRivalEarnings + 1)]
        public void Leaderboard_ShowsTopTen_AndThePlayersOwnRow(int earnings)
        {
            var screen = new LeaderboardScreen(new MenuWindow());
            screen.Refresh(earnings);
            var board = new Leaderboard();
            board.SetPlayerEarnings(earnings);

            Assert.That(screen.RowCount, Is.EqualTo(10));
            Assert.That(screen.PlayerRank, Is.EqualTo(board.PlayerRank));
            Assert.That(screen.StatusText, Is.EqualTo(board.Count + " kaptan"));
            for (int i = 0; i < screen.RowCount; i++)
            {
                AssertRow(screen, i, board, i);
            }

            AssertRow(screen, LeaderboardScreen.PlayerSlot, board, board.PlayerRank - 1);
            screen.GetRow(LeaderboardScreen.PlayerSlot, out _, out string captain, out string text);
            Assert.That(captain, Is.EqualTo(Leaderboard.GetName(LeaderboardEntry.PlayerId)));
            Assert.That(text, Is.EqualTo(earnings + " kr"));
        }

        [Test]
        public void Leaderboard_FollowsThePlayer_WhenReopened()
        {
            var screen = new LeaderboardScreen(new MenuWindow());
            screen.Refresh(0);
            int before = screen.PlayerRank;
            screen.Refresh(Leaderboard.MaxRivalEarnings + 1);

            Assert.That(before, Is.GreaterThan(1));
            Assert.That(screen.PlayerRank, Is.EqualTo(1));
            screen.GetRow(0, out string rank, out string captain, out _);
            Assert.That(rank, Is.EqualTo("1."));
            Assert.That(captain, Is.EqualTo(Leaderboard.GetName(LeaderboardEntry.PlayerId)));
        }

        [Test]
        public void FuelOffer_ShowsThePrice()
        {
            var screen = new FuelOfferScreen(new MenuWindow(), 500);
            Assert.That(screen.PriceText, Is.EqualTo("500 kr"));
            Assert.That(screen.AcceptText, Is.EqualTo("Evet, çağır (500 kr)"));
        }

        [Test]
        public void FuelOffer_NamesBothOptions()
        {
            var screen = new FuelOfferScreen(new MenuWindow(), 0);
            screen.SetPack(150f, 300);
            screen.SetFullTank(250f, 500);
            Assert.That(screen.PackText, Is.EqualTo("Acil paket: 150 yakıt (300 kr)"));
            Assert.That(screen.AcceptText, Is.EqualTo("Depoyu doldur: 250 yakıt (500 kr)"));
            Assert.That(screen.PriceText, Is.EqualTo("500 kr"));

            string ready = screen.AcceptText;
            screen.SetFullTank(250f, 500);
            Assert.That(screen.AcceptText, Is.SameAs(ready), "Değer aynıysa yazı yeniden kurulmaz.");
            screen.SetFullTank(100f, 200);
            Assert.That(screen.AcceptText, Is.EqualTo("Depoyu doldur: 100 yakıt (200 kr)"));
            Assert.That(screen.PriceText, Is.EqualTo("200 kr"));
        }

        [Test]
        public void Victory_ShowsTheEarnings()
        {
            var screen = new VictoryScreen(new MenuWindow());
            Assert.That(screen.EarningsText, Is.Empty);
            screen.SetEarnings(5120);
            Assert.That(screen.EarningsText, Is.EqualTo("5120 kr"));
        }

        [Test]
        public void Pause_LabelsFollowTheState()
        {
            var screen = new PauseScreen(new MenuWindow(), 10);
            var volume = new VolumeSetting(100, muted: false, step: 10);
            Assert.That(screen.AudioLabel(volume), Is.EqualTo("Ses: %100"));
            volume.Lower();
            Assert.That(screen.AudioLabel(volume), Is.EqualTo("Ses: %90"));
            Assert.That(screen.AudioLabel(volume), Is.SameAs(screen.AudioLabel(volume)), "Yazı her karede kurulmaz.");
            volume.ToggleMuted();
            Assert.That(screen.AudioLabel(volume), Is.EqualTo("Ses: Kapalı"));
        }

        /// <summary>Yıldız haritası ESC menüsünde yoktur; rota yalnızca istasyondaki ROTA düğmesinden ve M ile açılır.</summary>
        [Test]
        public void Pause_HasNoMapButton()
            => Assert.That(System.Enum.GetNames(typeof(MenuAction)), Has.None.EqualTo("OpenMap"));

        [Test]
        public void FuelOffer_ShowsTheHelp_AndForgetsItOnTheNextOffer()
        {
            var screen = new FuelOfferScreen(new MenuWindow(), 0);
            screen.SetFullTank(100f, 200);
            screen.SetBrokeHelp(60f, 35);
            Assert.That(screen.PriceText, Is.EqualTo("Kalan paran: 35 kr"));
            Assert.That(screen.AcceptText, Is.EqualTo("Yardım iste: 60 yakıt"));
            screen.SetBrokeHelp(60f, 0);
            Assert.That(screen.PriceText, Is.EqualTo("Bedava"));
            screen.SetFullTank(100f, 200);
            Assert.That(screen.AcceptText, Is.EqualTo("Depoyu doldur: 100 yakıt (200 kr)"));
        }

        private static void AssertRow(LeaderboardScreen screen, int slot, Leaderboard board, int index)
        {
            LeaderboardEntry entry = board[index];
            screen.GetRow(slot, out string rank, out string captain, out string earnings);
            Assert.That(rank, Is.EqualTo((index + 1) + "."));
            Assert.That(captain, Is.EqualTo(Leaderboard.GetName(entry.CaptainId)));
            Assert.That(earnings, Is.EqualTo(entry.Earnings + " kr"));
        }
    }
}
