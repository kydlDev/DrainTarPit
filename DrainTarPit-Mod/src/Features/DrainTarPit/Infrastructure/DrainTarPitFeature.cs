using KydlCore.Common;
using KydlCore.Core;

namespace DrainTarPit
{
    /// <summary>
    /// The whole mod as one feature (user decision 2026-11-03). Gate: [General] EnableAll and at least one of [Building] / [Drain] / [Effects] Enable.
    /// The three section switches keep gating their own parts inside the working code (read every time, so they work live); Start / Stop only
    /// carry the <see cref="Running"/> flag. The pump piece itself is registered once at startup and stays until the next game start.
    /// </summary>
    internal sealed class DrainTarPitFeature : IFeature
    {
        internal const string FeatureId = "draintarpit";

        /// <summary>True between Start and Stop.</summary>
        internal static bool Running { get; private set; }

        public string Id { get { return FeatureId; } }

        public bool IsEnabled()
        {
            bool all = ModSettings.EnableAll != null && ModSettings.EnableAll.Value;
            bool any = (ModSettings.BuildingEnable != null && ModSettings.BuildingEnable.Value)
                || (ModSettings.DrainEnable != null && ModSettings.DrainEnable.Value)
                || (ModSettings.EffectsEnable != null && ModSettings.EffectsEnable.Value);
            return Functions.IsOn(all, any);
        }

        public bool Start()
        {
            Running = true;
            ModLog.Verbose("DrainTarPitFeature: started");
            return Running;
        }

        public bool Stop()
        {
            Running = false;
            ModLog.Verbose("DrainTarPitFeature: stopped");
            return !Running;
        }
    }
}