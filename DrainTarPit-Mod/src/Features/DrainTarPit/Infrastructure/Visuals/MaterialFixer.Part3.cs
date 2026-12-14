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
