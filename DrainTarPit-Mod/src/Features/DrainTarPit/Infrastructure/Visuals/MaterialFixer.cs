// MaterialFixer.cs - Bundle materials were authored for HDRP/Lit (not present in Valheim). At load time ...

using System;
using System.Collections.Generic;
using System.Text;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrainTarPit.Visuals;

/// <summary>
///     Bundle materials were authored for HDRP/Lit (not present in Valheim). At load time this swaps them to a Valheim
///     shader (default Custom/Piece) and remaps the textures: _BaseColorMap -> _MainTex (sRGB, straight copy)
///     _NormalMap -> _BumpMap (straight copy: the bundle's normal maps are already in Unity's DXT5nm layout, R=1 G=y
///     A=x, which is what Valheim's shaders decode. Do NOT re-swizzle.) _MaskMap -> _MetallicTex (HDRP mask R=metal,
///     A=smoothness; same layout, no repack) _EmissionColor is forced to black (HDRP leaves a white one behind -> white
///     glowing models).
/// </summary>
internal static partial class MaterialFixer
{
    private const float Number0p01 = 0.01f;
    private const int Number2553 = 255;

    private const float Number1002 = 100f;
    private const float Number2552 = 255f;

    private const double Number2 = 2d;
    private const int Number3000 = 3000;
    private const float Number22 = 2f;
    private const float Number0p4 = 0.4f;
    private const float Number100 = 100f;
    private const float Number255 = 255f;
    private const int Number256 = 256;
    private const float Number1p001 = 1.001f;

    private static readonly HashSet<Material> Done = new();
    private static Shader _shader;
    private static bool _resolved;

    // --- brighter colour textures
    // -------------------------------------------------------------------------------------
    private static readonly Dictionary<Texture, Texture> BrightCache = new();

    // --- see-through hoses
    // -------------------------------------------------------------------------------------------- Two config
    // categories (ModSettingsHose, user 2026-10-20):
    //  [Build Time Hose Visuals] Build Hose Style / Opacity: when either changes (RequestRefresh) the next Tick - on
    //  the main thread - re-applies
    //   the look to the registered hose PREFABS, so the build ghost and every hose placed from then on have it. A
    //   placed hose stores the look it was built with in its ZDO (DtpPiece.KeepHoseLook), once, and nothing ever
    //   changes that stamp.
    //  [World Hose Visuals] World Hose Style / Opacity: when either changes (RequestWorldRefresh) every loaded hose is
    //  shown again through
    //   DtpPiece.ShowHoseLook: Default = its own stamp, Transparent / Solid = that for all (World Hose Opacity). Every
    //   load does the same.
    // Each translucent material is a separate copy per opacity (never edited afterwards), so showing one look never
    // changes another hose.
    private static volatile bool _worldRefreshPending;

    private static bool _noStandardLogged;

    private static readonly Dictionary<string, Material>
        ClearCache = new(); // original wall material + opacity -> its see-through copy

    private static readonly Dictionary<Material, Material>
        ClearOrigin = new(); // see-through copy -> the original wall material

    private static readonly List<GameObject> HosePrefabs = new();
    private static volatile bool _refreshPending;

    // T-46 (dtp hosecheck, 20:23): a hose loaded with World Hose Style = Transparent had the wall material
    // "DTP_LeatherTarred_clear (Instance)" - a COPY of our see-through material that the game made for that piece (the
    // "(Instance)" copy), which is not in ClearOrigin. So it counted as the hose's original, and "Solid" put that
    // see-through copy back: the hose stayed transparent until a restart with World = Solid. Now the solid material is
    // found by name ("DTP_LeatherTarred") among the solid wall materials remembered from the hose prefabs.
    private static readonly Dictionary<string, Material> SolidByName = new();

    // Valheim's player build strips 'Standard'. Fall back to shaders Unity always ships: Sprites/Default (texture +
    // tint + alpha blend, double-sided, unlit) and Hidden/Internal-Colored (flat tint + alpha blend).
    private static Shader _clearShader;
    private static bool _clearResolved;

    private static bool WantsClear => ModSettings.EffBuildStyle == HoseStyleOption.Transparent &&
                                      SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

    internal static Shader ResolveShader()
    {
        if (_resolved)
        {
            Shader resolveShader = _shader;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ResolveShader:28", Number2,
                    $"MaterialFixer.ResolveShader: returns {resolveShader} (line 81)");
            }

