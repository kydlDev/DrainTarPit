// DtpCommands.cs - Dtp Commands

using System;
using System.Linq;
using System.Reflection;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using DrainTarPit.Pump;
using DrainTarPit.Visuals;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrainTarPit.Debug;

// Console helpers for the in-game load test (F5 console).
//   dtp_info - log bundle/shader/animator status dtp_spawn [prefab] - spawn a piece 3 m in front of you (default
//   DTP_Pump_Manual) dtp_anim active|pump|off - poke the nearest pump's animator
internal class DtpCommands : KyCommand
{
    private const double LogSeconds = 2d;

    public override string Name => "dtp";
    public override bool IsCheat => true; // only with devcommands enabled

    public override string Help =>
        "DrainTarPit test: dtp info | dtp spawn [prefab] | dtp anim <active|pump|off> | dtp pits | dtp clips | dtp " +
        "state | dtp hosecheck";

    public override void Run(string[] args)
    {
        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "info";
        ModLog.Verbose("DtpCommands.Run: sub-command " + sub + " (" + args.Length + " argument(s))");
        switch (sub)
        {
            case "info":
                Info();
                break;
            case "spawn":
                Spawn(args.Length > 1 ? args[1] : "DTP_Pump_Manual");
                break;
            case "anim":
                Anim(args.Length > 1 ? args[1].ToLowerInvariant() : "");
                break;
            case "pits":
                Pits();
                break;
            default:
                RunDiagnostics(sub, args);
                break;
        }
    }

    /// The diagnostics sub-commands (hosecheck, state, clips) and the unknown / WaterAndTarPools ones.
    private void RunDiagnostics(string sub, string[] args)
    {
        switch (sub)
        {
            case "hosecheck":
                Print(HoseCheck.Run());
                break;
            case "state":
                State();
                break;
            case "clips":
                Print(PlayerPumpAnimations.Describe(Player.m_localPlayer));
                break;
            default:
                Fallback(sub, args);
                break;
        }

        ModLog.Verbose("DtpCommands.RunDiagnostics: ran " + sub);
    }

    /// T-069: WaterAndTarPools adds its own sub-commands (ptest, meshdump, cleanpools). Expected outcome: that
    /// sub-command runs, or the help text (with the extra names) is printed.
    private void Fallback(string sub, string[] args)
    {
        if (PoolHooks.Commands.TryGetValue(sub, out Action<string[]> extra))
        {
            extra(args.Skip(1).ToArray());
            ModLog.Verbose("dtp " + sub + ": handled by WaterAndTarPools");
            return;
        }

        ModLog.Verbose("dtp " + sub + ": unknown, printing the help");
        Print(Help + (PoolHooks.Commands.Count > 0 ? " | " + string.Join(" | ", PoolHooks.Commands.Keys) : ""));
    }

    internal static void Print(string s)
    {
        Console.instance.Print(s);
        ModLog.Info(s);
    }

