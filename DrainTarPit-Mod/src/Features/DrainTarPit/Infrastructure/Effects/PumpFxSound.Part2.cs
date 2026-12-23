// PumpFxSound.Part2.cs - more members of PumpFxSound (class split: no class over 500 lines)

using System;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace DrainTarPit.Effects;

internal static partial class PumpFxSound
{
    /// Like Sound, with `volume` instead of [Effects] EffectsVolume. Returns the volume used.
    internal static float SoundWithVolume(Vector3 pos, AudioClip clip, float volume, float gain, float tailSeconds,
        bool skipLead)
    {
        _volumeOverride = Mathf.Clamp01(volume);
        try
        {
            Sound(pos, clip, gain, tailSeconds, skipLead, Span.Whole);
        }
        finally
        {
            _volumeOverride = -1f;
        }

        ModLog.Verbose("Sound: '" + (clip != null ? clip.name : "?") + "' with its own volume " +
                       volume.ToString("0.00"));
        return volume;
    }

    /// True when nothing is to be played: the clip is not loaded (yet), or [Effects] SoundEffects is off (T-068: "if
    /// set to off, then it should disable any audio effects from this mod": every sound of the mod goes through here).
    private static bool SoundSuppressed(AudioClip clip)
    {
        bool suppressed = true;
        if (clip == null)
        {
            ModLog.Verbose($"Sound: nothing played, the clip is not loaded (yet) (clip={clip != null})");
        }
        else if (ModSettings.SoundEffects != null && !ModSettings.SoundEffects.Value)
        {
            ModLog.Verbose("Sound: '" + clip.name + "' not played ([Effects] SoundEffects off)");
        }
        else
        {
            suppressed = false;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.SoundSuppressed", LogSeconds,
                $"PumpFxSound.SoundSuppressed: returns {suppressed} (clip={clip})");
        }

