// StreamLanding.cs - Where a pour stream comes down and how long after the start the first droplets arrive ...

using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

/// <summary>
///     Where a pour stream comes down and how long after the start the first droplets arrive (the splash sound plays
///     then).
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
internal readonly struct StreamLanding
{
    internal StreamLanding(Vector3 point, float fallSeconds)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"StreamLanding.StreamLanding(point={point}, fallSeconds={fallSeconds})");
        }

        Point = point;
        FallSeconds = fallSeconds;
    }

    internal Vector3 Point { get; }
    internal float FallSeconds { get; }
}
