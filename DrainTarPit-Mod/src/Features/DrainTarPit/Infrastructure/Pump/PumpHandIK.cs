// PumpHandIK.cs - Keeps the mounted player's hands on the lever handle. The player clips are authored ...

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>
///     Keeps the mounted player's hands on the lever handle. The player clips are authored for an average body, so on
///     other bodies (and with the lever moving) the hands drift through the handle. After the animators have run:
///     1. each hand gets a grip point on the handle bar (overhand: palm on top of the bar),
///     2. a two-bone IK (upper arm + forearm, humanoid bones) puts the wrist where the palm lands on that point,
///     3. half of the wrist roll is moved onto the forearm (no candy-wrapper wrist), the hand is turned palm-down with
///     the fingers pointing along the lever,
///     4. the four fingers curl around the bar. Done by rotating the bones in LateUpdate, so it does not depend on the
///     player controller having an IK pass. Finger / thumb curl lives in PumpFingers, the back / knee reach bend and
///     leg IK in PumpReachBend, the bone pose bookkeeping in PumpBones. Grip points = the lever's interact_point +-
///     GripSpread along the handle (left/right is decided by where the player stands), lifted by half the bar height +
///     GripPalmOffset, then shifted by GripUp / GripForward (all in the interact_point's own axes, metres). Handle axes
///     (interact_point): right = along the bar, up = bar normal, forward = along the lever towards the pump column.
/// </summary>
internal static class PumpHandIK
{
    private const float Number0p012 = 0.01f;
    private const float Epsilon0p0012 = 0.001f;

    private const double Number2 = 2d;
    private const float Epsilon6 = 1e-6f;
    private const float Number0p01 = 0.01f;
    private const float Epsilon8 = 1e-8f;
    private const float Epsilon0p001 = 0.001f;
    private const int Number3 = 3;

    private const float
        WristToPalm = 0.06f; // fallback (no finger bones): the grip point is the palm, the hand bone sits at the wrist

    private const float BarHalfHeight = 0.036f; // the crossbar mesh is 7 cm tall

    private const float
        PalmCentre = 0.6f; // palm centre = this fraction of the way from the wrist to the middle knuckle

    private const float WristTwistShare = 0.5f; // how much of the hand's roll is taken by the forearm

    // AutoReach wants the wrist within this fraction of the full arm length; the IK never stretches the arm further
    // than this (a fully straight arm makes the elbow direction flip)
    internal const float ReachComfort = 0.97f;

    private const float
        PoleSmooth = 14f; // 1/s: how fast the elbow bend direction may change (low-pass, stops the elbow flicker)

    private static bool _warned;

    /// Players whose hands were pinned in the last frames (value = frame). Patch_NoLookIkOnPump skips the vanilla head
    /// / body look-at IK for them: that IK turns the spine and head towards the camera, which moved the shoulders every
    /// frame (flicker when the camera went to the side).
    internal static readonly Dictionary<Player, int> Pinned = new();

    private static readonly Dictionary<Transform, Vector3>
        Poles = new(); // last elbow bend direction per upper-arm bone

    internal static bool IsPinned(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.IsPinned", Number2, $"PumpHandIK.IsPinned(p={p})");
        }

