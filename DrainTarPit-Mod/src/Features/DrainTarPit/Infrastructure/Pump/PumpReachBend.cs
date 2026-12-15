// PumpReachBend.cs - / Reach assist for the hand IK: bend the back, then the knees. The lever handle is out ...

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Reach assist for the hand IK: bend the back, then the knees. The lever handle is out of arm's reach at the bottom of
/// the stroke. Before the arm IK runs, the shoulders are brought to the handle: the spine chain bends forward (up to
/// MaxBackBend degrees, spread over Spine / Chest / UpperChest), and if that is still not enough the hips sink
/// (MaxKneeBend m) with the feet kept on the ground by a two-bone leg IK. The amounts are found per frame (bisection on
/// how far the hands are out of reach) and smoothed, so the player follows the lever.
internal static partial class PumpReachBend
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

    /// The bones one Apply works on, found once per call (with the hand targets and where the feet were).
    private sealed class Rig
    {
        internal Transform Hips, RA, RB, RC, LA, LB, LC, UL, KL, FL, UR, KR, FR;
        internal Vector3 RightGrip, LeftGrip, FootLPos, FootRPos;
        internal Quaternion FootLRot = Quaternion.identity, FootRRot = Quaternion.identity;
        internal bool Legs;
    }

    private static Rig ReadRig(Animator a, Vector3 rightGrip, Vector3 leftGrip)
    {
        var r = new Rig
        {
            Hips = a.GetBoneTransform(HumanBodyBones.Hips),
            RA = a.GetBoneTransform(HumanBodyBones.RightUpperArm),
            RB = a.GetBoneTransform(HumanBodyBones.RightLowerArm),
            RC = a.GetBoneTransform(HumanBodyBones.RightHand),
            LA = a.GetBoneTransform(HumanBodyBones.LeftUpperArm),
            LB = a.GetBoneTransform(HumanBodyBones.LeftLowerArm),
            LC = a.GetBoneTransform(HumanBodyBones.LeftHand),
            UL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
            KL = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
            FL = a.GetBoneTransform(HumanBodyBones.LeftFoot),
            UR = a.GetBoneTransform(HumanBodyBones.RightUpperLeg),
            KR = a.GetBoneTransform(HumanBodyBones.RightLowerLeg),
            FR = a.GetBoneTransform(HumanBodyBones.RightFoot),
            RightGrip = rightGrip,
            LeftGrip = leftGrip
        };
        BB[0] = a.GetBoneTransform(HumanBodyBones.Spine);
        BB[1] = a.GetBoneTransform(HumanBodyBones.Chest);
        BB[Number22] = a.GetBoneTransform(HumanBodyBones.UpperChest);
        r.Legs = r.UL != null && r.KL != null && r.FL != null;
        r.Legs = r.Legs && r.UR != null && r.KR != null && r.FR != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.ReadRig", Number2,
                $"PumpReachBend.ReadRig: returns rig (hips={r.Hips}, legs={r.Legs}, rightGrip={rightGrip}, " +
                $"leftGrip={leftGrip})");
        }

        return r;
    }

    private static bool ArmsAndSpineFound(Rig r)
    {
        bool rightMissing = r.RA == null || r.RB == null || r.RC == null;
        bool leftMissing = r.LA == null || r.LB == null || r.LC == null;
        bool found = r.Hips != null && BB[0] != null && !rightMissing && !leftMissing;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.ArmsAndSpineFound", Number2,
                $"PumpReachBend.ArmsAndSpineFound: returns {found} (hips={r.Hips}, spine={BB[0]}, " +
                $"rightMissing={rightMissing}, leftMissing={leftMissing})");
        }

        return found;
    }

    /// How far the hands are still out of reach (the larger of the two arms; below -ReachMargin = both reach).
    private static float ReachGap(Rig r)
    {
        float gap = Mathf.Max(OutOfReach(r.RA, r.RB, r.RC, r.RightGrip), OutOfReach(r.LA, r.LB, r.LC, r.LeftGrip));
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.ReachGap", Number2, $"PumpReachBend.ReachGap: returns {gap} (hips={r.Hips})");
        }

        return gap;
    }

    private static void CaptureFeet(Rig r)
    {
        if (r.Legs)
        {
            r.FootLPos = r.FL.position;
            r.FootRPos = r.FR.position;
            r.FootLRot = r.FL.rotation;
            r.FootRRot = r.FR.rotation;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.CaptureFeet", Number2,
                $"PumpReachBend.CaptureFeet: legs={r.Legs}, left foot={r.FootLPos}, right foot={r.FootRPos}");
        }
    }

    /// The animator's hips pose (undo what was added last frame if the animator did not rewrite the bones).
    private static Vector3[] RestoreHips(Transform hips)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.RestoreHips", Number2,
                $"PumpReachBend.RestoreHips: returns {hp[0]} (hips={hips}, local={hips.localPosition})");
        }

        return hp;
    }

    private static void BeginBones(Rig r)
    {
        PumpBones.Begin(r.Hips);
        for (int i = 0; i < Number3; i++)
        {
            if (BB[i] != null)
            {
                PumpBones.Begin(BB[i]);
            }
        }

        if (r.Legs)
        {
            PumpBones.Begin(r.UL);
            PumpBones.Begin(r.KL);
            PumpBones.Begin(r.FL);
            PumpBones.Begin(r.UR);
            PumpBones.Begin(r.KR);
            PumpBones.Begin(r.FR);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.BeginBones", Number2, $"PumpReachBend.BeginBones: hips={r.Hips}, legs={r.Legs}");
        }
    }

    private static void EndBackBones(Rig r)
    {
        for (int i = 0; i < Number3; i++)
        {
            if (BB[i] != null)
            {
                PumpBones.End(BB[i]);
            }
        }

        PumpBones.End(r.Hips);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.EndBackBones", Number2, $"PumpReachBend.EndBackBones: hips={r.Hips}");
        }
    }

    private static void EndLegBones(Rig r)
    {
        if (r.Legs)
        {
            PumpBones.End(r.UL);
            PumpBones.End(r.KL);
            PumpBones.End(r.FL);
            PumpBones.End(r.UR);
            PumpBones.End(r.KR);
            PumpBones.End(r.FR);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.EndLegBones", Number2, $"PumpReachBend.EndLegBones: legs={r.Legs}");
        }
    }

    /// Hip lock: the clips swing the hips with every stroke. A slow average of the animated hips is the calm spot; the
    /// hips are held there (HipLock = how much) so the stroke comes from the upper body (spine bend + arms), and the
    /// leg IK keeps the feet planted. Returns the held local hips position (the held rotation goes to _hipsRot).
    private static Vector3 LockHips(Animator a, Vector3 hipsLocal, float hipLock, float w)
    {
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
        _hipsRot = Quaternion.Slerp(_hipsRot, hr.Rot, lw);
        Vector3 held = Vector3.Lerp(hipsLocal, hr.Pos, lw);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.LockHips", Number2,
                $"PumpReachBend.LockHips: returns {held} (hipsLocal={hipsLocal}, hipLock={hipLock}, w={w}, lw={lw})");
        }

        return held;
    }

    /// Bisects for the smallest bend that still reaches: the back bend between 0 and `top` (fixedDeg ignored), or,
    /// with dropMode, the hip drop between 0 and `top` while the back stays bent by fixedDeg.
    private static float Bisect(Rig r, Vector3 hipsLocal, Vector3 axis, float top, float fixedDeg, bool dropMode)
    {
        float lo = 0f, hi = top;
        for (int it = 0; it < Number8; it++)
        {
            float mid = 0.5f * (lo + hi);
            BendPose(r.Hips, hipsLocal, axis, dropMode ? fixedDeg : mid, dropMode ? mid : 0f);
            if (ReachGap(r) > -ReachMargin)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.Bisect", Number2,
                $"PumpReachBend.Bisect: returns {hi} (top={top}, fixedDeg={fixedDeg}, dropMode={dropMode})");
        }

        return hi;
    }

    /// The back bend and hip drop that bring both hands to their grips with the least movement.
    private static (float Deg, float Drop, float Resid) SolveBend(Rig r, Vector3 hipsLocal, Vector3 axis, float maxDeg, float maxDrop)
    {
        (float Deg, float Drop, float Resid) solved = (0f, 0f, 0f);
        BendPose(r.Hips, hipsLocal, axis, 0f, 0f);
        if (ReachGap(r) > -ReachMargin)
        {
            BendPose(r.Hips, hipsLocal, axis, maxDeg, 0f);
            float s1 = ReachGap(r);
            if (s1 <= -ReachMargin)
            {
                solved = (Bisect(r, hipsLocal, axis, maxDeg, 0f, false), 0f, 0f);
            }
            else
            {
                solved = (maxDeg, 0f, s1 + ReachMargin);
                if (maxDrop > Epsilon0p001 && r.Legs)
                {
                    solved = SolveDrop(r, hipsLocal, axis, maxDeg, maxDrop);
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SolveBend", Number2,
                $"PumpReachBend.SolveBend: returns {solved} (maxDeg={maxDeg}, maxDrop={maxDrop})");
        }

        return solved;
    }

    /// The bend is at its limit and the hands still do not reach: drop the hips (up to maxDrop) as well.
    private static (float Deg, float Drop, float Resid) SolveDrop(Rig r, Vector3 hipsLocal, Vector3 axis, float maxDeg, float maxDrop)
    {
        BendPose(r.Hips, hipsLocal, axis, maxDeg, maxDrop);
        float s2 = ReachGap(r);
        (float Deg, float Drop, float Resid) solved = s2 > -ReachMargin
            ? (maxDeg, maxDrop, s2 + ReachMargin)
            : (maxDeg, Bisect(r, hipsLocal, axis, maxDrop, maxDeg, true), 0f);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SolveDrop", Number2,
                $"PumpReachBend.SolveDrop: returns {solved} (s2={s2}, maxDeg={maxDeg}, maxDrop={maxDrop})");
        }

        return solved;
    }

    /// Smooths the wanted bend (the lever moves fast) into the animator's state. Returns that state (deg, drop, relax).
    private static float[] SmoothBend(Animator a, (float Deg, float Drop, float Resid) want)
    {
        float[] st;
        if (!BendState.TryGetValue(a, out st))
        {
            BendState[a] = st = new float[Number3];
        }

        float dt = Mathf.Max(Time.deltaTime, 0.001f);
        float k = 1f - Mathf.Exp(-Mathf.Max(1f, ModSettings.BendSmooth.Value) * dt); // release (back up): soft
        float ka = 1f - Mathf.Exp(-30f * dt); // attack (down to the lever): quick, so the hands are never left behind
        st[0] = Mathf.Lerp(st[0], want.Deg, want.Deg > st[0] ? ka : k);
        st[1] = Mathf.Lerp(st[1], want.Drop, want.Drop > st[1] ? ka : k);
        // still out of reach with the hips held: let the hips follow the clip again for a while (fast on, slow off)
        float relaxTo = want.Resid > 0.01f ? 1f : 0f;
        st[Number22] = Mathf.Lerp(st[Number23], relaxTo, relaxTo > st[Number22] ? ka : 1f - Mathf.Exp(-Number1p5 * dt));
        if (want.Resid > Number0p01 && ModSettings.DebugLog.Value && Time.time > _nextReachLog)
        {
            _nextReachLog = Time.time + 1f;
            ModLog.Info("Pump reach: still " + want.Resid.ToString("0.00") + " m short with back bend " +
                        want.Deg.ToString("0") + " deg, hip drop " + want.Drop.ToString("0.00") + " m, hip relax " +
                        st[Number22].ToString("0.00"));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SmoothBend", Number2,
                $"PumpReachBend.SmoothBend: returns deg={st[0]}, drop={st[1]} (want={want})");
        }

        return st;
    }

    /// The hips sank or moved: thigh and shin swing so the feet stay where they were.
    private static void SwingLegs(Player p, Rig r, float drop, bool hipsMoved)
    {
        if (r.Legs && (drop > Epsilon0p002 || hipsMoved))
        {
            var fwd = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < Epsilon6)
            {
                fwd = Vector3.forward;
            }

            Leg(r.UL, r.KL, r.FL, r.FootLPos, r.FootLRot, fwd);
            Leg(r.UR, r.KR, r.FR, r.FootRPos, r.FootRRot, fwd);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SwingLegs", Number2,
                $"PumpReachBend.SwingLegs: legs={r.Legs}, drop={drop}, hipsMoved={hipsMoved}");
        }
    }

    private static bool BendIsOff(float maxDeg, float maxDrop, float hipLock)
    {
        bool off = maxDeg <= Number0p012 && maxDrop <= Epsilon0p001 && hipLock <= Epsilon0p0012;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.BendIsOff", Number2,
                $"PumpReachBend.BendIsOff: returns {off} (maxDeg={maxDeg}, maxDrop={maxDrop}, hipLock={hipLock})");
        }

        return off;
    }

    /// Remembers the back bones' rotations before the bend moves them.
    private static void SnapBackBones()
    {
        for (int i = 0; i < Number3; i++)
        {
            BSnap[i] = BB[i] != null ? BB[i].localRotation : Quaternion.identity;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SnapBackBones", Number2,
                $"PumpReachBend.SnapBackBones: {Number3} bones snapped (first={BSnap[0]})");
        }
    }

    internal static void Apply(Player p, Animator a, Vector3 rightGrip, Vector3 leftGrip, float w)
    {
        Rig r = ReadRig(a, rightGrip, leftGrip);
        if (!ArmsAndSpineFound(r))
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
        if (BendIsOff(maxDeg, maxDrop, hipLock))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Apply:53", Number2,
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

    private sealed class HipRefState
    {
        internal Vector3 Pos;
        internal Quaternion Rot;
    }
}
