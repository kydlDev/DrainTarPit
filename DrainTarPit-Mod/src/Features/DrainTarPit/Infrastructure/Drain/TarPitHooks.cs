// TarPitHooks.cs - Harmony hooks on LiquidVolume (Awake / Update / OnDestroy / GetSurface) and the RPC ...

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using static DrainTarPit.Drain.TarPitDrain;
using static DrainTarPit.Drain.TarPits;

namespace DrainTarPit.Drain;

/// <summary>
///     Harmony hooks on LiquidVolume (Awake / Update / OnDestroy / GetSurface) and the RPC registration. T-069: what
///     the pools need (deposits, walls, films, runoff, mesh) is done by the WaterAndTarPools mod through PoolHooks
///     (VolumeRegister / VolumeUpdate / VolumeDestroyed).
/// </summary>
internal static partial class TarPitHooks
{
    private const double LogSeconds = 2d;

    // --- Harmony hooks ------------------------------------------------------------------------------------------ The
    // three RPCs live on the pit's ZNetView. ZNetView.Register throws on a duplicate, and the ZDO may not exist yet
    // when LiquidVolume.Awake runs (component order), so registration is retried from Update until it has happened
    // exactly once per volume.
    private static readonly HashSet<LiquidVolume> Registered = new();

    /// Bug #2: callers that send an RPC right after spawning a pool ask first. Expected outcome: the volume is in the
    /// registered set afterwards.
    internal static bool TryRegister(LiquidVolume vol)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitHooks.TryRegister(vol={vol})");
        }

        EnsureRegistered(vol);
        {
            bool tryRegister = vol != null && Registered.Contains(vol);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitHooks.TryRegister: returns {tryRegister} (line 29)");
            }

            return tryRegister;
        }
    }

    private static void EnsureRegistered(LiquidVolume vol)
    {
        if (vol == null || Registered.Contains(vol))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitHooks.EnsureRegistered:34", LogSeconds,
                    $"TarPitHooks.EnsureRegistered: returns (line 34) - inputs (vol={vol})");
            }

            return;
        }

        ZNetView nv = Nview(vol);
        if (nv == null || !nv.IsValid() || nv.GetZDO() == null)
        {
            ModLog.Verbose("TarPits: RPCs of '" + vol.name + "' not registered yet, " +
                           (nv == null ? "no ZNetView" : "its ZDO does not exist yet") + " (retried every frame)");
            return;
        }

        Registered.Add(vol);
        nv.Register<ZPackage>(RpcDrain, (sender, pkg) => OnDrainRequest(vol, sender, pkg));
        nv.Register<ZPackage>(RpcDrained, (sender, pkg) => OnDrained(vol, sender, pkg));
        int more = PoolHooks.RaiseRegister(vol, nv); // WaterAndTarPools: the deposit RPC
        ModLog.Verbose("TarPits: RPCs registered on '" + vol.name + "' @ " + vol.transform.position.ToString("0") +
                       (more > 0 ? " (+ " + more + " pool handler(s))" : ""));
    }

    // LiquidVolume.GetSurface clamps the point to the grid (GetDepth / GetHeight clamp), so an object that the volume's
    // trigger still tracks while it is OUTSIDE the grid (stale trigger state, a trigger bigger than the grid) got the
    // surface height of the nearest edge cell: standing 30 m from a pump pool the player was 'swimming in tar'. Outside
    // the grid there is no liquid.
}
