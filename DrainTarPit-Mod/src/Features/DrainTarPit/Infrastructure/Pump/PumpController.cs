// PumpController.cs - The hand pump. E on it mounts the player (Player.AttachStart, the same mechanism ...

using System;
using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Building;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>
///     The hand pump. E on it mounts the player (Player.AttachStart, the same mechanism chairs use) on the prefab's
///     stand_point, turned towards the lever. While mounted: tap E = one stroke (player Push clip then Pull clip, the
///     lever does the same Push -> Pull on its own animator) hold E = continuous pumping (Cycle clip + lever Cycle
///     state, one drain per loop) until E is released Shift+E / Space / walking away = Exit clip, then the player is
///     released Damage, death, being pushed too far from the stand point, or the pump being destroyed release the
///     player at once. Sync: player clips and lever animator are started in the SAME frame (StartPhase) and the clips
///     have the same lengths, so the hands and the lever move together. Hands are pinned to the lever handle with a
///     two-bone IK in LateUpdate (PumpHandIK). Anchors in the prefab: model/stand_point, model/Lever/interact_point.
///     Multiplayer: the pump's ZDO (PumpZdo) carries who is mounted, the player-clip phase, the lever animator state
///     and the stroke count. PumpMountNet arbitrates mounting through the pump's owner; PumpObserver mirrors the ZDO on
///     every other client. Helpers: PumpLever (lever animator), PumpStand (where the player stands, AutoReach). Hose
///     links are derived from the placed pieces' positions (HoseNetwork), so nothing is stored for them.
/// </summary>
[DefaultExecutionOrder(1000)] // LateUpdate after the game's own scripts, so the hand IK has the last word on the bones
// user-approved suppression (2026-12-15), DrainTarPit pump code only: behaviour must not change
#pragma warning disable S1200
public partial class PumpController : MonoBehaviour, Hoverable, Interactable
{
    private const double Number2 = 2d;
    private const float Number0p2 = 0.2f;
    private const float Number0p1 = 0.1f;
    private const float Number0p6 = 0.6f;
    private const float Epsilon0p001 = 0.001f;
    private const float Number0p05 = 0.05f;

    private const float CycleLead = 0.1f; // the continue/stop decision is taken this long before a Cycle loop ends

    private static readonly Dictionary<Player, PumpController> Users = new();
    private static readonly FieldInfo FAttachPoint = AccessTools.Field(typeof(Player), "m_attachPoint");
    private readonly PumpHover.Cache _hover = new();

    // continuous pumping
    private float _cycleLen, _cycleCheckAt;
    private bool _cycleStopping;
    private bool _forceStop, _destroying, _exitRequested;
    private Transform _fxPoint; // fx_outlet (pump outlet) for the droplet / sound effects
    private bool _hasUser;

    // hold-to-pump / buffering
    private float _holdStart = -1f;
    private Player _ikPlayer; // whose fingers PumpHandIK has curled (restored in ReleaseIk)

    private float _ikWeight;
    private bool _lastDry; // the last TryStroke found nothing within reach (valid setup, empty pit area)

    private PumpLever _lever;
    private int _mountFrame;
    private PumpMountNet _net;

    private float _noClipStrokeReadyAt; // only used while the player clips could not be detected
    private ZNetView _nview;
    private PumpObserver _observer;
    private PumpPhase _phase;
    private float _phaseEnd;
    private bool _phaseStarted;
    private DtpPiece _piece;
    private float _queuedUntil;
    private PumpStand _stand;

    private Player _user;
    private bool _wantCycle, _blockCycle;

    public Transform StandPoint { get; private set; }
    public Transform InteractPoint { get; private set; }
    public bool IsActive { get; private set; }

    public bool InUse => _hasUser && _user != null;

    private ZDO Zdo => _net.Zdo;