            return resolveShader;
        }

        _resolved = true;

        // Dedicated server / -nographics: there is no renderer, nothing to fix.
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            ModLog.Info(
                $"No graphics device (dedicated server?) - skipping material fix " +
                $"(device={SystemInfo.graphicsDeviceType}).");
            return null;
        }

        string wanted = ModSettings.ShaderName.Value;
        _shader = FindShader(wanted);
        if (_shader == null)
        {
            ModLog.Warn("Shader '" + wanted + "' not found, trying Custom/Piece, then Standard.");
            _shader = FindShader("Custom/Piece") ?? FindShader("Standard");
        }

        if (_shader == null)
        {
            ModLog.Error($"No usable replacement shader found; materials will render pink (shader={_shader != null}).");
        }
        else
        {
            ModLog.Info("Material shader: " + _shader.name);
            LogShaderProperties(_shader);
        }

        {
            Shader resolveShaderResult = _shader;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ResolveShader:52", Number2,
                    $"MaterialFixer.ResolveShader: returns {resolveShaderResult} (line 121)");
            }

            return resolveShaderResult;
        }
    }

    private static Shader FindShader(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.FindShader", Number2, $"MaterialFixer.FindShader(name={name})");
        }

        if (string.IsNullOrEmpty(name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.FindShader:58", Number2,
                    $"MaterialFixer.FindShader: returns null (line 140) - inputs (name={name})");
            }

            return null;
        }

        var s = Shader.Find(name);
        if (s != null)
        {
            Shader findShader = s;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.FindShader:60", Number2,
                    $"MaterialFixer.FindShader: returns {findShader} (line 153)");
            }

            return findShader;
        }

        try
        {
            Shader found = KyPrefabs.Asset<Shader>(name);
            ModLog.Verbose(
                $"MaterialFixer.FindShader: returns {(found != null ? found.name : "none")} (line 163) - looked up " +
                $"'{name}'");
            return found;
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"MaterialFixer.FindShader: returns none (line 170) - {ex.GetType().FullName}: {ex.Message} looking " +
                $"up '{name}'");
            return null;
        }
    }

    private static void LogShaderProperties(Shader s)
    {
        if (!ModSettings.DebugLog.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.LogShaderProperties:66", Number2,
                    $"MaterialFixer.LogShaderProperties: returns (line 183) - inputs (s={s})");
            }

            return;
        }

        var sb = new StringBuilder();
        int n = s.GetPropertyCount();
        for (int i = 0; i < n; i++)
        {
            sb.Append(s.GetPropertyName(i)).Append(':').Append(s.GetPropertyType(i)).Append("  ");
        }

        ModLog.Info("Shader properties: " + sb);
    }

    internal static void Apply(GameObject prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Apply", Number2, $"MaterialFixer.Apply(prefab={prefab})");
        }

        Shader shader = ResolveShader();
        if (shader == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Apply:77", Number2,
                    $"MaterialFixer.Apply: returns (line 212) - inputs (prefab={prefab})");
            }

            return;
        }

        foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null)
                {
                    Fix(mats[i], shader);
                }
            }

            r.sharedMaterials = mats;
        }
    }

    private static void Fix(Material m, Shader shader)
    {
        bool first = Done.Add(m); // shared between prefabs: convert once
        bool convert = first && m.shader != shader;
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Fix:done", Number2,
                $"MaterialFixer.Fix: convert={convert} (m={m}, first={first}, shader={shader})");
        }

        if (convert)
        {
            ConvertHdrp(m, shader);
        }
    }

    private static void ConvertHdrp(Material m, Shader shader)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ConvertHdrp", Number2, $"MaterialFixer.ConvertHdrp(m={m}, shader={shader})");
        }

        // KydlCore 1.3.0 (KyMaterials.ConvertHdrp, user 2026-12-16): the shader swap, the colour, normal and mask maps
        // and the emission clean-up are Core's now; the brighter colour texture (a DrainTarPit setting) stays here
        bool converted =
            KyMaterials.ConvertHdrp(m, shader, new KyHdrpOptions { UseMaskMap = ModSettings.UseMaskMap.Value });
        if (converted)
        {
            Texture albedo = GetTex(m, "_MainTex");
            Set(m, "_MainTex", Brighten(albedo, ModSettings.AlbedoBrightness.Value));
        }

        if (ModSettings.DebugLog.Value)
        {
            ModLog.Info("Fixed material " + m.name + " (converted=" + converted + ", albedo=" +
                        Name(GetTex(m, "_MainTex")) + ")");
        }
    }

    private static void SetFloatIfPresent(Material m, string property, float value)
    {
        bool present = m.HasProperty(property);
        if (present)
        {
            m.SetFloat(property, value);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.SetFloatIfPresent", Number2,
                $"MaterialFixer.SetFloatIfPresent: {property}={value} on {m} (present={present})");
        }
    }

    /// Expected outcome: a 256-entry table mapping a channel value c to c^(1/b) (0..255).
    private static byte[] GammaLut(float b)
    {
        byte[] lut = new byte[256];
        for (int i = 0; i < Number256; i++)
        {
            lut[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(i / Number255, 1f / b) * Number2552), 0,
                Number2553);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.GammaLut", Number2, $"MaterialFixer.GammaLut: b={b}, entries={lut.Length}");
        }

        return lut;
    }

    /// Expected outcome: the red, green and blue of every pixel replaced through the table (alpha kept).
    private static void ApplyLut(Color32[] px, byte[] lut)
    {
        for (int i = 0; i < px.Length; i++)
        {
            px[i].r = lut[px[i].r];
            px[i].g = lut[px[i].g];
            px[i].b = lut[px[i].b];
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyLut", Number2, $"MaterialFixer.ApplyLut: {px.Length} pixel(s)");
        }
    }
}
