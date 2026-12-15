// PlayerPumpAnimations.Part3.cs - more members of PlayerPumpAnimations (class split: no class over 500 lines)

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

internal static partial class PlayerPumpAnimations
{
    private sealed class G
    {
        internal Animator Anim;
        internal float Blend = 1f, BlendDur; // 0..1 progress of the cross-fade into Cur
        internal AnimationClip Clip;
        internal AnimationClipPlayable[] Clips; // one per ClipNames entry, created once, never removed
        internal int Cur = -1; // input of the clip that is playing now
        internal PlayableGraph Graph;
        internal bool[] Has; // false when the clip is missing from the bundle (input stays empty, weight 0)
        internal bool Loop;
        internal AnimationMixerPlayable Mixer;
        internal AnimationPlayableOutput Out;
        internal float[] W, W0; // current input weights / the weights when the last cross-fade started
        internal bool HasCur => Cur >= 0 && Has[Cur];
    }

    internal sealed class Runner : MonoBehaviour
    {
        private const double Number2 = 2d;

        internal void Update()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Runner.Update", Number2, $"Runner.Update(): tick={Environment.TickCount}");
            }

            Tick();
        }

        internal void OnDestroy()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Runner.OnDestroy(): tick={Environment.TickCount}");
            }

            foreach (G g in Graphs.Values)
            {
                Kill(g);
            }

            Graphs.Clear();
        }
    }
}
