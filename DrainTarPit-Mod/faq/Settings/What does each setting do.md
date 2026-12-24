What does each setting do?

Press **F6** to change them in the game. The names below are the ones in the config file.

**Build Time Hose Visuals**

| Setting | Default | What it does |
|---|---|---|
| Build Hose Style | Solid | Style of a hose at the moment you build it: Transparent (the tar / water can be seen moving through it) or Solid. Stored on that hose for good. A change only affects hoses built from then on; hoses already built keep the style they were built with. |
| Build Hose Opacity | 0.45 | Opacity of a hose built with Build Hose Style = Transparent (0 = invisible, 1 = solid). Stored on that hose for good; a change only affects hoses built from then on. |

**Building**

| Setting | Default | What it does |
|---|---|---|
| TiltKey | LeftAlt | Hold while scrolling to tilt the held piece up/down (pitch) instead of turning it (the gamepad has TiltPad). |
| RollKey | LeftControl | Hold together with TiltKey while scrolling to roll the piece around its own axis instead of pitching it. |
| TiltResetKey | Backspace | Resets pitch and roll of the held piece to flat. |
| TiltPad | LT + LB + X | Gamepad: hold LT + LB + X while you rotate the held piece to tilt it (pitch) instead of turning it (same as TiltKey). on a gamepad: hold the first buttons and press the last one (game button names joined with '+', default LT + LB + X). None = no gamepad combo. Controller support has not been tested with a real controller. |
| RollPad | LT + LB + Y | Gamepad: hold LT + LB + Y together with TiltPad to roll the piece instead of pitching it (same as RollKey). on a gamepad: hold the first buttons and press the last one (game button names joined with '+', default LT + LB + Y). None = no gamepad combo. Controller support has not been tested with a real controller. |
| TiltResetPad | LT + LB + B | Gamepad: hold LT + LB and press B to reset pitch and roll to flat (same as TiltResetKey). on a gamepad: hold the first buttons and press the last one (game button names joined with '+', default LT + LB + B). None = no gamepad combo. Controller support has not been tested with a real controller. |
| TiltStep | 45 | Degrees per scroll step for pitch/roll (5 to 90). |

**DebugLog**

| Setting | Default | What it does |
|---|---|---|
| Enable | false | Writes detailed lines about everything the mod does to the BepInEx log (for bug reports). Leave off while playing normally. |

**Drain**

| Setting | Default | What it does |
|---|---|---|
| VolumePerStroke | 6 | Cubic meters of liquid moved per pump stroke (5 to 30). |
| DrainRadius | 4 | Meters around the strainer that tar is pulled from. The pull is strongest at the strainer and fades towards the edge, so the pit gets a funnel instead of a flat hole; tar outside the radius flows in (0.25 to 8). |
| StrainerSearchRadius | 1 | The strainer counts as 'in tar' if there is tar this close (m, sideways) to its tip, and pulls from the deepest tar around it. 0 = only straight under the tip. |
| StrainerReach | 0.5 | How far (m) the strainer tip may hang ABOVE the liquid surface and still pump (0 to 2). |
| MinTarDepth | 0.1 | Minimum tar depth (m) under the strainer tip for it to count as 'in tar' (0.01 to 2). |
| MaxChainPieces | 40 | Longest hose chain (pieces) that is followed from the pump to a strainer / nozzle (2 to 100). |
| SnapTolerance | 0.3 | Max distance (m) between two snap points for two pieces to count as connected (0.05 to 1). |
| RefillMinutes | 60 | Minutes (world time) for a drained tar pit to seep back to its original volume. Restarts with every pump stroke (10 to 120). |
| AutoReach | true | While pumping, move the player just far enough towards the lever (and, only if that is not enough, up) for both hands to reach the handle at the top of the stroke. Turn off to use StandHeight / StandForward only. |

**Effects**

| Setting | Default | What it does |
|---|---|---|
| SoundEffects | true | All sounds of this mod (pump strokes, the liquid coming out of the nozzle). Off = the mod makes no sound at all. |
| EffectsVolume | 0.6 | Volume of the pump sounds and of the tar coming out of the nozzle (0 = silent). |
| ScratchSounds | true | Pump stroke sound in three parts: a scratch while the piston rises, a scratch while it falls, and the lever hit when it reaches the bottom. Off = only the lever hit. |
| TarSplashSound | true | Play the sound of tar pouring out of the nozzle. Off = tar pours silently. |
| TarSlugFlow | true | Show a slug of tar travelling through the hoses on every pump stroke (strainer -> pump -> nozzle; see-through hoses). |
| LiquidFlowSpeed | 3.5 | Speed (m/s) of the liquid slug through the hoses (tar and water) (0.5 to 10). |
| NozzleFlowAmount | 1 | How much liquid visibly pours out of the nozzle on every stroke (a falling stream, splashes where it lands and a puddle that fades). 0 = off, 1 = default, 4 = a lot. Shown to every player near the pump. |
| NozzlePuddle | true | Show a small puddle on the ground where the stream lands (it spreads and fades after a few seconds). Off = just the stream and splashes. |
| NozzlePressure | 4.5 | Speed (m/s) the liquid leaves the nozzle with. Higher = the stream shoots further away from the nozzle before it falls (a nozzle pointing sideways throws it in an arc). 0.5 = it just drips out. |
| NozzleFlowSeconds | 0.45 | How long (seconds) the stream keeps running after each press (a short, strong spurt that fades out). Lower = it stops sooner after the last press (0.1 to 3). |
| PourSoundOffset | 0 | Fine tuning (seconds) of the pour sound against the stream at the nozzle. Negative = the sound comes earlier, positive = later. Use it if your audio output has a delay (Bluetooth, large buffers) (-0.5 to 0.5). |

**General**

| Setting | Default | What it does |
|---|---|---|
| Enable Mod | true | Switches the whole mod on / off while playing. Off: no pumping, no liquid moving, no sounds or effects from this mod; pieces already built stay in the world and can still be built. |
| Enable World Hose Visuals | true | Use the settings below for the hoses already built in the world. Off = every hose shows the look it was built with. |
| Enable Build Time Hose Visuals | true | Use the settings below for the look of hoses you build. Off = new hoses are built solid. |
| Enable Building | true | Tilting and rolling the held piece while building (the keys below). Off = pieces are placed flat, the keys do nothing. |
| Enable Effects | true | Everything you see and hear when pumping: the sounds, the liquid slug in the hoses, the stream out of the nozzle. Off = the pump works silently and nothing is shown. |
| Enable Drain | true | Pumping liquid out of pits and pools. Off = a stroke moves nothing (the pump and the hoses can still be built and used). |

**World Hose Visuals**

| Setting | Default | What it does |
|---|---|---|
| World Hose Style | Default | How all hoses (straight + elbow) already built in the world are shown. Default = each hose shows the style and opacity it was built with (its own Build Hose Style / Build Hose Opacity). Transparent = every hose see-through with World Hose Opacity. Solid = every hose opaque. Applies right away to all loaded hoses and on every world load; it never changes what a hose has stored, so going back to Default restores each hose's own look. |
| World Hose Opacity | 0.45 | Opacity of all hoses in the world while World Hose Style = Transparent (0 = invisible, 1 = solid). Applies right away. |
