# Unity test harness

Copy `Editor/` and `Refresher/` into a test project's `Assets/AvmpTest/` (dev projects: lTEM, Salt_1-AVMP; with the package referenced via `file:` in Packages/manifest.json).

- `touch Temp/avmp_refresh` → package resolve + AssetDatabase.Refresh + recompile, even while Unity is not focused
- Every compile writes AVMP assembly results to `Temp/avmp_compile.txt` (Editor.log is unreliable with several Unity instances)
- `touch Temp/avmp_run_test` → builds test Family/Modules/avatars with NDMF, verifies, writes `Temp/avmp_test_result.txt`
- Also available from the menu: Tools > MonakaLabo > AVMP > Run Self Test
