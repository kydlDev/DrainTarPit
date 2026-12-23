// PlayerPumpAnimations.cs - Plays the bundle's Humanoid player clips ...

using System;
using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace DrainTarPit.Pump;

/// <summary>
///     Plays the bundle's Humanoid player clips (DTP_Player_PumpEnter/Idle/Push/Pull/Cycle/Exit) on Valheim players:
///     standing at the pump, hands up on the lever, bending down with it. 0.4.2: the clips are played through a
///     PlayableGraph on the player's Animator. While a graph is attached the player's own controller is bypassed, so
///     the vanilla chair-sit pose (attach_chair) can never show up and there is no clip slot to detect any more (the
///     old AnimatorOverrideController swap picked no / the wrong slot and left the player sitting). Release() destroys
///     the graph and the normal controller takes over again. 0.5.5: ALL clip playables are created once, when the graph
///     is created, and never added / removed afterwards. A phase change only moves mixer weights, times and speeds.
///     Before, every phase change created a new AnimationClipPlayable and connected it to the mixer (and destroyed the
///     old one after the fade); on that frame the animator output ONE frame of the rig's default (bind) pose - hips up,
///     arms out, feet apart - which showed as a flicker of the hands and feet at every Push -> Pull -> Idle change
///     (measured in the proxy-rig simulation: 7 one-frame glitches per run, none with fixed playables).
/// </summary>
internal static partial class PlayerPumpAnimations
{
    private const double LogSeconds = 2d;
    private const float MinLoopSeconds = 0.05f;
    private const float Epsilon0p001 = 0.001f;

    private const double IdleHoldTime = 0.1; // Idle is calm (all legs constant) between 0 and 0.2 s
    private static readonly FieldInfo FAnimator = AccessTools.Field(typeof(Character), "m_animator");
    private static readonly Dictionary<string, AnimationClip> Cache = new();

    // one mixer input per clip, in this order (lower-case clip names as used by PumpController.ClipOf)
    private static readonly string[] ClipNames =
        { "pumpenter", "pumpidle", "pumppush", "pumppull", "pumpcycle", "pumpexit" };

    private static readonly Dictionary<Player, G> Graphs = new();
    private static GameObject _host;

    /// true when the pump clips are in the bundle (nothing has to be detected any more).
    internal static bool Ready => Get("pumpidle") != null;

    private static int IndexOf(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlayerPumpAnimations.IndexOf", LogSeconds, $"PlayerPumpAnimations.IndexOf(name={name})");
        }

