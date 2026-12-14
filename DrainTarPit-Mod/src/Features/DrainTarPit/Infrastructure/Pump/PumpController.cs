// PumpController.cs - The hand pump. E on it mounts the player (Player.AttachStart, the same mechanism ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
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
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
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
}
