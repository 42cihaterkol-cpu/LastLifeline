using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="CargoManifest{TLabel}"/>: hangi yük hangi vagonda, boşalan vagonun
    /// kalemleri ve Zero-GC. Yükler oyundaki gibi <see cref="GreedyCargoLoader"/> ile alınır.
    /// </summary>
    public class CargoManifestTests
    {
        private ShipChain _chain;
        private MarketBoard _board;
        private CargoManifest<string> _manifest;
        private readonly CargoOffer[] _offers = new CargoOffer[8];
        private readonly string[] _labels = new string[8];

        [SetUp]
        public void SetUp()
        {
            _chain = new ShipChain(ModuleSpec.CreateHull());
            _board = new MarketBoard(8);
            _manifest = new CargoManifest<string>(8);
        }

        private DLNode<ShipModuleState> AddWagon(int id, ModuleKind kind = ModuleKind.Freight, int capacity = 10)
            => _chain.AddModuleLast(new ModuleSpec(
                id, kind, mass: 10f, cargoCapacity: capacity, maxIntegrity: 100f, baseDecaySeconds: 60f));

        /// <summary>Tek yük alır: vagon verilirse ona, verilmezse yükleyicinin seçtiğine.</summary>
        private void Load(string label, int destination = 3, float value = 100f, int volume = 4, DLNode<ShipModuleState> into = null)
        {
            _board.TryAddOfferUnsorted(new CargoOffer(
                1, "Lot", value, 4f, volume, ModuleKind.Freight, ColonyCrisisTag.None, destination, 1));
            _board.TryGetOffer(1, out _offers[0]);
            _labels[0] = label;

            _manifest.BeginLoading(_chain);
            CargoFit fit = into != null
                ? GreedyCargoLoader.LoadOfferInto(_chain, into, _board, 1)
                : GreedyCargoLoader.LoadOffer(_chain, _board, 1);
            Assert.That(fit, Is.EqualTo(CargoFit.Ok));
            _manifest.EndLoading(_chain, _offers, _labels, 1);
        }

        private void AssertEntry(int index, DLNode<ShipModuleState> wagon, string label)
        {
            Assert.That(_manifest[index].ModuleId, Is.EqualTo(wagon.Value.ModuleId));
            Assert.That(_manifest[index].Label, Is.EqualTo(label));
        }

        [Test]
        public void Loading_RecordsWagonLabelValueAndVolume()
        {
            DLNode<ShipModuleState> wagon = AddWagon(1);

            Load("Serum", value: 150f, volume: 5);

            Assert.That(_manifest.Count, Is.EqualTo(1));
            AssertEntry(0, wagon, "Serum");
            Assert.That(_manifest[0].Value, Is.EqualTo(150f));
            Assert.That(_manifest[0].Volume, Is.EqualTo(5));
        }

        [Test]
        public void Loading_IntoChosenWagon_IsRecordedOnThatWagon()
        {
            DLNode<ShipModuleState> first = AddWagon(1);
            DLNode<ShipModuleState> second = AddWagon(2);

            Load("A", into: second);
            Load("B", into: first);

            AssertEntry(0, second, "A");
            AssertEntry(1, first, "B");
        }

        [Test]
        public void AutoLoad_RecordsEveryOfferOnTheWagonThatTookIt()
        {
            DLNode<ShipModuleState> first = AddWagon(1);
            DLNode<ShipModuleState> second = AddWagon(2);
            // Birim kütle değeri yüksek olan önce: 1 -> ilk vagon, 2 -> ikinci vagon (başka hedef), 3 -> yine ilk vagon
            _board.TryAddOfferUnsorted(new CargoOffer(1, "A", 300f, 1f, 4, ModuleKind.Freight, ColonyCrisisTag.None, 3, 1));
            _board.TryAddOfferUnsorted(new CargoOffer(2, "B", 200f, 1f, 4, ModuleKind.Freight, ColonyCrisisTag.None, 6, 1));
            _board.TryAddOfferUnsorted(new CargoOffer(3, "C", 100f, 1f, 4, ModuleKind.Freight, ColonyCrisisTag.None, 3, 1));

            _manifest.BeginLoading(_chain);
            int loaded = new GreedyCargoLoader(8).AutoLoad(_chain, _board, _offers).LoadedOfferCount;
            for (int i = 0; i < loaded; i++)
            {
                _labels[i] = _offers[i].Name;
            }

            _manifest.EndLoading(_chain, _offers, _labels, loaded);

            Assert.That(_manifest.Count, Is.EqualTo(3));
            AssertEntry(0, first, "A");
            AssertEntry(1, second, "B");
            AssertEntry(2, first, "C");
        }

        [Test]
        public void Prune_DropsOnlyTheEmptiedWagon_AndKeepsTheOrder()
        {
            DLNode<ShipModuleState> first = AddWagon(1);
            DLNode<ShipModuleState> second = AddWagon(2);
            Load("A", into: first);
            Load("B", into: second);
            Load("C", into: first);
            Load("D", into: second);

            _chain.UnloadPayload(first, first.Value.CurrentLoad);
            _manifest.Prune(_chain);

            Assert.That(_manifest.Count, Is.EqualTo(2));
            AssertEntry(0, second, "B");
            AssertEntry(1, second, "D");
        }

        [Test]
        public void Prune_KeepsEntries_WhenWagonIsMoved_AndDropsThem_WhenItLeavesTheTrain()
        {
            DLNode<ShipModuleState> first = AddWagon(1);
            DLNode<ShipModuleState> second = AddWagon(2);
            Load("A", into: first);
            Load("B", into: second);

            Assert.That(_chain.TryMoveModule(second, true, true), Is.True);
            _manifest.Prune(_chain);
            Assert.That(_manifest.Count, Is.EqualTo(2));
            AssertEntry(0, first, "A");
            AssertEntry(1, second, "B");

            _chain.TryScrapModule(second, true, 200, out _);
            _manifest.Prune(_chain);
            Assert.That(_manifest.Count, Is.EqualTo(1));
            AssertEntry(0, first, "A");
        }

        [Test]
        public void Loading_AfterDelivery_DoesNotKeepTheOldLabels()
        {
            DLNode<ShipModuleState> wagon = AddWagon(1);
            Load("Eski");
            _chain.UnloadPayload(wagon, wagon.Value.CurrentLoad);

            Load("Yeni", destination: 6);

            Assert.That(_manifest.Count, Is.EqualTo(1));
            AssertEntry(0, wagon, "Yeni");
        }

        [Test]
        public void Prune_WithoutChain_ClearsEverything()
        {
            AddWagon(1);
            Load("A");

            _manifest.Prune(null);

            Assert.That(_manifest.Count, Is.EqualTo(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = _manifest[0]; });
        }

        [Test]
        public void Loading_BeyondCapacity_IsIgnored()
        {
            AddWagon(1);
            _manifest = new CargoManifest<string>(1);

            Load("A");
            Load("B");

            Assert.That(_manifest.Count, Is.EqualTo(1));
            Assert.That(_manifest[0].Label, Is.EqualTo("A"));
        }

        [Test]
        public void ZeroGC_LoadingAndPruningDoNotAllocate()
        {
            DLNode<ShipModuleState> wagon = AddWagon(1);
            Load("A"); // Warm-up (JIT)
            CargoOffer offer = _offers[0];
            _chain.UnloadPayload(wagon, wagon.Value.CurrentLoad);
            _manifest.Prune(_chain);

            Assert.That(() =>
            {
                _board.TryAddOfferUnsorted(offer);
                _manifest.BeginLoading(_chain);
                GreedyCargoLoader.LoadOffer(_chain, _board, 1);
                _manifest.EndLoading(_chain, _offers, _labels, 1);
                _chain.UnloadPayload(wagon, wagon.Value.CurrentLoad);
                _manifest.Prune(_chain);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