        return suppressed;
    }

    /// Only a copy that is already past its main hit is faded; one still building up to it plays on.
    private static void FadeOldCopy(AudioClip clip)
    {
        SfxVoice old;
        if (Voices.TryGetValue(clip, out old))
        {
            if (old != null && old.Src != null && (old.PeakT < 0f || old.Src.time >= old.PeakT))
            {
                old.FadeOut(CutFade);
            }

            Voices.Remove(clip);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.FadeOldCopy", LogSeconds, $"PumpFxSound.FadeOldCopy: clip={clip}, old={old}");
        }
    }

    /// Sends the source to the mixer group (dry: the SFX group's volume is skipped, applied here, no reverb zones).
    /// Returns the volume to use and a log text about the group.
    private static (float Volume, string Group) RouteOutput(AudioSource a, float vol)
    {
        AudioMixerGroup dry = ModSettings.DrySound.Value ? DryGroup() : null;
        AudioMixerGroup g = dry ?? Group();
        if (g != null)
        {
            a.outputAudioMixerGroup = g;
        }

        if (dry != null)
        {
            vol *= SfxGain(dry); // the SFX group's volume (the player's slider) is skipped with it: apply it here
            a.bypassReverbZones = true;
            a.reverbZoneMix = 0f; // no world reverb zones either
        }

        string group = ", group " + (g != null ? g.name : "none") + (dry != null ? " (dry)" : "");
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.RouteOutput", LogSeconds,
                $"PumpFxSound.RouteOutput: returns volume {vol}{group}");
        }

        return (vol, group);
    }

    private static SfxVoice BuildVoice(GameObject go, AudioClip clip, Vector3 pos, float gain, float tailSeconds)
    {
        AudioSource a = go.AddComponent<AudioSource>();
        float vol = Mathf.Clamp01((_volumeOverride >= 0f ? _volumeOverride : ModSettings.EffectsVolume.Value) * gain);
        a.clip = clip;
        a.spatialBlend = 1f;
        a.minDistance = SoundNear;
        a.maxDistance = SoundFar;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.dopplerLevel = 0f;
        a.playOnAwake = false;
        (float Volume, string Group) routed = RouteOutput(a, vol);
        vol = routed.Volume;
        a.volume = vol;
        ModLog.Verbose("Sound '" + clip.name + "' at " + pos.ToString("0.0") + ": volume " + vol.ToString("0.00") +
                       routed.Group +
                       (tailSeconds > MinFade ? ", tail fade " + tailSeconds.ToString("0.00") + " s" : ""));
        SfxVoice voice = go.AddComponent<SfxVoice>();
        voice.Src = a;
        voice.Volume = vol;
        float peak = PeakTime(clip);
        voice.PeakT = peak;
        if (tailSeconds > MinFade && peak >= 0f)
        {
            voice.FadeEnd = peak + tailSeconds;
            voice.FadeStart = peak + tailSeconds * TailHold;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.BuildVoice", LogSeconds,
                $"PumpFxSound.BuildVoice: returns voice (clip={clip}, volume={vol}, peak={peak})");
        }

        return voice;
    }

    /// Pitch, fade end and start position from the span. Returns the pitch and the clip time the sound starts at.
    private static (float Pitch, float From) ApplySpan(SfxVoice voice, AudioClip clip, Span span, bool skipLead)
    {
        AudioSource a = voice.Src;
        float pitch = Mathf.Clamp(span.Pitch <= 0f ? 1f : span.Pitch, 0.5f, 2f);
        a.pitch = pitch;
        LimitFade(voice, span, pitch);
        float from = StartTime(clip, span, skipLead);
        if (from > Epsilon0p005)
        {
            from = SeekTo(a, clip, from);
        }

        LogSpan(voice, clip, span, from, pitch);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.ApplySpan", LogSeconds,
                $"PumpFxSound.ApplySpan: returns pitch={pitch}, from={from} (clip={clip})");
        }

        return (pitch, from);
    }

    /// The sound must be gone by span.EndAt (clip time): the next part of the stroke starts there.
    private static void LimitFade(SfxVoice voice, Span span, float pitch)
    {
        bool limited = span.EndAt > 0f && (voice.FadeEnd <= 0f || span.EndAt < voice.FadeEnd);
        if (limited)
        {
            voice.FadeEnd = span.EndAt;
            voice.FadeStart = Mathf.Max(0f, span.EndAt - Mathf.Max(MinFade, span.Fade) * pitch);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.LimitFade", LogSeconds,
                $"PumpFxSound.LimitFade: limited={limited}, fadeEnd={voice.FadeEnd}, fadeStart={voice.FadeStart}");
        }
    }

    private static float StartTime(AudioClip clip, Span span, bool skipLead)
    {
        float from = span.StartAt;
        if (from < 0f)
        {
            from = skipLead ? Analyze(clip).y : 0f;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.StartTime", LogSeconds,
                $"PumpFxSound.StartTime: returns {from} (startAt={span.StartAt}, skipLead={skipLead})");
        }

        return from;
    }

    private static void LogSpan(SfxVoice voice, AudioClip clip, Span span, float from, float pitch)
    {
        bool changed = span.StartAt >= 0f || span.EndAt > 0f || !Mathf.Approximately(pitch, 1f);
        if (changed)
        {
            ModLog.Verbose("Sound '" + clip.name + "': clip time " + from.ToString("0.00") + " - " +
                           (voice.FadeEnd > 0f ? voice.FadeEnd.ToString("0.00") : clip.length.ToString("0.00")) +
                           " s at speed " + pitch.ToString("0.00"));
        }
        else if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.LogSpan", LogSeconds, $"PumpFxSound.LogSpan: unchanged span (clip={clip})");
        }
        else
        {
            // unchanged span and the debug log is off: nothing to say
        }
    }

    /// Starts the source at clip time `from`; returns the start used (0 when the position is refused).
    private static float SeekTo(AudioSource a, AudioClip clip, float from)
    {
        float used = from;
        try
        {
            a.timeSamples = Mathf.Clamp((int)(from * clip.frequency), 0, Mathf.Max(0, clip.samples - 1));
        }
        catch (ArgumentException e)
        {
            ModLog.Warn("Sound '" + clip.name + "': start at " + from.ToString("0.00") + " s refused (" + e.Message +
                        "), plays from 0");
            used = 0f;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.SeekTo", LogSeconds, $"PumpFxSound.SeekTo: returns {used} (from={from})");
        }

        return used;
    }

    internal static void Sound(Vector3 pos, AudioClip clip, float gain, float tailSeconds, bool skipLead, Span span)
    {
        if (SoundSuppressed(clip))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxSound.Sound:skip", LogSeconds,
                    $"PumpFxSound.Sound: returns (suppressed) - inputs (clip={clip}, pos={pos})");
            }

            return;
        }

        FadeOldCopy(clip);
        var go = new GameObject("DTP_sfx");
        go.transform.position = pos;
        SfxVoice voice = BuildVoice(go, clip, pos, gain, tailSeconds);
        (float Pitch, float From) played = ApplySpan(voice, clip, span, skipLead);
        Voices[clip] = voice;
        voice.Src.Play();
        Object.Destroy(go, (clip.length - played.From) / played.Pitch + DestroyMargin);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxSound.Sound", LogSeconds,
                $"PumpFxSound.Sound: clip={clip}, pos={pos}, pitch={played.Pitch}, from={played.From}");
        }
    }

    /// A repeatable white-noise sample in [-1, 1) (linear congruential, same sound every run).
    private static float NextNoise(ref uint seed)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SfxVoice.NextNoise", LogSeconds, $"SfxVoice.NextNoise(seed={seed})");
        }

        seed = seed * LcgMultiplier + LcgIncrement;
        {
            float nextNoise = (seed >> 8) / 8388608f - 1f;
            if (RuleLog.IsOn())
            {
                ModLog.Every("SfxVoice.NextNoise:475", LogSeconds, $"SfxVoice.NextNoise: returns {nextNoise} (line " +
                                                                   $"475)");
            }

            return nextNoise;
        }
    }

    internal static AudioClip MakeStroke()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SfxVoice.MakeStroke", LogSeconds,
                $"SfxVoice.MakeStroke: building the stroke noise at {Rate} Hz");
        }

        const int n = (int)(0.7f * Rate);
        float[] d = new float[n];
        uint seed = 7;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float cutoff = Mathf.Lerp(1400f, 250f, Mathf.Clamp01(t / 0.5f));
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            lp += a * (NextNoise(ref seed) - lp);
            float env = (1f - Mathf.Exp(-t * 60f)) * Mathf.Exp(-t * 4.5f);
            float thump = Mathf.Sin(2f * Mathf.PI * (70f - 30f * t) * t) * Mathf.Exp(-t * 16f);
            float gurgle = Mathf.Sin(2f * Mathf.PI * (160f + 60f * Mathf.Sin(2f * Mathf.PI * 14f * t)) * t) *
                           Mathf.Exp(-t * 7f) * 0.25f;
            d[i] = lp * env * NoiseGain + thump * ThumpGain + gurgle;
        }

        {
            AudioClip make = Make("DTP_Stroke", d);
            if (RuleLog.IsOn())
            {
                ModLog.Every("SfxVoice.MakeStroke:510", LogSeconds, $"SfxVoice.MakeStroke: returns {make} (line 510)");
            }

            return make;
        }
    }

    internal static AudioClip Make(string name, float[] d)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("SfxVoice.Make", LogSeconds, $"SfxVoice.Make(name={name}, d={d})");
        }

        float peak = 0.0001f;
        for (int i = 0; i < d.Length; i++)
        {
            peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        }

        float k = 0.85f / peak;
        for (int i = 0; i < d.Length; i++)
        {
            d[i] *= k;
        }

        int fade = Mathf.Min(64, d.Length); // no click at the end
        for (int i = 0; i < fade; i++)
        {
            d[d.Length - 1 - i] *= i / (float)fade;
        }

        // non-streaming clip filled by a reader callback (called once with the whole buffer)
        return AudioClip.Create(name, d.Length, 1, Rate, false,
            buf => { Array.Copy(d, 0, buf, 0, Math.Min(buf.Length, d.Length)); });
    }
}
