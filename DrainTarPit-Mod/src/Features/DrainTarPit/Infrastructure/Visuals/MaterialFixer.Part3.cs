// MaterialFixer.Part3.cs - more members of MaterialFixer (class split: no class over 500 lines)

using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrainTarPit.Visuals;

internal static partial class MaterialFixer
{
    private static Material Clear(Material src, Shader std, float opacity)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Clear", LogSeconds,
                $"MaterialFixer.Clear(src={src}, std={std}, opacity={opacity})");
        }

        Material c;
        opacity = Mathf.Clamp(Mathf.Round(opacity * Percent) / Percent, MinOpacity,
            1f); // one material per whole percent
        string key = src.GetInstanceID() + "|" + Mathf.RoundToInt(opacity * 100f);
        if (ClearCache.TryGetValue(key, out c) && c != null)
        {
            Material clearResult = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Clear:836", LogSeconds,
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
            ConfigureBlended(c);
        }
        else
        {
            ConfigureStandardFade(c);
        }

        SetOpacity(c, opacity);
        ClearCache[key] = c;
        ClearOrigin[c] = src;
        {
            Material clearValue = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("MaterialFixer.Clear:904", LogSeconds,
                    $"MaterialFixer.Clear: returns {clearValue} (line 904)");
            }

            return clearValue;
        }
    }

    /// Sprites/Default blends premultiplied (it multiplies rgb by alpha itself); Internal-Colored needs its blend set
    /// by hand.
    private static void ConfigureBlended(Material c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ConfigureBlended", LogSeconds, $"MaterialFixer.ConfigureBlended(c={c})");
        }

        SetIntIfPresent(c, "_SrcBlend", (int)BlendMode.SrcAlpha);
        SetIntIfPresent(c, "_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        SetIntIfPresent(c, "_ZWrite", 0);
        SetIntIfPresent(c, "_Cull", 0);
        c.renderQueue = TransparentQueue;
    }

    private static void ConfigureStandardFade(Material c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.ConfigureStandardFade", LogSeconds,
                $"MaterialFixer.ConfigureStandardFade(c={c})");
        }

        SetFloatIfPresent(c, "_Metallic", 0f);
        SetFloatIfPresent(c, "_Glossiness", HoseGloss);
        c.SetFloat("_Mode", FadeMode); // Fade
        c.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        c.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        c.SetInt("_ZWrite", 0);
        c.DisableKeyword("_ALPHATEST_ON");
        c.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        c.EnableKeyword("_ALPHABLEND_ON");
        c.renderQueue = TransparentQueue;
    }

    private static void SetIntIfPresent(Material c, string prop, int value)
    {
        bool present = c.HasProperty(prop);
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.SetIntIfPresent", LogSeconds,
                $"MaterialFixer.SetIntIfPresent(prop={prop}, value={value}, present={present})");
        }

        if (present)
        {
            c.SetInt(prop, value);
        }
    }

    private static Texture GetTex(Material m, string prop)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.GetTex", LogSeconds, $"MaterialFixer.GetTex(m={m}, prop={prop})");
        }

        return m.HasProperty(prop) ? m.GetTexture(prop) : null;
    }

    private static string Name(Object o)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Name", LogSeconds, $"MaterialFixer.Name(o={o})");
        }

        return o == null ? "none" : o.name;
    }

    private static void Set(Material m, string prop, Texture t)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("MaterialFixer.Set", LogSeconds, $"MaterialFixer.Set(m={m}, prop={prop}, t={t})");
        }

        if (t != null && m.HasProperty(prop))
        {
            m.SetTexture(prop, t);
        }
    }
}
