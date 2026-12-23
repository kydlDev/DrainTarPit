// PumpHandBones.cs - Bone lookups and wrist targets for PumpHandIK (split out of it to keep both classes small).

using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>
///     Humanoid bone lookups (one side of the rig), the wrist target of a grip point and the palm facing normal that
///     PumpHandIK works with. Pure helpers: they read the rig and compute, they never move a bone.
/// </summary>
internal static class PumpHandBones
{
    private const double LogSeconds = 2d;

    private const float
        WristToPalm = 0.06f; // fallback (no finger bones): the grip point is the palm, the hand bone sits at the wrist

    internal static Transform Bone(Animator a, bool isRight, HumanBodyBones right, HumanBodyBones left)
    {
        Transform bone = a.GetBoneTransform(isRight ? right : left);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandBones.Bone", LogSeconds,
                $"PumpHandBones.Bone: isRight={isRight}, right={right}, left={left}, bone={bone}");
        }

        return bone;
    }

    /// The upper arm, forearm and hand bones of one side; false when the rig lacks one of them.
    internal static bool ArmBones(Animator a, bool isRight, out Transform upper, out Transform lower,
        out Transform hand)
    {
        upper = Bone(a, isRight, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm);
        lower = Bone(a, isRight, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm);
        hand = Bone(a, isRight, HumanBodyBones.RightHand, HumanBodyBones.LeftHand);
        bool complete = upper != null && lower != null && hand != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandBones.ArmBones", LogSeconds,
                $"PumpHandBones.ArmBones: isRight={isRight}, upper={upper}, lower={lower}, hand={hand}, " +
                $"complete={complete}");
        }

        return complete;
    }

    /// Wrist target when the hand frame is known: turn the palm onto the grip, then move the wrist by the same turn.
    internal static Vector3 WristFromFrame(Vector3 palmTarget, Quaternion want, Transform hand, Vector3 f, Vector3 n,
        Vector3 palm)
    {
        Quaternion turn = want * Quaternion.Inverse(Quaternion.LookRotation(f, n));
        Vector3 wristFrame = palmTarget - turn * (palm - hand.position);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandBones.WristFromFrame", LogSeconds,
                $"PumpHandBones.WristFromFrame: palmTarget={palmTarget}, turn={turn}, returns {wristFrame}");
        }

        return wristFrame;
    }

    /// Wrist target for a rig without finger bones: a fixed palm length along the forearm.
    internal static Vector3 WristFromBones(Vector3 palmTarget, Transform lower, Transform hand)
    {
        Vector3 wristBones = palmTarget - (hand.position - lower.position).normalized * WristToPalm;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandBones.WristFromBones", LogSeconds,
                $"PumpHandBones.WristFromBones: palmTarget={palmTarget}, WristToPalm={WristToPalm}, returns " +
                $"{wristBones}");
        }

        return wristBones;
    }

    /// Unit palm normal: the cross product points out of the right palm, the left hand is mirrored.
    internal static Vector3 FacingNormal(Vector3 n, bool isRight)
    {
        Vector3 unit = n.normalized;
        Vector3 facing = isRight ? unit : -unit;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpHandBones.FacingNormal", LogSeconds,
                $"PumpHandBones.FacingNormal: n={n}, isRight={isRight}, returns {facing}");
        }

        return facing;
    }
}
