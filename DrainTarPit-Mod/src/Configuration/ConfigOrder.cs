// ConfigOrder.cs - The tag BepInEx's Configuration Manager (F1) reads: Order sets where a setting sits ...

using BepInEx.Configuration;
using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit;

/// <summary>
///     The tag BepInEx's Configuration Manager (F1) reads: <c>Order</c> sets where a setting sits inside its category,
///     a HIGHER number is HIGHER in the list (default 0). The KY hub settings tab (F6) lists a category in the order
///     the entries are bound instead, so the same order is kept by binding them in that order (user 2026-11-17:
///     [General] Enable Mod is the first setting of every mod, in both menus).
/// </summary>
internal sealed class ConfigurationManagerAttributes
{
    internal int? Order;
}

/// <summary>
///     Descriptions that carry the F1 order tag. <see cref="First" /> = top of its category, <see cref="Last" /> =
///     bottom of it.
/// </summary>
internal static class ConfigOrder
{
    internal const int FirstOrder = 1000, LastOrder = -1000;

    internal static ConfigDescription First(string description)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ConfigOrder.First(description={description})");
        }

        {
            var firstResult = new ConfigDescription(description, null,
                new ConfigurationManagerAttributes { Order = FirstOrder });
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ConfigOrder.First: returns {firstResult} (line 25)");
            }

            return firstResult;
        }
    }

    internal static ConfigDescription Last(string description)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ConfigOrder.Last(description={description})");
        }

        {
            var last = new ConfigDescription(description, null,
                new ConfigurationManagerAttributes { Order = LastOrder });
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ConfigOrder.Last: returns {last} (line 31)");
            }

            return last;
        }
    }
}
