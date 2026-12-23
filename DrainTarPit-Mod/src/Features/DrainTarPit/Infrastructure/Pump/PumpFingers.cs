// PumpFingers.cs - / Fingers and thumb of a hand pinned to the lever: the four fingers curl around the ...

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Fingers and thumb of a hand pinned to the lever: the four fingers curl around the bar, the thumb swings away from
/// the fist and curls under it.
internal static class PumpFingers
{
    private const double LogSeconds = 2d;
    private const float ProbeAngle = 10f;
    private const float Epsilon0p001 = 0.001f;

    // finger bone chains that curl (index .. little); the thumb keeps its animation pose
    private static readonly HumanBodyBones[][] RightFingers =
    {
        new[]
        {
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal
        },
        new[]
        {
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal
        },
        new[]
        {
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal
        },
        new[]
        {
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
        }
    };

    private static readonly HumanBodyBones[][] LeftFingers =
    {
        new[]
        {
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal
        },
        new[]
        {
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal
        },
        new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
        new[]
        {
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
        }
    };

    private static readonly HumanBodyBones[] RightThumb =
        { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal };

    private static readonly HumanBodyBones[] LeftThumb =
        { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal };

    private static readonly float[] ThumbAngles = { 25f, 35f, 30f }; // degrees per joint at ThumbCurl = 1

    private static readonly Dictionary<Transform, float>
        ThumbSign = new(); // which way is "away from the fist" for a thumb bone (decided once)

    // curl per joint (degrees at FingerCurl = 1): knuckle, middle joint, fingertip joint; the little finger wraps a bit
    // more
    private static readonly float[] CurlAngles = { 70f, 80f, 40f };
    private static readonly float[] FingerScale = { 0.9f, 1f, 1f, 1.1f };

    /// Curls the four fingers about the knuckle axis (finger direction f x palm normal n).
    internal static void Curl(Animator a, bool isRight, Vector3 f, Vector3 n, float curl)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFingers.Curl", LogSeconds,
                $"PumpFingers.Curl(a={a}, isRight={isRight}, f={f}, n={n}, curl={curl})");
        }

        Vector3
            axis = Vector3.Cross(f, n)
                .normalized; // rotating by + about this axis swings the fingertips towards the palm side
        HumanBodyBones[][] chains = isRight ? RightFingers : LeftFingers;
        for (int i = 0; i < chains.Length; i++)
        {
            for (int j = 0; j < chains[i].Length; j++)
            {
                Transform bone = a.GetBoneTransform(chains[i][j]);
                if (bone != null)
                {
                    PumpBones.ApplyDelta(bone, Quaternion.AngleAxis(CurlAngles[j] * FingerScale[i] * curl, axis));
                }
            }
        }
    }

    /// Thumb: the proximal bone is swung `spread` degrees away from the fist about the palm normal, then all three
    /// joints curl about the knuckle axis (same axis as the fingers) so the tip ends up under the bar.
    internal static void Thumb(Animator a, bool isRight, Vector3 f, Vector3 n, float curl, float spread)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFingers.Thumb", LogSeconds,
                $"PumpFingers.Thumb(a={a}, isRight={isRight}, f={f}, n={n}, curl={curl}, spread={spread})");
        }

        HumanBodyBones[] chain = isRight ? RightThumb : LeftThumb;
        Transform b0 = a.GetBoneTransform(chain[0]);
        if (b0 == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFingers.Thumb:54", LogSeconds,
                    $"PumpFingers.Thumb: returns (line 54) - inputs (a={a}, isRight={isRight}, f={f}, n={n}, " +
                    $"curl={curl}, spread={spread})");
            }

            return;
        }

        Transform idx = Proximal(a, isRight, HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal);
        Transform lit = Proximal(a, isRight, HumanBodyBones.RightLittleProximal, HumanBodyBones.LeftLittleProximal);
        bool canSpread = CanSpread(spread, idx, lit);
        Vector3 axis = Vector3.Cross(f, n).normalized;

        for (int j = 0; j < chain.Length; j++)
        {
            Transform bone = a.GetBoneTransform(chain[j]);
            if (bone == null)
            {
                continue;
            }

            var delta = Quaternion.AngleAxis(ThumbAngles[j] * curl, axis);
            if (j == 0 && canSpread)
            {
                float sign = SpreadSign(a, chain, idx, lit, f, n);

                delta = Quaternion.AngleAxis(sign * spread, n) * delta;
            }

            PumpBones.ApplyDelta(bone, delta);
        }
    }

    /// The proximal finger bone of one side (index or little finger), null when the rig has none.
    private static Transform Proximal(Animator a, bool isRight, HumanBodyBones right, HumanBodyBones left)
    {
        Transform bone = a.GetBoneTransform(isRight ? right : left);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFingers.Proximal", LogSeconds,
                $"PumpFingers.Proximal: isRight={isRight}, right={right}, left={left}, bone={bone}");
        }

        return bone;
    }

    /// The thumb is spread only when the spread is above the noise level and both reference fingers exist.
    private static bool CanSpread(float spread, Transform idx, Transform lit)
    {
        bool can = spread > Epsilon0p001 && idx != null && lit != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFingers.CanSpread", LogSeconds,
                $"PumpFingers.CanSpread: spread={spread}, idx={idx}, lit={lit}, returns {can}");
        }

        return can;
    }

    /// Which way the thumb has to turn about the palm normal to move towards the thumb side of the hand: decided once
    /// per thumb (rotate a little, keep the direction that moves it that way).
    private static float SpreadSign(Animator a, HumanBodyBones[] chain, Transform idx, Transform lit, Vector3 f,
        Vector3 n)
    {
        Transform b0 = a.GetBoneTransform(chain[0]);
        float sign;
        if (!ThumbSign.TryGetValue(b0, out sign))
        {
            Transform tip = a.GetBoneTransform(chain[2]) ?? a.GetBoneTransform(chain[1]);
            Vector3 side = (idx.position - lit.position).normalized;
            Vector3 d = (tip != null ? tip.position : b0.position + f * 0.05f) - b0.position;
            sign = Vector3.Dot(Quaternion.AngleAxis(ProbeAngle, n) * d, side) >= Vector3.Dot(d, side) ? 1f : -1f;
            ThumbSign[b0] = sign;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFingers.SpreadSign", LogSeconds, $"PumpFingers.SpreadSign: returns {sign} (thumb={b0})");
        }

        return sign;
    }

    /// Forgets the thumb decisions of player p (or all of them when p is null).
    internal static void Release(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFingers.Release", LogSeconds, $"PumpFingers.Release(p={p})");
        }

        if (ThumbSign.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFingers.Release:85", LogSeconds,
                    $"PumpFingers.Release: returns (line 85) - inputs (p={p})");
            }

            return;
        }

        var dead = new List<Transform>();
        foreach (KeyValuePair<Transform, float> kv in ThumbSign)
        {
            if (kv.Key == null || (p != null && kv.Key.IsChildOf(p.transform)))
            {
                dead.Add(kv.Key);
            }
        }

        foreach (Transform t in dead)
        {
            ThumbSign.Remove(t);
        }
    }
}
