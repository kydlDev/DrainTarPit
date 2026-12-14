// ModSettingsPump.cs - [Pump]. T-068 (user, config review 2026-10-21): only AutoReach stays in the player's ...

using BepInEx.Configuration;
using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit;

/// <summary>
///     [Pump]. T-068 (user, config review 2026-10-21): only AutoReach stays in the player's config; every other pump
///     setting has a fixed value (Tunable, the values the user tested) and can be changed at runtime from the user's
///     KydlTools mod when a bug is reported.
/// </summary>
internal static partial class ModSettings
{
    internal static readonly Tunable<float> StaminaPerStroke =
        new("Pump", "StaminaPerStroke", 3f, 0f, 50f, "Stamina used per pump stroke.");

    internal static readonly Tunable<float> HoldToCycleSeconds = new("Pump", "HoldToCycleSeconds", 0.4f, 0.05f, 3f,
        "Hold the use button (E) this long to switch from single strokes to continuous pumping. Release to stop.");

    internal static readonly Tunable<float> CycleStrokeSeconds = new("Pump", "CycleStrokeSeconds", 1.2f, 0.2f, 5f,
        "Fallback seconds per loop while pumping continuously; the real Cycle clip length is used when the clip is " +
        "found.");

    internal static readonly Tunable<bool> FacePump = new("Pump", "FacePump", true,
        "Turn the player towards the lever when mounting the pump (the stand point is rotated at runtime). Turn off " +
        "to use the stand_point's own rotation.");

    internal static readonly Tunable<float> StandYawOffset = new("Pump", "StandYawOffset", 0f, -180f, 180f,
        "Extra yaw (degrees) added to the facing direction when mounting. Use 90 / -90 / 180 if the player stands " +
        "sideways or backwards at the pump.");

    internal static readonly Tunable<string> AttachBool = new("Pump", "AttachBool", "attach_chair",
        "Vanilla player animator bool used to pin the player in place while pumping. Its clip is replaced by the " +
        "pump clips.");

    internal static readonly Tunable<float> MaxPumpDistance = new("Pump", "MaxPumpDistance", 3f, 0.5f, 20f,
        "If the mounted player ends up further than this (m) from the stand point (pushed, teleported, ...) they are " +
        "released at once.");

    internal static readonly Tunable<bool> HandIK = new("Pump", "HandIK", true,
        "Pin the player's hands to the lever handle with IK while pumping (stops the hands clipping through the " +
        "lever).");

    internal static readonly Tunable<float> HandIKBlendSeconds = new("Pump", "HandIKBlendSeconds", 0.35f, 0f, 2f,
        "Seconds to blend the hands onto / off the handle when mounting / stepping away.");

    internal static readonly Tunable<float> GripSpread = new("Pump", "GripSpread", 0.17f, 0f, 0.5f,
        "Half the distance (m) between the two hands on the handle.");

    internal static readonly Tunable<float> GripUp = new("Pump", "GripUp", 0f, -0.5f, 0.5f,
        "Move the grip point up (+) / down (-) from the lever's interact_point (m). Tweak if the hands sit " +
        "above/below the handle. The arms can only reach so far: to get the whole player higher use StandHeight.");

    internal static readonly Tunable<float> GripForward = new("Pump", "GripForward", -0.025f, -0.5f, 0.5f,
        "Move the grip point along the lever (+ = away from you, towards the pump column, m).");

    internal static readonly Tunable<bool> HandRotate = new("Pump", "HandRotate", true,
        "Turn the hands palm-down onto the handle bar (overhand grip) instead of leaving them in the animation's " +
        "orientation. Turn off to compare / if the hands twist wrongly on a modded player model.");

    internal static readonly Tunable<float> FingerCurl = new("Pump", "FingerCurl", 0.79f, 0f, 1f,
        "How far the fingers curl around the handle bar (0 = open hand, 1 = tight wrap). Needs a player rig with " +
        "finger bones.");

    internal static readonly Tunable<float> GripPalmOffset = new("Pump", "GripPalmOffset", -0.002f, -0.2f, 0.2f,
        "Gap (m) between the palm and the top of the handle bar. Lower = hands sink into the bar, higher = hands " +
        "float above it.");

