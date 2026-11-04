# SonarQube DrainTarPit - OK (Medium/High impact issues: 0; Sonar server gate: ERROR)

Run 2026-11-04 12:24:11, http://localhost:9000/dashboard?id=DrainTarPit

| Measure | Value |
|---|---|
| bugs | 0 |
| code_smells | 11 |
| coverage | 0.0 |
| duplicated_lines_density | 9.7 |
| line_coverage | 0.0 |
| ncloc | 6239 |
| reliability_rating | 1.0 |
| security_hotspots | 0 |
| security_rating | 2.0 |
| sqale_rating | 1.0 |
| vulnerabilities | 2 |

## Open issues (13), most severe first

- [MINOR VULNERABILITY] DrainTarPit-Mod/src/Configuration/ModSettingsCommaFix.cs :18 - Pass a timeout to limit the execution time. (csharpsquid:S6444)
- [MINOR VULNERABILITY] DrainTarPit-Mod/src/Configuration/ModSettingsCommaFix.cs :19 - Pass a timeout to limit the execution time. (csharpsquid:S6444)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleTests.cs :15 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/TunableTests.cs :81 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleTests.cs :71 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleTests.cs :42 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/TunableTests.cs :41 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/TunableTests.cs :73 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleBoundaryTests.cs :123 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleBoundaryTests.cs :46 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleBoundaryTests.cs :113 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleBoundaryTests.cs :36 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/SenderThrottleTests.cs :23 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
