# Unity test harness

Copy `Editor/` and `Refresher/` into a test project's `Assets/AvmpTest/` (dev project: lTEM, with the package referenced via `file:` in Packages/manifest.json).

- `touch Temp/avmp_refresh` → AssetDatabase.Refresh + recompile, even while Unity is not focused
- `touch Temp/avmp_run_test` → builds test Family/Modules/avatars with NDMF, verifies, writes `Temp/avmp_test_result.txt`
- Also available from the menu: Tools > AVMP > Run Self Test
