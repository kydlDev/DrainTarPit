// PumpReachBend.cs - / Reach assist for the hand IK: bend the back, then the knees. The lever handle is out ...

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Reach assist for the hand IK: bend the back, then the knees. The lever handle is out of arm's reach at the bottom of
/// the stroke. Before the arm IK runs, the shoulders are brought to the handle: the spine chain bends forward (up to
/// MaxBackBend degrees, spread over Spine / Chest / UpperChest), and if that is still not enough the hips sink
/// (MaxKneeBend m) with the feet kept on the ground by a two-bone leg IK. The amounts are found per frame (bisection on
/// how far the hands are out of reach) and smoothed, so the player follows the lever.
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
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class PumpReachBend
{
    private const float Number1p5 = 1.5f;
    private const float Epsilon0p0012 = 0.001f;

    private const float Number0p012 = 0.01f;
    private const int Number23 = 2;

    private const double Number2 = 2d;
    private const float Epsilon8 = 1e-8f;
    private const float Epsilon6 = 1e-6f;
    private const float Number0p01 = 0.01f;
    private const float Epsilon0p002 = 0.002f;
    private const int Number3 = 3;
    private const int Number22 = 2;
    private const int Number8 = 8;
    private const float Epsilon0p001 = 0.001f;

    private const float HipRefSeconds = 1.2f; // time constant of that average (longer than a stroke)
    private const float ReachMargin = 0.03f; // keep the arms this far from straight (m)
    private const float PalmBeyondWrist = 0.05f; // the grip point is on the palm, a bit beyond the wrist

    private static readonly Dictionary<Animator, float[]>
        BendState = new(); // smoothed { back degrees, hip drop m, hip relax }

    private static readonly Dictionary<Animator, HipRefState>
        HipRef = new(); // slow average of the animated hips (local), the spot the hips are held at

    private static Quaternion _hipsRot = Quaternion.identity; // hips local rotation BendPose sets (the locked one)
    private static float _nextReachLog;

    private static readonly Dictionary<Transform, Vector3[]>
        HipPos = new(); // hips: { animator's local position, what we set }

    private static readonly Transform[] BB = new Transform[3];
    private static readonly float[] BW = { 0.4f, 0.35f, 0.25f };
    private static readonly Quaternion[] BSnap = new Quaternion[3];

    private static float OutOfReach(Transform A, Transform B, Transform C, Vector3 grip)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.OutOfReach", Number2,
                $"HipRefState.OutOfReach(A={A}, B={B}, C={C}, grip={grip})");
        }

        float l1 = (B.position - A.position).magnitude, l2 = (C.position - B.position).magnitude;
        {
            float outOfReach = (grip - A.position).magnitude - ((l1 + l2) * PumpHandIK.ReachComfort + PalmBeyondWrist);
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.OutOfReach:31", Number2,
                    $"HipRefState.OutOfReach: returns {outOfReach} (line 31)");
            }

            return outOfReach;
        }
    }

    private static void BendPose(Transform hips, Vector3 hipsLocal, Vector3 axis, float degrees, float drop)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.BendPose", Number2,
                $"HipRefState.BendPose(hips={hips}, hipsLocal={hipsLocal}, axis={axis}, degrees={degrees}, " +
                $"drop={drop})");
        }

        hips.localPosition = hipsLocal;
        hips.localRotation = _hipsRot;
        if (drop > 0f)
        {
            hips.position -= Vector3.up * drop;
        }

        for (int i = 0; i < Number3; i++)
        {
            if (BB[i] != null)
            {
                BB[i].localRotation = BSnap[i];
            }
        }

        if (degrees != 0f)
        {
            for (int i = 0; i < Number3; i++)
            {
                if (BB[i] != null)
                {
                    BB[i].rotation = Quaternion.AngleAxis(degrees * BW[i], axis) * BB[i].rotation;
                }
            }
        }
    }

    internal static void Apply(Player p, Animator a, Vector3 rightGrip, Vector3 leftGrip, float w)
    {
        Transform hips = a.GetBoneTransform(HumanBodyBones.Hips);
        BB[0] = a.GetBoneTransform(HumanBodyBones.Spine);
        BB[1] = a.GetBoneTransform(HumanBodyBones.Chest);
        BB[Number22] = a.GetBoneTransform(HumanBodyBones.UpperChest);
        Transform rA = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Transform rB = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
        Transform rC = a.GetBoneTransform(HumanBodyBones.RightHand);
        Transform lA = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform lB = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Transform lC = a.GetBoneTransform(HumanBodyBones.LeftHand);
        bool rightMissing = rA == null || rB == null || rC == null;
        bool leftMissing = lA == null || lB == null || lC == null;
        if (hips == null || BB[0] == null || rightMissing || leftMissing)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Apply:51", Number2,
                    $"HipRefState.Apply: returns (line 51) - inputs (p={p}, a={a}, rightGrip={rightGrip}, " +
                    $"leftGrip={leftGrip}, w={w})");
            }

            return;
        }

        float maxDeg = ModSettings.MaxBackBend.Value,
            maxDrop = ModSettings.MaxKneeBend.Value,
            hipLock = Mathf.Clamp01(ModSettings.HipLock.Value);
        if (maxDeg <= Number0p012 && maxDrop <= Epsilon0p001 && hipLock <= Epsilon0p0012)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Apply:53", Number2,
                    $"HipRefState.Apply: returns (line 53) - inputs (p={p}, a={a}, rightGrip={rightGrip}, " +
                    $"leftGrip={leftGrip}, w={w})");
            }

            return;
        }

        // legs: remember where the feet are before anything moves
        Transform uL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Transform kL = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform fL = a.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform uR = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Transform kR = a.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Transform fR = a.GetBoneTransform(HumanBodyBones.RightFoot);
        bool leftLeg = uL != null && kL != null && fL != null;
        bool rightLeg = uR != null && kR != null && fR != null;
        bool legs = leftLeg && rightLeg;

        // the animator's pose (undo what we added last frame if the animator did not rewrite the bones)
        Vector3[] hp;
        if (HipPos.TryGetValue(hips, out hp))
        {
            if ((hips.localPosition - hp[1]).sqrMagnitude < Epsilon8)
            {
                hips.localPosition = hp[0];
            }
            else
            {
                hp[0] = hips.localPosition;
            }
        }
        else
        {
            HipPos[hips] = hp = new[] { hips.localPosition, hips.localPosition };
        }

        PumpBones.Begin(hips);
        for (int i = 0; i < Number3; i++)
        {
            if (BB[i] != null)
            {
                PumpBones.Begin(BB[i]);
            }
        }

        if (legs)
        {
            PumpBones.Begin(uL);
            PumpBones.Begin(kL);
            PumpBones.Begin(fL);
            PumpBones.Begin(uR);
            PumpBones.Begin(kR);
            PumpBones.Begin(fR);
        }

        Vector3 fLp = legs ? fL.position : Vector3.zero, fRp = legs ? fR.position : Vector3.zero;
        Quaternion fLr = legs ? fL.rotation : Quaternion.identity, fRr = legs ? fR.rotation : Quaternion.identity;

        Vector3 hipsPos0 = hips.position;
        Quaternion hipsRot0 = hips.rotation; // the animator's hips (world), to see later whether the legs need IK
        Vector3 hipsLocal = hips.localPosition;
        _hipsRot = hips.localRotation;
        if (hipLock > Epsilon0p001)
        {
            // Hip lock: the clips swing the hips with every stroke. A slow average of the animated hips is the calm
            // spot; the hips are held there (HipLock = how much) so the stroke comes from the upper body (spine bend +
            // arms), and the leg IK below keeps the feet planted.
            HipRefState hr;
            if (!HipRef.TryGetValue(a, out hr))
            {
                HipRef[a] = hr = new HipRefState { Pos = hipsLocal, Rot = _hipsRot };
            }

            float kr = 1f - Mathf.Exp(-Mathf.Max(Time.deltaTime, 0.001f) / HipRefSeconds);
            hr.Pos = Vector3.Lerp(hr.Pos, hipsLocal, kr);
            hr.Rot = Quaternion.Slerp(hr.Rot, _hipsRot, kr);
            float relax = 0f;
            float[] rs;
            if (BendState.TryGetValue(a, out rs) && rs.Length > 2)
            {
                relax = rs[Number22];
            }

            float lw = hipLock * w * (1f - relax);
            hipsLocal = Vector3.Lerp(hipsLocal, hr.Pos, lw);
            _hipsRot = Quaternion.Slerp(_hipsRot, hr.Rot, lw);
        }

        for (int i = 0; i < Number3; i++)
        {
            BSnap[i] = BB[i] != null ? BB[i].localRotation : Quaternion.identity;
        }

        Vector3 right = p.transform.right;

        // forward bend = positive rotation about the player's right axis (Unity: AngleAxis(+, right) tips "up" towards
        // "forward"). Fixed on purpose: the old "try both directions, keep the closer one" decision flipped from frame
        // to frame when the camera twisted the torso, and the whole back snapped between leaning forwards and backwards
        // (the flicker).
        Vector3 axis = right;

        float
            wantDeg = 0f,
            wantDrop = 0f,
            resid = 0f; // resid: how far the hands are still out of reach with every limit used
        BendPose(hips, hipsLocal, axis, 0f, 0f);
        float S0 = Mathf.Max(OutOfReach(rA, rB, rC, rightGrip), OutOfReach(lA, lB, lC, leftGrip));
        if (S0 > -ReachMargin)
        {
            BendPose(hips, hipsLocal, axis, maxDeg, 0f);
            float S1 = Mathf.Max(OutOfReach(rA, rB, rC, rightGrip), OutOfReach(lA, lB, lC, leftGrip));
            if (S1 <= -ReachMargin)
            {
                float lo = 0f, hi = maxDeg;
                for (int it = 0; it < Number8; it++)
                {
                    float mid = 0.5f * (lo + hi);
                    BendPose(hips, hipsLocal, axis, mid, 0f);
                    float s = Mathf.Max(OutOfReach(rA, rB, rC, rightGrip), OutOfReach(lA, lB, lC, leftGrip));
                    if (s > -ReachMargin)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                wantDeg = hi;
            }
            else
            {
                wantDeg = maxDeg;
                resid = S1 + ReachMargin;
                if (maxDrop > Epsilon0p001 && legs)
                {
                    BendPose(hips, hipsLocal, axis, maxDeg, maxDrop);
                    resid = 0f;
                    float S2 = Mathf.Max(OutOfReach(rA, rB, rC, rightGrip), OutOfReach(lA, lB, lC, leftGrip));
                    if (S2 > -ReachMargin)
                    {
                        wantDrop = maxDrop;
                        resid = S2 + ReachMargin;
                    }
                    else
                    {
                        float lo = 0f, hi = maxDrop;
                        for (int it = 0; it < Number8; it++)
                        {
                            float mid = 0.5f * (lo + hi);
                            BendPose(hips, hipsLocal, axis, maxDeg, mid);
                            float s = Mathf.Max(OutOfReach(rA, rB, rC, rightGrip), OutOfReach(lA, lB, lC, leftGrip));
                            if (s > -ReachMargin)
                            {
                                lo = mid;
                            }
                            else
                            {
                                hi = mid;
                            }
                        }

                        wantDrop = hi;
                    }
                }
            }
        }

        // smooth (the lever moves fast), then apply
        float[] st;
        if (!BendState.TryGetValue(a, out st))
        {
            BendState[a] = st = new float[Number3];
        }

        float dt = Mathf.Max(Time.deltaTime, 0.001f);
        float k = 1f - Mathf.Exp(-Mathf.Max(1f, ModSettings.BendSmooth.Value) * dt); // release (back up): soft
        float ka = 1f - Mathf.Exp(-30f * dt); // attack (down to the lever): quick, so the hands are never left behind
        st[0] = Mathf.Lerp(st[0], wantDeg, wantDeg > st[0] ? ka : k);
        st[1] = Mathf.Lerp(st[1], wantDrop, wantDrop > st[1] ? ka : k);
        // still out of reach with the hips held: let the hips follow the clip again for a while (fast on, slow off)
        float relaxTo = resid > 0.01f ? 1f : 0f;
        st[Number22] = Mathf.Lerp(st[Number23], relaxTo, relaxTo > st[Number22] ? ka : 1f - Mathf.Exp(-Number1p5 * dt));
        if (resid > Number0p01 && ModSettings.DebugLog.Value && Time.time > _nextReachLog)
        {
            _nextReachLog = Time.time + 1f;
            ModLog.Info("Pump reach: still " + resid.ToString("0.00") + " m short with back bend " +
                        wantDeg.ToString("0") + " deg, hip drop " + wantDrop.ToString("0.00") + " m, hip relax " +
                        st[Number22].ToString("0.00"));
        }

        float deg = st[0] * w, drop = st[1] * w;
        BendPose(hips, hipsLocal, axis, deg, drop);
        hp[1] = hips.localPosition;
        for (int i = 0; i < Number3; i++)
        {
            if (BB[i] != null)
            {
                PumpBones.End(BB[i]);
            }
        }

        PumpBones.End(hips);

        bool hipsMoved = (hips.position - hipsPos0).sqrMagnitude > 4e-6f ||
                         Quaternion.Angle(hips.rotation, hipsRot0) > 0.2f;
        if (legs && (drop > Epsilon0p002 || hipsMoved))
        {
            var fwd = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < Epsilon6)
            {
                fwd = Vector3.forward;
            }

            Leg(uL, kL, fL, fLp, fLr, fwd);
            Leg(uR, kR, fR, fRp, fRr, fwd);
        }

        if (legs)
        {
            PumpBones.End(uL);
            PumpBones.End(kL);
            PumpBones.End(fL);
            PumpBones.End(uR);
            PumpBones.End(kR);
            PumpBones.End(fR);
        }
    }

    /// Two-bone leg IK: the hips have sunk, so thigh and shin swing (knee forward) to keep the foot where it was.
    private static void Leg(Transform U, Transform L, Transform F, Vector3 foot, Quaternion footRot, Vector3 kneeDir)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.Leg", Number2,
                $"HipRefState.Leg(U={U}, L={L}, F={F}, foot={foot}, footRot={footRot}, kneeDir={kneeDir})");
        }

        Vector3 pa = U.position, pb = L.position, pc = F.position;
        float l1 = (pb - pa).magnitude, l2 = (pc - pb).magnitude;
        if (l1 < Number0p01 || l2 < Number0p012)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Leg:170", Number2,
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
                ModLog.Every("HipRefState.Leg:175", Number2,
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
            ModLog.Every("HipRefState.Release", Number2, $"HipRefState.Release(p={p})");
        }

        Prune(BendState, p);
        Prune(HipRef, p);
        if (HipPos.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Release:193", Number2,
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

    private static void Prune<T>(Dictionary<Animator, T> map, Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.Prune", Number2, $"HipRefState.Prune(map={map}, p={p})");
        }

        if (map.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Prune:209", Number2,
                    $"HipRefState.Prune: returns (line 209) - inputs (map={map}, p={p})");
            }

            return;
        }

        var dead = new List<Animator>();
        foreach (KeyValuePair<Animator, T> kv in map)
        {
            if (kv.Key == null || (p != null && kv.Key.transform.IsChildOf(p.transform)))
            {
                dead.Add(kv.Key);
            }
        }

        foreach (Animator k in dead)
        {
            map.Remove(k);
        }
    }

    private sealed class HipRefState
    {
        internal Vector3 Pos;
        internal Quaternion Rot;
    }
}
