// HoseNetwork.cs - Follows hose pieces from a pump snap point to the strainer (intake) or nozzle ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Building;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

internal sealed class ChainResult
{
    internal bool Ok;
    internal int Pieces; // hoses/elbows between pump and terminal
    internal string Reason; // why it failed (player-facing)
    internal DtpPiece Terminal; // the strainer / nozzle at the end
}

/// One hose / elbow on the way from the pump: the snap point we came in through and the one we leave by.
internal sealed class HoseLink
{
    internal Transform Entry, Exit;
    internal DtpPiece Piece;
}

/// Result of walking the hose chain once; used by the drain check (Trace) AND the tar flow visuals (TarFlow), so both
/// always agree.
internal sealed class HoseWalk
{
    internal readonly List<HoseLink> Links = new(); // hoses / elbows between pump and terminal
    internal bool Ok;
    internal string Reason;
    internal Transform Start; // the pump's snap point the chain begins at
    internal DtpPiece Terminal;
    internal Transform TerminalEntry;
}

/// <summary>
///     Follows hose pieces from a pump snap point to the strainer (intake) or nozzle (outlet). Two pieces count as
///     connected when a snap point of one is within ModSettings.SnapTolerance of the other's. Derived from positions on
///     demand, so nothing has to be saved or synced for the links themselves.
/// </summary>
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
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class HoseNetwork
{
    private const double Number2 = 2d;

    internal static ChainResult Trace(DtpPiece pump, string snapKey, DtpKind wantedTerminal)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Trace", Number2,
                $"HoseNetwork.Trace(pump={pump}, snapKey={snapKey}, wantedTerminal={wantedTerminal})");
        }

        HoseWalk w = Walk(pump, snapKey, wantedTerminal);
        {
            var trace = new ChainResult { Ok = w.Ok, Reason = w.Reason, Terminal = w.Terminal, Pieces = w.Links.Count };
            if (RuleLog.IsOn())
            {
                ModLog.Every("HoseNetwork.Trace:40", Number2, $"HoseNetwork.Trace: returns {trace} (line 40)");
            }

            return trace;
        }
    }

    internal static HoseWalk Walk(DtpPiece pump, string snapKey, DtpKind wantedTerminal)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Walk", Number2,
                $"HoseNetwork.Walk(pump={pump}, snapKey={snapKey}, wantedTerminal={wantedTerminal})");
        }

        var res = new HoseWalk();
        Transform exit = null;
        foreach (Transform s in pump.Snaps)
        {
            if (s != null && s.name.ToLowerInvariant().Contains(snapKey))
            {
                exit = s;
                break;
            }
        }

        if (exit == null)
        {
            res.Reason = Loc.T("dtp_h_no_snap", Loc.T("dtp_side_" + snapKey));
            {
                HoseWalk walk = res;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("HoseNetwork.Walk:50", Number2, $"HoseNetwork.Walk: returns {walk} (line 50)");
                }

                return walk;
            }
        }

        res.Start = exit;

        string side = Loc.T(wantedTerminal == DtpKind.Strainer ? "dtp_side_intake" : "dtp_side_outlet");
        var visited = new HashSet<DtpPiece> { pump };
        float tol = ModSettings.SnapTolerance.Value;

        for (int step = 0; step < ModSettings.MaxChainPieces.Value; step++)
        {
            DtpPiece next = null;
            Transform entry = null;
            float best = tol;
            foreach (DtpPiece p in DtpPiece.All)
            {
                if (p == null || visited.Contains(p))
                {
                    continue;
                }

                foreach (Transform s in p.Snaps)
                {
                    if (s == null)
                    {
                        continue;
                    }

                    float d = Vector3.Distance(s.position, exit.position);
                    if (d < best)
                    {
                        best = d;
                        next = p;
                        entry = s;
                    }
                }
            }

            if (next == null)
            {
                res.Reason = step == 0 ? Loc.T("dtp_h_nothing", side) : Loc.T("dtp_h_thin_air", side);
                {
                    HoseWalk walkResult = res;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("HoseNetwork.Walk:73", Number2,
                            $"HoseNetwork.Walk: returns {walkResult} (line 73)");
                    }

                    return walkResult;
                }
            }

            visited.Add(next);

            if (next.Kind == wantedTerminal)
            {
                res.Ok = true;
                res.Terminal = next;
                res.TerminalEntry = entry;
                {
                    HoseWalk walkValue = res;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("HoseNetwork.Walk:77", Number2,
                            $"HoseNetwork.Walk: returns {walkValue} (line 77)");
                    }

                    return walkValue;
                }
            }

            if (next.Kind == DtpKind.Strainer || next.Kind == DtpKind.Nozzle || next.Kind == DtpKind.Pump)
            {
                res.Reason = Loc.T(wantedTerminal == DtpKind.Strainer
                    ? "dtp_h_must_end_strainer"
                    : "dtp_h_must_end_nozzle");
                {
                    HoseWalk walk2 = res;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("HoseNetwork.Walk:81", Number2, $"HoseNetwork.Walk: returns {walk2} (line 81)");
                    }

                    return walk2;
                }
            }

            Transform other = null; // continue through the far end of this hose/elbow
            foreach (Transform s in next.Snaps)
            {
                if (s != null && s != entry)
                {
                    other = s;
                    break;
                }
            }

            if (other == null)
            {
                res.Reason = Loc.T("dtp_h_broken");
                {
                    HoseWalk walk3 = res;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("HoseNetwork.Walk:86", Number2, $"HoseNetwork.Walk: returns {walk3} (line 86)");
                    }

                    return walk3;
                }
            }

            res.Links.Add(new HoseLink { Piece = next, Entry = entry, Exit = other });
            exit = other;
        }

        res.Reason = Loc.T("dtp_h_too_long", side);
        {
            HoseWalk walk4 = res;
            if (RuleLog.IsOn())
            {
                ModLog.Every("HoseNetwork.Walk:91", Number2, $"HoseNetwork.Walk: returns {walk4} (line 91)");
            }

            return walk4;
        }
    }
}
