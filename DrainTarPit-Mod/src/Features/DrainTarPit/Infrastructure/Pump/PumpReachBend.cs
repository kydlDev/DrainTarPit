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
    private const float RelaxSpeed = 1.5f;
    private const float Epsilon0p0012 = 0.001f;

    private const float Smallest = 0.01f;

    private const double LogSeconds = 2d;
    private const float Epsilon8 = 1e-8f;
    private const float Epsilon6 = 1e-6f;
    private const float Epsilon0p002 = 0.002f;
    private const int SpineBones = 3;
    private const int UpperChestIndex = 2;
    private const int RelaxSlot = 2;
    private const int SolverSteps = 8;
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
            ModLog.Every("HipRefState.OutOfReach", LogSeconds,
                $"HipRefState.OutOfReach(A={A}, B={B}, C={C}, grip={grip})");
        }

        float l1 = (B.position - A.position).magnitude, l2 = (C.position - B.position).magnitude;
        {
            float outOfReach = (grip - A.position).magnitude - ((l1 + l2) * PumpHandIK.ReachComfort + PalmBeyondWrist);
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.OutOfReach:31", LogSeconds,
                    $"HipRefState.OutOfReach: returns {outOfReach} (line 31)");
            }

            return outOfReach;
        }
    }

    private static void BendPose(Transform hips, Vector3 hipsLocal, Vector3 axis, float degrees, float drop)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.BendPose", LogSeconds,
                $"HipRefState.BendPose(hips={hips}, hipsLocal={hipsLocal}, axis={axis}, degrees={degrees}, " +
                $"drop={drop})");
        }

        hips.localPosition = hipsLocal;
        hips.localRotation = _hipsRot;
        if (drop > 0f)
        {
            hips.position -= Vector3.up * drop;
        }

        for (int i = 0; i < SpineBones; i++)
        {
            if (BB[i] != null)
            {
                BB[i].localRotation = BSnap[i];
            }
        }

        if (degrees != 0f)
        {
            for (int i = 0; i < SpineBones; i++)
            {
                if (BB[i] != null)
                {
                    BB[i].rotation = Quaternion.AngleAxis(degrees * BW[i], axis) * BB[i].rotation;
                }
            }
        }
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
        BB[UpperChestIndex] = a.GetBoneTransform(HumanBodyBones.UpperChest);
        r.Legs = r.UL != null && r.KL != null && r.FL != null;
        r.Legs = r.Legs && r.UR != null && r.KR != null && r.FR != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.ReadRig", LogSeconds,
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
            ModLog.Every("PumpReachBend.ArmsAndSpineFound", LogSeconds,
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
            ModLog.Every("PumpReachBend.ReachGap", LogSeconds, $"PumpReachBend.ReachGap: returns {gap} " +
                                                               $"(hips={r.Hips})");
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
            ModLog.Every("PumpReachBend.CaptureFeet", LogSeconds,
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
            ModLog.Every("PumpReachBend.RestoreHips", LogSeconds,
                $"PumpReachBend.RestoreHips: returns {hp[0]} (hips={hips}, local={hips.localPosition})");
        }

        return hp;
    }

    private static void BeginBones(Rig r)
    {
        PumpBones.Begin(r.Hips);
        for (int i = 0; i < SpineBones; i++)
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
            ModLog.Every("PumpReachBend.BeginBones", LogSeconds,
                $"PumpReachBend.BeginBones: hips={r.Hips}, legs={r.Legs}");
        }
    }

    private static void EndBackBones(Rig r)
    {
        for (int i = 0; i < SpineBones; i++)
        {
            if (BB[i] != null)
            {
                PumpBones.End(BB[i]);
            }
        }

        PumpBones.End(r.Hips);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.EndBackBones", LogSeconds, $"PumpReachBend.EndBackBones: hips={r.Hips}");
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
            ModLog.Every("PumpReachBend.EndLegBones", LogSeconds, $"PumpReachBend.EndLegBones: legs={r.Legs}");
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
            relax = rs[RelaxSlot];
        }

        float lw = hipLock * w * (1f - relax);
        _hipsRot = Quaternion.Slerp(_hipsRot, hr.Rot, lw);
        var held = Vector3.Lerp(hipsLocal, hr.Pos, lw);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.LockHips", LogSeconds,
                $"PumpReachBend.LockHips: returns {held} (hipsLocal={hipsLocal}, hipLock={hipLock}, w={w}, lw={lw})");
        }

        return held;
    }

    /// Bisects for the smallest bend that still reaches: the back bend between 0 and `top` (fixedDeg ignored), or, with
    /// dropMode, the hip drop between 0 and `top` while the back stays bent by fixedDeg.
    private static float Bisect(Rig r, Vector3 hipsLocal, Vector3 axis, float top, float fixedDeg, bool dropMode)
    {
        float lo = 0f, hi = top;
        for (int it = 0; it < SolverSteps; it++)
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
            ModLog.Every("PumpReachBend.Bisect", LogSeconds,
                $"PumpReachBend.Bisect: returns {hi} (top={top}, fixedDeg={fixedDeg}, dropMode={dropMode})");
        }

        return hi;
    }

    /// The back bend and hip drop that bring both hands to their grips with the least movement.
    private static (float Deg, float Drop, float Resid) SolveBend(Rig r, Vector3 hipsLocal, Vector3 axis, float maxDeg,
        float maxDrop)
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
            ModLog.Every("PumpReachBend.SolveBend", LogSeconds,
                $"PumpReachBend.SolveBend: returns {solved} (maxDeg={maxDeg}, maxDrop={maxDrop})");
        }

        return solved;
    }

    /// The bend is at its limit and the hands still do not reach: drop the hips (up to maxDrop) as well.
    private static (float Deg, float Drop, float Resid) SolveDrop(Rig r, Vector3 hipsLocal, Vector3 axis, float maxDeg,
        float maxDrop)
    {
        BendPose(r.Hips, hipsLocal, axis, maxDeg, maxDrop);
        float s2 = ReachGap(r);
        (float Deg, float Drop, float Resid) solved = s2 > -ReachMargin
            ? (maxDeg, maxDrop, s2 + ReachMargin)
            : (maxDeg, Bisect(r, hipsLocal, axis, maxDrop, maxDeg, true), 0f);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SolveDrop", LogSeconds,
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
            BendState[a] = st = new float[SpineBones];
        }

        float dt = Mathf.Max(Time.deltaTime, 0.001f);
        float k = 1f - Mathf.Exp(-Mathf.Max(1f, ModSettings.BendSmooth.Value) * dt); // release (back up): soft
        float ka = 1f - Mathf.Exp(-30f * dt); // attack (down to the lever): quick, so the hands are never left behind
        st[0] = Mathf.Lerp(st[0], want.Deg, want.Deg > st[0] ? ka : k);
        st[1] = Mathf.Lerp(st[1], want.Drop, want.Drop > st[1] ? ka : k);
        // still out of reach with the hips held: let the hips follow the clip again for a while (fast on, slow off)
        float relaxTo = want.Resid > 0.01f ? 1f : 0f;
        st[RelaxSlot] = Mathf.Lerp(st[RelaxSlot], relaxTo,
            relaxTo > st[RelaxSlot] ? ka : 1f - Mathf.Exp(-RelaxSpeed * dt));
        if (want.Resid > Smallest && ModSettings.DebugLog.Value && Time.time > _nextReachLog)
        {
            _nextReachLog = Time.time + 1f;
            ModLog.Info("Pump reach: still " + want.Resid.ToString("0.00") + " m short with back bend " +
                        want.Deg.ToString("0") + " deg, hip drop " + want.Drop.ToString("0.00") + " m, hip relax " +
                        st[RelaxSlot].ToString("0.00"));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SmoothBend", LogSeconds,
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
            ModLog.Every("PumpReachBend.SwingLegs", LogSeconds,
                $"PumpReachBend.SwingLegs: legs={r.Legs}, drop={drop}, hipsMoved={hipsMoved}");
        }
    }

    private static bool BendIsOff(float maxDeg, float maxDrop, float hipLock)
    {
        bool off = maxDeg <= Smallest && maxDrop <= Epsilon0p001 && hipLock <= Epsilon0p0012;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.BendIsOff", LogSeconds,
                $"PumpReachBend.BendIsOff: returns {off} (maxDeg={maxDeg}, maxDrop={maxDrop}, hipLock={hipLock})");
        }

        return off;
    }

    /// Remembers the back bones' rotations before the bend moves them.
    private static void SnapBackBones()
    {
        for (int i = 0; i < SpineBones; i++)
        {
            BSnap[i] = BB[i] != null ? BB[i].localRotation : Quaternion.identity;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpReachBend.SnapBackBones", LogSeconds,
                $"PumpReachBend.SnapBackBones: {SpineBones} bones snapped (first={BSnap[0]})");
        }
    }

    /// The bones one Apply works on, found once per call (with the hand targets and where the feet were).
    private sealed class Rig
    {
        internal Quaternion FootLRot = Quaternion.identity, FootRRot = Quaternion.identity;
        internal Transform Hips, RA, RB, RC, LA, LB, LC, UL, KL, FL, UR, KR, FR;
        internal bool Legs;
        internal Vector3 RightGrip, LeftGrip, FootLPos, FootRPos;
    }
}
