// ModSettings.cs - All settings in one place. T-068 (user, config review 2026-10-21): what a player may ...

using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit;

/// <summary>
///     All settings in one place. T-068 (user, config review 2026-10-21): what a player may change is a BepInEx config
///     entry (bound once from Plugin.Awake); everything else is a Tunable with the value the user chose: not in the
///     config file, changeable at runtime only from the user's own KydlTools mod. Split over partial files:
///     ModSettingsDrain ([Drain]), ModSettingsPump ([Pump]), ModSettingsHose (the two hose categories). T-069: the
///     water / pool settings are in the WaterAndTarPools mod's config; it sets the water Tunables below (AllowWater,
///     MinWaterDepth, ...).
/// </summary>
internal static partial class ModSettings
{
    private const float MaxNozzleOffset = 0.5f;
    private const float DefaultNozzleFlowSeconds = 0.45f;
    private const float DefaultNozzlePressure = 4.5f;
    private const float DefaultFlowSpeed = 3.5f;
    private const float DefaultEffectsVolume = 0.6f;
    private const float DefaultTiltStep = 45f;
    private const int SectionKeyPair = 2;

    // --- fixed values (Tunables): not in the config file, KydlTools can change them for testing
    // --------------------------------------------
    internal static readonly Tunable<string> TestOutDir = new("DebugLog", "TestOutDir", "",
        "Folder where the console tests (dtp ptest ...) write their report DrainTarPit.PoolTests.txt. Empty = the " +
        "BepInEx config folder.");

    internal static readonly Tunable<string> ShaderName = new("Visuals", "ShaderName", "Custom/Piece",
        "Valheim shader the pump / hose materials are swapped to; falls back to Custom/Piece, then Standard.");

    internal static readonly Tunable<bool> UseMaskMap = new("Visuals", "UseMaskMap", true,
        "Use the packed mask textures for metallic / smoothness (off = scalar values).");

    internal static readonly Tunable<float> AlbedoBrightness = new("Visuals", "AlbedoBrightness", 1.5f, 0.1f, 4f,
        "Brightens the colour textures of all pump / hose pieces (gamma lift). Read when the pieces are prepared " +
        "(game start).");

    internal static readonly Tunable<float> PieceHealth = new("Building", "PieceHealth", 400f, 1f, 100000f,
        "Health of the hoses, strainer, nozzle and pool sign; the pump has twice this. Structural support is not " +
        "changed.");

    internal static readonly Tunable<float> SoundTailSeconds = new("Effects", "SoundTailSeconds", 0.3f, 0f, 5f,
        "The lever sound (pump_up) is faded out this many seconds after its loudest moment.");

    internal static readonly Tunable<bool> DrySound = new("Effects", "DrySound", true,
        "Pump sounds go to the game's Effects mixer group (no outdoor reverb), with the game's sound-effects volume.");

    internal static readonly Tunable<bool> PumpDroplets = new("Effects", "PumpDroplets", false,
        "Puff of droplets at the pump's outlet on every stroke.");

    internal static readonly Tunable<bool> SyncPour = new("Effects", "SyncPour", true,
        "Stream, splashes, puddle, pour sound and deposit happen when the slug of that stroke reaches the nozzle.");

    internal static readonly Tunable<float> TarSlugLength = new("Effects", "TarSlugLength", 2f, 0.1f, 10f,
        "Length (m) of the liquid slug in the hoses.");

    internal static readonly Tunable<float> PitFlowBoost = new("Drain", "PitFlowBoost", 9f, 0f, 50f,
        "While a pit is pumped its tar flows towards the hole faster: multiplies the pit's viscosity value (9 = " +
        "about 3x faster).");

    internal static readonly Tunable<float> PitFlowBoostSeconds = new("Drain", "PitFlowBoostSeconds", 20f, 0f, 300f,
        "How long (s) after the last stroke a pit keeps PitFlowBoost.");

