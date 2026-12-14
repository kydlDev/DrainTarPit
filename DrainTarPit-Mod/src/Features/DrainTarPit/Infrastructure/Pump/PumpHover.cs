// PumpHover.cs - The hover text of the hand pump (split out of PumpController, release gate G04)

using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>The hover text of the hand pump (split out of PumpController, release gate G04).</summary>
[SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
    Justification =
        "Hover text takes the pump state flat from one caller; a parameter object would only move the same values")]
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
internal static class PumpHover
{
    private const float Number0p25 = 0.25f;

    internal static string Text(bool active, Transform standPoint, bool inUseByLocal, bool pending, string other,
        ZNetView nview, DtpPiece piece, ref string hoverDesc, ref float hoverDescAt)
    {
        string use;
        const string key = "\n[<color=yellow><b>$KEY_Use</b></color>] ",
            alt = "\n[<color=yellow><b>Shift + $KEY_Use</b></color>] ";
        if (standPoint == null)
        {
            use = active ? key + Loc.T("dtp_pump") + alt + Loc.T("dtp_stop") : key + Loc.T("dtp_prime");
        }
        else if (inUseByLocal)
        {
            use = key + Loc.T("dtp_pump_hold") + alt + Loc.T("dtp_step_away");
        }
        else if (pending)
        {
            use = "\n...";
        }
        else if (other != null)
        {
            use = "\n" + Loc.T("dtp_in_use_by", other);
        }
        else
        {
            use = key + Loc.T("dtp_operate");
        }

        string strokes = "";
        if (nview != null && nview.IsValid())
        {
            int n = nview.GetZDO().GetInt(PumpZdo.Strokes);
            if (n > 0)
            {
                strokes = "\n" + Loc.T("dtp_strokes", n.ToString());
            }
        }

        // the hose trace + pit sampling is not free: refresh the status text a few times per second, not every frame
        if (piece != null && (hoverDesc == null || Time.unscaledTime - hoverDescAt > Number0p25))
        {
            hoverDesc = DrainService.Describe(piece);
            hoverDescAt = Time.unscaledTime;
        }

        {
            string textResult =
                Localization.instance.Localize(Loc.T("dtp_hand_pump") + use + strokes +
                                               (piece != null ? "\n" + hoverDesc : ""));
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpHover.Text: returns {textResult} (line 134)");
            }

            return textResult;
        }
    }
}
