// PlayerPumpAnimations.Part2.cs - more members of PlayerPumpAnimations (class split: no class over 500 lines)

using System.Text;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

internal static partial class PlayerPumpAnimations
{
    internal static string Describe(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Runner.Describe(p={p})");
        }

        Animator a = AnimatorOf(p);
        if (a == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Runner.Describe: returns \"no animator\" (line 423) - inputs (p={p})");
            }

            return "no animator";
        }

        G g;
        bool has = Graphs.TryGetValue(p, out g) && g.Graph.IsValid();
        var sb = new StringBuilder();
        string clipName = g.Clip != null ? g.Clip.name : "?";
        string graphText = has ? "playing '" + clipName + "'" : "none";
        sb.Append("humanoid=" + a.isHuman + "; pump clips in bundle=" + Ready + "; graph=" + graphText);
        sb.Append("; " + ModSettings.AttachBool.Value + "=" + HasParam(a, ModSettings.AttachBool.Value));
        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Runner.Describe: returns {toString} (line 439)");
            }

            return toString;
        }
    }

    private static string HasParam(Animator a, string n)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Runner.HasParam(a={a}, n={n})");
        }

        foreach (AnimatorControllerParameter p in a.parameters)
        {
            if (p.name == n)
            {
                string hasParam = a.GetBool(n).ToString();
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Runner.HasParam: returns {hasParam} (line 460)");
                }

                return hasParam;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Runner.HasParam: returns \"param missing\" (line 470) - inputs (a={a}, n={n})");
            }

            return "param missing";
        }
    }
}
