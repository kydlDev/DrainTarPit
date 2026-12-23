# Changelog

## 2.0.3

### Changed
- The code that starts the mod, adds its F6 page and reads the settings of older versions comes from KydlCore 1.3.0 instead of an own copy. Nothing changes while you play.
- Needs KydlCore 1.3.0 or newer. KydlCore writes `config/DrainTarPit/translation/English.json` when the game starts; to translate the mod, copy it to `German.json`, `French.json` and so on and translate the right-hand side of each line.
- The tilt, roll and reset keys are KydlCore keys now: they only work while you place a piece (not in chat, menus or the console), and KydlCore tells you at world entry if one of them is also used by another mod in the same situation. The setting names stay; an old value such as `LeftAlt` still reads. A value that cannot be read now means no key (it used to fall back to the default).
- Controller: the tilt, roll and reset keys already have gamepad buttons (since 2.0.2); no new keys were added, so nothing needed a new controller path.
- Edits of the `.cfg` file while the game runs are read by KydlCore now instead of the mod's own copy of that code.
- Code quality pass: no class is longer than 500 lines any more, magic numbers are named, every method writes a debug line, and every message the mod shows comes from the translation table.
- The settings page (F6) shows every section name, setting name and description in your language too: they are in `English.json` next to the other texts, and the `.cfg` file itself stays English.
- Every caught error is written to the log with its exact error.
- The six pieces (hand pump, intake strainer hose, outlet nozzle hose, hose 1 m, hose 2 m, hose elbow) each have recipe settings on the F6 page: crafting station, station level, amount and resources (for example `Wood:10, Stone:5`). Changes apply to the open build menu without a restart. Default recipes are unchanged. Only an admin can change them; other players get the admin's values.
- Converting the HDRP textures of the pump and hoses to the game's shaders now runs in KydlCore (`KyMaterials.ConvertHdrp`) instead of the mod's own copy. The brightness and mask-map settings still work the same; the hose transparency styles stay in the mod.

### Testing
- Unit tests: 75 passed.
- Integration tests: 211 passed.
- TestLab tests (in game with DrakesTestLab): the full suite of 8 tests per run, run 3 times on the release build, all green.
- Visual tests: 1 (screenshots of the pieces / icons, looked at in the test run).
- F6 pictures test (TestLab): every settings page of the mod is opened and photographed in game, once on the release build, green; the pictures were looked at.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 100.0% of the mutants are caught by the tests.
- Static analysis (SonarQube): no Medium or High issues.

## 2.0.2

### New
- Gamepad support
  - Hold LT + LB and press X in place of Alt to tilt a held piece (`[Building] TiltPad`), Y in place of Alt + Ctrl to roll it (`RollPad`), B to reset the tilt (`TiltResetPad`).
  - All three are changeable, `None` = off. Controller support is offered, but it has not been tested with a real controller yet (only with simulated button presses in the test lab).

### Changed
- Needs KydlCore 1.2.0 or newer (the version check on joining a server comes from KydlCore, as before: only when both sides have the mod the versions must match).
- Debug log (`[DebugLog] Enable`): much more detailed. Every step says what it did and with which values, every early stop says why, and frequent lines are throttled so the log stays readable.

### Docs
- The FAQ has 13 questions (new: gamepad); the README lists the gamepad settings.

### Testing
- Unit tests: 70 passed.
- Integration tests: 192 passed.
- Property-based tests (FsCheck, included in the unit tests above): 3 property checks with generated inputs.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 100% of the mutants are caught by the tests.
- Performance benchmarks (BenchmarkDotNet): 5.
- Static analysis (SonarQube): no Medium or High issues.
- TestLab tests (in game with DrakesTestLab): the full suite of 5 tests per run, run 3 times in a row on the release build, all green (the release requirement).
- Visual tests: 1 (screenshots of icons and views, looked at in the test run).

## 2.0.1

- Changed: needs KydlCore 1.1.1 or newer (the KY hub shows every settings category of the mod as its own tab).
- Changed: all the **Enable** switches are now together in `[General]` and have new names: `Enable Mod` (was `EnableAll`) and `Enable Building`, `Enable Drain`, `Enable Effects`, `Enable World Hose Visuals`, `Enable Build Time Hose Visuals` (each was `Enable` in its own section). The values you had set are taken over; the old entries are removed from your config file.
- Changed: `Enable Mod` is now the first setting of `[General]`, in the F1 menu and in the F6 hub (your value is taken over).
- Changed: `AutoReach` moved from `[General]` to `[Drain]` (the value is taken over).

### Testing
- Unit tests: 70 passed. Integration tests: 187 passed.
- Property-based tests (FsCheck, included in the unit tests above): 4 property checks with generated inputs.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 100% of the mutants are caught by the tests.
- Performance benchmarks (BenchmarkDotNet): 5.
- Static analysis (SonarQube): no Medium or High issues.
- In game with DrakesTestLab: the full suite of 3 tests per run, run 3 times in a row on the release build, all green (the release requirement).

## 2.0.0

- Tested in game with the full TestLab suite (3 tests): 3 green runs in a row on 2026-11-05, plus the ecosystem run with all 12 KydlDev mods loaded together.
- The hoses, elbow, strainer and nozzle are learned (with the game's normal "new piece" message) once you have collected tar; the pump once you have collected iron ingots. Before that they are not in the build menu.
- Ported to the KydlDev layout (feature folders, Bootstrap/Configuration/Integrations folders, Harmony patches in one place, KydlCore feature registry). The mod is one feature, `DrainTarPit`. Checked in game on 2026-11-04 (clean start and quit with all mods loaded, no errors from this mod).
- Network compatibility is now checked down to the patch version (was minor).
- Breaking: needs the KydlCore mod (hard dependency; the mod manager installs it). The shared UI code, the input lock, the log and the KY-Items build category now come from KydlCore instead of a copy inside this mod.
- All settings are on the **DrainTarPit > Settings** tab of the KY hub (F6), with the same controls as the config file.
- English only: the German texts were dropped.
- The pool menu and the pool sign texts live in WaterAndTarPools now.

## 1.0.0 - Initial release

- Hand pump, intake strainer hose, outlet nozzle hose, 1 m / 2 m hoses and a hose elbow (Hammer > KY-Items).
- Pump tar out of tar pits: single strokes or hold E to keep pumping, with full pumping animation (hands on the lever, the body bends with the stroke) seen by every player.
- Only the liquid is removed; items in the pit stay. Drained pits seep back over time.
- The tar travels visibly through see-through hoses and pours out of the nozzle with a stream, splashes, a puddle and sounds.
- Pieces can be tilted and rolled while building.
- Hose look per hose (solid / see-through) plus a world-wide override.
- `[General] EnableAll` switches the mod off while playing.
- English and German.
- Works with the add-on WaterAndTarPools (pools for the pumped tar, water pumping, water styles, pool signs).
