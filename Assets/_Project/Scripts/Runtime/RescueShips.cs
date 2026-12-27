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
        private readonly RepairVisit _visit;
        private readonly RepairShowTuning _repairShow;
        private RepairEffects _effects;
        private RepairArm _arm;
        private FuelHose _hose;
        private StationObstacles _stations;
        private readonly TankerTuning _tankerPath;
        private readonly HullRescueTuning _hullPath;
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
            _repairShow = rules.RepairShow;
            _tankerPath = rules.Tanker;
            _hullPath = rules.HullRescue;
            _visit = new RepairVisit(in _repairShow);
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
                : _visit.Proximity;

        /// <summary>Uçuş ekranındaki durum yazısı; gemi yoksa <c>null</c>.</summary>
        public string PhaseText => _hull.IsActive ? HullText(_hull.Phase) : _fuel.Phase == FuelRescuePhase.Refueling && !_fuel.IsHoseConnected ? "YAKIT BORUSU" : FuelText(_fuel.Phase);

        /// <summary>Tanker işini bitirince gösterilen hazır yazı.</summary>
        public string FuelDoneText { get; private set; } = string.Empty;

        /// <summary>
        /// Modelleri sahne başında bir kez kurar. Vagon modelleri istasyonda satılan vagonlardan gelir; yoksa gemi yalnızca
        /// lokomotiftir.
        /// </summary>
        /// <param name="station">Satılan vagonların tanımları.</param>
        /// <param name="stations">Gemilerin içinden geçmemesi gereken istasyonlar.</param>
        public void Build(StationScreenController station, StationObstacles stations)
        {
            _stations = stations;
            ModuleDefinition tank = station != null ? station.FindPurchasable(ModuleKind.FuelCryo) : null;
            ModuleDefinition cargo = station != null ? station.FindPurchasable(ModuleKind.Freight) : null;
            _tankerView = BuildView("FuelTanker", tank);
            _repairView = BuildView("RepairShip", cargo);

            // Yakıt vagonu da kokpitin hizasında durur, boru oradan uzanır
            _hose = new FuelHose(_tankerView.Rig, new Vector3(0f, _tankerView.WagonTop, 0f), FuelTankerView.LaneOffset);

            // Yük vagonu kokpitin hizasında durur, kol oradan uzanır
            _arm = new RepairArm(
                _repairView.Rig, new Vector3(0f, _repairView.WagonTop, 0f), FuelTankerView.LaneOffset,
                _repairShow.ReachSeconds);
            _effects = new RepairEffects(in _repairShow, new GameObject("RepairEffects").transform);
            if (_train != null)
            {
                _train.ModuleRepaired += _effects.Ring;
                _train.Bellows.AddFixed(_tankerView.transform, tank != null ? tank.Spacing : 0f);
                _train.Bellows.AddFixed(_repairView.transform, cargo != null ? cargo.Spacing : 0f);
            }
        }

        /// <summary>Üretilen mesh'leri siler; sahne kapanırken bir kez çağrılır.</summary>
        public void Dispose()
        {
            if (_effects == null)
            {
                return;
            }

            if (_train != null)
            {
                _train.ModuleRepaired -= _effects.Ring;
            }

            _effects.Dispose();
        }

        /// <summary>Yardım gemisi görünüyor mu (kokpit veya vagon tamiri).</summary>
        public bool IsRepairShipHere => _hull.Phase == RescuePhase.Working || _visit.IsActive;

        /// <summary>Robot kollar vagonu veya kokpiti tutuyor mu.</summary>
        public bool AreArmsGripping => _arm != null && _arm.IsGripping;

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
            _effects?.Tick(deltaTime);
            if (_ship == null || _ship.Simulation == null || _train == null || _train.Chain == null || IsOfferOpen)
            {
                return RescueEvent.None;
            }

            if (!IsActive)
            {
                StepWagonRepair(deltaTime, isDocked);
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

            StopVisit();
            _ship.SetHeld(true);
            Shelter(true);
            Transform place = _ship.transform;
            if (isHull)
            {
                _train.Chain.CancelRepair();
                _arm.Park();
                ShowBeside(_repairView, place.position, place.rotation, _hullPath.StartDistance, _hullPath.ExitDistance, _hull.Offset);
            }
            else
            {
                FuelDoneText = option == TankerOption.EmergencyPack ? _packDoneText
                    : option == TankerOption.BrokeHelp ? _helpDoneText
                    : "Depo doldu, sefer devam ediyor.";
                _hose.SetExtension(0f, connected: false);
                ShowBeside(
                    _tankerView, place.position, place.rotation, _tankerPath.StartDistance, _tankerPath.ExitDistance, _fuel.TankerOffset);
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
            WorkArms(IsRepairing, deltaTime);
            return repaired ? RescueEvent.HullDone : RescueEvent.None;
        }

        /// <summary>
        /// Yolda R ile başlayan vagon tamirine gemiyi getirir. Tamiri ve süresini zincir yürütür; burası yalnızca onu gösterir.
        /// İstasyonda gemi gelmez. O(n), 0 GC.
        /// </summary>
        private void StepWagonRepair(float deltaTime, bool isDocked)
        {
            if (isDocked)
            {
                StopVisit();
                return;
            }

            bool repairing = _train.Chain.IsRepairing;
            if (repairing && !_visit.IsAttending)
            {
                _visit.Begin();
                _arm.Park();
                ShowBesideWagon(_train.Chain.RepairingModuleId);
            }

            if (!_visit.IsActive)
            {
                return;
            }

            _visit.Step(deltaTime, repairing);
            _repairView.SetOffset(_visit.Offset);
            WorkArms(_visit.WantsArms, deltaTime);
            if (!_visit.IsActive)
            {
                _repairView.Hide();
            }
        }

        private void ShowBesideWagon(int moduleId)
        {
            for (DLNode<ShipModuleState> n = _train.Chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.ModuleId == moduleId)
                {
                    Quaternion rotation = Quaternion.Euler(0f, n.Value.HeadingRadians * Mathf.Rad2Deg, 0f);
                    var place = new Vector3(n.Value.Position.X, _ship.FlightPlaneY, n.Value.Position.Z);
                    ShowBeside(_repairView, place, rotation, _repairShow.StartDistance, _repairShow.ExitDistance, _visit.Offset);
                    return;
                }
            }
        }

        /// <summary>
        /// Gemiyi, gelirken de giderken de istasyona girmeyeceği taraftan getirir; iki taraf da boşsa üstten. Taraf çağrılırken
        /// bir kez seçilir, gemi aynı şeritten gider. O(yolun boyu), 0 GC.
        /// </summary>
        /// <param name="view">Gelen gemi.</param>
        /// <param name="target">Yardım edilen kokpit veya vagon.</param>
        /// <param name="rotation">Onun yönü.</param>
        /// <param name="start">Geminin geride belirdiği uzaklık (m).</param>
        /// <param name="exit">Geminin önde kaybolduğu uzaklık (m).</param>
        /// <param name="offset">Şu anki uzaklığı (m).</param>
        private void ShowBeside(FuelTankerView view, Vector3 target, Quaternion rotation, float start, float exit, float offset)
        {
            bool top = SideLane.PickTop(
                _stations, _train.Chain.FreeWreck, new FlightVector2(target.x, target.z), rotation.eulerAngles.y * Mathf.Deg2Rad,
                FuelTankerView.LaneOffset, start + FuelTankerView.HalfLength, exit + view.Length - FuelTankerView.HalfLength, preferTop: true);
            view.Show(target, rotation, top, offset);
        }

        private void StopVisit()
        {
            if (_visit.IsActive)
            {
                _visit.Stop();
                _repairView.Hide();
            }
        }

        private void WorkArms(bool working, float deltaTime)
        {
            _arm.Animate(working, deltaTime);
            if (working && _arm.IsGripping)
            {
                _effects.Weld(_arm, deltaTime);
            }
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
            _train.HideBellows();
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
