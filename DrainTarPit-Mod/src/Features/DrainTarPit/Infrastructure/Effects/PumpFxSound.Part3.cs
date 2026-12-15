// PumpFxSound.Part3.cs - more members of PumpFxSound (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Audio;

namespace DrainTarPit.Effects;

internal static partial class PumpFxSound
{
    // skipLead: start the clip at its first audible sample (see Analyze) instead of at 0
    internal static void Sound(Vector3 pos, AudioClip clip, float gain, float tailSeconds, bool skipLead = false)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Span.Sound", Number22,
                $"Span.Sound(pos={pos}, clip={clip}, gain={gain}, tailSeconds={tailSeconds}, skipLead={skipLead})");
        }

        Sound(pos, clip, gain, tailSeconds, skipLead, Span.Whole);
    }

    /// The pieces of one played sound beyond the basics: where in the clip to start, how fast, and where (clip time) it
    /// must be faded out by.
    internal record struct Span
    {
        private const float Number0p06 = 0.06f;

        internal float StartAt; // clip time (s) to start from; < 0 = from 0 (or the first audible sample with skipLead)
        internal float Pitch; // playback speed (1 = as recorded); also shifts the pitch, keep it near 1
        internal float EndAt; // clip time (s) by which the sound is faded out; <= 0 = no limit
        internal float Fade; // real seconds of that fade
        internal static Span Whole => new() { StartAt = -1f, Pitch = 1f, EndAt = -1f, Fade = Number0p06 };
    }

    /// Drives the volume of one sound: tail fade-out and the quick fade when a newer copy takes over.
    internal sealed class SfxVoice : MonoBehaviour
    {
        private const float Number0p01 = 0.01f;
        private const double Number2 = 2d;

        internal AudioSource Src;
        internal float Volume, PeakT = -1f, FadeStart = -1f, FadeEnd = -1f;
        private float _outAt = -1f, _outLen = 0.08f;

        internal void Update()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("SfxVoice.Update", Number2, $"SfxVoice.Update: source={Src != null}, volume={Volume}");
            }

            if (Src != null)
            {
                float v = TailFade(Volume);
                v = v >= 0f ? TakeOverFade(v) : v;
                if (v < 0f)
                {
                    Src.Stop();
                    Destroy(gameObject);
                }
                else
                {
                    Src.volume = v;
                }

                if (RuleLog.IsOn())
                {
                    ModLog.Every("SfxVoice.Update:done", Number2, $"SfxVoice.Update: volume {v} (negative = finished)");
                }
            }
        }

        /// The tail fade-out: the volume at the source's play position, or -1 once the fade is over.
        private float TailFade(float v)
        {
            float result = v;
            if (FadeEnd > 0f)
            {
                float t = Src.time;
                if (t >= FadeEnd)
                {
                    result = -1f;
                }
                else if (t > FadeStart)
                {
                    result = v * (1f - (t - FadeStart) / (FadeEnd - FadeStart));
                }
                else
                {
                    // before the fade starts: full volume
                }
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("SfxVoice.TailFade", Number2, $"SfxVoice.TailFade: returns {result} (v={v})");
            }

            return result;
        }

        /// The quick fade when a newer copy takes over: the faded volume, or -1 once it is over.
        private float TakeOverFade(float v)
        {
            float result = v;
            if (_outAt >= 0f)
            {
                float k = (Time.unscaledTime - _outAt) / _outLen;
                result = k >= 1f ? -1f : v * (1f - k);
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("SfxVoice.TakeOverFade", Number2, $"SfxVoice.TakeOverFade: returns {result} (v={v})");
            }

            return result;
        }

        internal void FadeOut(float seconds)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("SfxVoice.FadeOut", Number2, $"SfxVoice.FadeOut(seconds={seconds})");
            }

            if (_outAt < 0f)
            {
                _outAt = Time.unscaledTime;
                _outLen = Mathf.Max(Number0p01, seconds);
            }
        }
    }
}
