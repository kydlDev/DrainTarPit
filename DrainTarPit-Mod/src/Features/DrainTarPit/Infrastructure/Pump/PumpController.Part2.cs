// PumpController.Part2.cs - more members of PumpController (class split: no class over 500 lines)

using System;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

public partial class PumpController : MonoBehaviour, Hoverable, Interactable
{
    public void Stroke()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.Stroke", LogSeconds,
                $"PumpController.Stroke: has user={_hasUser}, phase={_phase}");
        }

        _lever.Set("pump", true);
        ZDO z = Zdo;
        if (_hasUser && z != null && _nview.IsOwner())
        {
            z.Set(PumpZdo.PumpSeq, z.GetInt(PumpZdo.PumpSeq) + 1);
        }
    }

    /// Called by PumpObserver: the lever shows what the player on the pump does.
    internal void MirrorActive(bool on)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.MirrorActive", LogSeconds, $"PumpController.MirrorActive(on={on})");
        }

        IsActive = on;
        _lever.Set("active", on);
    }

    internal void ResetIkWeight()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.ResetIkWeight", LogSeconds,
                $"PumpController.ResetIkWeight(): tick={Environment.TickCount}");
        }

        _ikWeight = 0f;
    }

    // --- mounting -------------------------------------------------------------------------------------------------
    internal bool Mount(Player p)
    {
        if (p.IsAttached())
        {
            PumpUtil.Tell(p, Loc.T("dtp_msg_cant_use"));
            ModLog.Info($"Pump: mount refused, player {p.GetPlayerName()} is already attached to something");
            return false;
        }

        if (p.IsEncumbered())
        {
            PumpUtil.Tell(p, Loc.T("dtp_msg_too_heavy"));
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.Mount:543", LogSeconds,
                    $"PumpController.Mount: returns false (line 543) - inputs (p={p})");
            }

            return false;
        }

        _stand.Begin(); // face the lever, StandHeight / StandForward / StandSide

        PlayerPumpAnimations.BeginDetect(p);
        p.AttachStart(StandPoint, gameObject, true, false, false, ModSettings.AttachBool.Value,
            new Vector3(0f, 0.1f, 0f));
        if (!p.IsAttached())
        {
            ModLog.Warn($"Pump: AttachStart did not attach the player {p.GetPlayerName()}.");
            _stand.Restore();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.Mount:555", LogSeconds,
                    $"PumpController.Mount: returns false (line 555) - inputs (p={p})");
            }

            return false;
        }

        _user = p;
        _hasUser = true;
        Users[p] = this;
        _mountFrame = Time.frameCount;
        _exitRequested = false;
        _wantCycle = false;
        _cycleStopping = false;
        _queuedUntil = 0f;
        _noClipStrokeReadyAt = 0f;
        _ikWeight = 0f;
        _observer.ForgetRemote();
        _holdStart = -1f;
        _blockCycle = true; // the E that mounted may still be held: it must not start continuous pumping
        SetPhase(PumpPhase.Enter); // the lever's Enter animation starts together with the player's (StartPhase)
        ModLog.Info("Pump: " + p.GetPlayerName() + " mounted the pump (attach bool '" + ModSettings.AttachBool.Value +
                    "', clips ready: " + PlayerPumpAnimations.Ready + ")");
        return true;
    }

    /// Ask to leave. The Exit clip plays once the current stroke / loop is finished, so lever and player stay in sync.
    private void RequestExit()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.RequestExit", LogSeconds,
                $"PumpController.RequestExit(): tick={Environment.TickCount}");
        }

        if (_hasUser)
        {
            _exitRequested = true;
            _wantCycle = false;
            _queuedUntil = 0f;
        }
    }

    /// Called by the Player.AttachStop patch. false = swallow it (the Exit clip plays first, then we call it again).
    public bool AllowAttachStop()
    {
        if (_forceStop || !_hasUser || _destroying)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.AllowAttachStop:179", LogSeconds,
                    $"PumpController.AllowAttachStop: returns true (line 555) - when _forceStop || !_hasUser || " +
                    $"_destroying: _forceStop={_forceStop}, _hasUser={_hasUser}, _destroying={_destroying}");
            }

            return true;
        }

        if (_user == null || _user.IsDead())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.AllowAttachStop:180", LogSeconds,
                    $"PumpController.AllowAttachStop: returns true (line 567) - when _user == null || " +
                    $"_user.IsDead(): _user={_user}");
            }

            return true;
        } // death etc.: leave immediately

        if (!PlayerPumpAnimations.Ready)
        {
            ModLog.Info(
                $"Pump: stepping off without the Exit clip (attach clip was never detected, clips " +
                $"ready={PlayerPumpAnimations.Ready})");
            return true;
        }

        RequestExit();
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.AllowAttachStop:183", LogSeconds,
                    $"PumpController.AllowAttachStop: returns false (line 587) - phase={_phase}, exit " +
                    $"requested={_exitRequested}");
            }

            return false;
        }
    }

    /// Called after the player really left the stand point.
    public void OnDetached()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.OnDetached", LogSeconds,
                $"PumpController.OnDetached: has user={_hasUser}, phase={_phase}");
        }

        if (!_hasUser)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.OnDetached:190", LogSeconds,
                    $"PumpController.OnDetached: returns (line 609) - when !_hasUser: _hasUser={_hasUser}");
            }

            return;
        }

        Player p = _user;
        _hasUser = false;
        _user = null;
        _phase = PumpPhase.None;
        _phaseStarted = false;
        _exitRequested = false;
        _wantCycle = false;
        _cycleStopping = false;
        _ikWeight = 0f;
        _holdStart = -1f;
        if ((object)p != null)
        {
            Users.Remove(p);
            if (p != null)
            {
                PlayerPumpAnimations.Release(p);
            }
        }

        _stand.End();
        _net.Release(); // other clients stop mirroring
        _lever.Set("pumping", false);
        MirrorActive(false);
    }

    /// Leaves immediately, no Exit clip (damage, distance, destroyed pump, ...).
    private void FinishExit()
    {
        Player p = _user;
        _forceStop = true;
        try
        {
            if (p != null && p.IsAttached())
            {
                p.AttachStop();
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Pump: AttachStop failed (" + e.GetType().Name + "), releasing the player anyway");
        }
        finally
        {
            _forceStop = false;
        }

        OnDetached();
    }

    /// The mounted player got hurt: step off right away.
    public void OnUserDamaged()
    {
        if (!_hasUser)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.OnUserDamaged:214", LogSeconds,
                    $"PumpController.OnUserDamaged: returns (line 672) - when !_hasUser: _hasUser={_hasUser}");
            }

            return;
        }

        ModLog.Info($"Pump: player was hit - stepping off (phase={_phase})");
        FinishExit();
    }

    // --- input ---------------------------------------------------------------------------------------------------- E
    // pressed while mounted (Interact): one stroke when the pump is ready, otherwise the press is remembered for a
    // moment so tapping E in rhythm does not lose strokes.
    private void OnUsePressed()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.OnUsePressed: phase={_phase}, exit requested={_exitRequested}");
        }

        string outcome;
        if (_exitRequested || _phase == PumpPhase.Exit || _phase == PumpPhase.Cycle)
        {
            outcome = "ignored (exiting or cycling)";
        }
        else if (!PlayerPumpAnimations.Ready)
        {
            // clips not detected: still pump, the lever animator alone cannot overlap itself
            outcome = StrokeWithoutClips();
        }
        else if (_phase == PumpPhase.Idle)
        {
            if (TryStroke(_user))
            {
                SetPhase(PumpPhase.Push);
            }

            outcome = "idle: stroke tried";
        }
        else
        {
            _queuedUntil = Time.time + QueueSeconds; // Enter / Push / Pull still running
            outcome = "queued";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.OnUsePressed: returns {outcome} (phase={_phase}, exit " +
                           $"requested={_exitRequested})");
        }
    }

    private string StrokeWithoutClips()
    {
        string outcome = "waiting for the stroke to end";
        if (Time.time >= _noClipStrokeReadyAt)
        {
            outcome = "no stroke (not ready)";
            if (TryStroke(_user))
            {
                Stroke();
                _noClipStrokeReadyAt = Time.time + PumpClips.StrokeLength();
                outcome = "stroked";
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.StrokeWithoutClips: returns {outcome} (Time.time={Time.time}, " +
                           $"readyAt={_noClipStrokeReadyAt})");
        }

        return outcome;
    }

    // hold E = continuous pumping. Only the local player's button is read.
    private void ReadHold()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.ReadHold", LogSeconds,
                $"PumpController.ReadHold: hold started at {_holdStart}, wants cycle={_wantCycle}");
        }

        if (_user != Player.m_localPlayer || !PumpUtil.InputAllowed(_user))
        {
            _holdStart = -1f;
            _wantCycle = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.ReadHold:254", LogSeconds,
                        $"PumpController.ReadHold: returns (line 768) - when _user != Player.m_localPlayer || " +
                        $"!PumpUtil.InputAllowed(_user): _user={_user}, Player.m_localPlayer={Player.m_localPlayer}");
                }

                return;
            }
        }

        bool down = UseButtonDown();
        if (down && !_exitRequested)
        {
            if (_holdStart < 0f)
            {
                _holdStart = Time.time;
            }

            if (HoldReachedCycle())
            {
                _wantCycle = true;
            }
        }
        else
        {
            _holdStart = -1f;
            _wantCycle = false;
            _blockCycle = false;
        }
    }

    /// The Use button of the keyboard / mouse or the controller is held.
    private static bool UseButtonDown()
    {
        bool down = ZInput.GetButton("Use") || ZInput.GetButton("JoyUse");
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.UseButtonDown", LogSeconds, $"PumpController.UseButtonDown: returns {down}");
        }

        return down;
    }

    /// The hold has lasted long enough to start continuous pumping (and nothing blocks it).
    private bool HoldReachedCycle()
    {
        bool reached = !_blockCycle && Time.time - _holdStart >= ModSettings.HoldToCycleSeconds.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.HoldReachedCycle", LogSeconds,
                $"PumpController.HoldReachedCycle: returns {reached} (blockCycle={_blockCycle}, " +
                $"holdStart={_holdStart}, time={Time.time})");
        }

        return reached;
    }

    // --- player clip state machine --------------------------------------------------------------------------------
    public void StartCycle()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.StartCycle(): tick={Environment.TickCount}");
        }

        if (_hasUser && _phase == PumpPhase.Idle && TryStroke(_user, PumpClips.CycleTiming(0f)) && !_lastDry)
        {
            SetPhase(PumpPhase.Cycle);
        }
    }

    public void StopCycle()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.StopCycle(): tick={Environment.TickCount}");
        }

        _wantCycle = false;
        _blockCycle = true;
    }

    private void SetPhase(PumpPhase p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.SetPhase", LogSeconds, $"PumpController.SetPhase(p={p})");
        }

        _phase = p;
        _phaseStarted = false;
    }
}
