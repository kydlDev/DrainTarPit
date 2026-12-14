// PumpStand.cs - / Where the mounted player stands: stand_point at its prefab position + the configured ...

using System;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Where the mounted player stands: stand_point at its prefab position + the configured offsets (StandHeight /
/// StandForward / StandSide)
/// + the AutoReach shift. The player is attached to stand_point, so moving it moves the player.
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
internal sealed class PumpStand
{
    private const double Number2 = 2d;
    private const float Epsilon0p001 = 0.001f;
    private const float Epsilon0p005 = 0.005f;
    private const float Epsilon0p0001 = 0.0001f;

    private readonly bool _baseKnown;
    private readonly Vector3 _baseLocal; // stand_point's local position as authored in the prefab
    private readonly Transform _lever; // interact_point, the lever handle
    private readonly Transform _point; // stand_point

    private float
        _autoStep, _autoRaise; // AutoReach: extra metres towards the lever / up so both hands reach the handle

    private Vector3 _fwd = Vector3.forward; // horizontal direction player -> lever, fixed when mounting
    private float _pendingNeed; // AutoReach shortfall seen during a stroke, applied when the pose is calm

    internal PumpStand(Transform point, Transform lever)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpStand.PumpStand(point={point}, lever={lever})");
        }

        _point = point;
        _lever = lever;
        if (point != null)
        {
            _baseLocal = point.localPosition;
            _baseKnown = true;
        }
    }

    private Vector3 BaseWorld()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStand.BaseWorld", Number2,
                $"PumpStand.BaseWorld: point={_point != null}, base known={_baseKnown}");
        }

        if (_point == null)
        {
            Vector3 baseWorld = Vector3.zero;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpStand.BaseWorld:52", Number2, $"PumpStand.BaseWorld: returns {baseWorld} (line 52)");
            }

            return baseWorld;
        }

        {
            Vector3 baseWorldResult = _point.parent != null && _baseKnown
                ? _point.parent.TransformPoint(_baseLocal)
                : _point.position;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpStand.BaseWorld:64", Number2,
                    $"PumpStand.BaseWorld: returns {baseWorldResult} (line 64)");
            }

            return baseWorldResult;
        }
    }

    /// Turns the stand point towards the lever, forgets the old AutoReach shift and moves it to the configured spot.
    internal void Begin()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStand.Begin", Number2,
                $"PumpStand.Begin: point={_point != null}, face pump={ModSettings.FacePump.Value}");
        }

        if (ModSettings.FacePump.Value && _lever != null)
        {
            Vector3 dir = _lever.position - _point.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > Epsilon0p0001)
            {
                _point.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) *
                                  Quaternion.Euler(0f, ModSettings.StandYawOffset.Value, 0f);
            }
        }

        ResetAuto();
        if (_lever != null && _point != null)
        {
            Vector3 toLever = _lever.position - BaseWorld();
            toLever.y = 0f;
            if (toLever.sqrMagnitude > Epsilon0p0001)
            {
                _fwd = toLever.normalized;
            }
        }

        Apply();
    }

    /// The player left: back to the prefab position.
    internal void End()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStand.End", Number2, $"PumpStand.End(): tick={Environment.TickCount}");
        }

        ResetAuto();
        Restore();
    }

    private void ResetAuto()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStand.ResetAuto", Number2, $"PumpStand.ResetAuto(): tick={Environment.TickCount}");
        }

        _autoStep = 0f;
        _autoRaise = 0f;
        _pendingNeed = 0f;
    }

    internal void Restore()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpStand.Restore: point={_point != null}, base known={_baseKnown}");
        }

        if (_point != null && _baseKnown)
        {
            _point.localPosition = _baseLocal;
        }
    }

    private void Apply()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStand.Apply", Number2,
                $"PumpStand.Apply: point={_point != null}, auto raise={_autoRaise}");
        }

        if (_point == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpStand.Apply:66", Number2,
                    $"PumpStand.Apply: returns (line 146) - when _point == null: _point={_point}");
            }

            return;
        }

        var side = Vector3.Cross(Vector3.up, _fwd); // the player's right while facing the lever
        float up = ModSettings.StandHeight.Value + _autoRaise;
        _point.position = BaseWorld() + Vector3.up * up + _fwd * (ModSettings.StandForward.Value + _autoStep) +
                          side * ModSettings.StandSide.Value;
    }

    /// Hands can only stretch so far: if the handle (at the top of the stroke) is out of reach, step the player towards
    /// the lever until it is, and only then lift him a little. Only ever grows. The player must not slide while
    /// pumping: during Push / Pull / Cycle the shortfall is only remembered and applied in the calm Enter / Idle
    /// phases, so after a stroke or two nothing moves any more.
    internal void AutoReach(float need, PumpPhase phase)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStand.AutoReach", Number2, $"PumpStand.AutoReach(need={need}, phase={phase})");
        }

        if (!ModSettings.AutoReach.Value || _point == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpStand.AutoReach:78", Number2,
                    $"PumpStand.AutoReach: returns (line 174) - inputs (need={need}, phase={phase})");
            }

            return;
        }

        if (phase == PumpPhase.Push || phase == PumpPhase.Pull || phase == PumpPhase.Cycle)
        {
            if (need > _pendingNeed)
            {
                _pendingNeed = need;
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpStand.AutoReach:82", Number2,
                        $"PumpStand.AutoReach: returns (line 191) - inputs (need={need}, phase={phase})");
                }

                return;
            }
        }

        if (phase == PumpPhase.Exit)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpStand.AutoReach:84", Number2,
                    $"PumpStand.AutoReach: returns (line 203) - inputs (need={need}, phase={phase})");
            }

            return;
        }

        need = Mathf.Max(need, _pendingNeed);
        if (need <= Epsilon0p005)
        {
            _pendingNeed = 0f;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpStand.AutoReach:86", Number2,
                        $"PumpStand.AutoReach: returns (line 217) - inputs (need={need}, phase={phase})");
                }

                return;
            }
        }

        float d = Mathf.Min(need, 0.5f * Time.deltaTime); // smooth, at most 0.5 m/s
        float stepRoom = ModSettings.MaxAutoStep.Value - _autoStep,
            raiseRoom = ModSettings.MaxAutoRaise.Value - _autoRaise;
        if (stepRoom > Epsilon0p001)
        {
            _autoStep += Mathf.Min(d, stepRoom);
        }
        else if (raiseRoom > Epsilon0p001)
        {
            _autoRaise += Mathf.Min(d, raiseRoom);
        }
        else
        {
            _pendingNeed = 0f;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpStand.AutoReach:91", Number2,
                        $"PumpStand.AutoReach: returns (line 242) - inputs (need={need}, phase={phase})");
                }

                return;
            }
        } // limits reached: nothing more to do

        _pendingNeed = Mathf.Max(0f, _pendingNeed - d);
        Apply();
    }
}
