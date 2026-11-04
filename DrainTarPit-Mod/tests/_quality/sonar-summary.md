# SonarQube DrainTarPit - OK (Medium/High impact issues: 0; Sonar server gate: ERROR)

Run 2026-11-04 17:32:52, http://localhost:9000/dashboard?id=DrainTarPit

| Measure | Value |
|---|---|
| bugs | 0 |
| code_smells | 2 |
| coverage | 0.0 |
| duplicated_lines_density | 0.0 |
| line_coverage | 0.0 |
| ncloc | 5344 |
| reliability_rating | 1.0 |
| security_hotspots | 0 |
| security_rating | 2.0 |
| sqale_rating | 1.0 |
| vulnerabilities | 2 |

## Open issues (4), most severe first

- [MINOR VULNERABILITY] DrainTarPit-Mod/src/Configuration/ModSettingsCommaFix.cs :18 - Pass a timeout to limit the execution time. (csharpsquid:S6444)
- [MINOR VULNERABILITY] DrainTarPit-Mod/src/Configuration/ModSettingsCommaFix.cs :19 - Pass a timeout to limit the execution time. (csharpsquid:S6444)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/PieceUnlockRulesTests.cs :84 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
- [INFO CODE_SMELL] DrainTarPit-Mod/tests/Unit/PieceUnlockRulesTests.cs :76 - Call independent Assert statements from inside an Assert.Multiple (external_roslyn:NUnit2045)
