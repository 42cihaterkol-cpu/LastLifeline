using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Runtime;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Kilitli istasyonların pazara, otomatik yüklemeye, VIP yolcuya ve güneş fırtınasına
    /// etkisi. Harita oyundaki gibi 6 istasyonlu halkadır; 3, 4 ve 5 kilitli başlar.
    /// </summary>
    public sealed class LockedMarketTests
    {
        private const int Station = 1;
        private const int OpenTarget = 2;
        private const int LockedTarget = 3;

        private StarMap _map;
        private TrackNetwork _tracks;
        private StationMarket _market;
        private ShipChain _chain;

        [SetUp]
        public void SetUp()
        {
            var nodes = new StarNode[StationContracts.StationCount];
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new StarNode(i + 1, "S" + (i + 1), i * 3f, i % 2);
            }

            _map = StarMap.CreateRing(nodes, 22f, 2.3f);
            _tracks = new TrackNetwork(_map, new[] { false, false, true, true, true, false }, Station);
            _market = new StationMarket();
            _market.Open(Station);
            _chain = new ShipChain(ModuleSpec.CreateHull());
        }

        private void AddWagon(ModuleKind kind, int capacity = 10)
            => _chain.AddModuleLast(new ModuleSpec(1, kind, 12f, capacity, 100f));

        private void Offer(int id, float value, int destination, ModuleKind kind = ModuleKind.Freight, int volume = 4)
            => _market.Board.TryAddOffer(new CargoOffer(
                id, "Yük" + id, value, 2f, volume, kind, ColonyCrisisTag.FuelShortage, destination, Station, CargoRarity.Rare));

        private void OpenLockedTarget()
        {
            _tracks.TryBuy(LockedTarget, true, new CreditWallet(1000));
            _tracks.Arrive(LockedTarget);
        }

        private MarketActions Actions(DockQueue platform = null, TrackNetwork tracks = null)
            => new MarketActions(_market, new OfferLabels(), new CargoManifest<CargoLabel>(8), platform, tracks ?? _tracks);

        // ------------------------------------------------------------------ Otomatik yükleme

        [Test]
        public void AutoLoad_SkipsLockedTargets_EvenWhenTheyPayMore()
        {
            AddWagon(ModuleKind.Freight);
            AddWagon(ModuleKind.Freight);
            Offer(1, 900f, LockedTarget);
            Offer(2, 100f, OpenTarget);

            GreedyLoadResult result = new GreedyCargoLoader(8).AutoLoad(_chain, _market.Board, null, null, _tracks);

            Assert.That(result.LoadedOfferCount, Is.EqualTo(1));
            Assert.That(_chain.Hull.Next.Value.CargoDestinationId, Is.EqualTo(OpenTarget));
            Assert.That(_chain.Hull.Next.Next.Value.HasPayload, Is.False);
            Assert.That(_market.Board.TryGetOffer(1, out _), Is.True, "Kilitli iş pazarda kalmalı.");
        }

        [Test]
        public void AutoLoad_TakesTheTarget_OnlyAfterTheFirstArrival()
        {
            AddWagon(ModuleKind.Freight);
            Offer(1, 900f, LockedTarget);
            var loader = new GreedyCargoLoader(8);
            _tracks.TryBuy(LockedTarget, true, new CreditWallet(1000));
            Assert.That(loader.AutoLoad(_chain, _market.Board, null, null, _tracks).LoadedOfferCount, Is.EqualTo(0));
            _tracks.Arrive(LockedTarget);
            Assert.That(loader.AutoLoad(_chain, _market.Board, null, null, _tracks).LoadedOfferCount, Is.EqualTo(1));
        }

        [Test]
        public void AutoLoad_WithoutLocks_StillTakesTheBestOffer()
        {
            AddWagon(ModuleKind.Freight);
            Offer(1, 900f, LockedTarget);
            Offer(2, 100f, OpenTarget);
            new GreedyCargoLoader(8).AutoLoad(_chain, _market.Board);
            Assert.That(_chain.Hull.Next.Value.CargoDestinationId, Is.EqualTo(LockedTarget));
        }

        [Test]
        public void AutoLoad_LockedGroupAtTheFront_KeepsThePlatformOrder()
        {
            AddWagon(ModuleKind.Passenger, 20);
            Offer(1, 300f, LockedTarget, ModuleKind.Passenger);
            Offer(2, 100f, OpenTarget, ModuleKind.Passenger);
            var platform = new DockQueue(4);
            platform.Enqueue(new PassengerTicket(1, PassengerRole.Medic, 50f));
            platform.Enqueue(new PassengerTicket(2, PassengerRole.Medic, 50f));

            GreedyLoadResult result = new GreedyCargoLoader(8).AutoLoad(_chain, _market.Board, null, platform, _tracks);
            Assert.That(result.LoadedOfferCount, Is.EqualTo(0));
            Assert.That(platform.WaitingCount, Is.EqualTo(2));
        }

        [Test]
        public void AutoLoadMessage_SaysWhenOnlyLockedCargoIsLeft()
        {
            const string OnlyLocked = "Yalnız kilitli istasyonlara giden yük var. İstersen Al düğmesiyle kendin yükle.";
            const string Nothing = "Alınabilecek yük yok: uygun vagon yok, dolu veya başka hedefe yük taşıyor.";
            Offer(1, 900f, LockedTarget);
            Assert.That(Actions().AutoLoad(_chain, null), Is.EqualTo(Nothing), "Vagon yoksa kilitten söz edilmemeli.");
            AddWagon(ModuleKind.Freight);
            Assert.That(Actions().AutoLoad(_chain, null), Is.EqualTo(OnlyLocked));
        }

        // ------------------------------------------------------------------ Elle yükleme, bırakma ve yazılar

        [Test]
        public void LockedCargo_CanBeTakenByHand_AndPays40PercentAtAnOpenStation()
        {
            AddWagon(ModuleKind.Freight);
            Offer(1, 200f, LockedTarget);
            Assert.That(Actions().LoadOffer(_chain, 1, MarketRules.AllWagons, _map, null), Does.EndWith("Hedef: S3 (kilitli)."));

            var wallet = new CreditWallet(0);
            MarketActions.Drop(_chain, _chain.Hull.Next, wallet, new ReputationModel(), OpenTarget, out int pay);
            Assert.That(pay, Is.EqualTo(80));
        }

        [Test]
        public void MarketTexts_MarkLockedTargets_UntilTheyOpen()
        {
            AddWagon(ModuleKind.Freight);
            _chain.LoadPayload(_chain.Hull.Next, 2);
            _chain.Hull.Next.Value.CargoDestinationId = LockedTarget;
            _chain.Hull.Next.Value.CargoValue = 50f;
            Offer(1, 900f, LockedTarget);
            Offer(2, 100f, OpenTarget);

            var wagons = new WagonPanelTexts();
            var texts = new MarketPanelTexts(
                _market, new OfferLabels(), new CargoManifest<CargoLabel>(8), 8, wagons, null,
                new Texture2D[StationPrices.KindCount], null, _tracks);
            var reputation = new ReputationModel();
            wagons.RefreshRows(_chain, reputation, StationPrices.Default, _map, Station);
            texts.Select(_chain.Hull.Next.Value.ModuleId);
            texts.Refresh(_chain, reputation, _map);

            for (int i = 0; i < 2; i++)
            {
                MarketRow row = texts.GetRow(i);
                Assert.That(row.IsTargetLocked, Is.EqualTo(row.OfferId == 1));
                Assert.That(row.Target, Is.EqualTo(row.OfferId == 1 ? "S3" : "S2"), "Gerçek ad görünmeli.");
            }

            Assert.That(texts.ItemTarget, Is.EqualTo("S3 (kilitli)"));

            OpenLockedTarget();
            texts.Refresh(_chain, reputation, _map);
            Assert.That(texts.GetRow(0).IsTargetLocked || texts.GetRow(1).IsTargetLocked, Is.False);
            Assert.That(texts.ItemTarget, Is.EqualTo("S3"));
        }

        // ------------------------------------------------------------------ VIP ve fırtına

        private static WorldEventSettings Settings() => new WorldEventSettings
        {
            FirstStormDelay = 10f, StormWarning = 5f, StormDurationMin = 20f, StormDuration = 20f, StormRadius = 1.2f, StormSpeed = 0.1f, StormGapMin = 30f, StormGapMax = 30f,
            FirstVipDelay = 8f, VipStay = 15f, VipGapMin = 40f, VipGapMax = 40f,
        };

        [Test]
        public void VipAndStorm_UseOpenStationsOnly()
        {
            WorldEventSettings settings = Settings();
            var targets = new int[7];
            for (uint seed = 1; seed <= 300; seed++)
            {
                var events = new WorldEvents(_map, in settings, seed * 7919u, _tracks);
                events.Tick(11f, Station);
                Assert.That(events.IsVipWaiting, Is.True);
                Assert.That(_tracks.IsOpen(events.VipDestinationId), Is.True);
                targets[events.VipDestinationId]++;
                Assert.That(events.Storm, Is.EqualTo(StormPhase.Warning));
                bool onOpenLine = events.IsStormLine(1, 2) || events.IsStormLine(1, 6) || events.IsStormLine(2, 6);
                Assert.That(onOpenLine, Is.True, "Fırtına açık hatlardan birinde olmalı.");
                Assert.That(events.Field.LeavesWayAround(events.Field.X, events.Field.Y), Is.True);
            }

            Assert.That(targets[2], Is.InRange(110, 190)); // iki açık hedef eşit olasılıklı
            Assert.That(targets[6], Is.InRange(110, 190));
        }

        [Test]
        public void Vip_DoesNotWaitAtAStationThatIsNotOpenYet_ButComesLater()
        {
            WorldEventSettings settings = Settings();
            _tracks.TryBuy(LockedTarget, true, new CreditWallet(1000));
            var events = new WorldEvents(_map, in settings, 5u, _tracks);
            events.Tick(9f, LockedTarget); // keşif seferi
            Assert.That(events.IsVipWaiting, Is.False);
            _tracks.Arrive(LockedTarget);
            events.Tick(41f, LockedTarget);
            Assert.That(events.IsVipWaiting, Is.True);
            Assert.That(events.VipStationId, Is.EqualTo(LockedTarget));
        }

        [Test]
        public void Storm_WithNoOpenLine_WaitsForTheNextOne()
        {
            WorldEventSettings settings = Settings();
            var alone = new TrackNetwork(_map, new[] { false, true, true, true, true, true }, Station);
            var events = new WorldEvents(_map, in settings, 5u, alone);
            events.Tick(60f, Station);
            Assert.That(events.Storm, Is.EqualTo(StormPhase.None));
            Assert.That(events.IsVipWaiting, Is.False);

            alone.TryBuy(OpenTarget, true, new CreditWallet(1000));
            alone.Arrive(OpenTarget);
            events.Tick(40f, Station);
            Assert.That(events.IsVipWaiting, Is.True, "VIP döngüsü durmamalı.");
            Assert.That(events.VipDestinationId, Is.EqualTo(OpenTarget));
        }

        /// <summary>Hepsi açıkken rastgele sayılar aynı sırayla çekilir: olaylar kilitsiz oyunla birebir aynıdır.</summary>
        [Test]
        public void EverythingOpen_GivesTheSameEventsAsWithoutLocks()
        {
            WorldEventSettings settings = Settings();
            var open = new TrackNetwork(_map, new bool[6], Station);
            for (uint seed = 1; seed <= 20; seed++)
            {
                var a = new WorldEvents(_map, in settings, seed);
                var b = new WorldEvents(_map, in settings, seed, open);
                for (int i = 0; i < 600; i++)
                {
                    int station = 1 + (i / 50 % 6);
                    a.Tick(1f, station);
                    b.Tick(1f, station);
                    Assert.That(b.Storm, Is.EqualTo(a.Storm));
                    Assert.That(b.Field.X, Is.EqualTo(a.Field.X));
                    Assert.That(b.Field.Y, Is.EqualTo(a.Field.Y));
                    Assert.That(b.VipDestinationId, Is.EqualTo(a.VipDestinationId));
                    Assert.That(b.IsVipWaiting, Is.EqualTo(a.IsVipWaiting));
                }
            }
        }

        [Test]
        public void LockedEventsAndLoading_DoNotAllocate()
        {
            AddWagon(ModuleKind.Freight);
            Offer(1, 900f, LockedTarget);
            WorldEventSettings settings = Settings();
            var events = new WorldEvents(_map, in settings, 3u, _tracks);
            var loader = new GreedyCargoLoader(8);
            TestDelegate run = () =>
            {
                for (int i = 0; i < 20000; i++)
                {
                    events.Tick(0.02f, 1 + (i / 1000 % 3));
                }

                loader.AutoLoad(_chain, _market.Board, null, null, _tracks);
                MarketRules.HasLockedCargo(_chain, _market.Board, null, _tracks);
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }
    }
}
