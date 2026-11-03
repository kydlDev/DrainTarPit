using BepInEx.Configuration;
using KydlCore.Common;

namespace DrainTarPit.Presentation.Hub.Registration
{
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
            KydlCore.Features.Hub.Contracts.KyHub.RemoveTab(Plugin.ModGuid, SettingsId);
            return !KydlCore.Features.Hub.Contracts.KyHub.HasTab(Plugin.ModGuid, SettingsId);
        }
    }
}
