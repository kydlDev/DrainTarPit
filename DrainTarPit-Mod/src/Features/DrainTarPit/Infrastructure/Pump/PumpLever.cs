// PumpLever.cs - / The pump prefab's lever Animator: sets a parameter whatever its declared type is ...

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// The pump prefab's lever Animator: sets a parameter whatever its declared type is (bool or trigger) and warns once
/// about a missing one.
internal sealed class PumpLever
{
    private const double LogSeconds = 2d;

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
        string outcome;
        if (_anim == null || _anim.runtimeAnimatorController == null)
        {
            outcome = "no animator controller";
        }
        else
        {
            RefreshParams();
            AnimatorControllerParameterType type;
            if (_paramTypes.TryGetValue(param, out type))
            {
                Apply(param, type, value);
                outcome = "set";
            }
            else
            {
                outcome = "no such parameter";
                if (_paramWarned.Add(param))
                {
                    ModLog.Warn("Pump animator has no parameter '" + param + "'");
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpLever.Set:done", LogSeconds,
                $"PumpLever.Set: returns {outcome} - inputs (param={param}, value={value})");
        }
    }

    /// The parameter names and types are read again only when the animator's controller changed.
    private void RefreshParams()
    {
        bool changed = _paramsFor != _anim.runtimeAnimatorController;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpLever.RefreshParams", LogSeconds, $"PumpLever.RefreshParams: changed={changed}");
        }

        if (changed)
        {
            _paramsFor = _anim.runtimeAnimatorController;
            _paramTypes.Clear();
            foreach (AnimatorControllerParameter ap in _anim.parameters)
            {
                _paramTypes[ap.name] = ap.type;
            }
        }
    }

    private void Apply(string param, AnimatorControllerParameterType type, bool value)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpLever.Apply", LogSeconds, $"PumpLever.Apply(param={param}, type={type}, value={value})");
        }

        if (type != AnimatorControllerParameterType.Trigger)
        {
            _anim.SetBool(param, value);
        }
        else if (value)
        {
            _anim.SetTrigger(param);
        }
        else
        {
            _anim.ResetTrigger(param);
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
