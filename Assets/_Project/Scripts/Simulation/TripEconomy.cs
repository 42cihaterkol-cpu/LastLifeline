using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>
    /// Teslimat geliri: vagon canı ve biyo süresine göre tahmin, hedefte tam ücret, başka yerde düşük ücret.
    /// Oranlar <see cref="EconomyRules"/> ile verilir; verilmezse <see cref="EconomyRules.Default"/> geçerlidir.
    /// Katman: <c>Game.Simulation</c> (saf C#).
    /// </summary>
    public static class TripEconomy
    {
        /// <summary>Teklif değeri bilinmeyen yük (ör. enkazdan gelen) için birim başı kredi.</summary>
        public const float FallbackValuePerUnit = 30f;

        /// <summary>Tek vagonun hedefteki şu anki ve hasarsız geliri; yük yoksa 0. O(1), 0 GC.</summary>
        public static void EstimateWagon(
            in ShipModuleState state, out float current, out float full, EconomyRules economy = null)
        {
            current = 0f;
            full = 0f;
            if (state.Kind == ModuleKind.Hull || state.IsUninspectedDerelict || !state.HasPayload)
            {
                return;
            }

            full = state.CargoValue > 0f ? state.CargoValue : state.CurrentLoad * FallbackValuePerUnit;
            current = full * ConditionFactor(in state, economy ?? EconomyRules.Default);
        }

        /// <summary>Bağlı vagonların hedeflerindeki şu anki (<paramref name="current"/>) ve hasarsız (<paramref name="full"/>) geliri. O(n), 0 GC.</summary>
        public static void Estimate(ShipChain chain, out float current, out float full, EconomyRules economy = null)
        {
            current = 0f;
            full = 0f;

            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                EstimateWagon(in n.Value, out float wagonCurrent, out float wagonFull, economy);
                current += wagonCurrent;
                full += wagonFull;
            }
        }

        /// <summary>
        /// İstasyona varınca hedefi burası olan (ve hedefsiz) yükleri tam ücretle teslim edip boşaltır;
        /// başka hedefli yükler vagonda kalır. O(n), 0 GC.
        /// </summary>
        /// <returns>Ödenen kredi.</returns>
        public static int Deliver(
            ShipChain chain, CreditWallet wallet, ReputationModel reputation, int stationNodeId, EconomyRules economy = null)
        {
            float total = 0f;
            for (DLNode<ShipModuleState> n = chain.Attached.Head; n != null; n = n.Next)
            {
                if (n.Value.Kind == ModuleKind.Hull || !n.Value.HasPayload || n.Value.IsUninspectedDerelict
                    || !IsDestination(in n.Value, stationNodeId))
                {
                    continue;
                }

                EstimateWagon(in n.Value, out float current, out _, economy);
                total += current;
                chain.UnloadPayload(n, n.Value.CurrentLoad);
            }

            int pay = (int)Math.Round(reputation.CalculateReward(total));
            if (pay > 0)
            {
                wallet.EarnFromCargo(pay);
            }

            return pay;
        }

        /// <summary>
        /// Vagonun yükü bu istasyonda bırakılırsa ödenecek kredi: hedefte tam, başka yerde düşük ücret;
        /// yükün alındığı istasyondaki payı 0'dır. O(1), 0 GC.
        /// </summary>
        public static int GetDropPay(
            in ShipModuleState state, int stationNodeId, ReputationModel reputation, EconomyRules economy = null)
        {
            economy ??= EconomyRules.Default;
            EstimateWagon(in state, out float current, out float full, economy);
            if (full <= 0f)
            {
                return 0;
            }

            if (!IsDestination(in state, stationNodeId))
            {
                float sellable = state.CargoOriginId == stationNodeId ? Math.Max(0f, full - state.CargoOriginValue) : full;
                current = sellable * ConditionFactor(in state, economy) * economy.WrongStationFactor;
            }

            return (int)Math.Round(reputation.CalculateReward(current));
        }

        /// <summary>Tek vagonun yükünü bu istasyonda bırakır ve <see cref="GetDropPay"/> kadar öder. O(1), 0 GC.</summary>
        public static int DropCargo(
            ShipChain chain, DLNode<ShipModuleState> node, CreditWallet wallet, ReputationModel reputation, int stationNodeId,
            EconomyRules economy = null)
        {
            if (node == null || !node.Value.HasPayload)
            {
                return 0;
            }

            int pay = GetDropPay(in node.Value, stationNodeId, reputation, economy);
            if (pay > 0)
            {
                wallet.EarnFromCargo(pay);
            }

            chain.UnloadPayload(node, node.Value.CurrentLoad);
            return pay;
        }

        private static bool IsDestination(in ShipModuleState state, int stationNodeId)
        {
            return state.CargoDestinationId == 0 || state.CargoDestinationId == stationNodeId;
        }

        private static float ConditionFactor(in ShipModuleState state, EconomyRules economy)
        {
            if (state.IsCriticalLost && state.Kind == ModuleKind.Passenger)
            {
                return 0f;
            }

            float factor = Math.Max(0f, Math.Min(1f, state.IntegrityRatio));
            return state.IsSpoiled ? factor * economy.SpoiledValueFactor : factor;
        }

    }
}
