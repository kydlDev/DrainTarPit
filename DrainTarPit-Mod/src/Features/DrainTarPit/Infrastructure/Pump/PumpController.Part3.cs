// PumpController.Part3.cs - more members of PumpController (class split: no class over 500 lines)

using DrainTarPit.Core;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

public partial class PumpController : MonoBehaviour, Hoverable, Interactable
{
    // Starts a phase: the player's clip and the lever's animator parameter change in this same call, so both begin
    // on the same frame. (Enter: lever "active" -> Enter; Push: lever "pump" trigger -> Push then Pull by itself;
    // Cycle: lever "pumping" -> Cycle loop; Exit: lever "active" off -> Exit.) user-approved suppression (2026-12-15),
    // DrainTarPit pump code only: behaviour must not change
#pragma warning disable S1541
    private void StartPhase()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.StartPhase", Number2,
                $"PumpController.StartPhase: phase={_phase}, started={_phaseStarted}");
        }

        _phaseStarted = true;
        string clip = PumpClips.ClipOf(_phase);
        _net.WritePhase(_phase);
        if (clip != null)
        {
            PlayerPumpAnimations.Play(_user, clip);
        }

        bool loops = _phase == PumpPhase.Idle || _phase == PumpPhase.Cycle;
        _phaseEnd = 0f;
        if (clip != null)
        {
            _phaseEnd = loops ? float.MaxValue : Time.time + Mathf.Max(Number0p1, PlayerPumpAnimations.Length(clip));
        }

        switch (_phase)
        {
            case PumpPhase.Enter:
                SetActive(true);
                break;
            case PumpPhase.Push:
                Stroke();
                break;
            case PumpPhase.Exit:
                SetActive(false);
                break;
            case PumpPhase.Cycle:
                _cycleLen = PlayerPumpAnimations.Length("pumpcycle");
                if (_cycleLen < Number0p2)
                {
                    _cycleLen = ModSettings.CycleStrokeSeconds.Value;
                }

                _cycleCheckAt = Time.time + _cycleLen - CycleLead;
                _cycleStopping = false;
                SetPumping(true);
                break;
            default:
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PumpController.StartPhase: phase {_phase} starts nothing extra");
                }

                break;
        }
    }
#pragma warning restore S1541

    /// True when the player is no longer on the pump (left by some other route, or pushed too far away): the exit has
    /// been handled here.
    private bool PlayerLeft()
    {
        bool left = true;
        if (_user == null || _user.IsDead() || !_user.IsAttached() ||
            FAttachPoint.GetValue(_user) as Transform != StandPoint)
        {
            // left by some other route (teleport, another attach, destroyed, logout)
            ModLog.Info("Pump: player is no longer attached to the pump (dead=" + (_user != null && _user.IsDead()) +
                        ", attached=" + (_user != null && _user.IsAttached()) + ")");
            OnDetached();
        }
        else if (StandPoint != null && Vector3.Distance(_user.transform.position, StandPoint.position) >
                 ModSettings.MaxPumpDistance.Value)
        {
            // pushed / pulled away from the pump
            ModLog.Info($"Pump: player is too far from the stand point - stepping off (phase={_phase})");
            FinishExit();
        }
        else
        {
            left = false;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.PlayerLeft", Number2,
                $"PumpController.PlayerLeft: returns {left} (phase={_phase})");
        }

        return left;
    }

    // continuous pumping: one drain per loop; the decision to go on (or stop) is made just before the loop ends, so the
    // lever's Cycle state (which only leaves at the end of a loop) and the player clip end together user-approved
    // suppression (2026-12-15), DrainTarPit pump code only: behaviour must not change
#pragma warning disable S1541
    private void ContinueCycle()
    {
        if (_phaseStarted && _phase == PumpPhase.Cycle && !_cycleStopping && Time.time >= _cycleCheckAt)
        {
            bool go = _wantCycle && !_exitRequested;
            if (go && (!TryStroke(_user, PumpClips.CycleTiming(CycleLead)) || _lastDry))
            {
                go = false;
                _wantCycle = false;
                _blockCycle = true;
            } // message was shown

            if (go)
            {
                _cycleCheckAt += _cycleLen;
            }
            else
            {
                _cycleStopping = true;
                SetPumping(false);
                _phaseEnd = _cycleCheckAt + CycleLead;
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.ContinueCycle", Number2,
                    $"PumpController.ContinueCycle: go={go}, stopping={_cycleStopping}, nextCheck={_cycleCheckAt}");
            }
        }
    }
