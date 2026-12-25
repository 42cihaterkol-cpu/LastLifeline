using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. Peron kuyruğunun pazarla birlikte çalışması, telgraf kuyruğu, VIP olayları ve
    /// <see cref="WaveQueue"/> testleri.
    /// </summary>
    public class PlatformAndTelegraphTests
    {
        private const float Step = 0.02f;

        private static CargoOffer Group(int id, float value, int volume = 4, int destination = 2)
            => new CargoOffer(id, "Grup " + id, value, 2f, volume, ModuleKind.Passenger, ColonyCrisisTag.None, destination, 1);

        private static CargoOffer Bio(int id, float value, int destination = 2)
            => new CargoOffer(id, "Biyo " + id, value, 2f, 4, ModuleKind.BioCargo, ColonyCrisisTag.None, destination, 1);

        private static ShipChain CreateTrain(int passengerCapacity)
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            chain.AddModuleLast(new ModuleSpec(1, ModuleKind.Passenger, 10f, passengerCapacity, 100f, 0f, 0f, 0f, 2.5f));
            chain.AddModuleLast(new ModuleSpec(2, ModuleKind.BioCargo, 10f, 20, 100f, 0f, 60f, 0f, 2.5f));
            return chain;
        }

        /// <summary>Üç yolcu grubu (sıra 1, 2, 3; en değerlisi sonda) ve iki biyo yük.</summary>
        private static MarketBoard CreateMarket(DockQueue platform)
        {
            var board = new MarketBoard(8);
            board.TryAddOfferUnsorted(Group(1, 100f));
            board.TryAddOfferUnsorted(Bio(4, 90f));
            board.TryAddOfferUnsorted(Group(2, 200f));
            board.TryAddOfferUnsorted(Bio(5, 250f));
            board.TryAddOfferUnsorted(Group(3, 300f));
            for (int id = 1; id <= 3; id++)
            {
                platform.Enqueue(new PassengerTicket(id, PassengerRole.Colonist, id == 2 ? 5f : 50f));
            }

            return board;
        }

        // ------------------------------------------------------------------ Peron kuyruğu

        [Test]
        public void Platform_OnlyFrontGroupCanBeLoaded()
        {
            ShipChain chain = CreateTrain(20);
            var platform = new DockQueue(8);
            MarketBoard board = CreateMarket(platform);

            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 3, platform), Is.EqualTo(CargoFit.Waiting));
            Assert.That(board.Count, Is.EqualTo(5));
            Assert.That(chain.Hull.Next.Value.CurrentLoad, Is.EqualTo(0));

            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 1, platform), Is.EqualTo(CargoFit.Ok));
            Assert.That(platform.IsNext(2), Is.True);
            Assert.That(platform.WaitingCount, Is.EqualTo(2));

            // Biyo yük sıraya bağlı değildir
            Assert.That(GreedyCargoLoader.LoadOffer(chain, board, 4, platform), Is.EqualTo(CargoFit.Ok));
        }

        [Test]
        public void Platform_ExpiredGroupIsSkipped()
        {
            ShipChain chain = CreateTrain(20);
            var platform = new DockQueue(8);
            MarketBoard board = CreateMarket(platform);
            int canceledId = 0;
            platform.PassengerCanceled += t =>
            {
                canceledId = t.Id;
                board.TryRemoveOffer(t.Id);
            };

            platform.Tick(6f);
            Assert.That(canceledId, Is.EqualTo(2));
            Assert.That(platform.IsNext(1), Is.True);
            GreedyCargoLoader.LoadOffer(chain, board, 1, platform);
            Assert.That(platform.IsNext(3), Is.True);
        }

        [Test]
        public void Platform_VipJumpsToFront_AndLeavingRestoresOrder()
        {
            var platform = new DockQueue(8);
            CreateMarket(platform);
            var vip = new PassengerTicket(16, PassengerRole.Colonist, float.PositiveInfinity);
            platform.Enqueue(vip, priority: true);
            Assert.That(platform.IsNext(16), Is.True);
            Assert.That(platform.IsNext(1), Is.False);

            platform.Tick(1000f);
            Assert.That(vip.IsCanceled, Is.False);
            Assert.That(platform.WaitingCount, Is.EqualTo(1));

            platform.CancelPassenger(vip);
            Assert.That(platform.IsNext(16), Is.False);
            Assert.That(platform.IsEmpty, Is.True);
        }

        [Test]
        public void AutoLoad_BoardsPassengersInQueueOrder_AndKeepsBioByValue()
        {
            ShipChain chain = CreateTrain(8); // yalnızca iki gruba yer var
            var platform = new DockQueue(8);
            MarketBoard board = CreateMarket(platform);
            var loaded = new CargoOffer[8];
            GreedyLoadResult result = new GreedyCargoLoader(8).AutoLoad(chain, board, loaded, platform);

            Assert.That(result.LoadedOfferCount, Is.EqualTo(4));
            Assert.That(board.Count, Is.EqualTo(1));
            Assert.That(board[0].OfferId, Is.EqualTo(3)); // en değerli grup sırada kaldı
            Assert.That(platform.IsNext(3), Is.True);

            int firstBio = 0;
            for (int i = 0; i < 4 && firstBio == 0; i++)
            {
                firstBio = loaded[i].RequiredModuleKind == ModuleKind.BioCargo ? loaded[i].OfferId : 0;
            }

            Assert.That(firstBio, Is.EqualTo(5));
        }

        [Test]
        public void AutoLoad_WhenFrontGroupDoesNotFit_OthersKeepWaiting()
        {
            ShipChain chain = CreateTrain(5);
            var platform = new DockQueue(4);
            var board = new MarketBoard(4);
            board.TryAddOfferUnsorted(Group(1, 100f, volume: 6));
            board.TryAddOfferUnsorted(Group(2, 200f, volume: 4));
            board.TryAddOfferUnsorted(Bio(3, 50f));
            platform.Enqueue(new PassengerTicket(1, PassengerRole.Medic, 50f));
            platform.Enqueue(new PassengerTicket(2, PassengerRole.Medic, 50f));

            GreedyLoadResult result = new GreedyCargoLoader(4).AutoLoad(chain, board, null, platform);
            Assert.That(result.LoadedOfferCount, Is.EqualTo(1));
            Assert.That(chain.Hull.Next.Value.CurrentLoad, Is.EqualTo(0));
            Assert.That(platform.WaitingCount, Is.EqualTo(2));
        }

        [Test]
        public void AutoLoad_WithPlatform_DoesNotAllocate()
        {
            ShipChain chain = CreateTrain(20);
            var platform = new DockQueue(8);
            var board = new MarketBoard(8);
            var loader = new GreedyCargoLoader(8);
            CargoOffer a = Group(1, 100f);
            CargoOffer b = Group(2, 200f);
            CargoOffer c = Bio(3, 50f);
            var first = new PassengerTicket(1, PassengerRole.Medic, 5f);
            var second = new PassengerTicket(2, PassengerRole.Medic, 5f);
            TestDelegate run = () =>
            {
                board.TryAddOfferUnsorted(in a);
                board.TryAddOfferUnsorted(in b);
                board.TryAddOfferUnsorted(in c);
                first.Reset(1, PassengerRole.Medic, 5f);
                second.Reset(2, PassengerRole.Medic, 5f);
                platform.Enqueue(first);
                platform.Enqueue(second, priority: true);
                platform.Tick(Step);
                loader.AutoLoad(chain, board, null, platform);
                for (DLNode<ShipModuleState> n = chain.Hull.Next; n != null; n = n.Next)
                {
                    chain.UnloadPayload(n, n.Value.CurrentLoad);
                }
            };

            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
            Assert.That(platform.IsEmpty, Is.True);
        }

        // ------------------------------------------------------------------ Telgraf

        [Test]
        public void TelegraphCode_RoundTrips()
        {
            Assert.That(TelegraphCode.Decode(TelegraphCode.Encode(TelegraphKind.Delivery, 1234), out int pay),
                Is.EqualTo(TelegraphKind.Delivery));
            Assert.That(pay, Is.EqualTo(1234));

            TelegraphCode.Decode(TelegraphCode.Encode(TelegraphKind.StormWarning, TelegraphCode.Line(3, 6)), out int line);
            TelegraphCode.SplitLine(line, out int from, out int to);
            Assert.That(from, Is.EqualTo(3));
            Assert.That(to, Is.EqualTo(6));

            Assert.That(TelegraphCode.Decode(TelegraphCode.Encode(TelegraphKind.Delivery, 5000000), out pay),
                Is.EqualTo(TelegraphKind.Delivery));
            Assert.That(pay, Is.EqualTo(TelegraphCode.MaxArgument));
        }

        [Test]
        public void Channel_ShowsOneMessageAtATime_InOrder()
        {
            var channel = new RadioSignalChannel(2.5f, 8);
            var shown = new int[8];
            int count = 0;
            channel.SignalDispatched += s => shown[count++] = s.SignalId;
            for (int i = 1; i <= 3; i++)
            {
                channel.Publish(new RadioSignal(i, SignalPriority.Hazard, 0, 0, i));
            }

            channel.Step(Step);
            Assert.That(count, Is.EqualTo(1));
            channel.Step(1f);
            Assert.That(count, Is.EqualTo(1));
            channel.Step(1.6f);
            Assert.That(count, Is.EqualTo(2));
            channel.Step(2.5f);
            Assert.That(count, Is.EqualTo(3));
            Assert.That(new[] { shown[0], shown[1], shown[2] }, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void Channel_RemoveOutside_DropsRewoundMessages_KeepsOrder_WithoutAllocating()
        {
            var channel = new RadioSignalChannel(0f, 8);
            var shown = new int[16];
            int count = 0;
            channel.SignalDispatched += s => shown[count++ % 16] = s.SignalId;
            for (int i = 1; i <= 6; i++)
            {
                channel.Publish(new RadioSignal(i, SignalPriority.Trade, 0, 0, i * 10f));
            }

            Assert.That(channel.RemoveOutside(20f, 40f), Is.EqualTo(3));
            channel.Step(1f);
            Assert.That(count, Is.EqualTo(3));
            Assert.That(new[] { shown[0], shown[1], shown[2] }, Is.EqualTo(new[] { 2, 3, 4 }));

            TestDelegate run = () =>
            {
                for (int i = 1; i <= 6; i++)
                {
                    channel.Publish(new RadioSignal(i, SignalPriority.Trade, 0, 0, i * 10f));
                }

                channel.RemoveOutside(20f, 40f);
                channel.Step(1f);
            };
            run(); // JIT ısınması
            Assert.That(run, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void VipEvents_FireOnArrivalAndLeave_ButNotWhenBoardingOrRewinding()
        {
            var map = new StarMap(2, 2);
            map.AddNode(new StarNode(1, "A", 0f, 0f));
            map.AddNode(new StarNode(2, "B", 10f, 0f));
            map.AddEdge(new RouteEdge(101, 1, 2, RouteEdgeKind.Safe, 100f));
            var settings = new WorldEventSettings
            {
                FirstStormDelay = 1000f, StormWarning = 1f, StormDuration = 1f, StormGapMin = 1000f, StormGapMax = 1000f,
                FirstVipDelay = 2f, VipStay = 5f, VipGapMin = 10f, VipGapMax = 10f,
            };
            var events = new WorldEvents(map, in settings, 7u);
            int arrived = 0;
            int left = 0;
            events.VipArrived += () => arrived++;
            events.VipLeft += () => left++;

            var before = new WorldEventsState();
            events.TryCapture(ref before);
            events.Tick(3f, 1);
            Assert.That(arrived, Is.EqualTo(1));
            events.Restore(ref before);
            Assert.That(arrived + left, Is.EqualTo(1));

            events.Tick(3f, 1);
            Assert.That(arrived, Is.EqualTo(2));
            events.Tick(5f, 1);
            Assert.That(left, Is.EqualTo(1));

            events.Tick(10f, 1);
            Assert.That(arrived, Is.EqualTo(3));
            events.TakeVip();
            Assert.That(events.IsVipWaiting, Is.False);
            Assert.That(left, Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ Asteroit dalgaları

        [Test]
        public void WaveQueue_DeliversWavesInOrder_WithGaps()
        {
            var waves = new WaveQueue(2);
            waves.Fill(3, 5, 2f);
            Assert.That(waves.Step(0f, out AsteroidWave wave), Is.True);
            Assert.That(wave.Number, Is.EqualTo(1));
            Assert.That(waves.Step(1.9f, out _), Is.False);
            Assert.That(waves.Step(0.2f, out wave), Is.True);
            Assert.That(wave.Number, Is.EqualTo(2));
            Assert.That(wave.AsteroidCount, Is.EqualTo(5));
            Assert.That(waves.Step(1.95f, out wave), Is.True); // 0,1 sn fazlalık sonraki dalgaya sayılır
            Assert.That(wave.Number, Is.EqualTo(3));
            Assert.That(waves.IsEmpty, Is.True);
            Assert.That(waves.Step(10f, out _), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => waves.Fill(0, 1, 1f));
        }

        [Test]
        public void Shower_TakesWavesFromQueue_AndClearEmptiesIt()
        {
            var chain = new ShipChain(ModuleSpec.CreateHull());
            var combat = new CorridorCombatSimulation(maxThreats: 48);
            var numbers = new int[8];
            int count = 0;
            combat.AsteroidShowerWaveSpawned += n => numbers[count++] = n;
            combat.TriggerAsteroidShower(10f, 0f);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(combat.PendingWaveCount, Is.EqualTo(combat.CurrentShower.TotalWaves - 1));

            for (int i = 0; i < 1400 && combat.PendingWaveCount > 0; i++)
            {
                combat.Step(chain, Step);
            }

            Assert.That(count, Is.EqualTo(3));
            Assert.That(new[] { numbers[0], numbers[1], numbers[2] }, Is.EqualTo(new[] { 1, 2, 3 }));

            combat.TriggerAsteroidShower(10f, 0f);
            combat.Clear(); // istasyon veya geri sarma
            Assert.That(combat.PendingWaveCount, Is.EqualTo(0));
            combat.Step(chain, 10f);
            Assert.That(count, Is.EqualTo(4));
        }
    }
}
