// PieceRegistrar.cs - Piece Registrar

using System;
using System.Collections;
using System.Collections.Generic;
using DrainTarPit.Core;
using DrainTarPit.Pump;
using DrainTarPit.Visuals;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using UnityEngine;

namespace DrainTarPit.Building;

/// Registers every bundle prefab as a Hammer > Misc piece and refreshes the icons once a world is loaded.
internal static class PieceRegistrar
{
    private const int HoseTar = 2;
    private const int PumpResin = 5;
    private const int PumpIron = 5;

    private const int HoseLeather = 2;
    private const int PumpWood = 10;

    private const int HoseEndIron = 2;
    private const int PumpLeather = 4;

    internal const int ExpectedPieces = 6;
    private static readonly List<GameObject> IconPrefabs = new();

    /// Prefab names of the pieces added to the Hammer (read by Testing/InGameTests); ExpectedPieces = the Register
    /// calls below.
    internal static readonly List<string> Registered = new();

    private static bool _registered;

    internal static void RegisterAll()
    {
        if (_registered)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PieceRegistrar.RegisterAll: returns (line 32) - when _registered: _registered={_registered}");
            }

            return;
        } // WhenVanillaAvailable runs again on every later ObjectDB copy; the contributions stay registered

        _registered = true;
        try
        {
            // asset names inside the bundle are lowercase paths
            Register("assets/prefabs/dtp_pump_manual.prefab", "dtp_piece_pump", "Recipe - Hand pump",
                true,
                new[]
                {
                    Req("Wood", PumpWood), Req("Iron", PumpIron), Req("LeatherScraps", PumpLeather), Req("Resi" +
                        "n", PumpResin)
                });

            Register("assets/prefabs/dtp_hose_intakestrainer.prefab", "dtp_piece_strainer",
                "Recipe - Intake strainer hose", false,
                new[] { Req("Iron", HoseEndIron), Req("LeatherScraps", HoseLeather), Req("Tar", HoseTar) });
            Register("assets/prefabs/dtp_hose_outletnozzle.prefab", "dtp_piece_nozzle", "Recipe - Outlet nozzle hose",
                false,
                new[] { Req("Iron", HoseEndIron), Req("LeatherScraps", 1), Req("Tar", HoseTar) });
            Register("assets/prefabs/dtp_hose_straight_1m.prefab", "dtp_piece_hose1", "Recipe - Hose (1 m)", false,
                new[] { Req("LeatherScraps", 1), Req("Tar", 1) });
            Register("assets/prefabs/dtp_hose_straight_2m.prefab", "dtp_piece_hose2", "Recipe - Hose (2 m)", false,
                new[] { Req("LeatherScraps", HoseLeather), Req("Tar", HoseTar) });
            Register("assets/prefabs/dtp_hose_elbow90.prefab", "dtp_piece_elbow", "Recipe - Hose elbow", false,
                new[] { Req("LeatherScraps", HoseLeather), Req("Tar", HoseTar) });
        }
        catch (Exception e)
        {
            ModLog.Error("RegisterAll failed: " + e);
        }

        // the recipe settings were bound after the plugin's own registration: their texts join the translation table
        int texts = KyConfigText.Register(Plugin.Instance.Config);
        ModLog.Verbose("PieceRegistrar.RegisterAll: " + texts + " config text(s) registered");
        ModLog.Check("PieceRegistrar: pieces registered", Registered.Count, ExpectedPieces, 0, "");
        if (!PieceSetup.Headless)
        {
            Plugin.Instance.RunCoroutine(RefreshIcons()); // no icons on a dedicated server
        }
    }

    private static IEnumerator RefreshIcons()
    {
        while (ZNetScene.instance == null || Player.m_localPlayer == null)
        {
            yield return null;
        }

        yield return new WaitForSeconds(3f);
        foreach (GameObject prefab in IconPrefabs)
        {
            Sprite sprite = PieceSetup.RenderIcon(prefab);
            Piece piece = prefab.GetComponent<Piece>();
            if (sprite != null && piece != null)
            {
                piece.m_icon = sprite;
            }

            yield return null;
        }

        ModLog.Info($"Icons refreshed ({IconPrefabs.Count} piece icon(s)).");
    }

    private static KyResource Req(string item, int amount)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceRegistrar.Req(item={item}, amount={amount})");
        }

        return new KyResource(item, amount);
    }

    private static void Register(string assetPath, string key, string section, bool isPump,
        KyResource[] reqs)
    {
        try
        {
            GameObject prefab = Plugin.Bundle.LoadAsset<GameObject>(assetPath);
            if (prefab == null)
            {
                ModLog.Error("Missing in bundle: " + assetPath);
                return;
            }

            MaterialFixer.Apply(prefab);
            MaterialFixer.MakeHosesClear(prefab);
            PieceSetup.Prepare(prefab);
            if (isPump && prefab.GetComponent<PumpController>() == null)
            {
                prefab.AddComponent<PumpController>();
            }

            Piece piece = prefab.GetComponent<Piece>();
            if (piece.m_icon == null)
            {
                piece.m_icon = PieceSetup.Placeholder(); // real icon rendered later (RefreshIcons)
            }

            IconPrefabs.Add(prefab);

            piece.m_name = Loc.Token(key);
            piece.m_description = Loc.Token(key + "_desc") + PieceTilt.HelpText();
            // KydlCore 1.2.0 puts the piece into the Hammer's KY-Items category (T-66: the user's own build menu
            // category), adds the prefab to the game and fills the requirements
            var contribution = new KyContribution
            {
                Id = "draintarpit:" + key,
                ModGuid = Plugin.ModGuid,
                DisplayName = Loc.Token(key),
                Prefab = prefab,
                Kind = KyKind.Piece,
                Recipe = new KyRecipe { Resources = reqs },
                RegisterInGame = true
            };
            // KydlCore 1.3.0: the recipe (station, level, amount, ingredients) is a setting the server decides; the
            // values above are its defaults
            bool recipeBound = KyRecipeConfig.Bind(Plugin.Instance.Config, ModSync.Sync, contribution, section);
            ModLog.Verbose("PieceRegistrar.Register: recipe of " + key + " is a setting: " + recipeBound);
            KyResult added = KyItems.Contribute(contribution);
            if (!added.Accepted)
            {
                ModLog.Warn("KyItems did not accept piece " + prefab.name + ": " + added.Reason);
                return;
            }

            Registered.Add(prefab.name);
            ModLog.Info("Registered piece " + prefab.name + " (" + Registered.Count + " of " + ExpectedPieces + ")");
        }
        catch (Exception e)
        {
            ModLog.Error("Failed to register '" + assetPath + "': " + e);
        }
    }
}
