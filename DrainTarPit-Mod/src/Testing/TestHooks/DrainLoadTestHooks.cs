// DrainLoadTestHooks.cs - TestLab hooks: the same tar pit drained again and again, does it get slower or leave things?

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using DrainTarPit.Drain;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrainTarPit.Testing;

/// <summary>
///     User 2026-12-23: "somebody can keep re-draining same pool over and over again". Drains one of the game's tar
///     pits with the mod's own drain and pour code, fills it up again when it is dry and compares the first with the
///     last strokes.
/// </summary>
internal static class DrainLoadTestHooks
{
    private const string PitPrefab = "TarLiquid";
    private const string OwnPrefix = "DTP_"; // every object the mod makes; animals that walk by are not counted
    private const float PitDistance = 20f;
    private const float PourHeight = 2f;
    private const float PourAside = 6f;
    private const float ReadySeconds = 15f;
    private const float FadeSeconds = 15f; // stream, splashes and puddle are gone by then
    private const float BigStroke = 30f;
    private const int Compared = 20; // strokes at the start and at the end that are compared
    private const double MicrosecondsPerSecond = 1000000d;
    private const int DryStrokesInARow = 2; // a pit that gives nothing right after a refill: stop
    private const float SettleSeconds = 2f;

    private static readonly List<double> Strokes = new();
    private static LiquidVolume _pit;
    private static bool _running;
    private static float _drained;
    private static int _refills;
    private static int _objectsBefore;
    private static int _objectsAfter;

    /// Starts the test. Expected outcome: "started ..."; drainload.done turns true when it is over.
    [TestHook("draintarpit.drainload.start")]
    private static string Begin(float volume)
    {
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(PitPrefab) : null;
        string result = "no world, no " + PitPrefab + " or already running";
        if (!_running && Player.m_localPlayer != null && prefab != null)
        {
            Vector3 at = Player.m_localPlayer.transform.position + Vector3.forward * PitDistance;
            at.y = ZoneSystem.instance.GetGroundHeight(at);
            _pit = Object.Instantiate(prefab, at, Quaternion.identity).GetComponentInChildren<LiquidVolume>();
            _running = true;
            _drained = 0f;
            _refills = 0;
            Strokes.Clear();
            Plugin.Instance.RunCoroutine(Run(volume));
            result = $"started: {volume} m3 from {_pit}";
        }

        ModLog.Info($"DrainLoad: {result}");
        return result;
    }

    /// Is the test over?
    [TestHook("draintarpit.drainload.done")]
    private static bool Done()
    {
        bool done = !_running && Strokes.Count > 0;
        ModLog.Verbose($"DrainLoad.Done: returns {done} ({Strokes.Count} stroke(s))");
        return done;
    }

    /// The numbers: strokes, refills, cost of the first and the last strokes, objects in the world.
    [TestHook("draintarpit.drainload.result")]
    private static string Result()
    {
        string result = $"drained {Number(_drained)} m3 in {Strokes.Count} stroke(s), pit filled again {_refills} " +
                        $"time(s); us per stroke first {Number(Mean(0))}, last " +
                        $"{Number(Mean(Strokes.Count - Compared))}; objects before {_objectsBefore}, after " +
                        $"{_objectsAfter}";
        ModLog.Info("DrainLoad result: " + result);
        return result;
    }

    /// Cost of one of the last strokes in microseconds.
    [TestHook("draintarpit.drainload.lastMicroseconds")]
    private static int LastMicroseconds()
    {
        int last = (int)Mean(Strokes.Count - Compared);
        ModLog.Info($"DrainLoad: one of the last strokes costs {last} us");
        return last;
    }

    /// Objects that are in the world now and were not before the first stroke.
    [TestHook("draintarpit.drainload.leftOver")]
    private static int LeftOver()
    {
        int left = _objectsAfter - _objectsBefore;
        ModLog.Info($"DrainLoad: {left} object(s) more than before the first stroke");
        return left;
    }

    /// Takes the pit of the test out of the world again.
    [TestHook("draintarpit.drainload.clear")]
    private static string Clear()
    {
        bool there = _pit != null;
        if (there)
        {
            ZNetScene.instance.Destroy(_pit.GetComponentInParent<ZNetView>().gameObject);
        }

        _pit = null;
        string result = there ? "cleared the pit" : "cleared nothing: no pit";
        ModLog.Info("DrainLoad: " + result);
        return result;
    }

    private static IEnumerator Run(float volume)
    {
        float until = Time.time + ReadySeconds;
        while (Time.time < until && !(TarPits.HeightsReady(_pit) && TarPits.TotalVolume(_pit) > BigStroke))
        {
            yield return null;
        }

        List<float> full = CopyDepths();
        yield return new WaitForSeconds(SettleSeconds);
        _objectsBefore = OwnObjects();
        Vector3 centre = _pit.transform.position;
        float radius = ModSettings.DrainRadius.Value;
        int dry = 0;
        while (_drained < volume && dry < DryStrokesInARow)
        {
            var clock = Stopwatch.StartNew();
            float removed = TarPitDrain.DrainLocal(_pit, centre, radius, BigStroke);
            PumpFx.Pour(centre + new Vector3(PourAside, PourHeight, 0f), Vector3.down, removed);
            Strokes.Add(clock.Elapsed.TotalSeconds * MicrosecondsPerSecond);
            _drained += removed;
            dry = removed < 1f ? dry + 1 : 0;
            if (removed < 1f)
            {
                Fill(full);
            }

            yield return new WaitForSeconds(0.2f);
        }

        yield return new WaitForSeconds(FadeSeconds);
        _objectsAfter = OwnObjects();
        _running = false;
        ModLog.Info($"DrainLoad: over, {_drained} m3, {Strokes.Count} stroke(s), dry in a row {dry}");
    }

    private static int OwnObjects()
    {
        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        int own = all.Count(t => t.name.StartsWith(OwnPrefix, StringComparison.Ordinal));
        ModLog.Info($"DrainLoad: {own} object(s) of the mod, {all.Length} in the world");
        return own;
    }

    private static List<float> CopyDepths()
    {
        List<float> copy;
        using (TarPits.Hold(_pit))
        {
            copy = new List<float>(TarPits.Depths(_pit));
        }

        ModLog.Verbose($"DrainLoad.CopyDepths: returns {copy.Count} cell(s), {TarPits.TotalVolume(_pit)} m3");
        return copy;
    }

    /// The pit is as full as at the start again: what the refill does over 10 to 120 minutes.
    private static void Fill(List<float> full)
    {
        using (TarPits.Hold(_pit))
        {
            List<float> depths = TarPits.Depths(_pit);
            for (int i = 0; i < depths.Count; i++)
            {
                depths[i] = full[i];
            }
        }

        TarPits.FDirty.SetValue(_pit, true);
        _refills++;
        ModLog.Verbose($"DrainLoad.Fill: refill {_refills}, {TarPits.TotalVolume(_pit)} m3");
    }

    /// Mean cost of up to 20 strokes from this one on.
    private static double Mean(int from)
    {
        double sum = 0d;
        int start = Mathf.Max(0, from);
        int end = Mathf.Min(Strokes.Count, start + Compared);
        for (int i = start; i < end; i++)
        {
            sum += Strokes[i];
        }

        double mean = end > start ? sum / (end - start) : 0d;
        ModLog.Verbose($"DrainLoad.Mean: returns {mean} (strokes {start} to {end})");
        return mean;
    }

    private static string Number(double value)
    {
        string number = value.ToString("0.0", CultureInfo.InvariantCulture);
        ModLog.Verbose($"DrainLoad.Number: returns {number}");
        return number;
    }
}
