using UnityEngine;
using Game.Collections;
using Game.Simulation;

namespace Game.Runtime
{
    /// <summary>Yardım gemilerinin bu karedeki olayı.</summary>
    public enum RescueEvent
    {
        None = 0,

        /// <summary>Oyuncuya soru açıldı; oyun durmalı.</summary>
        Offered,

        /// <summary>Depo doldu, tren serbest.</summary>
        FuelDone,

        /// <summary>Kokpit onarıldı, tren serbest.</summary>
        HullDone,
    }

    /// <summary>
    /// Seferde çağrılan iki yardım gemisini yönetir: yakıt tankeri ve kokpiti onaran acil yardım gemisi. Kuralları
    /// <see cref="FuelRescue"/> ile <see cref="HullRescue"/> bilir; burası soruyu çizer, treni bekletir, modeli taşır. Aynı anda
    /// en fazla biri gelir. Katman: <c>Game.Runtime</c>. İşlemler O(1) (onarım O(n)), 0 GC.
    /// </summary>
    public sealed class RescueShips
    {
        private readonly FuelRescue _fuel;
        private readonly HullRescue _hull;
        private readonly CreditWallet _wallet;
        private readonly ShipController _ship;
        private readonly ShipChainController _train;
        private readonly CorridorDefenseController _defense;
        private readonly FuelOfferScreen _fuelOffer;
        private readonly FuelOfferScreen _hullOffer;
        private FuelTankerView _tankerView;
        private FuelTankerView _repairView;
        private RepairArm _arm;
        private FuelHose _hose;
        private float _tankerLead;
        private float _repairShipLead;
        private readonly string _packDoneText;
        private readonly string _helpDoneText;

        /// <param name="rules">Ücret, süre ve mesafeler.</param>
        /// <param name="window">Soruların çizildiği pencere.</param>
        /// <param name="wallet">Ücretin düşüleceği cüzdan.</param>
        /// <param name="ship">Oyuncunun mekiği.</param>
        /// <param name="train">Mekiğin çektiği tren.</param>
        /// <param name="defense">Yardım sürerken susturulan tehditler.</param>
        public RescueShips(
            GameRulesDefinition rules, MenuWindow window, CreditWallet wallet, ShipController ship, ShipChainController train,
            CorridorDefenseController defense)
        {
            _fuel = new FuelRescue(rules.TankerPricing, rules.Tanker, rules.BrokeHelpFuel, rules.HoseSeconds);
            _hull = new HullRescue(rules.HullRescue, helpsWhenBroke: rules.BrokeHelpFuel > 0f);
            _wallet = wallet;
            _ship = ship;
            _train = train;
            _defense = defense;
            _fuelOffer = new FuelOfferScreen(window, 0);
            _fuelOffer.SetPack(rules.TankerPricing.PackFuel, rules.TankerPricing.PackPrice);
            _packDoneText = Mathf.CeilToInt(rules.TankerPricing.PackFuel) + " yakıt alındı, sefer devam ediyor.";
            _helpDoneText = "Yardım yakıtı alındı, sefer devam ediyor.";
            _hullOffer = new FuelOfferScreen(
                window, 0, "KOKPİT PARÇALANDI", "Acil yardım gemisi çağrılsın mı?", "Hayır, gemi patlasın");
        }

        /// <summary>Soru açıkken veya gemi sahadayken <c>true</c>.</summary>
        public bool IsActive => _fuel.IsActive || _hull.IsActive;

        /// <summary>Soru sorulurken, gemi yaklaşırken ve çalışırken tren bekler.</summary>
        public bool HoldsShip => _fuel.HoldsShip || _hull.HoldsShip;

        public bool IsOfferOpen => _fuel.Phase == FuelRescuePhase.Offer || _hull.Phase == RescuePhase.Offer;

        /// <summary>Yakıt borusu kokpite bağlı mı; depo yalnızca o zaman dolar.</summary>
        public bool IsHoseConnected => _fuel.IsHoseConnected;

        /// <summary>Tamir sesi için: kol kokpitte çalışıyor.</summary>
        public bool IsRepairing => _hull.Phase == RescuePhase.Working;

        /// <summary>Gelen veya giden geminin motor sesi (0..1); gemi yoksa veya duruyorsa 0.</summary>
        public float EngineVolume
            => _fuel.Phase == FuelRescuePhase.Approaching || _fuel.Phase == FuelRescuePhase.Leaving ? _fuel.Proximity
                : _hull.Phase == RescuePhase.Approaching || _hull.Phase == RescuePhase.Leaving ? _hull.Proximity
                : 0f;

        /// <summary>Uçuş ekranındaki durum yazısı; gemi yoksa <c>null</c>.</summary>
        public string PhaseText => _hull.IsActive ? HullText(_hull.Phase) : _fuel.Phase == FuelRescuePhase.Refueling && !_fuel.IsHoseConnected ? "YAKIT BORUSU" : FuelText(_fuel.Phase);

