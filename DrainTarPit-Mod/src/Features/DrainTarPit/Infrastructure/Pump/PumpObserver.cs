// PumpObserver.cs - / Another player is on the pump: mirrors the pump's ZDO on this client. The lever ...

using System;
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
internal sealed class PumpObserver
{
    private const double LogSeconds = 2d;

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
            ModLog.Every("PumpObserver.Update", LogSeconds,
                $"PumpObserver.Update: headless={PieceSetup.Headless}, remote={Remote != null}");
        }

        // dedicated server: nothing to show (mount arbitration is the RPC)
        ZDO z = MirrorSource();
        if (z != null)
        {
            long uid = z.GetLong(PumpZdo.User);
            bool occupied = OccupiedByOther(uid);
            if (occupied)
            {
                MirrorUser(z, uid);
            }
            else if (HasMirrorState())
            {
                End();
            }
            else
            {
                // nobody pumping and nothing mirrored: nothing to end
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpObserver.Update:done", LogSeconds,
                    $"PumpObserver.Update: occupied={occupied}, uid={uid}, remote={Remote}");
            }
        }
    }

    /// The pump's ZDO to mirror; null on a dedicated server or while the view is not valid.
    private ZDO MirrorSource()
    {
        ZDO z = !PieceSetup.Headless && _nview != null && _nview.IsValid() ? _nview.GetZDO() : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.MirrorSource", LogSeconds,
                $"PumpObserver.MirrorSource: returns zdo={z != null} (headless={PieceSetup.Headless})");
        }

        return z;
    }

    /// Somebody other than the local player is pumping (uid is alive).
    private static bool OccupiedByOther(long uid)
    {
        Player me = Player.m_localPlayer;
        bool occupied = uid != 0L && !(me != null && uid == me.GetPlayerID()) && PumpZdo.IsAlive(uid);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.OccupiedByOther", LogSeconds,
                $"PumpObserver.OccupiedByOther: returns {occupied} (uid={uid}, me={me != null})");
        }

        return occupied;
    }

    /// Anything mirrored that must be ended when nobody pumps.
    private bool HasMirrorState()
    {
        bool has = Remote != null || _seenPhaseSeq != -1 || _owner.IsActive;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.HasMirrorState", LogSeconds,
                $"PumpObserver.HasMirrorState: returns {has} (remote={Remote != null}, phaseSeq={_seenPhaseSeq})");
        }

        return has;
    }

    private void MirrorUser(ZDO z, long uid)
    {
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
        MirrorStroke(z, liquid);
        MirrorSplash(z, liquid);
        MirrorPump(z);
        MirrorPhase(z);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.MirrorUser", LogSeconds,
                $"PumpObserver.MirrorUser: uid={uid}, remote={Remote}, liquid={liquid}");
        }
    }

    private void MirrorStroke(ZDO z, PumpLiquid liquid)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.MirrorStroke", LogSeconds,
                $"PumpObserver.MirrorStroke: seen strokes={_seenStrokes}, liquid={liquid}");
        }
    }

    private void MirrorSplash(ZDO z, PumpLiquid liquid)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.MirrorSplash", LogSeconds,
                $"PumpObserver.MirrorSplash: seen splash={_seenSplash}, liquid={liquid}");
        }
    }

    private void MirrorPump(ZDO z)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.MirrorPump", LogSeconds, $"PumpObserver.MirrorPump: seen pump " +
                                                                $"seq={_seenPumpSeq}");
        }
    }

    private void MirrorPhase(ZDO z)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.MirrorPhase", LogSeconds,
                $"PumpObserver.MirrorPhase: seen phase seq={_seenPhaseSeq}, remote={Remote}");
        }
    }

    private void End()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpObserver.End", LogSeconds, $"PumpObserver.End: remote={Remote != null}");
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
