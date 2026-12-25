using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints; // AllocatingGCMemory() extension metodu için
using Game.Collections;
using Game.Simulation;
using Is = NUnit.Framework.Is; // Unity'nin Constraints.Is sınıfıyla isim çakışmasını önler

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Katman: <c>Game.Tests.EditMode</c>. <see cref="StationMarket"/>: teklif kurma, peron sırası, VIP, sütun yönü ve
    /// Zero-GC. Peron olayları oyundaki gibi pazara geri bağlanır.
    /// </summary>
    public class StationMarketTests
    {
        private const int Station = StationContracts.AlphaDock;
        private const string VipName = "VIP";

        private DockQueue _platform;
        private StationMarket _market;
        private PassengerTicket[] _pool;
        private int _rented;

        [SetUp]
        public void SetUp()
        {
            _platform = new DockQueue(16);
            _pool = new PassengerTicket[StationMarket.MaxOffers];
            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i] = new PassengerTicket(0, PassengerRole.Colonist, 1f);
            }

            _rented = 0;
            _market = new StationMarket(
                _platform,
                (id, role) => Enqueue(id, role, 100f * PassengerTicket.PatienceFactor(role), false),
                id => Enqueue(id, PassengerRole.Colonist, float.PositiveInfinity, true));
            _platform.PassengerBoarded += ticket => _market.HandleBoarded(ticket.Id);
            _platform.PassengerCanceled += ticket => _market.HandleCanceled(ticket.Id, out _);
        }

        private PassengerTicket Enqueue(int offerId, PassengerRole role, float patience, bool priority)
        {
            PassengerTicket ticket = _pool[_rented++];
            ticket.Reset(offerId, role, patience);
            _platform.Enqueue(ticket, priority);
            return ticket;
        }

        private void Add(int id, ModuleKind kind, float value = 100f, float mass = 4f, string key = "Cargo_Test", int destination = 3)
            => _market.AddContract(
                new StationContract(key, destination),
                new CargoOffer(id, "Yük" + id, value, mass, 4, kind, ColonyCrisisTag.OutbreakAlert, rarity: CargoRarity.Rare));

        private bool SyncVip(bool waiting, int station = Station)
            => _market.SyncVip(
                waiting, station, 5, VipName, 1.5f,
                new CargoOffer(StationMarket.VipOfferId, "Diplomat", 200f, 4f, 2, ModuleKind.Passenger));

        private void AssertRows(params int[] offerIds)
        {
            Assert.That(_market.Board.Count, Is.EqualTo(offerIds.Length));
            for (int i = 0; i < offerIds.Length; i++)
            {
                Assert.That(_market.GetRow(i).OfferId, Is.EqualTo(offerIds[i]), "satır " + i);
            }
        }

        [Test]
        public void AddContract_BuildsTheOfferForThisStation()
        {
            _market.Open(Station);
            Add(1, ModuleKind.BioCargo, value: 120f, mass: 6f, destination: 4);

            CargoOffer offer = _market.GetRow(0);
            Assert.That(offer.OfferId, Is.EqualTo(1));
            Assert.That(offer.Name, Is.EqualTo("Yük1"));
            Assert.That(offer.Value, Is.EqualTo(120f));
            Assert.That(offer.Mass, Is.EqualTo(6f));
            Assert.That(offer.Volume, Is.EqualTo(4));
            Assert.That(offer.CrisisTag, Is.EqualTo(ColonyCrisisTag.OutbreakAlert));
            Assert.That(offer.Rarity, Is.EqualTo(CargoRarity.Rare));
            Assert.That(offer.OriginNodeId, Is.EqualTo(Station));
            Assert.That(offer.DestinationNodeId, Is.EqualTo(4));
            Assert.That(_market.GetTicket(1), Is.Null);
        }

        [Test]
        public void AddContract_PaysTheStationSpecialty()
        {
            _market.Open(StationContracts.HeliosBioLab);
            Add(1, ModuleKind.BioCargo, value: 200f, destination: 4);
            Add(2, ModuleKind.Freight, value: 200f, destination: 4);

            Assert.That(_market.GetRow(0).Value, Is.EqualTo(250f));
            Assert.That(_market.GetRow(1).Value, Is.EqualTo(200f));
        }

        [Test]
        public void AddContract_KeepsTheVipSlotFree()
        {
            _market.Open(Station);
            Assert.Throws<ArgumentOutOfRangeException>(() => Add(StationMarket.VipOfferId, ModuleKind.Freight));
            Assert.Throws<ArgumentOutOfRangeException>(() => Add(0, ModuleKind.Freight));
        }

        [Test]
        public void Passengers_WaitInContractOrder_EvenAfterSorting()
        {
            _market.Open(Station);
            Add(1, ModuleKind.Passenger, value: 100f, key: "Cargo_PassengerMedics");
            Add(2, ModuleKind.Freight, value: 300f);
            Add(3, ModuleKind.Passenger, value: 500f);
            _market.Sort();

            AssertRows(3, 2, 1);
            Assert.That(_platform.IsNext(1), Is.True);
            Assert.That(_market.GetTicket(1).Role, Is.EqualTo(PassengerRole.Medic));
            Assert.That(_market.GetTicket(2), Is.Null);
            Assert.That(_market.GetTicket(3).Role, Is.EqualTo(PassengerRole.Colonist));
        }

        [Test]
        public void Passenger_WhoGivesUp_LeavesTheMarket_AndTheNextOneMovesUp()
        {
            _market.Open(Station);
            Add(1, ModuleKind.Passenger, key: "Cargo_PassengerMedics"); // en kısa sabır
            Add(2, ModuleKind.Passenger);

            _platform.Tick((100f * PassengerTicket.PatienceFactor(PassengerRole.Medic)) + 0.1f);

            AssertRows(2);
            Assert.That(_market.GetTicket(1), Is.Null);
            Assert.That(_platform.IsNext(2), Is.True);
            Assert.That(_market.HandleCanceled(1, out _), Is.False);
        }

        [Test]
        public void Vip_ShowsOnlyAtItsStation_OnTop_AndBoardsFirst()
        {
            _market.Open(Station);
            Add(1, ModuleKind.Passenger, value: 900f);
            Add(2, ModuleKind.Freight, value: 800f);
            _market.Sort();

            Assert.That(SyncVip(true, station: 2), Is.False);
            AssertRows(1, 2);

            Assert.That(SyncVip(true), Is.True);
            Assert.That(SyncVip(true), Is.False, "Her kare yeniden eklenmemeli");
            AssertRows(StationMarket.VipOfferId, 1, 2);
            Assert.That(_platform.IsNext(StationMarket.VipOfferId), Is.True);

            CargoOffer vip = _market.GetRow(0);
            Assert.That(vip.Name, Is.EqualTo(VipName));
            Assert.That(vip.Value, Is.EqualTo(300f));
            Assert.That(vip.OriginNodeId, Is.EqualTo(Station));
            Assert.That(vip.DestinationNodeId, Is.EqualTo(5));
        }

        [Test]
        public void Vip_StaysOnTop_WhateverTheSort()
        {
            _market.Open(Station);
            Add(1, ModuleKind.Freight, value: 100f);
            Add(2, ModuleKind.Freight, value: 900f);
            SyncVip(true);

            _market.SelectSortColumn(MarketSortColumn.Value);
            AssertRows(StationMarket.VipOfferId, 2, 1);
            _market.SelectSortColumn(MarketSortColumn.Value);
            AssertRows(StationMarket.VipOfferId, 1, 2);
        }

        [Test]
        public void Vip_WhenTimeIsUp_LeavesTheMarketAndThePlatform()
        {
            _market.Open(Station);
            Add(1, ModuleKind.Passenger);
            SyncVip(true);

            Assert.That(SyncVip(false), Is.True);
            Assert.That(SyncVip(false), Is.False);

            AssertRows(1);
            Assert.That(_market.GetTicket(StationMarket.VipOfferId), Is.Null);
            Assert.That(_platform.IsNext(1), Is.True);
        }

        [Test]
        public void SortColumn_FirstClickPicksTheDirection_SecondClickFlipsIt()
        {
            Assert.That(_market.SortColumn, Is.EqualTo(MarketSortColumn.ValuePerMass));
            Assert.That(_market.SortDescending, Is.True);

            foreach (MarketSortColumn column in new[]
                { MarketSortColumn.Value, MarketSortColumn.ValuePerMass, MarketSortColumn.Rarity })
            {
                _market.SelectSortColumn(column);
                Assert.That(_market.SortDescending, Is.True, column.ToString());
            }

            foreach (MarketSortColumn column in new[]
            {
                MarketSortColumn.Name, MarketSortColumn.Mass, MarketSortColumn.Destination, MarketSortColumn.CrisisTag,
            })
            {
                _market.SelectSortColumn(column);
                Assert.That(_market.SortDescending, Is.False, column.ToString());
            }

            _market.SelectSortColumn(MarketSortColumn.CrisisTag);
            Assert.That(_market.SortDescending, Is.True);
        }

        [Test]
        public void Open_ClearsTheOldStation_ButRemembersTheSort()
        {
            _market.Open(Station);
            Add(1, ModuleKind.Passenger);
            SyncVip(true);
            _market.SelectSortColumn(MarketSortColumn.Mass);

            _market.Open(StationContracts.CeresOutpost);
            _platform.Clear();

            Assert.That(_market.Board.Count, Is.EqualTo(0));
            Assert.That(_market.GetTicket(1), Is.Null);
            Assert.That(_market.GetTicket(StationMarket.VipOfferId), Is.Null);
            Assert.That(_market.StationNodeId, Is.EqualTo(StationContracts.CeresOutpost));
            Assert.That(_market.SortColumn, Is.EqualTo(MarketSortColumn.Mass));
            Assert.That(_market.SortDescending, Is.False);
        }

        [Test]
        public void WithoutPlatform_PassengersAndVipAreStillSold()
        {
            _market = new StationMarket();
            _market.Open(Station);
            Add(1, ModuleKind.Passenger);
            SyncVip(true);
            AssertRows(StationMarket.VipOfferId, 1);

            SyncVip(false);
            AssertRows(1);
        }

        [Test]
        public void ZeroGC_OpeningSortingAndVipDoNotAllocate()
        {
            var contract = new StationContract("Cargo_Test", 3);
            var first = new CargoOffer(1, "A", 100f, 4f, 4, ModuleKind.Passenger);
            var second = new CargoOffer(2, "B", 200f, 4f, 4, ModuleKind.Freight);
            var vip = new CargoOffer(StationMarket.VipOfferId, "Diplomat", 200f, 4f, 2, ModuleKind.Passenger);

            void Visit()
            {
                _rented = 0;
                _market.Open(Station);
                _platform.Clear();
                _market.AddContract(in contract, in first);
                _market.AddContract(in contract, in second);
                _market.Sort();
                _market.SyncVip(true, Station, 5, VipName, 1.5f, in vip);
                _market.GetRow(0);
                _market.SelectSortColumn(MarketSortColumn.Value);
                _market.SyncVip(false, Station, 5, VipName, 1.5f, in vip);
                _market.ClearTickets();
            }

            Visit(); // Warm-up (JIT)
            Assert.That(() => { Visit(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