        name = name.ToLowerInvariant();
        for (int i = 0; i < ClipNames.Length; i++)
        {
            if (ClipNames[i] == name)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PlayerPumpAnimations.IndexOf:56", LogSeconds,
                        $"PlayerPumpAnimations.IndexOf: returns {i} (line 56) - inputs (name={name})");
                }

                return i;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PlayerPumpAnimations.IndexOf:60", LogSeconds,
                $"PlayerPumpAnimations.IndexOf: returns -1 (line 60) - inputs (name={name})");
        }

        return -1;
    }

    // kept for the callers: no detection needed with the playable graph
    internal static void BeginDetect(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PlayerPumpAnimations.BeginDetect(p={p})");
        }
    }

    internal static void TryDetect(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlayerPumpAnimations.TryDetect", LogSeconds, $"PlayerPumpAnimations.TryDetect(p={p})");
        }
    }

    internal static AnimationClip Get(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("G.Get", LogSeconds, $"G.Get(name={name})");
        }

        if (Plugin.Bundle == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.Get:81", LogSeconds, $"G.Get: returns null (line 81) - inputs (name={name})");
            }

            return null;
        }

        AnimationClip c;
        if (Cache.TryGetValue(name, out c))
        {
            AnimationClip getResult = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.Get:93", LogSeconds, $"G.Get: returns {getResult} (line 93)");
            }

            return getResult;
        }

        c = Plugin.Bundle.LoadAsset<AnimationClip>("assets/animation/player/dtp_player_" + name.ToLowerInvariant() +
                                                   ".anim");
        Cache[name] = c;
        {
            AnimationClip getValue = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.Get:106", LogSeconds, $"G.Get: returns {getValue} (line 106)");
            }

            return getValue;
        }
    }

    internal static Animator AnimatorOf(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlayerPumpAnimations.AnimatorOf", LogSeconds, $"PlayerPumpAnimations.AnimatorOf(p={p})");
        }

        return p == null ? null : FAnimator.GetValue(p) as Animator;
    }

    internal static float Length(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlayerPumpAnimations.Length", LogSeconds, $"PlayerPumpAnimations.Length(name={name})");
        }

        AnimationClip c = Get(name);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlayerPumpAnimations.Length:141", LogSeconds,
                $"PlayerPumpAnimations.Length: returns c != null ? c.length : 0f (line 141) - inputs (name={name})");
        }

        return c != null ? c.length : 0f;
    }

    // builds the graph with every clip already connected (the topology never changes after this)
    private static G CreateGraph(Animator a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("G.CreateGraph", LogSeconds, $"G.CreateGraph(a={a})");
        }

        int n = ClipNames.Length;
        var g = new G { Anim = a, Graph = PlayableGraph.Create("DTP_Pump") };
        g.Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        g.Out = AnimationPlayableOutput.Create(g.Graph, "DTP", a);
        g.Mixer = AnimationMixerPlayable.Create(g.Graph, n);
        g.Out.SetSourcePlayable(g.Mixer);
        g.Clips = new AnimationClipPlayable[n];
        g.Has = new bool[n];
        g.W = new float[n];
        g.W0 = new float[n];
        for (int i = 0; i < n; i++)
        {
            AnimationClip clip = Get(ClipNames[i]);
            if (clip == null)
            {
                continue;
            }

            var cp = AnimationClipPlayable.Create(g.Graph, clip);
            cp.SetApplyFootIK(false);
            cp.SetSpeed(0.0); // started by Play()
            g.Graph.Connect(cp, 0, g.Mixer, i);
            g.Mixer.SetInputWeight(i, 0f);
            g.Clips[i] = cp;
            g.Has[i] = true;
        }

        {
            G createGraph = g;
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.CreateGraph:165", LogSeconds, $"G.CreateGraph: returns {createGraph} (line 165)");
            }

            return createGraph;
        }
    }

    // weights of the cross-fade: every input moves from its weight at the start of the fade (W0) to 1 (the current
    // clip) or 0 (all others), so the weights always add up to 1 - also when a new clip starts while a fade is still
    // running
    private static void ApplyWeights(G g)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("G.ApplyWeights", LogSeconds, $"G.ApplyWeights(g={g})");
        }

        float s = g.Blend >= 1f ? 1f : g.Blend * g.Blend * (3f - 2f * g.Blend); // smoothstep
        for (int i = 0; i < g.W.Length; i++)
        {
            if (!g.Has[i])
            {
                continue;
            }

            float w = Mathf.Lerp(g.W0[i], i == g.Cur ? 1f : 0f, s);
            g.W[i] = w;
            g.Mixer.SetInputWeight(i, w);
        }
    }

    internal static void Play(Player p, string clipName)
    {
        Animator a = AnimatorOf(p);
        AnimationClip clip = Get(clipName);
        if (p == null || a == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.Play:204", LogSeconds,
                    $"G.Play: returns (line 204) - inputs (p={p}, clipName={clipName})");
            }

            return;
        }

        if (clip == null)
        {
            ModLog.Warn("Missing player clip: " + clipName);
            return;
        }

        int idx = IndexOf(clipName);
        if (idx < 0)
        {
            ModLog.Warn("Unknown player clip: " + clipName);
            return;
        }

        try
        {
            G g = GraphFor(p, a);
            if (!g.Has[idx])
            {
                ModLog.Warn("Missing player clip: " + clipName);
                return;
            }

            StartClip(g, idx, clipName, clip);
        }
        catch (Exception e)
        {
            ModLog.Warn("Pump animation failed (" + clipName + "): " + e.Message);
        }
    }

    /// The player's graph; a new one when there is none yet, it is broken, or the animator changed.
    private static G GraphFor(Player p, Animator a)
    {
        G g;
        if (!Graphs.TryGetValue(p, out g) || !g.Graph.IsValid() || g.Anim != a)
        {
            if (g != null)
            {
                Kill(g);
            }

            g = CreateGraph(a);
            Graphs[p] = g;
            EnsureRunner();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("G.GraphFor", LogSeconds, $"G.GraphFor: returns {g} (player={p}, animator={a})");
        }

        return g;
    }

    /// Switches the graph to clip `idx`: it starts at 0 (or holds one calm frame of the idle loop) and fades in.
    private static void StartClip(G g, int idx, string clipName, AnimationClip clip)
    {
        bool hadCur = g.HasCur;
        bool hold = ModSettings.FreezeIdle.Value && clipName.ToLowerInvariant() == "pumpidle";
        AnimationClipPlayable cp = g.Clips[idx];
        cp.SetTime(hold ? IdleHoldTime : 0.0); // the Idle loop twitches the left leg: hold one calm frame instead
        cp.SetSpeed(hold ? 0.0 : 1.0);

        Array.Copy(g.W, g.W0, g.W.Length); // the cross-fade starts from whatever is on screen right now
        float dur = ModSettings.ClipBlendSeconds.Value;
        bool blend = hadCur && dur > Epsilon0p001;
        g.Blend = blend ? 0f : 1f;
        g.BlendDur = blend ? dur : 0f;
        g.Cur = idx;
        ApplyWeights(g);

        g.Clip = clip;
        g.Loop = clip.isLooping && !hold;
        if (!g.Graph.IsPlaying())
        {
            g.Graph.Play();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("G.StartClip", LogSeconds,
                $"G.StartClip: clip={clipName}, hold={hold}, blend={blend}, loop={g.Loop}");
        }
    }

    /// Stops the pump clips on this player; the vanilla animator controller takes over again.
    internal static void Release(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("G.Release", LogSeconds, $"G.Release(p={p})");
        }

        if (p == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.Release:291", LogSeconds, $"G.Release: returns (line 291) - inputs (p={p})");
            }

            return;
        }

        G g;
        if (Graphs.TryGetValue(p, out g))
        {
            Kill(g);
            Graphs.Remove(p);
        }
    }

    private static void Kill(G g)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("G.Kill", LogSeconds, $"G.Kill(g={g})");
        }

        try
        {
            if (g.Graph.IsValid())
            {
                g.Graph.Destroy();
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"G.Kill: {ex.GetType().FullName}: {ex.Message} while destroying the animation graph - left to the " +
                $"game");
        }
    }

    // keeps looping clips (Idle, Cycle) looping, runs the cross-fades and drops graphs of players that are gone
    private static void Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("G.Tick", LogSeconds, $"G.Tick: {Graphs.Count} animation graph(s)");
        }

        if (Graphs.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("G.Tick:171", LogSeconds,
                    $"G.Tick: returns (line 340) - when Graphs.Count == 0: Graphs.Count={Graphs.Count}");
            }

            return;
        }

        List<Player> gone = null;
        foreach (KeyValuePair<Player, G> kv in Graphs)
        {
            if (kv.Key == null || !kv.Value.Graph.IsValid())
            {
                (gone ?? (gone = new List<Player>())).Add(kv.Key);
            }
            else
            {
                StepGraph(kv.Value);
            }
        }

        DropGone(gone);
    }

    /// Runs the cross-fade and wraps a looping clip's time.
    private static void StepGraph(G g)
    {
        if (g.Blend < 1f && g.HasCur)
        {
            g.Blend = g.BlendDur > Epsilon0p001 ? Mathf.Min(1f, g.Blend + Time.deltaTime / g.BlendDur) : 1f;
            ApplyWeights(g);
        }

        if (g.HasCur && g.Loop && g.Clip != null && g.Clip.length > MinLoopSeconds)
        {
            AnimationClipPlayable cur = g.Clips[g.Cur];
            double t = cur.GetTime();
            if (t >= g.Clip.length)
            {
                cur.SetTime(t % g.Clip.length);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("G.StepGraph", LogSeconds, $"G.StepGraph: blend={g.Blend}, cur={g.Cur}, loop={g.Loop}");
        }
    }

    private static void DropGone(List<Player> gone)
    {
        if (gone != null)
        {
            foreach (Player p in gone)
            {
                G g;
                if (Graphs.TryGetValue(p, out g))
                {
                    Kill(g);
                }

                Graphs.Remove(p);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("G.DropGone", LogSeconds, $"G.DropGone: dropped {(gone == null ? 0 : gone.Count)} graph(s)");
        }
    }

    private static void EnsureRunner()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Runner.EnsureRunner", LogSeconds, $"Runner.EnsureRunner: host exists={_host != null}");
        }

        if (_host != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Runner.EnsureRunner:197", LogSeconds,
                    $"Runner.EnsureRunner: returns (line 400) - when _host != null: _host={_host}");
            }

            return;
        }

        _host = new GameObject("DTP_PumpAnimRunner");
        Object.DontDestroyOnLoad(_host);
        _host.AddComponent<Runner>();
    }
}