    private void Awake()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.Awake: pump {name}");
        }

        _nview = GetComponent<ZNetView>();
        _piece = GetComponent<DtpPiece>();
        Transform stand, interact, fx;
        PumpUtil.TryFindDeep(transform, "stand_point", out stand);
        PumpUtil.TryFindDeep(transform, "interact_point", out interact);
        PumpUtil.TryFindDeep(transform, "fx_outlet", out fx);
        StandPoint = stand;
        InteractPoint = interact;
        _fxPoint = fx ?? transform;
        _lever = new PumpLever(GetComponentInChildren<Animator>(true));
        _stand = new PumpStand(StandPoint, InteractPoint);
        _net = new PumpMountNet(this, _nview);
        _observer = new PumpObserver(this, _nview, _piece, _lever, _fxPoint);
    }

    private void Start()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.Start(): tick={Environment.TickCount}");
        }

        _net.Register();
    }

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.Update", Number2,
                $"PumpController.Update: has user={_hasUser}, phase={_phase}");
        }

        if (_hasUser)
        {
            UserUpdate();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.Update:302", Number2,
                        $"PumpController.Update: returns (line 114) - when _hasUser: _hasUser={_hasUser}");
                }

                return;
            }
        }

        if (_net.TimedOut())
        {
            Tell(Player.m_localPlayer, Loc.T("dtp_msg_no_answer"));
        }

        _observer.Update();
    }

    private void LateUpdate()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.LateUpdate", Number2,
                $"PumpController.LateUpdate: has user={_hasUser}, ik weight={_ikWeight}");
        }

        string outcome;
        Player who = null;
        PumpPhase ph = PumpPhase.None;
        if (InteractPoint == null || !ModSettings.HandIK.Value)
        {
            ReleaseIk();
            outcome = "IK off";
        }
        else if (!IkSubject(out who, out ph))
        {
            _ikWeight = 0f;
            ReleaseIk();
            outcome = "nobody pumping";
        }
        else
        {
            outcome = BlendIk(who, ph);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.LateUpdate:done", Number2,
                $"PumpController.LateUpdate: returns {outcome} (ik weight={_ikWeight}, who={who}, phase={ph})");
        }
    }

    private void OnDestroy()
    {
        _destroying = true;
        try
        {
            if (_hasUser)
            {
                FinishExit();
            }
            else if (_observer != null && _observer.Remote != null)
            {
                PlayerPumpAnimations.Release(_observer.Remote);
            }
            else
            {
                // nothing else to do for this case
            }
        }
        catch (Exception e)
        {
            // quitting / logging out: the scene is torn down and the player's own components may already be gone
            ModLog.Verbose("Pump: cleanup on destroy skipped (" + e.GetType().Name + ")");
        }
    }

    // --- Hoverable / Interactable ---------------------------------------------------------------------------------
    public string GetHoverName()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.GetHoverName(): tick={Environment.TickCount}");
        }

        return Loc.T("dtp_hand_pump");
    }

    public float GetHoverOffset()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.GetHoverOffset(): tick={Environment.TickCount}");
        }

        return 0f;
    }

    public string GetHoverText()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.GetHoverText: pump {name}, has user={_hasUser}");
        }

        {
            string getHoverText = PumpHover.Text(
                PumpHover.UseText(IsActive, StandPoint, InUse && _user == Player.m_localPlayer, _net.Pending,
                    _net.OccupiedByOther(Player.m_localPlayer)), _nview, _piece, _hover);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.GetHoverText:255", Number2,
                    $"PumpController.GetHoverText: returns {getHoverText} (line 255)");
            }

            return getHoverText;
        }
    }

    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        var p = user as Player;
        bool handled = !hold; // continuous pumping reads the button itself (Update), not Interact(hold)
        if (!hold)
        {
            handled = InteractPress(p, user, alt);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"PumpController.Interact: returns {handled} - inputs (user={user}, hold={hold}, alt={alt})");
        }

        return handled;
    }

    /// One press of E (not held): false only while the mod is off, so the game's own use goes on (T-068: inert).
    private bool InteractPress(Player p, Humanoid user, bool alt)
    {
        bool handled = true;
        if (!ModSettings.On)
        {
            if (p != null)
            {
                p.Message(MessageHud.MessageType.Center, Loc.T("dtp_mod_off"));
            }

            ModLog.Verbose($"Pump: E ignored, [General] Enable Mod is off (mod on={ModSettings.On})");
            handled = false;
        }
        else if (StandPoint == null || p == null) // no stand point in the prefab: old behaviour, no mounting
        {
            InteractUnmounted(user, alt);
        }
        else
        {
            InteractMounted(p, user, alt);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.InteractPress: returns {handled} - inputs (p={p}, alt={alt})");
        }

        return handled;
    }

    /// A player presses E on a pump that has a stand point: mount when free, report when taken, else pump or exit.
    private void InteractMounted(Player p, Humanoid user, bool alt)
    {
        if (!InUse)
        {
            InteractFree(p, alt);
        }
        else if (p != _user)
        {
            Tell(user, Loc.T("dtp_msg_in_use"));
        }
        else if (Time.frameCount > _mountFrame + 1) // the press that mounted must not also pump
        {
            if (alt)
            {
                RequestExit();
            }
            else
            {
                OnUsePressed();
            }
        }
        else
        {
            // the press that mounted must not also pump
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.InteractMounted: p={p}, alt={alt}, inUse={InUse}, user={_user}");
        }
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.UseItem(user={user}, item={item})");
        }

        return false;
    }

    /// Whose hand the IK follows: the local user, else the remote player seen pumping.
    private bool IkSubject(out Player who, out PumpPhase ph)
    {
        who = null;
        ph = PumpPhase.None;
        bool found = true;
        if (_hasUser && _user != null)
        {
            who = _user;
            ph = _phase;
        }
        else if (_observer.Remote != null)
        {
            who = _observer.Remote;
            ph = _observer.RemotePhase;
        }
        else
        {
            found = false;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.IkSubject", Number2,
                $"PumpController.IkSubject: returns {found} (who={who}, phase={ph})");
        }

        return found;
    }

    private string BlendIk(Player who, PumpPhase ph)
    {
        string outcome = "released";
        float target = ph == PumpPhase.None || ph == PumpPhase.Exit ? 0f : 1f;
        _ikWeight = Mathf.MoveTowards(_ikWeight, target,
            Time.deltaTime / Mathf.Max(Number0p05, ModSettings.HandIKBlendSeconds.Value));
        if (_ikWeight > Epsilon0p001)
        {
            float need = PumpHandIK.Apply(who, InteractPoint, _ikWeight);
            _ikPlayer = who;
            if (_hasUser && who == _user)
            {
                _stand.AutoReach(need, _phase);
            }

            outcome = "applied, need=" + need;
        }
        else
        {
            ReleaseIk();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.BlendIk", Number2,
                $"PumpController.BlendIk: returns {outcome} (target={target}, weight={_ikWeight})");
        }

        return outcome;
    }

    /// A pump without a stand point (or a user that is not a player): no mounting, E starts / strokes, Shift+E stops.
    private void InteractUnmounted(Humanoid user, bool alt)
    {
        if (StandPoint == null)
        {
            ModLog.Warn($"Pump: prefab {name} has no 'stand_point' - mounting disabled.");
        }

        if (alt)
        {
            if (IsActive)
            {
                SetActive(false);
            }
        }
        else if (!IsActive)
        {
            SetActive(true);
        }
        else if (TryStroke(user))
        {
            Stroke();
        }
        else
        {
            // the stroke was refused (TryStroke told the player why): nothing more to do
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.InteractUnmounted: user={user}, alt={alt}, active={IsActive}");
        }
    }

    /// Nobody is on the pump yet: E asks to mount unless someone else is on it (Shift+E / a pending mount do nothing).
    private void InteractFree(Player p, bool alt)
    {
        string other = alt || _net.Pending ? null : _net.OccupiedByOther(p);
        if (other != null)
        {
            Tell(p, Loc.T("dtp_msg_in_use_by", other));
        }
        else if (!alt && !_net.Pending)
        {
            _net.RequestMount(p);
        }
        else
        {
            // Shift+E or a mount already pending: nothing to do
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"PumpController.InteractFree: player={p}, alt={alt}, pending={_net.Pending}, other={other}");
        }
    }

    public static PumpController For(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.For", Number2, $"PumpController.For(p={p})");
        }

        PumpController c;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.For:427", Number2,
                $"PumpController.For: returns p != null && Users.TryGetValue(p, out c) ? c : null (line 427) - " +
                $"inputs (p={p})");
        }

        return p != null && Users.TryGetValue(p, out c) ? c : null;
    }

    // --- pump prefab animator -------------------------------------------------------------------------------------
    public void SetActive(bool on)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.SetActive", Number2, $"PumpController.SetActive(on={on})");
        }

        IsActive = on;
        _lever.Set("active", on);
        _net.WriteFlag(PumpZdo.Active, on, _hasUser);
    }

    public void SetPumping(bool on)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.SetPumping", Number2, $"PumpController.SetPumping(on={on})");
        }

        _lever.Set("pumping", on);
        _net.WriteFlag(PumpZdo.Pumping, on, _hasUser);
    }
}
#pragma warning restore S1200
