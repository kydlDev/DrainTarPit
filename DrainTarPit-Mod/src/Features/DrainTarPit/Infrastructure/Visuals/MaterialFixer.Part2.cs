// MaterialFixer.Part2.cs - more members of MaterialFixer (class split: no class over 500 lines)

using System;
using DrainTarPit.Building;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrainTarPit.Visuals;

internal static partial class MaterialFixer
{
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
            ModLog.Every("MaterialFixer.BaseName", LogSeconds, $"MaterialFixer.BaseName(m={m})");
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
                ModLog.Every("MaterialFixer.BaseName:233", LogSeconds,
                    $"MaterialFixer.BaseName: returns {baseName} (line 526)");
            }

            return baseName;
        }
    }

    private static bool LooksClear(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.LooksClear", LogSeconds, $"MaterialFixer.LooksClear(m={m})");
        }

        return m != null && (ClearOrigin.ContainsKey(m) || m.name.Contains("_clea" +
                                                                           "r") || m.renderQueue >= TransparentQueue);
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
                ModLog.Every("MaterialFixer.SolidOf:549", LogSeconds,
                    $"MaterialFixer.SolidOf: returns {solidOf} (line 549)");
            }

            return solidOf;
        }

        if (ClearOrigin.TryGetValue(current, out o) && !LooksClear(o))
        {
            Material solidOfResult = o;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.SolidOf:243", LogSeconds,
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
                    ModLog.Every("MaterialFixer.SolidOf:244", LogSeconds,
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
                ModLog.Every("MaterialFixer.Tick:267", LogSeconds,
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
                    ModLog.Every("MaterialFixer.RefreshHoses:276", LogSeconds,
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
            ModLog.Every("MaterialFixer.WallSlot", LogSeconds, $"MaterialFixer.WallSlot(mats={mats})");
        }

        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].name.ToLowerInvariant().Contains("leather"))
            {
                int wallSlot = i;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("MaterialFixer.WallSlot:289", LogSeconds,
                        $"MaterialFixer.WallSlot: returns {wallSlot} (line 684)");
                }

                return wallSlot;
            }
        }

        {
            int wallSlotResult = mats.Length > 0 && mats[0] != null ? 0 : -1;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.WallSlot:290", LogSeconds,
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
            ModLog.Every("MaterialFixer.ApplyHoseStyle", LogSeconds, $"MaterialFixer.ApplyHoseStyle(root={root})");
        }

        return ApplyLook(root, ModSettings.EffBuildStyle, ModSettings.EffBuildOpacity);
    }

    /// Same, for an explicit style / opacity (a placed hose re-applies the look it was built with).
    internal static int ApplyLook(GameObject root, HoseStyleOption style, float opacity)
    {
        Shader std = ClearShaderFor(style);
        bool clear = std != null;

        int changed = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (ApplyToRenderer(r, root.name, clear, std, opacity))
            {
                changed++;
            }
        }

        {
            int applyLook = changed;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ApplyLook:321", LogSeconds,
                    $"MaterialFixer.ApplyLook: returns {applyLook} (line 757)");
            }

            return applyLook;
        }
    }

    /// Expected outcome: the shader that makes a Transparent hose see-through, or null when the style is not
    /// Transparent, there is no graphics device, or no transparent-capable shader exists (then the hoses stay solid;
    /// logged once).
    private static Shader ClearShaderFor(HoseStyleOption style)
    {
        bool wantsClear = style == HoseStyleOption.Transparent &&
                          SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        Shader std = wantsClear ? ResolveClearShader() : null;
        if (wantsClear && std == null && !_noStandardLogged)
        {
            _noStandardLogged = true;
            ModLog.Warn(
                $"ClearHoses: no transparent-capable shader found (tried Standard, Sprites/Default, " +
                $"Hidden/Internal-Colored) - hoses stay solid (shader={std != null}).");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ClearShaderFor", LogSeconds,
                $"MaterialFixer.ClearShaderFor: returns {std} (style={style})");
        }

        return std;
    }

    /// Expected outcome: true when this renderer's wall material was swapped for the wanted look (see-through copy when
    /// `clear`, the solid original otherwise); false when it has no wall slot or already shows it.
    private static bool ApplyToRenderer(Renderer r, string rootName, bool clear, Shader std, float opacity)
    {
        Material[] mats = r.sharedMaterials;
        int slot = WallSlot(mats);
        bool swapped = false;
        if (slot >= 0)
        {
            Material current = mats[slot];
            Material original = SolidOf(current, rootName);
            Material wanted = clear ? Clear(original, std, opacity) : original;
            if (wanted != current)
            {
                mats[slot] = wanted;
                r.sharedMaterials = mats;
                swapped = true;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ApplyToRenderer", LogSeconds,
                $"MaterialFixer.ApplyToRenderer: returns {swapped} (renderer={r}, clear={clear})");
        }

        return swapped;
    }

    private static Shader ResolveClearShader()
    {
        if (_clearResolved)
        {
            Shader resolveClearShader = _clearShader;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.ResolveClearShader:329", LogSeconds,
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
                ModLog.Every("MaterialFixer.ResolveClearShader:336", LogSeconds,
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
            ModLog.Every("MaterialFixer.SetOpacity", LogSeconds, $"MaterialFixer.SetOpacity(c={c}, a={a})");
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
}
