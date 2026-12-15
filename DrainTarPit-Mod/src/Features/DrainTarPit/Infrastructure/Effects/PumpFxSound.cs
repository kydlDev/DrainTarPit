// PumpFxSound.cs - / The sounds of the pump effects (PumpFx): the recordings (asset bundles), one voice ...

using System;
using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Audio;

namespace DrainTarPit.Effects;

/// The sounds of the pump effects (PumpFx): the recordings (asset bundles), one voice per clip with tail fade, the
/// synthesised stroke fallback.
internal static partial class PumpFxSound
{
    private const uint LcgMultiplier = 1664525u; // the classic LCG pair (Numerical Recipes)
    private const uint LcgIncrement = 1013904223u;

    private const float Number0p7 = 0.7f;

    private const double Number22 = 2d;
    private const float Number2p2 = 2.2f;
    private const float Number0p2 = 0.2f;
    private const float Epsilon0p005 = 0.005f;
    private const float Number0p012 = 0.01f;
    private const float Number0p35 = 0.35f;
    private const float Number30 = 30f;
    private const float Number23 = 2f;
    private const float Number0p08 = 0.08f;
    private const float Number100 = 100f;

    internal const string PumpUp = "pump_up", OilPumped = "oil_pumped";

    // user, 2026-10-20 (audio/source/pump-scratching.ogg cut at 0.98 s: first half = piston going down, second half =
    // going up; water-splash.mp3)
    internal const string ScratchDown = "pump_scratch_down",
        ScratchUp = "pump_scratch_up",
        WaterSplash = "water_splash";

    // --- dry routing ([Effects] DrySound, default on)
    // -------------------------------------------------------------------- The game's MasterMixer has an "SFX Reverb"
    // on the SFX group; in its Default (outdoor) snapshot that reverb is loud (Reverb +293 mB, decay 0.5 s; read from
    // the AssetRipper copy of MasterMixer.mixer, 2026-10-20). Indoors / in the menu it is off. A recording of 5 strokes
    // showed an attenuated copy of every lever hit ~0.28 s and ~0.35 s after it: that was the echo. The parent group
    // "Effects" (Master/Effects) has only an attenuation, so the pump sounds go there; the player's sound-effects
    // volume (exposed mixer parameter "SfxVol", set by the game's settings, it belongs to the SFX group we skip) is
    // applied to the AudioSource instead.
    private const string SfxVolParam = "SfxVol";

    // --- synthesised clips
    // ---------------------------------------------------------------------------------------------
    private const int Rate = 22050;
    private static AudioMixerGroup _group;
    private static bool _groupResolved;

    // --- recorded clips ---------------------------------------------------------------------------------------------
    internal static readonly Dictionary<string, AudioClip> Clips = new();
    internal static readonly HashSet<string> NotInBundle = new(), Pending = new(), Failed = new();
    private static AudioMixerGroup _dry;
    private static bool _dryResolved;

    // One voice per clip: a new stroke fades the previous one out (0.08 s) instead of letting two copies ring over each
    // other (that overlap - the long reverb-like tail of pump_up on top of the next stroke - sounded like an echo).
    // tailSeconds > 0: the clip is faded out that long after its loudest moment (cuts the baked-in reverb tail); 0 =
    // play it whole.
    internal static readonly Dictionary<AudioClip, SfxVoice> Voices = new();

    internal static readonly Dictionary<AudioClip, Vector2>
        Analysis = new(); // x = loudest moment (s, -1 = unknown), y = first audible moment (s)

    // AudioClip.GetData has a Span<float> overload in newer Unity; net48 has no Span<>, so the float[] overload is
    // called via reflection (CS7069 otherwise).
    internal static readonly MethodInfo MGetData =
        typeof(AudioClip).GetMethod("GetData", new[] { typeof(float[]), typeof(int) });

    // T-069: the water splash has its own volume (WaterAndTarPools [Effects] EffectsVolume); -1 = [Effects]
    // EffectsVolume of DrainTarPit
    private static float _volumeOverride = -1f;

