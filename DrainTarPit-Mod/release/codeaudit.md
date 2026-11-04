# Code audit DrainTarPit

## unused

== DrainTarPit: 9 never referenced
  DrainTarPit/DrainTarPit-Mod/src/Configuration/ModSettings.cs:209 enum WaterStyleOption
  DrainTarPit/DrainTarPit-Mod/src/Core/Architecture.cs:4 class Architecture
  DrainTarPit/DrainTarPit-Mod/src/Features/DrainTarPit/Infrastructure/Drain/TarPitFlow.cs:15 member SetBaseViscosity
  DrainTarPit/DrainTarPit-Mod/src/Features/DrainTarPit/Infrastructure/Drain/TarPitHooks.cs:24 member TryRegister
  DrainTarPit/DrainTarPit-Mod/src/Features/DrainTarPit/Infrastructure/Drain/TarPits.cs:79 member IsTar
  DrainTarPit/DrainTarPit-Mod/src/Features/DrainTarPit/Infrastructure/Drain/TarPits.cs:163 member MarkPool
  DrainTarPit/DrainTarPit-Mod/src/Features/DrainTarPit/Infrastructure/Drain/TarPits.cs:177 member HeightsReady
  DrainTarPit/DrainTarPit-Mod/src/Integrations/Harmony/PumpPatches.cs:49 member TargetMethod
  DrainTarPit/DrainTarPit-Mod/src/Testing/TestHooks/ModTestHooks.cs:10 class ModTestHooks

## dupes
== same name in several files
  Apply                        ModSettingsCommaFix.cs:29, PumpHandIK.cs:43, PumpReachBend.cs:42, MaterialFixer.cs:72, PatchInstaller.cs:15
  Describe                     DrainService.cs:105, PlayerPumpAnimations.cs:195
  IsOurs                       PieceUnlockRules.cs:21, PieceUnlock.cs:17
  Prepare                      PieceSetup.cs:10, PumpPatches.cs:48
  Release                      TarPitTracking.cs:91, PlayerPumpAnimations.cs:149, PumpBones.cs:42, PumpFingers.cs:78, PumpHandIK.cs:68, PumpReachBend.cs:184
  Stroke                       DrainService.cs:122, PumpFx.cs:51, TarFlow.cs:127
  Trace                        HoseNetwork.cs:35, TarFlow.cs:247

== identical bodies (>=5 lines)

