using BepInEx.Configuration;
using KydlCore.Common;
using DrainTarPit.Core;

namespace DrainTarPit.Presentation.Hub.Registration;

/// <summary>What DrainTarPit declares to the KY hub (F6, MIGRATION_DECISIONS B11): its title and its settings tab (every config entry).</summary>
internal static class HubTabs
{
    internal const string SettingsId = "settings";

    internal static bool RegisterModPage(ConfigFile config)
    {
        KydlCore.Features.Hub.Contracts.KyHub.SetModTitle(Plugin.ModGuid, "Drain Tar Pit");
        var tab = KydlCore.Features.Hub.Contracts.KyHub.AddTab(Plugin.ModGuid, SettingsId, "Settings", () => KydlCore.Features.Hub.Contracts.KyHub.ConfigEntries(config), 0);
        ModLog.Verbose("HubTabs: settings tab " + (tab != null ? "registered" : "FAILED"));
        return tab != null;
    }

    internal static bool UnregisterModPage()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubTabs.UnregisterModPage: tab present before={KydlCore.Features.Hub.Contracts.KyHub.HasTab(Plugin.ModGuid, SettingsId)}");
        KydlCore.Features.Hub.Contracts.KyHub.RemoveTab(Plugin.ModGuid, SettingsId);
        { var unregisterModPage = !KydlCore.Features.Hub.Contracts.KyHub.HasTab(Plugin.ModGuid, SettingsId); if (RuleLog.IsOn()) ModLog.Verbose($"HubTabs.UnregisterModPage: returns {unregisterModPage} (line 24)"); return unregisterModPage; }
    }
}
