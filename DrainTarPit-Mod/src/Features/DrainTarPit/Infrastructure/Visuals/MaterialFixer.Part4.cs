// MaterialFixer.Part4.cs - more members of MaterialFixer (class split: no class over 500 lines)

using System;
using System.Collections.Generic;
using System.Text;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrainTarPit.Visuals;

internal static partial class MaterialFixer
{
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
