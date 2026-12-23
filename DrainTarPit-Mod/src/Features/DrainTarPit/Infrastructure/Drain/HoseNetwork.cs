// HoseNetwork.cs - Follows hose pieces from a pump snap point to the strainer (intake) or nozzle ...

using System.Collections.Generic;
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
internal static class HoseNetwork
{
    private const double LogSeconds = 2d;

    internal static ChainResult Trace(DtpPiece pump, string snapKey, DtpKind wantedTerminal)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Trace", LogSeconds,
                $"HoseNetwork.Trace(pump={pump}, snapKey={snapKey}, wantedTerminal={wantedTerminal})");
        }

        HoseWalk w = Walk(pump, snapKey, wantedTerminal);
        {
            var trace = new ChainResult { Ok = w.Ok, Reason = w.Reason, Terminal = w.Terminal, Pieces = w.Links.Count };
            if (RuleLog.IsOn())
            {
                ModLog.Every("HoseNetwork.Trace:40", LogSeconds, $"HoseNetwork.Trace: returns {trace} (line 40)");
            }

            return trace;
        }
    }

    /// The pump's snap point whose name contains snapKey (null when it has none).
    private static Transform SnapNamed(DtpPiece pump, string snapKey)
    {
        Transform found = null;
        foreach (Transform s in pump.Snaps)
        {
            if (s != null && s.name.ToLowerInvariant().Contains(snapKey))
            {
                found = s;
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.SnapNamed", LogSeconds,
                $"HoseNetwork.SnapNamed: returns {found} (pump={pump}, snapKey={snapKey})");
        }

        return found;
    }

    /// The piece (not visited yet) with a snap point nearest to `exit`, within the snap tolerance; entry = that snap.
    private static DtpPiece Closest(HashSet<DtpPiece> visited, Transform exit, out Transform entry)
    {
        DtpPiece next = null;
        entry = null;
        float best = ModSettings.SnapTolerance.Value;
        foreach (DtpPiece p in DtpPiece.All)
        {
            if (p == null || visited.Contains(p))
            {
                continue;
            }

            foreach (Transform s in p.Snaps)
            {
                float d = s == null ? float.MaxValue : Vector3.Distance(s.position, exit.position);
                if (d < best)
                {
                    best = d;
                    next = p;
                    entry = s;
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Closest", LogSeconds,
                $"HoseNetwork.Closest: returns {next} (entry={entry}, best distance={best}, visited={visited.Count})");
        }

        return next;
    }

    /// The far end of a hose / elbow: its first snap point that is not the one the chain came in by.
    private static Transform FarSnap(DtpPiece piece, Transform entry)
    {
        Transform other = null;
        foreach (Transform s in piece.Snaps)
        {
            if (s != null && s != entry)
            {
                other = s;
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.FarSnap", LogSeconds,
                $"HoseNetwork.FarSnap: returns {other} (piece={piece}, entry={entry})");
        }

        return other;
    }

    private static string StopReason(DtpPiece next, DtpKind wantedTerminal)
    {
        string reason = null;
        if (next.Kind == DtpKind.Strainer || next.Kind == DtpKind.Nozzle || next.Kind == DtpKind.Pump)
        {
            reason = Loc.T(wantedTerminal == DtpKind.Strainer ? "dtp_h_must_end_strainer" : "dtp_h_must_end_nozzle");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.StopReason", LogSeconds,
                $"HoseNetwork.StopReason: returns {reason ?? "none"} (next={next}, wantedTerminal={wantedTerminal})");
        }

        return reason;
    }

    /// One step along the chain from `exit`. Returns true when the walk is over (res says how), false to go on.
    private static bool Advance(HoseWalk res, HashSet<DtpPiece> visited, ref Transform exit, DtpKind wantedTerminal,
        int step, string side)
    {
        Transform entry;
        DtpPiece next = Closest(visited, exit, out entry);
        bool done = true;
        if (next == null)
        {
            res.Reason = step == 0 ? Loc.T("dtp_h_nothing", side) : Loc.T("dtp_h_thin_air", side);
        }
        else if (next.Kind == wantedTerminal)
        {
            visited.Add(next);
            res.Ok = true;
            res.Terminal = next;
            res.TerminalEntry = entry;
        }
        else
        {
            visited.Add(next);
            res.Reason = StopReason(next, wantedTerminal);
            Transform other = res.Reason == null ? FarSnap(next, entry) : null; // through the far end of the hose/elbow
            if (res.Reason == null && other == null)
            {
                res.Reason = Loc.T("dtp_h_broken");
            }

            if (res.Reason == null)
            {
                res.Links.Add(new HoseLink { Piece = next, Entry = entry, Exit = other });
                exit = other;
                done = false;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Advance", LogSeconds,
                $"HoseNetwork.Advance: returns {done} (step={step}, next={next}, ok={res.Ok}, reason={res.Reason})");
        }

        return done;
    }

    internal static HoseWalk Walk(DtpPiece pump, string snapKey, DtpKind wantedTerminal)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Walk", LogSeconds,
                $"HoseNetwork.Walk(pump={pump}, snapKey={snapKey}, wantedTerminal={wantedTerminal})");
        }

        var res = new HoseWalk();
        Transform exit = SnapNamed(pump, snapKey);
        if (exit == null)
        {
            res.Reason = Loc.T("dtp_h_no_snap", Loc.T("dtp_side_" + snapKey));
            if (RuleLog.IsOn())
            {
                ModLog.Every("HoseNetwork.Walk:50", LogSeconds, $"HoseNetwork.Walk: returns {res} (line 50)");
            }

            return res;
        }

        res.Start = exit;
        string side = Loc.T(wantedTerminal == DtpKind.Strainer ? "dtp_side_intake" : "dtp_side_outlet");
        var visited = new HashSet<DtpPiece> { pump };
        bool done = false;
        for (int step = 0; step < ModSettings.MaxChainPieces.Value && !done; step++)
        {
            done = Advance(res, visited, ref exit, wantedTerminal, step, side);
        }

        if (!done)
        {
            res.Reason = Loc.T("dtp_h_too_long", side);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseNetwork.Walk:91", LogSeconds,
                $"HoseNetwork.Walk: returns {res} (line 91) - ok={res.Ok}, reason={res.Reason}");
        }

        return res;
    }
}
