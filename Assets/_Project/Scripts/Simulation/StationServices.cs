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
    /// Yakıt, cephane veya onarım düğmesinin durumu: gerekli mi, alınabilir mi, kaça. Hiçbir şey satın almaz.
    /// Katman: <c>Game.Simulation</c> (saf C#). O(1), 0 GC.
    /// </summary>
    public readonly struct ServiceQuote
    {
        /// <summary>Eksik yakıt, eksik mermi veya arızalı vagon var mı.</summary>
        public readonly bool IsNeeded;

        /// <summary>Kredi en az bir birime yetiyor mu.</summary>
        public readonly bool CanBuy;

        /// <summary>Kredi yalnızca bir kısmına yetiyor mu.</summary>
        public readonly bool IsPartial;

        /// <summary>Basınca ödenecek kredi; hiç alınamıyorsa tamamının bedeli.</summary>
        public readonly int Cost;

        public ServiceQuote(bool isNeeded, bool canBuy, bool isPartial, int cost)
        {
            IsNeeded = isNeeded;
            CanBuy = canBuy;
            IsPartial = isPartial;
            Cost = cost;
        }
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
                    missing += node.Value.AmmoCapacity - node.Value.AmmoLeft;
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

                int add = Math.Min(remaining, node.Value.AmmoCapacity - node.Value.AmmoLeft);
                node.Value.ShotsFired = node.Value.AmmoCapacity - node.Value.AmmoLeft - add;
                remaining -= add;
            }

            roundsAdded = affordable;
            return affordable < missing ? StationServiceStatus.Partial : StationServiceStatus.Success;
        }

        /// <summary>İstasyonda bir vagonu veya kokpiti onarmanın ücreti (kr). O(1), 0 GC.</summary>
        public static int RepairPrice(ReputationModel reputation, StationPrices prices = null)
            => StationPriceList.ScalePrice((prices ?? StationPrices.Default).RepairPricePerModule, reputation.PriceMultiplier);

        /// <summary>
        /// İstasyonda hasarlı kokpiti ve sarı arızalı (<see cref="ModuleHealthStage.Malfunctioning"/>) bağlı vagonları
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

            int costPerModule = RepairPrice(reputation, prices);

            int totalMalfunctioning = 0;
            for (DLNode<ShipModuleState> node = chain.Attached.Head; node != null; node = node.Next)
            {
                if (!chain.NeedsStationRepair(node))
                {
                    continue;
                }

                totalMalfunctioning++;
                if (PayAndRepair(wallet, chain, node, costPerModule) == StationServiceStatus.Success)
                {
                    repairedCount++;
                    creditsSpent += costPerModule;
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
        /// İstasyonda yalnızca verilen vagonu onarır. Koşulu ve ücreti <see cref="RepairAllMalfunctioning"/> ile aynıdır; tek
        /// tek onarımların toplamı onunkine eşittir. O(n), 0 GC.
        /// </summary>
        /// <returns>
        /// Vagon arızalı değilse <c>NothingToDo</c>, trene bağlı değilse <c>InvalidModule</c>; ikisinde de para düşmez.
        /// </returns>
        public static StationServiceStatus RepairModule(
            bool isDocked,
            CreditWallet wallet,
            ShipChain chain,
            DLNode<ShipModuleState> node,
            ReputationModel reputation,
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

            if (node == null)
            {
                throw new ArgumentNullException(nameof(node));
            }

            if (reputation == null)
            {
                throw new ArgumentNullException(nameof(reputation));
            }

            creditsSpent = 0;
            if (!isDocked)
            {
                return StationServiceStatus.NotDocked;
            }

            if (!chain.NeedsStationRepair(node))
            {
                return StationServiceStatus.NothingToDo;
            }

            int cost = RepairPrice(reputation, prices);
            StationServiceStatus status = PayAndRepair(wallet, chain, node, cost);
            creditsSpent = status == StationServiceStatus.Success ? cost : 0;
            return status;
        }

        /// <summary>Para yetiyorsa ve parça trene bağlıysa onarır, ücreti ancak o zaman düşer.</summary>
        private static StationServiceStatus PayAndRepair(
            CreditWallet wallet, ShipChain chain, DLNode<ShipModuleState> node, int cost)
        {
            if (!wallet.CanAfford(cost))
            {
                return StationServiceStatus.InsufficientCredits;
            }

            if (!chain.RepairModuleFull(node))
            {
                return StationServiceStatus.InvalidModule;
            }

            wallet.TrySpend(cost);
            return StationServiceStatus.Success;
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
            StationPrices prices = null,
            EconomyRules economy = null)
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

            tradeResult = chain.TrySellModule(
                node, isDocked, baseValue, out creditsEarned, (economy ?? EconomyRules.Default).SellRatePercent);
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
            StationPrices prices = null,
            EconomyRules economy = null)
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

            tradeResult = chain.TryScrapModule(
                node, isDocked, baseValue, out creditsEarned, (economy ?? EconomyRules.Default).ScrapRatePercent);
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
            StationPrices prices = null,
            EconomyRules economy = null)
        {
            StationServiceStatus status = SellModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices, economy);
            if (tradeResult != ModuleTradeResult.PassengersAboard || !IsIntact(in node.Value))
            {
                return status;
            }

            chain.UnloadPayload(node, node.Value.CurrentLoad);
            return SellModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices, economy);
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
            StationPrices prices = null,
            EconomyRules economy = null)
        {
            StationServiceStatus status = ScrapModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices, economy);
            if (tradeResult != ModuleTradeResult.PassengersAboard)
            {
                return status;
            }

            chain.UnloadPayload(node, node.Value.CurrentLoad);
            return ScrapModule(isDocked, wallet, chain, node, out creditsEarned, out tradeResult, prices, economy);
        }

        /// <summary>Vagon satılabilecek kadar sağlam mı: arızasız, yükü bozulmamış, yolcusu kaybedilmemiş. O(1), 0 GC.</summary>
        public static bool IsIntact(in ShipModuleState wagon)
            => wagon.HealthStage == ModuleHealthStage.Active && !wagon.IsSpoiled && !wagon.IsCriticalLost;

        /// <summary>Vagon türünün satış bedeli; alınıp satılmıyorsa 0. O(1), 0 GC.</summary>
        public static int GetSellValue(ModuleKind kind, StationPrices prices = null, EconomyRules economy = null)
            => GetTradeValue(kind, (economy ?? EconomyRules.Default).SellRatePercent, prices);

        /// <summary>Vagon türünün hurda bedeli; alınıp satılmıyorsa 0. O(1), 0 GC.</summary>
        public static int GetScrapValue(ModuleKind kind, StationPrices prices = null, EconomyRules economy = null)
            => GetTradeValue(kind, (economy ?? EconomyRules.Default).ScrapRatePercent, prices);

        private static int GetTradeValue(ModuleKind kind, int ratePercent, StationPrices prices)
        {
            (prices ?? StationPrices.Default).TryGetBaseValue(kind, out int baseValue);
            return (int)((long)baseValue * ratePercent / 100L);
        }

        /// <summary>
        /// Vagon şu an alınabilir mi ve kaça; nedenlerin sırası <see cref="BuyModule"/> ile aynıdır, para alınmaz.
        /// Zincir yoksa tren dolu sayılır. O(1), 0 GC.
        /// </summary>
        public static StationServiceStatus CheckBuyModule(
            ShipChain chain, int credits, ReputationModel reputation, ModuleKind kind, out int price, StationPrices prices = null)
        {
            price = 0;
            if (!(prices ?? StationPrices.Default).TryGetBaseValue(kind, out int baseValue))
            {
                return StationServiceStatus.InvalidModule;
            }

            price = StationPriceList.ScalePrice(baseValue, reputation != null ? reputation.PriceMultiplier : 1f);
            if (chain == null || !chain.HasRoomForModule)
            {
                return StationServiceStatus.ChainFull;
            }

            return credits >= price ? StationServiceStatus.Success : StationServiceStatus.InsufficientCredits;
        }

        /// <summary>
        /// Tamir kiti şu an alınabilir mi; nedenlerin sırası <see cref="ShipChain.TryBuyRepairKit"/> ile aynıdır,
        /// para alınmaz. O(1), 0 GC.
        /// </summary>
        public static StationServiceStatus CheckBuyRepairKit(
            int repairKits, int credits, EconomyRules economy = null, int kitLimit = ShipChain.MaxRepairKits)
        {
            if (repairKits >= kitLimit)
            {
                return StationServiceStatus.NothingToDo;
            }

            return credits >= (economy ?? EconomyRules.Default).RepairKitPrice
                ? StationServiceStatus.Success
                : StationServiceStatus.InsufficientCredits;
        }

        /// <summary>Yakıt düğmesi: 1 kredi bile kısmi dolum alır. Uçuş yoksa depo dolu sayılır. O(1), 0 GC.</summary>
        public static ServiceQuote QuoteRefuel(
            ShipFlightSimulation flight, int credits, ReputationModel reputation, StationPrices prices = null)
        {
            int fullCost = flight != null ? GetRefuelCost(flight, reputation, prices) : 0;
            return QuotePartial(fullCost, credits, credits > 0);
        }

        /// <summary>Cephane düğmesi: kredi en az bir mermiye yetiyorsa kısmi alım yapılır. O(n), 0 GC.</summary>
        public static ServiceQuote QuoteAmmo(ShipChain chain, int credits, ReputationModel reputation)
        {
            return QuotePartial(
                GetAmmoRefillCost(chain, reputation), credits, credits >= (int)Math.Ceiling(reputation.PriceMultiplier));
        }

        /// <summary>Onarım düğmesi: vagonlar tek tek onarılır, kredi kaçına yetiyorsa o kadarı ödenir. O(n), 0 GC.</summary>
        /// <param name="broken">Onarım gereken vagon sayısı, kokpit dahil.</param>
        /// <param name="affordable">Bunlardan kredinin yettiği.</param>
        public static ServiceQuote QuoteRepair(
            ShipChain chain, int credits, ReputationModel reputation, out int broken, out int affordable, StationPrices prices = null)
        {
            broken = 0;
            for (DLNode<ShipModuleState> node = chain.Attached.Head; node != null; node = node.Next)
            {
                if (chain.NeedsStationRepair(node))
                {
                    broken++;
                }
            }

            int each = RepairPrice(reputation, prices);
            affordable = each > 0 ? Math.Min(broken, credits / each) : broken;
            bool partial = affordable > 0 && affordable < broken;
            return new ServiceQuote(broken > 0, affordable > 0, partial, (partial ? affordable : broken) * each);
        }

        /// <summary>Tek vagonun onarım düğmesi. O(1), 0 GC.</summary>
        public static ServiceQuote QuoteRepairModule(
            ShipChain chain, DLNode<ShipModuleState> node, int credits, ReputationModel reputation, StationPrices prices = null)
        {
            int cost = RepairPrice(reputation, prices);
            bool needed = chain.NeedsStationRepair(node);
            return new ServiceQuote(needed, needed && credits >= cost, false, needed ? cost : 0);
        }

        private static ServiceQuote QuotePartial(int fullCost, int credits, bool affordsAny)
        {
            bool needed = fullCost > 0;
            bool partial = needed && affordsAny && credits < fullCost;
            return new ServiceQuote(needed, needed && affordsAny, partial, partial ? credits : fullCost);
        }
    }
}
