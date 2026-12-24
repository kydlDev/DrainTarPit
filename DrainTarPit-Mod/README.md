# DrainTarPit

A hand pump with hoses to drain tar pits. Put the strainer in the tar, lead the nozzle somewhere else and work the lever: the level drops and the tar pours out. Only the liquid goes; Tar, meat and everything else in the pit stays, ready to pick up.

Want to keep the tar in pools of your own, or pump water? Add **WaterAndTarPools**.

## Pieces (Hammer > KY-Items)

| Piece | Cost |
|---|---|
| Hand pump | 10 Wood, 5 Iron, 4 Leather scraps, 5 Resin |
| Intake strainer hose | 2 Iron, 2 Leather scraps, 2 Tar |
| Outlet nozzle hose | 2 Iron, 1 Leather scraps, 2 Tar |
| Hose (1 m) | 1 Leather scraps, 1 Tar |
| Hose (2 m), Hose elbow | 2 Leather scraps, 2 Tar each |

Chain the hoses with their snap points. Tilt a piece you hold with **Alt + scroll**, roll it with **Alt + Ctrl + scroll**, reset it with **Backspace**. On a gamepad hold LT + LB and press X, Y or B (not tested with a real controller yet).

## Use the pump
- **E**: step up to the pump. **E** again: one stroke. **Hold E**: keep pumping.
- **Shift + E**, Space or walking away: step off. A hit throws you off as well.
- The hover text says whether both hoses are connected, or why a stroke would fail.
- A stroke pulls 6 m³ of tar and costs a little stamina. A drained pit fills again in about 60 minutes.
- See-through hoses show the tar moving. Everybody near the pump sees and hears it work; one player pumps at a time.

## Settings
Press **F6** and pick DrainTarPit, or edit `BepInEx/config/com.kydldev.DrainTarPit.cfg`. Changes apply while you play.

| Section | What you find there |
|---|---|
| General | Switches for the whole mod, building, draining, effects and the hose looks |
| Building | The tilt, roll and reset keys and buttons, and the tilt step |
| Drain | Volume per stroke, reach of the strainer, longest hose chain, minutes until a pit is full again |
| Effects | Volume, single sounds, flow in the hoses, stream and puddle at the nozzle |
| Hose visuals | Solid or transparent hoses: how you build them and how placed ones are shown |
| Recipe - (each piece) | Station, station level, amount and resources (admin only) |
| DebugLog | Detailed log lines for bug reports |

The FAQ on the mod page explains every setting and answers the how-to and troubleshooting questions.

## Multiplayer
Every player and the server need the mod and KydlCore, in exactly the same version.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev

## Translation

DrainTarPit writes `config/DrainTarPit/translation/English.json` the first time the game starts (KydlCore 1.3.0). It lists the in-game texts and the settings page texts (section names, setting names and descriptions; the `.cfg` file itself stays English). To play it in your language, copy that file to `German.json`, `French.json` or the name of your language, and translate the right-hand side of each line. A line you leave out stays English. KydlCore's page has the list of language names.
