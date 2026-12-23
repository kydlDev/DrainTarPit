// PumpFxStream.Part2.cs - more members of PumpFxStream (class split: no class over 500 lines)

using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

internal static partial class PumpFxStream
{
    internal static void Droplets(Vector3 pos, Vector3 up, int count, float power)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.Droplets", LogSeconds,
                $"PumpFxStream.Droplets(pos={pos}, up={up}, count={count}, power={power})");
        }

        Material mat = PumpDropletMaterial.Get();
        if (mat == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Droplets:222", LogSeconds,
                    $"PumpFxStream.Droplets: returns (line 222) - inputs (pos={pos}, up={up}, count={count}, " +
                    $"power={power})");
            }

            return;
        }

        var go = new GameObject("DTP_fx");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(up);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = DropletSeconds;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(DropletSlowest * power, DropletFastest * power);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        main.startColor =
            new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.04f, 0.03f, 1f), new Color(0.2f, 0.14f, 0.07f, 1f));
        main.gravityModifier = DropletGravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = MaxDroplets;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = DropletAngle;
        shape.radius = DropletRadius;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();
    }
}
