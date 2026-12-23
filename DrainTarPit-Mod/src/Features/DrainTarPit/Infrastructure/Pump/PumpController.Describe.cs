// PumpController.Describe.cs - the debug text of a pump (state and animator) for the dtp console

using System;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

public partial class PumpController : MonoBehaviour, Hoverable, Interactable
{
    public string DescribeState()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.DescribeState: pump {name}");
        }

        ZDO z = Zdo;
        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PumpController.DescribeState: returns \"no ZDO\" (line 468) - pump {name}, zdo={z != null}");
            }

            return "no ZDO";
        }

        return "user=" + z.GetLong(PumpZdo.User) + " (" + z.GetString(PumpZdo.UserName) + ") owner=" +
               _nview.IsOwner() +
               " phase=" + (PumpPhase)z.GetInt(PumpZdo.Phase) + "#" + z.GetInt(PumpZdo.PhaseSeq) +
               " active=" + z.GetBool(PumpZdo.Active) + " pumping=" + z.GetBool(PumpZdo.Pumping) + " strokes=" +
               z.GetInt(PumpZdo.Strokes) +
               " local: hasUser=" + _hasUser + " observing=" + (_observer.Remote != null);
    }

    public string DescribeAnimator()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.DescribeAnimator", LogSeconds,
                $"PumpController.DescribeAnimator(): tick={Environment.TickCount}");
        }

        return _lever.Describe();
    }
}
