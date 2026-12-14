// PumpLever.cs - / The pump prefab's lever Animator: sets a parameter whatever its declared type is ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// The pump prefab's lever Animator: sets a parameter whatever its declared type is (bool or trigger) and warns once
/// about a missing one.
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
internal sealed class PumpLever
{
    private const double Number2 = 2d;

    private readonly Animator _anim;

    // Animator.parameters allocates a new array on every access and Set runs several times per frame, so the declared
    // types are cached.
    private readonly Dictionary<string, AnimatorControllerParameterType> _paramTypes = new();
    private readonly HashSet<string> _paramWarned = new();
    private RuntimeAnimatorController _paramsFor;

    internal PumpLever(Animator anim)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpLever.PumpLever(anim={anim})");
        }

        _anim = anim;
    }

    internal void Set(string param, bool value)
    {
        if (_anim == null || _anim.runtimeAnimatorController == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpLever.Set:22", Number2,
                    $"PumpLever.Set: returns (line 33) - inputs (param={param}, value={value})");
            }

            return;
        }

        if (_paramsFor != _anim.runtimeAnimatorController)
        {
            _paramsFor = _anim.runtimeAnimatorController;
            _paramTypes.Clear();
            foreach (AnimatorControllerParameter ap in _anim.parameters)
            {
                _paramTypes[ap.name] = ap.type;
            }
        }

        AnimatorControllerParameterType type;
        if (_paramTypes.TryGetValue(param, out type))
        {
            if (type == AnimatorControllerParameterType.Trigger)
            {
                if (value)
                {
                    _anim.SetTrigger(param);
                }
                else
                {
                    _anim.ResetTrigger(param);
                }
            }
            else
            {
                _anim.SetBool(param, value);
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpLever.Set:37", Number2,
                        $"PumpLever.Set: returns (line 72) - inputs (param={param}, value={value})");
                }

                return;
            }
        }

        if (_paramWarned.Add(param))
        {
            ModLog.Warn("Pump animator has no parameter '" + param + "'");
        }
    }

    internal string Describe()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpLever.Describe: animator={_anim != null}");
        }

        if (_anim == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpLever.Describe: returns \"no Animator\" (line 96) - animator={_anim != null}");
            }

            return "no Animator";
        }

        string s = _anim.runtimeAnimatorController == null ? "no controller" : _anim.runtimeAnimatorController.name;
        foreach (AnimatorControllerParameter p in _anim.parameters)
        {
            s += " [" + p.name + ":" + p.type + "]";
        }

        {
            string describe = s;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpLever.Describe: returns {describe} (line 112)");
            }

            return describe;
        }
    }
}