    internal static readonly Tunable<float> ThumbCurl = new("Pump", "ThumbCurl", 0.8f, 0f, 1f,
        "How far the thumb curls down and under the handle bar (0 = thumb keeps the animation pose, 1 = tight wrap). " +
        "Needs finger bones.");

    internal static readonly Tunable<float> ThumbSpread = new("Pump", "ThumbSpread", 25f, 0f, 90f,
        "Degrees the thumb is swung away from the fist (sideways, before it curls under the bar). Raise it if the " +
        "thumb still sits against the index finger, lower it if it sticks out.");

    internal static readonly Tunable<float> ClipBlendSeconds = new("Pump", "ClipBlendSeconds", 0.12f, 0f, 1f,
        "Seconds to cross-fade between the pump clips (Enter / Idle / Push / Pull / Cycle / Exit). 0 = hard cuts " +
        "like before. Removes the pose popping at every phase change.");

    internal static readonly Tunable<bool> BendToReach = new("Pump", "BendToReach", true,
        "When the hands cannot reach the lever handle (typically at the bottom of the stroke), bend the player to " +
        "get there: first forward from the back (spine), then down at the knees. The bend follows the lever, so " +
        "it is deepest when the lever is down. Turn off for the plain clips.");

    internal static readonly Tunable<float> MaxBackBend = new("Pump", "MaxBackBend", 45f, 0f, 90f,
        "Most (degrees, spread over spine / chest / upper chest) the player may bend forward from the back to reach " +
        "the handle.");

    internal static readonly Tunable<float> MaxKneeBend = new("Pump", "MaxKneeBend", 0.08f, 0f, 0.5f,
        "Most (m) the hips may sink with bent knees (feet stay on the ground) when the back bend alone is not enough.");

    internal static readonly Tunable<float> HipLock = new("Pump", "HipLock", 0.85f, 0f, 1f,
        "How much the hips are held still while pumping (0 = they follow the clips like before, 1 = fixed at their " +
        "calm position; the feet stay planted by leg IK). The stroke then comes from the upper body: the back " +
        "bends towards the lever and the arms push. Needs BendToReach.");

    internal static readonly Tunable<float> BendSmooth = new("Pump", "BendSmooth", 8f, 0.5f, 30f,
        "How fast (1/s) the back bend follows the lever. Lower = softer, more rounded movement; higher = snappier.");

    internal static readonly Tunable<bool> FreezeIdle = new("Pump", "FreezeIdle", true,
        "Hold the Idle pose still instead of looping the Idle clip. The Idle clip makes the left leg twitch every " +
        "loop; with this on the legs stay calm (the arms follow the lever IK anyway).");

    internal static readonly Tunable<float> StandHeight = new("Pump", "StandHeight", 0f, -1f, 1f,
        "Lifts (+) or lowers (-) the player at the pump (m). Raise it if the hands cannot reach the handle (arms " +
        "stretched, hands below the lever). Applied when you step onto the pump.");

    internal static readonly Tunable<float> StandForward = new("Pump", "StandForward", -0.28f, -1f, 1f,
        "Moves the player towards (+) or away from (-) the lever (m).");

    internal static readonly Tunable<float> StandSide = new("Pump", "StandSide", 0f, -1f, 1f,
        "Moves the player sideways (m). + = to the player's right when facing the lever.");

    internal static readonly Tunable<float> MaxAutoStep = new("Pump", "MaxAutoStep", 0.25f, 0f, 1f,
        "Most (m) AutoReach may step the player towards the lever.");

    internal static readonly Tunable<float> MaxAutoRaise = new("Pump", "MaxAutoRaise", 0.15f, 0f, 1f,
        "Most (m) AutoReach may then lift the player (a standing player should barely float).");

    private static void BindPump(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindPump(c={c})");
        }

        // user 2026-11-17: AutoReach belongs to the pumping, so it sits in [Drain] (it was in [General]); the player's
        // value is carried over
        AutoReach = c.Bind("Drain", "AutoReach", Old(c, "General", "AutoReach"),
            "While pumping, move the player just far enough towards the lever (and, only if that is not enough, up) " +
            "for both hands to reach the handle at the top of the stroke. Turn off to use StandHeight / " +
            "StandForward only.");
    }
}
