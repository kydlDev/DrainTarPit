# DrainTarPit

A hand pump with hoses to drain Valheim's tar pits. Build a pump, run an intake hose with a strainer into the tar and an outlet hose with a nozzle somewhere else, then work the lever: the tar level drops and the tar pours out of the nozzle. Only the liquid is removed - Tar items, meat or anything else lying in the pit stay where they are, so you can walk in and pick them up once it is drained.

Want the pumped tar to stay, fill your own pools or pump water? Install the add-on **WaterAndTarPools** (needs this mod).

## Pieces (Hammer > KY-Items)

| Piece | Cost | Notes |
|---|---|---|
| Hand pump | 10 Wood, 5 Iron, 4 Leather scraps, 5 Resin | Intake and outlet snap points, a lever and a place to stand |
| Intake strainer hose | 2 Iron, 2 Leather scraps, 2 Tar | The end that goes into the tar |
| Outlet nozzle hose | 2 Iron, 1 Leather scraps, 2 Tar | The tar comes out here |
| Hose (1 m) | 1 Leather scraps, 1 Tar | |
| Hose (2 m) | 2 Leather scraps, 2 Tar | |
| Hose elbow | 2 Leather scraps, 2 Tar | 90 degree bend |

Chain the hoses with their snap points. Tilt a held piece with **Alt + scroll** (pitch), **Alt + Ctrl + scroll** (roll) and **Backspace** to reset (keys configurable). Pieces only break when hit: no support, rain or fire damage.
On a gamepad hold LT + LB and press **X** (in place of Alt, pitch), **Y** (in place of Alt + Ctrl, roll) or **B** (reset); `[Building] TiltPad`, `RollPad`, `TiltResetPad`, `None` = off. Controller support is offered, but it has not been tested with a real controller yet (only with simulated button presses in the test lab).

## Using the pump

- **E** on the pump: step up to it. **E** again = one stroke. **Hold E** = keep pumping until you let go.
- **Shift + E**, Space or walking away: step off. Getting hit throws you off the pump.
- The hover text shows whether the intake and outlet chains are connected and why a stroke would fail.
- Each stroke costs a little stamina. The strainer does not have to be perfect: it works with tar around its tip and up to half a metre above the surface.
- Every stroke pulls 6 m³ of tar (strongest at the strainer, fading out over 4 m); the rest of the pit flows towards the hole faster while you pump.
- A drained pit slowly seeps back (60 minutes by default).
- See-through hoses show the tar moving through them; the stream, splashes and a short puddle appear where it comes out, with sounds. Everyone near the pump sees and hears it.
- Multiplayer: one player at a time on a pump, everyone else sees the lever and the pumping animation.

## Config

`BepInEx/config/com.kydldev.DrainTarPit.cfg` (changes are picked up while the game runs):

| Section | Settings |
|---|---|
| General | `Enable Mod` - switch the mod off while playing (built pieces stay); `Enable Building`, `Enable Drain` (the pumping itself), `Enable Effects`, `Enable World Hose Visuals`, `Enable Build Time Hose Visuals` |
| DebugLog | `Enable` - detailed log lines for bug reports |
| Building | `Enable` (tilting and the KY-Items pieces), `TiltKey`, `RollKey`, `TiltResetKey`, `TiltStep` |
| Effects | `Enable` (all effects and sounds), `SoundEffects` (all sounds of the mod), `EffectsVolume`, `ScratchSounds`, `TarSplashSound`, `TarSlugFlow` (tar visible in see-through hoses), `LiquidFlowSpeed`, `NozzleFlowAmount`, `NozzlePuddle`, `NozzlePressure`, `NozzleFlowSeconds`, `PourSoundOffset` |
| Drain | `VolumePerStroke` (5 - 30 m³), `DrainRadius`, `StrainerSearchRadius`, `StrainerReach`, `MinTarDepth`, `MaxChainPieces`, `SnapTolerance`, `RefillMinutes` (10 - 120), `AutoReach` (step the player towards the lever so both hands reach the handle) |
| Build Time Hose Visuals | `Build Hose Style` (Solid / Transparent) and `Build Hose Opacity`: the look a hose gets when you build it |
| World Hose Visuals | `World Hose Style` (Default / Transparent / Solid) and `World Hose Opacity`: how every hose already in the world is shown |
| Recipe - Hand pump, Recipe - Intake strainer hose, Recipe - Outlet nozzle hose, Recipe - Hose (1 m), Recipe - Hose (2 m), Recipe - Hose elbow | The cost of each piece: `Crafting station`, `Station level`, `Amount`, `Resources` (admin only) |

Each recipe section has `Crafting station`, `Station level`, `Amount` and `Resources` (a list like `Wood:10, Stone:5`; an item name or its prefab name). Only an admin can change them; other players get the admin's values. Changes apply while the game runs, to the open build menu too. The costs in the table above are the defaults.

`Enable Mod` and the section `Enable` switches can be changed while playing; the mod is active while `Enable Mod` is on and at least one of Building, Drain or Effects is on.

## Requirements

KydlCore 1.3.0 or newer (the F6 hub, the shared UI and the version check) and BepInEx. **Everyone on the server needs the mod, with the same version (the network check compares major, minor and patch).** English is built in; to translate it, see Translation below.

## Known limits

- The pour at the nozzle (stream, splashes, puddle) is shown to every player who has the pump loaded, but only while someone is pumping.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev

## Translation

DrainTarPit writes `config/DrainTarPit/translation/English.json` the first time the game starts (KydlCore 1.3.0). It lists the in-game texts and the settings page texts (section names, setting names and descriptions; the `.cfg` file itself stays English). To play it in your language, copy that file to `German.json`, `French.json` or the name of your language, and translate the right-hand side of each line. A line you leave out stays English. KydlCore's page has the list of language names.
