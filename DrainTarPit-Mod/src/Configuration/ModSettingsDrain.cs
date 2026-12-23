// ModSettingsDrain.cs - / [Drain]: pumping tar out of pits (the strainer, the hose chain, how much each stroke ...

using BepInEx.Configuration;
using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit;

/// [Drain]: pumping tar out of pits (the strainer, the hose chain, how much each stroke moves, refilling).
internal static partial class ModSettings
{
    private const float DefaultRefillMinutes = 60f;
    private const float DefaultSnapTolerance = 0.3f;
    private const int DefaultMaxChain = 40;
    private const float DefaultMinTarDepth = 0.1f;
    private const float DefaultDrainRadius = 4f;
    private const float DefaultStrokeVolume = 6f;
    private const float DefaultStrainerReach = 0.5f;

    private static void BindDrain(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindDrain(c={c})");
        }

        DrainEnable = c.Bind("General", "Enable Drain", Old(c, "Drain", "Enable"),
            "Pumping liquid out of pits and pools. Off = a stroke moves nothing (the pump and the hoses can still be " +
            "built and used).");
        VolumePerStroke = c.Bind("Drain", "VolumePerStroke", DefaultStrokeVolume,
            new ConfigDescription(
                "Cubic meters of liquid moved per pump stroke.",
                new AcceptableValueRange<float>(5f, 30f)));
        DrainRadius = c.Bind("Drain", "DrainRadius", DefaultDrainRadius,
            new ConfigDescription(
                "Meters around the strainer that tar is pulled from. The pull is strongest at the strainer and fades " +
                "towards the edge, so the pit gets a funnel instead of a flat hole; tar outside the radius flows in.",
                new AcceptableValueRange<float>(0.25f, 8f)));
        StrainerSearchRadius = c.Bind("Drain", "StrainerSearchRadius", 1f,
            new ConfigDescription(
                "The strainer counts as 'in tar' if there is tar this close (m, sideways) to its tip, and pulls from " +
                "the deepest tar around it. 0 = only straight under the tip.",
                new AcceptableValueRange<float>(0f, 3f)));
        StrainerReach = c.Bind("Drain", "StrainerReach", DefaultStrainerReach,
            new ConfigDescription("How far (m) the strainer tip may hang ABOVE the liquid surface and still pump.",
                new AcceptableValueRange<float>(0f, 2f)));
        MinTarDepth = c.Bind("Drain", "MinTarDepth", DefaultMinTarDepth,
            new ConfigDescription("Minimum tar depth (m) under the strainer tip for it to count as 'in tar'.",
                new AcceptableValueRange<float>(0.01f, 2f)));
        MaxChainPieces = c.Bind("Drain", "MaxChainPieces", DefaultMaxChain,
            new ConfigDescription("Longest hose chain (pieces) that is followed from the pump to a strainer / nozzle.",
                new AcceptableValueRange<int>(2, 100)));
        SnapTolerance = c.Bind("Drain", "SnapTolerance", DefaultSnapTolerance,
            new ConfigDescription("Max distance (m) between two snap points for two pieces to count as connected.",
                new AcceptableValueRange<float>(0.05f, 1f)));
        RefillMinutes = c.Bind("Drain", "RefillMinutes", DefaultRefillMinutes,
            new ConfigDescription(
                "Minutes (world time) for a drained tar pit to seep back to its original volume. Restarts with every " +
                "pump stroke.",
                new AcceptableValueRange<float>(10f, 120f)));
    }
}
