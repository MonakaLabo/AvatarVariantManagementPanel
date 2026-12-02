# Unity test harness

Copy `Editor/` and `Refresher/` into a test project's `Assets/AvcTest/` (dev project: lTEM, with the package referenced via `file:` in Packages/manifest.json).

- `touch Temp/avc_refresh` → AssetDatabase.Refresh + recompile, even while Unity is not focused
- `touch Temp/avc_run_test` → builds test Family/Modules/avatars with NDMF, verifies, writes `Temp/avc_test_result.txt`
- Also available from the menu: Tools > AvatarVariantComposer > Run Self Test
