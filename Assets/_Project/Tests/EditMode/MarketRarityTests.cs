using System.IO;
using System.Runtime.CompilerServices;
using Game.Simulation;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Pazar tablosunun nadirlik sıralaması ve yük varlıklarındaki nadirlik verisi.</summary>
    public sealed class MarketRarityTests
    {
        private static CargoOffer Offer(int id, CargoRarity rarity)
            => new CargoOffer(id, "Yük " + id, 100f, 4f, 4, ModuleKind.Freight, rarity: rarity);

        [Test]
        public void SortByRarity_UsesMergeSort_AndKeepsOrderOfEquals()
        {
            var board = new MarketBoard(8);
            board.TryAddOfferUnsorted(Offer(1, CargoRarity.Common));
            board.TryAddOfferUnsorted(Offer(2, CargoRarity.Rare));
            board.TryAddOfferUnsorted(Offer(3, CargoRarity.Uncommon));
            board.TryAddOfferUnsorted(Offer(4, CargoRarity.Rare));
            board.TryAddOfferUnsorted(Offer(5, CargoRarity.Common));

            board.SortBy(MarketSortColumn.Rarity, descending: true);
            AssertIds(board, 2, 4, 3, 1, 5);

            board.SortBy(MarketSortColumn.Rarity);
            AssertIds(board, 1, 5, 3, 2, 4);
        }

        [Test]
        public void EveryCargoAsset_HasRarityMatchingItsValue()
        {
            string folder = CargoFolder();
            string[] files = Directory.GetFiles(folder, "*.asset");
            Assert.That(files.Length, Is.GreaterThan(0));

            for (int i = 0; i < files.Length; i++)
            {
                float value = Read(files[i], "baseValue:");
                int expected = value >= 400f ? 2 : value >= 250f ? 1 : 0;
                Assert.That((int)Read(files[i], "rarity:"), Is.EqualTo(expected), files[i]);
            }
        }

        private static string CargoFolder([CallerFilePath] string testPath = "")
            => Path.Combine(Path.GetDirectoryName(testPath), "..", "..", "Data", "Cargo");

        private static float Read(string file, string key)
        {
            foreach (string line in File.ReadAllLines(file))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith(key))
                {
                    return float.Parse(trimmed.Substring(key.Length), System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            Assert.Fail(file + " içinde " + key + " yok.");
            return 0f;
        }

        private static void AssertIds(MarketBoard board, params int[] ids)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                Assert.That(board[i].OfferId, Is.EqualTo(ids[i]), "Sıra " + i);
            }
        }
    }
}
