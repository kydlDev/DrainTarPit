// PumpMountNet.cs - / Who is on the pump. Mounting is arbitrated by the pump's current owner (RPC ...

using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Who is on the pump. Mounting is arbitrated by the pump's current owner (RPC DTP_Mount -> DTP_MountReply); the player
/// that gets it claims the ZDO and drives it. This class holds the handshake and the writes of the holder / phase /
/// lever flags into the ZDO.
internal sealed class PumpMountNet
{
    private const double LogSeconds = 2d;
    private const float AnswerTimeout = 3f;

    private readonly ZNetView _nview;
    private readonly PumpController _owner;
    private float _pendingUntil;

    internal PumpMountNet(PumpController owner, ZNetView nview)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpMountNet.PumpMountNet(owner={owner}, nview={nview})");
        }

        _owner = owner;
        _nview = nview;
    }

    internal ZDO Zdo => _nview != null && _nview.IsValid() ? _nview.GetZDO() : null;

    /// A mount request is waiting for the owner's answer.
    internal bool Pending { get; private set; }

    // RPCs are registered in Start: ZNetView.Awake (which creates / loads the ZDO) is guaranteed to have run by then.
    internal void Register()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpMountNet.Register: view={_nview != null}");
        }

        if (_nview != null && _nview.GetZDO() != null)
        {
            _nview.Register<ZPackage>(PumpZdo.RpcMount, OnMountRequest);
            _nview.Register<ZPackage>(PumpZdo.RpcMountReply, OnMountReply);
        }
    }

    /// True once when the request got no answer in time.
    internal bool TimedOut()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpMountNet.TimedOut", LogSeconds,
                $"PumpMountNet.TimedOut: pending={Pending}, until {_pendingUntil:0.0}, time={Time.time:0.0}");
        }

        if (!Pending || Time.time <= _pendingUntil)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpMountNet.TimedOut:37", LogSeconds,
                    $"PumpMountNet.TimedOut: returns false (line 57) - when !_pending || Time.time <= _pendingUntil: " +
                    $"_pending={Pending}, Time.time={Time.time}, _pendingUntil={_pendingUntil}");
            }

            return false;
        }

        Pending = false;
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpMountNet.TimedOut:39", LogSeconds,
                    $"PumpMountNet.TimedOut: returns true (line 69) - request timed out at {_pendingUntil:0.0}, " +
                    $"time={Time.time:0.0}");
            }

            return true;
        }
    }

    /// Name of the player that holds the pump, or null when it is free / the holder is gone / it is `me`.
    internal string OccupiedByOther(Player me)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpMountNet.OccupiedByOther(me={me})");
        }

        ZDO z = Zdo;
        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpMountNet.OccupiedByOther: returns null (line 90) - inputs (me={me})");
            }

            return null;
        }

        long id = z.GetLong(PumpZdo.User);
        if (id == 0L || (me != null && id == me.GetPlayerID()) || !PumpZdo.IsAlive(id))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpMountNet.OccupiedByOther: returns null (line 101) - inputs (me={me})");
            }

            return null;
        }

        {
            string result = z.GetString(PumpZdo.UserName, "someone");
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpMountNet.OccupiedByOther: returns {result} (line 111)");
            }

            return result;
        }
    }

    // Runs on the pump's owner: grants the pump to one player at a time.
    private void OnMountRequest(long sender, ZPackage pkg)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpMountNet.OnMountRequest(sender={sender}, pkg={pkg})");
        }

        long id = pkg.ReadLong();
        string name = pkg.ReadString();
        ZDO z = Zdo;
        bool ok = false;
        if (z != null)
        {
            long cur = z.GetLong(PumpZdo.User);
            ok = cur == 0L || cur == id || !PumpZdo.IsAlive(cur);
            if (ok)
            {
                z.Set(PumpZdo.User, id);
                z.Set(PumpZdo.UserName, name);
                z.Set(PumpZdo.Phase, 0);
                z.Set(PumpZdo.Active, false);
                z.Set(PumpZdo.Pumping, false);
            }
        }

        var reply = new ZPackage();
        reply.Write(ok);
        _nview.InvokeRPC(sender, PumpZdo.RpcMountReply, reply);
    }

    // Runs on the player that asked.
    private void OnMountReply(long sender, ZPackage pkg)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpMountNet.OnMountReply(sender={sender}, pkg={pkg})");
        }

        bool ok = pkg.ReadBool();
        if (!Pending)
        {
            if (ok)
            {
                Release();
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpMountNet.OnMountReply: returns (line 169) - inputs (sender={sender}, pkg={pkg})");
                }

                return;
            }
        } // answer came too late

        Pending = false;
        Player p = Player.m_localPlayer;
        if (!ok)
        {
            PumpUtil.Tell(p, Loc.T("dtp_msg_in_use"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpMountNet.OnMountReply: returns (line 185) - inputs (sender={sender}, pkg={pkg})");
                }

                return;
            }
        }

        if (p == null)
        {
            Release();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpMountNet.OnMountReply: returns (line 199) - inputs (sender={sender}, pkg={pkg})");
                }

                return;
            }
        }

        _nview.ClaimOwnership(); // from now on this client writes the pump's state
        if (!_owner.Mount(p))
        {
            Release();
        }
    }

    internal void RequestMount(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpMountNet.RequestMount(p={p})");
        }

        if (Zdo == null)
        {
            _owner.Mount(p);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PumpMountNet.RequestMount: returns (line 226) - inputs (p={p})");
                }

                return;
            }
        } // no ZDO (should not happen): local only

        Pending = true;
        _pendingUntil = Time.time + AnswerTimeout;
        var pkg = new ZPackage();
        pkg.Write(p.GetPlayerID());
        pkg.Write(p.GetPlayerName());
        _nview.InvokeRPC(PumpZdo.RpcMount, pkg);
    }

    /// Clears the holder + lever state in the ZDO (called by whoever holds the pump).
    internal void Release()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpMountNet.Release", LogSeconds, $"PumpMountNet.Release: view={_nview != null}");
        }

        ZDO z = Zdo;
        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpMountNet.Release:95", LogSeconds,
                    $"PumpMountNet.Release: returns (line 255) - when z == null: z={z}");
            }

            return;
        }

        if (!_nview.IsOwner())
        {
            _nview.ClaimOwnership();
        }

        z.Set(PumpZdo.User, 0L);
        z.Set(PumpZdo.UserName, "");
        z.Set(PumpZdo.Active, false);
        z.Set(PumpZdo.Pumping, false);
        z.Set(PumpZdo.Phase, 0);
        z.Set(PumpZdo.PhaseSeq, z.GetInt(PumpZdo.PhaseSeq) + 1);
    }

    internal void WritePhase(PumpPhase phase)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpMountNet.WritePhase", LogSeconds, $"PumpMountNet.WritePhase(phase={phase})");
        }

        ZDO z = Zdo;
        if (z == null || !_nview.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpMountNet.WritePhase:104", LogSeconds,
                    $"PumpMountNet.WritePhase: returns (line 287) - inputs (phase={phase})");
            }

            return;
        }

        z.Set(PumpZdo.Phase, (int)phase);
        z.Set(PumpZdo.PhaseSeq, z.GetInt(PumpZdo.PhaseSeq) + 1);
    }

    internal void WriteFlag(string key, bool v, bool hasUser)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpMountNet.WriteFlag", LogSeconds,
                $"PumpMountNet.WriteFlag(key={key}, v={v}, hasUser={hasUser})");
        }

        ZDO z = Zdo;
        if (hasUser && z != null && _nview.IsOwner())
        {
            z.Set(key, v);
        }
    }
}
