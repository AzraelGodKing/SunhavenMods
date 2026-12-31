using System;
using BepInEx.Logging;
using HavensRespec.Config;
using SunhavenMods.Shared;
using Wish;

namespace HavensRespec.Services
{
    /// <summary>
    /// Resolves the cost of a reset and (optionally) deducts it from the player's wallet.
    /// Uses typed <c>Player</c> / <c>GameSave</c> members (compile-time Wish references).
    /// If a cost cannot be verified or deducted the service refuses the operation — the fallback
    /// is to let the user keep their points, not to silently grant a free reset.
    /// </summary>
    internal sealed class CostService
    {
        private readonly ManualLogSource _log;
        private readonly RespecConfig _config;

        public CostService(ManualLogSource log, RespecConfig config)
        {
            _log = log;
            _config = config;
        }

        public int CalculateCost(int pointsRefunded)
        {
            if (pointsRefunded <= 0)
                return 0;
            return _config.CostMode.Value switch
            {
                RespecCostMode.Gold => pointsRefunded * Math.Max(0, _config.GoldPerPoint.Value),
                RespecCostMode.Gems => pointsRefunded * Math.Max(0, _config.GemsPerPoint.Value),
                _ => 0,
            };
        }

        public string CostLabel(int pointsRefunded)
        {
            int cost = CalculateCost(pointsRefunded);
            if (cost <= 0)
                return ModLocalization.T("respec.cost.free");
            return _config.CostMode.Value switch
            {
                RespecCostMode.Gold => ModLocalization.T("respec.cost.gold", cost),
                RespecCostMode.Gems => ModLocalization.T("respec.cost.tickets", cost),
                _ => ModLocalization.T("respec.cost.free"),
            };
        }

        /// <summary>
        /// Returns true if the player can afford the reset (or cost is free). Out parameter
        /// returns the resolved currency balance at the time of the check.
        /// </summary>
        public bool CanAfford(int pointsRefunded, out int balance, out int cost)
        {
            cost = CalculateCost(pointsRefunded);
            balance = ReadBalance();
            if (cost <= 0)
                return true;
            if (balance < 0)
                return false; // unknown/failed balance reads fail closed
            return balance >= cost;
        }

        /// <summary>
        /// Deducts the cost. Returns true on success (or when cost is zero). Best-effort:
        /// if the underlying API throws the method refuses (returns false) so the
        /// caller aborts the reset.
        /// </summary>
        public bool TryDeduct(int pointsRefunded)
        {
            int cost = CalculateCost(pointsRefunded);
            if (cost <= 0)
                return true;

            try
            {
                var player = Player.Instance;
                if (player == null)
                {
                    _log?.LogWarning("[Respec] TryDeduct: Player.Instance was null.");
                    return false;
                }

                switch (_config.CostMode.Value)
                {
                    case RespecCostMode.Gold:
                        player.AddMoney(-cost, true, false, true);
                        return true;
                    case RespecCostMode.Gems:
                        player.AddTickets(-cost);
                        return true;
                    default:
                        return true;
                }
            }
            catch (Exception ex)
            {
                _log?.LogError($"[Respec] TryDeduct failed: {ex}");
                return false;
            }
        }

        /// <summary>
        /// Refunds a previously charged reset cost (used by Undo). Returns true on success (or if
        /// amount is zero). Fails closed if the underlying game API throws.
        /// </summary>
        public bool TryRefund(int amount, RespecCostMode mode)
        {
            if (amount <= 0 || mode == RespecCostMode.None)
                return true;

            try
            {
                var player = Player.Instance;
                if (player == null)
                {
                    _log?.LogWarning("[Respec] TryRefund: Player.Instance was null.");
                    return false;
                }

                switch (mode)
                {
                    case RespecCostMode.Gold:
                        player.AddMoney(amount, true, false, true);
                        return true;
                    case RespecCostMode.Gems:
                        player.AddTickets(amount);
                        return true;
                    default:
                        return true;
                }
            }
            catch (Exception ex)
            {
                _log?.LogError($"[Respec] TryRefund failed: {ex}");
                return false;
            }
        }

        private int ReadBalance()
        {
            try
            {
                switch (_config.CostMode.Value)
                {
                    case RespecCostMode.Gold:
                        return Convert.ToInt32(GameSave.Coins);
                    case RespecCostMode.Gems:
                        return Convert.ToInt32(GameSave.Tickets);
                }
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"[Respec] ReadBalance swallowed: {ex.Message}");
            }
            return -1; // fail closed if balance cannot be resolved
        }
    }
}
