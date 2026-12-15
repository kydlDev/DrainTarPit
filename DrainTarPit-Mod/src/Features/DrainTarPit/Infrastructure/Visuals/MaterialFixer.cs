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

        // read everything from the HDRP material *before* swapping the shader
        Texture albedo = GetTex(m, "_BaseColorMap") ?? GetTex(m, "_MainTex");
        Texture normal = GetTex(m, "_NormalMap");
        Texture mask = GetTex(m, "_MaskMap");
        Color tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        float metallic = FloatOr(m, "_Metallic", 0f);
        float smooth = FloatOr(m, "_Smoothness", 0.3f);
        float normalScale = FloatOr(m, "_NormalScale", 1f);

        m.shader = shader;
        m.shaderKeywords = new string[0]; // drop HDRP keywords (_MASKMAP, _NORMALMAP_TANGENT_SPACE, ...)

        ApplyColourMaps(m, albedo, normal, tint, normalScale);
        ApplyNoEmission(m);
        ApplyMaskOrScalars(m, mask, metallic, smooth);

        if (ModSettings.DebugLog.Value)
        {
            ModLog.Info("Fixed material " + m.name + " (albedo=" + Name(albedo) + ", normal=" + Name(normal) +
                        ", mask=" + Name(mask) + ")");
        }
    }

    /// Expected outcome: the material's float property, or the fallback when the shader has no such property.
    private static float FloatOr(Material m, string property, float fallback)
    {
        float value = m.HasProperty(property) ? m.GetFloat(property) : fallback;
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.FloatOr", Number2,
                $"MaterialFixer.FloatOr: returns {value} ({property} on {m}, fallback={fallback})");
        }

        return value;
    }

    /// Uses the HDRP mask map (piece shader or Standard) when the setting allows it and the shader has a slot for it,
    /// else sets plain metallic / smoothness values.
    private static void ApplyMaskOrScalars(Material m, Texture mask, float metallic, float smooth)
    {
        bool useMask = mask != null && ModSettings.UseMaskMap.Value;
        if (useMask && m.HasProperty("_MetallicTex"))
        {
            ApplyPieceMask(m, mask);
        }
        else if (useMask && m.HasProperty("_MetallicGlossMap"))
        {
            ApplyStandardMask(m, mask);
        }
        else
        {
            SetFloatIfPresent(m, "_Metallic", metallic);
            SetFloatIfPresent(m, "_Glossiness", smooth);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyMaskOrScalars", Number2,
                $"MaterialFixer.ApplyMaskOrScalars: {m} useMask={useMask} metallic={metallic} smooth={smooth}");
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

    private static void ApplyColourMaps(Material m, Texture albedo, Texture normal, Color tint, float normalScale)
    {
        Set(m, "_MainTex", Brighten(albedo, ModSettings.AlbedoBrightness.Value));
        if (m.HasProperty("_Color"))
        {
            m.SetColor("_Color", tint);
        }

        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normal); // already DXT5nm-swizzled by Unity's Normal-map import (R=1,G=y,A=x)
            SetFloatIfPresent(m, "_BumpScale", normalScale);
            m.EnableKeyword("_NORMALMAP");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyColourMaps", Number2,
                $"MaterialFixer.ApplyColourMaps: {m} albedo={albedo}, normal={normal}, tint={tint}");
        }
    }

    // HDRP materials carry a legacy white _EmissionColor; Custom/Piece reads it -> everything glows white.
    private static void ApplyNoEmission(Material m)
    {
        if (m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", Color.black);
        }

        if (m.HasProperty("_EmissionMap"))
        {
            m.SetTexture("_EmissionMap", null);
        }

        m.DisableKeyword("_EMISSION");
        if (m.HasProperty("_MetalColor"))
        {
            m.SetColor("_MetalColor", Color.white);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyNoEmission", Number2, $"MaterialFixer.ApplyNoEmission: material={m}");
        }
    }

    /// Valheim Custom/Piece: _MetallicTex (R metal, A smoothness = HDRP mask layout).
    private static void ApplyPieceMask(Material m, Texture mask)
    {
        m.SetTexture("_MetallicTex", mask);
        SetFloatIfPresent(m, "_Metallic", 1f);
        SetFloatIfPresent(m, "_MetallicAlphaGloss", 1f);
        SetFloatIfPresent(m, "_Glossiness", 1f);
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyPieceMask", Number2, $"MaterialFixer.ApplyPieceMask: {m} mask={mask}");
        }
    }

    /// Standard shader fallback.
    private static void ApplyStandardMask(Material m, Texture mask)
    {
        m.SetTexture("_MetallicGlossMap", mask);
        m.EnableKeyword("_METALLICGLOSSMAP");
        SetFloatIfPresent(m, "_GlossMapScale", 1f);
        if (m.HasProperty("_OcclusionMap"))
        {
            m.SetTexture("_OcclusionMap", mask);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyStandardMask", Number2,
                $"MaterialFixer.ApplyStandardMask: {m} mask={mask}");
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

    /// Gamma-lifted copy of a colour texture (c' = c^(1/b)); alpha is kept. Falls back to the original on any problem.
    private static Texture Brighten(Texture src, float b)
    {
        if (src == null || b <= Number1p001)
        {
            Texture brightenResult = src;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Brighten:153", Number2,
                    $"MaterialFixer.Brighten: returns {brightenResult} (line 367)");
            }

            return brightenResult;
        }

        Texture done;
        if (BrightCache.TryGetValue(src, out done))
        {
            Texture brightenValue = done;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Brighten:155", Number2,
                    $"MaterialFixer.Brighten: returns {brightenValue} (line 380)");
            }

            return brightenValue;
        }

        RenderTexture rt = null, prev = RenderTexture.active;
        try
        {
            rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            Color32[] px = t.GetPixels32();
            ApplyLut(px, GammaLut(b));
            t.SetPixels32(px);
            t.Apply(true);
            t.name = src.name + "_bright";
            t.wrapMode = src.wrapMode;
            t.filterMode = src.filterMode;
            BrightCache[src] = t;
            {
                Texture2D brighten2 = t;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("MaterialFixer.Brighten:172", Number2,
                        $"MaterialFixer.Brighten: returns {brighten2} (line 420)");
                }

                return brighten2;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Could not brighten texture " + src.name + ": " + e.Message);
            BrightCache[src] = src;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Brighten:430", Number2,
                    $"MaterialFixer.Brighten: returns {src} (line 430) - inputs (src={src}, b={b})");
            }

            return src;
        }
        finally
        {
            RenderTexture.active = prev;
            if (rt != null)
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }

    /// For `dtp hosecheck`: true exactly when `m` is one of the see-through copies made here.
    internal static bool IsClearCopy(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MaterialFixer.IsClearCopy(m={m})");
        }

        return m != null && ClearOrigin.ContainsKey(m);
    }

    /// Called from the config events (any thread): every loaded hose is shown again in the next Tick (main thread).
    internal static void RequestWorldRefresh()
    {
        _worldRefreshPending = true;
        ModLog.Verbose($"Hoses: world look refresh queued for the next frame (pending={_worldRefreshPending})");
    }
}