        int f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.IsPinned:59", Number2,
                $"PumpHandIK.IsPinned: returns p != null && Pinned.TryGetValue(p, out f) && Time.frameCount - f <= 3 " +
                $"(line 59) - inputs (p={p})");
        }

        return p != null && Pinned.TryGetValue(p, out f) && Time.frameCount - f <= Number3;
    }

    /// Returns how many metres the wrist target is out of (comfortable) arm reach for the worse of the two hands (0 =
    /// both hands reach). PumpController uses it to lift the player (AutoReach).
    internal static float Apply(Player p, Transform handle, float weight)
    {
        Animator a = PlayerPumpAnimations.AnimatorOf(p);
        if (a == null || !a.isHuman)
        {
            if (!_warned)
            {
                _warned = true;
                ModLog.Warn(
                    $"Pump hand IK: player animator is not humanoid - hands will not be pinned to the lever " +
                    $"(player {p.GetPlayerName()}).");
            }

            return 0f;
        }

        Pinned[p] = Time.frameCount;
        float spread = ModSettings.GripSpread.Value;
        Vector3 lift = handle.up * (BarHalfHeight + ModSettings.GripPalmOffset.Value + ModSettings.GripUp.Value);
        Vector3 centre = handle.position + lift + handle.forward * ModSettings.GripForward.Value;
        bool rightIsPlusX = Vector3.Dot(handle.right, p.transform.right) >= 0f;
        Vector3 rightGrip = centre + handle.right * (rightIsPlusX ? spread : -spread);
        Vector3 leftGrip = centre + handle.right * (rightIsPlusX ? -spread : spread);

        if (ModSettings.BendToReach.Value && weight > Epsilon0p001)
        {
            PumpReachBend.Apply(p, a, rightGrip, leftGrip, weight);
        }

        float r = Hand(a, true, rightGrip, handle, weight);
        float l = Hand(a, false, leftGrip, handle, weight);
        {
            float max = Mathf.Max(r, l);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.Apply:97", Number2, $"PumpHandIK.Apply: returns {max} (line 97)");
            }

            return max;
        }
    }

    /// Puts every bone we touched back to its original pose (called when the IK has blended out).
    internal static void Release(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.Release", Number2, $"PumpHandIK.Release(p={p})");
        }

        if (p != null)
        {
            Pinned.Remove(p);
        }

        if (Poles.Count > 0)
        {
            var dead = new List<Transform>();
            foreach (KeyValuePair<Transform, Vector3> kv in Poles)
            {
                if (kv.Key == null || (p != null && kv.Key.IsChildOf(p.transform)))
                {
                    dead.Add(kv.Key);
                }
            }

            foreach (Transform t in dead)
            {
                Poles.Remove(t);
            }
        }

        PumpFingers.Release(p);
        PumpReachBend.Release(p);
        PumpBones.Release(p);
    }

    private static float Hand(Animator a, bool isRight, Vector3 palmTarget, Transform handle, float w)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.Hand", Number2,
                $"PumpHandIK.Hand(a={a}, isRight={isRight}, palmTarget={palmTarget}, handle={handle}, w={w})");
        }

        Transform A, B, C;
        if (!ArmBones(a, isRight, out A, out B, out C))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.Hand:85", Number2,
                    $"PumpHandIK.Hand: returns 0f (line 155) - inputs (a={a}, isRight={isRight}, " +
                    $"palmTarget={palmTarget}, handle={handle}, w={w})");
            }

            return 0f;
        }

        // desired hand frame: fingers along the lever (towards the pump column), palm facing down onto the bar
        var want = Quaternion.LookRotation(handle.forward, -handle.up);

        Vector3 f = Vector3.zero, n = Vector3.zero, palm = Vector3.zero;
        bool frame = ModSettings.HandRotate.Value && HandFrame(a, C, isRight, out f, out n, out palm);

        // 1) where must the wrist be so that the palm lands on the grip point once the hand is turned?
        Vector3 wrist = frame
            ? WristFromFrame(palmTarget, want, C, f, n, palm)
            : WristFromBones(palmTarget, B, C);

        // 2) arm
        float short_ = Arm(A, B, C, wrist, w, a.transform.right, isRight);
        if (!frame)
        {
            float handResult = short_;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.Hand:187", Number2, $"PumpHandIK.Hand: returns {handResult} (line 187)");
            }

            return handResult;
        }

        RollHand(a, B, C, isRight, want, w);
        CurlFingers(a, C, isRight, w);

        {
            float handValue = short_;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.Hand:231", Number2, $"PumpHandIK.Hand: returns {handValue} (line 231)");
            }

            return handValue;
        }
    }

    private static Transform Bone(Animator a, bool isRight, HumanBodyBones right, HumanBodyBones left)
    {
        Transform bone = a.GetBoneTransform(isRight ? right : left);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.Bone", Number2,
                $"PumpHandIK.Bone: isRight={isRight}, right={right}, left={left}, bone={bone}");
        }

        return bone;
    }

    /// The upper arm, forearm and hand bones of one side; false when the rig lacks one of them.
    private static bool ArmBones(Animator a, bool isRight, out Transform upper, out Transform lower, out Transform hand)
    {
        upper = Bone(a, isRight, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm);
        lower = Bone(a, isRight, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm);
        hand = Bone(a, isRight, HumanBodyBones.RightHand, HumanBodyBones.LeftHand);
        bool complete = upper != null && lower != null && hand != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.ArmBones", Number2,
                $"PumpHandIK.ArmBones: isRight={isRight}, upper={upper}, lower={lower}, hand={hand}, " +
                $"complete={complete}");
        }

        return complete;
    }

    /// Wrist target when the hand frame is known: turn the palm onto the grip, then move the wrist by the same turn.
    private static Vector3 WristFromFrame(Vector3 palmTarget, Quaternion want, Transform hand, Vector3 f, Vector3 n,
        Vector3 palm)
    {
        Quaternion turn = want * Quaternion.Inverse(Quaternion.LookRotation(f, n));
        Vector3 wristFrame = palmTarget - turn * (palm - hand.position);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.WristFromFrame", Number2,
                $"PumpHandIK.WristFromFrame: palmTarget={palmTarget}, turn={turn}, returns {wristFrame}");
        }

        return wristFrame;
    }

    /// Wrist target for a rig without finger bones: a fixed palm length along the forearm.
    private static Vector3 WristFromBones(Vector3 palmTarget, Transform lower, Transform hand)
    {
        Vector3 wristBones = palmTarget - (hand.position - lower.position).normalized * WristToPalm;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.WristFromBones", Number2,
                $"PumpHandIK.WristFromBones: palmTarget={palmTarget}, WristToPalm={WristToPalm}, " +
                $"returns {wristBones}");
        }

        return wristBones;
    }

    /// Hand roll: the forearm takes part of it, the hand bone the rest.
    private static void RollHand(Animator a, Transform B, Transform C, bool isRight, Quaternion want, float w)
    {
        Vector3 f, n, palm;
        if (HandFrame(a, C, isRight, out f, out n, out palm))
        {
            Quaternion roll = want * Quaternion.Inverse(Quaternion.LookRotation(f, n));
            Vector3 forearm = C.position - B.position;
            if (forearm.sqrMagnitude > Epsilon6)
            {
                Quaternion twist = TwistAround(roll, forearm.normalized);
                B.rotation =
                    Quaternion.Slerp(Quaternion.identity, twist, WristTwistShare * w) *
                    B.rotation; // moves the hand along
            }
        }

        if (HandFrame(a, C, isRight, out f, out n, out palm))
        {
            Quaternion rest = want * Quaternion.Inverse(Quaternion.LookRotation(f, n));
            C.rotation = Quaternion.Slerp(Quaternion.identity, rest, w) * C.rotation;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.RollHand", Number2, $"PumpHandIK.RollHand: isRight={isRight}, w={w}");
        }
    }

    private static void CurlFingers(Animator a, Transform C, bool isRight, float w)
    {
        Vector3 f, n, palm;
        // 4) fingers: curl around the bar, axis = across the knuckles (finger direction x palm normal)
        float curl = ModSettings.FingerCurl.Value * w;
        if (curl > Epsilon0p001 && HandFrame(a, C, isRight, out f, out n, out palm))
        {
            PumpFingers.Curl(a, isRight, f, n, curl);
        }

        // 5) thumb: swung away from the fist, then curled down and under the bar (opposing the fingers)
        float tc = ModSettings.ThumbCurl.Value * w, ts = ModSettings.ThumbSpread.Value * w;
        if ((tc > Epsilon0p001 || ts > Epsilon0p0012) && HandFrame(a, C, isRight, out f, out n, out palm))
        {
            PumpFingers.Thumb(a, isRight, f, n, tc, ts);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.CurlFingers", Number2, $"PumpHandIK.CurlFingers: isRight={isRight}, w={w}");
        }
    }

    /// Finger direction f (wrist -> middle knuckle), palm normal n (out of the palm) and palm centre, from the humanoid
    /// finger bones. false when the rig has no finger bones.
    private static bool HandFrame(Animator a, Transform hand, bool isRight, out Vector3 f, out Vector3 n,
        out Vector3 palm)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.HandFrame", Number2,
                $"PumpHandIK.HandFrame(a={a}, hand={hand}, isRight={isRight})");
        }

        f = n = Vector3.zero;
        palm = hand.position;
        Transform mid = Bone(a, isRight, HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleProximal);
        Transform idx = Bone(a, isRight, HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal);
        Transform lit = Bone(a, isRight, HumanBodyBones.RightLittleProximal, HumanBodyBones.LeftLittleProximal);
        bool ok = mid != null && idx != null && lit != null;
        Vector3 toMid = ok ? mid.position - hand.position : Vector3.zero;
        ok = ok && toMid.sqrMagnitude >= Epsilon6;
        if (ok)
        {
            f = toMid.normalized;
            Vector3 across = idx.position - lit.position; // little finger -> index finger
            n = Vector3.Cross(f, across); // right hand: out of the palm; the left hand is mirrored
            ok = n.sqrMagnitude >= Epsilon8;
        }

        if (ok)
        {
            n = FacingNormal(n, isRight);
            palm = hand.position + toMid * PalmCentre;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.HandFrame:done", Number2,
                $"PumpHandIK.HandFrame: returns {ok} - inputs (a={a}, hand={hand}, isRight={isRight})");
        }

        return ok;
    }

    /// Unit palm normal: the cross product points out of the right palm, the left hand is mirrored.
    private static Vector3 FacingNormal(Vector3 n, bool isRight)
    {
        Vector3 unit = n.normalized;
        Vector3 facing = isRight ? unit : -unit;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.FacingNormal", Number2,
                $"PumpHandIK.FacingNormal: n={n}, isRight={isRight}, returns {facing}");
        }

        return facing;
    }

    /// The part of rotation q that turns around `axis` (swing-twist split).
    private static Quaternion TwistAround(Quaternion q, Vector3 axis)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.TwistAround", Number2, $"PumpHandIK.TwistAround(q={q}, axis={axis})");
        }

        var r = new Vector3(q.x, q.y, q.z);
        var proj = Vector3.Project(r, axis);
        float m = Mathf.Sqrt(proj.x * proj.x + proj.y * proj.y + proj.z * proj.z + q.w * q.w);
        if (m < Epsilon6)
        {
            Quaternion twistAround = Quaternion.identity;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.TwistAround:165", Number2,
                    $"PumpHandIK.TwistAround: returns {twistAround} (line 328)");
            }

            return twistAround;
        }

        {
            var twistAroundResult = new Quaternion(proj.x / m, proj.y / m, proj.z / m, q.w / m);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.TwistAround:166", Number2,
                    $"PumpHandIK.TwistAround: returns {twistAroundResult} (line 339)");
            }

            return twistAroundResult;
        }
    }

    /// Two-bone IK: swings the upper arm and forearm so the wrist (hand bone) ends up on `wrist`.
    private static float Arm(Transform A, Transform B, Transform C, Vector3 wristTarget, float w, Vector3 side,
        bool isRight)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.Arm", Number2,
                $"PumpHandIK.Arm(A={A}, B={B}, C={C}, wristTarget={wristTarget}, w={w}, side={side}, " +
                $"isRight={isRight})");
        }

        Vector3 pa = A.position, pb = B.position, pc = C.position;
        float l1 = (pb - pa).magnitude, l2 = (pc - pb).magnitude;
        if (l1 < Number0p01 || l2 < Number0p012)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.Arm:175", Number2,
                    $"PumpHandIK.Arm: returns 0f (line 364) - inputs (A={A}, B={B}, C={C}, " +
                    $"wristTarget={wristTarget}, w={w}, side={side}, isRight={isRight})");
            }

            return 0f;
        }

        Vector3 toT = wristTarget - pa;
        float shortfall = Mathf.Max(0f, toT.magnitude - (l1 + l2) * ReachComfort);
        float d = Mathf.Clamp(toT.magnitude, 0.05f, (l1 + l2) * ReachComfort);
        Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (pc - pa).normalized;

        // elbow bend direction: purely geometric (elbow down and a little outwards), NOT read from the animated arm.
        // The animated arm is moved around by the camera look-at / back bend every frame, which made the elbow jump.
        // Low-pass filtered on top.
        Vector3 outward = (isRight ? 1f : -1f) * side;
        Vector3 hint = ElbowHint(A, dir, outward);
        Vector3 pole = SmoothPole(A, hint, dir);

        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        float sinA = Mathf.Sqrt(1f - cosA * cosA);
        Vector3 elbow = pa + (dir * cosA + pole * sinA) * l1;
        Vector3 wrist = pa + dir * d;

        // 1) upper arm: swing the elbow onto its new place
        var r1 = Quaternion.FromToRotation(pb - pa, elbow - pa);
        A.rotation = Quaternion.Slerp(Quaternion.identity, r1, w) * A.rotation;

        // 2) forearm: swing the wrist onto the target (the elbow has moved, so measure from where it is now)
        Vector3 b2 = B.position;
        var r2 = Quaternion.FromToRotation(C.position - b2, wrist - b2);
        B.rotation = Quaternion.Slerp(Quaternion.identity, r2, w) * B.rotation;
        {
            float armResult = shortfall;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpHandIK.Arm:430", Number2, $"PumpHandIK.Arm: returns {armResult} (line 430)");
            }

            return armResult;
        }
    }

    /// Geometric elbow direction (down and a little outwards), perpendicular to the arm line `dir`.
    private static Vector3 ElbowHint(Transform upper, Vector3 dir, Vector3 outward)
    {
        var hint = Vector3.ProjectOnPlane(Vector3.down + outward * 0.45f, dir);
        if (hint.sqrMagnitude < Epsilon6)
        {
            hint = Vector3.ProjectOnPlane(outward, dir);
        }

        if (hint.sqrMagnitude < Epsilon6)
        {
            hint = Vector3.ProjectOnPlane(-upper.up, dir);
        }

        hint.Normalize();
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.ElbowHint", Number2,
                $"PumpHandIK.ElbowHint: dir={dir}, outward={outward}, returns {hint}");
        }

        return hint;
    }

    /// The elbow pole of this upper arm: the hint, low-pass filtered against the last frame's pole and stored.
    private static Vector3 SmoothPole(Transform upper, Vector3 hint, Vector3 dir)
    {
        Vector3 pole;
        if (Poles.TryGetValue(upper, out pole) && pole.sqrMagnitude > Epsilon6)
        {
            float k = 1f - Mathf.Exp(-PoleSmooth * Mathf.Max(Time.deltaTime, 0.001f));
            pole = Vector3.Slerp(pole, hint, k);
        }
        else
        {
            pole = hint;
        }

        pole = Vector3.ProjectOnPlane(pole, dir);
        if (pole.sqrMagnitude < Epsilon6)
        {
            pole = hint;
        }

        pole.Normalize();
        Poles[upper] = pole;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandIK.SmoothPole", Number2,
                $"PumpHandIK.SmoothPole: hint={hint}, dir={dir}, returns {pole}");
        }

        return pole;
    }
}
