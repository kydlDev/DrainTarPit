// DrainTarPitFeature.cs - The whole mod as one feature (user decision 2026-11-03). Gate: [General] Enable Mod ...

using DrainTarPit.Core;
using KydlCore.Common;
using KydlCore.Core;

namespace DrainTarPit;

/// <summary>
///     The whole mod as one feature (user decision 2026-11-03). Gate: [General] Enable Mod and at least one of
///     [Building] / [Drain] / [Effects] Enable. The three section switches keep gating their own parts inside the
///     working code (read every time, so they work live); Start / Stop only carry the <see cref="Running" /> flag. The
///     pump piece itself is registered once at startup and stays until the next game start.
/// </summary>
internal sealed class DrainTarPitFeature : IFeature
{
    internal const string FeatureId = "draintarpit";

    /// <summary>True between Start and Stop.</summary>
    internal static bool Running { get; private set; }

    public string Id => FeatureId;

    public bool IsEnabled()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"DrainTarPitFeature.IsEnabled: enable " +
                $"mod={ModSettings.EnableMod != null && ModSettings.EnableMod.Value}");
        }

        bool all = ModSettings.EnableMod != null && ModSettings.EnableMod.Value;
        bool building = ModSettings.BuildingEnable != null && ModSettings.BuildingEnable.Value;
        bool drain = ModSettings.DrainEnable != null && ModSettings.DrainEnable.Value;
        bool effects = ModSettings.EffectsEnable != null && ModSettings.EffectsEnable.Value;
        bool any = building || drain || effects;
        {
            bool isEnabled = Functions.IsOn(all, any);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"DrainTarPitFeature.IsEnabled: returns {isEnabled} (line 28)");
            }

            return isEnabled;
        }
    }

    public bool Start()
    {
        Running = true;
        ModLog.Verbose($"DrainTarPitFeature: started (running={Running})");
        {
            bool running = Running;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"DrainTarPitFeature.Start: returns {running} (line 35)");
            }

            return running;
        }
    }

    public bool Stop()
    {
        Running = false;
        ModLog.Verbose($"DrainTarPitFeature: stopped (running={Running})");
        {
            bool stopped = !Running;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"DrainTarPitFeature.Stop: returns {stopped} (line 42)");
            }

            return stopped;
        }
    }
}
