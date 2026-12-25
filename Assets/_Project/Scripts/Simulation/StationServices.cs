using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>İstasyon hizmeti işlem sonucu. Katman: <c>Game.Simulation</c> (saf C#).</summary>
    public enum StationServiceStatus
    {
        Success = 0,
        Partial = 1,
        NotDocked = 2,
        InsufficientCredits = 3,
        ChainFull = 4,
        InvalidModule = 5,
        NothingToDo = 6,
        TradeRejected = 7,
    }

    /// <summary>
    /// Güvenli istasyonlarda (<c>isDocked == true</c>) gerçekleştirilen vagon alımı, yakıt ikmali,
    /// toplu onarım ve vagon sat/hurda işlemlerini yöneten saf C# servis katmanı.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// <para>
    /// Fiyatlar <c>prices</c> ile verilir; verilmezse <see cref="StationPrices.Default"/> geçerlidir.
    /// Başarısız işlemlerde cüzdan bakiyesi ve tren zinciri asla değiştirilmez.
    /// Karmaşıklık: <see cref="BuyModule"/> ve <see cref="RefuelShip"/> O(1);
    /// <see cref="RepairAllMalfunctioning"/>, <see cref="SellModule"/> ve <see cref="ScrapModule"/> O(n); 0 GC.
    /// </para>
    /// </summary>
    public static class StationServices
    {
        /// <summary>
        /// İstasyonda <c>ceil(taban * PriceMultiplier)</c> bedelle yeni vagon satın alır.
        /// Tren doluysa (<see cref="ShipChain.HasRoomForModule"/>) veya bakiye yetersizse para alınmaz. O(1), 0 GC.
        /// </summary>
        public static StationServiceStatus BuyModule(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            ReputationModel reputation,
            in ModuleSpec spec,
            out DLNode<ShipModuleState> addedNode,
            out int creditsSpent,
            StationPrices prices = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (reputation == null)
            {
                throw new ArgumentNullException(nameof(reputation));
            }

            addedNode = null;
            creditsSpent = 0;

            if (!isDocked)
            {
                return StationServiceStatus.NotDocked;
            }

            if (!(prices ?? StationPrices.Default).TryGetBaseValue(spec.Kind, out int baseValue))
            {
                return StationServiceStatus.InvalidModule;
            }

            if (!chain.HasRoomForModule)
            {
                return StationServiceStatus.ChainFull;
            }

            int price = StationPriceList.ScalePrice(baseValue, reputation.PriceMultiplier);
            if (!wallet.TrySpend(price))
            {
                return StationServiceStatus.InsufficientCredits;
            }

            addedNode = chain.AddModuleLast(in spec);
            creditsSpent = price;
            return StationServiceStatus.Success;
        }

        /// <summary>
        /// İstasyonda birim başı <c>yakıt fiyatı * PriceMultiplier</c> bedelle yakıt deposunu doldurur.
        /// Bakiye tamamına yetmezse yettiği kadar doldurup <see cref="StationServiceStatus.Partial"/> döner. O(1), 0 GC.
        /// </summary>
        public static StationServiceStatus RefuelShip(
            bool isDocked,
            CreditWallet wallet,
            ShipFlightSimulation flight,
            ReputationModel reputation,
            out float fuelAdded,
            out int creditsSpent,
            StationPrices prices = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (flight == null)
            {
                throw new ArgumentNullException(nameof(flight));
            }

            if (reputation == null)
            {
                throw new ArgumentNullException(nameof(reputation));
            }

            fuelAdded = 0f;
            creditsSpent = 0;

            if (!isDocked)
            {
                return StationServiceStatus.NotDocked;
            }

            float missing = flight.State.MaxFuel - flight.State.Fuel;
            if (missing <= 0.0001f)
            {
                return StationServiceStatus.NothingToDo;
            }

            double unitCost = (double)(prices ?? StationPrices.Default).FuelPricePerUnit * reputation.PriceMultiplier;
            int fullCost = (int)Math.Ceiling((missing * unitCost) - StationPriceList.RoundingTolerance);
            if (fullCost <= 0)
            {
                return StationServiceStatus.NothingToDo;
            }

            if (wallet.Balance <= 0)
            {
                return StationServiceStatus.InsufficientCredits;
            }

            if (wallet.TrySpend(fullCost))
            {
                flight.Refuel(missing);
                fuelAdded = missing;
                creditsSpent = fullCost;
                return StationServiceStatus.Success;
            }

            int spend = wallet.Balance;
            float affordableFuel = (float)(spend / unitCost);
            if (affordableFuel <= 0f)
            {
                return StationServiceStatus.InsufficientCredits;
            }

            wallet.TrySpend(spend);
            flight.Refuel(affordableFuel);
            fuelAdded = affordableFuel;
            creditsSpent = spend;
            return StationServiceStatus.Partial;
        }

        /// <summary>Depoyu tamamen doldurmanın kredi bedeli. O(1), 0 GC.</summary>
        public static int GetRefuelCost(ShipFlightSimulation flight, ReputationModel reputation, StationPrices prices = null)
        {
            float missing = flight.State.MaxFuel - flight.State.Fuel;
            if (missing <= 0.0001f)
            {
                return 0;
            }

            double unitCost = (double)(prices ?? StationPrices.Default).FuelPricePerUnit * reputation.PriceMultiplier;
            return (int)Math.Ceiling((missing * unitCost) - StationPriceList.RoundingTolerance);
        }

        /// <summary>Bağlı tüm taretlerin eksik mermisi. O(n), 0 GC.</summary>
        public static int CountMissingAmmo(ShipChain chain)
        {
            int missing = 0;
            for (DLNode<ShipModuleState> node = chain.Attached.Head; node != null; node = node.Next)
            {
                if (node.Value.Kind == ModuleKind.Turret)
                {
                    missing += ShipModuleState.TurretAmmoCapacity - node.Value.AmmoLeft;
                }
            }

            return missing;
        }

        /// <summary>Tüm taretleri doldurmanın kredi bedeli. O(n), 0 GC.</summary>
        public static int GetAmmoRefillCost(ShipChain chain, ReputationModel reputation)
        {
            int missing = CountMissingAmmo(chain);
            return missing == 0
                ? 0
                : (int)Math.Ceiling((missing * (double)reputation.PriceMultiplier) - StationPriceList.RoundingTolerance);
        }

        /// <summary>
        /// İstasyonda taretleri baştan sona doldurur (mermi başı 1 kredi × itibar çarpanı); bakiye yetmezse
        /// yettiği kadar doldurur. O(n), 0 GC.
        /// </summary>
        public static StationServiceStatus RefillAmmo(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            ReputationModel reputation,
            out int roundsAdded,
            out int creditsSpent)
        {
            roundsAdded = 0;
            creditsSpent = 0;

            if (!isDocked)
            {
                return StationServiceStatus.NotDocked;
            }

            int missing = CountMissingAmmo(chain);
            if (missing == 0)
            {
                return StationServiceStatus.NothingToDo;
            }

            double unitCost = reputation.PriceMultiplier;
            int affordable = Math.Min(missing, (int)((wallet.Balance + StationPriceList.RoundingTolerance) / unitCost));
            if (affordable <= 0)
            {
                return StationServiceStatus.InsufficientCredits;
            }

            int cost = (int)Math.Ceiling((affordable * unitCost) - StationPriceList.RoundingTolerance);
            if (!wallet.TrySpend(Math.Min(cost, wallet.Balance)))
            {
                return StationServiceStatus.InsufficientCredits;
            }

            creditsSpent = cost;
            int remaining = affordable;
            for (DLNode<ShipModuleState> node = chain.Attached.Head; node != null && remaining > 0; node = node.Next)
            {
                if (node.Value.Kind != ModuleKind.Turret)
                {
                    continue;
                }

                int add = Math.Min(remaining, ShipModuleState.TurretAmmoCapacity - node.Value.AmmoLeft);
                node.Value.ShotsFired = ShipModuleState.TurretAmmoCapacity - node.Value.AmmoLeft - add;
                remaining -= add;
            }

            roundsAdded = affordable;
            return affordable < missing ? StationServiceStatus.Partial : StationServiceStatus.Success;
        }

        /// <summary>
        /// İstasyonda sarı arızalı (<see cref="ModuleHealthStage.Malfunctioning"/>) bağlı vagonları
        /// baştan sona (<c>Head → Tail</c>) sırayla, her biri <c>ceil(onarım fiyatı * PriceMultiplier)</c> bedelle
        /// bakiye yettiği kadar onarır. O(n), 0 GC.
        /// </summary>
        public static StationServiceStatus RepairAllMalfunctioning(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            ReputationModel reputation,
            out int repairedCount,
            out int creditsSpent,
            StationPrices prices = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (reputation == null)
            {
                throw new ArgumentNullException(nameof(reputation));
            }

            repairedCount = 0;
            creditsSpent = 0;

            if (!isDocked)
            {
                return StationServiceStatus.NotDocked;
            }

            int costPerModule = StationPriceList.ScalePrice(
                (prices ?? StationPrices.Default).RepairPricePerModule,
                reputation.PriceMultiplier);

            int totalMalfunctioning = 0;
            for (DLNode<ShipModuleState> node = chain.Attached.Head; node != null; node = node.Next)
            {
                if (node.Value.HealthStage != ModuleHealthStage.Malfunctioning)
                {
                    continue;
                }

                totalMalfunctioning++;
                if (!wallet.TrySpend(costPerModule))
                {
                    continue;
                }

                if (chain.RepairModuleFull(node))
                {
                    repairedCount++;
                    creditsSpent += costPerModule;
                }
                else
                {
                    wallet.Earn(costPerModule);
                }
            }

            if (totalMalfunctioning == 0)
            {
                return StationServiceStatus.NothingToDo;
            }

            if (repairedCount == 0)
            {
                return StationServiceStatus.InsufficientCredits;
            }

            return repairedCount < totalMalfunctioning
                ? StationServiceStatus.Partial
                : StationServiceStatus.Success;
        }

        /// <summary>
        /// İstasyonda sağlam vagonu <see cref="ShipChain.TrySellModule"/> üzerinden satar ve
        /// dönen krediyi cüzdana ekler. O(n), 0 GC.
        /// </summary>
        public static StationServiceStatus SellModule(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            DLNode<ShipModuleState> node,
            out int creditsEarned,
            out ModuleTradeResult tradeResult,
            StationPrices prices = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            creditsEarned = 0;
            if (!isDocked)
            {
                tradeResult = ModuleTradeResult.NotDocked;
                return StationServiceStatus.NotDocked;
            }

            if (!(prices ?? StationPrices.Default).TryGetBaseValue(node.Value.Kind, out int baseValue))
            {
                tradeResult = ModuleTradeResult.HullNotTradable;
                return StationServiceStatus.InvalidModule;
            }

            tradeResult = chain.TrySellModule(node, isDocked, baseValue, out creditsEarned);
            if (tradeResult != ModuleTradeResult.Success)
            {
                creditsEarned = 0;
                return StationServiceStatus.TradeRejected;
            }

            wallet.Earn(creditsEarned);
            return StationServiceStatus.Success;
        }

        /// <summary>
        /// İstasyonda herhangi bir (hasarlı/bozulmuş dahil) vagonu <see cref="ShipChain.TryScrapModule"/>
        /// üzerinden hurdaya ayırır ve dönen krediyi cüzdana ekler. O(n), 0 GC.
        /// </summary>
        public static StationServiceStatus ScrapModule(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            DLNode<ShipModuleState> node,
            out int creditsEarned,
            out ModuleTradeResult tradeResult,
            StationPrices prices = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (chain == null)
            {
                throw new ArgumentNullException(nameof(chain));
            }

            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            creditsEarned = 0;
            if (!isDocked)
            {
                tradeResult = ModuleTradeResult.NotDocked;
                return StationServiceStatus.NotDocked;
            }

            if (!(prices ?? StationPrices.Default).TryGetBaseValue(node.Value.Kind, out int baseValue))
            {
                tradeResult = ModuleTradeResult.HullNotTradable;
                return StationServiceStatus.InvalidModule;
            }

            tradeResult = chain.TryScrapModule(node, isDocked, baseValue, out creditsEarned);
            if (tradeResult != ModuleTradeResult.Success)
            {
                creditsEarned = 0;
                return StationServiceStatus.TradeRejected;
            }

            wallet.Earn(creditsEarned);
            return StationServiceStatus.Success;
        }

        /// <summary>
        /// Oyuncunun onayladığı satış. Sağlam yolcu vagonunda yolcular ücretsiz indirilir, sonra vagon satılır; diğer
        /// yükler vagonla birlikte gider. Satış reddedilirse yolcular yerinde kalır. O(n), 0 GC.
        /// </summary>
        public static StationServiceStatus SellConfirmed(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            DLNode<ShipModuleState> node,
            out int creditsEarned,
            out ModuleTradeResult tradeResult,
            StationPrices prices = null)
        {
            StationServiceStatus status = SellModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices);
            if (tradeResult != ModuleTradeResult.PassengersAboard || !IsIntact(in node.Value))
            {
                return status;
            }

            chain.UnloadPayload(node, node.Value.CurrentLoad);
            return SellModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices);
        }

        /// <summary>
        /// Oyuncunun onayladığı hurdaya ayırma. Hasarlı da olsa yolcular ücretsiz indirilir, sonra vagon ayrılır; diğer
        /// yükler vagonla birlikte gider. İşlem reddedilirse yolcular yerinde kalır. O(n), 0 GC.
        /// </summary>
        public static StationServiceStatus ScrapConfirmed(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            DLNode<ShipModuleState> node,
            out int creditsEarned,
            out ModuleTradeResult tradeResult,
            StationPrices prices = null)
        {
            StationServiceStatus status = ScrapModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices);
            if (tradeResult != ModuleTradeResult.PassengersAboard)
            {
                return status;
            }

            chain.UnloadPayload(node, node.Value.CurrentLoad);
            return ScrapModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices);
        }

        /// <summary>Vagon satılabilecek kadar sağlam mı: arızasız, yükü bozulmamış, yolcusu kaybedilmemiş. O(1), 0 GC.</summary>
        public static bool IsIntact(in ShipModuleState wagon)
            => wagon.HealthStage == ModuleHealthStage.Active && !wagon.IsSpoiled && !wagon.IsCriticalLost;

        /// <summary>Vagon türünün satış bedeli; alınıp satılmıyorsa 0. O(1), 0 GC.</summary>
        public static int GetSellValue(ModuleKind kind, StationPrices prices = null)
            => GetTradeValue(kind, ShipChain.SellRatePercent, prices);

        /// <summary>Vagon türünün hurda bedeli; alınıp satılmıyorsa 0. O(1), 0 GC.</summary>
        public static int GetScrapValue(ModuleKind kind, StationPrices prices = null)
            => GetTradeValue(kind, ShipChain.ScrapRatePercent, prices);

        private static int GetTradeValue(ModuleKind kind, int ratePercent, StationPrices prices)
        {
            (prices ?? StationPrices.Default).TryGetBaseValue(kind, out int baseValue);
            return (int)((long)baseValue * ratePercent / 100L);
        }
    }
}
