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

    private const float ThumpGain = 0.7f;

    private const double LogSeconds = 2d;
    private const float NoiseGain = 2.2f;
    private const float DestroyMargin = 0.2f;
    private const float Epsilon0p005 = 0.005f;
    private const float MinFade = 0.01f;
    private const float LeadIn = 0.01f;
    private const float TailHold = 0.35f;
    private const float SoundFar = 30f;
    private const float SoundNear = 2f;
    private const float CutFade = 0.08f;
    private const float Percent = 100f;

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

    private static readonly string[] SfxPrefabs =
        { "sfx_build_hammer_wood", "sfx_wood_break", "sfx_build_hammer_default", "sfx_build_hammer_metal" };

    internal static bool Loading(string key)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.Loading", LogSeconds, $"PumpFxSound.Loading(key={key})");
        }

        return Pending.Contains(key);
    }

    /// The recording `key`: from DrainTarPit's asset bundle, or one another mod handed in (PoolHooks.Clips:
    /// WaterAndTarPools' water splash). null when it does not exist anywhere (logged once). T-073: nothing is written
    /// to disk any more - the .ogg files used to be embedded in the DLL, written to the temp folder and read back with
    /// UnityWebRequest, which looks like a "dropper" to virus scanners; they are in the bundles now.
    internal static AudioClip Clip(string key)
    {
        AudioClip c;
        if (Clips.TryGetValue(key, out c))
        {
            AudioClip clipResult = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Clip:84", LogSeconds, $"PumpFxSound.Clip: returns {clipResult} (line 84)");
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
                ModLog.Every("PumpFxSound.Group:136", LogSeconds, $"PumpFxSound.Group: returns {groupResult} (line " +
                                                                  $"136)");
            }

            return groupResult;
        }

        if (ZNetScene.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Group:60", LogSeconds,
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
                    ModLog.Every("PumpFxSound.FindSfxGroup:found", LogSeconds,
                        $"PumpFxSound.FindSfxGroup: returns {found} (prefab {n})");
                }

                return found;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.FindSfxGroup:none", LogSeconds,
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
            ModLog.Every("PumpFxSound.GroupOfPrefab", LogSeconds,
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
            ModLog.Every("PumpFxSound.DescribeGroup", LogSeconds, $"PumpFxSound.DescribeGroup: returns {text}");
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
                ModLog.Every("PumpFxSound.DryGroup:182", LogSeconds,
                    $"PumpFxSound.DryGroup: returns {dryGroup} (line 182)");
            }

            return dryGroup;
        }

        AudioMixerGroup sfx = Group();
        if (sfx == null || sfx.audioMixer == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.DryGroup:86", LogSeconds,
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
                    ModLog.Every("PumpFxSound.PickEffects", LogSeconds,
                        $"PumpFxSound.PickEffects: returns {g} (of {groups.Length})");
                }

                return g;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.PickEffects:none", LogSeconds,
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
                    ModLog.Every("PumpFxSound.FindEffectsGroup:found", LogSeconds,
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
            ModLog.Every("PumpFxSound.FindEffectsGroup:none", LogSeconds,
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
                       (gain * Percent).ToString("0") +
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
            ModLog.Every("PumpFxSound.LoudestSample", LogSeconds,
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
            ModLog.Every("PumpFxSound.FirstSampleAbove", LogSeconds,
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
            ModLog.Every("PumpFxSound.Analyze", LogSeconds, $"PumpFxSound.Analyze(clip={clip})");
        }

        Vector2 r;
        if (Analysis.TryGetValue(clip, out r))
        {
            Vector2 analyze = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Analyze:263", LogSeconds, $"PumpFxSound.Analyze: returns {analyze} (line " +
                                                                    $"263)");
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
                    r.y = Mathf.Max(0f, first / clip.channels / (float)clip.frequency - LeadIn);
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"PumpFxSound.Analyze: {ex.GetType().FullName}: {ex.Message} while reading the samples of " +
                $"{clip.name} - analysis left as it is");
        }

        Analysis[clip] = r;
        {
            Vector2 analyzeResult = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Analyze:311", LogSeconds,
                    $"PumpFxSound.Analyze: returns {analyzeResult} (line 311)");
            }

            return analyzeResult;
        }
    }

    internal static float PeakTime(AudioClip clip)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.PeakTime", LogSeconds, $"PumpFxSound.PeakTime(clip={clip})");
        }

        return Analyze(clip).x;
    }
}