        /// <summary>Tanker işini bitirince gösterilen hazır yazı.</summary>
        public string FuelDoneText { get; private set; } = string.Empty;

        /// <summary>
        /// Modelleri sahne başında bir kez kurar. Vagon modelleri istasyonda satılan vagonlardan gelir; yoksa gemi yalnızca
        /// lokomotiftir.
        /// </summary>
        public void Build(StationScreenController station)
        {
            ModuleDefinition tank = station != null ? station.FindPurchasable(ModuleKind.FuelCryo) : null;
            ModuleDefinition cargo = station != null ? station.FindPurchasable(ModuleKind.Freight) : null;
            _tankerView = BuildView("FuelTanker", tank);
            _repairView = BuildView("RepairShip", cargo);

            // Yakıt vagonu da kokpitin hizasında durur, boru oradan uzanır
            _tankerLead = tank != null ? tank.Spacing : 0f;
            _hose = new FuelHose(
                _tankerView.transform, new Vector3(0f, _tankerView.WagonTop, -_tankerLead), FuelTankerView.LaneOffset);

            // Yük vagonu kokpitin hizasında durur, kol oradan uzanır
            _repairShipLead = cargo != null ? cargo.Spacing : 0f;
            _arm = new RepairArm(
                _repairView.transform, new Vector3(0f, _repairView.WagonTop, -_repairShipLead), FuelTankerView.LaneOffset);
        }

        /// <summary>Kalkışta bu seferin acil onarım ücretini belirler; iki sorunun yazıları da burada kurulur.</summary>
        /// <param name="stationRepairPrice">Kalkılan istasyonda bir onarımın ücreti.</param>
        public void BeginLeg(int stationRepairPrice)
        {
            _hull.SetRepairPrice(stationRepairPrice);
            _hullOffer.SetPrice(_hull.Price);
            if (_ship != null)
            {
                float tank = _ship.CurrentState.MaxFuel; // tanker boş depoya gelir
                _fuelOffer.SetFullTank(tank, _fuel.FillPrice(tank));
            }
        }

        /// <summary>Gerekince soruyu açar, çağrılan gemiyi ilerletir ve işi bitince uğurlar. 0 GC.</summary>
        public RescueEvent Tick(float deltaTime, bool isDocked)
        {
            if (_ship == null || _ship.Simulation == null || _train == null || _train.Chain == null || IsOfferOpen)
            {
                return RescueEvent.None;
            }

            if (!IsActive)
            {
                return TryOfferHull(isDocked) || TryOfferFuel(isDocked) ? RescueEvent.Offered : RescueEvent.None;
            }

            RescueEvent result = _hull.IsActive ? StepHull(deltaTime) : StepFuel(deltaTime);
            if (result != RescueEvent.None)
            {
                _ship.SetHeld(false);
            }

            if (!IsActive)
            {
                _tankerView.Hide();
                _repairView.Hide();
                Shelter(false);
            }

            return result;
        }

        /// <summary>Açık soruyu çizer.</summary>
        public MenuAction Draw()
            => _hull.Phase == RescuePhase.Offer
                ? _hullOffer.Draw(_wallet.CanAfford(_hull.PriceFor(_wallet)))
                : _fuel.HelpsWhenBroke(_wallet) ? _fuelOffer.Draw(affordable: true)
                : _fuelOffer.Draw(
                    _wallet.CanAfford(_fuel.PriceOf(TankerOption.FullTank)),
                    _fuel.IsOffered(TankerOption.EmergencyPack),
                    _wallet.CanAfford(_fuel.PriceOf(TankerOption.EmergencyPack)));

        /// <summary>Ücreti öder ve gemiyi çağırır; kredi yetmezse soru açık kalır.</summary>
        /// <param name="option">Tankerden istenen yakıt; kokpit sorusunda etkisizdir.</param>
        /// <param name="notice">Durum satırına yazılacak hazır yazı.</param>
        public bool TryAccept(TankerOption option, out string notice)
        {
            bool isHull = _hull.Phase == RescuePhase.Offer;
            if (!isHull && _fuel.HelpsWhenBroke(_wallet))
            {
                option = TankerOption.BrokeHelp;
            }

            notice = isHull ? "Acil yardım gemisi yolda." : "Acil yakıt tankeri yolda.";
            if (isHull ? !_hull.TryAccept(_wallet) : !_fuel.TryAccept(_wallet, option))
            {
                return false;
            }

            _ship.SetHeld(true);
            Shelter(true);
            Transform place = _ship.transform;
            if (isHull)
            {
                _train.Chain.CancelRepair();
                _repairView.Show(place.position + (place.forward * _repairShipLead), place.rotation, _hull.Offset);
            }
            else
            {
                FuelDoneText = option == TankerOption.EmergencyPack ? _packDoneText
                    : option == TankerOption.BrokeHelp ? _helpDoneText
                    : "Depo doldu, sefer devam ediyor.";
                _hose.SetExtension(0f, connected: false);
                _tankerView.Show(place.position + (place.forward * _tankerLead), place.rotation, _fuel.TankerOffset);
            }

            return true;
        }