    // T-069: set by WaterAndTarPools from its config (without that mod: no water pumping, AllowWater stays off)
    internal static readonly Tunable<bool> AllowWater = new Tunable<bool>("Pools", "AllowWater", false,
            "Strainers built in water pump water (sea / lake / a pump pool). On while WaterAndTarPools is installed.")
        .SetFromConfigOf("WaterAndTarPools");

    internal static readonly Tunable<float> MinWaterDepth = new Tunable<float>("Pools", "MinWaterDepth", 0.3f, 0f, 5f,
            "Minimum water depth (m) at the strainer tip for it to count as 'in water' (WaterAndTarPools config).")
        .SetFromConfigOf("WaterAndTarPools");

    internal static readonly Tunable<bool> WaterSplashSound = new Tunable<bool>("Effects", "WaterSplashSound", true,
            "Water splash where the pumped water comes down (WaterAndTarPools config).")
        .SetFromConfigOf("WaterAndTarPools");

    internal static readonly Tunable<float> WaterSplashVolume = new Tunable<float>("Effects", "WaterSplashVolume", 0.6f,
        0f, 2f,
        "Volume of the water splash (WaterAndTarPools config).").SetFromConfigOf("WaterAndTarPools");

    internal static readonly Tunable<float> WaterSplashOffset = new("Effects", "WaterSplashOffset", -0.3f, -2f, 2f,
        "Seconds added to the moment the water splash plays (negative = earlier).");

    internal static readonly Tunable<bool> WaterSlugFlow = new Tunable<bool>("Effects", "WaterSlugFlow", true,
            "Slug of water travelling through see-through hoses (WaterAndTarPools config).")
        .SetFromConfigOf("WaterAndTarPools");

    // [General] / [DebugLog]
    internal static ConfigEntry<bool> EnableMod { get; private set; }
    internal static ConfigEntry<bool> DebugLog { get; private set; }

    // [World Hose Visuals] / [Build Time Hose Visuals] (ModSettingsHose)
    internal static ConfigEntry<bool> WorldHoseEnable { get; set; }
    internal static ConfigEntry<bool> BuildHoseEnable { get; set; }
    internal static ConfigEntry<WorldHoseStyleOption> WorldHoseStyle { get; set; }
    internal static ConfigEntry<float> WorldHoseOpacity { get; set; }
    internal static ConfigEntry<HoseStyleOption> BuildHoseStyle { get; set; }
    internal static ConfigEntry<float> BuildHoseOpacity { get; set; }

    // [Building]
    internal static ConfigEntry<bool> BuildingEnable { get; private set; }
    internal static KyKey TiltKey { get; private set; }
    internal static KyKey RollKey { get; private set; }
    internal static KyKey TiltResetKey { get; private set; }

    /// Gamepad combos (KydlCore D-177) for the three keys above. "None" = off.
    internal static KyPadCombo TiltPad { get; private set; }

    internal static KyPadCombo RollPad { get; private set; }
    internal static KyPadCombo TiltResetPad { get; private set; }

    internal static ConfigEntry<float> TiltStep { get; private set; }

    // [Effects]
    internal static ConfigEntry<bool> EffectsEnable { get; private set; }
    internal static ConfigEntry<bool> SoundEffects { get; private set; }
    internal static ConfigEntry<float> EffectsVolume { get; private set; }
    internal static ConfigEntry<bool> ScratchSounds { get; private set; }
    internal static ConfigEntry<bool> TarSplashSound { get; private set; }
    internal static ConfigEntry<bool> TarSlugFlow { get; private set; }
    internal static ConfigEntry<float> LiquidFlowSpeed { get; private set; }
    internal static ConfigEntry<float> NozzleFlowAmount { get; private set; }
    internal static ConfigEntry<bool> NozzlePuddle { get; private set; }
    internal static ConfigEntry<float> NozzlePressure { get; private set; }
    internal static ConfigEntry<float> NozzleFlowSeconds { get; private set; }
    internal static ConfigEntry<float> PourSoundOffset { get; private set; }

