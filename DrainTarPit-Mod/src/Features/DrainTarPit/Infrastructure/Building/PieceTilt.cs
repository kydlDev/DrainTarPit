// PieceTilt.cs - Vertical rotation for DTP build pieces. Vanilla only yaws the placement ghost: ...

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using BepInEx;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Building;

/// <summary>
///     Vertical rotation for DTP build pieces. Vanilla only yaws the placement ghost: Player.UpdatePlacementGhost: rot
///     = Quaternion.Euler(0, m_placeRotationDegrees * m_placeRotation, 0) That single quaternion drives the ghost
///     transform, the manual snap offsets and (via TryPlacePiece, which reads the ghost's transform) the final
///     placement, and the full quaternion is stored in the ZDO.
///     - Transpiler: that Euler call becomes PieceTilt.Euler(), which adds pitch (X) and roll (Z) while a DTP_ piece is
///     the held ghost. Quaternion.Euler order is Y*X*Z, so pitch tilts the piece up/down relative to its facing and
///     roll spins it around its own forward (hose) axis.
///     - UpdatePlacement postfix: while the tilt modifier is held, the scroll step vanilla applied to yaw is undone and
///     applied to pitch (or roll with the extra modifier) instead. Gamepad: the TiltPad / RollPad / TiltResetPad combos
///     do the same as the keys.
/// </summary>
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class PieceTilt
{
    private const float FullTurnDegrees = 360f;
    private const double Number2 = 2d;

    internal static float Pitch;
    internal static float Roll;
    internal static bool GhostIsDtp;

    private static readonly FieldInfo GhostField = AccessTools.Field(typeof(Player), "m_placementGhost");
    private static readonly FieldInfo PlaceRotField = AccessTools.Field(typeof(Player), "m_placeRotation");

    private static GameObject _lastGhost;

    internal static bool IsDtpGhost(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceTilt.IsDtpGhost(p={p})");
        }

        var ghost = GhostField.GetValue(p) as GameObject;
        {
            bool isDtpGhost = ghost != null && ghost.name.StartsWith("DTP_");
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceTilt.IsDtpGhost: returns {isDtpGhost} (line 45)");
            }

            return isDtpGhost;
        }
    }

    internal static int GetPlaceRotation(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PieceTilt.GetPlaceRotation", Number2, $"PieceTilt.GetPlaceRotation(p={p})");
        }

        return (int)PlaceRotField.GetValue(p);
    }

    /// Replacement for Quaternion.Euler(x, y, z) inside UpdatePlacementGhost.
    internal static Quaternion Euler(float x, float y, float z)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PieceTilt.Euler", Number2, $"PieceTilt.Euler(x={x}, y={y}, z={z})");
        }

        if (!GhostIsDtp)
        {
            var euler = Quaternion.Euler(x, y, z);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PieceTilt.Euler:71", Number2, $"PieceTilt.Euler: returns {euler} (line 71)");
            }

            return euler;
        }

        {
            var eulerResult = Quaternion.Euler(x + Pitch, y, z + Roll);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PieceTilt.Euler:81", Number2, $"PieceTilt.Euler: returns {eulerResult} (line 81)");
            }

            return eulerResult;
        }
    }

    internal static void HandleInput(Player p, bool takeInput, int rotationBefore)
    {
        IInputSystem input = UnityInput.Current;
        if (!takeInput || !ModSettings.BuildingOn || !IsDtpGhost(p))
        {
            if (input.GetKeyDown(ModSettings.TiltResetKey.Value) || input.GetKeyDown(ModSettings.RollKey.Value))
            {
                ModLog.Verbose("PieceTilt: " + ModSettings.TiltResetKey.Value + " / " + ModSettings.RollKey.Value +
                               " pressed, ignored (no DTP piece is being placed)");
            }

            return;
        }

        if (input.GetKeyDown(ModSettings.TiltResetKey.Value) || ModSettings.TiltResetPad.Down())
        {
            Pitch = 0f;
            Roll = 0f;
            Show(p);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PieceTilt.HandleInput: returns (line 111) - inputs (p={p}, takeInput={takeInput}, " +
                        $"rotationBefore={rotationBefore})");
                }

                return;
            }
        }

        if (!input.GetKey(ModSettings.TiltKey.Value) && !ModSettings.TiltPad.Held())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PieceTilt.HandleInput: returns (line 124) - inputs (p={p}, takeInput={takeInput}, " +
                    $"rotationBefore={rotationBefore})");
            }

            return;
        }

        int now = GetPlaceRotation(p);
        if (now == rotationBefore)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PieceTilt.HandleInput: returns (line 137) - inputs (p={p}, takeInput={takeInput}, " +
                    $"rotationBefore={rotationBefore})");
            }

            return;
        }

        PlaceRotField.SetValue(p, rotationBefore); // undo vanilla's yaw step
        int dir = now > rotationBefore ? 1 : -1;
        float step = ModSettings.TiltStep.Value;

        if (input.GetKey(ModSettings.RollKey.Value) || ModSettings.RollPad.Held())
        {
            Roll = Mathf.Repeat(Roll + dir * step, FullTurnDegrees);
        }
        else
        {
            Pitch = Mathf.Repeat(Pitch + dir * step, FullTurnDegrees);
        }

        Show(p);
    }

    private static void Show(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceTilt.Show(p={p})");
        }

        p.Message(MessageHud.MessageType.TopLeft,
            Loc.T("dtp_tilt_hud", Mathf.RoundToInt(Pitch).ToString(), Mathf.RoundToInt(Roll).ToString()));
    }

    /// Tilt belongs to the piece being placed: it is cleared when the ghost changes (other piece, hammer put away).
    internal static void TrackGhost(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceTilt.TrackGhost(p={p})");
        }

        var g = GhostField.GetValue(p) as GameObject;
        if (g == _lastGhost)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceTilt.TrackGhost: returns (line 184) - inputs (p={p})");
            }

            return;
        }

        _lastGhost = g;
        Pitch = 0f;
        Roll = 0f;
    }

    internal static string HelpText()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceTilt.HelpText: tilt key={ModSettings.TiltKey.Value}");
        }

        {
            string helpText = "\n\n" + Loc.Token("dtp_tilt_help");
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceTilt.HelpText: returns {helpText} (line 206)");
            }

            return helpText;
        } // key names are filled in when the tokens are registered (Loc.Register)
    }
}
