# Unity test harness

Copy `Editor/` and `Refresher/` into a test project's `Assets/AvmpTest/` (dev projects: lTEM, Salt_1-AVMP; with the package referenced via `file:` in Packages/manifest.json).

- `touch Temp/avmp_refresh` → package resolve + AssetDatabase.Refresh + recompile, even while Unity is not focused
- Every compile writes AVMP assembly results to `Temp/avmp_compile.txt` (Editor.log is unreliable with several Unity instances)
- `touch Temp/avmp_run_test` → builds test Family/Modules/avatars with NDMF, verifies, writes `Temp/avmp_test_result.txt`
- Also available from the menu: Tools > MonakaLabo > AVMP > Run Self Test
- `echo AvatarReferences > Temp/avmp_run_test` → runs only the standalone tests whose name contains one of the words (`Sections` in AvmpTestRunner.cs), and skips the rest; an empty file runs everything
- `touch Temp/avmp_docsample` → builds a sample Family with neutral names under `Assets/AvmpDocSample/` (for manual screenshots)
- `bash Tests/UnityHarness/doc_shots.sh <project>` → copies the harness, builds the sample, takes the shots listed in `doc_shots.txt`, and puts them in `docs/manual/images/`
