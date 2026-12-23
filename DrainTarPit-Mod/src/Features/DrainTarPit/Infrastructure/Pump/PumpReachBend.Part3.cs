// PumpReachBend.Part3.cs - more members of PumpReachBend (class split: no class over 500 lines)

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

internal static partial class PumpReachBend
{
    internal static void Apply(Player p, Animator a, Vector3 rightGrip, Vector3 leftGrip, float w)
    {
        Rig r = ReadRig(a, rightGrip, leftGrip);
        if (!ArmsAndSpineFound(r))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Apply:51", LogSeconds,
                    $"HipRefState.Apply: returns (line 51) - inputs (p={p}, a={a}, rightGrip={rightGrip}, " +
                    $"leftGrip={leftGrip}, w={w})");
            }

            return;
        }

        float maxDeg = ModSettings.MaxBackBend.Value,
            maxDrop = ModSettings.MaxKneeBend.Value,
            hipLock = Mathf.Clamp01(ModSettings.HipLock.Value);
        if (BendIsOff(maxDeg, maxDrop, hipLock))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Apply:53", LogSeconds,
                    $"HipRefState.Apply: returns (line 53) - inputs (p={p}, a={a}, rightGrip={rightGrip}, " +
                    $"leftGrip={leftGrip}, w={w})");
            }

            return;
        }

        CaptureFeet(r); // legs: remember where the feet are before anything moves
        Vector3[] hp = RestoreHips(r.Hips);
        BeginBones(r);
        Transform hips = r.Hips;
        Vector3 hipsPos0 = hips.position;
        Quaternion hipsRot0 = hips.rotation; // the animator's hips (world), to see later whether the legs need IK
        Vector3 hipsLocal = hips.localPosition;
        _hipsRot = hips.localRotation;
        if (hipLock > Epsilon0p001)
        {
            hipsLocal = LockHips(a, hipsLocal, hipLock, w);
        }

        SnapBackBones();

        // forward bend = positive rotation about the player's right axis (Unity: AngleAxis(+, right) tips "up" towards
        // "forward"). Fixed on purpose: the old "try both directions, keep the closer one" decision flipped from frame
        // to frame when the camera twisted the torso, and the whole back snapped between leaning forwards and backwards
        // (the flicker).
        Vector3 axis = p.transform.right;
        float[] st = SmoothBend(a, SolveBend(r, hipsLocal, axis, maxDeg, maxDrop));
        float drop = st[1] * w;
        BendPose(hips, hipsLocal, axis, st[0] * w, drop);
        hp[1] = hips.localPosition;
        EndBackBones(r);
        bool hipsMoved = (hips.position - hipsPos0).sqrMagnitude > 4e-6f ||
                         Quaternion.Angle(hips.rotation, hipsRot0) > 0.2f;
        SwingLegs(p, r, drop, hipsMoved);
        EndLegBones(r);
    }

    /// Two-bone leg IK: the hips have sunk, so thigh and shin swing (knee forward) to keep the foot where it was.
    private static void Leg(Transform U, Transform L, Transform F, Vector3 foot, Quaternion footRot, Vector3 kneeDir)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.Leg", LogSeconds,
                $"HipRefState.Leg(U={U}, L={L}, F={F}, foot={foot}, footRot={footRot}, kneeDir={kneeDir})");
        }

        Vector3 pa = U.position, pb = L.position, pc = F.position;
        float l1 = (pb - pa).magnitude, l2 = (pc - pb).magnitude;
        if (l1 < Smallest || l2 < Smallest)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Leg:170", LogSeconds,
                    $"HipRefState.Leg: returns (line 170) - inputs (U={U}, L={L}, F={F}, foot={foot}, " +
                    $"footRot={footRot}, kneeDir={kneeDir})");
            }

            return;
        }

        Vector3 toT = foot - pa;
        float d = Mathf.Clamp(toT.magnitude, 0.05f, (l1 + l2) * 0.999f);
        Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (pc - pa).normalized;
        var pole = Vector3.ProjectOnPlane(kneeDir, dir);
        if (pole.sqrMagnitude < Epsilon6)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Leg:175", LogSeconds,
                    $"HipRefState.Leg: returns (line 175) - inputs (U={U}, L={L}, F={F}, foot={foot}, " +
                    $"footRot={footRot}, kneeDir={kneeDir})");
            }

            return;
        }

        pole.Normalize();
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        float sinA = Mathf.Sqrt(1f - cosA * cosA);
        Vector3 knee = pa + (dir * cosA + pole * sinA) * l1;
        Vector3 ankle = pa + dir * d;
        U.rotation = Quaternion.FromToRotation(pb - pa, knee - pa) * U.rotation;
        Vector3 b2 = L.position;
        L.rotation = Quaternion.FromToRotation(F.position - b2, ankle - b2) * L.rotation;
        F.rotation = footRot;
    }

    /// Forgets the bend state of player p (or all of it when p is null) and puts the hips back where the animator had
    /// them.
    internal static void Release(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.Release", LogSeconds, $"HipRefState.Release(p={p})");
        }

        Prune(BendState, p);
        Prune(HipRef, p);
        if (HipPos.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Release:193", LogSeconds,
                    $"HipRefState.Release: returns (line 193) - inputs (p={p})");
            }

            return;
        }

        var dead = new List<Transform>();
        foreach (KeyValuePair<Transform, Vector3[]> kv in HipPos)
        {
            Transform t = kv.Key;
            if (t == null)
            {
                dead.Add(t);
                continue;
            }

            if (p != null && !t.IsChildOf(p.transform))
            {
                continue;
            }

            if ((t.localPosition - kv.Value[1]).sqrMagnitude < Epsilon8)
            {
                t.localPosition = kv.Value[0];
            }

            dead.Add(t);
        }

        foreach (Transform t in dead)
        {
            HipPos.Remove(t);
        }
    }

    private sealed class HipRefState
    {
        internal Vector3 Pos;
        internal Quaternion Rot;
    }
}