    private static void Info()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("DtpCommands.Info", LogSeconds, $"DtpCommands.Info: bundle loaded={Plugin.Bundle != null}");
        }

        Shader shader = MaterialFixer.ResolveShader();
        Print("Bundle: " + (Plugin.Bundle != null ? "loaded" : "NOT loaded") + ", shader: " +
              (shader != null ? shader.name : "none"));
        foreach (string n in new[]
                 {
                     "DTP_Pump_Manual", "DTP_Hose_Straight_1m", "DTP_Hose_Straight_2m", "DTP_Hose_Elbow90",
                     "DTP_Hose_IntakeStrainer", "DTP_Hose_OutletNozzle"
                 })
        {
            Print("  " + n + ": " + (ZNetScene.instance != null && ZNetScene.instance.GetPrefab(n) != null
                ? "in ZNetScene"
                : "MISSING"));
        }

        PumpController pump = Object.FindObjectsByType<PumpController>(FindObjectsSortMode.None).FirstOrDefault();
        Print("  pump animator: " + (pump != null ? pump.DescribeAnimator() : "(no pump in the world)"));
        foreach (string c in new[] { "pumpenter", "pumpidle", "pumppush", "pumppull", "pumpcycle", "pumpexit" })
        {
            Print("  player clip " + c + ": " + (PlayerPumpAnimations.Get(c) != null ? "ok" : "MISSING"));
        }
    }

    private static void Spawn(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.Spawn(name={name})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            Print("No local player.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"DtpCommands.Spawn: returns (line 60) - inputs (name={name})");
                }

                return;
            }
        }

        // bug #10: from the main menu there is no ZNetScene (was a NullReferenceException)
        if (ZNetScene.instance == null)
        {
            Print("No world loaded (no ZNetScene): spawn works only in a world.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"DtpCommands.Spawn: returns (line 62) - inputs (name={name})");
                }

                return;
            }
        }

        GameObject prefab = ZNetScene.instance.GetPrefab(name);
        if (prefab == null)
        {
            Print("Prefab not found: " + name);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"DtpCommands.Spawn: returns (line 64) - inputs (name={name})");
                }

                return;
            }
        }

        Vector3 pos = p.transform.position + p.transform.forward * 3f + Vector3.up * 0.5f;
        GameObject go = Object.Instantiate(prefab, pos, Quaternion.Euler(0f, p.transform.eulerAngles.y + 180f, 0f));
        Print(go != null && go.name.StartsWith(name)
            ? "Spawned " + name + " at " + pos.ToString("0.0")
            : "Spawn of " + name + " did not produce the expected object");
    }

    private static void Pits()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.Pits: {TarPits.All.Count} loaded tar pit(s)");
        }

        Player p = Player.m_localPlayer;
        if (p != null)
        {
            PrintPlayerLiquid(p);
        }

        if (TarPits.All.Count == 0)
        {
            Print("No loaded tar pits.");
        }

        foreach (LiquidVolume v in TarPits.All.Where(x => x != null).OrderBy(x =>
                     p != null ? Vector3.Distance(x.transform.position, p.transform.position) : 0f))
        {
            PrintPit(v, p);
        }
    }

    private static void PrintPlayerLiquid(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.PrintPlayerLiquid(p={p})");
        }

        Print("  player liquid: tarLevel=" + CharField(p, "m_tarLevel") + " waterLevel=" +
              CharField(p, "m_waterLevel") + " liquidLevel=" + CharField(p, "m_liquidLevel") +
              " cachedDepth=" + CharField(p, "m_cashedInLiquidDepth") + " y=" +
              p.transform.position.y.ToString("0.00"));
        Print("  " + TarPitTracking.PlayerLiquidLine());
    }

    private static void PrintPit(LiquidVolume v, Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.PrintPit(v={v}, p={p})");
        }

        ZNetView nv = TarPits.Nview(v);
        ZDO zdo = nv != null && nv.IsValid() ? nv.GetZDO() : null;
        float baseline = zdo != null ? ZdoKeys.Float(zdo, TarPits.VarBaseline, TarPits.VarBaselineOld) : 0f;
        string distance = p != null
            ? " (" + Vector3.Distance(v.transform.position, p.transform.position).ToString("0") + " m)"
            : "";
        string drained = baseline > 0f ? " of " + baseline.ToString("0.0") + " (drained before)" : "";
        Print("  " + v.name + " @ " + v.transform.position.ToString("0") + distance + ": " +
              TarPits.TotalVolume(v).ToString("0.0") + " m3" + drained);
        if (p != null)
        {
            Print("      " + TarPitDebug.DescribeAt(v, p.transform.position) + ", InTar=" + PlayerInTar(p));
        }
    }

    private static string CharField(Character c, string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.CharField(c={c}, name={name})");
        }

        FieldInfo f = AccessTools.Field(typeof(Character), name);
        object v = f != null ? f.GetValue(c) : null;
        {
            string charField = v != null ? v.ToString() : "?";
            if (v is float asFloat)
            {
                charField = asFloat.ToString("0.00");
            }

            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"DtpCommands.CharField: returns {charField} (line 94)");
            }

            return charField;
        }
    }

    // Character.InTar is not public
    private static string PlayerInTar(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.PlayerInTar(p={p})");
        }

        MethodInfo m = AccessTools.Method(typeof(Character), "InTar");
        {
            string playerInTar = m != null ? m.Invoke(p, null).ToString() : "?";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"DtpCommands.PlayerInTar: returns {playerInTar} (line 102)");
            }

            return playerInTar;
        }
    }

    private static void State()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.State: local player={Player.m_localPlayer != null}");
        }

        Player p = Player.m_localPlayer;
        PumpController pump = Object.FindObjectsByType<PumpController>(FindObjectsSortMode.None)
            .OrderBy(x => p != null ? Vector3.Distance(x.transform.position, p.transform.position) : 0f)
            .FirstOrDefault();
        Print(pump == null ? "No pump loaded." : "Pump state: " + pump.DescribeState());
    }

    private static void Anim(string what)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"DtpCommands.Anim(what={what})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            Print("No local player.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"DtpCommands.Anim: returns (line 117) - inputs (what={what})");
                }

                return;
            }
        }

        PumpController pump = Object.FindObjectsByType<PumpController>(FindObjectsSortMode.None)
            .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
        if (pump == null)
        {
            Print("No pump nearby.");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"DtpCommands.Anim: returns (line 119) - inputs (what={what})");
                }

                return;
            }
        }

        switch (what)
        {
            case "active":
                pump.SetActive(true);
                break;
            case "off":
                pump.SetActive(false);
                break;
            case "pump":
                pump.Stroke();
                break;
            default:
                Print("dtp anim <active|pump|off>");
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"DtpCommands.Anim: returns (line 125) - inputs (what={what})");
                }

                return;
        }

        Print("Pump: " + what);
    }
}
