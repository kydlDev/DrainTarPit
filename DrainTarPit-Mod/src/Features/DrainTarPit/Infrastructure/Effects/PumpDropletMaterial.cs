// PumpDropletMaterial.cs - the shared droplet material of the pump effects (split out of PumpFxStream, Sonar S1200)

using System;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

/// The soft round particle material of the pump droplets, built once.
internal static class PumpDropletMaterial
{
    private const int Number16 = 16;
    private const double Number2 = 2d;
    private const float Number3 = 3f;

    private static Material _mat;

    internal static Material Get()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpDropletMaterial.Get", Number2, $"PumpDropletMaterial.Get: cached material={_mat != null}");
        }

        if (_mat != null)
        {
            Material matResult = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpDropletMaterial.Get:202", Number2, $"PumpDropletMaterial.Get: returns {matResult} (line 202)");
            }

            return matResult;
        }

        Shader sh = null;
        foreach (string n in new[]
                 {
                     "Sprites/Default", "UI/Default", "Legacy Shaders/Particles/Alpha Blended",
                     "Particles/Standard Unlit"
                 })
        {
            sh = Shader.Find(n);
            if (sh != null)
            {
                break;
            }
        }

        if (sh == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpDropletMaterial.Get:206", Number2,
                    $"PumpDropletMaterial.Get: returns null (line 206) - when sh == null: sh={sh}");
            }

            return null;
        }

        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < Number16; y++)
        {
            for (int x = 0; x < Number16; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f)) / 8f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * Number3)));
            }
        }

        tex.Apply();
        _mat = new Material(sh) { name = "DTP_Droplet", mainTexture = tex };
        {
            Material matValue = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpDropletMaterial.Get:216", Number2, $"PumpDropletMaterial.Get: returns {matValue} (line 216)");
            }

            return matValue;
        }
    }
}