#pragma warning restore S1541

    /// The current phase has run its course: Exit finishes (true), Push goes on to Pull, the rest go back to Idle.
    private bool PhaseEnded()
    {
        bool finished = _phase == PumpPhase.Exit;
        if (finished)
        {
            FinishExit();
        }
        else if (_phase == PumpPhase.Push)
        {
            SetPhase(PumpPhase.Pull); // the lever goes Push -> Pull on its own
        }
        else
        {
            SetPhase(PumpPhase.Idle); // Enter / Pull / Cycle finished
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.PhaseEnded", Number2,
                $"PumpController.PhaseEnded: returns {finished} (phase={_phase})");
        }

        return finished;
    }

    /// Idle = ready for the next thing; whatever is picked starts in this same frame.
    private void PickNext()
    {
        if (_exitRequested)
        {
            SetPhase(PumpPhase.Exit);
        }
        else if (_wantCycle)
        {
            if (TryStroke(_user, PumpClips.CycleTiming(0f)) && !_lastDry)
            {
                SetPhase(PumpPhase.Cycle);
            }
            else
            {
                _wantCycle = false;
                _blockCycle = true;
            }
        }
        else if (Time.time < _queuedUntil)
        {
            _queuedUntil = 0f;
            if (TryStroke(_user))
            {
                SetPhase(PumpPhase.Push);
            }
        }
        else
        {
            // nothing queued: stay Idle
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.PickNext", Number2,
                $"PumpController.PickNext: phase={_phase}, exit={_exitRequested}, cycle={_wantCycle}");
        }
    }

    private void UserUpdate()
    {
        string outcome = "left the pump";
        if (!PlayerLeft())
        {
            ReadHold();
            outcome = AdvancePhase();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.UserUpdate:done", Number2,
                $"PumpController.UserUpdate: returns {outcome} (phase={_phase}, exit={_exitRequested})");
        }
    }

    /// Detects the player animations, then moves the pump on: ends a finished phase, picks the next, starts it.
    // user-approved suppression (2026-12-15), DrainTarPit pump code only: behaviour must not change
#pragma warning disable S3776
    private string AdvancePhase()
    {
        string outcome = "running";
        if (!PlayerPumpAnimations.Ready)
        {
            PlayerPumpAnimations.TryDetect(_user);
        }

        if (!PlayerPumpAnimations.Ready)
        {
            if (_exitRequested)
            {
                FinishExit();
            }

            outcome = "animations not ready";
        }
        else
        {
            ContinueCycle();
            if (_phaseStarted && Time.time >= _phaseEnd && PhaseEnded())
            {
                outcome = "phase ended";
            }
            else
            {
                if (_phase == PumpPhase.Idle)
                {
                    PickNext();
                }

                if (!_phaseStarted)
                {
                    StartPhase();
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.AdvancePhase", Number2,
                $"PumpController.AdvancePhase: returns {outcome} (phase={_phase})");
        }

        return outcome;
    }
#pragma warning restore S3776

    // puts the fingers back once the hands are off the handle
    private void ReleaseIk()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.ReleaseIk", Number2,
                $"PumpController.ReleaseIk: ik player={_ikPlayer != null}");
        }

        if (_ikPlayer == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.ReleaseIk:382", Number2,
                    $"PumpController.ReleaseIk: returns (line 1010) - when _ikPlayer == null: _ikPlayer={_ikPlayer}");
            }

            return;
        }

        PumpHandIK.Release(_ikPlayer);
        _ikPlayer = null;
    }

    // --- pumping --------------------------------------------------------------------------------------------------
    // One stroke: stamina, validate hoses + pit, ask the pit owner to remove tar (the tar pours out at the nozzle when
    // the owner confirms), count it. false = nothing happened (no stamina / invalid setup, the reason is shown).
    private bool TryStroke(Humanoid user)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.TryStroke", Number2, $"PumpController.TryStroke(user={user})");
        }

        return TryStroke(user, PumpClips.TapTiming());
    }

    private bool TryStroke(Humanoid user, PumpFx.StrokeTiming soundTiming)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.TryStroke", Number2,
                $"PumpController.TryStroke(user={user}, soundTiming={soundTiming})");
        }

        {
            bool result = PumpStroke.Try(_piece, _nview, _fxPoint, user, soundTiming, ref _lastDry);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.TryStroke:395", Number2,
                    $"PumpController.TryStroke: returns {result} (line 1042)");
            }

            return result;
        }
    }

    internal static void Tell(Humanoid user, string msg)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.Tell", Number2, $"PumpController.Tell(user={user}, msg={msg})");
        }

        if (user != null && !string.IsNullOrEmpty(msg))
        {
            user.Message(MessageHud.MessageType.Center, msg);
        }
    }
}
