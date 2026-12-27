using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>Katman: <c>Game.Tests.EditMode</c>. <see cref="Leaderboard"/> ve <see cref="CreditWallet.CargoEarnings"/> testleri.</summary>
    public class LeaderboardTests
    {
        private static void AssertSorted(Leaderboard board)
        {
            int players = 0;
            for (int i = 0; i < board.Count; i++)
            {
                players += board[i].IsPlayer ? 1 : 0;
                if (i > 0 && board[i - 1].Earnings < board[i].Earnings)
                {
                    Assert.That(false, Is.True, "Sıra bozuk: " + i);
                }
            }

            Assert.That(players, Is.EqualTo(1));
            Assert.That(board[board.PlayerRank - 1].IsPlayer, Is.True);
        }

        [Test]
        public void Board_HasOver10000Rows_SortedByEarnings()
        {
            var board = new Leaderboard();
            Assert.That(board.Count, Is.GreaterThan(10000));
            AssertSorted(board);
            Assert.That(board[0].Earnings, Is.LessThanOrEqualTo(Leaderboard.MaxRivalEarnings));
        }

        [Test]
        public void SameSeed_GivesSameBoard_DifferentSeedDoesNot()
        {
            var a = new Leaderboard(10000, 7u);
            var b = new Leaderboard(10000, 7u);
            var c = new Leaderboard(10000, 8u);
            int different = 0;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].CaptainId != b[i].CaptainId || a[i].Earnings != b[i].Earnings)
                {
                    Assert.That(false, Is.True, "Aynı tohum farklı satır verdi: " + i);
                }

                different += a[i].CaptainId != c[i].CaptainId ? 1 : 0;
            }

            Assert.That(different, Is.GreaterThan(0));
            Assert.That(Leaderboard.GetName(a[0].CaptainId), Is.EqualTo(Leaderboard.GetName(b[0].CaptainId)));
        }

        [TestCase(0)]
        [TestCase(1200)]
        [TestCase(9000)]
        [TestCase(1000000)]
        public void PlayerRank_IsOnePlusNumberOfBetterRivals(int earnings)
        {
            var board = new Leaderboard();
            board.SetPlayerEarnings(earnings);
            AssertSorted(board);

            int better = 0;
            for (int i = 0; i < board.Count; i++)
            {
                better += board[i].Earnings > earnings ? 1 : 0;
            }

            Assert.That(board.PlayerEarnings, Is.EqualTo(earnings));
            Assert.That(board.PlayerRank, Is.EqualTo(better + 1));
        }

        [Test]
        public void UpdatingPlayer_KeepsRivals_AndDoesNotAllocate()
        {
            var board = new Leaderboard();
            LeaderboardEntry first = board[0];
            int earnings = 0;
            TestDelegate run = () =>
            {
                earnings = earnings == 500 ? 6000 : 500;
                board.SetPlayerEarnings(earnings);
            };
            run(); // JIT ısınması
            run();
            Assert.That(run, Is.Not.AllocatingGCMemory());
            AssertSorted(board);
            Assert.That(board.Count, Is.EqualTo(10001));
            Assert.That(board[0].CaptainId, Is.EqualTo(first.CaptainId));
        }

        [Test]
        public void EmptyBoard_PlayerIsFirst_AndInvalidInputThrows()
        {
            var board = new Leaderboard(0);
            Assert.That(board.Count, Is.EqualTo(1));
            Assert.That(board.PlayerRank, Is.EqualTo(1));
            Assert.That(Leaderboard.GetName(LeaderboardEntry.PlayerId), Is.EqualTo("SEN"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Leaderboard(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => board.SetPlayerEarnings(-1));
        }

        [Test]
        public void CargoEarnings_CountDeliveriesOnly_AndSpendingDoesNotLowerThem()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            DLNode<ShipModuleState> wagon = chain.AddModuleLast(new ModuleSpec(3, ModuleKind.Freight, 20f, 50, 100f, 0f, 0f, 0f, 2.5f));
            chain.LoadPayload(wagon, 10);
            wagon.Value.CargoValue = 400f;
            wagon.Value.CargoDestinationId = 2;
            var wallet = new CreditWallet(1000);
            int pay = TripEconomy.Deliver(chain, wallet, new ReputationModel(100f), 2);
            Assert.That(pay, Is.GreaterThan(0));
            Assert.That(wallet.CargoEarnings, Is.EqualTo(pay));

            wallet.Earn(300); // vagon satışı
            wallet.TrySpend(900);
            Assert.That(wallet.CargoEarnings, Is.EqualTo(pay));
            Assert.That(wallet.Balance, Is.EqualTo(1000 + pay + 300 - 900));
        }
    }
}