    internal static bool Loading(string key)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.Loading", Number22, $"PumpFxSound.Loading(key={key})");
        }

        return Pending.Contains(key);
    }

    /// The recording `key`: from DrainTarPit's asset bundle, or one another mod handed in (PoolHooks.Clips:
    /// WaterAndTarPools' water splash). null when it does not exist anywhere (logged once). T-073: nothing is written
    /// to disk any more - the .ogg files used to be embedded in the DLL, written to the temp folder and read back with
    /// UnityWebRequest, which looks like a "dropper" to virus
    /// scanners;
    /// they are in the bundles now.
    internal static AudioClip Clip(string key)
    {
        AudioClip c;
        if (Clips.TryGetValue(key, out c))
        {
            AudioClip clipResult = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Clip:84", Number22, $"PumpFxSound.Clip: returns {clipResult} (line 84)");
            }

            return clipResult;
        }

        if (Plugin.Bundle != null && !NotInBundle.Contains(key))
        {
            c = Plugin.Bundle.LoadAsset<AudioClip>("assets/audio/" + key + ".ogg");
            if (c != null)
            {
                Clips[key] = c;
                ModLog.Verbose("Sound '" + key + "' loaded from bundle (" + c.length.ToString("0.00") + " s)");
                return c;
            }

            NotInBundle.Add(key);
        }

        if (PoolHooks.Clips.TryGetValue(key, out c) && c != null)
        {
            Clips[key] = c;
            ModLog.Verbose("Sound '" + key + "' from WaterAndTarPools (" + c.length.ToString("0.00") + " s)");
            return c;
        }

        if (Failed.Add(key))
        {
            ModLog.Verbose("Sound '" + key + "' is not available (not in the bundle" +
                           (key == WaterSplash ? ", WaterAndTarPools not installed" : "") + ")");
        }

        return null;
    }

    internal static void Fail(string key, string why)
    {
        Pending.Remove(key);
        Failed.Add(key);
        ModLog.Warn("Sound '" + key + "' unavailable (" + why + ") - using the synthesised sound.");
    }

    // --- sound ------------------------------------------------------------------------------------------------------
    // Routed through the same mixer group as the game's own effects (found on a vanilla sfx prefab) so the player's
    // sound-effect volume applies; without one the clip is simply played at EffectsVolume.
    internal static AudioMixerGroup Group()
    {
        if (_groupResolved)
        {
            AudioMixerGroup groupResult = _group;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Group:136", Number22, $"PumpFxSound.Group: returns {groupResult} (line 136)");
            }

            return groupResult;
        }

        if (ZNetScene.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Group:60", Number22,
                    $"PumpFxSound.Group: returns null (line 147) - when ZNetScene.instance == null: " +
                    $"ZNetScene.instance={ZNetScene.instance}");
            }

            return null;
        }

        _groupResolved = true;
        _group = FindSfxGroup();
        ModLog.Verbose("Sound: SFX mixer group " + DescribeGroup(_group));
        return _group;
    }

    private static readonly string[] SfxPrefabs =
        { "sfx_build_hammer_wood", "sfx_wood_break", "sfx_build_hammer_default", "sfx_build_hammer_metal" };

    /// The first mixer group found on a vanilla sfx prefab (null when none has one).
    private static AudioMixerGroup FindSfxGroup()
    {
        foreach (string n in SfxPrefabs)
        {
            AudioMixerGroup found = GroupOfPrefab(n);
            if (found != null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpFxSound.FindSfxGroup:found", Number22,
                        $"PumpFxSound.FindSfxGroup: returns {found} (prefab {n})");
                }

                return found;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.FindSfxGroup:none", Number22,
                $"PumpFxSound.FindSfxGroup: returns null - none of {SfxPrefabs.Length} prefabs has a mixer group");
        }

        return null;
    }

    private static AudioMixerGroup GroupOfPrefab(string prefabName)
    {
        GameObject p = ZNetScene.instance.GetPrefab(prefabName);
        AudioSource src = p != null ? p.GetComponentInChildren<AudioSource>(true) : null;
        AudioMixerGroup g = src != null ? src.outputAudioMixerGroup : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.GroupOfPrefab", Number22,
                $"PumpFxSound.GroupOfPrefab: returns {g} (prefab={prefabName}, found={p != null})");
        }

        return g;
    }

    private static string DescribeGroup(AudioMixerGroup g)
    {
        string text;
        if (g == null)
        {
            text = "not found (sounds play without a group)";
        }
        else
        {
            string mixerName = g.audioMixer != null ? g.audioMixer.name : "?";
            text = "'" + g.name + "' of mixer '" + mixerName + "'";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.DescribeGroup", Number22, $"PumpFxSound.DescribeGroup: returns {text}");
        }

        return text;
    }

    internal static AudioMixerGroup DryGroup()
    {
        if (_dryResolved)
        {
            AudioMixerGroup dryGroup = _dry;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.DryGroup:182", Number22,
                    $"PumpFxSound.DryGroup: returns {dryGroup} (line 182)");
            }

            return dryGroup;
        }

        AudioMixerGroup sfx = Group();
        if (sfx == null || sfx.audioMixer == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.DryGroup:86", Number22,
                    $"PumpFxSound.DryGroup: returns null (line 194) - when sfx == null || sfx.audioMixer == null: " +
                    $"sfx={sfx}");
            }

            return null;
        } // try again later (no world yet)

        _dryResolved = true;
        _dry = FindEffectsGroup(sfx);

        ModLog.Verbose("Sound: dry group " + (_dry != null
            ? "'Effects' found, pump sounds play without the SFX reverb"
            : "NOT found, pump sounds use the SFX group (with its reverb)"));
        return _dry;
    }

    private static AudioMixerGroup PickEffects(AudioMixerGroup[] groups)
    {
        foreach (AudioMixerGroup g in groups)
        {
            if (g != null && g.name == "Effects")
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpFxSound.PickEffects", Number22,
                        $"PumpFxSound.PickEffects: returns {g} (of {groups.Length})");
                }

                return g;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.PickEffects:none", Number22,
                $"PumpFxSound.PickEffects: returns null (of {groups.Length})");
        }

        return null;
    }

    /// The mixer's "Effects" group (dry, no SFX reverb); null when it is not found or the lookup fails.
    private static AudioMixerGroup FindEffectsGroup(AudioMixerGroup sfx)
    {
        try
        {
            AudioMixerGroup g = PickEffects(sfx.audioMixer.FindMatchingGroups("Effects"));
            if (g != null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpFxSound.FindEffectsGroup:found", Number22,
                        $"PumpFxSound.FindEffectsGroup: returns {g}");
                }

                return g;
            }
        }
        catch (ArgumentException e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("Sound: Effects group lookup refused: " + e.Message);
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Sound: Effects group lookup failed, pump sounds keep the SFX reverb: " + e.Message);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.FindEffectsGroup:none", Number22,
                $"PumpFxSound.FindEffectsGroup: returns null (mixer={sfx.audioMixer})");
        }

        return null;
    }

    /// The game's sound-effects volume as a factor 0..1 (mixer parameter SfxVol, in dB). 1 when it cannot be read.
    internal static float SfxGain(AudioMixerGroup anyGroup)
    {
        float db;
        if (anyGroup == null || anyGroup.audioMixer == null || !anyGroup.audioMixer.GetFloat(SfxVolParam, out db))
        {
            ModLog.Verbose("Sound: '" + SfxVolParam + "' not readable, sound-effects volume taken as 100 %");
            return 1f;
        }

        float gain = db <= -79.9f ? 0f : Mathf.Clamp01(Mathf.Pow(10f, db / 20f));
        ModLog.Verbose("Sound: sound-effects volume " + db.ToString("0.0") + " dB = " +
                       (gain * Number100).ToString("0") +
                       " %");
        return gain;
    }

    private static int LoudestSample(float[] d)
    {
        int best = 0;
        float peak = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float v = Mathf.Abs(d[i]);
            if (v > peak)
            {
                peak = v;
                best = i;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.LoudestSample", Number22,
                $"PumpFxSound.LoudestSample: returns {best} (samples={d.Length}, peak={peak})");
        }

        return best;
    }

    /// Index of the first sample whose size reaches `threshold` (-1 when none does).
    private static int FirstSampleAbove(float[] d, float threshold)
    {
        int found = -1;
        for (int i = 0; i < d.Length && found < 0; i++)
        {
            if (Mathf.Abs(d[i]) >= threshold)
            {
                found = i;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.FirstSampleAbove", Number22,
                $"PumpFxSound.FirstSampleAbove: returns {found} (threshold={threshold}, samples={d.Length})");
        }

        return found;
    }

    // One pass over the clip: where the loudest sample is (the main hit) and where the first sample above 5 % of that
    // is (the recording may start with silence / a very quiet lead-in; the pour sound is started from there, so what
    // you HEAR starts when the stream starts).
    internal static Vector2 Analyze(AudioClip clip)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.Analyze", Number22, $"PumpFxSound.Analyze(clip={clip})");
        }

        Vector2 r;
        if (Analysis.TryGetValue(clip, out r))
        {
            Vector2 analyze = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Analyze:263", Number22, $"PumpFxSound.Analyze: returns {analyze} (line 263)");
            }

            return analyze;
        }

        r = new Vector2(-1f, 0f);
        try
        {
            float[] d = new float[clip.samples * clip.channels];
            if (MGetData != null && (bool)MGetData.Invoke(clip, new object[] { d, 0 }))
            {
                int best = LoudestSample(d);
                float peak = d.Length > 0 ? Mathf.Abs(d[best]) : 0f;
                r.x = best / clip.channels / (float)clip.frequency;
                int first = FirstSampleAbove(d, peak * 0.05f);
                if (first >= 0)
                {
                    r.y = Mathf.Max(0f, first / clip.channels / (float)clip.frequency - Number0p012);
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"PumpFxSound.Analyze: {ex.GetType().FullName}: {ex.Message} while reading the samples " +
                $"of {clip.name} - analysis left as it is");
        }

        Analysis[clip] = r;
        {
            Vector2 analyzeResult = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Analyze:311", Number22,
                    $"PumpFxSound.Analyze: returns {analyzeResult} (line 311)");
            }

            return analyzeResult;
        }
    }

    internal static float PeakTime(AudioClip clip)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.PeakTime", Number22, $"PumpFxSound.PeakTime(clip={clip})");
        }

        return Analyze(clip).x;
    }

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
