// TarPitDrain.Part2.cs - more members of TarPitDrain (class split: no class over 500 lines)

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;

namespace DrainTarPit.Drain;

internal static partial class TarPitDrain
{
    internal static void RefillTick(LiquidVolume v, float dt)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RefillTick", Number2, $"TarPitDrain.RefillTick(v={v}, dt={dt})");
        }

        float minutes = ModSettings.RefillMinutes.Value;
        if (minutes <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:161", Number2,
                    $"TarPitDrain.RefillTick: returns (line 330) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:163", Number2,
                    $"TarPitDrain.RefillTick: returns (line 342) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        float t;
        RefillTimers.TryGetValue(v, out t);
        t += dt;
        if (t < Number22)
        {
            RefillTimers[v] = t;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:166", Number2,
                        $"TarPitDrain.RefillTick: returns (line 358) - inputs (v={v}, dt={dt})");
                }

                return;
            }
        }

        RefillTimers[v] = 0f;

        ZDO zdo = nv.GetZDO();
        if (ZdoKeys.Bool(zdo, ZPool, ZPoolOld))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:170", Number2,
                    $"TarPitDrain.RefillTick: returns (line 373) - inputs (v={v}, dt={dt})");
            }

            return;
        } // pools made from pumped tar do not seep back on their own (that would create tar)

        float baseline = ZdoKeys.Float(zdo, VarBaseline, VarBaselineOld);
        if (baseline <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:172", Number2,
                    $"TarPitDrain.RefillTick: returns (line 385) - inputs (v={v}, dt={dt})");
            }

            return;
        } // never drained

        List<float> d = Depths(v);
        using (Hold(v))
        {
            float scale2 = v.m_scale * v.m_scale;
            float depthSum = 0f;
            for (int i = 0; i < d.Count; i++)
            {
                if (d[i] > 0f)
                {
                    depthSum += d[i];
                }
            }

            float deficit = baseline - depthSum * scale2;
            if (deficit < Number0p01)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:181", Number2,
                        $"TarPitDrain.RefillTick: returns (line 410) - inputs (v={v}, dt={dt})");
                }

                return;
            } // full again

            long now = NowMs(), last = ZdoKeys.Long(zdo, VarRefillTime, VarRefillTimeOld);
            zdo.Set(VarRefillTime, now);
            SyncRevision(v);
            if (last <= 0L || now <= last)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:185", Number2,
                        $"TarPitDrain.RefillTick: returns (line 424) - inputs (v={v}, dt={dt})");
                }

                return;
            }

            float add = Mathf.Min(deficit, baseline / (minutes * 60f) * ((now - last) / 1000f));
            if (add <= 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:187", Number2,
                        $"TarPitDrain.RefillTick: returns (line 436) - inputs (v={v}, dt={dt})");
                }

                return;
            }

            if (depthSum > 0f)
            {
                float k = 1f + add / scale2 / depthSum; // raise every wet cell proportionally; the sim spreads it
                for (int i = 0; i < d.Count; i++)
                {
                    if (d[i] > 0f)
                    {
                        d[i] *= k;
                    }
                }
            }
            else
            {
                List<float> h = Heights(v);
                int stride = v.m_width + 1, best = -1;
                float bh = float.MaxValue;
                for (int y = 1; y < v.m_width; y++)
                {
                    for (int x = 1; x < v.m_width; x++)
                    {
                        if (h[y * stride + x] < bh)
                        {
                            bh = h[y * stride + x];
                            best = y * stride + x;
                        }
                    }
                }

                if (best >= 0)
                {
                    d[best] += add / scale2; // fully drained: seep back in at the lowest point
                }
            }

            FDirty.SetValue(v, true);
            FNeedsSaving.SetValue(v, true);
        }
    }
}
