// PumpObserver.cs - / Another player is on the pump: mirrors the pump's ZDO on this client. The lever ...

using System;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Another player is on the pump: mirrors the pump's ZDO on this client. The lever follows DTP_active / DTP_pumping /
/// DTP_pumpSeq, the mounted player's clips follow DTP_phase / seq (the same clips, started when the change arrives),
/// the hands get the same IK.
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
internal sealed class PumpObserver
{
    private const double Number2 = 2d;

    private readonly Transform _fxPoint; // fx_outlet, for the droplet / sound effects
    private readonly PumpLever _lever;
    private readonly ZNetView _nview;
    private readonly PumpController _owner;
    private readonly DtpPiece _piece;
    private int _seenPhaseSeq = -1, _seenPumpSeq = -1, _seenStrokes = -1, _seenSplash = -1;

    internal PumpObserver(PumpController owner, ZNetView nview, DtpPiece piece, PumpLever lever, Transform fxPoint)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"PumpObserver.PumpObserver(owner={owner}, nview={nview}, piece={piece}, lever={lever}, " +
                $"fxPoint={fxPoint})");
        }

        _owner = owner;
        _nview = nview;
        _piece = piece;
        _lever = lever;
        _fxPoint = fxPoint;
    }

    /// The player mounted on this pump when that is somebody else (we only mirror).
    internal Player Remote { get; private set; }

    internal PumpPhase RemotePhase { get; private set; }

    /// The local player took the pump over: drop the mirrored player without releasing its clips.
    internal void ForgetRemote()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpObserver.ForgetRemote(): tick={Environment.TickCount}");
        }

        Remote = null;
    }

    internal void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.Update", Number2,
                $"PumpObserver.Update: headless={PieceSetup.Headless}, remote={Remote != null}");
        }

        if (PieceSetup.Headless)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpObserver.Update:37", Number2,
                    $"PumpObserver.Update: returns (line 63) - when PieceSetup.Headless: " +
                    $"PieceSetup.Headless={PieceSetup.Headless}");
            }

            return;
        } // dedicated server: nothing to show (mount arbitration is the RPC)

        ZDO z = _nview != null && _nview.IsValid() ? _nview.GetZDO() : null;
        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpObserver.Update:39", Number2,
                    $"PumpObserver.Update: returns (line 76) - when z == null: z={z}");
            }

            return;
        }

        long uid = z.GetLong(PumpZdo.User);
        Player me = Player.m_localPlayer;
        bool occupied = uid != 0L && !(me != null && uid == me.GetPlayerID()) && PumpZdo.IsAlive(uid);
        if (!occupied)
        {
            if (Remote != null || _seenPhaseSeq != -1 || _owner.IsActive)
            {
                End();
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpObserver.Update:43", Number2,
                        $"PumpObserver.Update: returns (line 96) - when Remote != null || _seenPhaseSeq != -1 || " +
                        $"_owner.IsActive: Remote={Remote}, _seenPhaseSeq={_seenPhaseSeq}, " +
                        $"_owner.IsActive={_owner.IsActive}");
                }

                return;
            }
        }

        var pl = Player.GetPlayer(uid);
        if (pl != Remote)
        {
            if (Remote != null)
            {
                PlayerPumpAnimations.Release(Remote);
            }

            Remote = pl;
            _seenPhaseSeq = -1;
        }

        _owner.MirrorActive(z.GetBool(PumpZdo.Active));
        _lever.Set("pumping", z.GetBool(PumpZdo.Pumping));
        var liquid = (PumpLiquid)z.GetInt(PumpZdo.Liquid, (int)PumpLiquid.Tar);
        int st = z.GetInt(PumpZdo.Strokes);
        if (_seenStrokes == -1)
        {
            _seenStrokes = st;
        }
        else if (st != _seenStrokes)
        {
            _seenStrokes = st;
            // the stroke counter of a continuous loop is raised shortly before that loop starts (PumpController
            // CycleLead 0.1 s); a tap starts at once
            PumpFx.StrokeTiming timing =
                RemotePhase == PumpPhase.Cycle ? PumpClips.CycleTiming(0.1f) : PumpClips.TapTiming();
            PumpFx.Stroke(_fxPoint, timing);
            TarFlow.Stroke(_piece, true, liquid);
        }
        else
        {
            // nothing else to do for this case
        }

        int sp = z.GetInt(PumpZdo.SplashSeq);
        if (_seenSplash == -1)
        {
            _seenSplash = sp;
        }
        else if (sp != _seenSplash)
        {
            _seenSplash = sp;
            Vector3 np = z.GetVec3(PumpZdo.Nozzle, Vector3.zero);
            // the liquid coming out at the nozzle, when this client's copy of the slug gets there
            if (np != Vector3.zero)
            {
                PumpFx.PourWhenArrives(_piece, np, z.GetVec3(PumpZdo.NozzleDir, Vector3.down),
                    z.GetFloat(PumpZdo.SplashVol, 1f), null, liquid);
            }
        }
        else
        {
            // nothing else to do for this case
        }

        int ps = z.GetInt(PumpZdo.PumpSeq);
        if (_seenPumpSeq == -1)
        {
            _seenPumpSeq = ps;
        }
        else if (ps != _seenPumpSeq)
        {
            _seenPumpSeq = ps;
            _lever.Set("pump", true);
        }
        else
        {
            // nothing else to do for this case
        }

        int seq = z.GetInt(PumpZdo.PhaseSeq);
        if (Remote != null && seq != _seenPhaseSeq)
        {
            if (!PlayerPumpAnimations.Ready)
            {
                PlayerPumpAnimations.TryDetect(Remote);
            }

            if (PlayerPumpAnimations.Ready)
            {
                RemotePhase = (PumpPhase)z.GetInt(PumpZdo.Phase);
                string clip = PumpClips.ClipOf(RemotePhase);
                if (clip != null)
                {
                    PlayerPumpAnimations.Play(Remote, clip);
                }

                _seenPhaseSeq = seq;
            }
        }
    }

    private void End()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.End", Number2, $"PumpObserver.End: remote={Remote != null}");
        }

        if (Remote != null)
        {
            PlayerPumpAnimations.Release(Remote);
        }

        Remote = null;
        _seenPhaseSeq = -1;
        _seenPumpSeq = -1;
        _seenStrokes = -1;
        _seenSplash = -1;
        RemotePhase = PumpPhase.None;
        _owner.ResetIkWeight();
        _lever.Set("pumping", false);
        _owner.MirrorActive(false);
    }
}
