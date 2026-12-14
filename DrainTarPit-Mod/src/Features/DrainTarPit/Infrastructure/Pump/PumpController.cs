// PumpController.cs - The hand pump. E on it mounts the player (Player.AttachStart, the same mechanism ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Effects;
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
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
public class PumpController : MonoBehaviour, Hoverable, Interactable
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

    // continuous pumping
    private float _cycleLen, _cycleCheckAt;
    private bool _cycleStopping;
    private bool _forceStop, _destroying, _exitRequested;
    private Transform _fxPoint; // fx_outlet (pump outlet) for the droplet / sound effects
    private bool _hasUser;

    // hold-to-pump / buffering
    private float _holdStart = -1f;
    private string _hoverDesc;
    private float _hoverDescAt;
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
        StandPoint = PumpUtil.FindDeep(transform, "stand_point");
        InteractPoint = PumpUtil.FindDeep(transform, "interact_point");
        _fxPoint = PumpUtil.FindDeep(transform, "fx_outlet") ?? transform;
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

        if (InteractPoint == null || !ModSettings.HandIK.Value)
        {
            ReleaseIk();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.LateUpdate:363", Number2,
                        $"PumpController.LateUpdate: returns (line 144) - when InteractPoint == null || " +
                        $"!ModSettings.HandIK.Value: InteractPoint={InteractPoint}, " +
                        $"ModSettings.HandIK.Value={ModSettings.HandIK.Value}");
                }

                return;
            }
        }

        Player who;
        PumpPhase ph;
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
            _ikWeight = 0f;
            ReleaseIk();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.LateUpdate:367", Number2,
                        $"PumpController.LateUpdate: returns (line 173) - ik weight={_ikWeight}");
                }

                return;
            }
        }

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
        }
        else
        {
            ReleaseIk();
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
            string getHoverText = PumpHover.Text(IsActive, StandPoint, InUse && _user == Player.m_localPlayer,
                _net.Pending, _net.OccupiedByOther(Player.m_localPlayer), _nview, _piece, ref _hoverDesc,
                ref _hoverDescAt);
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
        if (hold)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PumpController.Interact: returns false (line 254) - inputs (user={user}, hold={hold}, " +
                    $"alt={alt})");
            }

            return false;
        } // continuous pumping reads the button itself (Update), not Interact(hold)

        var p = user as Player;
        if (!ModSettings.On)
        {
            if (p != null)
            {
                p.Message(MessageHud.MessageType.Center, Loc.T("dtp_mod_off"));
            }

            ModLog.Verbose($"Pump: E ignored, [General] Enable Mod is off (mod on={ModSettings.On})");
            return false;
        } // T-068: inert

        if (StandPoint == null || p == null) // no stand point in the prefab: old behaviour, no mounting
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
                // nothing else to do for this case
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpController.Interact: returns true (line 300) - inputs (user={user}, hold={hold}, " +
                        $"alt={alt})");
                }

                return true;
            }
        }

        if (!InUse)
        {
            if (alt || _net.Pending)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpController.Interact: returns true (line 315) - inputs (user={user}, hold={hold}, " +
                        $"alt={alt})");
                }

                return true;
            }

            string other = _net.OccupiedByOther(p);
            if (other != null)
            {
                Tell(p, Loc.T("dtp_msg_in_use_by", other));
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose(
                            $"PumpController.Interact: returns true (line 330) - inputs (user={user}, hold={hold}, " +
                            $"alt={alt})");
                    }

                    return true;
                }
            }

            _net.RequestMount(p);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpController.Interact: returns true (line 343) - inputs (user={user}, hold={hold}, " +
                        $"alt={alt})");
                }

                return true;
            }
        }

        if (p != _user)
        {
            Tell(user, Loc.T("dtp_msg_in_use"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpController.Interact: returns true (line 358) - inputs (user={user}, hold={hold}, " +
                        $"alt={alt})");
                }

                return true;
            }
        }

        if (Time.frameCount <= _mountFrame + 1)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PumpController.Interact: returns true (line 371) - inputs (user={user}, hold={hold}, alt={alt})");
            }

            return true;
        } // the press that mounted must not also pump

        if (alt)
        {
            RequestExit();
        }
        else
        {
            OnUsePressed();
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PumpController.Interact: returns true (line 390) - inputs (user={user}, hold={hold}, alt={alt})");
            }

            return true;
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

    public void Stroke()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.Stroke", Number2,
                $"PumpController.Stroke: has user={_hasUser}, phase={_phase}");
        }

        _lever.Set("pump", true);
        ZDO z = Zdo;
        if (_hasUser && z != null && _nview.IsOwner())
        {
            z.Set(PumpZdo.PumpSeq, z.GetInt(PumpZdo.PumpSeq) + 1);
        }
    }

    /// Called by PumpObserver: the lever shows what the player on the pump does.
    internal void MirrorActive(bool on)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.MirrorActive", Number2, $"PumpController.MirrorActive(on={on})");
        }

        IsActive = on;
        _lever.Set("active", on);
    }

    internal void ResetIkWeight()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.ResetIkWeight", Number2,
                $"PumpController.ResetIkWeight(): tick={Environment.TickCount}");
        }

        _ikWeight = 0f;
    }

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
            ModLog.Every("PumpController.DescribeAnimator", Number2,
                $"PumpController.DescribeAnimator(): tick={Environment.TickCount}");
        }

        return _lever.Describe();
    }

    // --- mounting -------------------------------------------------------------------------------------------------
    internal bool Mount(Player p)
    {
        if (p.IsAttached())
        {
            Tell(p, Loc.T("dtp_msg_cant_use"));
            ModLog.Info($"Pump: mount refused, player {p.GetPlayerName()} is already attached to something");
            return false;
        }

        if (p.IsEncumbered())
        {
            Tell(p, Loc.T("dtp_msg_too_heavy"));
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.Mount:543", Number2,
                    $"PumpController.Mount: returns false (line 543) - inputs (p={p})");
            }

            return false;
        }

        _stand.Begin(); // face the lever, StandHeight / StandForward / StandSide

        PlayerPumpAnimations.BeginDetect(p);
        p.AttachStart(StandPoint, gameObject, true, false, false, ModSettings.AttachBool.Value,
            new Vector3(0f, 0.1f, 0f));
        if (!p.IsAttached())
        {
            ModLog.Warn($"Pump: AttachStart did not attach the player {p.GetPlayerName()}.");
            _stand.Restore();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.Mount:555", Number2,
                    $"PumpController.Mount: returns false (line 555) - inputs (p={p})");
            }

            return false;
        }

        _user = p;
        _hasUser = true;
        Users[p] = this;
        _mountFrame = Time.frameCount;
        _exitRequested = false;
        _wantCycle = false;
        _cycleStopping = false;
        _queuedUntil = 0f;
        _noClipStrokeReadyAt = 0f;
        _ikWeight = 0f;
        _observer.ForgetRemote();
        _holdStart = -1f;
        _blockCycle = true; // the E that mounted may still be held: it must not start continuous pumping
        SetPhase(PumpPhase.Enter); // the lever's Enter animation starts together with the player's (StartPhase)
        ModLog.Info("Pump: " + p.GetPlayerName() + " mounted the pump (attach bool '" + ModSettings.AttachBool.Value +
                    "', clips ready: " + PlayerPumpAnimations.Ready + ")");
        return true;
    }

    /// Ask to leave. The Exit clip plays once the current stroke / loop is finished, so lever and player stay in sync.
    private void RequestExit()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.RequestExit", Number2,
                $"PumpController.RequestExit(): tick={Environment.TickCount}");
        }

        if (_hasUser)
        {
            _exitRequested = true;
            _wantCycle = false;
            _queuedUntil = 0f;
        }
    }

    /// Called by the Player.AttachStop patch. false = swallow it (the Exit clip plays first, then we call it again).
    public bool AllowAttachStop()
    {
        if (_forceStop || !_hasUser || _destroying)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.AllowAttachStop:179", Number2,
                    $"PumpController.AllowAttachStop: returns true (line 555) - when _forceStop || !_hasUser || " +
                    $"_destroying: _forceStop={_forceStop}, _hasUser={_hasUser}, _destroying={_destroying}");
            }

            return true;
        }

        if (_user == null || _user.IsDead())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.AllowAttachStop:180", Number2,
                    $"PumpController.AllowAttachStop: returns true (line 567) - when _user == null || " +
                    $"_user.IsDead(): _user={_user}");
            }

            return true;
        } // death etc.: leave immediately

        if (!PlayerPumpAnimations.Ready)
        {
            ModLog.Info(
                $"Pump: stepping off without the Exit clip (attach clip was never detected, clips " +
                $"ready={PlayerPumpAnimations.Ready})");
            return true;
        }

        RequestExit();
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.AllowAttachStop:183", Number2,
                    $"PumpController.AllowAttachStop: returns false (line 587) - phase={_phase}, exit " +
                    $"requested={_exitRequested}");
            }

            return false;
        }
    }

    /// Called after the player really left the stand point.
    public void OnDetached()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.OnDetached", Number2,
                $"PumpController.OnDetached: has user={_hasUser}, phase={_phase}");
        }

        if (!_hasUser)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.OnDetached:190", Number2,
                    $"PumpController.OnDetached: returns (line 609) - when !_hasUser: _hasUser={_hasUser}");
            }

            return;
        }

        Player p = _user;
        _hasUser = false;
        _user = null;
        _phase = PumpPhase.None;
        _phaseStarted = false;
        _exitRequested = false;
        _wantCycle = false;
        _cycleStopping = false;
        _ikWeight = 0f;
        _holdStart = -1f;
        if ((object)p != null)
        {
            Users.Remove(p);
            if (p != null)
            {
                PlayerPumpAnimations.Release(p);
            }
        }

        _stand.End();
        _net.Release(); // other clients stop mirroring
        _lever.Set("pumping", false);
        MirrorActive(false);
    }

    /// Leaves immediately, no Exit clip (damage, distance, destroyed pump, ...).
    private void FinishExit()
    {
        Player p = _user;
        _forceStop = true;
        try
        {
            if (p != null && p.IsAttached())
            {
                p.AttachStop();
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Pump: AttachStop failed (" + e.GetType().Name + "), releasing the player anyway");
        }
        finally
        {
            _forceStop = false;
        }

        OnDetached();
    }

    /// The mounted player got hurt: step off right away.
    public void OnUserDamaged()
    {
        if (!_hasUser)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpController.OnUserDamaged:214", Number2,
                    $"PumpController.OnUserDamaged: returns (line 672) - when !_hasUser: _hasUser={_hasUser}");
            }

            return;
        }

        ModLog.Info($"Pump: player was hit - stepping off (phase={_phase})");
        FinishExit();
    }

    // --- input ---------------------------------------------------------------------------------------------------- E
    // pressed while mounted (Interact): one stroke when the pump is ready, otherwise the press is remembered for a
    // moment so tapping E in rhythm does not lose strokes.
    private void OnUsePressed()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.OnUsePressed: phase={_phase}, exit requested={_exitRequested}");
        }

        if (_exitRequested || _phase == PumpPhase.Exit || _phase == PumpPhase.Cycle)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PumpController.OnUsePressed: returns (line 697) - when _exitRequested || _phase == " +
                    $"PumpPhase.Exit || _phase == PumpPhase.Cycle: _exitRequested={_exitRequested}, " +
                    $"_phase={_phase}, PumpPhase.Exit={PumpPhase.Exit}, PumpPhase.Cycle={PumpPhase.Cycle}");
            }

            return;
        }

        if (!PlayerPumpAnimations
                .Ready) // clips not detected: still pump, the lever animator alone cannot overlap itself
        {
            if (Time.time < _noClipStrokeReadyAt)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpController.OnUsePressed: returns (line 713) - when Time.time < _noClipStrokeReadyAt: " +
                        $"Time.time={Time.time}, _noClipStrokeReadyAt={_noClipStrokeReadyAt}");
                }

                return;
            }

            if (TryStroke(_user))
            {
                Stroke();
                _noClipStrokeReadyAt = Time.time + PumpClips.StrokeLength();
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"PumpController.OnUsePressed: returns (line 730) - phase={_phase}, exit " +
                        $"requested={_exitRequested}");
                }

                return;
            }
        }

        if (_phase == PumpPhase.Idle)
        {
            if (TryStroke(_user))
            {
                SetPhase(PumpPhase.Push);
            }
        }
        else
        {
            _queuedUntil = Time.time + Number0p6; // Enter / Push / Pull still running
        }
    }

    // hold E = continuous pumping. Only the local player's button is read.
    private void ReadHold()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.ReadHold", Number2,
                $"PumpController.ReadHold: hold started at {_holdStart}, wants cycle={_wantCycle}");
        }

        if (_user != Player.m_localPlayer || !PumpUtil.InputAllowed(_user))
        {
            _holdStart = -1f;
            _wantCycle = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.ReadHold:254", Number2,
                        $"PumpController.ReadHold: returns (line 768) - when _user != Player.m_localPlayer || " +
                        $"!PumpUtil.InputAllowed(_user): _user={_user}, " +
                        $"Player.m_localPlayer={Player.m_localPlayer}");
                }

                return;
            }
        }

        bool down = ZInput.GetButton("Use") || ZInput.GetButton("JoyUse");
        if (down && !_exitRequested)
        {
            if (_holdStart < 0f)
            {
                _holdStart = Time.time;
            }

            if (!_blockCycle && Time.time - _holdStart >= ModSettings.HoldToCycleSeconds.Value)
            {
                _wantCycle = true;
            }
        }
        else
        {
            _holdStart = -1f;
            _wantCycle = false;
            _blockCycle = false;
        }
    }

    // --- player clip state machine --------------------------------------------------------------------------------
    public void StartCycle()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.StartCycle(): tick={Environment.TickCount}");
        }

        if (_hasUser && _phase == PumpPhase.Idle && TryStroke(_user, PumpClips.CycleTiming(0f)) && !_lastDry)
        {
            SetPhase(PumpPhase.Cycle);
        }
    }

    public void StopCycle()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpController.StopCycle(): tick={Environment.TickCount}");
        }

        _wantCycle = false;
        _blockCycle = true;
    }

    private void SetPhase(PumpPhase p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpController.SetPhase", Number2, $"PumpController.SetPhase(p={p})");
        }

        _phase = p;
        _phaseStarted = false;
    }

    // Starts a phase: the player's clip and the lever's animator parameter change in this same call, so both begin
    // on the same frame. (Enter: lever "active" -> Enter; Push: lever "pump" trigger -> Push then Pull by itself;
    // Cycle: lever "pumping" -> Cycle loop; Exit: lever "active" off -> Exit.)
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
        }
    }

    private void UserUpdate()
    {
        if (_user == null || _user.IsDead() || !_user.IsAttached() ||
            FAttachPoint.GetValue(_user) as Transform != StandPoint)
        {
            // left by some other route (teleport, another attach, destroyed, logout)
            ModLog.Info("Pump: player is no longer attached to the pump (dead=" + (_user != null && _user.IsDead()) +
                        ", attached=" + (_user != null && _user.IsAttached()) + ")");
            OnDetached();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.UserUpdate:313", Number2,
                        $"PumpController.UserUpdate: returns (line 877) - phase={_phase}");
                }

                return;
            }
        }

        if (StandPoint != null && Vector3.Distance(_user.transform.position, StandPoint.position) >
            ModSettings.MaxPumpDistance.Value)
        {
            // pushed / pulled away from the pump
            ModLog.Info($"Pump: player is too far from the stand point - stepping off (phase={_phase})");
            FinishExit();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpController.UserUpdate:319", Number2,
                        $"PumpController.UserUpdate: returns (line 894) - phase={_phase}");
                }

                return;
            }
        }

        ReadHold();

        if (!PlayerPumpAnimations.Ready)
        {
            PlayerPumpAnimations.TryDetect(_user);
            if (!PlayerPumpAnimations.Ready)
            {
                if (_exitRequested)
                {
                    FinishExit();
                }

                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PumpController.UserUpdate:327", Number2,
                            $"PumpController.UserUpdate: returns (line 917) - when _exitRequested: " +
                            $"_exitRequested={_exitRequested}");
                    }

                    return;
                }
            }
        }

        // continuous pumping: one drain per loop; the decision to go on (or stop) is made just before the loop ends, so
        // the lever's Cycle state (which only leaves at the end of a loop) and the player clip end together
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
        }

        if (_phaseStarted && Time.time >= _phaseEnd)
        {
            switch (_phase)
            {
                case PumpPhase.Exit:
                    FinishExit();
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("PumpController.UserUpdate:344", Number2,
                            $"PumpController.UserUpdate: returns (line 344) - phase={_phase}");
                    }

                    return;
                // the lever goes Push -> Pull on its own
                case PumpPhase.Push:
                    SetPhase(PumpPhase.Pull);
                    break;
                // Enter / Pull / Cycle finished
                default:
                    SetPhase(PumpPhase.Idle);
                    break;
            }
        }

        if (_phase == PumpPhase.Idle) // ready for the next thing; whatever is picked starts in this same frame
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
                // nothing else to do for this case
            }
        }

        if (!_phaseStarted)
        {
            StartPhase();
        }
    }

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