    // [Drain] (ModSettingsDrain)
    internal static ConfigEntry<bool> DrainEnable { get; private set; }
    internal static ConfigEntry<float> VolumePerStroke { get; private set; }
    internal static ConfigEntry<float> DrainRadius { get; private set; }
    internal static ConfigEntry<float> StrainerSearchRadius { get; private set; }
    internal static ConfigEntry<float> StrainerReach { get; private set; }
    internal static ConfigEntry<float> MinTarDepth { get; private set; }
    internal static ConfigEntry<int> MaxChainPieces { get; private set; }
    internal static ConfigEntry<float> SnapTolerance { get; private set; }
    internal static ConfigEntry<float> RefillMinutes { get; private set; }

    // [Drain] AutoReach (ModSettingsPump; the other pump values are Tunables)
    internal static ConfigEntry<bool> AutoReach { get; private set; }

    /// Is the mod switched on ([General] Enable Mod)? Off = inert: no pumping, no effects, no menus; built pieces stay
    /// in the world.
    internal static bool On => EnableMod == null || EnableMod.Value;

    /// Each functionality below is on when the mod is on AND its own [Section] Enable is on.
    internal static bool BuildingOn => On && (BuildingEnable == null || BuildingEnable.Value);

    internal static bool EffectsOn => On && (EffectsEnable == null || EffectsEnable.Value);
    internal static bool DrainOn => On && (DrainEnable == null || DrainEnable.Value);

    /// Hose looks: with the section switched off the defaults apply (World: every hose shows the look it was built
    /// with; Build: solid).
    internal static WorldHoseStyleOption EffWorldStyle => WorldHoseEnable == null || WorldHoseEnable.Value
        ? WorldHoseStyle.Value
        : WorldHoseStyleOption.Default;

    internal static HoseStyleOption EffBuildStyle => BuildHoseEnable == null || BuildHoseEnable.Value
        ? BuildHoseStyle.Value
        : (HoseStyleOption)BuildHoseStyle.DefaultValue;

    internal static float EffBuildOpacity => BuildHoseEnable == null || BuildHoseEnable.Value
        ? BuildHoseOpacity.Value
        : (float)BuildHoseOpacity.DefaultValue;

    /// The value the player had in an entry that moved (still in the file as an orphan before DropRemoved deletes it):
    /// the first of the given (section, key, section, key, ...) pairs that holds a bool; true when there is none.
    internal static bool Old(ConfigFile c, params string[] sectionAndKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.Old(c={c})");
        }

        // OrphanedEntries is not a public member of every BepInEx 5 build (ConfigTools.DropRemoved reaches it the same
        // way)
        PropertyInfo orphans = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries");
        IDictionary dict = orphans != null ? orphans.GetValue(c, null) as IDictionary : null;
        for (int i = 0; dict != null && i + 1 < sectionAndKey.Length; i += SectionKeyPair)
        {
            var def = new ConfigDefinition(sectionAndKey[i], sectionAndKey[i + 1]);
            bool b;
            if (dict.Contains(def) && bool.TryParse((dict[def] as string ?? "").Trim(), out b))
            {
                {
                    bool oldResult = b;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"ModSettings.Old: returns {oldResult} (line 129)");
                    }

                    return oldResult;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModSettings.Old: returns true (line 133) - inputs (c={c})");
            }

