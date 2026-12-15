// TarFlow.Part3.cs - more members of TarFlow (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrainTarPit.Effects;

internal static partial class TarFlow
{
    private static Material Mat(PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Mat", Number23, $"Timed.Mat(liquid={liquid})");
        }

        if (liquid == PumpLiquid.Water)
        {
            Material mat = WaterMat(PoolHooks.ColourFor(null, null, null));
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:371", Number23, $"Timed.Mat: returns {mat} (line 371)");
            }

            return mat;
        }

        if (_mat != null)
        {
            Material matResult = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:382", Number23, $"Timed.Mat: returns {matResult} (line 382)");
            }

            return matResult;
        }

        _mat = BuildTarMaterial();
        {
            Material matValue = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:406", Number23, $"Timed.Mat: returns {matValue} (line 406)");
            }

            return matValue;
        }
    }

    private sealed class Path
    {
        private const double Number22 = 2d;
        private const float Epsilon0p002 = 0.002f;

        internal readonly List<float> Cum = new();
        internal readonly List<Vector3> Pts = new();
        internal float Length;

        internal void Add(Vector3 p)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Path.Add", Number22, $"Path.Add(p={p})");
            }

            if (Pts.Count > 0)
            {
                float d = Vector3.Distance(Pts[Pts.Count - 1], p);
                if (d < Epsilon0p002)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Path.Add:790", Number22, $"Path.Add: returns (line 790) - inputs (p={p})");
                    }

                    return;
                }

                Length += d;
            }

            Pts.Add(p);
            Cum.Add(Length);
        }
    }

    private sealed class Slug
    {
        internal Path A, B;
        internal bool Claimed, NoPour;
        internal GameObject Go;
        internal Mesh Mesh;
        internal DtpPiece Pump;
        internal float T0, Total;
    }

    private sealed class Timed
    {
        internal float DueAt;
        internal Action Run;
    }
}

internal sealed class TarFlowRunner : MonoBehaviour
{
    private const double Number2 = 2d;

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarFlowRunner.Update", Number2, $"TarFlowRunner.Update(): tick={Environment.TickCount}");
        }

        TarFlow.Tick();
    }
}
