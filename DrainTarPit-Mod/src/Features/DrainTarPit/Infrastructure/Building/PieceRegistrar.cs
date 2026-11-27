using System.Collections.Generic;
using DrainTarPit.Pump;
using DrainTarPit.Visuals;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using UnityEngine;
using DrainTarPit.Core;

namespace DrainTarPit.Building;

/// Registers every bundle prefab as a Hammer > Misc piece and refreshes the icons once a world is loaded.
internal static class PieceRegistrar
{
    static readonly List<GameObject> IconPrefabs = new();
    /// Prefab names of the pieces added to the Hammer (read by Testing/InGameTests); ExpectedPieces = the Register calls below.
    internal static readonly List<string> Registered = new();
    internal const int ExpectedPieces = 6;
    static bool _registered;

    public static void RegisterAll()
    {
        if (_registered) { if (RuleLog.IsOn()) ModLog.Verbose($"PieceRegistrar.RegisterAll: returns (line 22) - when _registered: _registered={(_registered)}"); return; }     // WhenVanillaAvailable runs again on every later ObjectDB copy; the contributions stay registered
        _registered = true;
        try
        {
            // asset names inside the bundle are lowercase paths
            Register("assets/prefabs/dtp_pump_manual.prefab", "dtp_piece_pump",
                true, new[] { Req("Wood", 10), Req("Iron", 5), Req("LeatherScraps", 4), Req("Resin", 5) });

            Register("assets/prefabs/dtp_hose_intakestrainer.prefab", "dtp_piece_strainer", false, new[] { Req("Iron", 2), Req("LeatherScraps", 2), Req("Tar", 2) });
            Register("assets/prefabs/dtp_hose_outletnozzle.prefab", "dtp_piece_nozzle", false, new[] { Req("Iron", 2), Req("LeatherScraps", 1), Req("Tar", 2) });
            Register("assets/prefabs/dtp_hose_straight_1m.prefab", "dtp_piece_hose1", false, new[] { Req("LeatherScraps", 1), Req("Tar", 1) });
            Register("assets/prefabs/dtp_hose_straight_2m.prefab", "dtp_piece_hose2", false, new[] { Req("LeatherScraps", 2), Req("Tar", 2) });
            Register("assets/prefabs/dtp_hose_elbow90.prefab", "dtp_piece_elbow", false, new[] { Req("LeatherScraps", 2), Req("Tar", 2) });
        }
        catch (System.Exception e) { ModLog.Error("RegisterAll failed: " + e); }
        ModLog.Check("PieceRegistrar: pieces registered", Registered.Count, ExpectedPieces, 0, "");
        if (!PieceSetup.Headless) Plugin.Instance.RunCoroutine(RefreshIcons());     // no icons on a dedicated server
    }

    static System.Collections.IEnumerator RefreshIcons()
    {
        while (ZNetScene.instance == null || Player.m_localPlayer == null) yield return null;
        yield return new WaitForSeconds(3f);
        foreach (var prefab in IconPrefabs)
        {
            var sprite = PieceSetup.RenderIcon(prefab);
            var piece = prefab.GetComponent<Piece>();
            if (sprite != null && piece != null) piece.m_icon = sprite;
            yield return null;
        }
        ModLog.Info($"Icons refreshed ({IconPrefabs.Count} piece icon(s)).");
    }

    static KyResource Req(string item, int amount) { return new KyResource(item, amount); }

    static void Register(string assetPath, string key, bool isPump, KyResource[] reqs)
    {
        try
        {
            var prefab = Plugin.Bundle.LoadAsset<GameObject>(assetPath);
            if (prefab == null) { ModLog.Error("Missing in bundle: " + assetPath); return; }

            MaterialFixer.Apply(prefab);
            MaterialFixer.MakeHosesClear(prefab);
            PieceSetup.Prepare(prefab);
            if (isPump && prefab.GetComponent<PumpController>() == null) prefab.AddComponent<PumpController>();

            var piece = prefab.GetComponent<Piece>();
            if (piece.m_icon == null) piece.m_icon = PieceSetup.Placeholder();   // real icon rendered later (RefreshIcons)
            IconPrefabs.Add(prefab);

            piece.m_name = Loc.Token(key);
            piece.m_description = Loc.Token(key + "_desc") + PieceTilt.HelpText();
            // KydlCore 1.2.0 puts the piece into the Hammer's KY-Items category (T-66: the user's own build menu category), adds the prefab to the game and fills the requirements
            KyResult added = KyItems.Contribute(new KyContribution
            {
                Id = "draintarpit:" + key,
                ModGuid = Plugin.ModGuid,
                DisplayName = Loc.Token(key),
                Prefab = prefab,
                Kind = KyKind.Piece,
                Recipe = new KyRecipe { Resources = reqs },
                RegisterInGame = true,
            });
            if (!added.Accepted) { ModLog.Warn("KyItems did not accept piece " + prefab.name + ": " + added.Reason); return; }
            Registered.Add(prefab.name);
            ModLog.Info("Registered piece " + prefab.name + " (" + Registered.Count + " of " + ExpectedPieces + ")");
        }
        catch (System.Exception e) { ModLog.Error("Failed to register '" + assetPath + "': " + e); }
    }
}