        /// <summary>Soruyu geri çevirir; kokpit sorusuysa tren patlar.</summary>
        /// <returns>Oyunun neden bittiği.</returns>
        public GameOverCause Decline()
        {
            if (_hull.Phase != RescuePhase.Offer)
            {
                _fuel.Decline();
                return GameOverCause.FuelEmpty;
            }

            _hull.Decline();
            Explode();
            return GameOverCause.HullLost;
        }

        private bool TryOfferHull(bool isDocked)
        {
            if (!_hull.TryOffer(_train.Chain, isDocked))
            {
                return false;
            }

            _hullOffer.SetPrice(_hull.PriceFor(_wallet));
            return true;
        }

        private bool TryOfferFuel(bool isDocked)
        {
            ShipFlightState state = _ship.CurrentState;
            if (!_fuel.TryOffer(GameOverRules.IsStranded(isDocked, state.Fuel), Mathf.Max(0f, state.MaxFuel - state.Fuel)))
            {
                return false;
            }

            if (_fuel.HelpsWhenBroke(_wallet))
            {
                _fuelOffer.SetBrokeHelp(_fuel.FuelOf(TankerOption.BrokeHelp), _wallet.Balance);
                return true;
            }

            _fuelOffer.SetFullTank(_fuel.MissingFuel, _fuel.PriceOf(TankerOption.FullTank));
            return true;
        }

        private RescueEvent StepHull(float deltaTime)
        {
            bool repaired = _hull.Step(deltaTime, _train.Chain);
            _repairView.SetOffset(_hull.Offset);
            _arm.Animate(IsRepairing, Time.time, deltaTime);
            return repaired ? RescueEvent.HullDone : RescueEvent.None;
        }

        private RescueEvent StepFuel(float deltaTime)
        {
            bool wasHeld = _fuel.HoldsShip;
            float fuel = _fuel.Step(deltaTime);
            if (fuel > 0f)
            {
                _ship.Simulation.Refuel(fuel);
            }

            _tankerView.SetOffset(_fuel.TankerOffset);
            _hose.SetExtension(_fuel.HoseExtension, _fuel.IsHoseConnected);
            return wasHeld && !_fuel.HoldsShip ? RescueEvent.FuelDone : RescueEvent.None;
        }

        /// <summary>Trenin her parçasında patlama çıkarır ve treni gizler. Oyun biterken bir kez çağrılır. O(n).</summary>
        private void Explode()
        {
            Shelter(true);
            AudioFeedback.Current?.Play(SfxKind.Explosion);
            float planeY = _ship.FlightPlaneY;
            for (DLNode<ShipModuleState> n = _train.Chain.Attached.Head; n != null; n = n.Next)
            {
                if (_defense != null)
                {
                    _defense.SpawnExplosion(new Vector3(n.Value.Position.X, planeY, n.Value.Position.Z));
                }

                ModuleView view = _train.GetView(n.Value.ModuleId);
                if (view != null)
                {
                    HideRenderers(view.gameObject);
                }
            }

            HideRenderers(_ship.gameObject);
        }

        private static void HideRenderers(GameObject root)
        {
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>())
            {
                part.enabled = false;
            }
        }

        private void Shelter(bool sheltered)
        {
            if (_defense != null)
            {
                _defense.SetSheltered(sheltered);
            }
        }

        private FuelTankerView BuildView(string name, ModuleDefinition wagon)
        {
            bool hasWagon = wagon != null && wagon.Prefab != null;
            if (!hasWagon)
            {
                Debug.LogWarning("[RescueShips] Vagon modeli bulunamadı: " + name, _ship);
            }

            FuelTankerView view = new GameObject(name).AddComponent<FuelTankerView>();
            view.Build(
                _ship != null ? _ship.transform : null, hasWagon ? wagon.Prefab : null, wagon != null ? wagon.Spacing : 0f);
            return view;
        }

        private static string FuelText(FuelRescuePhase phase) => phase switch
        {
            FuelRescuePhase.Approaching => "YAKIT TANKERİ YOLDA",
            FuelRescuePhase.Refueling => "YAKIT ALINIYOR",
            FuelRescuePhase.Leaving => "TANKER AYRILIYOR",
            _ => null,
        };

        private static string HullText(RescuePhase phase) => phase switch
        {
            RescuePhase.Approaching => "ACİL YARDIM GEMİSİ YOLDA",
            RescuePhase.Working => "KOKPİT TAMİR EDİLİYOR",
            RescuePhase.Leaving => "YARDIM GEMİSİ AYRILIYOR",
            _ => null,
        };
    }
}