            return true;
        }
    }

    internal static void Bind(ConfigFile c)
    {
        string[]
            savedLines =
                ModSettingsCommaFix
                    .Capture(c); // before the first Bind: each Bind saves the file with what BepInEx parsed
        EnableMod = c.Bind("General", "Enable Mod", Old(c, "General", "Enable mod", "General", "EnableAll"),
            ConfigOrder.First(
                "Switches the whole mod on / off while playing. Off: no pumping, no liquid moving, no sounds or " +
                "effects from this mod; pieces already built stay in the world and can still be built."));
        DebugLog = c.Bind("DebugLog", "Enable", false,
            "Writes detailed lines about everything the mod does to the BepInEx log (for bug reports). Leave off " +
            "while playing normally.");
        ModSettingsHose.Bind(c); // [World Hose Visuals] / [Build Time Hose Visuals]

        BindBuilding(c);
        BindEffects(c);

        BindDrain(c);
        BindPump(c);

        ModSettingsCommaFix.Apply(c, savedLines); // after every Bind: "3,5" typed by hand means 3.5, not 35
        DropRemoved(c);

        // hoses: a change (config manager, file reload) is applied live, see MaterialFixer.Tick
        ModSettingsHose.Hook();
        EnableMod.SettingChanged += (s, e) => ModLog.Info("Config: Enable Mod = " + EnableMod.Value +
                                                          (EnableMod.Value
                                                              ? ", the mod is on"
                                                              : ", the mod is inert (no pumping, effects or menus)"));
        ModLog.Verbose("Config: bound (Enable Mod " + EnableMod.Value + ", debug log " + DebugLog.Value + ")");
    }

    private static void BindBuilding(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindBuilding(c={c})");
        }

        BuildingEnable = c.Bind("General", "Enable Building", Old(c, "Building", "Enable"),
            "Tilting and rolling the held piece while building (the keys below). Off = pieces are placed flat, the " +
            "keys do nothing.");
        TiltKey = KyKey.Bind(c, "Building", "TiltKey", new KeyboardShortcut(KeyCode.LeftAlt),
            "Hold while scrolling to tilt the held piece up/down (pitch) instead of turning it (the gamepad has " +
            "TiltPad)").Context("placing");
        RollKey = KyKey.Bind(c, "Building", "RollKey", new KeyboardShortcut(KeyCode.LeftControl),
                "Hold together with TiltKey while scrolling to roll the piece around its own axis instead of " +
                "pitching it")
            .Context("placing");
        TiltResetKey = KyKey.Bind(c, "Building", "TiltResetKey", new KeyboardShortcut(KeyCode.Backspace),
            "Resets pitch and roll of the held piece to flat").Context("placing");
        TiltPad = KyPadCombo.Bind(c, "Building", "TiltPad", "JoyLTrigger+JoyLBumper+JoyButtonX",
            "Gamepad: hold LT + LB + X while you rotate the held piece to tilt it (pitch) instead of turning it " +
            "(same as TiltKey).");
        RollPad = KyPadCombo.Bind(c, "Building", "RollPad", "JoyLTrigger+JoyLBumper+JoyButtonY",
            "Gamepad: hold LT + LB + Y together with TiltPad to roll the piece instead of pitching it (same as " +
            "RollKey).");
        TiltResetPad = KyPadCombo.Bind(c, "Building", "TiltResetPad", "JoyLTrigger+JoyLBumper+JoyButtonB",
            "Gamepad: hold LT + LB and press B to reset pitch and roll to flat (same as TiltResetKey).");
        TiltStep = c.Bind("Building", "TiltStep", DefaultTiltStep,
            new ConfigDescription("Degrees per scroll step for pitch/roll.", new AcceptableValueRange<float>(5f, 90f)));
    }

    private static void BindEffects(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.BindEffects(c={c})");
        }

        EffectsEnable = c.Bind("General", "Enable Effects", Old(c, "Effects", "Enable"),
            "Everything you see and hear when pumping: the sounds, the liquid slug in the hoses, the stream out of " +
            "the nozzle. Off = the pump works silently and nothing is shown.");
        SoundEffects = c.Bind("Effects", "SoundEffects", true,
            "All sounds of this mod (pump strokes, the liquid coming out of the nozzle). Off = the mod makes no " +
            "sound at all.");
        EffectsVolume = c.Bind("Effects", "EffectsVolume", DefaultEffectsVolume,
            new ConfigDescription("Volume of the pump sounds and of the tar coming out of the nozzle (0 = silent).",
                new AcceptableValueRange<float>(0f, 1f)));
        ScratchSounds = c.Bind("Effects", "ScratchSounds", true,
            "Pump stroke sound in three parts: a scratch while the piston rises, a scratch while it falls, and the " +
            "lever hit when it reaches the bottom. Off = only the lever hit.");
        TarSplashSound = c.Bind("Effects", "TarSplashSound", true,
            "Play the sound of tar pouring out of the nozzle. Off = tar pours silently.");
        TarSlugFlow = c.Bind("Effects", "TarSlugFlow", true,
            "Show a slug of tar travelling through the hoses on every pump stroke (strainer -> pump -> nozzle; " +
            "see-through hoses).");
        LiquidFlowSpeed = c.Bind("Effects", "LiquidFlowSpeed", DefaultFlowSpeed,
            new ConfigDescription("Speed (m/s) of the liquid slug through the hoses (tar and water).",
                new AcceptableValueRange<float>(0.5f, 10f)));
        NozzleFlowAmount = c.Bind("Effects", "NozzleFlowAmount", 1f,
            new ConfigDescription(
                "How much liquid visibly pours out of the nozzle on every stroke (a falling stream, splashes where " +
                "it lands and a puddle that fades). 0 = off, 1 = default, 4 = a lot. Shown to every player near the " +
                "pump.",
                new AcceptableValueRange<float>(0f, 4f)));
        NozzlePuddle = c.Bind("Effects", "NozzlePuddle", true,
            "Show a small puddle on the ground where the stream lands (it spreads and fades after a few seconds). " +
            "Off = just the stream and splashes.");
        NozzlePressure = c.Bind("Effects", "NozzlePressure", DefaultNozzlePressure,
            new ConfigDescription(
                "Speed (m/s) the liquid leaves the nozzle with. Higher = the stream shoots further away from the " +
                "nozzle before it falls (a nozzle pointing sideways throws it in an arc). 0.5 = it just drips out.",
                new AcceptableValueRange<float>(0.5f, 12f)));
        NozzleFlowSeconds = c.Bind("Effects", "NozzleFlowSeconds", DefaultNozzleFlowSeconds,
            new ConfigDescription(
                "How long (seconds) the stream keeps running after each press (a short, strong spurt that fades " +
                "out). Lower = it stops sooner after the last press.",
                new AcceptableValueRange<float>(0.1f, 3f)));
        PourSoundOffset = c.Bind("Effects", "PourSoundOffset", 0f,
            new ConfigDescription(
                "Fine tuning (seconds) of the pour sound against the stream at the nozzle. Negative = the sound " +
                "comes earlier, positive = later. Use it if your audio output has a delay (Bluetooth, large buffers).",
                new AcceptableValueRange<float>(-MaxNozzleOffset, 0.5f)));
    }

    /// Entries that are not bound any more (removed or fixed in code) are dropped from the file, so the file only lists
    /// what can be changed. Returns the number of dropped entries.
    private static int DropRemoved(ConfigFile c)
    {
        int dropped = 0;
        try
        {
            // the property is not public in every BepInEx build
            PropertyInfo orphans = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries");
            IDictionary dict = orphans != null ? orphans.GetValue(c, null) as IDictionary : null;
            if (dict != null)
            {
                dropped = dict.Count;
                dict.Clear();
            }

            c.Save();
            if (dropped > 0)
            {
                ModLog.Info("Config: " + dropped +
                            " entry(ies) that are no longer settings were removed from the file");
            }
        }
        catch (TargetInvocationException e)
        {
            ModLog.Warn("Config: old entries could not be removed: " + e.InnerException?.Message);
        }
        catch (IOException e)
        {
            ModLog.Warn("Config: the file could not be saved after removing old entries: " + e.Message);
        }

        return dropped;
    }
}

/// Entries of an enum config value show up as a drop-down menu in the config manager (and list their values in the .cfg
/// file).
internal enum HoseStyleOption
{
    Transparent,
    Solid
}

/// [World Hose Visuals] World Hose Style: Default = every hose shows the look it was built with; Transparent / Solid =
/// all hoses in the world, for now.
internal enum WorldHoseStyleOption
{
    Default,
    Transparent,
    Solid
}

/// Water pool look: Game = the game's own water shader with the saved / built-in look; the others = the mod's own pool
/// water shader (Unity, DTP/PoolWater, all procedural) with a preset material from the bundle.
internal enum WaterStyleOption
{
    Game,
    Tropical,
    Lake,
    Ashlands
}
