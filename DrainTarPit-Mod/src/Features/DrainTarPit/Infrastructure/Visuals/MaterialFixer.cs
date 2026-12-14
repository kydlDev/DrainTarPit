// MaterialFixer.cs - Bundle materials were authored for HDRP/Lit (not present in Valheim). At load time ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using DrainTarPit.Building;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrainTarPit.Visuals;

/// <summary>
///     Bundle materials were authored for HDRP/Lit (not present in Valheim). At load time this swaps them to a Valheim
///     shader (default Custom/Piece) and remaps the textures: _BaseColorMap -> _MainTex (sRGB, straight copy)
///     _NormalMap -> _BumpMap (straight copy: the bundle's normal maps are already in Unity's DXT5nm layout, R=1 G=y
///     A=x, which is what Valheim's shaders decode. Do NOT re-swizzle.) _MaskMap -> _MetallicTex (HDRP mask R=metal,
///     A=smoothness; same layout, no repack) _EmissionColor is forced to black (HDRP leaves a white one behind -> white
///     glowing models).
/// </summary>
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
internal static class MaterialFixer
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
        if (!Done.Add(m))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Fix:89", Number2,
                    $"MaterialFixer.Fix: returns (line 240) - inputs (m={m}, shader={shader})");
            }

            return;
        } // shared between prefabs: convert once

        if (m.shader == shader)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Fix:90", Number2,
                    $"MaterialFixer.Fix: returns (line 251) - inputs (m={m}, shader={shader})");
            }

            return;
        }

        // read everything from the HDRP material *before* swapping the shader
        Texture albedo = GetTex(m, "_BaseColorMap") ?? GetTex(m, "_MainTex");
        Texture normal = GetTex(m, "_NormalMap");
        Texture mask = GetTex(m, "_MaskMap");
        Color tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
        float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.3f;
        float normalScale = m.HasProperty("_NormalScale") ? m.GetFloat("_NormalScale") : 1f;

        m.shader = shader;
        m.shaderKeywords = new string[0]; // drop HDRP keywords (_MASKMAP, _NORMALMAP_TANGENT_SPACE, ...)

        Set(m, "_MainTex", Brighten(albedo, ModSettings.AlbedoBrightness.Value));
        if (m.HasProperty("_Color"))
        {
            m.SetColor("_Color", tint);
        }

        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normal); // already DXT5nm-swizzled by Unity's Normal-map import (R=1,G=y,A=x)
            if (m.HasProperty("_BumpScale"))
            {
                m.SetFloat("_BumpScale", normalScale);
            }

            m.EnableKeyword("_NORMALMAP");
        }

        // HDRP materials carry a legacy white _EmissionColor; Custom/Piece reads it -> everything glows white.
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

        bool useMask = mask != null && ModSettings.UseMaskMap.Value;
        if (useMask && m.HasProperty("_MetallicTex"))
        {
            // Valheim Custom/Piece: _MetallicTex (R metal, A smoothness = HDRP mask layout)
            m.SetTexture("_MetallicTex", mask);
            if (m.HasProperty("_Metallic"))
            {
                m.SetFloat("_Metallic", 1f);
            }

            if (m.HasProperty("_MetallicAlphaGloss"))
            {
                m.SetFloat("_MetallicAlphaGloss", 1f);
            }

            if (m.HasProperty("_Glossiness"))
            {
                m.SetFloat("_Glossiness", 1f);
            }
        }
        else if (useMask && m.HasProperty("_MetallicGlossMap"))
        {
            // Standard fallback
            m.SetTexture("_MetallicGlossMap", mask);
            m.EnableKeyword("_METALLICGLOSSMAP");
            if (m.HasProperty("_GlossMapScale"))
            {
                m.SetFloat("_GlossMapScale", 1f);
            }

            if (m.HasProperty("_OcclusionMap"))
            {
                m.SetTexture("_OcclusionMap", mask);
            }
        }
        else
        {
            if (m.HasProperty("_Metallic"))
            {
                m.SetFloat("_Metallic", metallic);
            }

            if (m.HasProperty("_Glossiness"))
            {
                m.SetFloat("_Glossiness", smooth);
            }
        }

        if (ModSettings.DebugLog.Value)
        {
            ModLog.Info("Fixed material " + m.name + " (albedo=" + Name(albedo) + ", normal=" + Name(normal) +
                        ", mask=" + Name(mask) + ")");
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
            byte[] lut = new byte[256];
            for (int i = 0; i < Number256; i++)
            {
                lut[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(i / Number255, 1f / b) * Number2552), 0,
                    Number2553);
            }

            Color32[] px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                px[i].r = lut[px[i].r];
                px[i].g = lut[px[i].g];
                px[i].b = lut[px[i].b];
            }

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

    private static bool IsHose(string n)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"MaterialFixer.IsHose(n={n})");
        }

        return n.Contains("Hose_Straight") || n.Contains("Elbow");
    }

    /// Registers a straight hose / elbow prefab and gives it the current look. Call after Apply.
    internal static void MakeHosesClear(GameObject prefab)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !IsHose(prefab.name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"MaterialFixer.MakeHosesClear: returns (line 469) - inputs (prefab={prefab})");
            }

            return;
        }

        if (!HosePrefabs.Contains(prefab))
        {
            HosePrefabs.Add(prefab);
        }

        foreach (Renderer r in
                 prefab.GetComponentsInChildren<Renderer>(
                     true)) // remember the SOLID wall material before any look is applied
        {
            Material[] mats = r.sharedMaterials;
            int slot = WallSlot(mats);
            if (slot >= 0 && !LooksClear(mats[slot]))
            {
                SolidByName[BaseName(mats[slot])] = mats[slot];
                ModLog.Verbose("Hoses: solid wall material of " + prefab.name + " = " + mats[slot].name);
            }
        }

        ApplyHoseStyle(prefab);
    }

    /// "DTP_LeatherTarred_clear (Instance)" -> "DTP_LeatherTarred".
    private static string BaseName(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.BaseName", Number2, $"MaterialFixer.BaseName(m={m})");
        }

        string n = m != null ? m.name : "";
        for (bool again = true; again;)
        {
            again = false;
            if (n.EndsWith(" (Instance)"))
            {
                n = n.Substring(0, n.Length - " (Instance)".Length);
                again = true;
            }

            if (n.EndsWith("_clear"))
            {
                n = n.Substring(0, n.Length - "_clear".Length);
                again = true;
            }
        }

        {
            string baseName = n;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.BaseName:233", Number2,
                    $"MaterialFixer.BaseName: returns {baseName} (line 526)");
            }

            return baseName;
        }
    }

    private static bool LooksClear(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.LooksClear", Number2, $"MaterialFixer.LooksClear(m={m})");
        }

        return m != null && (ClearOrigin.ContainsKey(m) || m.name.Contains("_clear") || m.renderQueue >= Number3000);
    }

    /// The solid wall material behind `current` (our copy -> its origin; a game-made copy of a see-through material ->
    /// the remembered solid one by name).
    private static Material SolidOf(Material current, string who)
    {
        Material o;
        if (current == null)
        {
            Material solidOf = current;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.SolidOf:549", Number2,
                    $"MaterialFixer.SolidOf: returns {solidOf} (line 549)");
            }

            return solidOf;
        }

        if (ClearOrigin.TryGetValue(current, out o) && !LooksClear(o))
        {
            Material solidOfResult = o;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.SolidOf:243", Number2,
                    $"MaterialFixer.SolidOf: returns {solidOfResult} (line 561)");
            }

            return solidOfResult;
        }

        if (!LooksClear(current))
        {
            SolidByName[BaseName(current)] = current;
            {
                Material solidOfValue = current;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("MaterialFixer.SolidOf:244", Number2,
                        $"MaterialFixer.SolidOf: returns {solidOfValue} (line 575)");
                }

                return solidOfValue;
            }
        }

        if (SolidByName.TryGetValue(BaseName(current), out o) && o != null)
        {
            ModLog.Verbose("Hoses: " + who + " had a see-through wall material that was not ours (" + current.name +
                           "): its solid one is " + o.name);
            return o;
        }

        ModLog.Warn(
            "Hoses: no solid wall material known for " + current.name + " on " + who + " - it stays see-through");
        return current;
    }

    /// Called from the config events (any thread): the refresh itself runs in Tick, on the main thread.
    internal static void RequestRefresh()
    {
        _refreshPending = true;
        ModLog.Verbose(
            $"Hoses: build look refresh of the hose prefabs queued for the next frame (pending={_refreshPending})");
    }

    /// Called every frame from Plugin.Update (one bool check).
    internal static void Tick()
    {
        if (_worldRefreshPending)
        {
            _worldRefreshPending = false;
            int shown = DtpPiece.ShowAllHoseLooks();
            ModLog.Info("World Hose Style " + ModSettings.EffWorldStyle +
                        (ModSettings.EffWorldStyle == WorldHoseStyleOption.Transparent
                            ? " (opacity " +
                              ModSettings.WorldHoseOpacity.Value.ToString("0.00") + ")"
                            : "") + ": " + shown + " loaded hose(s) shown again");
        }

        if (!_refreshPending)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Tick:267", Number2,
                    $"MaterialFixer.Tick: returns (line 621) - when !_refreshPending: " +
                    $"_refreshPending={_refreshPending}");
            }

            return;
        }

        _refreshPending = false;
        RefreshHoses();
    }

    private static void RefreshHoses()
    {
        try
        {
            if (HosePrefabs.Count == 0)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("MaterialFixer.RefreshHoses:276", Number2,
                        $"MaterialFixer.RefreshHoses: returns (line 641) - when HosePrefabs.Count == 0: " +
                        $"HosePrefabs.Count={HosePrefabs.Count}");
                }

                return;
            } // nothing registered yet (dedicated server, or before the pieces exist)

            int changed = 0;
            foreach (GameObject prefab in HosePrefabs)
            {
                if (prefab != null)
                {
                    changed += ApplyHoseStyle(prefab);
                }
            }

            ModLog.Info("Build Hose Style " + ModSettings.EffBuildStyle +
                        (WantsClear ? " (opacity " + ModSettings.EffBuildOpacity.ToString("0.00") + ")" : "") +
                        " will be used for hoses built from now on (" + changed +
                        " prefab renderer(s) changed); hoses already built keep the look they were built with.");
        }
        catch (Exception e)
        {
            ModLog.Warn("Could not refresh the hose look: " + e.Message);
        }
    }

    // The wall is the first material called '...leather...', else the first material of the model.
    private static int WallSlot(Material[] mats)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.WallSlot", Number2, $"MaterialFixer.WallSlot(mats={mats})");
        }

        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].name.ToLowerInvariant().Contains("leather"))
            {
                int wallSlot = i;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("MaterialFixer.WallSlot:289", Number2,
                        $"MaterialFixer.WallSlot: returns {wallSlot} (line 684)");
                }

                return wallSlot;
            }
        }

        {
            int wallSlotResult = mats.Length > 0 && mats[0] != null ? 0 : -1;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.WallSlot:290", Number2,
                    $"MaterialFixer.WallSlot: returns {wallSlotResult} (line 696)");
            }

            return wallSlotResult;
        }
    }

    /// Puts the wall material of every renderer under `root` (a hose PREFAB) in line with [Build Time Hose Visuals]:
    /// the see-through copy for Transparent, the original for Solid. Returns how many renderers changed.
    private static int ApplyHoseStyle(GameObject root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyHoseStyle", Number2, $"MaterialFixer.ApplyHoseStyle(root={root})");
        }

        return ApplyLook(root, ModSettings.EffBuildStyle, ModSettings.EffBuildOpacity);
    }

    /// Same, for an explicit style / opacity (a placed hose re-applies the look it was built with).
    internal static int ApplyLook(GameObject root, HoseStyleOption style, float opacity)
    {
        bool clear = style == HoseStyleOption.Transparent && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        Shader std = clear ? ResolveClearShader() : null;
        if (clear && std == null)
        {
            if (!_noStandardLogged)
            {
                _noStandardLogged = true;
                ModLog.Warn(
                    $"ClearHoses: no transparent-capable shader found (tried Standard, Sprites/Default, " +
                    $"Hidden/Internal-Colored) - hoses stay solid (shader={std != null}).");
            }

            clear = false;
        }

        int changed = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            int slot = WallSlot(mats);
            if (slot < 0)
            {
                continue;
            }

            Material current = mats[slot];
            Material original = SolidOf(current, root.name);
            Material wanted = clear ? Clear(original, std, opacity) : original;
            if (wanted == current)
            {
                continue;
            }

            mats[slot] = wanted;
            r.sharedMaterials = mats;
            changed++;
        }

        {
            int applyLook = changed;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ApplyLook:321", Number2,
                    $"MaterialFixer.ApplyLook: returns {applyLook} (line 757)");
            }

            return applyLook;
        }
    }

    private static Shader ResolveClearShader()
    {
        if (_clearResolved)
        {
            Shader resolveClearShader = _clearShader;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ResolveClearShader:329", Number2,
                    $"MaterialFixer.ResolveClearShader: returns {resolveClearShader} (line 772)");
            }

            return resolveClearShader;
        }

        _clearResolved = true;
        foreach (string n in new[] { "Standard", "Sprites/Default", "Hidden/Internal-Colored" })
        {
            Shader s = FindShader(n);
            if (s != null)
            {
                _clearShader = s;
                ModLog.Info("ClearHoses shader: " + s.name);
                break;
            }
        }

        {
            Shader resolveClearShaderResult = _clearShader;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ResolveClearShader:336", Number2,
                    $"MaterialFixer.ResolveClearShader: returns {resolveClearShaderResult} (line 795)");
            }

            return resolveClearShaderResult;
        }
    }

    // opacity of a translucent material (the colour is shaped by the shader that was picked for it)
    private static void SetOpacity(Material c, float a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.SetOpacity", Number2, $"MaterialFixer.SetOpacity(c={c}, a={a})");
        }

        string sn = c.shader != null ? c.shader.name : "";
        if (sn == "Standard")
        {
            c.color = new Color(1f, 1f, 1f, a);
        }
        else if (c.HasProperty("_Color"))
        {
            c.SetColor("_Color", sn == "Sprites/Default" ? new Color(1f, 1f, 1f, a) : new Color(0.55f, 0.5f, 0.4f, a));
        }
        else
        {
            // nothing else to do for this case
        }
    }

    private static Material Clear(Material src, Shader std, float opacity)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Clear", Number2,
                $"MaterialFixer.Clear(src={src}, std={std}, opacity={opacity})");
        }

        Material c;
        opacity = Mathf.Clamp(Mathf.Round(opacity * Number100) / Number1002, Number0p01,
            1f); // one material per whole percent
        string key = src.GetInstanceID() + "|" + Mathf.RoundToInt(opacity * 100f);
        if (ClearCache.TryGetValue(key, out c) && c != null)
        {
            Material clearResult = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Clear:836", Number2,
                    $"MaterialFixer.Clear: returns {clearResult} (line 836)");
            }

            return clearResult;
        }

        c = new Material(std) { name = src.name + "_clear" };
        Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
        if (tex != null && c.HasProperty("_MainTex"))
        {
            c.mainTexture = tex;
        }

        if (std.name != "Standard")
        {
            // Sprites/Default blends premultiplied (it multiplies rgb by alpha itself); Internal-Colored needs its
            // blend set by hand
            if (c.HasProperty("_SrcBlend"))
            {
                c.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            }

            if (c.HasProperty("_DstBlend"))
            {
                c.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            }

            if (c.HasProperty("_ZWrite"))
            {
                c.SetInt("_ZWrite", 0);
            }

            if (c.HasProperty("_Cull"))
            {
                c.SetInt("_Cull", 0);
            }

            c.renderQueue = Number3000;
        }
        else
        {
            if (c.HasProperty("_Metallic"))
            {
                c.SetFloat("_Metallic", 0f);
            }

            if (c.HasProperty("_Glossiness"))
            {
                c.SetFloat("_Glossiness", Number0p4);
            }

            c.SetFloat("_Mode", Number22); // Fade
            c.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            c.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            c.SetInt("_ZWrite", 0);
            c.DisableKeyword("_ALPHATEST_ON");
            c.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            c.EnableKeyword("_ALPHABLEND_ON");
            c.renderQueue = Number3000;
        }

        SetOpacity(c, opacity);
        ClearCache[key] = c;
        ClearOrigin[c] = src;
        {
            Material clearValue = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Clear:904", Number2,
                    $"MaterialFixer.Clear: returns {clearValue} (line 904)");
            }

            return clearValue;
        }
    }

    private static Texture GetTex(Material m, string prop)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.GetTex", Number2, $"MaterialFixer.GetTex(m={m}, prop={prop})");
        }

        return m.HasProperty(prop) ? m.GetTexture(prop) : null;
    }

    private static string Name(Object o)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Name", Number2, $"MaterialFixer.Name(o={o})");
        }

        return o == null ? "none" : o.name;
    }

    private static void Set(Material m, string prop, Texture t)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Set", Number2, $"MaterialFixer.Set(m={m}, prop={prop}, t={t})");
        }

        if (t != null && m.HasProperty(prop))
        {
            m.SetTexture(prop, t);
        }
    }
}
