// ModInstaller.cs - Composition root: the mod's KY hub page (title + settings tab) and its feature in the ...

using BepInEx.Configuration;
using DrainTarPit.Core;
using DrainTarPit.Presentation.Hub.Registration;
using KydlCore.Common;
using KydlCore.Core;

namespace DrainTarPit.Bootstrap;

/// <summary>
///     Composition root: the mod's KY hub page (title + settings tab) and its feature in the FeatureRegistry
///     (MIGRATION_DECISIONS A4).
/// </summary>
internal sealed class ModInstaller
{
    private readonly ConfigFile _config;

    internal ModInstaller(ConfigFile config)
    {
        _config = config;
        Features = new FeatureRegistry(line => ModLog.Verbose(line));
    }

    internal static ModInstaller Current { get; private set; }

    internal FeatureRegistry Features { get; }

    internal bool Install()
    {
        Current = this;
        bool page = HubTabs.RegisterModPage(_config);
        bool added = true;
        foreach (IFeature feature in new IFeature[] { new DrainTarPitFeature() })
        {
            OperationResponse<int> add = Features.Add(feature);
            if (!add.IsSuccess)
            {
                added = false;
                ModLog.Error("ModInstaller: " + add.Reason);
            }
        }

        {
            bool install = page && added && Refresh();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModInstaller.Install: returns {install} (line 39)");
            }

            return install;
        }
    }

    internal bool Refresh()
    {
        OperationResponse<int> r = Features.Refresh();
        if (r.Status == ResponseStatus.Failed)
        {
            ModLog.Warn("ModInstaller: " + r.Reason);
        }
        else
        {
            ModLog.Verbose("ModInstaller: refresh - " + r);
        }

        {
            bool refreshResult = r.IsSuccess;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModInstaller.Refresh: returns {refreshResult} (line 54)");
            }

            return refreshResult;
        }
    }

    internal bool Uninstall()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModInstaller.Uninstall: this is the current installer={Current == this}");
        }

        OperationResponse<int> r = Features.StopAll();
        bool gone = HubTabs.UnregisterModPage();
        if (Current == this)
        {
            Current = null;
        }

        {
            bool uninstall = r.IsSuccess && gone;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModInstaller.Uninstall: returns {uninstall} (line 67)");
            }

            return uninstall;
        }
    }
}
