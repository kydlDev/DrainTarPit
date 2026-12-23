// PumpHover.cs - The hover text of the hand pump (split out of PumpController, release gate G04)

using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>The hover text of the hand pump (split out of PumpController, release gate G04).</summary>
internal static class PumpHover
{
    private const float RefreshSeconds = 0.25f;

    internal static string UseText(bool active, Transform standPoint, bool inUseByLocal, bool pending, string other)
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

        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"PumpHover.UseText: returns {use.Length} chars (active={active}, pending={pending}, other={other})");
        }

        return use;
    }

    internal static string Text(string use, ZNetView nview, DtpPiece piece, Cache cache)
    {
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
        if (piece != null && (cache.Desc == null || Time.unscaledTime - cache.At > RefreshSeconds))
        {
            cache.Desc = DrainService.Describe(piece);
            cache.At = Time.unscaledTime;
        }

        {
            string textResult =
                Localization.instance.Localize(Loc.T("dtp_hand_pump") + use + strokes +
                                               (piece != null ? "\n" + cache.Desc : ""));
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpHover.Text: returns {textResult} (line 134)");
            }

            return textResult;
        }
    }

    /// What the last hover text looked up (refreshed a few times per second, see Text).
    internal sealed class Cache
    {
        internal float At;
        internal string Desc;
    }
}
