using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MonakaLabo.AVMP;
using MonakaLabo.AVMP.Editor.EditScene;
using MonakaLabo.AVMP.Editor.Validation;
using MonakaLabo.AVMP.Editor.Windows;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

/// <summary>
/// Temp/avmp_run_test を作ると実行。テスト用の Family / Module / アバターを生成し、
/// NDMF でビルドして結果を検証、Temp/avmp_test_result.txt に書き出す。
/// Temp/avmp_run_test に言葉を書いておくと、名前にその言葉を含む単独のテスト(<see cref="Sections"/>)だけを回す(空なら全部)。
/// </summary>
[InitializeOnLoad]
static class AvmpTestRunner
{
    const string Trigger = "Temp/avmp_run_test";
    const string ResultPath = "Temp/avmp_test_result.txt";
    const string Dir = "Assets/AvmpTest/Generated";
    static double _next;

    static AvmpTestRunner()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < _next || EditorApplication.isCompiling) return;
            _next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Trigger)) return;
            var only = File.ReadAllText(Trigger).Trim();
            File.Delete(Trigger);
            if (only.Length > 0) RunOnly(only);
            else Run();
        };
    }

    [MenuItem("Tools/MonakaLabo/AVMP/Run Self Test")]
    static void Run()
    {
        var log = new StringBuilder();
        var failed = 0;
        void Check(bool ok, string what)
        {
            log.AppendLine($"{(ok ? "PASS" : "FAIL")} {what}");
            if (!ok) failed++;
        }

        var created = new List<GameObject>();
        // テストで開く Family で、本物の「前に開いた Family」を上書きしないように、終わったら戻す
        var lastFamily = EditorUserSettings.GetConfigValue("AVMP.LastFamily");
        try
        {
            // 前の回が途中で落ちて、テスト用の scene が開いたまま残っていたら、保存せずに閉じる
            for (var i = UnityEngine.SceneManagement.SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var left = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (left.path.StartsWith(Dir + "/") && UnityEngine.SceneManagement.SceneManager.sceneCount > 1)
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(left, true);
            }
            if (AssetDatabase.IsValidFolder(Dir)) AssetDatabase.DeleteAsset(Dir);
            AssetDatabase.CreateFolder("Assets/AvmpTest", "Generated");

            // --- Base ---
            var baseFx = MakeController("BaseFx", "Base_Face", "BaseParam");
            var outfitMenu = Save(MakeMenu(), "Menu_OutfitSlot");
            var rootMenu = MakeMenu();
            rootMenu.controls.Add(new VRCExpressionsMenu.Control
            {
                name = "Outfit", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = outfitMenu,
            });
            Save(rootMenu, "Menu_Root");
            var baseParams = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            baseParams.parameters = new[]
            {
                new VRCExpressionParameters.Parameter
                {
                    name = "BaseParam", valueType = VRCExpressionParameters.ValueType.Int, networkSynced = true, saved = true,
                },
            };
            Save(baseParams, "BaseParams");

            // --- Modules ---
            var common = ScriptableObject.CreateInstance<AvatarModule>();
            common.parameters.Add(new AvmpParameter { name = "Common_A", type = AvmpParameterType.Bool, saved = true, synced = true });
            common.layers.Add(new AvmpLayer { controller = MakeController("FX_Common", "AVMP_Test_Common", "Common_A") });
            common.menuEntries.Add(new AvmpMenuEntry { slotId = "root", menu = Save(MakeMenu(("Common A", "Common_A")), "Menu_Common") });
            Save(common, "Common.module");

            var outfit = ScriptableObject.CreateInstance<AvatarModule>();
            outfit.parameters.Add(new AvmpParameter { name = "Outfit_Top", type = AvmpParameterType.Bool, defaultValue = 1, saved = true, synced = true });
            outfit.parameters.Add(new AvmpParameter { name = "Outfit_Local", type = AvmpParameterType.Float, synced = false });
            outfit.layers.Add(new AvmpLayer { controller = MakeController("FX_Outfit", "AVMP_Test_Outfit", "Outfit_Top") });
            outfit.menuEntries.Add(new AvmpMenuEntry { slotId = "outfit", menu = Save(MakeMenu(("Top", "Outfit_Top")), "Menu_Outfit") });
            Save(outfit, "Outfit.module");

            // --- Family ---
            // 無効にした子 Module の部分だけのトグルは、その scene の Menu・同期ビット数に出さない(A, B の排他グループ + C)
            {
                var dOutfit = ScriptableObject.CreateInstance<AvatarModule>();
                dOutfit.name = "DisOutfit";
                dOutfit.toggles.Add(new AvmpGeneratedToggle { partPath = "A", label = "A", group = "g", menuPath = "衣装/DisOutfit" });
                dOutfit.toggles.Add(new AvmpGeneratedToggle { partPath = "B", label = "B", group = "g", menuPath = "衣装/DisOutfit" });
                dOutfit.toggles.Add(new AvmpGeneratedToggle { partPath = "C", label = "C", parameter = "AVMP/DisOutfit/C", synced = true, menuPath = "衣装/DisOutfit" });
                AvatarModule Child(string part) { var c = ScriptableObject.CreateInstance<AvatarModule>(); c.name = part; c.parent = dOutfit; c.partPath = part; return c; }
                var dA = Child("A"); var dB = Child("B"); var dC = Child("C");
                var dFamily = ScriptableObject.CreateInstance<AvatarFamily>();
                var dOn = new AvmpVariant { id = "on", displayName = "On", modules = { dOutfit, dA, dB, dC } };
                var dOff = new AvmpVariant { id = "off", displayName = "Off", modules = { dOutfit, dC } };
                dFamily.variants.Add(dOn); dFamily.variants.Add(dOff);
                var onNames = MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Of(dFamily, dOutfit, dOn).TryGetValue("衣装/DisOutfit", out var on1) ? on1 : new List<string>();
                var offNames = MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Of(dFamily, dOutfit, dOff).TryGetValue("衣装/DisOutfit", out var off1) ? off1 : new List<string>();
                Check(onNames.Count == 3 && offNames.Count == 1 && offNames[0] == "C",
                    $"toggles: a disabled child module's toggles are not in that scene's menu (on: {string.Join(",", onNames)} / off: {string.Join(",", offNames)})");
                var offParams = AvmpHierarchyParameters.OfModule(dOutfit, dOff, dFamily).Select(x => x.name).ToList();
                var onParams = AvmpHierarchyParameters.OfModule(dOutfit, dOn, dFamily).Select(x => x.name).ToList();
                Check(offParams.Count == 1 && offParams[0] == "AVMP/DisOutfit/C" && onParams.Count > 1,
                    $"toggles: a disabled child module's toggles use no parameters in that scene ({string.Join(",", offParams)})");
                var rowNames = AvmpMenuOrderModel.Rows(dFamily, dOff, "衣装/DisOutfit").SelectMany(x => x.names).ToList();
                Check(!rowNames.Contains("A") && !rowNames.Contains("B") && rowNames.Contains("C"),
                    $"toggles: the scene's menu order does not list a disabled child module's toggles ({string.Join(",", rowNames)})");
            }
            var family = ScriptableObject.CreateInstance<AvatarFamily>();
            family.baseMode = AvmpBaseMode.OverrideDescriptor;
            family.baseFx = baseFx;
            family.baseMenu = rootMenu;
            family.baseParameters = baseParams;
            family.menuSlots.Add(new AvmpMenuSlot { id = "root", menu = rootMenu });
            family.menuSlots.Add(new AvmpMenuSlot { id = "outfit", menu = outfitMenu, parentSlotId = "root" });
            family.commonModules.Add(common);
            family.variants.Add(new AvmpVariant { id = "a", displayName = "A", modules = { outfit } });
            family.variants.Add(new AvmpVariant
            {
                id = "b", displayName = "B", modules = { outfit }, excludedCommon = { common },
                parameterOverrides = { new AvmpParameterOverride { name = "Outfit_Top", overrideDefault = true, defaultValue = 0, overrideSynced = true, synced = false } },
            });
            Save(family, "Test.family");

            // --- Validator ---
            var issues = AvmpValidator.Validate(family);
            Check(issues.All(i => i.severity != AvmpSeverity.Error), $"validator: no errors ({string.Join(" / ", issues.Select(i => i.message))})");
            Check(AvmpValidator.CountSyncedBits(family, family.variants[0]) == 8 + 1 + 1, "validator: variant a = 10 bits (Int 8 + 2 Bool)");
            Check(AvmpValidator.CountSyncedBits(family, family.variants[1]) == 8, "validator: variant b = 8 bits (common excluded, Outfit_Top local via override)");

            // 推定: ビルドしていなければ最低値(数えた分)、ビルドの実測があれば数えきれなかった分を足す
            {
                var ev = family.variants[0];
                Check(!ev.UncountedBits.HasValue && AvmpValidator.EstimateSyncedBits(family, ev) == 10, "estimate: without a build record it is the counted bits");
                var measured = new GameObject("MeasureAvatar");
                created.Add(measured);
                var mdesc = measured.AddComponent<VRCAvatarDescriptor>();
                mdesc.customExpressions = true;
                mdesc.expressionParameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                mdesc.expressionParameters.parameters = Enumerable.Range(0, 20).Select(i => new VRCExpressionParameters.Parameter { name = $"M{i}", valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true }).ToArray();
                MonakaLabo.AVMP.Editor.Build.AvmpBuildMeasure.Register(measured, family, ev);
                new MonakaLabo.AVMP.Editor.Build.AvmpBuildMeasure().OnPreprocessAvatar(measured);
                Check(ev.lastBuildBits == 20 && ev.lastBuildCountedBits == 10 && ev.UncountedBits == 10 && AvmpValidator.EstimateSyncedBits(family, ev) == 20,
                    $"estimate: a build records the real bits and the uncounted part ({ev.lastBuildBits} / {ev.lastBuildCountedBits})");
                MonakaLabo.AVMP.Editor.Build.AvmpBuildMeasure.Record(family, ev, 300, 10); // 数えきれなかった分 290 → 推定 300
                Check(AvmpValidator.Validate(family).Any(i => i.severity == AvmpSeverity.Warning && i.message.Contains("推定")), "estimate: warns when the estimate goes over 256");
                ev.lastBuildBits = -1;
                ev.lastBuildCountedBits = -1;
                ev.lastBuildAt = null;
            }

            // scene のパラメータは、編集用 scene に置いた Module のインスタンスの中を数えない(Module の側で数えるため)
            {
                var sceneAvatar = new GameObject("SceneParamAvatar");
                created.Add(sceneAvatar);
                var own = new GameObject("Own");
                own.transform.SetParent(sceneAvatar.transform);
                own.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarParameters>().parameters = new List<nadena.dev.modular_avatar.core.ParameterConfig>
                    { new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "OwnP", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool } };
                var placedInst = new GameObject("Placed");
                placedInst.transform.SetParent(sceneAvatar.transform);
                placedInst.AddComponent<AvmpModuleInstance>();
                var placedChild = new GameObject("Child");
                placedChild.transform.SetParent(placedInst.transform);
                placedChild.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarParameters>().parameters = new List<nadena.dev.modular_avatar.core.ParameterConfig>
                    { new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "PlacedP", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool } };
                var all = AvmpHierarchyParameters.Collect(sceneAvatar).Select(p => p.name).ToList();
                var sceneOnly = AvmpHierarchyParameters.Collect(sceneAvatar, true).Select(p => p.name).ToList();
                Check(all.Contains("PlacedP") && sceneOnly.SequenceEqual(new[] { "OwnP" }), $"scene params: module instances are skipped ({string.Join(",", sceneOnly)})");
            }

            // メニューの並び: ビルドの最後に、並び順どおりに並べ替え、別のメニューから移し、8 個を超えたらページに分ける
            {
                VRCExpressionsMenu Menu(string name, params string[] items)
                {
                    var mm = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                    mm.name = name;
                    mm.controls = items.Select(n => new VRCExpressionsMenu.Control { name = n, type = VRCExpressionsMenu.Control.ControlType.Toggle }).ToList();
                    return mm;
                }
                VRCExpressionsMenu.Control Sub(string name, VRCExpressionsMenu sub) => new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = sub };
                AvatarModule MenuModule(string name, params string[] items)
                {
                    var mm = ScriptableObject.CreateInstance<AvatarModule>();
                    mm.name = name;
                    mm.menuEntries.Add(new AvmpMenuEntry { targetPath = "Gimicks", menu = Menu("Menu_" + name, items) });
                    return mm;
                }
                var mA = MenuModule("ModA", "A1");
                var mB = MenuModule("ModB", "B1", "B2");
                var mf = ScriptableObject.CreateInstance<AvatarFamily>();
                mf.modules.AddRange(new[] { mA, mB });
                mf.commonModules.Add(mA);
                var mv = new AvmpVariant { id = "m", displayName = "M", modules = { mB } };
                mf.variants.Add(mv);

                VRCAvatarDescriptor MakeDesc()
                {
                    var go = new GameObject("MenuOrderAvatar");
                    created.Add(go);
                    var d = go.AddComponent<VRCAvatarDescriptor>();
                    // MA が入れた後の形: Gimicks に A1, Other, B1, B2(ヒエラルキーの順)、ルートに SPS
                    d.expressionsMenu = Menu("Root", "SPS", "Face");
                    d.expressionsMenu.controls.Insert(0, Sub("Gimicks", Menu("Gimicks", "A1", "Other", "B1", "B2")));
                    return d;
                }
                List<string> MenuNames(VRCExpressionsMenu mm) => MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Controls(mm).Select(c => c.name).ToList();
                VRCExpressionsMenu Gim(VRCAvatarDescriptor d) => d.expressionsMenu.controls.First(c => c.name == "Gimicks").subMenu;
                MonakaLabo.AVMP.Editor.Build.AvmpMenuOrderer Orderer() => new MonakaLabo.AVMP.Editor.Build.AvmpMenuOrderer(o => false, o => { });

                // 並びがなければ何もしない(記録だけ)
                var d0 = MakeDesc();
                Orderer().Apply(d0, mf, mv);
                Check(MenuNames(Gim(d0)).SequenceEqual(new[] { "A1", "Other", "B1", "B2" }) && mv.lastBuildMenus.Any(s => s.path == "Gimicks" && s.names.Contains("Other")),
                    "menu order: without an order nothing moves, and the menu is recorded");

                {
                    // Menu の並びで付けたアイコン: 並びがなくても付く。Sub Menu の中の項目にも付く
                    var iconTex = new Texture2D(4, 4);
                    AvmpMenuOrderModel.SetIcon(mf, "", "SPS", iconTex);
                    AvmpMenuOrderModel.SetIcon(mf, "Gimicks", "A1", iconTex);
                    var di = MakeDesc();
                    var spsBefore = di.expressionsMenu.controls.First(c => c.name == "SPS");
                    Orderer().Apply(di, mf, mv);
                    Check(di.expressionsMenu.controls.First(c => c.name == "SPS").icon == iconTex && Gim(di).controls.First(c => c.name == "A1").icon == iconTex
                          && Gim(di).controls.First(c => c.name == "B1").icon == null && spsBefore.icon == null,
                        "menu icons: the build sets icons on items (also inside sub menus) without touching the original control");
                    // 項目を別の Menu へドラッグすると、アイコンも付いていく
                    var spsNode = AvmpMenuOrderModel.Tree(mf, mv).children.First(c => c.row != null && c.row.names.Contains("SPS"));
                    AvmpMenuOrderModel.Drop(mf, mv, spsNode, "Gimicks", -1);
                    var di2 = MakeDesc();
                    Orderer().Apply(di2, mf, mv);
                    Check(AvmpMenuOrderModel.Icon(mf, "Gimicks", "SPS") == iconTex && AvmpMenuOrderModel.Icon(mf, "", "SPS") == null
                          && Gim(di2).controls.FirstOrDefault(c => c.name == "SPS")?.icon == iconTex,
                        "menu icons: the icon follows an item moved to another menu");
                    AvmpMenuOrderModel.SetIcon(mf, "Gimicks", "SPS", null);
                    Check(AvmpMenuOrderModel.Icon(mf, "Gimicks", "SPS") == null && mf.menuIcons.Count == 1, "menu icons: an icon can be removed");
                    // もとのアイコン(Module の Menu の項目に付いているもの)も、並びの画面で出せる
                    var a1Control = mA.menuEntries[0].menu.controls.First(c => c.name == "A1");
                    a1Control.icon = iconTex;
                    var originals = AvmpMenuOrderModel.OriginalIcons(mf, mv);
                    var a1Row = AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").First(r => r.names.Contains("A1"));
                    var b1Row = AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").First(r => r.names.Contains("B1"));
                    Check(AvmpMenuOrderModel.OriginalIcon(originals, "Gimicks", a1Row) == iconTex && AvmpMenuOrderModel.OriginalIcon(originals, "Gimicks", b1Row) == null,
                        "menu icons: the original icon of a module item is found");
                    a1Control.icon = null;
                    AvmpMenuOrderModel.Clear(mf, "Gimicks");
                    mf.menuIcons.Clear();
                    Object.DestroyImmediate(iconTex);
                }

                {
                    // 深い Sub Menu(ルートから 3 階層下)の中身も記録する。自分を含む Sub Menu で回り続けない
                    var deep3 = Menu("Deep3", "X1");
                    var deep2 = Menu("Deep2");
                    deep2.controls.Add(Sub("Pattern", deep3));
                    deep2.controls.Add(Sub("Back", deep2));
                    var deepRoot = Menu("DeepRoot");
                    deepRoot.controls.Add(Sub("Emo", Menu("Emo")));
                    deepRoot.controls[0].subMenu.controls.Add(Sub("Select", deep2));
                    var snaps = MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Snapshot(deepRoot);
                    Check(snaps.Any(x => x.path == "Emo/Select/Pattern" && x.names.Contains("X1")) && snaps.Count < 20,
                        $"menu order: deep sub menus are recorded ({string.Join(", ", snaps.Select(x => x.path))})");
                }
                // 画面の行: Module の項目は 1 つずつ。Module ではない項目(前回のビルドで見えた Other)も
                var rows = AvmpMenuOrderModel.Rows(mf, mv, "Gimicks");
                Check(rows.Select(r => r.Label).SequenceEqual(new[] { "A1", "Other", "B1", "B2" }) && rows[2].module == mB, $"menu order: rows are module items one by one and other items, in the menu's order ({string.Join(",", rows.Select(r => r.Label))})");
                Check(AvmpMenuOrderModel.Targets(mf, mv).Contains("Gimicks"), "menu order: Gimicks is a target");
                // B1・B2 を一番上へ、SPS をルートから移す
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 2, 0);
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 3, 1);
                AvmpMenuOrderModel.AddMove(mf, mv, "Gimicks", "", "SPS");
                Check(AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Select(r => r.Label).SequenceEqual(new[] { "B1", "B2", "A1", "Other", "SPS(ルート から移動)" }),
                    $"menu order: move up and move-from ({string.Join(",", AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Select(r => r.Label))})");
                // ドラッグ: SPS を一番上へ、また一番下へ
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 4, 0);
                var dragUp = string.Join(",", AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Select(r => r.itemName ?? r.module.name));
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 0, 4);
                var dragDown = string.Join(",", AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Select(r => r.itemName ?? r.module.name));
                Check(dragUp == "SPS,B1,B2,A1,Other" && dragDown == "B1,B2,A1,Other,SPS", $"menu order: drag to any position ({dragUp} / {dragDown})");
                Check(!AvmpMenuOrderModel.Rows(mf, mv, "").Any(r => r.itemName == "SPS"), "menu order: an item moved away is not listed in its old menu");
                Check(AvmpMenuOrderModel.Plain("<color=#ff8080>撫で</color><b>音</b>") == "撫で音" && AvmpMenuOrderModel.Plain("a<b") == "a<b" && AvmpMenuOrderModel.Plain("<color=red></color>") == "<color=red></color>",
                    "menu order: rich text tags are removed from labels");
                Check(AvmpMenuOrderModel.Plain("<size=60%>RNW</size>\nNadeSystem\n") == "RNW NadeSystem", $"menu order: line breaks become a space ({AvmpMenuOrderModel.Plain("<size=60%>RNW</size>\nNadeSystem\n")})");

                var d1 = MakeDesc();
                Orderer().Apply(d1, mf, mv);
                Check(MenuNames(Gim(d1)).SequenceEqual(new[] { "B1", "B2", "A1", "Other", "SPS" }) && !d1.expressionsMenu.controls.Any(c => c.name == "SPS"),
                    $"menu order: the build applies the order and moves SPS ({string.Join(",", MenuNames(Gim(d1)))})");

                // scene に入っていない Module は飛ばす(並びはそのまま)
                mv.modules.Remove(mB);
                Check(AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Select(r => r.Label).SequenceEqual(new[] { "A1", "Other", "SPS(ルート から移動)" }), "menu order: a scene only shows its own modules");
                mv.modules.Add(mB);

                // 8 個を超えたら「次へ」でページに分ける(順番はつないだまま)
                var mC = MenuModule("ModC", "C1", "C2", "C3", "C4", "C5");
                mf.modules.Add(mC);
                mv.modules.Add(mC);
                var d2 = MakeDesc();
                Gim(d2).controls.AddRange(new[] { "C1", "C2", "C3", "C4", "C5" }.Select(n => new VRCExpressionsMenu.Control { name = n, type = VRCExpressionsMenu.Control.ControlType.Toggle }));
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 4, 9); // SPS を最後(C1〜C5 の下)へ
                Orderer().Apply(d2, mf, mv);
                var g2 = Gim(d2);
                Check(g2.controls.Count == 8 && g2.controls[7].name == "More" && g2.controls[7].subMenu != null,
                    $"menu order: over 8 items are split into pages ({string.Join(",", g2.controls.Select(c => c.name))})");
                Check(MenuNames(g2).SequenceEqual(new[] { "B1", "B2", "A1", "Other", "C1", "C2", "C3", "C4", "C5", "SPS" }),
                    $"menu order: pages keep the order ({string.Join(",", MenuNames(g2))})");
                // ページ分けされたメニューをもう一度並べても壊れない
                Orderer().Apply(d2, mf, mv);
                Check(MenuNames(Gim(d2)).SequenceEqual(new[] { "B1", "B2", "A1", "Other", "C1", "C2", "C3", "C4", "C5", "SPS" }), "menu order: applying twice is stable");

                // 並びを消すと、もとの順
                AvmpMenuOrderModel.Clear(mf, "Gimicks");
                var d3 = MakeDesc();
                Orderer().Apply(d3, mf, mv);
                Check(MenuNames(Gim(d3)).SequenceEqual(new[] { "A1", "Other", "B1", "B2" }) && d3.expressionsMenu.controls.Any(c => c.name == "SPS"), "menu order: clearing restores the hierarchy order");

                // scene ごとに別の Module になっている同じギミック(項目の名前が同じ)は、並びの同じ位置に置く
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 2, 0); // B1・B2 を一番上へ(B1, B2, A1, …)
                AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 3, 1);
                var mB2 = MenuModule("ModB2", "B1", "B2");
                mf.modules.Add(mB2);
                var mv2 = new AvmpVariant { id = "m2", displayName = "M2", modules = { mB2 } };
                mf.variants.Add(mv2);
                var rows2List = AvmpMenuOrderModel.Rows(mf, mv2, "Gimicks").Take(3).ToList();
                var rows2 = string.Join(",", rows2List.Select(r => r.Label)) + (rows2List.Take(2).All(r => r.module == mB2) ? "" : "(not ModB2)");
                var d4 = MakeDesc();
                Orderer().Apply(d4, mf, mv2);
                Check(rows2 == "B1,B2,A1" && MenuNames(Gim(d4)).Take(3).SequenceEqual(new[] { "B1", "B2", "A1" }),
                    $"menu order: same item names take the same place ({rows2} / {string.Join(",", MenuNames(Gim(d4)))})");
                AvmpMenuOrderModel.MoveTo(mf, mv2, "Gimicks", 2, 0); // A1 を一番上へ(並びに ModB2 の項目が入る)
                var seen2 = string.Join(",", AvmpMenuOrderModel.Rows(mf, mv2, "Gimicks").Select(r => r.Label));
                var seen1 = string.Join(",", AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Take(2).Select(r => r.Label));
                Check(seen2.StartsWith("A1,B1,B2") && seen1.StartsWith("B1"), $"menu order: dragging in the other scene keeps both orders ({seen2} / {seen1})");
                mf.variants.Remove(mv2);
                AvmpMenuOrderModel.Clear(mf, "Gimicks");

                // 空の Sub Menu を作って、そこへ項目(Module の項目も)を移す
                Check(AvmpMenuOrderModel.AddSubMenu(mf, mv, "", "Others") && !AvmpMenuOrderModel.AddSubMenu(mf, mv, "", "Others") && !AvmpMenuOrderModel.AddSubMenu(mf, mv, "", "a/b") && !AvmpMenuOrderModel.AddSubMenu(mf, mv, "", "SPS"),
                    "menu order: a new sub menu needs a new name without /");
                Check(AvmpMenuOrderModel.Targets(mf, mv).Contains("Others") && AvmpMenuOrderModel.Rows(mf, mv, "").Any(r => r.newSubMenu && r.Label == "Others(新しい Sub Menu)"),
                    "menu order: an empty new sub menu is listed and is a target");
                AvmpMenuOrderModel.AddMove(mf, mv, "Others", "", "SPS");
                AvmpMenuOrderModel.AddMove(mf, mv, "Others", "", "Face");
                AvmpMenuOrderModel.AddMove(mf, mv, "Others", "Gimicks", "A1");
                Check(!AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Any(r => r.module == mA) && !AvmpMenuOrderModel.Rows(mf, mv, "").Any(r => r.itemName == "SPS"),
                    "menu order: moved module items leave their old menu");
                // 名前を変えても、中の並びと移した項目は付いていく
                var auto = AvmpMenuOrderModel.AddSubMenu(mf, mv, "");
                var auto2 = AvmpMenuOrderModel.AddSubMenu(mf, mv, "");
                Check(auto == "Sub Menu" && auto2 == "Sub Menu 2" && !AvmpMenuOrderModel.RenameSubMenu(mf, mv, "", "Sub Menu", "Others") && AvmpMenuOrderModel.RenameSubMenu(mf, mv, "", "Others", "Misc"),
                    $"menu order: new sub menus get free names and can be renamed ({auto} / {auto2})");
                AvmpMenuOrderModel.RemoveSubMenu(mf, "", "Sub Menu");
                AvmpMenuOrderModel.RemoveSubMenu(mf, "", "Sub Menu 2");
                Check(AvmpMenuOrderModel.Find(mf, "Misc")?.items.Count == 3 && AvmpMenuOrderModel.Find(mf, "Others") == null && AvmpMenuOrderModel.RenameSubMenu(mf, mv, "", "Misc", "Others"),
                    "menu order: renaming carries the moved items");
                var d5 = MakeDesc();
                Orderer().Apply(d5, mf, mv);
                var others = d5.expressionsMenu.controls.FirstOrDefault(c => c.name == "Others")?.subMenu;
                Check(others != null && MenuNames(d5.expressionsMenu).SequenceEqual(new[] { "Gimicks", "Others" }) && MenuNames(others).SequenceEqual(new[] { "SPS", "Face", "A1" }) && !MenuNames(Gim(d5)).Contains("A1"),
                    $"menu order: the build creates the sub menu and fills it ({string.Join(",", MenuNames(d5.expressionsMenu))} / {(others != null ? string.Join(",", MenuNames(others)) : "none")})");
                // ツリー: 作った Sub Menu の下に移した項目、既にある Sub Menu の下に中身
                string TreeText(AvmpMenuNode n) => (n.row == null ? "Root" : string.Join("+", n.row.names)) + (n.children.Count > 0 ? "[" + string.Join(",", n.children.Select(TreeText)) + "]" : "");
                var tree = AvmpMenuOrderModel.Tree(mf, mv);
                Check(TreeText(tree) == "Root[Gimicks[Other,B1,B2,C1,C2,C3,C4,C5],Others[SPS,Face,A1]]", $"menu tree: sub menus hold their items ({TreeText(tree)})");
                // 既にある Sub Menu を丸ごと、作った Sub Menu の先頭へ
                var gimNode = tree.children.First(c => c.row.names[0] == "Gimicks");
                var othersNode = tree.children.First(c => c.row.newSubMenu);
                Check(AvmpMenuOrderModel.DropError(mf, mv, othersNode, "Others") != null && AvmpMenuOrderModel.DropError(mf, mv, gimNode, "Gimicks") != null,
                    "menu tree: a sub menu cannot go into itself");
                var beforeDrop = TreeText(tree);
                Undo.IncrementCurrentGroup();
                Check(AvmpMenuOrderModel.Drop(mf, mv, gimNode, "Others", 0), "menu tree: drop an existing sub menu");
                var afterDrop = TreeText(AvmpMenuOrderModel.Tree(mf, mv));
                Undo.PerformUndo();
                var undone = TreeText(AvmpMenuOrderModel.Tree(mf, mv));
                Undo.PerformRedo();
                var redone = TreeText(AvmpMenuOrderModel.Tree(mf, mv));
                Check(undone == beforeDrop && redone == afterDrop && afterDrop != beforeDrop, $"menu tree: one undo reverts a drop, redo brings it back ({undone} / {redone})");
                tree = AvmpMenuOrderModel.Tree(mf, mv);
                Check(TreeText(tree) == "Root[Others[Gimicks[Other,B1,B2,C1,C2,C3,C4,C5],SPS,Face,A1]]", $"menu tree: the moved sub menu keeps its contents ({TreeText(tree)})");
                var d6 = MakeDesc();
                Orderer().Apply(d6, mf, mv);
                var others6 = d6.expressionsMenu.controls.FirstOrDefault(c => c.name == "Others")?.subMenu;
                var gim6 = others6?.controls.FirstOrDefault(c => c.name == "Gimicks")?.subMenu;
                Check(MenuNames(d6.expressionsMenu).SequenceEqual(new[] { "Others" }) && others6 != null && MenuNames(others6).SequenceEqual(new[] { "Gimicks", "SPS", "Face", "A1" }) && gim6 != null && MenuNames(gim6).SequenceEqual(new[] { "Other", "B1", "B2" }),
                    $"menu tree: the build moves the whole sub menu ({string.Join(",", MenuNames(d6.expressionsMenu))} / {(others6 != null ? string.Join(",", MenuNames(others6)) : "none")} / {(gim6 != null ? string.Join(",", MenuNames(gim6)) : "none")})");
                // 移した項目を元の Menu へドラッグすると、移動の取り消し。同じ Menu の中は並べ替え
                var a1Node = AvmpMenuOrderModel.Tree(mf, mv).children[0].children.First(c => c.row.names[0] == "A1");
                AvmpMenuOrderModel.Drop(mf, mv, a1Node, "Gimicks", 0);
                var faceNode = AvmpMenuOrderModel.Tree(mf, mv).children[0].children.First(c => c.row.names[0] == "Face");
                AvmpMenuOrderModel.Drop(mf, mv, faceNode, "Others", 0);
                tree = AvmpMenuOrderModel.Tree(mf, mv);
                Check(TreeText(tree) == "Root[Others[Face,Gimicks[A1,Other,B1,B2,C1,C2,C3,C4,C5],SPS]]", $"menu tree: drop back and reorder ({TreeText(tree)})");
                AvmpMenuOrderModel.Clear(mf, "Gimicks");
                AvmpMenuOrderModel.RemoveSubMenu(mf, "", "Others");
                Check(!AvmpMenuOrderModel.Targets(mf, mv).Contains("Others") && AvmpMenuOrderModel.Find(mf, "Others") == null && AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Any(r => r.module == mA),
                    "menu order: removing the sub menu puts the items back");
                {
                    // 古い並び(Module まるごとの項目)も、その位置で項目ごとに並べ替えられる
                    AvmpMenuOrderModel.Clear(mf, "Gimicks");
                    mf.menuOrders.Add(new AvmpMenuOrder { path = "Gimicks", items = { new AvmpMenuOrderItem { module = mB } } });
                    var legacyRows = string.Join(",", AvmpMenuOrderModel.Rows(mf, mv, "Gimicks").Take(2).Select(r => r.Label));
                    var dl = MakeDesc();
                    Orderer().Apply(dl, mf, mv);
                    var legacyBuild = string.Join(",", MenuNames(Gim(dl)).Take(2));
                    AvmpMenuOrderModel.MoveTo(mf, mv, "Gimicks", 1, 0); // B2 を B1 の上へ
                    var split = AvmpMenuOrderModel.Find(mf, "Gimicks").items;
                    var dl2 = MakeDesc();
                    Orderer().Apply(dl2, mf, mv);
                    Check(legacyRows == "B1,B2" && legacyBuild == "B1,B2" && !split.Any(i => i.module != null && string.IsNullOrEmpty(i.itemName))
                          && MenuNames(Gim(dl2)).Take(3).SequenceEqual(new[] { "B2", "B1", "A1" }),
                        $"menu order: an old whole-module order still works and splits into items ({legacyRows} / {legacyBuild} / {string.Join(",", MenuNames(Gim(dl2)))})");
                    AvmpMenuOrderModel.Clear(mf, "Gimicks");
                }
                AvmpMenuOrderModel.Clear(mf, "");

                // scene から消した項目は、前回のビルドの記録からも出さない(ビルドで増えた項目は出す。scene が開いていなければ全部出す)
                List<AvmpMenuSnapshot> Snaps(params (string path, string[] names)[] s) => s.Select(x => new AvmpMenuSnapshot { path = x.path, names = x.names.ToList() }).ToList();
                var lastBuild = Snaps(("", new[] { "Jump", "Gimmick", "SPS" }), ("Gimmick", new[] { "G1" }));
                var lastScene = Snaps(("", new[] { "Jump", "Gimmick" }), ("Gimmick", new[] { "G1" }));
                string Flat(List<AvmpMenuSnapshot> s) => string.Join(";", s.Select(x => x.path + ":" + string.Join(",", x.names)));
                var nowOpen = Flat(AvmpMenuOrderModel.FromLastBuild(lastBuild, lastScene, Snaps(("", new[] { "Jump" }))));
                var closed = Flat(AvmpMenuOrderModel.FromLastBuild(lastBuild, lastScene, null));
                var oldData = Flat(AvmpMenuOrderModel.FromLastBuild(lastBuild, new List<AvmpMenuSnapshot>(), Snaps(("", new[] { "Jump" }))));
                Check(nowOpen == ":Jump,SPS;Gimmick:" && closed == ":Jump,Gimmick,SPS;Gimmick:G1" && oldData == closed,
                    $"menu order: items removed from the scene are not listed from the last build ({nowOpen} / {closed} / {oldData})");

                // ビルドしなくても、scene のメニューと scene に直接置いた MA の項目が分かる(Module のインスタンスの中は数えない)
                var ds = MakeDesc();
                nadena.dev.modular_avatar.core.ModularAvatarMenuInstaller Installer(string name, VRCExpressionsMenu target, params string[] items)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(ds.transform);
                    var inst = go.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuInstaller>();
                    inst.menuToAppend = Menu("Menu_" + name, items);
                    inst.installTargetMenu = target;
                    return inst;
                }
                Installer("Mmd", Gim(ds), "MMD-mode");
                Installer("RootThing", null, "RootItem");
                Installer("Placed", Gim(ds), "B9").gameObject.AddComponent<AvmpModuleInstance>().module = mB;
                var sceneMenus = MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.OfScene(ds);
                var sg = sceneMenus.FirstOrDefault(s => s.path == "Gimicks")?.names ?? new List<string>();
                var sr = sceneMenus.FirstOrDefault(s => s.path == "")?.names ?? new List<string>();
                Check(sg.Contains("MMD-mode") && !sg.Contains("B9") && sr.Contains("RootItem") && sr.Contains("SPS"),
                    $"menu order: scene menus without a build (Gimicks: {string.Join(",", sg)} / root: {string.Join(",", sr)})");
            }

            var bad = ScriptableObject.CreateInstance<AvatarModule>();
            bad.parameters.Add(new AvmpParameter { name = "Common_A", type = AvmpParameterType.Int });
            bad.menuEntries.Add(new AvmpMenuEntry { slotId = "nope", menu = outfitMenu });
            family.variants[0].modules.Add(bad);
            var badIssues = AvmpValidator.Validate(family);
            Check(badIssues.Any(i => i.severity == AvmpSeverity.Error && i.message.Contains("型")), "validator: detects type conflict");
            Check(badIssues.Any(i => i.severity == AvmpSeverity.Error && i.message.Contains("nope")), "validator: detects missing slot");
            family.variants[0].modules.Remove(bad);

            // --- Build variant a ---
            var a = BuildAvatar(family, "a", created);
            var aParams = a.expressionParameters.parameters.ToDictionary(p => p.name);
            Check(aParams.ContainsKey("BaseParam"), "a: base parameter kept (OverrideDescriptor)");
            Check(aParams.ContainsKey("Common_A"), "a: common parameter added");
            Check(aParams.TryGetValue("Outfit_Top", out var top) && Mathf.Approximately(top.defaultValue, 1), "a: Outfit_Top default = 1");
            Check(aParams.TryGetValue("Outfit_Local", out var loc) && !loc.networkSynced, "a: Outfit_Local is local-only");
            var aLayers = FxLayers(a);
            Check(aLayers.Contains("Base_Face"), $"a: base FX layer present ({string.Join(",", aLayers)})");
            Check(aLayers.Contains("AVMP_Test_Common") && aLayers.Contains("AVMP_Test_Outfit"), "a: module FX layers merged");
            Check(aLayers.IndexOf("AVMP_Test_Common") < aLayers.IndexOf("AVMP_Test_Outfit"), "a: common layer below variant layer");
            var aRoot = a.expressionsMenu.controls.Select(c => c.name).ToList();
            Check(aRoot.Contains("Common A"), $"a: common menu installed at root ({string.Join(",", aRoot)})");
            var aOutfit = a.expressionsMenu.controls.FirstOrDefault(c => c.name == "Outfit")?.subMenu;
            Check(aOutfit != null && aOutfit.controls.Any(c => c.name == "Top"), "a: outfit menu installed into outfit slot");
            Check(a.GetComponentInChildren<AvmpVariantBinding>(true) == null, "a: AVMP Variant component removed");

            // --- Build variant b ---
            var b = BuildAvatar(family, "b", created);
            var bParams = b.expressionParameters.parameters.ToDictionary(p => p.name);
            Check(!bParams.ContainsKey("Common_A"), "b: excluded common parameter absent");
            Check(bParams.TryGetValue("Outfit_Top", out var btop) && Mathf.Approximately(btop.defaultValue, 0), "b: Outfit_Top default overridden to 0");
            Check(!btop.networkSynced, "b: Outfit_Top sync overridden to local");
            Check(top.networkSynced, "a: Outfit_Top still synced (override is per variant)");
            Check(!FxLayers(b).Contains("AVMP_Test_Common"), "b: excluded common layer absent");

            // --- 統合 第1段階 ---
            AvmpIntegrationTest.Run(Dir, Check);

            // --- AvmpEdit(ウィンドウからのデータ変更) ---
            var va = family.FindVariant("a");
            var commonA = common.parameters[0];
            AvmpEdit.SetOverride(family, va, commonA, AvmpOverrideField.Default, 1);
            Check(AvmpEdit.IsOverridden(va, "Common_A", AvmpOverrideField.Default) && Mathf.Approximately(va.Effective(commonA).defaultValue, 1), "edit: override default");
            AvmpEdit.SetOverride(family, va, commonA, AvmpOverrideField.Default, 0);
            Check(AvmpEdit.FindOverride(va, "Common_A") == null, "edit: setting the definition value removes the override");
            AvmpEdit.SetOverride(family, va, commonA, AvmpOverrideField.Synced, 0);
            Check(AvmpValidator.CountSyncedBits(family, va) == 9, "edit: sync override reduces bits");
            AvmpEdit.ClearOverride(family, va, "Common_A", AvmpOverrideField.Synced);
            Check(va.parameterOverrides.Count == 0, "edit: clear override");
            AvmpEdit.SetExcluded(family, va, common, true);
            Check(!family.ResolveModules(va).Contains(common), "edit: exclude common module");
            AvmpEdit.SetExcluded(family, va, common, false);
            Check(family.ResolveModules(va).Contains(common), "edit: un-exclude common module");
            var v1 = AvmpEdit.AddVariant(family, null, "My Scene!");
            var v2 = AvmpEdit.AddVariant(family, null, "My Scene!");
            Check(v1.id == "My_Scene" && v2.id == "My_Scene_2", $"edit: unique variant ids ({v1.id}, {v2.id})");
            var created1 = AvmpEdit.CreateModule(family, "Hoodie");
            AvmpEdit.AddVariantModule(family, v1, created1);
            Check(AssetDatabase.GetAssetPath(created1) == $"{Dir}/Modules/Hoodie/Hoodie.asset" && v1.modules.Contains(created1), "edit: create module asset in its own folder next to family");
            Check(AvmpEdit.UsedBy(family, outfit).Length == 2 && AvmpEdit.UsedBy(family, common).Length == 3, "edit: UsedBy");

            // --- v0.6: 上書きの一括解除 ---
            var vb = family.FindVariant("b");
            var bOverrides = vb.parameterOverrides.Count;
            Undo.IncrementCurrentGroup();
            AvmpEdit.ClearAllOverrides(family, vb);
            Check(bOverrides > 0 && vb.parameterOverrides.Count == 0, "v0.6: clear all overrides of a scene");
            Undo.PerformUndo();
            Check(family.FindVariant("b").parameterOverrides.Count == bOverrides, "v0.6: clear all overrides is undoable");
            vb = family.FindVariant("b");
            va = family.FindVariant("a");

            // --- v0.6: Prefab ---
            var gimmick = new GameObject("AvmpTestGimmick");
            created.Add(gimmick);
            var gimmickPrefab = PrefabUtility.SaveAsPrefabAsset(gimmick, $"{Dir}/Gimmick.prefab");
            Undo.IncrementCurrentGroup();
            AvmpEdit.SetPrefab(outfit, gimmickPrefab, "Gimmick_A", " /Armature/Hips/ ");
            Check(outfit.prefab == gimmickPrefab && outfit.prefabObjectName == "Gimmick_A" && outfit.prefabParentPath == "Armature/Hips", "v0.6: set prefab (parent path trimmed)");
            Undo.PerformUndo();
            Check(outfit.prefab == null && string.IsNullOrEmpty(outfit.prefabParentPath), "v0.6: set prefab is undoable");

            // --- v0.9: Module のインスタンスの変更の記録と戻し ---
            {
                var recSrc = new GameObject("AvmpTestRec");
                created.Add(recSrc);
                var recChild = new GameObject("Child");
                recChild.transform.SetParent(recSrc.transform, false);
                recChild.AddComponent<BoxCollider>();
                recChild.AddComponent<FixedJoint>(); // Rigidbody も付く
                var recPrefab = PrefabUtility.SaveAsPrefabAsset(recSrc, $"{Dir}/Rec.prefab");
                var avatar = new GameObject("AvmpTestRecAvatar");
                created.Add(avatar);
                var bone = new GameObject("Bone");
                bone.transform.SetParent(new GameObject("Armature").transform, false);
                bone.transform.parent.SetParent(avatar.transform, false);
                var boneBody = bone.AddComponent<Rigidbody>();
                var holder = new GameObject("Holder");
                holder.transform.SetParent(avatar.transform, false);

                var recInst = (GameObject)PrefabUtility.InstantiatePrefab(recPrefab, holder.transform);
                recInst.AddComponent<AvmpModuleInstance>().module = outfit;
                recInst.name = "Rec_Moved";
                recInst.transform.localPosition = new Vector3(1, 2, 3);
                PrefabUtility.RecordPrefabInstancePropertyModifications(recInst.transform);
                var col = recInst.transform.Find("Child").GetComponent<BoxCollider>();
                col.size = new Vector3(2, 2, 2);
                PrefabUtility.RecordPrefabInstancePropertyModifications(col);
                var joint = recInst.transform.Find("Child").GetComponent<FixedJoint>();
                joint.connectedBody = boneBody;
                PrefabUtility.RecordPrefabInstancePropertyModifications(joint);
                new GameObject("Ribbon").transform.SetParent(recInst.transform, false);
                recInst.AddComponent<AudioSource>();

                var rec = AvmpInstanceRecorder.Capture(recInst, avatar.transform);
                Check(rec.module == outfit && rec.objectName == "Rec_Moved" && rec.parentPath == "Holder", $"v0.9: record keeps module, name and parent ({rec.parentPath})");
                Check(rec.changes.Any(c => c.propertyPath == "m_LocalPosition.y" && c.value == "2"), "v0.9: record has the moved position");
                Check(rec.changes.Any(c => c.propertyPath == "m_Size.x" && c.targetPath == "Child" && c.targetType == nameof(BoxCollider)), "v0.9: record has the child collider change with its path");
                Check(rec.changes.Any(c => c.propertyPath == "m_ConnectedBody" && c.objectReference == null && c.sceneReferencePath == "Armature/Bone"), "v0.9: scene reference is kept as a path");
                Check(rec.hints.Any(h => h.Contains("Ribbon")) && rec.hints.Any(h => h.Contains("AudioSource")) && !rec.hints.Any(h => h.Contains(nameof(AvmpModuleInstance))),
                    $"v0.9: hints name the added child and component, not the marker ({string.Join(" / ", rec.hints)})");

                Object.DestroyImmediate(recInst);
                var inst2 = (GameObject)PrefabUtility.InstantiatePrefab(recPrefab, holder.transform);
                var failedChanges = AvmpInstanceRecorder.Apply(rec, inst2, avatar.transform);
                var col2 = inst2.transform.Find("Child").GetComponent<BoxCollider>();
                var joint2 = inst2.transform.Find("Child").GetComponent<FixedJoint>();
                Check(failedChanges.Count == 0, $"v0.9: apply restores every change ({string.Join(" / ", failedChanges)})");
                Check(inst2.name == "Rec_Moved" && inst2.transform.localPosition == new Vector3(1, 2, 3) && col2.size == new Vector3(2, 2, 2), "v0.9: apply restores name, position and child collider");
                Check(joint2.connectedBody == boneBody, "v0.9: apply finds the scene reference by path");

                // 参照先が scene にないときは、戻せなかった物として返す
                bone.name = "BoneRenamed";
                var inst3 = (GameObject)PrefabUtility.InstantiatePrefab(recPrefab, holder.transform);
                var failed3 = AvmpInstanceRecorder.Apply(rec, inst3, avatar.transform);
                Check(failed3.Count == 1 && failed3[0].Contains("Armature/Bone") && inst3.transform.localPosition == new Vector3(1, 2, 3), "v0.9: missing scene reference is reported, the rest is applied");

                // Module ごとに最新の 1 件
                var recVariant = new AvmpVariant { id = "rec" };
                AvmpInstanceRecorder.StoreRemoved(recVariant, rec);
                AvmpInstanceRecorder.StoreRemoved(recVariant, new AvmpInstanceRecord { module = outfit, objectName = "newer" });
                Check(recVariant.removedRecords.Count == 1 && recVariant.removedRecords[0].objectName == "newer", "v0.9: one removed record per module");
                Check(AvmpInstanceRecorder.TakeRemoved(recVariant, outfit)?.objectName == "newer" && recVariant.removedRecords.Count == 0, "v0.9: take removed record");
                Check(AvmpInstanceRecorder.FileStamp(new DateTime(2026, 12, 4, 18, 30, 5)) == "20261204-1830", "v0.9: file stamp has no colon");
            }

            // --- v0.9: 差分の反映(置く・取り除く・記録・戻す) ---
            {
                var pA = new GameObject("SyncA");
                created.Add(pA);
                var prefabA = PrefabUtility.SaveAsPrefabAsset(pA, $"{Dir}/SyncA.prefab");
                var pB = new GameObject("SyncB");
                created.Add(pB);
                new GameObject("Inner").transform.SetParent(pB.transform, false);
                var prefabB = PrefabUtility.SaveAsPrefabAsset(pB, $"{Dir}/SyncB.prefab");
                var baseAvatar = new GameObject("SyncAvatarBase");
                created.Add(baseAvatar);
                new GameObject("Armature").transform.SetParent(baseAvatar.transform, false);
                new GameObject("Body").transform.SetParent(baseAvatar.transform, false);
                var avatarPrefab = PrefabUtility.SaveAsPrefabAsset(baseAvatar, $"{Dir}/SyncAvatar.prefab");

                var sf = ScriptableObject.CreateInstance<AvatarFamily>();
                var mA = ScriptableObject.CreateInstance<AvatarModule>();
                mA.name = "SyncCommon"; mA.prefab = prefabA; mA.prefabParentPath = "Armature"; mA.prefabObjectName = "CommonThing";
                var mB = ScriptableObject.CreateInstance<AvatarModule>();
                mB.name = "SyncOutfit"; mB.prefab = prefabB;
                var mC = ScriptableObject.CreateInstance<AvatarModule>();
                mC.name = "SyncParamsOnly"; // Prefab なし
                sf.modules.AddRange(new[] { mA, mB, mC });
                sf.commonModules.Add(mA);
                var sv = new AvmpVariant { id = "s", displayName = "s" };
                sv.modules.AddRange(new[] { mB, mC });
                sf.variants.Add(sv);

                var savatar = (GameObject)PrefabUtility.InstantiatePrefab(avatarPrefab);
                created.Add(savatar);
                new GameObject("HandPlaced").transform.SetParent(savatar.transform, false);

                var plan = AvmpSceneSync.Plan(sf, sv, savatar);
                Check(plan.toPlace.SequenceEqual(new[] { mA, mB }) && plan.toRemove.Count == 0 && plan.withoutPrefab.SequenceEqual(new[] { mC }), "v0.9 sync: plan places modules with a prefab");
                var r1 = AvmpSceneSync.Sync(sf, sv, savatar);
                var instances = AvmpSceneSync.Instances(savatar);
                var instA = instances.FirstOrDefault(i => i.module == mA);
                var instB = instances.FirstOrDefault(i => i.module == mB);
                Check(instances.Count == 2 && instA != null && instB != null, "v0.9 sync: first sync places both instances");
                Check(instA != null && instA.name == "CommonThing" && instA.transform.parent.name == "Armature" && PrefabUtility.GetCorrespondingObjectFromSource(instA.gameObject) == prefabA,
                    "v0.9 sync: instance uses the module's name, parent and prefab");
                Check(r1.ops.placed.Count == 2 && r1.ops.removed.Count == 0 && r1.ops.instances.Count == 2, "v0.9 sync: ops record placed and instances");
                Check(r1.ops.nonModulePaths.SequenceEqual(new[] { "HandPlaced" }), $"v0.9 sync: non-module objects are the ones added to the avatar ({string.Join(",", r1.ops.nonModulePaths)})");
                Check(AvmpSceneSync.Plan(sf, sv, savatar).HasChanges == false, "v0.9 sync: nothing to do right after a sync");

                // 動かしてから外す → 記録が残る
                instB.transform.localPosition = new Vector3(0, 5, 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instB.transform);
                new GameObject("Ribbon").transform.SetParent(instB.transform, false);
                sv.modules.Remove(mB);
                var r2 = AvmpSceneSync.Sync(sf, sv, savatar, r1.ops);
                Check(AvmpSceneSync.Instances(savatar).Count == 1 && r2.ops.removed.Count == 1 && r2.ops.removed[0].module == mB, "v0.9 sync: removing a module removes its instance");
                Check(sv.removedRecords.Count == 1 && sv.removedRecords[0].changes.Any(c => c.propertyPath == "m_LocalPosition.y" && c.value == "5"), "v0.9 sync: removed instance's changes are kept on the scene");

                // 手で足した物の増減はヒント
                Object.DestroyImmediate(savatar.transform.Find("HandPlaced").gameObject);
                new GameObject("HandPlaced2").transform.SetParent(savatar.transform, false);

                // また入れる → 位置が戻り、ヒントが出る
                sv.modules.Add(mB);
                var r3 = AvmpSceneSync.Sync(sf, sv, savatar, r2.ops);
                var back = AvmpSceneSync.Instances(savatar).FirstOrDefault(i => i.module == mB);
                Check(back != null && back.transform.localPosition == new Vector3(0, 5, 0) && sv.removedRecords.Count == 0, "v0.9 sync: adding the module again restores its position");
                Check(r3.messages.Any(msg => msg.Contains("Ribbon")), $"v0.9 sync: hint about the added child is shown ({string.Join(" / ", r3.messages)})");
                Check(r3.ops.nonModuleAdded.SequenceEqual(new[] { "HandPlaced2" }) && r3.ops.nonModuleRemoved.SequenceEqual(new[] { "HandPlaced" }), "v0.9 sync: added / removed non-module objects are hints");

                // 消した Module のインスタンスと、同じ Module の2つ目
                var orphan = (GameObject)PrefabUtility.InstantiatePrefab(prefabA, savatar.transform);
                orphan.AddComponent<AvmpModuleInstance>().module = null;
                var dupInst = (GameObject)PrefabUtility.InstantiatePrefab(prefabB, savatar.transform);
                dupInst.AddComponent<AvmpModuleInstance>().module = mB;
                var plan4 = AvmpSceneSync.Plan(sf, sv, savatar);
                Check(plan4.toRemove.Count == 1 && plan4.toRemove[0].gameObject == orphan && plan4.duplicates.Count == 1, "v0.9 sync: instance of a deleted module is removed, a duplicate is reported");
                var r4 = AvmpSceneSync.Sync(sf, sv, savatar, r3.ops);
                Check(orphan == null && dupInst != null && r4.messages.Any(msg => msg.Contains("2 つ以上")), "v0.9 sync: duplicate is left in place with a message");
                Object.DestroyImmediate(dupInst);

                // 置き場所が見つからないときはアバター直下
                mA.prefabParentPath = "Missing/Path";
                sf.commonModules.Clear();
                AvmpSceneSync.Sync(sf, sv, savatar, r4.ops);
                sf.commonModules.Add(mA);
                sv.removedRecords.Clear();
                var r5 = AvmpSceneSync.Sync(sf, sv, savatar);
                var instA5 = AvmpSceneSync.Instances(savatar).FirstOrDefault(i => i.module == mA);
                Check(instA5 != null && instA5.transform.parent == savatar.transform && r5.messages.Any(msg => msg.Contains("Missing/Path")), "v0.9 sync: missing parent falls back to the avatar root");

                foreach (var o in new Object[] { sf, mA, mB, mC }) Object.DestroyImmediate(o);
            }

            // --- 子 Module(親の Prefab の中の部分) ---
            {
                var costume = new GameObject("PartsCostume");
                created.Add(costume);
                var arm = new GameObject("Armature");
                arm.transform.SetParent(costume.transform, false);
                arm.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMergeArmature>();
                new GameObject("Hips").transform.SetParent(arm.transform, false);
                var jacket = new GameObject("Jacket");
                jacket.transform.SetParent(costume.transform, false);
                jacket.AddComponent<MeshRenderer>();
                var shirt = new GameObject("Shirt");
                shirt.transform.SetParent(costume.transform, false);
                new GameObject("ShirtMesh").AddComponent<SkinnedMeshRenderer>().transform.SetParent(shirt.transform, false);
                new GameObject("Empty").transform.SetParent(costume.transform, false);
                var costumePrefab = PrefabUtility.SaveAsPrefabAsset(costume, $"{Dir}/PartsCostume.prefab");

                Check(AvmpEdit.PartCandidates(costumePrefab).SequenceEqual(new[] { "Jacket", "Shirt" }), $"parts: candidates are mesh-bearing direct children ({string.Join(",", AvmpEdit.PartCandidates(costumePrefab))})");

                var pf = ScriptableObject.CreateInstance<AvatarFamily>();
                Save(pf, "PartsFamily");
                var mP = AvmpEdit.CreateModule(pf, "PartsCostume");
                mP.prefab = costumePrefab;
                var pv = new AvmpVariant { id = "p", displayName = "p" };
                var pv2 = new AvmpVariant { id = "p2", displayName = "p2" };
                pf.variants.Add(pv);
                pf.variants.Add(pv2);
                AvmpEdit.SetIncluded(pf, pv, mP, true);

                // 衣装の部分も、選ぶ画面で子 Module にする
                List<AvatarModule> kids;
                var cw = AvmpAvatarPartsWindow.Open(pf, mP);
                try
                {
                    Check(cw.CostumeMode && cw.avatarPrefab == costumePrefab && cw.Candidates().SequenceEqual(AvmpEdit.PartCandidates(costumePrefab)),
                        $"parts window: a costume module lists its prefab's parts ({string.Join(", ", cw.Candidates())})");
                    var beforeCw = AvmpAvatarPartsWindow.CompletedGuiCount;
                    cw.Repaint();
                    cw.SendEvent(new Event { type = EventType.Repaint });
                    Check(AvmpAvatarPartsWindow.CompletedGuiCount > beforeCw, "parts window: draws for a costume");
                    Check(cw.selected.SetEquals(AvmpEdit.PartCandidates(costumePrefab)), "parts window: parts with a mesh are checked at first");
                    cw.selected.Clear();
                    cw.selected.Add("Jacket");
                    Check(cw.Create() == mP && pf.Children(mP).Select(k => k.partPath).SequenceEqual(new[] { "Jacket" }) && cw.Candidates().SequenceEqual(new[] { "Shirt" }),
                        "parts window: only the checked part becomes a child; it is not offered again");
                    cw.selected.Add("Shirt");
                    cw.Create();
                    kids = pf.Children(mP).ToList();
                }
                finally { cw.Close(); }
                var cJ = kids.FirstOrDefault(k => k.partPath == "Jacket");
                var cS = kids.FirstOrDefault(k => k.partPath == "Shirt");
                Check(kids.Count == 2 && cJ != null && cS != null && cJ.parent == mP && pf.Children(mP).SequenceEqual(kids), "parts: child modules point at the parent and its parts");
                Check(pv.modules.Contains(cJ) && pv.modules.Contains(cS) && !pv2.modules.Contains(cJ), "parts: children are enabled where the parent is");
                Check(AvmpEdit.CreateChildModules(pf, mP, new[] { "Jacket" }).Count == 0, "parts: an existing part is not made twice");

                AvmpEdit.SetIncluded(pf, pv, cJ, false);
                Check(!pf.ResolveModules(pv).Contains(cJ) && pf.ResolveModules(pv).Contains(cS), "parts: a disabled child is not resolved");

                // 子だけ有効でも、親が無効なら働かない
                AvmpEdit.SetIncluded(pf, pv2, cS, true);
                Check(AvmpEdit.IsIncluded(pf, pv2, cS) && AvmpEdit.ParentDisabled(pf, pv2, cS) && !pf.ResolveModules(pv2).Contains(cS), "parts: a child without its parent is listed but not resolved");
                AvmpEdit.SetIncluded(pf, pv2, mP, true);
                Check(pf.ResolveModules(pv2).Contains(cJ) && pf.ResolveModules(pv2).Contains(cS), "parts: enabling the parent enables all its children");
                AvmpEdit.SetIncluded(pf, pv2, mP, false);

                // 編集用 scene: 無効な部分は非表示・EditorOnly
                var pavatar = new GameObject("PartsAvatar");
                created.Add(pavatar);
                var ps1 = AvmpSceneSync.Sync(pf, pv, pavatar);
                var pinst = AvmpSceneSync.Instances(pavatar).SingleOrDefault(i => i.module == mP);
                var pj = pinst != null ? pinst.transform.Find("Jacket") : null;
                var psh = pinst != null ? pinst.transform.Find("Shirt") : null;
                Check(pj != null && !pj.gameObject.activeSelf && pj.CompareTag("EditorOnly") && pj.GetComponent<AvmpDisabledPart>()?.module == cJ
                    && psh != null && psh.gameObject.activeSelf && psh.GetComponent<AvmpDisabledPart>() == null, "parts: sync hides a disabled part");
                Check(ps1.ops.partsHidden.SequenceEqual(new[] { cJ }) && ps1.ops.hiddenParts.SequenceEqual(new[] { cJ }), "parts: ops record the hidden part");
                Check(!ps1.ops.instances[0].changes.Any(c => c.propertyPath == "m_IsActive" || c.propertyPath == "m_TagString")
                    && !ps1.ops.instances[0].hints.Any(h => h.Contains("AvmpDisabledPart")), "parts: hiding is not recorded as a change of the instance");
                Check(!ps1.messages.Any(), $"parts: no messages ({string.Join(" / ", ps1.messages)})");
                Check(AvmpEditSceneGenerator.Describe(ps1.ops).Contains("隠した部分"), "parts: description lists the hidden part");

                // 手で消した表示が戻っていても(ロールバックなど)、もう一度隠す
                pj.gameObject.SetActive(true);
                var ps2 = AvmpSceneSync.Sync(pf, pv, pavatar, ps1.ops);
                Check(!pj.gameObject.activeSelf && ps2.ops.partsHidden.Count == 0, "parts: a part shown again by hand is hidden again");

                AvmpEdit.SetIncluded(pf, pv, cJ, true);
                var ps3 = AvmpSceneSync.Sync(pf, pv, pavatar, ps2.ops);
                Check(pj.gameObject.activeSelf && pj.CompareTag("Untagged") && pj.GetComponent<AvmpDisabledPart>() == null && ps3.ops.partsShown.SequenceEqual(new[] { cJ }) && ps3.ops.hiddenParts.Count == 0,
                    "parts: enabling the child shows the part again");
                AvmpEdit.SetIncluded(pf, pv, cJ, false);
                AvmpSceneSync.Sync(pf, pv, pavatar, ps3.ops);

                // ビルド: 無効な部分と、それだけを切り替える Menu Item を取り除く。有効な部分は隠したままでも戻す
                var bavatar = new GameObject("PartsBuildAvatar");
                created.Add(bavatar);
                bavatar.AddComponent<VRCAvatarDescriptor>();
                var binst = (GameObject)PrefabUtility.InstantiatePrefab(costumePrefab, bavatar.transform);
                GameObject Toggle(string name, string target)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(binst.transform, false);
                    go.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuItem>();
                    var t = go.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarObjectToggle>();
                    var r = new nadena.dev.modular_avatar.core.AvatarObjectReference();
                    r.Set(binst.transform.Find(target).gameObject);
                    t.Objects = new List<nadena.dev.modular_avatar.core.ToggledObject> { new nadena.dev.modular_avatar.core.ToggledObject { Object = r, Active = true } };
                    return go;
                }
                Toggle("JacketToggle", "Jacket");
                Toggle("ShirtToggle", "Shirt");
                AvmpParts.Apply(pf, binst, mP, new List<AvatarModule> { mP }, null, null, null); // 両方隠した状態から
                var removedItems = AvmpParts.ApplyForBuild(pf, binst, mP, pf.ResolveModules(pv).ToList());
                Check(removedItems == 1 && binst.transform.Find("Jacket") == null && binst.transform.Find("JacketToggle") == null
                    && binst.transform.Find("ShirtToggle") != null, "parts: build removes the disabled part and its menu item");
                var bs = binst.transform.Find("Shirt");
                Check(bs != null && bs.gameObject.activeSelf && bs.CompareTag("Untagged") && bs.GetComponent<AvmpDisabledPart>() == null, "parts: build restores an enabled part that was hidden");

                // カード: 親を開くと子のカードが後ろに並ぶ
                var pw = AvmpWindow.Open(pf);
                var repaint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                pw.commonSelected = false; pw.selectedVariantId = "p";
                pw.partsOpen.Clear();
                repaint?.Invoke(pw, null); repaint?.Invoke(pw, null);
                Check(pw.ShownCardModules().SequenceEqual(new[] { mP }), $"parts: children are folded under the parent ({string.Join(",", pw.ShownCardModules().Select(m => m.name))})");
                pw.partsOpen.Add(mP);
                repaint?.Invoke(pw, null);
                Check(pw.ShownCardModules().SequenceEqual(new[] { mP, cJ, cS }), "parts: opening the parent shows its children after it");
                pw.Close();

                AvmpEdit.RemoveFromLibrary(pf, mP);
                Check(!pf.AllModules().Any(), "parts: removing the parent removes its children");
            }

            // --- Module の書き出し・一括アップロードの対象 ---
            {
                var ef = ScriptableObject.CreateInstance<AvatarFamily>();
                var eGo = new GameObject("ExpPrefab");
                created.Add(eGo);
                var eMat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(eMat, $"{Dir}/ExpMat.mat");
                eGo.AddComponent<MeshRenderer>().sharedMaterial = eMat;
                var ePrefab = PrefabUtility.SaveAsPrefabAsset(eGo, $"{Dir}/ExpPrefab.prefab");
                var eParent = ScriptableObject.CreateInstance<AvatarModule>();
                eParent.prefab = ePrefab;
                AssetDatabase.CreateAsset(eParent, $"{Dir}/ExpParent.asset");
                var eChild = ScriptableObject.CreateInstance<AvatarModule>();
                eChild.parent = eParent;
                eChild.partPath = "Part";
                AssetDatabase.CreateAsset(eChild, $"{Dir}/ExpChild.asset");
                var eOther = ScriptableObject.CreateInstance<AvatarModule>();
                AssetDatabase.CreateAsset(eOther, $"{Dir}/ExpOther.asset");
                ef.modules.AddRange(new[] { eParent, eChild, eOther });

                var closure = MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.Closure(ef, new[] { eChild });
                Check(closure.Count == 2 && closure.Contains(eParent) && closure.Contains(eChild), "export: a child brings its parent");
                Check(MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.Closure(ef, new[] { eParent }).Contains(eChild), "export: a parent brings its children");
                var items = MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.Collect(closure);
                var kinds = items.ToDictionary(i => i.path, i => i.kind);
                Check(kinds.TryGetValue($"{Dir}/ExpParent.asset", out var k1) && k1 == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Module
                      && kinds.TryGetValue($"{Dir}/ExpPrefab.prefab", out var k2) && k2 == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Asset
                      && kinds.TryGetValue($"{Dir}/ExpMat.mat", out var k3) && k3 == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Asset
                      && !kinds.ContainsKey($"{Dir}/ExpOther.asset"),
                    $"export: modules and their dependencies are listed ({string.Join(", ", items.Select(i => $"{i.path}:{i.kind}"))})");
                Check(items.Where(i => i.kind == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Asset).All(i => i.include)
                      && MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.KindOf("Assets/X/a.cs") == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Code
                      && MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.KindOf("Assets/X/s.shader") == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Code
                      && MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.KindOf("Packages/x/a.prefab") == MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Package
                      && MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.Group("Assets/Shop/Item/a.prefab") == "Assets/Shop",
                    "export: assets start included; scripts, shaders and packages are told apart");
                var pkg = Path.Combine(Application.temporaryCachePath, "avmp_export_test.unitypackage");
                if (File.Exists(pkg)) File.Delete(pkg);
                items.First(i => i.path == $"{Dir}/ExpMat.mat").include = false;
                var exported = MonakaLabo.AVMP.Editor.Share.AvmpModuleExport.Export(items, pkg);
                Check(File.Exists(pkg) && new FileInfo(pkg).Length > 0 && exported == items.Count(i => i.include && i.kind != MonakaLabo.AVMP.Editor.Share.AvmpExportKind.Package),
                    $"export: writes a unitypackage with the chosen files ({exported})");
                if (File.Exists(pkg)) File.Delete(pkg);

                var exportWin = MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Open(ef, eChild);
                try
                {
                    var eRepaint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    foreach (var st in new[] { MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Step.Modules, MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Step.Files, MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Step.Confirm })
                    {
                        exportWin.ShowStep(st);
                        var before = MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.CompletedGuiCount;
                        eRepaint?.Invoke(exportWin, null);
                        Check(MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.CompletedGuiCount > before, $"export window: draws step {st}");
                    }
                }
                finally { exportWin.Close(); }

                // 前の回が途中で止まって残した、保存していない新しい scene を閉じる(新しい scene を足せなくなるため)
                for (var si = UnityEngine.SceneManagement.SceneManager.sceneCount - 1; si >= 0; si--)
                {
                    var stray = UnityEngine.SceneManagement.SceneManager.GetSceneAt(si);
                    if (string.IsNullOrEmpty(stray.path) && UnityEngine.SceneManagement.SceneManager.sceneCount > 1) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(stray, true);
                }
                // 一括アップロードの対象: 編集用 scene と Blueprint ID があり、ID が重ならない物だけ
                var upScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(upScene, $"{Dir}/UpTest.unity");
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(upScene, true);
                var upAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/UpTest.unity");
                AvmpVariant UpVariant(string id, bool edit, string bp) => new AvmpVariant { id = id, sceneHint = upAsset, originalScene = edit ? upAsset : null, knownBlueprintId = bp };
                ef.variants.AddRange(new[] { UpVariant("noEdit", false, "avtr_1"), UpVariant("noId", true, ""), UpVariant("dupA", true, "avtr_d"), UpVariant("dupB", true, "avtr_d"), UpVariant("ok", true, "avtr_ok") });
                var targets = MonakaLabo.AVMP.Editor.Upload.AvmpBatchUpload.Targets(ef).ToDictionary(t => t.variant.id);
                Check(targets["noEdit"].problem.Contains("編集用 scene") && targets["noId"].problem.Contains("Blueprint ID がありません")
                      && targets["dupA"].problem.Contains("dupB") && targets["dupB"].problem.Contains("dupA")
                      && string.IsNullOrEmpty(targets["ok"].problem) && targets["ok"].selected && !targets["dupA"].selected,
                    $"upload: only scenes with an edit scene and a unique Blueprint ID are chosen ({string.Join(" / ", targets.Values.Select(t => $"{t.variant.id}:{t.problem}"))})");
                var upWin = MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Open(ef);
                try
                {
                    var uRepaint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    foreach (var st in new[] { MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Step.Targets, MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Step.Agreement, MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Step.Upload })
                    {
                        upWin.step = st;
                        var before = MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.CompletedGuiCount;
                        uRepaint?.Invoke(upWin, null);
                        Check(MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.CompletedGuiCount > before, $"upload window: draws step {st}");
                    }
                }
                finally { upWin.Close(); }
                Object.DestroyImmediate(ef);
            }

            // --- v0.9: 編集用 scene の生成・再生成(scene ファイルを使う) ---
            AvmpEditSceneGenerator.Folder = $"{Dir}/AVMPscenes";
            try
            {
                CheckEditSceneBinding(Check);
                CheckNotPrefabInstances(Check);
                CheckAvatarReferences(Check);
                CheckNestedMorePage(Check);

                var gA = new GameObject("GenA");
                created.Add(gA);
                var genPrefabA = PrefabUtility.SaveAsPrefabAsset(gA, $"{Dir}/GenA.prefab");
                var gB = new GameObject("GenB");
                created.Add(gB);
                var genPrefabB = PrefabUtility.SaveAsPrefabAsset(gB, $"{Dir}/GenB.prefab");
                var gf = ScriptableObject.CreateInstance<AvatarFamily>();
                AssetDatabase.CreateAsset(gf, $"{Dir}/Gen.family.asset");
                var gmA = ScriptableObject.CreateInstance<AvatarModule>();
                gmA.prefab = genPrefabA;
                AssetDatabase.CreateAsset(gmA, $"{Dir}/GenCommon.asset");
                var gmB = ScriptableObject.CreateInstance<AvatarModule>();
                gmB.prefab = genPrefabB;
                AssetDatabase.CreateAsset(gmB, $"{Dir}/GenOutfit.asset");
                gf.modules.AddRange(new[] { gmA, gmB });
                gf.commonModules.Add(gmA);

                var srcScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
                var gAvatar = new GameObject("GenAvatar");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gAvatar, srcScene);
                gAvatar.AddComponent<VRCAvatarDescriptor>();
                var gBinding = gAvatar.AddComponent<AvmpVariantBinding>();
                gBinding.family = gf;
                gBinding.variantId = "g";
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(srcScene, $"{Dir}/GenSrc.unity");
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(srcScene, true);
                var gv = new AvmpVariant { id = "g", displayName = "GenScene", sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/GenSrc.unity") };
                gv.modules.Add(gmB);
                gf.variants.Add(gv);
                EditorUtility.SetDirty(gf);

                var pre = AvmpEditSceneGenerator.Preview(gf).Single();
                Check(pre.firstTime && pre.destPath == $"{Dir}/AVMPscenes/GenSrc.unity" && pre.add.Count == 2 && string.IsNullOrEmpty(pre.problem), $"v0.9 generate: preview of the first generation ({pre.destPath} / {pre.problem})");
                var rep1 = AvmpEditSceneGenerator.Run(gf);
                Check(rep1.errors.Count == 0, $"v0.9 generate: no errors ({string.Join(" / ", rep1.errors)})");
                Check(gv.HasEditScene && AssetDatabase.GetAssetPath(gv.sceneHint) == $"{Dir}/AVMPscenes/GenSrc.unity" && AssetDatabase.GetAssetPath(gv.originalScene) == $"{Dir}/GenSrc.unity" && !string.IsNullOrEmpty(gv.generatedAt),
                    "v0.9 generate: scene is copied and the family points to the copy");
                Check(gf.history != null && gf.history.entries.Count == 1 && gf.history.entries[0].kind == AvmpHistoryKind.Generate && System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(gf.history)).Replace('\\', '/') == System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(gf)).Replace('\\', '/'),
                    $"v0.9 generate: history asset with one Generate entry, next to the family ({AssetDatabase.GetAssetPath(gf.history)})");
                {
                    // 前の版の置き場所(編集用 scene のフォルダ)にある履歴は、Family の隣へ移す
                    var nextTo = AssetDatabase.GetAssetPath(gf.history);
                    var old = $"{Dir}/AVMPscenes/{System.IO.Path.GetFileName(nextTo)}";
                    AssetDatabase.MoveAsset(nextTo, old);
                    var moved = AvmpEditSceneGenerator.MoveHistoryNextToFamily(gf);
                    Check(moved == nextTo && AssetDatabase.GetAssetPath(gf.history) == nextTo && gf.history.entries.Count == 1 && AvmpEditSceneGenerator.MoveHistoryNextToFamily(gf) == null,
                        $"v0.9 history: an old history in the scene folder is moved next to the family ({moved})");
                }
                Check(!UnityEngine.SceneManagement.SceneManager.GetSceneByPath($"{Dir}/AVMPscenes/GenSrc.unity").isLoaded, "v0.9 generate: scene opened for the run is closed again");
                Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv) && !AvmpEditSceneGenerator.Preview(gf).Single().HasChanges, "v0.9 generate: nothing to do right after generating");
                {
                    // 開いている編集用 scene でインスタンスを手で消したら、記録ではなく実物で判断して置き直す対象にする
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"{Dir}/AVMPscenes/GenSrc.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    try
                    {
                        AvmpEditSceneCheck.ClearCache();
                        Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "v0.9 generate: open scene with every instance needs nothing");
                        Object.DestroyImmediate(sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).First(i => i.module == gmB).gameObject);
                        AvmpEditSceneCheck.ClearCache();
                        var hand = AvmpEditSceneGenerator.Preview(gf).Single();
                        Check(AvmpEditSceneGenerator.NeedsRegenerate(gf, gv) && hand.HasChanges && hand.add.SequenceEqual(new[] { gmB }) && hand.remove.Count == 0,
                            $"v0.9 generate: a hand-deleted instance in the open scene is placed again (add {string.Join(",", hand.add.Select(m => m.name))})");
                    }
                    finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
                    AvmpEditSceneCheck.ClearCache();
                    Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "v0.9 generate: closed scene goes back to the record");
                }

                int CountInstances(string path)
                {
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    try { return sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).Count(); }
                    finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
                }
                Check(CountInstances($"{Dir}/AVMPscenes/GenSrc.unity") == 2 && CountInstances($"{Dir}/GenSrc.unity") == 0, "v0.9 generate: instances are saved in the copy, the original is untouched");

                gv.modules.Remove(gmB);
                Check(AvmpEditSceneGenerator.NeedsRegenerate(gf, gv) && AvmpEditSceneGenerator.Preview(gf).Single().remove.SequenceEqual(new[] { gmB }), "v0.9 generate: removing a module needs a regeneration");
                {
                    // 取り除く Module に記録では戻せない変更(追加した子)があれば、再生成の前に聞く
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"{Dir}/AVMPscenes/GenSrc.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    var instB = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).First(i => i.module == gmB);
                    new GameObject("HandAdded").transform.SetParent(instB.transform, false);
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                }
                List<string> asked = null;
                var repCancel = AvmpEditSceneGenerator.Run(gf, null, (v, lost) => { asked = lost; return AvmpBackupChoice.Cancel; });
                Check(asked != null && asked.Any(l => l.Contains("GenOutfit") && l.Contains("追加した子 GameObject: HandAdded")),
                    $"v0.9 regenerate: asks before removing an instance with changes it cannot record ({string.Join(" / ", asked ?? new List<string>())})");
                Check(repCancel.entry == null && gf.history.entries.Count == 1 && CountInstances($"{Dir}/AVMPscenes/GenSrc.unity") == 2,
                    "v0.9 regenerate: cancel leaves the scene and the history as they are");
                var repBackup = AvmpEditSceneGenerator.Run(gf, null, (v, lost) => AvmpBackupChoice.Backup);
                var regenBackups = AvmpRollback.Backups(gf).Where(b => b.zipPath.StartsWith($"{AvmpRollback.BackupFolder(gf)}/GenSrc_regenerate_")).ToList();
                Check(repBackup.errors.Count == 0 && regenBackups.Count == 1 && AvmpRollback.EntryOf(gf, regenBackups[0]) == 1
                      && repBackup.scenes.Any(s => s.lines.Any(l => l.Contains("バックアップしました"))),
                    $"v0.9 regenerate: backs up first and the backup belongs to the regeneration ({string.Join(" / ", repBackup.errors)})");
                // 以降のテストのために、この再生成とバックアップを無かったことにする
                foreach (var rb in regenBackups) AssetDatabase.DeleteAsset(rb.zipPath);
                {
                    var restore = AvmpRollback.Run(gf, 0, false, new[] { "g" });
                    gf.history.entries.RemoveRange(1, gf.history.entries.Count - 1);
                    gv.modules.Remove(gmB);
                    gv.removedRecords.Clear();
                    Check(restore.errors.Count == 0 && CountInstances($"{Dir}/AVMPscenes/GenSrc.unity") == 2,
                        $"v0.9 regenerate: test reset ({string.Join(" / ", restore.errors)})");
                }
                var rep2 = AvmpEditSceneGenerator.Run(gf);
                Check(rep2.errors.Count == 0 && gf.history.entries.Count == 2 && gf.history.entries[1].kind == AvmpHistoryKind.Regenerate && gf.history.entries[1].summary.Contains("−GenOutfit"),
                    $"v0.9 generate: regeneration is recorded ({rep2.entry?.summary})");
                Check(CountInstances($"{Dir}/AVMPscenes/GenSrc.unity") == 1 && gv.removedRecords.Count == 1, "v0.9 generate: regeneration removed the instance and kept its record");
                Check(AvmpEditSceneGenerator.Preview(gf).Single().HasChanges == false, "v0.9 generate: preview uses the last history entry");
                {
                    // Prefab の無い Module の切替は、scene の変更は無いが、対象として出す
                    var gmFx = ScriptableObject.CreateInstance<AvatarModule>();
                    gmFx.name = "GenFxOnly";
                    gf.modules.Add(gmFx);
                    gv.modules.Add(gmFx);
                    var fxPre = AvmpEditSceneGenerator.Preview(gf).Single();
                    Check(!fxPre.HasChanges && fxPre.withoutPrefab.SequenceEqual(new[] { gmFx }) && !AvmpEditSceneGenerator.NeedsRegenerate(gf, gv),
                        "v0.9 generate: toggling a module without a prefab needs no regeneration but is listed");
                    gv.modules.Remove(gmFx);
                    gf.modules.Remove(gmFx);
                    Check(AvmpEditSceneGenerator.Preview(gf).Single().withoutPrefab.Count == 0, "v0.9 generate: nothing listed when the setting is back");
                    UnityEngine.Object.DestroyImmediate(gmFx);
                }

                // 検証: 閉じているときは記録と設定を比べる
                bool HasIssue(AvmpSeverity sev, string text) => AvmpValidator.Validate(gf).Any(i => i.severity == sev && i.message.Contains(text));
                Check(!HasIssue(AvmpSeverity.Warning, "GenScene:"), "v0.9 check: no edit scene warning when it matches");
                gv.modules.Add(gmB);
                Check(HasIssue(AvmpSeverity.Warning, "反映されていません"), "v0.9 check: closed edit scene that needs a regeneration is warned");
                gv.modules.Remove(gmB);
                // 開いているときは中を見る(残った・重複・足りない)
                var openSc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"{Dir}/AVMPscenes/GenSrc.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
                try
                {
                    var openAvatar = openSc.GetRootGameObjects().First(r => r.name == "GenAvatar");
                    var keptA = AvmpSceneSync.Instances(openAvatar).Single(i => i.module == gmA);
                    var dupA = UnityEngine.Object.Instantiate(keptA.gameObject, openAvatar.transform);
                    var stray = new GameObject("Stray");
                    stray.transform.SetParent(openAvatar.transform);
                    stray.AddComponent<AvmpModuleInstance>().module = gmB;
                    AvmpEditSceneCheck.ClearCache();
                    Check(HasIssue(AvmpSeverity.Warning, "scene に入っています: GenOutfit"), "v0.9 check: an instance of a not-included module is warned");
                    Check(HasIssue(AvmpSeverity.Warning, "GenCommon のインスタンスが 2 個"), "v0.9 check: duplicate instances are warned");
                    UnityEngine.Object.DestroyImmediate(dupA);
                    // Prefab のインスタンスの GameObject を消すと後のテストの Undo が乱れるので、目印だけ外す
                    UnityEngine.Object.DestroyImmediate(keptA);
                    AvmpEditSceneCheck.ClearCache();
                    Check(HasIssue(AvmpSeverity.Warning, "scene にありません: GenCommon"), "v0.9 check: a missing instance is warned");
                }
                finally
                {
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(openSc, true);
                    AvmpEditSceneCheck.ClearCache();
                }
                var keepHint = gv.sceneHint;
                gv.sceneHint = null;
                Check(HasIssue(AvmpSeverity.Error, "編集用 scene が見つかりません"), "v0.9 check: a lost edit scene is an error");
                gv.sceneHint = keepHint;

                // ロールバック: 手で動かした位置と入れ外しを、生成した時点に戻す(バックアップ付き)
                Vector3? PosOfA(string path)
                {
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    try
                    {
                        var inst = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).FirstOrDefault(i => i.module == gmA);
                        return inst != null ? inst.transform.localPosition : (Vector3?)null;
                    }
                    finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
                }
                var editPath = $"{Dir}/AVMPscenes/GenSrc.unity";
                {
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(editPath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).First(i => i.module == gmA).transform.localPosition = new Vector3(1, 2, 3);
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                }
                // 共通 Module は戻さないので、当時と違えば再生成で変わることを知らせる
                gf.commonModules.Remove(gmA);
                Check(AvmpRollback.Preview(gf, 0).Single().afterRegenerate.SequenceEqual(new[] { "−GenCommon" }), "v0.9 rollback: a common module that changed since is noted");
                gf.commonModules.Add(gmA);
                Check(AvmpRollback.Run(gf, 0, false, new[] { "nothing" }).errors.Any(x => x.Contains("選ばれていません")) && gf.history.entries.Count == 2,
                    "v0.9 rollback: nothing happens when no scene is chosen");
                var rbPre = AvmpRollback.Preview(gf, 0).Single();
                Check(rbPre.add.SequenceEqual(new[] { gmB }) && rbPre.remove.Count == 0 && rbPre.restore.SequenceEqual(new[] { gmA }) && string.IsNullOrEmpty(rbPre.problem),
                    "v0.9 rollback: preview to the first generation (+GenOutfit, restore GenCommon)");
                var rbRep = AvmpRollback.Run(gf, 0, true, new[] { "g" });
                Check(rbRep.errors.Count == 0, $"v0.9 rollback: no errors ({string.Join(" / ", rbRep.errors)})");
                Check(gv.modules.Contains(gmB) && gf.history.entries.Count == 3 && gf.history.entries[2].kind == AvmpHistoryKind.Rollback,
                    "v0.9 rollback: settings are restored and a Rollback entry is added");
                Check(gf.history.entries[2].targetAt == gf.history.entries[0].at && AvmpRollback.TargetIndex(gf.history, 2) == 0 && gf.history.entries[2].summary.StartsWith("GenScene を "),
                    $"v0.9 rollback: the entry points to where it went back ({gf.history.entries[2].summary})");
                Check(gf.commonModules.SequenceEqual(new[] { gmA }), "v0.9 rollback: the common module list is left as it is");
                Check(CountInstances(editPath) == 2 && PosOfA(editPath) == Vector3.zero, $"v0.9 rollback: instances and the moved position are restored ({PosOfA(editPath)})");
                Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "v0.9 rollback: no regeneration needed afterwards");
                var backups = AvmpRollback.Backups(gf);
                Check(backups.Count == 1 && backups[0].variantId == "g" && backups[0].historyIndex == 1 && backups[0].zipPath.StartsWith($"{AvmpRollback.BackupFolder(gf)}/GenSrc_rollback_"),
                    $"v0.9 rollback: the scene is backed up as a zip ({backups.FirstOrDefault()?.zipPath})");
                var rsRep = AvmpRollback.RestoreBackup(gf, backups[0], true);
                Check(rsRep.errors.Count == 0 && CountInstances(editPath) == 1 && PosOfA(editPath) == new Vector3(1, 2, 3),
                    $"v0.9 backup: restoring brings back the scene ({string.Join(" / ", rsRep.errors)})");
                // 復元の前に、今の scene もバックアップできる(ロールバックしなくても)
                var afterRestore = AvmpRollback.Backups(gf);
                Check(afterRestore.Count == 2 && afterRestore.Any(b => b.zipPath.StartsWith($"{AvmpRollback.BackupFolder(gf)}/GenSrc_restore_")),
                    $"v0.9 backup: restore can back up the current scene first ({string.Join(", ", afterRestore.Select(b => b.zipPath))})");
                {
                    // 前の版の置き場所(編集用 scene のフォルダの backup/)にあるバックアップは、Family の隣へ移す
                    var b0 = afterRestore[0].zipPath;
                    if (!AssetDatabase.IsValidFolder(AvmpRollback.OldBackupFolder)) AssetDatabase.CreateFolder(AvmpEditSceneGenerator.Folder, "backup");
                    var oldPath = $"{AvmpRollback.OldBackupFolder}/{System.IO.Path.GetFileName(b0)}";
                    AssetDatabase.MoveAsset(b0, oldPath);
                    var seenOld = AvmpRollback.Backups(gf).Count(b => b.zipPath == oldPath) == 1;
                    var movedCount = AvmpRollback.MoveBackupsNextToFamily(gf);
                    Check(seenOld && movedCount == 1 && System.IO.File.Exists(b0) && !AssetDatabase.IsValidFolder(AvmpRollback.OldBackupFolder) && AvmpRollback.Backups(gf).Count == 2
                          && b0.StartsWith(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(gf)).Replace('\\', '/') + "/"),
                        $"v0.9 backup: old backups are moved next to the family and the old folder is removed ({movedCount}, {b0})");
                }
                Check(!gv.modules.Contains(gmB) && gf.history.entries.Count == 4 && !AvmpEditSceneGenerator.NeedsRegenerate(gf, gv),
                    "v0.9 backup: the scene's settings come back too and it is recorded");
                Check(gf.history.entries[3].kind == AvmpHistoryKind.Restore && AvmpRollback.TargetIndex(gf.history, 3) == 1 && AvmpRollback.EntryOf(gf, backups[0]) == 2,
                    "v0.9 history: a restore is its own kind, and the backup hangs under the rollback it was taken for");
                // 古い記録: 復元もロールバックとして残っていて、戻した先は要約にだけある
                gf.history.entries.Add(new AvmpHistoryEntry { at = "2099-01-01 00:00:00", kind = AvmpHistoryKind.Rollback, summary = $"{gf.history.entries[0].at} の状態にロールバックした: GenScene: 変更無し" });
                gf.history.entries.Add(new AvmpHistoryEntry { at = "2099-01-01 00:00:01", kind = AvmpHistoryKind.Rollback, summary = "GenScene: バックアップ x.zip から復元した" });
                Check(AvmpRollback.TargetIndex(gf.history, 4) is var oldT && oldT >= 0 && gf.history.entries[oldT].at == gf.history.entries[0].at && AvmpRollback.KindOf(gf.history.entries[4]) == AvmpHistoryKind.Rollback && AvmpRollback.KindOf(gf.history.entries[5]) == AvmpHistoryKind.Restore,
                    "v0.9 history: old entries are read from the summary");
                {
                    var hErrors = new List<string>();
                    Application.LogCallback hLog = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) hErrors.Add(msg); };
                    Application.logMessageReceived += hLog;
                    var hw = AvmpHistoryWindow.Open(gf);
                    var hRepaint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    try
                    {
                        foreach (var (sel, filter) in new[] { (-1, (string)null), (0, null), (2, null), (0, "g"), (-1, "missing") })
                        {
                            hErrors.Clear();
                            hw.selected = sel;
                            hw.sceneFilter = filter;
                            var before = AvmpHistoryWindow.CompletedGuiCount;
                            hRepaint?.Invoke(hw, null);
                            hRepaint?.Invoke(hw, null);
                            Check(AvmpHistoryWindow.CompletedGuiCount > before && hErrors.Count == 0, $"v0.9 history window: draws the timeline (open {sel}, scene {filter ?? "all"}) {string.Join(" | ", hErrors)}");
                        }
                    }
                    finally
                    {
                        Application.logMessageReceived -= hLog;
                        hw.Close();
                    }
                }
                gf.history.entries.RemoveRange(4, 2);

                // 名前を変えても履歴は同じ Module を指す。消したら記録した名前
                Check(AvmpEditSceneGenerator.ModuleName(gf.history.entries[1].scenes[0].removed[0]) == "GenOutfit", "v0.9 history: module name comes from the asset");
                var deletedRecord = new AvmpInstanceRecord { module = null, moduleName = "OldName" };
                Check(AvmpEditSceneGenerator.ModuleName(deletedRecord) == "(削除済み)OldName", "v0.9 history: deleted module shows the recorded name");

                {
                    // アバター本体の部分(最初から付いている服)を子 Module にして、scene ごとに無効化する
                    var apScenePath = $"{Dir}/AVMPscenes/GenSrc.unity";
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    var av = sc.GetRootGameObjects().First(r => r.name == "GenAvatar");
                    var jacket = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    jacket.name = "BaseJacket";
                    jacket.transform.SetParent(av.transform, false);
                    new GameObject("Armature").transform.SetParent(av.transform, false);
                    var cands = AvmpEdit.AvatarPartCandidates(av);
                    Check(cands.Contains("BaseJacket") && !cands.Contains("Armature") && !cands.Any(c => av.transform.Find(c).GetComponentInChildren<AvmpModuleInstance>(true) != null),
                        $"avatar parts: candidates are the avatar's own children ({string.Join(", ", cands)})");
                    // アバターの Prefab(scene のアバターはそのインスタンスではないが、部分は名前で探す)
                    // 素体(口パクのメッシュを含む部分)は、最初のチェックから外す
                    var face = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    face.name = "Face";
                    face.transform.SetParent(av.transform, false);
                    var faceSmr = new GameObject("FaceMesh").AddComponent<SkinnedMeshRenderer>();
                    faceSmr.transform.SetParent(face.transform, false);
                    av.GetComponent<VRCAvatarDescriptor>().VisemeSkinnedMesh = faceSmr;
                    var bodyPart = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bodyPart.name = "Body_base";
                    bodyPart.transform.SetParent(av.transform, false);
                    // 顔(BlendShape とマテリアルを弄る部分。状態の Module のテスト用。scene に残す)
                    var bodyMesh = new Mesh { name = "GenBodyMesh", vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
                    bodyMesh.AddBlendShapeFrame("Eye", 100, new[] { Vector3.up, Vector3.up, Vector3.up }, null, null);
                    AssetDatabase.CreateAsset(bodyMesh, $"{Dir}/GenBodyMesh.asset");
                    var matA = new Material(Shader.Find("Standard")) { name = "GenMatA" };
                    var matB = new Material(Shader.Find("Standard")) { name = "GenMatB" };
                    AssetDatabase.CreateAsset(matA, $"{Dir}/GenMatA.mat");
                    AssetDatabase.CreateAsset(matB, $"{Dir}/GenMatB.mat");
                    var bodySmr = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
                    bodySmr.transform.SetParent(av.transform, false);
                    bodySmr.sharedMesh = bodyMesh;
                    bodySmr.sharedMaterials = new[] { matA };
                    var avPrefabGo = Object.Instantiate(av);
                    foreach (var apInst in avPrefabGo.GetComponentsInChildren<AvmpModuleInstance>(true)) Object.DestroyImmediate(apInst.gameObject);
                    var avPrefab = PrefabUtility.SaveAsPrefabAsset(avPrefabGo, $"{Dir}/GenAvatarPrefab.prefab");
                    Object.DestroyImmediate(avPrefabGo);
                    av.GetComponent<VRCAvatarDescriptor>().VisemeSkinnedMesh = null;
                    Object.DestroyImmediate(face);
                    Object.DestroyImmediate(bodyPart);
                    var apWin = AvmpAvatarPartsWindow.Open(gf);
                    try
                    {
                        Check(apWin.avatarPrefab == null && AvmpEdit.SourcePrefab(av) == null, "avatar parts: no prefab is filled in for an avatar that is not a prefab instance");
                        apWin.avatarPrefab = avPrefab;
                        apWin.SelectDefaults();
                        Check(apWin.selected.SetEquals(new[] { "BaseJacket" }), $"avatar parts: parts with a mesh are checked at first, the body is not ({string.Join(", ", apWin.selected)})");
                        Check(apWin.Candidates().SequenceEqual(new[] { "BaseJacket", "Face", "Body_base", "Body" }), $"avatar parts: window lists the prefab's parts ({string.Join(", ", apWin.Candidates())})");
                        var beforeGui = AvmpAvatarPartsWindow.CompletedGuiCount;
                        apWin.Repaint();
                        apWin.SendEvent(new Event { type = EventType.Repaint });
                        Check(AvmpAvatarPartsWindow.CompletedGuiCount > beforeGui, "avatar parts: window draws");
                        apWin.moduleName = "GenBase";
                        apWin.selected.Add("BaseJacket");
                        var apParent = apWin.Create();
                        var apChild = gf.Children(apParent).Single();
                        Check(apParent.IsAvatarParts && apParent.avatarPrefab == avPrefab && gf.commonModules.Contains(apParent) && gf.commonModules.Contains(apChild) && apChild.partPath == "BaseJacket",
                            "avatar parts: parent and child are made and enabled in the common part");
                        Check(!apWin.Candidates().Contains("BaseJacket"), "avatar parts: a part already made is not offered again");
                        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "avatar parts: nothing to regenerate while the part is shown");

                        gv.excludedCommon.Add(apChild);
                        Check(AvmpEditSceneGenerator.NeedsRegenerate(gf, gv) && AvmpEditSceneGenerator.Preview(gf).Single().remove.SequenceEqual(new[] { apChild }),
                            "avatar parts: disabling the part per scene needs a regeneration");
                        var apRep = AvmpEditSceneGenerator.Run(gf);
                        sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                        av = sc.GetRootGameObjects().First(r => r.name == "GenAvatar");
                        var jt = av.transform.Find("BaseJacket");
                        Check(apRep.errors.Count == 0 && !jt.gameObject.activeSelf && jt.CompareTag("EditorOnly") && jt.GetComponent<AvmpDisabledPart>()?.module == apChild,
                            $"avatar parts: regeneration hides the part in the edit scene ({string.Join(" / ", apRep.errors)})");
                        Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "avatar parts: recorded as hidden");

                        // ビルド: 無効な部分は取り除く
                        var copy = Object.Instantiate(av);
                        AvmpParts.ApplyForBuild(gf, copy, apParent, gf.ResolveModules(gv).ToList());
                        Check(copy.transform.Find("BaseJacket") == null && copy.transform.Find("Armature") != null, "avatar parts: build removes the disabled part");
                        Object.DestroyImmediate(copy);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);

                        gv.excludedCommon.Remove(apChild);
                        var apRep2 = AvmpEditSceneGenerator.Run(gf);
                        sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                        jt = sc.GetRootGameObjects().First(r => r.name == "GenAvatar").transform.Find("BaseJacket");
                        Check(apRep2.errors.Count == 0 && jt.gameObject.activeSelf && jt.CompareTag("Untagged") && jt.GetComponent<AvmpDisabledPart>() == null,
                            "avatar parts: enabling it again shows the part");
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);

                        // もう一度「アバター本体の部分から作成…」で開いても、同じアバターなら既にある親に足す
                        var apWin2 = AvmpAvatarPartsWindow.Open(gf);
                        apWin2.avatarPrefab = avPrefab;
                        apWin2.selected.Clear();
                        apWin2.selected.Add("Body");
                        var apAgain = apWin2.Create();
                        apWin2.Close();
                        var apLate = gf.Children(apParent).FirstOrDefault(c => c.partPath == "Body");
                        Check(apWin2.Target == apParent && apAgain == apParent && apLate != null && AvmpParts.AvatarParents(gf).Count == 1,
                            "avatar parts: picking parts again for the same avatar adds them to the parent that is already there");

                        // 子 Module を Family から除去したら、隠していた部分は元に戻す(ビルドも再生成も)
                        gv.excludedCommon.Add(apLate);
                        AvmpEditSceneGenerator.Run(gf);
                        AvmpEdit.RemoveFromLibrary(gf, apLate);
                        Check(!gf.AllModules().Contains(apLate) && AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "avatar parts: removing a hidden child needs a regeneration");
                        sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                        var lateCopy = Object.Instantiate(sc.GetRootGameObjects().First(r => r.name == "GenAvatar"));
                        Check(lateCopy.transform.Find("Body").GetComponent<AvmpDisabledPart>() != null, "avatar parts: the removed child's part is still hidden before the regeneration");
                        AvmpParts.ReleaseRemoved(gf, lateCopy, null, false);
                        var lateBuilt = lateCopy.transform.Find("Body");
                        Check(lateBuilt.gameObject.activeSelf && !lateBuilt.CompareTag("EditorOnly") && lateBuilt.GetComponent<AvmpDisabledPart>() == null, "avatar parts: build shows the part of a removed child");
                        Object.DestroyImmediate(lateCopy);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        var apRep3 = AvmpEditSceneGenerator.Run(gf);
                        sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                        var lateT = sc.GetRootGameObjects().First(r => r.name == "GenAvatar").transform.Find("Body");
                        Check(apRep3.errors.Count == 0 && lateT.gameObject.activeSelf && !lateT.CompareTag("EditorOnly") && lateT.GetComponent<AvmpDisabledPart>() == null && !AvmpEditSceneGenerator.NeedsRegenerate(gf, gv),
                            $"avatar parts: regeneration shows the part of a removed child again ({string.Join(" / ", apRep3.errors)})");
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);

                        // Prefab をドロップして Module を作る
                        Check(AvmpEdit.PrefabProblem(avPrefab) != null && AvmpEdit.PrefabProblem(genPrefabB) == null, "prefab drop: an avatar prefab is refused, a costume prefab is accepted");
                        var dropped = AvmpEdit.CreateModuleFromPrefab(gf, genPrefabB, gv, true);
                        var droppedLib = AvmpEdit.CreateModuleFromPrefab(gf, genPrefabB, null, false);
                        Check(dropped.prefab == genPrefabB && dropped.prefabObjectName == genPrefabB.name && gv.modules.Contains(dropped) && !gf.commonModules.Contains(dropped)
                              && gf.modules.Contains(droppedLib) && !gf.ResolveModules(gv).Contains(droppedLib),
                            "prefab drop: the module is made from the prefab and enabled where it was dropped");
                        foreach (var m in new[] { dropped, droppedLib })
                        {
                            gv.modules.Remove(m);
                            gf.modules.Remove(m);
                            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(m));
                        }

                        // アバターだけの scene を作る
                        Check(AvmpNewScene.Problem(gf, genPrefabB, "GenNew") != null && AvmpNewScene.Problem(gf, avPrefab, "GenScene") != null && AvmpNewScene.Problem(gf, avPrefab, "GenNew") == null,
                            "new scene: needs an avatar prefab and a new name");
                        var nv = AvmpNewScene.Create(gf, avPrefab, "GenNew", out var newRep);
                        Check(nv != null && newRep.errors.Count == 0 && nv.HasEditScene && AssetDatabase.GetAssetPath(nv.sceneHint) == $"{Dir}/AVMPscenes/GenNew.unity",
                            $"new scene: made, added and generated ({string.Join(" / ", newRep.errors)})");
                        if (nv != null && nv.HasEditScene)
                        {
                            var ns = UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"{Dir}/AVMPscenes/GenNew.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
                            var nAvatar = ns.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpVariantBinding>(true)).SingleOrDefault();
                            Check(nAvatar != null && nAvatar.variantId == nv.id && nAvatar.family == gf && PrefabUtility.GetCorrespondingObjectFromSource(nAvatar.gameObject) == avPrefab
                                  && nAvatar.GetComponentsInChildren<AvmpModuleInstance>(true).Any(i => i.module == gmA),
                                "new scene: the avatar is the prefab's instance, bound to the family, with the common modules placed");
                            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(ns, true);
                        }
                        if (nv != null) gf.variants.Remove(nv);
                        AssetDatabase.DeleteAsset($"{Dir}/AVMPscenes/GenNew.unity");
                        AssetDatabase.DeleteAsset($"{Dir}/Scenes");

                        // scene を元に新しい scene を作る: 共通 Module・アバターの Component は残り、個別 Module は外れ、Blueprint ID は空
                        {
                            if (!gv.modules.Contains(gmB))
                            {
                                gv.modules.Add(gmB);
                                AvmpEditSceneGenerator.Run(gf, new[] { gv });
                            }
                            var gvPath = AssetDatabase.GetAssetPath(gv.sceneHint);
                            UnityEngine.SceneManagement.Scene OpenGen(string path)
                            {
                                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                                return sc.isLoaded ? sc : UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                            }
                            AvmpVariantBinding BindingIn(UnityEngine.SceneManagement.Scene sc, string id) =>
                                sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpVariantBinding>(true)).FirstOrDefault(b => b.variantId == id);
                            var srcS = OpenGen(gvPath);
                            var srcAvatar = BindingIn(srcS, gv.id).gameObject;
                            srcAvatar.AddComponent<BoxCollider>();
                            var srcPm = srcAvatar.GetComponent<VRC.Core.PipelineManager>() ?? srcAvatar.AddComponent<VRC.Core.PipelineManager>();
                            srcPm.blueprintId = "avtr_test_dup";
                            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(srcS);
                            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(srcS, true);

                            Check(AvmpNewScene.DuplicateProblem(gf, gv, "GenScene") != null && AvmpNewScene.DuplicateProblem(gf, gv, "GenCopy") == null, "duplicate scene: needs a new name");
                            var historyBefore = gf.history.entries.Count;
                            var dv = AvmpNewScene.Duplicate(gf, gv, "GenCopy", out var dupRep);
                            Check(dv != null && dupRep.errors.Count == 0 && dv.HasEditScene && AssetDatabase.GetAssetPath(dv.sceneHint) == $"{Dir}/AVMPscenes/GenCopy.unity"
                                  && dv.modules.Count == 0 && dv.excludedCommon.SequenceEqual(gv.excludedCommon) && string.IsNullOrEmpty(dv.knownBlueprintId),
                                $"duplicate scene: a new scene without individual modules ({string.Join(" / ", dupRep.errors)})");
                            if (dv != null)
                            {
                                var ds = OpenGen($"{Dir}/AVMPscenes/GenCopy.unity");
                                var dBinding = BindingIn(ds, dv.id);
                                var dInst = dBinding != null ? dBinding.GetComponentsInChildren<AvmpModuleInstance>(true).Select(i => i.module).ToList() : new List<AvatarModule>();
                                Check(dBinding != null && dBinding.family == gf && dBinding.GetComponent<BoxCollider>() != null && string.IsNullOrEmpty(dBinding.GetComponent<VRC.Core.PipelineManager>()?.blueprintId)
                                      && BindingIn(ds, gv.id) == null,
                                    "duplicate scene: the avatar keeps its components, is bound to the new scene, and has no blueprint id");
                                Check(dInst.Contains(gmA) && !dInst.Contains(gmB) && !AvmpEditSceneGenerator.NeedsRegenerate(gf, dv),
                                    $"duplicate scene: common modules stay, individual ones are removed ({string.Join(",", dInst.Select(m => m != null ? m.name : "null"))})");
                                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(ds, true);
                                var s2 = OpenGen(gvPath);
                                var srcBinding = BindingIn(s2, gv.id);
                                Check(srcBinding != null && srcBinding.GetComponentsInChildren<AvmpModuleInstance>(true).Any(i => i.module == gmB) && srcBinding.GetComponent<VRC.Core.PipelineManager>().blueprintId == "avtr_test_dup",
                                    "duplicate scene: the source scene is unchanged");
                                // 元に戻す
                                if (srcBinding != null)
                                {
                                    Object.DestroyImmediate(srcBinding.GetComponent<BoxCollider>());
                                    srcBinding.GetComponent<VRC.Core.PipelineManager>().blueprintId = "";
                                }
                                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(s2);
                                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(s2, true);
                                gf.variants.Remove(dv);
                                gf.history.entries.RemoveRange(historyBefore, gf.history.entries.Count - historyBefore);
                                AssetDatabase.DeleteAsset($"{Dir}/AVMPscenes/GenCopy.unity");
                            }
                        }

                        // この scene の状態を全 scene に反映: 位置を直したインスタンスから Prefab Variant を作り、置き直す
                        {
                            Check(AvmpShareState.SourceInstance(gf, gv, gmA, out var closedProblem) == null && closedProblem.Contains("開いてから"),
                                "share state: needs the edit scene to be open");
                            var ss = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                            var srcInst = ss.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).First(i => i.module == gmA);
                            srcInst.transform.localPosition = new Vector3(0, 1.5f, 0);
                            var shareRep = AvmpShareState.Run(gf, gv, gmA, out var variantPath);
                            var vAsset = AssetDatabase.LoadAssetAtPath<GameObject>(variantPath ?? "");
                            Check(shareRep.errors.Count == 0 && vAsset != null && gmA.prefab == vAsset && PrefabUtility.GetPrefabAssetType(vAsset) == PrefabAssetType.Variant
                                  && PrefabUtility.GetCorrespondingObjectFromSource(vAsset) == genPrefabA,
                                $"share state: the module now uses a variant of the original prefab ({string.Join(" / ", shareRep.errors)})");
                            Check(vAsset != null && Mathf.Approximately(vAsset.transform.localPosition.y, 1.5f) && vAsset.GetComponentsInChildren<AvmpModuleInstance>(true).Length == 0,
                                "share state: the variant keeps the position and has no AVMP marks");
                            var placed = ss.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true)).Where(i => i.module == gmA).ToList();
                            Check(placed.Count == 1 && PrefabUtility.GetCorrespondingObjectFromSource(placed[0].gameObject) == vAsset && Mathf.Approximately(placed[0].transform.localPosition.y, 1.5f),
                                "share state: the edit scene has one instance of the variant");
                            { var ssPre = AvmpEditSceneGenerator.Preview(gf).First(x => x.variant == gv);
                            Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), $"share state: nothing left to regenerate (add {string.Join(",", ssPre.add.Select(m => m.name))} / remove {string.Join(",", ssPre.remove.Select(m => m.name))})"); }
                            // 元に戻す
                            gmA.prefab = genPrefabA;
                            foreach (var i in placed) Object.DestroyImmediate(i.gameObject);
                            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(ss);
                            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(ss, true);
                            AvmpEditSceneGenerator.Run(gf);
                            AssetDatabase.DeleteAsset(variantPath);
                        }

                        // 状態の Module: scene で弄った顔(BlendShape・マテリアル)を全 scene に反映する
                        AvatarModule stateM = null;
                        {
                            Check(AvmpPartStateWindow.SourceAvatar(gf, gv, out var stProblem) == null && stProblem.Contains("開いてから"), "part state: needs the edit scene to be open");
                            var ss = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                            var sBody = ss.GetRootGameObjects().First(r => r.name == "GenAvatar").transform.Find("Body").GetComponent<SkinnedMeshRenderer>();
                            sBody.SetBlendShapeWeight(0, 40);
                            sBody.sharedMaterials = new[] { matB };
                            var sw = AvmpPartStateWindow.Open(gf, apParent, gv);
                            try
                            {
                                Check(sw.diffs.Count == 2 && sw.diffs.All(d => d.path == "Body") && sw.diffs.Any(d => d.blendShape == "Eye" && Mathf.Approximately(d.value, 40))
                                      && sw.diffs.Any(d => d.slot == 0 && d.material == matB && d.prefabMaterial == matA) && sw.selected.Count == 0,
                                    $"part state: the window lists what differs from the prefab ({string.Join(" / ", sw.diffs.Select(d => d.path + " " + d.Label))})");
                                var beforeSw = AvmpPartStateWindow.CompletedGuiCount;
                                sw.Repaint();
                                sw.SendEvent(new Event { type = EventType.Repaint });
                                Check(AvmpPartStateWindow.CompletedGuiCount > beforeSw, "part state: window draws");
                                sw.selected.UnionWith(sw.diffs);
                                var stModules = sw.Apply(out var stRep);
                                stateM = stModules.SingleOrDefault();
                                Check(stRep.errors.Count == 0 && stateM != null && stateM.IsState && stateM.parent == apParent && stateM.partPath == "Body" && gf.commonModules.Contains(stateM)
                                      && stateM.blendShapes.Single().name == "Eye" && Mathf.Approximately(stateM.blendShapes[0].value, 40) && stateM.materials.Single().material == matB,
                                    $"part state: the values go into a module for the GameObject ({string.Join(" / ", stRep.errors)})");
                                sBody = ss.GetRootGameObjects().First(r => r.name == "GenAvatar").transform.Find("Body").GetComponent<SkinnedMeshRenderer>();
                                Check(sBody.GetComponent<AvmpAppliedState>()?.module == stateM && Mathf.Approximately(sBody.GetBlendShapeWeight(0), 40) && sBody.sharedMaterial == matB,
                                    "part state: the edit scene keeps the values and is marked");
                                sw.Reload();
                                Check(sw.diffs.Count == 0, "part state: values already shared are not listed again");
                                Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "part state: nothing left to regenerate");
                                Check(AvmpAvatarPartsWindow.Open(gf, apParent).Candidates().Contains("Body"), "part state: a state module does not take the part from the part picker");
                            }
                            finally { sw.Close(); }
                            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(ss, true);

                            // 無効にした scene では Prefab の値に戻す
                            gv.excludedCommon.Add(stateM);
                            Check(AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "part state: disabling it needs a regeneration");
                            var stRep2 = AvmpEditSceneGenerator.Run(gf);
                            ss = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(apScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                            var stAv = ss.GetRootGameObjects().First(r => r.name == "GenAvatar");
                            sBody = stAv.transform.Find("Body").GetComponent<SkinnedMeshRenderer>();
                            Check(stRep2.errors.Count == 0 && sBody.gameObject.activeSelf && Mathf.Approximately(sBody.GetBlendShapeWeight(0), 0) && sBody.sharedMaterial == matA
                                  && sBody.GetComponent<AvmpAppliedState>() == null,
                                "part state: a disabled state module puts the prefab's values back, and keeps the part");
                            Check(!AvmpEditSceneGenerator.NeedsRegenerate(gf, gv), "part state: recorded as not applied");

                            // ビルド: 有効なら値を書き込む(部分は消さない)
                            gv.excludedCommon.Remove(stateM);
                            var stCopy = Object.Instantiate(stAv);
                            AvmpParts.ApplyForBuild(gf, stCopy, apParent, gf.ResolveModules(gv).ToList());
                            var cBody = stCopy.transform.Find("Body")?.GetComponent<SkinnedMeshRenderer>();
                            Check(cBody != null && Mathf.Approximately(cBody.GetBlendShapeWeight(0), 40) && cBody.sharedMaterial == matB, "part state: build writes the values");
                            Object.DestroyImmediate(stCopy);
                            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(ss, true);
                            AvmpEditSceneGenerator.Run(gf);
                        }

                        // 後のテストのために片付ける
                        if (stateM != null)
                        {
                            gf.commonModules.Remove(stateM);
                            gf.modules.Remove(stateM);
                            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(stateM));
                        }
                        foreach (var p in new[] { "GenBodyMesh.asset", "GenMatA.mat", "GenMatB.mat" }) AssetDatabase.DeleteAsset($"{Dir}/{p}");
                        foreach (var m in new[] { apChild, apParent })
                        {
                            gf.commonModules.Remove(m);
                            gf.modules.Remove(m);
                            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(m));
                        }
                        gf.history.entries.RemoveRange(4, gf.history.entries.Count - 4);
                        AssetDatabase.DeleteAsset($"{Dir}/GenAvatarPrefab.prefab");
                    }
                    finally { apWin.Close(); }
                }
                // Family から除去した scene の編集用 scene は、消さずに AVMPscenes/unused/ へ移す
                {
                    var uScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
                    var uPath = $"{AvmpEditSceneGenerator.Folder}/Gone.unity";
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(uScene, uPath);
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(uScene, true);
                    var uAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(uPath);
                    var uf = ScriptableObject.CreateInstance<AvatarFamily>();
                    var uv = new AvmpVariant { id = "gone", sceneHint = uAsset, originalScene = uAsset };
                    var uShared = new AvmpVariant { id = "shared", sceneHint = uAsset, originalScene = uAsset };
                    uf.variants.Add(uv); uf.variants.Add(uShared);
                    MonakaLabo.AVMP.Editor.Windows.AvmpEdit.RemoveVariant(uf, uv);
                    var notMoved = MonakaLabo.AVMP.Editor.Windows.AvmpEdit.MoveEditSceneToUnused(uf, uv);
                    Check(notMoved == null && AssetDatabase.LoadAssetAtPath<SceneAsset>(uPath) != null, "remove scene: an edit scene another scene still uses is not moved");
                    uf.variants.Remove(uShared);
                    var moved = MonakaLabo.AVMP.Editor.Windows.AvmpEdit.MoveEditSceneToUnused(uf, uv);
                    Check(moved == $"{AvmpEditSceneGenerator.Folder}/unused/Gone.unity" && AssetDatabase.LoadAssetAtPath<SceneAsset>(moved) == uAsset && AssetDatabase.LoadAssetAtPath<SceneAsset>(uPath) == null,
                        $"remove scene: the edit scene is moved to unused/ ({moved})");
                    var original = new AvmpVariant { id = "orig", sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/GenSrc.unity") };
                    Check(MonakaLabo.AVMP.Editor.Windows.AvmpEdit.MoveEditSceneToUnused(uf, original) == null && AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/GenSrc.unity") != null,
                        "remove scene: a scene outside AVMPscenes (not made by AVMP) is not moved");
                    Object.DestroyImmediate(uf);
                }
                // scene に直接置いた物から Module を作る(ほかの scene の同じ物にも印を付ける)
                {
                    var gimGo = new GameObject("Gimmick");
                    new GameObject("Inner").transform.SetParent(gimGo.transform);
                    var gimPrefab = PrefabUtility.SaveAsPrefabAsset(gimGo, $"{Dir}/Gimmick.prefab");
                    Object.DestroyImmediate(gimGo);
                    string MakeScene(string sceneName, bool withGimmick)
                    {
                        var sc = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
                        var av = new GameObject("Av");
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(av, sc);
                        av.AddComponent<VRCAvatarDescriptor>();
                        if (withGimmick) ((GameObject)PrefabUtility.InstantiatePrefab(gimPrefab, sc)).transform.SetParent(av.transform);
                        var scPath = $"{AvmpEditSceneGenerator.Folder}/{sceneName}.unity";
                        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc, scPath);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
                        return scPath;
                    }
                    var fsPaths = new[] { MakeScene("FsA", true), MakeScene("FsB", true), MakeScene("FsC", false) };
                    var fsFamily = ScriptableObject.CreateInstance<AvatarFamily>();
                    AssetDatabase.CreateAsset(fsFamily, $"{Dir}/FromScene.family.asset");
                    foreach (var (id, path) in new[] { ("fa", fsPaths[0]), ("fb", fsPaths[1]), ("fc", fsPaths[2]) })
                    {
                        var sa = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                        fsFamily.variants.Add(new AvmpVariant { id = id, displayName = id, sceneHint = sa, originalScene = sa });
                    }
                    var fsScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(fsPaths[0], UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    try
                    {
                        var fsAv = fsScene.GetRootGameObjects().First(x => x.name == "Av");
                        var fsGim = fsAv.transform.Find("Gimmick").gameObject;
                        Check(MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromScene.Find(fsAv, out _) == null, "module from scene: the avatar itself cannot be a module");
                        var fsWin = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromSceneWindow.Open(fsGim);
                        Check(fsWin != null, "module from scene: the window opens for an object in an AVMP scene's avatar");
                        if (fsWin != null)
                        {
                            var fsOthers = fsWin.OthersForTest;
                            Check(fsOthers.Count == 2 && fsOthers.First(x => x.variant.id == "fb").found && !fsOthers.First(x => x.variant.id == "fc").found,
                                $"module from scene: finds the same object in the other scenes ({string.Join(", ", fsOthers.Select(x => x.variant.id + "=" + x.found + (x.problem ?? "")))})");
                            fsOthers.First(x => x.variant.id == "fc").enable = false;
                            var fsModule = fsWin.ApplyForTest();
                            fsWin.Close();
                            Check(fsModule != null && fsModule.prefab != null && fsModule.prefabObjectName == "Gimmick" && fsModule.prefabParentPath == ""
                                  && fsFamily.commonModules.Contains(fsModule) && fsFamily.variants.First(x => x.id == "fc").excludedCommon.Contains(fsModule),
                                "module from scene: makes a common module from the object, disabled in the unchecked scene");
                            Check(fsGim.GetComponent<AvmpModuleInstance>()?.module == fsModule, "module from scene: the object is marked as the module's instance");
                            var fsB = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(fsPaths[1], UnityEditor.SceneManagement.OpenSceneMode.Additive);
                            var fsBMark = fsB.GetRootGameObjects().First(x => x.name == "Av").transform.Find("Gimmick")?.GetComponent<AvmpModuleInstance>();
                            Check(fsBMark != null && fsBMark.module == fsModule, "module from scene: the same object in another scene is marked and saved");
                            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fsB, true);
                            Check(MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromScene.Find(fsGim, out var fsReason) == null && fsReason.Contains("もう"), "module from scene: an object that is already a module instance is refused");
                            Check(PrefabUtility.IsPartOfPrefabInstance(fsGim) && PrefabUtility.GetCorrespondingObjectFromOriginalSource(fsGim) == gimPrefab,
                                "module from scene: a prefab instance stays an instance of its own prefab");
                            // scene で作った物(どの Prefab のインスタンスでもない)は、作った Module の Prefab のインスタンスになる
                            var fsPlain = new GameObject("PlainGimmick");
                            fsPlain.transform.SetParent(fsAv.transform);
                            new GameObject("Inner").transform.SetParent(fsPlain.transform);
                            var fsWin2 = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromSceneWindow.Open(fsPlain);
                            var fsPlainModule = fsWin2 != null ? fsWin2.ApplyForTest() : null;
                            if (fsWin2 != null) fsWin2.Close();
                            fsPlain = fsAv.transform.Find("PlainGimmick").gameObject;
                            Check(fsPlainModule != null && PrefabUtility.IsAnyPrefabInstanceRoot(fsPlain) && PrefabUtility.GetCorrespondingObjectFromSource(fsPlain) == fsPlainModule.prefab
                                  && fsPlain.GetComponent<AvmpModuleInstance>()?.module == fsPlainModule,
                                "module from scene: an object made in the scene becomes an instance of the module's prefab");
                        }
                    }
                    finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fsScene, true); }
                }
                // 「編集中は隠す」: Scene ビューの表示だけを隠す(activeSelf・scene のファイルには触らない)
                {
                    var hvGo = new GameObject("HideGimmick");
                    new GameObject("PartA").transform.SetParent(hvGo.transform);
                    new GameObject("PartB").transform.SetParent(hvGo.transform);
                    var hvPrefab = PrefabUtility.SaveAsPrefabAsset(hvGo, $"{Dir}/HideGimmick.prefab");
                    Object.DestroyImmediate(hvGo);
                    // 中身を入れてから保存する(保存した後に入れると、次のアセットを作ったときに読み直されて消えることがある)
                    var hvM = ScriptableObject.CreateInstance<AvatarModule>();
                    hvM.prefab = hvPrefab;
                    Save(hvM, "HideM");
                    var hvChild = ScriptableObject.CreateInstance<AvatarModule>();
                    hvChild.parent = hvM; hvChild.partPath = "PartA";
                    Save(hvChild, "HideChild");
                    var hvF = ScriptableObject.CreateInstance<AvatarFamily>();
                    hvF.modules.Add(hvM); hvF.modules.Add(hvChild); hvF.commonModules.Add(hvM); hvF.commonModules.Add(hvChild);
                    Save(hvF, "HideFamily");
                    var hvPath = $"{Dir}/HideScene.unity";
                    var hvScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
                    var hvAv = new GameObject("Av");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hvAv, hvScene);
                    hvAv.AddComponent<VRCAvatarDescriptor>();
                    var hvBind = hvAv.AddComponent<AvmpVariantBinding>();
                    hvBind.family = hvF; hvBind.variantId = "hv";
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(hvScene, hvPath);
                    var hvV = new AvmpVariant { id = "hv", displayName = "hv", sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>(hvPath) };
                    hvF.variants.Add(hvV);
                    EditorUtility.SetDirty(hvF);
                    var vis = SceneVisibilityManager.instance;
                    try
                    {
                        hvM.hideWhileEditing = true;
                        AvmpSceneSync.Sync(hvF, hvV, hvAv);
                        var hvInst = hvAv.transform.Find("HideGimmick").gameObject;
                        var hvA = hvInst.transform.Find("PartA").gameObject;
                        var hvB = hvInst.transform.Find("PartB").gameObject;
                        string State() => $"{vis.IsHidden(hvInst)},{vis.IsHidden(hvA)},{vis.IsHidden(hvB)}";
                        Check(State() == "True,True,True" && hvInst.activeSelf && !hvInst.CompareTag("EditorOnly"), $"hide while editing: sync hides the placed module in the Scene view only ({State()})");
                        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(hvScene);
                        vis.Show(hvInst, true);
                        Check(!hvScene.isDirty, "hide while editing: visibility does not make the scene dirty");
                        AvmpEditingVisibility.Apply(hvF, hvAv);
                        AvmpEditingVisibility.Set(hvF, hvM, false);
                        Check(State() == "False,False,False", $"hide while editing: turning it off shows the module ({State()})");
                        AvmpEditingVisibility.Set(hvF, hvChild, true);
                        Check(State() == "False,True,False", $"hide while editing: a child module hides only its part ({State()})");
                        AvmpEditingVisibility.Set(hvF, hvM, true);
                        AvmpEditingVisibility.Set(hvF, hvM, false);
                        Check(State() == "False,True,False", $"hide while editing: showing the parent keeps the child hidden ({State()})");
                        AvmpEditingVisibility.Set(hvF, hvM, true);
                        Undo.FlushUndoRecordObjects();
                        Undo.PerformUndo();
                        Check(!hvM.hideWhileEditing && State() == "False,True,False", $"hide while editing: one undo reverts the setting and the visibility ({hvM.hideWhileEditing} {State()})");
                        // 設定を切った後に scene を開いたら、AVMP が隠した物だけを出す
                        hvChild.hideWhileEditing = false;
                        vis.Hide(hvB, true);
                        AvmpEditingVisibility.Apply(hvF, hvAv);
                        Check(State() == "False,False,True", $"hide while editing: shows what AVMP hid, leaves what the user hid ({State()})");
                        var hvState = ScriptableObject.CreateInstance<AvatarModule>();
                        hvState.parent = hvM; hvState.stateOnly = true;
                        Check(!AvmpEditingVisibility.CanHide(hvState) && AvmpEditingVisibility.CanHide(hvChild), "hide while editing: not offered for state modules");
                        Object.DestroyImmediate(hvState);
                        // 開いたとき(イベントの次の更新で呼ばれる処理)
                        hvM.hideWhileEditing = true;
                        typeof(AvmpEditingVisibility).GetMethod("ApplyToOpened", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { hvPath });
                        Check(State() == "True,True,True", $"hide while editing: applied when the scene is opened ({State()})");
                    }
                    finally
                    {
                        hvM.hideWhileEditing = hvChild.hideWhileEditing = false;
                        AvmpEditingVisibility.Apply(hvF, hvAv);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(hvScene, true);
                    }
                }
                // カードの FX のレイヤー数に、Prefab の中の MA Merge Animator の分も入る
                {
                    var lcCtrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath($"{Dir}/LayerCount.controller");
                    lcCtrl.AddLayer("A"); lcCtrl.AddLayer("B"); // Base Layer + 2
                    var lcGo = new GameObject("LayerCountGimmick");
                    var lcMerge = new GameObject("Fx").AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator>();
                    lcMerge.transform.SetParent(lcGo.transform);
                    lcMerge.animator = lcCtrl;
                    lcMerge.layerType = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType.FX;
                    var lcPrefab = PrefabUtility.SaveAsPrefabAsset(lcGo, $"{Dir}/LayerCountGimmick.prefab");
                    Object.DestroyImmediate(lcGo);
                    var lcModule = ScriptableObject.CreateInstance<AvatarModule>();
                    lcModule.prefab = lcPrefab;
                    var lcBefore = MonakaLabo.AVMP.Editor.Windows.AvmpModuleInfo.LayerCount(lcModule);
                    lcModule.layers.Add(new AvmpLayer { controller = lcCtrl });
                    var lcAfter = MonakaLabo.AVMP.Editor.Windows.AvmpModuleInfo.LayerCount(lcModule);
                    Check(lcBefore == 3 && lcAfter == 6, $"module info: FX layers count the prefab's Merge Animator layers ({lcBefore}, {lcAfter})");
                    Object.DestroyImmediate(lcModule);
                }
                // 子 Module は Modules/{親の名前}/ に作る。直下に散らかった子 Module は、整理で親ごとのフォルダーへ移す(GUID はそのまま)
                {
                    AssetDatabase.CreateFolder(Dir, "OrgFam");
                    var oDir = $"{Dir}/OrgFam";
                    var oFamily = ScriptableObject.CreateInstance<AvatarFamily>();
                    AssetDatabase.CreateAsset(oFamily, $"{oDir}/Org.family.asset");
                    var oParent = MonakaLabo.AVMP.Editor.Windows.AvmpEdit.CreateModule(oFamily, "OrgParent");
                    Check(AssetDatabase.GetAssetPath(oParent) == $"{oDir}/Modules/OrgParent/OrgParent.asset", $"module folders: a new module goes into its own folder ({AssetDatabase.GetAssetPath(oParent)})");
                    var oNew = MonakaLabo.AVMP.Editor.Windows.AvmpEdit.CreateChildModules(oFamily, oParent, new[] { "Hat" }).FirstOrDefault();
                    Check(oNew != null && AssetDatabase.GetAssetPath(oNew) == $"{oDir}/Modules/OrgParent/OrgParent_Hat.asset",
                        $"module folders: a new child module goes into the parent's folder ({(oNew != null ? AssetDatabase.GetAssetPath(oNew) : "")})");
                    // 前の版で作った、直下の Module・子 Module・Prefab
                    var oTop = ScriptableObject.CreateInstance<AvatarModule>();
                    AssetDatabase.CreateAsset(oTop, $"{oDir}/Modules/OldTop.asset");
                    var oPrefabGo = new GameObject("OldTop");
                    oTop.prefab = PrefabUtility.SaveAsPrefabAsset(oPrefabGo, $"{oDir}/Modules/OldTop_Variant.prefab");
                    Object.DestroyImmediate(oPrefabGo);
                    var oOld = ScriptableObject.CreateInstance<AvatarModule>();
                    oOld.parent = oTop; oOld.partPath = "Shoes";
                    AssetDatabase.CreateAsset(oOld, $"{oDir}/Modules/OldTop_Shoes.asset");
                    var oOld2 = ScriptableObject.CreateInstance<AvatarModule>();
                    oOld2.parent = oTop; oOld2.partPath = "Hat";
                    AssetDatabase.CreateFolder($"{oDir}/Modules", "Sub");
                    AssetDatabase.CreateAsset(oOld2, $"{oDir}/Modules/Sub/OldTop_Hat.asset");
                    oFamily.modules.Add(oTop); oFamily.modules.Add(oOld); oFamily.modules.Add(oOld2);
                    EditorUtility.SetDirty(oTop); AssetDatabase.SaveAssets();
                    var oGuid = AssetDatabase.AssetPathToGUID($"{oDir}/Modules/OldTop_Shoes.asset");
                    var oPlan = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.Plan(oFamily);
                    Check(oPlan.Count == 4, $"module folders: the plan moves the module, its prefab and its children ({string.Join(", ", oPlan.Select(x => x.from))})");
                    var oErrors = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.Apply(oFamily, oPlan);
                    var oF = $"{oDir}/Modules/OldTop";
                    Check(oErrors.Count == 0 && AssetDatabase.GetAssetPath(oTop) == $"{oF}/OldTop.asset" && AssetDatabase.GetAssetPath(oTop.prefab) == $"{oF}/OldTop_Variant.prefab"
                          && AssetDatabase.GetAssetPath(oOld) == $"{oF}/OldTop_Shoes.asset" && AssetDatabase.GetAssetPath(oOld2) == $"{oF}/OldTop_Hat.asset"
                          && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(oOld)) == oGuid && AssetDatabase.GetAssetPath(oParent) == $"{oDir}/Modules/OrgParent/OrgParent.asset",
                        $"module folders: organizing moves them into the module's folder and keeps GUIDs ({string.Join(", ", oPlan.Select(x => x.to))})");
                    // 名前を変えるとフォルダの名前も変わる
                    MonakaLabo.AVMP.Editor.Windows.AvmpEdit.RenameModule(oTop, "NewTop");
                    Check(AssetDatabase.GetAssetPath(oTop) == $"{oDir}/Modules/NewTop/NewTop.asset" && AssetDatabase.GetAssetPath(oOld) == $"{oDir}/Modules/NewTop/OldTop_Shoes.asset",
                        $"module folders: renaming a module renames its folder ({AssetDatabase.GetAssetPath(oTop)})");
                    Check(MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.Plan(oFamily).Count == 0, "module folders: nothing is left to organize");
                    // どの Family でも使われていない Module は、その Module だけの Prefab と一緒に Modules/unused/ へ
                    var oLeft = ScriptableObject.CreateInstance<AvatarModule>();
                    AssetDatabase.CreateAsset(oLeft, $"{oDir}/Modules/NewTop/Leftover.asset");
                    var oLeftGo = new GameObject("Leftover");
                    oLeft.prefab = PrefabUtility.SaveAsPrefabAsset(oLeftGo, $"{oDir}/Modules/NewTop/Leftover.prefab");
                    Object.DestroyImmediate(oLeftGo);
                    EditorUtility.SetDirty(oLeft); AssetDatabase.SaveAssets();
                    var uPlan = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.Plan(oFamily);
                    Check(uPlan.Count == 2 && uPlan.All(x => x.unused), $"module folders: an unused module and its prefab are planned for unused/ ({string.Join(", ", uPlan.Select(x => x.from))})");
                    MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.Apply(oFamily, uPlan);
                    Check(AssetDatabase.GetAssetPath(oLeft) == $"{oDir}/Modules/unused/Leftover.asset" && AssetDatabase.GetAssetPath(oLeft.prefab) == $"{oDir}/Modules/unused/Leftover.prefab"
                          && AssetDatabase.GetAssetPath(oTop) == $"{oDir}/Modules/NewTop/NewTop.asset" && MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.Plan(oFamily).Count == 0,
                        $"module folders: unused modules are moved to unused/ and stay there ({AssetDatabase.GetAssetPath(oLeft)})");
                }
                // 同じ名前の scene が既にあると生成しない
                var gv2 = new AvmpVariant { id = "g2", sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/GenSrc.unity") };
                gf.variants.Add(gv2);
                Check(AvmpEditSceneGenerator.Preview(gf).First(x => x.variant == gv2).problem?.Contains("既に存在します") == true, "v0.9 generate: an existing scene with the same name is not overwritten");
                gf.variants.Remove(gv2);
            }
            finally
            {
                AvmpEditSceneGenerator.Folder = AvmpEditSceneGenerator.DefaultFolder;
                // 閉じた scene の Undo が残ると、後のテストの Undo.RecordObject で Family が読み直されることがあるので消す
                Undo.ClearAll();
            }

            // --- v0.9: ビルドでは、置いたインスタンスを使う ---
            {
                var bPrefabSrc = new GameObject("BuildPlaced");
                created.Add(bPrefabSrc);
                bPrefabSrc.AddComponent<BoxCollider>(); // 空だとビルドの最適化で消されることがある
                var bPrefab = PrefabUtility.SaveAsPrefabAsset(bPrefabSrc, $"{Dir}/BuildPlaced.prefab");
                var bf = ScriptableObject.CreateInstance<AvatarFamily>();
                var bm = ScriptableObject.CreateInstance<AvatarModule>();
                bm.name = "BuildPlacedModule"; bm.prefab = bPrefab;
                var gone = ScriptableObject.CreateInstance<AvatarModule>();
                gone.name = "NotIncluded";
                bf.modules.AddRange(new[] { bm, gone });
                bf.commonModules.Add(bm);
                bf.variants.Add(new AvmpVariant { id = "b" });
                var built = BuildAvatar(bf, "b", created, null, go =>
                {
                    var placedGo = (GameObject)PrefabUtility.InstantiatePrefab(bPrefab, go.transform);
                    placedGo.name = "MovedByHand";
                    placedGo.transform.localPosition = new Vector3(0, 1, 0);
                    placedGo.AddComponent<AvmpModuleInstance>().module = bm;
                    // 実際のビルドは複製して Prefab を解除してから処理するので、同じ状態にする
                    PrefabUtility.UnpackPrefabInstance(placedGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    var stale = new GameObject("StaleInstance");
                    stale.transform.SetParent(go.transform, false);
                    stale.AddComponent<BoxCollider>();
                    stale.AddComponent<AvmpModuleInstance>().module = gone;
                });
                var root = built.transform;
                Check(root.Find("MovedByHand") != null && root.Find("MovedByHand").localPosition == new Vector3(0, 1, 0) && root.Find("BuildPlaced") == null,
                    $"v0.9 build: the placed instance is used, the prefab is not instantiated again ({string.Join(", ", root.Cast<Transform>().Select(t => t.name + t.localPosition))})");
                Check(root.Find("StaleInstance") == null, "v0.9 build: an instance of a module that is not included is removed");
                Check(root.GetComponentsInChildren<AvmpModuleInstance>(true).Length == 0, "v0.9 build: markers are removed");
                foreach (var o in new Object[] { bf, bm, gone }) Object.DestroyImmediate(o);
            }

            // --- 衣装メニュー: 部分の出し入れの分析と、ビルドで作るトグル ---
            {
                var om = ScriptableObject.CreateInstance<AvatarModule>();
                om.name = "TestOutfit";
                var hatClip = new AnimationClip();
                AnimationUtility.SetEditorCurve(hatClip, EditorCurveBinding.FloatCurve("TestOutfit/Hat", typeof(GameObject), "m_IsActive"), AnimationCurve.Constant(0, 0, 0));
                AssetDatabase.CreateAsset(hatClip, $"{Dir}/HatOff.anim");
                var hatFx = MakeController("FX_Hat", "Hat", "Hat");
                hatFx.layers[0].stateMachine.states[0].state.motion = hatClip;
                om.layers.Add(new AvmpLayer { controller = hatFx });

                Mesh MakeMesh(params string[] shapes)
                {
                    var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
                    foreach (var sh in shapes) mesh.AddBlendShapeFrame(sh, 100, new Vector3[3], null, null);
                    return mesh;
                }
                GameObject MakeOutfit(GameObject avatar)
                {
                    var body = new GameObject("Body");
                    body.transform.SetParent(avatar.transform, false);
                    body.AddComponent<SkinnedMeshRenderer>().sharedMesh = MakeMesh("Shrink_Arm", "Shrink_Leg");
                    var outfitGo = new GameObject("TestOutfit");
                    outfitGo.transform.SetParent(avatar.transform, false);
                    outfitGo.AddComponent<AvmpModuleInstance>().module = om;
                    var armature = new GameObject("Armature");
                    armature.transform.SetParent(outfitGo.transform, false);
                    var hips = new GameObject("Hips");
                    hips.transform.SetParent(armature.transform, false);
                    GameObject Part(string n)
                    {
                        var p = new GameObject(n);
                        p.transform.SetParent(outfitGo.transform, false);
                        var smr = p.AddComponent<SkinnedMeshRenderer>();
                        smr.sharedMesh = MakeMesh();
                        smr.rootBone = hips.transform;
                        return p;
                    }
                    Part("Jacket");
                    var skirt = Part("Skirt");
                    Part("Hat");
                    // Skirt: 衣装に最初からある出し入れ + Shrink の連動
                    var menuGo = new GameObject("SkirtToggle");
                    menuGo.transform.SetParent(outfitGo.transform, false);
                    var item = menuGo.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuItem>();
                    item.Control = new VRCExpressionsMenu.Control { name = "Skirt", type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = "SkirtOn" }, value = 1 };
                    var skirtRef = new nadena.dev.modular_avatar.core.AvatarObjectReference();
                    skirtRef.Set(skirt);
                    menuGo.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarObjectToggle>().Objects =
                        new List<nadena.dev.modular_avatar.core.ToggledObject> { new nadena.dev.modular_avatar.core.ToggledObject { Object = skirtRef, Active = true } };
                    nadena.dev.modular_avatar.core.ChangedShape Shape(string n)
                    {
                        var r = new nadena.dev.modular_avatar.core.AvatarObjectReference();
                        r.Set(body);
                        return new nadena.dev.modular_avatar.core.ChangedShape { Object = r, ShapeName = n, ChangeType = nadena.dev.modular_avatar.core.ShapeChangeType.Set, Value = 100 };
                    }
                    skirt.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarShapeChanger>().Shapes = new List<nadena.dev.modular_avatar.core.ChangedShape> { Shape("Shrink_Leg") };
                    // 衣装のルート: 導入した時点で効く Shrink(どの部分のものか分からない)
                    outfitGo.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarShapeChanger>().Shapes = new List<nadena.dev.modular_avatar.core.ChangedShape> { Shape("Shrink_Arm") };
                    return outfitGo;
                }

                var aAvatar = new GameObject("AnalyzeAvatar");
                created.Add(aAvatar);
                aAvatar.AddComponent<VRCAvatarDescriptor>();
                var oOutfit = MakeOutfit(aAvatar);
                var rep = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitAnalyzer.Analyze(aAvatar, oOutfit, om);
                string PartText(MonakaLabo.AVMP.Editor.Toggles.AvmpPartReport p) =>
                    $"{p.partPath}:{p.control}[{string.Join("|", p.controlledBy)}] linked {string.Join("|", p.linkedShapes.Select(s => s.shapeName))} cand {string.Join("|", p.shapeCandidates.Select(s => s.shapeName))}";
                var repText = string.Join(" / ", rep.parts.Select(PartText));
                Check(rep.parts.Select(p => p.partPath).SequenceEqual(new[] { "Jacket", "Skirt", "Hat" }), $"outfit menu: parts are the renderers, not the armature or the menu ({repText})");
                var pSkirt = rep.parts.FirstOrDefault(p => p.partPath == "Skirt");
                var pHat = rep.parts.FirstOrDefault(p => p.partPath == "Hat");
                var pJacket = rep.parts.FirstOrDefault(p => p.partPath == "Jacket");
                Check(pSkirt != null && pSkirt.control == MonakaLabo.AVMP.Editor.Toggles.AvmpPartControl.Direct && pSkirt.controlledBy.Any(c => c.Contains("MA Object Toggle: Skirt"))
                      && pSkirt.linkedShapes.Select(s => s.shapeName).SequenceEqual(new[] { "Shrink_Leg" }), $"outfit menu: an MA Object Toggle counts, its Shape Changer is linked ({repText})");
                Check(pHat != null && pHat.control == MonakaLabo.AVMP.Editor.Toggles.AvmpPartControl.Direct && pHat.controlledBy.Any(c => c.Contains("FX_Hat")), $"outfit menu: an FX animation counts ({repText})");
                Check(pJacket != null && pJacket.Missing && pJacket.shapeCandidates.Select(s => s.shapeName).SequenceEqual(new[] { "Shrink_Arm" }) && pJacket.shapeCandidates[0].rendererPath == "Body",
                    $"outfit menu: a part without a toggle is missing, the root's Shrink is a candidate, another part's is not ({repText})");
                Check(rep.menuItems.Any(m => m.label == "SkirtToggle") && rep.fxLayers.Any(l => l.label == "FX_Hat / Hat"), "outfit menu: lists the outfit's menu items and FX layers");

                {
                    // アバター本体の部分: 素体(Shape Changer の書き込み先)と Module のインスタンスは部分にしない
                    var bag = new GameObject("Bag");
                    bag.transform.SetParent(aAvatar.transform, false);
                    bag.AddComponent<MeshFilter>();
                    bag.AddComponent<MeshRenderer>();
                    var bodyRep = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitAnalyzer.Analyze(aAvatar, aAvatar, null);
                    Check(bodyRep.parts.Select(p => p.partPath).SequenceEqual(new[] { "Bag" }) && bodyRep.parts[0].Missing,
                        $"outfit menu: avatar body parts skip the body mesh and module instances ({string.Join(", ", bodyRep.parts.Select(p => p.partPath))})");
                    Object.DestroyImmediate(bag);
                }
                om.toggles.Add(new AvmpGeneratedToggle
                {
                    partPath = "Jacket", label = "Jacket", parameter = MonakaLabo.AVMP.Editor.Toggles.AvmpToggleBuilder.DefaultParameter(om, "Jacket"),
                    defaultOn = true, menuPath = "衣装/TestOutfit",
                    shapes = { new AvmpToggleShape { rendererPath = "Body", shapeName = "Shrink_Arm", value = 100 } },
                });
                var rep2 = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitAnalyzer.Analyze(aAvatar, oOutfit, om);
                Check(rep2.parts.First(p => p.partPath == "Jacket").control == MonakaLabo.AVMP.Editor.Toggles.AvmpPartControl.Generated && !rep2.MissingParts.Any(),
                    "outfit menu: a generated toggle fills the gap");
                Check(AvmpValidator.ModuleBits(om) == (1, 1), $"outfit menu: the toggle's parameter is counted ({AvmpValidator.ModuleBits(om)})");
                {
                    // 衣装にある排他の組: 同じパラメータで値が違う MA Menu Item が、それぞれ別の部分を表示する
                    var exGos = new List<GameObject>();
                    GameObject ExPart(string n)
                    {
                        var p = new GameObject(n);
                        p.transform.SetParent(oOutfit.transform, false);
                        p.AddComponent<SkinnedMeshRenderer>().sharedMesh = MakeMesh();
                        exGos.Add(p);
                        return p;
                    }
                    void ExItem(string n, int value, GameObject target)
                    {
                        var go = new GameObject(n);
                        go.transform.SetParent(oOutfit.transform, false);
                        exGos.Add(go);
                        go.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuItem>().Control = new VRCExpressionsMenu.Control
                            { name = n, type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = "BagStyle" }, value = value };
                        var r = new nadena.dev.modular_avatar.core.AvatarObjectReference();
                        r.Set(target);
                        go.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarObjectToggle>().Objects =
                            new List<nadena.dev.modular_avatar.core.ToggledObject> { new nadena.dev.modular_avatar.core.ToggledObject { Object = r, Active = true } };
                    }
                    var bagBack = ExPart("BagBack");
                    var bagSide = ExPart("BagSide");
                    ExItem("Back", 1, bagBack);
                    ExItem("Side", 2, bagSide);
                    var rep3 = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitAnalyzer.Analyze(aAvatar, oOutfit, om);
                    var exText = string.Join(" ; ", rep3.exclusiveGroups.Select(g => g.source + ":" + string.Join("|", g.parts.Select(x => x.partPath))));
                    Check(rep3.exclusiveGroups.Count == 1 && rep3.exclusiveGroups[0].parts.Select(x => x.partPath).OrderBy(x => x).SequenceEqual(new[] { "BagBack", "BagSide" })
                          && rep3.exclusiveGroups[0].source.Contains("BagStyle") && rep3.parts.First(x => x.partPath == "BagBack").exclusive != null
                          && rep3.parts.First(x => x.partPath == "Skirt").exclusive == null,
                        $"outfit menu: an exclusive group of the outfit is found ({exText})");
                    foreach (var go in exGos) Object.DestroyImmediate(go);
                }
                {
                    // ウィザード: 全ステップを描画し、保存すると下書きが Module に入る
                    var wf = ScriptableObject.CreateInstance<AvatarFamily>();
                    wf.modules.Add(om);
                    wf.variants.Add(new AvmpVariant { id = "w", modules = { om } });
                    var win = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Open(wf, om, wf.variants[0]);
                    try
                    {
                        var wRepaint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        var before0 = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount;
                        wRepaint?.Invoke(win, null);
                        Check(MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount > before0, "outfit menu window: draws without an open scene");
                        win.Load(rep2);
                        foreach (MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step st in System.Enum.GetValues(typeof(MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step)))
                        {
                            win.step = st;
                            var before = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount;
                            wRepaint?.Invoke(win, null);
                            Check(MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount > before, $"outfit menu window: draws step {st}");
                        }
                        win.Save();
                        var saved = om.toggles.SingleOrDefault();
                        Check(saved != null && saved.partPath == "Jacket" && saved.parameter == "AVMP/TestOutfit/Jacket" && saved.menuPath == "衣装/TestOutfit"
                              && saved.shapes.Select(x => x.shapeName).SequenceEqual(new[] { "Shrink_Arm" }),
                            $"outfit menu window: saving keeps the existing toggle ({string.Join(", ", om.toggles.Select(x => x.partPath + ":" + x.menuPath))})");
                    }
                    finally { win.Close(); Object.DestroyImmediate(wf); }
                }

                var tf = ScriptableObject.CreateInstance<AvatarFamily>();
                tf.modules.Add(om);
                tf.variants.Add(new AvmpVariant { id = "t", modules = { om } });
                var tMenu = MakeMenu(("Other", "OtherParam"));
                var tBuilt = BuildAvatar(tf, "t", created, tMenu, go => MakeOutfit(go));
                var tParams = tBuilt.expressionParameters.parameters.Where(p => p.name == "AVMP/TestOutfit/Jacket").ToList();
                Check(tParams.Count == 1 && tParams[0].valueType == VRCExpressionParameters.ValueType.Bool && tParams[0].defaultValue == 1 && tParams[0].networkSynced && tParams[0].saved,
                    $"outfit menu build: the parameter is added ({string.Join(", ", tBuilt.expressionParameters.parameters.Select(p => p.name))})");
                var clothes = tBuilt.expressionsMenu.controls.FirstOrDefault(c => c.name == "衣装");
                var outfitSub = clothes?.subMenu?.controls.FirstOrDefault(c => c.name == "TestOutfit");
                var jacketItem = outfitSub?.subMenu?.controls.FirstOrDefault(c => c.name == "Jacket");
                Check(jacketItem != null && jacketItem.type == VRCExpressionsMenu.Control.ControlType.Toggle && jacketItem.parameter.name == "AVMP/TestOutfit/Jacket"
                      && tBuilt.expressionsMenu.controls.Any(c => c.name == "Other"),
                    $"outfit menu build: the toggle is in the new sub menus ({string.Join(", ", tBuilt.expressionsMenu.controls.Select(c => c.name))})");
                var tFx = tBuilt.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
                var bindings = tFx == null ? new List<EditorCurveBinding>() : tFx.animationClips.SelectMany(AnimationUtility.GetCurveBindings).ToList();
                Check(bindings.Any(b => b.path == "TestOutfit/Jacket" && b.propertyName == "m_IsActive") && bindings.Any(b => b.path == "Body" && b.propertyName == "blendShape.Shrink_Arm"),
                    $"outfit menu build: FX shows the part and writes the Shrink ({string.Join(", ", bindings.Select(b => b.path + ":" + b.propertyName).Distinct().Take(20))})");
                {
                    // 作ったトグルは、ビルドしなくても Menu の木に出て、ドラッグで移せる
                    AvmpMenuOrderModel.ForgetSceneMenus();
                    var tv = tf.variants[0];
                    IEnumerable<AvmpMenuNode> All(AvmpMenuNode n) => new[] { n }.Concat(n.children.SelectMany(All));
                    var tree = AvmpMenuOrderModel.Tree(tf, tv);
                    var jNode = All(tree).FirstOrDefault(n => n.row != null && n.path == "衣装/TestOutfit" && n.row.names.Contains("Jacket"));
                    var cNode = All(tree).FirstOrDefault(n => n.row != null && n.path == "" && n.row.names.Contains("衣装"));
                    Check(jNode != null && cNode != null && cNode.menuPath == "衣装", $"outfit menu tree: the generated toggle and its sub menus are in the tree ({string.Join(", ", All(tree).Where(n => n.row != null).Select(n => n.path + ":" + string.Join("|", n.row.names)))})");
                    var dropped = jNode != null && AvmpMenuOrderModel.Drop(tf, tv, jNode, "", 0);
                    var tBuilt2 = BuildAvatar(tf, "t", created, MakeMenu(("Other", "OtherParam")), go => MakeOutfit(go));
                    Check(dropped && tBuilt2.expressionsMenu.controls.Select(c => c.name).SequenceEqual(new[] { "Jacket", "Other" }),
                        $"outfit menu tree: dropping the toggle at the top of the root moves it there, the emptied sub menus go away ({string.Join(", ", tBuilt2.expressionsMenu.controls.Select(c => c.name))})");
                    // 同じ Module のトグルも 1 つずつの行で、並べ替えられる
                    tf.menuOrders.Clear();
                    om.toggles.Add(new AvmpGeneratedToggle { partPath = "Hat", label = "Cap", parameter = "AVMP/TestOutfit/Cap", menuPath = "衣装/TestOutfit" });
                    AvmpMenuOrderModel.ForgetSceneMenus();
                    var subNode = All(AvmpMenuOrderModel.Tree(tf, tv)).FirstOrDefault(n => n.menuPath == "衣装/TestOutfit");
                    var subRows = subNode?.children.Select(c => string.Join("|", c.row.names)).ToList() ?? new List<string>();
                    var capNode = subNode?.children.FirstOrDefault(c => c.row.names.Contains("Cap"));
                    var capDropped = capNode != null && AvmpMenuOrderModel.Drop(tf, tv, capNode, "衣装/TestOutfit", 0);
                    var tBuilt3 = BuildAvatar(tf, "t", created, MakeMenu(("Other", "OtherParam")), go => MakeOutfit(go));
                    var sub3 = tBuilt3.expressionsMenu.controls.FirstOrDefault(c => c.name == "衣装")?.subMenu?.controls.FirstOrDefault(c => c.name == "TestOutfit")?.subMenu;
                    Check(subRows.SequenceEqual(new[] { "Jacket", "Cap" }) && capDropped && sub3 != null && sub3.controls.Select(c => c.name).SequenceEqual(new[] { "Cap", "Jacket" }),
                        $"outfit menu tree: toggles of one module are separate rows and can be reordered ({string.Join(", ", subRows)} / {(sub3 != null ? string.Join(", ", sub3.controls.Select(c => c.name)) : "none")})");
                    om.toggles.RemoveAll(t => t.label == "Cap");
                    tf.menuOrders.Clear();
                }
                {
                    // 排他の組の詰め方: 2 択(3 状態)の組 3 つは 27 状態 = 5 bit にまとめ、3 択(4 状態)は分けたまま 2 bit
                    var pm = ScriptableObject.CreateInstance<AvatarModule>();
                    pm.name = "PackTest";
                    foreach (var gname in new[] { "A", "B", "C" })
                        for (var k = 0; k < 2; k++) pm.toggles.Add(new AvmpGeneratedToggle { label = gname + k, group = gname });
                    for (var k = 0; k < 3; k++) pm.toggles.Add(new AvmpGeneratedToggle { label = "D" + k, group = "D", defaultOn = k == 1 });
                    var pGroups = MonakaLabo.AVMP.Editor.Toggles.AvmpTogglePacking.Groups(pm);
                    var pPacks = MonakaLabo.AVMP.Editor.Toggles.AvmpTogglePacking.Pack(pm, pGroups);
                    Check(pPacks.Count == 2 && pPacks.Sum(x => x.bits.Count) == 7 && pPacks.Any(x => x.States == 27 && x.bits.Count == 5) && pPacks.Any(x => x.States == 4 && x.bits.Count == 2),
                        $"toggle groups: packed into the fewest bits ({string.Join(" / ", pPacks.Select(x => string.Join("+", x.groups.Select(g => g.name)) + ":" + x.States + "=" + x.bits.Count))})");
                    var p27 = pPacks.First(x => x.States == 27);
                    Check(Enumerable.Range(0, 27).All(c => p27.Encode(p27.Decode(c)) == c) && pGroups.First(g => g.name == "D").DefaultIndex == 2,
                        "toggle groups: codes round-trip, the default item is remembered");
                    Check(AvmpValidator.ModuleBits(pm).synced == 7, $"toggle groups: bits are counted as packed ({AvmpValidator.ModuleBits(pm)})");
                    var iPacks = MonakaLabo.AVMP.Editor.Toggles.AvmpTogglePacking.Pack(pm, pGroups, AvmpTogglePackMode.Int);
                    Check(iPacks.Count == 1 && iPacks[0].States == 108 && iPacks[0].UsesInt && iPacks[0].SyncedBits == 8 && iPacks[0].bits.Count == 0,
                        $"toggle groups: int mode puts all groups into one int ({string.Join(" / ", iPacks.Select(x => x.States + ":" + x.intParameter))})");
                    pm.togglePackMode = AvmpTogglePackMode.Int;
                    Check(AvmpValidator.ModuleBits(pm).synced == 8, $"toggle groups: int mode is counted as 8 bits ({AvmpValidator.ModuleBits(pm)})");
                    Object.DestroyImmediate(pm);
                }
                {
                    // 排他の組のビルド: Menu は同期しない int、FX が同期 bool に変換して表示を決める
                    tf.menuOrders.Clear();
                    om.toggles.Clear();
                    om.toggles.Add(new AvmpGeneratedToggle { partPath = "Jacket", label = "Jacket", group = "Top", defaultOn = true, menuPath = "衣装/TestOutfit",
                        shapes = { new AvmpToggleShape { rendererPath = "Body", shapeName = "Shrink_Arm", value = 100 } } });
                    om.toggles.Add(new AvmpGeneratedToggle { partPath = "Hat", label = "Hat", group = "Top", menuPath = "衣装/TestOutfit" });
                    var gBuilt = BuildAvatar(tf, "t", created, MakeMenu(("Other", "OtherParam")), go => MakeOutfit(go));
                    var gp = gBuilt.expressionParameters.parameters;
                    var local = gp.FirstOrDefault(x => x.name == "AVMP/TestOutfit/Top");
                    var syncedBits = gp.Where(x => x.name.StartsWith("AVMP/TestOutfit/#")).ToList();
                    Check(local != null && local.valueType == VRCExpressionParameters.ValueType.Int && !local.networkSynced && local.defaultValue == 1
                          && syncedBits.Count == 2 && syncedBits.All(x => x.valueType == VRCExpressionParameters.ValueType.Bool && x.networkSynced),
                        $"toggle groups build: a local int for the menu and 2 synced bools ({string.Join(", ", gp.Select(x => $"{x.name}:{x.valueType}:{x.networkSynced}"))})");
                    var gSub = gBuilt.expressionsMenu.controls.FirstOrDefault(c => c.name == "衣装")?.subMenu?.controls.FirstOrDefault(c => c.name == "TestOutfit")?.subMenu;
                    var gj = gSub?.controls.FirstOrDefault(c => c.name == "Jacket");
                    var gh = gSub?.controls.FirstOrDefault(c => c.name == "Hat");
                    Check(gj != null && gh != null && gj.parameter.name == "AVMP/TestOutfit/Top" && gj.value == 1 && gh.parameter.name == "AVMP/TestOutfit/Top" && gh.value == 2,
                        "toggle groups build: the menu items set the group's int to their number");
                    var gFx = gBuilt.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
                    var decode = gFx?.layers.FirstOrDefault(l => l.name == "AVMP TestOutfit #0");
                    var encode = gFx?.layers.FirstOrDefault(l => l.name == "AVMP TestOutfit #0 Encode");
                    var dClips = decode?.stateMachine.states.Select(x => x.state.motion).OfType<AnimationClip>().ToList() ?? new List<AnimationClip>();
                    var dBind = dClips.SelectMany(AnimationUtility.GetCurveBindings).Select(b => b.path + ":" + b.propertyName).Distinct().ToList();
                    var drivers = encode?.stateMachine.states.SelectMany(x => x.state.behaviours).OfType<VRCAvatarParameterDriver>().ToList() ?? new List<VRCAvatarParameterDriver>();
                    Check(decode != null && dClips.Count == 3 && dBind.Contains("TestOutfit/Jacket:m_IsActive") && dBind.Contains("TestOutfit/Hat:m_IsActive") && dBind.Contains("Body:blendShape.Shrink_Arm"),
                        $"toggle groups build: the display layer has a state per code with the parts and the Shrink ({string.Join(", ", gFx?.layers.Select(l => l.name) ?? new string[0])} / {string.Join(", ", dBind)})");
                    Check(encode != null && drivers.Count == 3 && drivers.All(d => d.localOnly && d.parameters.Count == 2),
                        $"toggle groups build: the encode layer drives the synced bools locally ({drivers.Count})");
                    // 番号 1(Jacket)の表示: Jacket だけ表示し、Shrink_Arm を入れる
                    var c1 = dClips.FirstOrDefault(c => c.name.EndsWith(" 1"));
                    float Val(AnimationClip c, string path, System.Type t, string prop) => AnimationUtility.GetEditorCurve(c, EditorCurveBinding.FloatCurve(path, t, prop))?.Evaluate(0) ?? -1;
                    Check(c1 != null && Val(c1, "TestOutfit/Jacket", typeof(GameObject), "m_IsActive") == 1 && Val(c1, "TestOutfit/Hat", typeof(GameObject), "m_IsActive") == 0
                          && Val(c1, "Body", typeof(SkinnedMeshRenderer), "blendShape.Shrink_Arm") == 100,
                        "toggle groups build: code 1 shows only Jacket with its Shrink");
                    // int で同期する
                    om.togglePackMode = AvmpTogglePackMode.Int;
                    var iBuilt = BuildAvatar(tf, "t", created, MakeMenu(("Other", "OtherParam")), go => MakeOutfit(go));
                    var ip = iBuilt.expressionParameters.parameters.Where(x => x.name.StartsWith("AVMP/TestOutfit/#")).ToList();
                    var iFx = iBuilt.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
                    var iDecode = iFx?.layers.FirstOrDefault(l => l.name == "AVMP TestOutfit #0");
                    var iConds = iDecode?.stateMachine.anyStateTransitions.SelectMany(t => t.conditions).ToList() ?? new List<AnimatorCondition>();
                    Check(ip.Count == 1 && ip[0].valueType == VRCExpressionParameters.ValueType.Int && ip[0].networkSynced
                          && iConds.Count == 3 && iConds.All(c => c.mode == AnimatorConditionMode.Equals && c.parameter == ip[0].name),
                        $"toggle groups build: int mode syncs one int and the display layer reads it ({string.Join(", ", ip.Select(x => x.name + ":" + x.valueType))} / {iConds.Count})");
                    om.togglePackMode = AvmpTogglePackMode.Bits;
                }
                {
                    // 一緒に出し入れ: Strap(出し入れの無い部分)を Jacket とまとめると、1 つのトグルで両方を出し入れする
                    GameObject AddStrap(GameObject outfit)
                    {
                        var st = new GameObject("Strap");
                        st.transform.SetParent(outfit.transform, false);
                        st.AddComponent<SkinnedMeshRenderer>().sharedMesh = MakeMesh("Strap");
                        return st;
                    }
                    GameObject OutfitWithStrap(GameObject go)
                    {
                        var o = MakeOutfit(go);
                        AddStrap(o.name == "TestOutfit" ? o : go.transform.Find("TestOutfit").gameObject);
                        return o;
                    }
                    var aStrap = AddStrap(oOutfit);
                    tf.menuOrders.Clear();
                    om.toggles.Clear();
                    var lf = ScriptableObject.CreateInstance<AvatarFamily>();
                    lf.modules.Add(om);
                    lf.variants.Add(new AvmpVariant { id = "l", modules = { om } });
                    var lWin = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Open(lf, om, lf.variants[0]);
                    try
                    {
                        lWin.Load(MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitAnalyzer.Analyze(aAvatar, oOutfit, om));
                        lWin.SetDraftLink("Strap", "Jacket");
                        var lRepaint0 = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        lWin.step = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step.Toggles;
                        var selOk = true;
                        foreach (var sel in new[] { "Jacket", "Strap", "Hat" })
                        {
                            lWin.SelectDraft(sel);
                            var before = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount;
                            lRepaint0?.Invoke(lWin, null);
                            selOk &= MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount > before;
                        }
                        Check(selOk, "outfit menu window: draws the settings of a selected card");
                        var lRepaint = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        var lOk = true;
                        foreach (MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step st in System.Enum.GetValues(typeof(MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step)))
                        {
                            lWin.step = st;
                            var before = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount;
                            lRepaint?.Invoke(lWin, null);
                            lOk &= MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.CompletedGuiCount > before;
                        }
                        Check(lOk, "outfit menu window: draws every step with linked parts");
                        // 前に作っていたトグル(goggle)が前回のビルドのメニューに残っていても、保存すると忘れる
                        om.toggles.Add(new AvmpGeneratedToggle { partPath = "Gone", label = "goggle", parameter = "AVMP/TestOutfit/goggle", menuPath = "衣装/TestOutfit" });
                        lf.variants[0].lastBuildMenus = new List<AvmpMenuSnapshot> { new AvmpMenuSnapshot { path = "衣装/TestOutfit", names = new List<string> { "Jacket", "goggle", "VRCFuryThing" } } };
                        lWin.Save();
                        var leftNames = lf.variants[0].lastBuildMenus[0].names;
                        var goggleRows = AvmpMenuOrderModel.Rows(lf, lf.variants[0], "衣装/TestOutfit").Where(x => x.names.Contains("goggle")).ToList();
                        Check(!leftNames.Contains("goggle") && leftNames.Contains("VRCFuryThing") && goggleRows.Count == 0,
                            $"outfit menu window: a removed toggle is not left in the menu order until the next build ({string.Join(",", leftNames)})");
                        // 完了から「Menu の並びを開く」: scene の詳細が開き、Menu の並びまでスクロールする
                        lWin.OpenMenuOrder();
                        var detailWin = Resources.FindObjectsOfTypeAll<AvmpWindow>().FirstOrDefault(x => x.detailOnly);
                        Check(detailWin != null && detailWin.detail == AvmpWindow.DetailKind.Scene && detailWin.selectedVariantId == "l" && detailWin.family == lf && detailWin.scrollToMenuOrder,
                            "outfit menu window: the done step opens the scene's menu order");
                        if (detailWin != null)
                        {
                            lRepaint?.Invoke(detailWin, null);
                            Check(!detailWin.scrollToMenuOrder, "outfit menu window: the scene detail scrolls to the menu order");
                            detailWin.Close();
                        }
                    }
                    finally { lWin.Close(); Object.DestroyImmediate(lf); }
                    var lj = om.toggles.FirstOrDefault(x => x.partPath == "Jacket");
                    Check(lj != null && lj.extraParts.SequenceEqual(new[] { "Strap" }) && !om.toggles.Any(x => x.partPath == "Strap"),
                        $"link parts: Strap is saved as part of the Jacket toggle ({string.Join(", ", om.toggles.Select(x => x.partPath + "+" + string.Join("+", x.extraParts)))})");
                    var lRep = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitAnalyzer.Analyze(aAvatar, oOutfit, om);
                    Check(lRep.parts.First(x => x.partPath == "Strap").toggle == lj, "link parts: the analyzer sees Strap as handled by the Jacket toggle");
                    var lBuilt = BuildAvatar(tf, "t", created, MakeMenu(("Other", "OtherParam")), go => OutfitWithStrap(go));
                    var lSub = lBuilt.expressionsMenu.controls.FirstOrDefault(c => c.name == "衣装")?.subMenu?.controls.FirstOrDefault(c => c.name == "TestOutfit")?.subMenu;
                    var lFx = lBuilt.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
                    var lBind = lFx == null ? new List<string>() : lFx.animationClips.SelectMany(AnimationUtility.GetCurveBindings).Select(b => b.path + ":" + b.propertyName).Distinct().ToList();
                    Check(lSub != null && lSub.controls.Count(c => c.name == "Jacket") == 1 && !lSub.controls.Any(c => c.name == "Strap")
                          && lBind.Contains("TestOutfit/Jacket:m_IsActive") && lBind.Contains("TestOutfit/Strap:m_IsActive"),
                        $"link parts build: one menu item toggles both parts ({string.Join(", ", lSub?.controls.Select(c => c.name) ?? new string[0])} / {string.Join(", ", lBind.Where(b => b.Contains("TestOutfit")))})");
                    // アイコン: 保存のときに部分の画像から作り(背景は透明)、ビルドで Menu の項目に付ける
                    var ljIconPath = lj.autoIcon != null ? AssetDatabase.GetAssetPath(lj.autoIcon) : "";
                    var ljPixels = lj.autoIcon != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(ljIconPath) : null;
                    var ljImporter = AssetImporter.GetAtPath(ljIconPath) as TextureImporter;
                    Check(lj.autoIcon != null && ljIconPath.StartsWith("Assets/AVMPscenes/Icons/") && ljImporter != null && ljImporter.alphaIsTransparency && ljImporter.DoesSourceTextureHaveAlpha(),
                        $"icons: saving makes a transparent icon from the parts ({ljIconPath})");
                    var ljControl = lSub?.controls.FirstOrDefault(c => c.name == "Jacket");
                    Check(ljControl != null && ljControl.icon != null && ljControl.icon == lj.Icon, "icons: the built menu item has the toggle's icon");
                    var pickIcon = new Texture2D(4, 4);
                    lj.icon = pickIcon;
                    Check(lj.Icon == pickIcon, "icons: a picked icon wins over the made one");
                    lj.icon = null;
                    // 排他の組の項目にまとめても、両方を出し入れする
                    lj.group = "Top";
                    var lgBuilt = BuildAvatar(tf, "t", created, MakeMenu(("Other", "OtherParam")), go => OutfitWithStrap(go));
                    var lgFx = lgBuilt.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
                    var lgClip = lgFx?.layers.FirstOrDefault(l => l.name == "AVMP TestOutfit #0")?.stateMachine.states.Select(x => x.state.motion).OfType<AnimationClip>().FirstOrDefault(c => c.name.EndsWith(" 1"));
                    float LVal(string path) => lgClip == null ? -1 : AnimationUtility.GetEditorCurve(lgClip, EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive"))?.Evaluate(0) ?? -1;
                    Check(LVal("TestOutfit/Jacket") == 1 && LVal("TestOutfit/Strap") == 1, "link parts build: a grouped item shows all of its parts");
                    Object.DestroyImmediate(aStrap);
                    om.toggles.Clear();
                }
                foreach (var o in new Object[] { tf, om }) Object.DestroyImmediate(o);
            }

            // --- v0.9: 入れ外しの設定の写しと戻し ---
            {
                var snap = AvmpSettingsSnapshotUtil.Capture(family);
                var commonBefore = family.commonModules.ToList();
                var aModules = family.FindVariant("a").modules.ToList();
                var aOverrides = family.FindVariant("a").parameterOverrides.Count;
                family.commonModules.Clear();
                family.FindVariant("a").modules.Clear();
                family.FindVariant("a").parameterOverrides.Clear();
                var restored = AvmpSettingsSnapshotUtil.RestoreVariant(family, family.FindVariant("a"), snap);
                var snapA = family.FindVariant("a");
                Check(restored && family.commonModules.Count == 0 && snapA.modules.SequenceEqual(aModules) && snapA.parameterOverrides.Count == aOverrides,
                    "v0.9: settings snapshot restores one scene's modules and overrides, not the common list");
                family.commonModules.AddRange(commonBefore);
                Check(snap.variants.First(x => x.variantId == "a").parameterOverrides.All(o => !snapA.parameterOverrides.Contains(o)), "v0.9: restored overrides are copies, not shared with the snapshot");
                va = family.FindVariant("a");
                vb = family.FindVariant("b");
            }

            // --- v0.6: Blueprint ID ---
            var pmType = AppDomain.CurrentDomain.GetAssemblies().Select(asm => asm.GetType("VRC.Core.PipelineManager")).FirstOrDefault(t => t != null);
            Check(pmType != null, "v0.6: PipelineManager type found");
            if (pmType != null)
            {
                var bpAvatar = new GameObject("AvmpTestBlueprint");
                created.Add(bpAvatar);
                var pm = bpAvatar.AddComponent(pmType);
                var so = new SerializedObject(pm);
                so.FindProperty("blueprintId").stringValue = "avtr_test_0001";
                so.ApplyModifiedPropertiesWithoutUndo();
                Check(AvmpBlueprint.Read(bpAvatar) == "avtr_test_0001", "v0.6: read blueprint id");
                Check(AvmpBlueprint.Clear(bpAvatar) && AvmpBlueprint.Read(bpAvatar) == "", "v0.6: clear (detach) blueprint id");
                var noPipeline = new GameObject("NoPipeline"); created.Add(noPipeline);
                Check(AvmpBlueprint.Read(noPipeline) == "", "v0.6: no pipeline manager → empty");
            }
            va.knownBlueprintId = vb.knownBlueprintId = "avtr_dup";
            va.blueprintCheckedAt = vb.blueprintCheckedAt = "2026-12-02 00:00";
            Check(AvmpValidator.Validate(family).Any(i => i.severity == AvmpSeverity.Warning && i.message.Contains("avtr_dup")), "v0.6: duplicate blueprint id warning");
            vb.knownBlueprintId = "";
            var bpIssues = AvmpValidator.Validate(family);
            Check(!bpIssues.Any(i => i.message.Contains("avtr_dup")) && bpIssues.Any(i => i.severity == AvmpSeverity.Info && i.message.Contains("Blueprint")), "v0.6: no duplicate after detach, unset is info");
            AvmpBlueprint.SyncLoaded(family); // scene 未設定でも例外にならない
            Check(AvmpBlueprint.Refresh(family).Contains("scene 未設定"), "v0.6: refresh reports scenes without a scene asset");

            // --- v0.7: Menu タブ ---
            var planA = AvmpMenuLayer.Plan(family, va, rootMenu);
            var rootDest = planA.FirstOrDefault(d => d.menu == rootMenu);
            var outfitDest = planA.FirstOrDefault(d => d.menu == outfitMenu);
            Check(rootDest != null && rootDest.baseCount == 1 && rootDest.AddedCount == 1 && rootDest.added[0].module == common, "v0.7: menu plan root slot = base 1 + common 1");
            Check(outfitDest != null && outfitDest.depth == 1 && outfitDest.Total == 1 && outfitDest.added[0].module == outfit, "v0.7: menu plan outfit slot is a child with 1 item");
            Check(AvmpMenuLayer.Plan(family, vb, rootMenu).First(d => d.menu == rootMenu).AddedCount == 0, "v0.7: menu plan of b has no excluded common item");
            Check(AvmpMenuLayer.SubMenuPaths(rootMenu).SequenceEqual(new[] { "Outfit" }), "v0.7: sub menu paths");
            Undo.IncrementCurrentGroup();
            var pathEntry = AvmpEdit.AddMenuEntry(outfit);
            AvmpEdit.SetMenuEntry(outfit, pathEntry, "", "/Outfit/", Save(MakeMenu(("Extra", "Outfit_Top")), "Menu_Extra"));
            Check(pathEntry.targetPath == "Outfit" && string.IsNullOrEmpty(pathEntry.slotId), "v0.7: menu entry by path (trimmed)");
            var planPath = AvmpMenuLayer.Plan(family, va, rootMenu);
            Check(planPath.Count == 2 && planPath.First(d => d.menu == outfitMenu).AddedCount == 2, "v0.7: path entry to the same menu merges into the slot");
            AvmpEdit.SetMenuEntry(outfit, pathEntry, "", "Nope", pathEntry.menu);
            Check(AvmpMenuLayer.Plan(family, va, rootMenu).Any(d => d.label.Contains("見つからない")), "v0.7: unknown path is reported (goes to root)");
            AvmpEdit.SetMenuEntry(outfit, pathEntry, "outfit", "ignored", pathEntry.menu);
            Check(pathEntry.slotId == "outfit" && pathEntry.targetPath == "", "v0.7: slot entry clears the path");
            Undo.IncrementCurrentGroup();
            AvmpEdit.RemoveMenuEntry(outfit, pathEntry);
            Check(outfit.menuEntries.Count == 1, "v0.7: remove menu entry");
            Undo.PerformUndo();
            Check(outfit.menuEntries.Count == 2, "v0.7: menu entry edits are undoable");
            Undo.PerformUndo();
            Check(outfit.menuEntries.Count == 1, "v0.7: undo back to the original menu entries");
            var slotX = AvmpEdit.AddSlot(family, "衣装 X", outfitMenu, "outfit");
            var slotY = AvmpEdit.AddSlot(family, "", outfitMenu, slotX.id);
            Check(slotX.id != slotY.id && !string.IsNullOrEmpty(slotX.id) && family.menuSlots.Count(s => s.id == slotX.id) == 1, $"v0.7: add slot with unique id ({slotX.id}, {slotY.id})");
            AvmpEdit.RemoveSlot(family, slotX);
            Check(slotY.parentSlotId == "outfit" && family.FindSlot(slotX.id) == null, "v0.7: remove slot re-parents children");
            AvmpEdit.RemoveSlot(family, slotY);
            Check(AvmpEdit.ModulesUsingSlot(family, "outfit").SequenceEqual(new[] { outfit }), "v0.7: modules using slot");

            // --- v0.7: Layer タブ ---
            var commonLayers = AvmpMenuLayer.Layers(common.layers[0].controller);
            Check(commonLayers.Count == 1 && commonLayers[0].layer == "AVMP_Test_Common", "v0.7: list controller layers");
            var lay = AvmpEdit.AddLayer(outfit);
            AvmpEdit.SetLayer(outfit, lay, VRCAvatarDescriptor.AnimLayerType.Gesture, baseFx, false);
            Check(outfit.layers.Count == 2 && lay.layerType == VRCAvatarDescriptor.AnimLayerType.Gesture && lay.controller == baseFx && !lay.matchAvatarWriteDefaults, "v0.7: add / set layer");
            AvmpEdit.RemoveLayer(outfit, lay);
            Check(outfit.layers.Count == 1, "v0.7: remove layer");

            var pathAvatar = new GameObject("AvmpTestPaths");
            created.Add(pathAvatar);
            new GameObject("Body").transform.SetParent(pathAvatar.transform);
            new GameObject("Armature").transform.SetParent(pathAvatar.transform);
            var gimmick2 = new GameObject("Gimmick2");
            created.Add(gimmick2);
            new GameObject("Child").transform.SetParent(gimmick2.transform);
            var gimmick2Prefab = PrefabUtility.SaveAsPrefabAsset(gimmick2, $"{Dir}/Gimmick2.prefab");
            var pathModule = ScriptableObject.CreateInstance<AvatarModule>();
            pathModule.prefab = gimmick2Prefab; pathModule.prefabObjectName = "Gimmick_B"; pathModule.prefabParentPath = "Armature";
            var clip = new AnimationClip { name = "PathTest" };
            foreach (var p in new[] { "", "Body", "Nope", "Armature/Gimmick_B", "Armature/Gimmick_B/Child", "Armature/Gimmick_B/Missing" })
            {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(p, typeof(GameObject), "m_IsActive"), AnimationCurve.Constant(0, 1, 1));
            }
            var missingPaths = AvmpMenuLayer.MissingPaths(clip, pathAvatar.transform, new[] { pathModule });
            Check(missingPaths.OrderBy(x => x).SequenceEqual(new[] { "Armature/Gimmick_B/Missing", "Nope" }), $"v0.7: missing animation paths (prefab-generated objects count) ({string.Join(", ", missingPaths)})");
            Check(AvmpMenuLayer.MissingPaths(clip, pathAvatar.transform, new AvatarModule[0]).Count == 4, "v0.7: without the module, prefab paths are missing");
            Object.DestroyImmediate(pathModule);

            // --- Prefab Module の MA Menu Installer の入れ先(別の scene のメニューを指していても、名前で付け替える) ---
            var gimA = Save(MakeMenu(("AOnly", "AOnly")), "Menu_GimA");
            var rootA = MakeMenu();
            rootA.controls.Add(new VRCExpressionsMenu.Control { name = "Gimicks", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = gimA });
            Save(rootA, "Menu_RootA");
            var gimB = Save(MakeMenu(("BOnly", "BOnly")), "Menu_GimB");
            var rootB = MakeMenu();
            rootB.controls.Add(new VRCExpressionsMenu.Control { name = "Gimicks", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = gimB });
            Save(rootB, "Menu_RootB");
            var venusMenu = Save(MakeMenu(("Venus", "Venus")), "Menu_Venus");
            var venusGo = new GameObject("VenusGimmick");
            created.Add(venusGo);
            var inner = new GameObject("Inner");
            inner.transform.SetParent(venusGo.transform);
            var inst = inner.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuInstaller>();
            inst.menuToAppend = venusMenu;
            inst.installTargetMenu = gimA;
            var retargets = MonakaLabo.AVMP.Editor.Integrate.AvmpIntegrationApplier.MenuRetargets(venusGo, rootA);
            Check(retargets.Count == 1 && retargets[0].installerPath == "Inner" && retargets[0].installerIndex == 0 && retargets[0].targetPath == "Gimicks",
                $"retarget: installer target recorded by menu name ({string.Join(", ", retargets.Select(r => $"{r.installerPath}#{r.installerIndex}->{r.targetPath}"))})");
            var venusModule = ScriptableObject.CreateInstance<AvatarModule>();
            venusModule.prefab = PrefabUtility.SaveAsPrefabAsset(venusGo, $"{Dir}/VenusGimmick.prefab");
            venusModule.menuRetargets.AddRange(retargets);
            Save(venusModule, "Venus.module");
            var rfamily = ScriptableObject.CreateInstance<AvatarFamily>();
            rfamily.variants.Add(new AvmpVariant { id = "x", displayName = "X", modules = { venusModule } });
            Save(rfamily, "Retarget.family");
            var builtX = BuildAvatar(rfamily, "x", created, rootB);
            var builtGim = builtX.expressionsMenu.controls.FirstOrDefault(c => c.name == "Gimicks")?.subMenu;
            var gimNames = builtGim != null ? builtGim.controls.Select(c => c.name).ToList() : new List<string>();
            Check(gimNames.Contains("BOnly") && gimNames.Contains("Venus") && !gimNames.Contains("AOnly"),
                $"retarget build: module menu installed into this avatar's own Gimicks ({string.Join(", ", gimNames)}; root: {string.Join(", ", builtX.expressionsMenu.controls.Select(c => c.name))})");
            Check(gimB.controls.Count == 1 && gimA.controls.Count == 1, "retarget build: original menu assets untouched");
            var venusInfo = AvmpModuleInfo.Build(rfamily, venusModule);
            Check(venusInfo.MenuLabel == "Gimicks" && venusInfo.layerCount == 0 && venusInfo.references.Count == 1,
                $"card: prefab installer menu shown by retarget name ({venusInfo.MenuLabel}, refs {venusInfo.references.Count})");

            // --- v0.8: Module のライブラリとカードの入れ外し ---
            var lib = ScriptableObject.CreateInstance<AvatarFamily>();
            lib.baseParameters = baseParams;
            lib.menuSlots.Add(new AvmpMenuSlot { id = "root", menu = rootMenu });
            lib.menuSlots.Add(new AvmpMenuSlot { id = "outfit", menu = outfitMenu, parentSlotId = "root" });
            lib.commonModules.Add(common);
            var la = new AvmpVariant { id = "a", displayName = "A", modules = { outfit } };
            var lb = new AvmpVariant { id = "b", displayName = "B", excludedCommon = { common } };
            lib.variants.Add(la);
            lib.variants.Add(lb);
            Save(lib, "Library.family");
            // アセットを作ると Unity が Family を読み直して、手元の variant が古くなることがあるので、取り直す
            void Refetch() { la = lib.FindVariant("a"); lb = lib.FindVariant("b"); }
            Refetch();
            Check(lib.modules.Count == 0 && lib.AllModules().Count() == 2, "library: old family lists used modules via AllModules");
            Check(AvmpEdit.SyncLibrary(lib) == 2 && lib.modules.Contains(common) && lib.modules.Contains(outfit) && AvmpEdit.SyncLibrary(lib) == 0,
                "library: SyncLibrary fills the library once");
            var spare = ScriptableObject.CreateInstance<AvatarModule>();
            spare.parameters.Add(new AvmpParameter { name = "Spare", type = AvmpParameterType.Int, synced = true });
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
            Save(spare, "Spare.module");
            AvmpEdit.AddToLibrary(lib, spare);
            Refetch();
            Check(lib.AllModules().Count() == 3 && !AvmpEdit.IsIncluded(lib, la, spare) && !AvmpEdit.IsIncluded(lib, null, spare),
                "library: unused module stays in the library (gray everywhere)");

            Check(AvmpValidator.CountCommonSyncedBits(lib) == 9, $"bits: common card = base + common modules ({AvmpValidator.CountCommonSyncedBits(lib)})");
            Check(AvmpValidator.CountSyncedBits(lib, la) == 10 && AvmpValidator.CountIndividualSyncedBits(lib, la) == 1,
                $"bits: scene total and scene-only part ({AvmpValidator.CountSyncedBits(lib, la)} / {AvmpValidator.CountIndividualSyncedBits(lib, la)})");
            Check(AvmpValidator.CountSyncedBits(lib, lb) == 8 && AvmpValidator.CountIndividualSyncedBits(lib, lb) == 0,
                $"bits: scene with common excluded ({AvmpValidator.CountSyncedBits(lib, lb)} / {AvmpValidator.CountIndividualSyncedBits(lib, lb)})");
            var outfitBits = AvmpValidator.ModuleBits(outfit);
            Check(outfitBits.total == 9 && outfitBits.synced == 1, $"bits: module total / synced ({outfitBits.total} / {outfitBits.synced})");

            AvmpEdit.ToggleIncluded(lib, la, spare);
            Check(la.modules.Contains(spare) && AvmpEdit.IsIncluded(lib, la, spare) && !AvmpEdit.IsIncluded(lib, lb, spare), "toggle: scene card adds a scene-only module");
            AvmpEdit.ToggleIncluded(lib, la, spare);
            Check(!la.modules.Contains(spare) && lib.modules.Contains(spare), "toggle: scene card removes it (still in library)");
            AvmpEdit.SetIncluded(lib, la, common, false);
            Check(la.excludedCommon.Contains(common) && !AvmpEdit.IsIncluded(lib, la, common), "toggle: common module on a scene card = exclude");
            AvmpEdit.SetIncluded(lib, la, common, true);
            Check(!la.excludedCommon.Contains(common) && AvmpEdit.IsIncluded(lib, la, common), "toggle: common module back in");
            AvmpEdit.SetIncluded(lib, null, spare, true);
            Check(lib.commonModules.Contains(spare) && AvmpEdit.IsIncluded(lib, la, spare) && AvmpEdit.IsIncluded(lib, lb, spare), "toggle: common card makes a module common");
            AvmpEdit.SetIncluded(lib, lb, spare, false);
            Check(lb.excludedCommon.Contains(spare), "toggle: then excluded on one scene");
            AvmpEdit.SetIncluded(lib, null, spare, false);
            Check(!lib.commonModules.Contains(spare) && !lb.excludedCommon.Contains(spare), "toggle: removing from common clears exclusions");

            var outfitInfo = AvmpModuleInfo.Build(lib, outfit);
            Check(outfitInfo.MenuLabel == outfitMenu.name && outfitInfo.layerCount == 1 && !outfitInfo.isCommon
                  && outfitInfo.references.Count == 1 && outfitInfo.references[0] == la && outfitInfo.BitsLabel == "9 bits (synced 1 bits)",
                $"card: outfit info ({outfitInfo.MenuLabel}, layers {outfitInfo.layerCount}, refs {outfitInfo.references.Count}, {outfitInfo.BitsLabel})");
            var spareInfo = AvmpModuleInfo.Build(lib, spare);
            Check(spareInfo.MenuLabel == "unavailable" && spareInfo.references.Count == 0 && !spareInfo.duplicateName, "card: module without menu is unavailable");
            // --- 検索・絞り込み・並べ替え ---
            outfit.tags = new List<string> { "衣装" };
            var infos = AvmpModuleInfo.BuildAll(lib);
            var q = new AvmpCardQuery();
            string Names(List<AvmpModuleInfo> l) => string.Join(",", l.Select(i => i.name));
            Check(q.Apply(lib, la, infos).Count == infos.Count && !q.IsFiltering, "query: empty query shows everything");
            q.search = "OUTFIT";
            Check(Names(q.Apply(lib, la, infos)) == outfit.name && q.IsFiltering, $"query: search ignores case ({Names(q.Apply(lib, la, infos))})");
            q.search = "衣装";
            Check(Names(q.Apply(lib, la, infos)) == outfit.name, "query: search matches tags");
            q.search = "spare nothing";
            Check(q.Apply(lib, la, infos).Count == 0, "query: every word must match");
            q.ClearFilter();
            q.inclusion = AvmpCardInclusion.Included;
            Check(Names(q.Apply(lib, lb, infos)) == "", $"query: scene b includes nothing ({Names(q.Apply(lib, lb, infos))})");
            Check(q.Apply(lib, la, infos).Select(i => i.module).OrderBy(m => m.name).SequenceEqual(new[] { common, outfit }.OrderBy(m => m.name)), "query: included in scene a");
            q.inclusion = AvmpCardInclusion.NotIncluded;
            Check(Names(q.Apply(lib, la, infos)) == spare.name, "query: not included in scene a");
            q.ClearFilter();
            q.needFx = true;
            Check(q.Apply(lib, la, infos).All(i => i.layerCount > 0) && q.Apply(lib, la, infos).Count == 2, "query: has FX");
            q.ClearFilter();
            q.tag = "衣装";
            Check(Names(q.Apply(lib, la, infos)) == outfit.name, "query: tag filter");
            q.ClearFilter();
            q.sort = AvmpCardSort.Bits;
            Check(q.Apply(lib, la, infos)[0].module == spare, "query: sort by synced bits (int spare first)");
            q.sort = AvmpCardSort.IncludedFirst;
            Check(q.Apply(lib, lb, infos).Last().module == outfit || !AvmpEdit.IsIncluded(lib, lb, q.Apply(lib, lb, infos).Last().module), "query: included first");
            q.sort = AvmpCardSort.Name;
            var byName = q.Apply(lib, la, infos).Select(i => i.name).ToList();
            Check(byName.SequenceEqual(byName.OrderBy(n => n, StringComparer.OrdinalIgnoreCase)), "query: sort by name");
            outfit.tags.Clear();

            var dup = ScriptableObject.CreateInstance<AvatarModule>();
            dup.name = spare.name;
            lib.modules.Add(dup);
            Check(AvmpModuleInfo.Build(lib, spare).duplicateName, "card: duplicate module name is flagged");
            lib.modules.Remove(dup);
            Object.DestroyImmediate(dup);
            AvmpEdit.SetIncluded(lib, la, spare, true);
            AvmpEdit.RemoveFromLibrary(lib, spare);
            Check(!lib.AllModules().Contains(spare) && !la.modules.Contains(spare), "library: removing a module takes it out of every scene");

            // --- bits: Prefab 内の MA と scene 側のパラメータ ---
            var bitsGo = new GameObject("BitsGimmick");
            created.Add(bitsGo);
            var rootParams = bitsGo.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarParameters>();
            rootParams.parameters = new List<nadena.dev.modular_avatar.core.ParameterConfig>
            {
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "P_Bool", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool },
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "P_Int", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Int, localOnly = true },
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "P_None", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.NotSynced },
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "PB_", isPrefix = true, syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool },
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "Child_X", remapTo = "Renamed", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool },
            };
            var bitsChild = new GameObject("Child");
            bitsChild.transform.SetParent(bitsGo.transform);
            bitsChild.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarParameters>().parameters = new List<nadena.dev.modular_avatar.core.ParameterConfig>
            {
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "Child_X", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool },
            };
            var autoItem = bitsChild.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuItem>();
            autoItem.Control = new VRCExpressionsMenu.Control { name = "Auto", type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = "" }, value = 1 };
            var namedItem = new GameObject("Named").AddComponent<nadena.dev.modular_avatar.core.ModularAvatarMenuItem>();
            namedItem.transform.SetParent(bitsGo.transform);
            namedItem.Control = new VRCExpressionsMenu.Control { name = "Named", type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = "Named" }, value = 2 };
            var editorOnly = new GameObject("EditorOnlyOutfit") { tag = "EditorOnly" };
            editorOnly.transform.SetParent(bitsGo.transform);
            var eoChild = new GameObject("Inner");
            eoChild.transform.SetParent(editorOnly.transform);
            eoChild.AddComponent<nadena.dev.modular_avatar.core.ModularAvatarParameters>().parameters = new List<nadena.dev.modular_avatar.core.ParameterConfig>
            {
                new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "Stripped", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Float },
            };
            var collected = AvmpHierarchyParameters.Collect(bitsGo);
            Check(string.Join(",", collected.Select(p => $"{p.name}:{p.type}:{p.synced}"))
                  == "P_Bool:Bool:True,P_Int:Int:False,Renamed:Bool:True,__MA/AutoParam/BitsGimmick/Child#0:Bool:True,Named:Int:True",
                $"hierarchy params: prefix / not-synced / EditorOnly skipped, remap followed, auto and undeclared menu params ({string.Join(", ", collected.Select(p => $"{p.name}:{p.type}:{p.synced}"))})");
            var bitsModule = ScriptableObject.CreateInstance<AvatarModule>();
            bitsModule.prefab = PrefabUtility.SaveAsPrefabAsset(bitsGo, $"{Dir}/BitsGimmick.prefab");
            Save(bitsModule, "Bits.module");
            {
                // 覚えておいた結果は、Prefab を変えたら数え直す
                string CachedNames() => string.Join(",", AvmpHierarchyParameters.OfPrefab(bitsModule.prefab).Select(p => p.name));
                var direct = string.Join(",", AvmpHierarchyParameters.Collect(bitsModule.prefab).Select(p => p.name));
                var first = CachedNames();
                var cached = ReferenceEquals(AvmpHierarchyParameters.OfPrefab(bitsModule.prefab), AvmpHierarchyParameters.OfPrefab(bitsModule.prefab));
                var bitsBefore = AvmpValidator.ModuleBits(bitsModule).total;
                var contents = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(bitsModule.prefab));
                var added = new GameObject("Added").AddComponent<nadena.dev.modular_avatar.core.ModularAvatarParameters>();
                added.transform.SetParent(contents.transform);
                added.parameters = new List<nadena.dev.modular_avatar.core.ParameterConfig> { new nadena.dev.modular_avatar.core.ParameterConfig { nameOrPrefix = "AddedP", syncType = nadena.dev.modular_avatar.core.ParameterSyncType.Bool } };
                PrefabUtility.SaveAsPrefabAsset(contents, AssetDatabase.GetAssetPath(bitsModule.prefab));
                Check(first == direct && cached && CachedNames().Contains("AddedP") && AvmpValidator.ModuleBits(bitsModule).total == bitsBefore + 1,
                    $"asset cache: a prefab is read once, and again after it changes ({first} -> {CachedNames()})");
                Object.DestroyImmediate(added.gameObject);
                PrefabUtility.SaveAsPrefabAsset(contents, AssetDatabase.GetAssetPath(bitsModule.prefab));
                PrefabUtility.UnloadPrefabContents(contents);
                Check(CachedNames() == first, "asset cache: the removed parameter is gone");
            }
            {
                // 作った Module の設定は、次のアセットを作る前にファイルに書かれている(保存前に消えないように)
                AssetDatabase.CreateFolder(Dir, "SaveFam");
                var sf = ScriptableObject.CreateInstance<AvatarFamily>();
                AssetDatabase.CreateAsset(sf, $"{Dir}/SaveFam/Save.family.asset");
                string OnDisk(AvatarModule m) => System.IO.File.ReadAllText(AssetDatabase.GetAssetPath(m));
                string Guid(Object o) => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(o));
                var s1 = AvmpEdit.CreateModuleFromPrefab(sf, bitsModule.prefab, null, true);
                var s1Disk = OnDisk(s1);
                var kidsMade = AvmpEdit.CreateChildModules(sf, s1, new[] { "PartA", "PartB" });
                Check(s1Disk.Contains(Guid(bitsModule.prefab)) && s1Disk.Contains("prefabObjectName: BitsGimmick") && s1.prefab == bitsModule.prefab,
                    "module save: a module made from a prefab is written with its prefab");
                Check(kidsMade.Count == 2 && kidsMade.All(k => k.parent == s1 && OnDisk(k).Contains("partPath: " + k.partPath) && OnDisk(k).Contains(Guid(s1))),
                    "module save: child modules are written with their parent and part");
                // 読み直しで古くなった scene の情報を渡しても、Family が今持っている scene で有効になる
                AvmpEdit.AddVariant(sf, null, "sv");
                var stale = JsonUtility.FromJson<AvmpVariant>(JsonUtility.ToJson(sf.variants[0]));
                var s2 = AvmpEdit.CreateModuleFromPrefab(sf, bitsModule.prefab, stale, true);
                Check(sf.variants[0].modules.Contains(s2) && AvmpEdit.IsIncluded(sf, stale, s2), "module save: enabling through a stale scene reference reaches the family");
                AvmpEdit.SetIncluded(sf, stale, s2, false);
                AvmpEdit.SetExcluded(sf, stale, s1, true);
                Check(!sf.variants[0].modules.Contains(s2) && sf.variants[0].excludedCommon.Contains(s1), "module save: disabling through a stale scene reference reaches the family");
                var sBody = AvmpEdit.CreateAvatarPartsModule(sf, "SaveBody", bitsModule.prefab, new[] { "PartA" });
                Check(sBody.avatarParts && OnDisk(sBody).Contains("avatarParts: 1") && OnDisk(sBody).Contains(Guid(bitsModule.prefab)),
                    "module save: the avatar parts module is written with its avatar prefab");
                var states = AvmpPartStates.Store(sf, s1, new[] { "PartA", "PartB" }.Select(x => new AvmpStateDiff { path = x, blendShape = "Shape" + x, value = 40 }));
                Check(states.Count == 2 && states.All(x => x.stateOnly && x.parent == s1 && OnDisk(x).Contains("stateOnly: 1") && OnDisk(x).Contains("Shape" + x.partPath)),
                    "module save: state modules are written with their values");
            }
            Check(AvmpEdit.RenameModule(bitsModule, "Bits/Renamed") == null && bitsModule.name == "Bits_Renamed"
                  && AssetDatabase.GetAssetPath(bitsModule).EndsWith("/Bits_Renamed.asset"), $"rename: module asset renamed, bad characters replaced ({bitsModule.name})");
            Check(AvmpEdit.RenameModule(bitsModule, "  ") != null && bitsModule.name == "Bits_Renamed", "rename: empty name refused");
            AvmpEdit.SetDescription(bitsModule, "desc", new List<string> { "衣装", "上着" });
            Check(bitsModule.description == "desc" && bitsModule.tags.Count == 2, "edit: description and tags");
            var prefabBits = AvmpValidator.ModuleBits(bitsModule);
            Check(prefabBits.total == 19 && prefabBits.synced == 11, $"bits: prefab MA parameters counted ({prefabBits.total} / {prefabBits.synced})");

            var sceneParamsAsset = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            sceneParamsAsset.parameters = new[] { new VRCExpressionParameters.Parameter { name = "SceneP", valueType = VRCExpressionParameters.ValueType.Int, networkSynced = true } };
            Save(sceneParamsAsset, "SceneParams");
            Refetch();
            la.sceneDescriptorParameters = sceneParamsAsset;
            la.sceneParameters = new List<AvmpParameter> { new AvmpParameter { name = "SceneMA", type = AvmpParameterType.Bool, synced = true } };
            Check(AvmpValidator.CountSyncedBits(lib, la) == 11 && AvmpValidator.CountIndividualSyncedBits(lib, la) == 10 && AvmpValidator.CountCommonSyncedBits(lib) == 9,
                $"bits: scene's own descriptor + MA count as the scene's part ({AvmpValidator.CountSyncedBits(lib, la)} / {AvmpValidator.CountIndividualSyncedBits(lib, la)} / {AvmpValidator.CountCommonSyncedBits(lib)})");
            lib.baseMode = AvmpBaseMode.OverrideDescriptor;
            Check(AvmpValidator.CountSyncedBits(lib, la) == 11 - 8 + 8 && AvmpValidator.CountIndividualSyncedBits(lib, la) == 2,
                $"bits: with Base override the family base replaces the scene descriptor ({AvmpValidator.CountSyncedBits(lib, la)} / {AvmpValidator.CountIndividualSyncedBits(lib, la)})");
            lib.baseMode = AvmpBaseMode.UseDescriptor;
            Object.DestroyImmediate(clip);

            // --- ウィンドウ描画(非フォーカスでも OnGUI を同期実行して例外を拾う) ---
            var errors = new List<string>();
            Application.LogCallback onLog = (msg, stack, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) errors.Add(msg);
            };
            Application.logMessageReceived += onLog;
            var w = AvmpWindow.Open(family);
            var repaintNow = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            void Draw(string what)
            {
                errors.Clear();
                var before = AvmpWindow.CompletedGuiCount;
                repaintNow?.Invoke(w, null);
                Check(AvmpWindow.CompletedGuiCount > before && errors.Count == 0, $"window: {what} {(errors.Count > 0 ? string.Join(" | ", errors) : "")}");
            }
            try
            {
                w.commonSelected = true; Draw("cards / common");
                // 共通部分で入れ外ししても、カードはその場に残る(ダブルクリックできるように)。選び直すと並び直す
                var wasCommon = family.commonModules.Contains(outfit);
                w.RefreshCardLayout(); Draw("cards / common (layout refreshed)");
                Check(w.ShownInCommonSection(outfit) == wasCommon, "cards: layout starts from the current state");
                AvmpEdit.SetIncluded(family, null, outfit, !wasCommon); Draw("cards / common after toggle");
                Check(family.commonModules.Contains(outfit) != wasCommon && w.ShownInCommonSection(outfit) == wasCommon, "cards: toggled card stays in its section until the target is chosen again");
                w.RefreshCardLayout(); Draw("cards / common re-chosen");
                Check(w.ShownInCommonSection(outfit) != wasCommon, "cards: choosing the card again moves the toggled card");
                AvmpEdit.SetIncluded(family, null, outfit, wasCommon); w.RefreshCardLayout(); Draw("cards / common restored");
                w.commonSelected = false; w.selectedVariantId = "b"; Draw("cards / scene b");
                w.cardQuery.search = "outfit"; w.cardQuery.sort = AvmpCardSort.Name; Draw("cards / searching");
                w.cardQuery.search = "no such module"; Draw("cards / search without results");
                w.cardQuery.ClearFilter(); w.cardQuery.sort = AvmpCardSort.Registered;
                w.commonSectionOpen = false; Draw("cards / common section folded");
                w.sceneSectionOpen = false; Draw("cards / both sections folded");
                w.commonSectionOpen = w.sceneSectionOpen = true;
                w.selectedVariantId = "missing"; Draw("cards / unknown scene falls back to common");
                Check(w.commonSelected, "cards: unknown scene selects the common card");
                void DrawDetail(AvmpWindow dw, string what)
                {
                    errors.Clear();
                    var before = AvmpWindow.CompletedGuiCount;
                    repaintNow?.Invoke(dw, null);
                    Check(AvmpWindow.CompletedGuiCount > before && errors.Count == 0, $"window: {what} {(errors.Count > 0 ? string.Join(" | ", errors) : "")}");
                }
                var dm = AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Module, outfit, "a");
                DrawDetail(dm, "detail window / module (seen from scene a)");
                Check(dm != w && dm.detailOnly && dm.titleContent.text == outfit.name, $"detail: separate window titled with the module name ({dm.titleContent.text})");
                Check(AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Module, outfit, null) == dm, "detail: same module reuses the open window");
                var dm2 = AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Module, common, "a");
                DrawDetail(dm2, "detail window / switched to another module");
                Check(dm2 == dm && dm.detailModule == common && dm.titleContent.text == common.name, $"detail: another module rewrites the same window ({dm.titleContent.text})");
                var dc = AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Common, null, null);
                DrawDetail(dc, "detail window / common");
                var ds = AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Scene, null, "b");
                DrawDetail(ds, "detail window / scene b");
                Check(dc == dm && ds == dm && ds.detail == AvmpWindow.DetailKind.Scene && ds.selectedVariantId == "b", "detail: common and scene details use the same single window");
                Check(Resources.FindObjectsOfTypeAll<AvmpWindow>().Count(x => x.detailOnly) == 1, "detail: only one detail window is ever open");
                Check(AvmpWindow.Open() == w, "detail: Tools/MonakaLabo/AVMP/Panel still finds the list window, not a detail window");
                Check(AvmpWindow.RememberedFamily() == family, "window: the opened family is remembered for the next time");
                dm.detail = AvmpWindow.DetailKind.Module; dm.detailModule = null;
                DrawDetail(dm, "detail window / deleted module shows a notice");
                // 旧タブで描いていた場面(上書き・除外・Prefab・Slot)を詳細ウィンドウで
                AvmpEdit.SetOverride(family, va, commonA, AvmpOverrideField.Synced, 0);
                var dsa = AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Scene, null, "a");
                DrawDetail(dsa, "detail window / scene a (with sync override)");
                DrawDetail(AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Scene, null, "b"), "detail window / scene b (excluded common)");
                AvmpEdit.SetPrefab(outfit, gimmickPrefab, "Gimmick_A", "Armature");
                DrawDetail(AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Module, outfit, "a"), "detail window / module with prefab (scene a)");
                DrawDetail(AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Module, outfit, null), "detail window / module with prefab (common)");
                DrawDetail(AvmpWindow.OpenDetail(family, AvmpWindow.DetailKind.Common, null, null), "detail window / common (slot editor)");
                // Base をアバターから読み込む(FX が設定済みなら FX は残す)
                {
                    var bf = ScriptableObject.CreateInstance<AvatarFamily>();
                    var srcGo = new GameObject("BaseSourceAvatar");
                    created.Add(srcGo);
                    var sd = srcGo.AddComponent<VRCAvatarDescriptor>();
                    var fxA = new UnityEditor.Animations.AnimatorController { name = "FX_A" };
                    var fxB = new UnityEditor.Animations.AnimatorController { name = "FX_B" };
                    var ges = new UnityEditor.Animations.AnimatorController { name = "Gesture_A" };
                    sd.customizeAnimationLayers = true;
                    sd.baseAnimationLayers = new[]
                    {
                        new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Gesture, animatorController = ges },
                        new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Action, isDefault = true },
                        new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fxA },
                    };
                    sd.customExpressions = true;
                    sd.expressionsMenu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                    sd.expressionParameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                    Check(!AvmpEdit.BaseMatchesAvatar(bf, sd), "base from avatar: an empty base differs from the avatar");
                    AvmpEdit.LoadBaseFromAvatar(bf, sd);
                    Check(bf.baseFx == null && bf.baseGesture == ges && bf.baseAction == null && bf.baseMenu == sd.expressionsMenu && bf.baseParameters == sd.expressionParameters
                          && bf.baseMode == AvmpBaseMode.UseDescriptor && AvmpEdit.BaseMatchesAvatar(bf, sd),
                        "base from avatar: Gesture / Menu / Parameters are loaded, FX is not, default Action stays empty, mode unchanged");
                    bf.baseFx = fxB;
                    var msg = AvmpEdit.LoadBaseFromAvatar(bf, sd);
                    Check(bf.baseFx == fxB && AvmpEdit.BaseMatchesAvatar(bf, sd), $"base from avatar: a manually set FX is kept ({msg})");
                    Check(AvmpEdit.OriginalAvatar(sd) == sd, "base from avatar: a non-prefab avatar is its own original");
                    Object.DestroyImmediate(bf);
                }
                foreach (var dw in Resources.FindObjectsOfTypeAll<AvmpWindow>().Where(x => x.detailOnly).ToList()) dw.Close();
                w.commonSelected = false; w.selectedVariantId = "a"; Draw("cards / scene a after edits");
            }
            finally
            {
                Application.logMessageReceived -= onLog;
                w.Close();
            }
        }
        catch (Exception e)
        {
            failed++;
            log.AppendLine($"EXCEPTION {e}");
        }
        finally
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            EditorUserSettings.SetConfigValue("AVMP.LastFamily", lastFamily);
        }

        log.Insert(0, $"RESULT {(failed == 0 ? "OK" : $"{failed} FAILED")}\n");
        File.WriteAllText(ResultPath, log.ToString());
        Debug.Log("[AvmpTest]\n" + log);
    }

    /// <summary>単独で回せるテスト(ほかのテストの準備に頼らない物)。名前で選んで回せる。</summary>
    static readonly (string name, Action<Action<bool, string>> run)[] Sections =
    {
        ("EditSceneBinding", CheckEditSceneBinding),
        ("NotPrefabInstances", CheckNotPrefabInstances),
        ("AvatarReferences", CheckAvatarReferences),
        ("NestedMorePage", CheckNestedMorePage),
    };

    /// <summary>
    /// MA が分けた後に VRCFury がもう一度分けると、MA の More が次のページの途中に入る([7 個 + Next] → [More, SPS])。
    /// その More もページ送りとしてほどく。中身を全部移しても空の More が残らない。保存済みの「More」の階層の並びも効く。自分で作った More は変えない。
    /// </summary>
    static void CheckNestedMorePage(Action<bool, string> Check)
    {
        var made = new List<Object>();
        VRCExpressionsMenu.Control Item(string n) => new VRCExpressionsMenu.Control { name = n, type = VRCExpressionsMenu.Control.ControlType.Toggle };
        VRCExpressionsMenu.Control Link(string n, VRCExpressionsMenu sub) => new VRCExpressionsMenu.Control { name = n, type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = sub };
        VRCExpressionsMenu Menu(string name, params VRCExpressionsMenu.Control[] cs)
        {
            var m = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            m.name = name;
            m.controls = cs.ToList();
            made.Add(m);
            return m;
        }
        var rootItems = new[] { "R1", "R2", "R3", "R4", "R5", "R6", "R7" };
        VRCAvatarDescriptor Avatar()
        {
            // MA の More(名前の無いページ)に 4 つ。VRCFury が SPS を足して分け直した形
            var more = Menu("", Item("NadeSystem"), Item("Tabako"), Link("FaceEmo", Menu("FaceEmo", Item("E1"))), Item("type_N"));
            var page2 = Menu("Root (Page 2)", Link("More", more), Item("SPS"));
            var root = Menu("Root", rootItems.Select(Item).Append(Link("Next", page2)).ToArray());
            var go = new GameObject("NestedMoreAvatar");
            made.Add(go);
            var d = go.AddComponent<VRCAvatarDescriptor>();
            d.expressionsMenu = root;
            return d;
        }
        List<string> Names(VRCExpressionsMenu m) => MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Controls(m).Select(c => c.name).ToList();
        IEnumerable<VRCExpressionsMenu.Control> Raw(VRCExpressionsMenu m, HashSet<VRCExpressionsMenu> seen = null)
        {
            seen = seen ?? new HashSet<VRCExpressionsMenu>();
            if (m == null || !seen.Add(m)) yield break;
            foreach (var c in m.controls)
            {
                yield return c;
                if (c.type == VRCExpressionsMenu.Control.ControlType.SubMenu) foreach (var x in Raw(c.subMenu, seen)) yield return x;
            }
        }
        VRCExpressionsMenu Sub(VRCExpressionsMenu m, string name) => MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Controls(m).FirstOrDefault(c => c.name == name)?.subMenu;
        AvmpMenuOrderItem Move(string name, string from) => new AvmpMenuOrderItem { itemName = name, moveFrom = true, fromPath = from };
        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        made.Add(family);
        var v = new AvmpVariant { id = "n", displayName = "N" };
        family.variants.Add(v);
        MonakaLabo.AVMP.Editor.Build.AvmpMenuOrderer Orderer() => new MonakaLabo.AVMP.Editor.Build.AvmpMenuOrderer(o => false, o => { });
        try
        {
            // 記録: More はページなので、中身はルートの項目
            var snaps = MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Snapshot(Avatar().expressionsMenu);
            var rootSnap = snaps.First(x => x.path == "");
            Check(!snaps.Any(x => x.path == "More") && rootSnap.names.SequenceEqual(rootItems.Concat(new[] { "NadeSystem", "Tabako", "FaceEmo", "type_N", "SPS" })),
                $"nested more: a More page inside a page is unfolded ({string.Join(",", rootSnap.names)} / {string.Join(",", snaps.Select(x => x.path))})");

            // 保存済みの並び(前のビルドで More を普通のメニューと見て作った物): More から 3 つを Gimmicks へ、FaceEmo をルートへ
            family.menuOrders.Add(new AvmpMenuOrder { path = "", items = rootItems.Select(n => new AvmpMenuOrderItem { itemName = n })
                .Concat(new[] { new AvmpMenuOrderItem { itemName = "More" }, Move("FaceEmo", "More"), new AvmpMenuOrderItem { itemName = "Gimmicks", newSubMenu = true } }).ToList() });
            family.menuOrders.Add(new AvmpMenuOrder { path = "Gimmicks", items = { Move("NadeSystem", "More"), Move("Tabako", "More"), Move("type_N", "More") } });
            family.menuOrders.Add(new AvmpMenuOrder { path = "More", items = { new AvmpMenuOrderItem { itemName = "type_N" }, new AvmpMenuOrderItem { itemName = "NadeSystem" } } });
            var faceIcon = new Texture2D(4, 4);
            made.Add(faceIcon);
            family.menuIcons.Add(new AvmpMenuIcon { path = "More", itemName = "FaceEmo", icon = faceIcon });
            var d1 = Avatar();
            Orderer().Apply(d1, family, v);
            var names1 = Names(d1.expressionsMenu);
            var gim1 = Sub(d1.expressionsMenu, "Gimmicks");
            Check(!Raw(d1.expressionsMenu).Any(c => c.name == "More") && gim1 != null && Names(gim1).SequenceEqual(new[] { "NadeSystem", "Tabako", "type_N" })
                  && names1.SequenceEqual(rootItems.Concat(new[] { "FaceEmo", "Gimmicks", "SPS" })),
                $"nested more: moving everything out of More leaves no empty More ({string.Join(",", names1)} / {(gim1 != null ? string.Join(",", Names(gim1)) : "no Gimmicks")})");

            // 保存済みの「More」の階層は、ビルドで親の階層に直る。画面の行がビルド結果と一致し、FaceEmo の中も開ける。アイコンも付く
            Check(!family.menuOrders.Any(o => o.path == "More" || o.items.Any(i => i.moveFrom && i.fromPath == "More")) && family.menuIcons.All(i => i.path == "")
                  && family.menuOrders.First(o => o.path == "").items.Any(i => i.itemName == "FaceEmo" && !i.moveFrom),
                $"nested more: saved More paths are rewritten to the parent ({string.Join(" | ", family.menuOrders.Select(o => o.path + ":" + string.Join(",", o.items.Select(i => i.itemName + (i.moveFrom ? "<" + i.fromPath : "")))))})");
            var uiRoot = AvmpMenuOrderModel.Rows(family, v, "").SelectMany(r => r.names).ToList();
            var uiGim = AvmpMenuOrderModel.Rows(family, v, "Gimmicks").SelectMany(r => r.names).ToList();
            var faceNode = AvmpMenuOrderModel.Tree(family, v).children.FirstOrDefault(c => c.row != null && c.row.names.Contains("FaceEmo"));
            Check(uiRoot.SequenceEqual(names1) && uiGim.SequenceEqual(Names(gim1)) && faceNode?.menuPath == "FaceEmo" && faceNode.children.Any(c => c.row.names.Contains("E1"))
                  && MonakaLabo.AVMP.Editor.Build.AvmpMenuContent.Controls(d1.expressionsMenu).First(c => c.name == "FaceEmo").icon == faceIcon,
                $"nested more: the menu screen matches the build ({string.Join(",", uiRoot)} / {string.Join(",", uiGim)} / FaceEmo → {faceNode?.menuPath})");

            // 一部だけ移すと、残りはルートに並ぶ(並びにない物は後ろに、もとの順で)
            family.menuOrders.Clear();
            family.menuOrders.Add(new AvmpMenuOrder { path = "", items = rootItems.Select(n => new AvmpMenuOrderItem { itemName = n }).Append(new AvmpMenuOrderItem { itemName = "Gimmicks", newSubMenu = true }).ToList() });
            family.menuOrders.Add(new AvmpMenuOrder { path = "Gimmicks", items = { Move("NadeSystem", "More") } });
            var d2 = Avatar();
            Orderer().Apply(d2, family, v);
            var names2 = Names(d2.expressionsMenu);
            Check(!Raw(d2.expressionsMenu).Any(c => c.name == "More") && Names(Sub(d2.expressionsMenu, "Gimmicks")).SequenceEqual(new[] { "NadeSystem" })
                  && names2.SequenceEqual(rootItems.Concat(new[] { "Gimmicks", "Tabako", "FaceEmo", "type_N", "SPS" })),
                $"nested more: the rest of More stays in the parent menu ({string.Join(",", names2)})");

            // 保存済みの「More/◯◯」の並びは、ほどいた後の ◯◯ の中で効く
            family.menuOrders.Clear();
            family.menuOrders.Add(new AvmpMenuOrder { path = "More/Nade", items = { new AvmpMenuOrderItem { itemName = "N3" }, new AvmpMenuOrderItem { itemName = "N1" } } });
            var d4 = Avatar();
            var more4 = d4.expressionsMenu.controls[7].subMenu.controls[0].subMenu;
            more4.controls.Insert(0, Link("Nade", Menu("Nade", Item("N1"), Item("N2"), Item("N3"))));
            Orderer().Apply(d4, family, v);
            var nade4 = Sub(d4.expressionsMenu, "Nade");
            Check(nade4 != null && Names(nade4).SequenceEqual(new[] { "N3", "N1", "N2" }),
                $"nested more: a saved order for More/Nade is applied inside Nade ({(nade4 != null ? string.Join(",", Names(nade4)) : "no Nade")})");

            // 移す項目がこの scene に無い「新しい Sub Menu」は、ビルドにも画面にも出ない。項目のある scene では出る。並びのデータは残る
            family.menuOrders.Clear();
            family.menuIcons.Clear();
            family.menuOrders.Add(new AvmpMenuOrder { path = "", items = { new AvmpMenuOrderItem { itemName = "Async", newSubMenu = true } } });
            family.menuOrders.Add(new AvmpMenuOrder { path = "Async", items = { Move("A0", ""), Move("A1", "") } });
            var d5 = Avatar();
            Orderer().Apply(d5, family, v);
            var uiRoot5 = AvmpMenuOrderModel.Rows(family, v, "").Select(r => r.itemName).ToList();
            Check(!Names(d5.expressionsMenu).Contains("Async") && !uiRoot5.Contains("Async") && !AvmpMenuOrderModel.Targets(family, v).Contains("Async")
                  && family.menuOrders.Any(o => o.path == "Async" && o.items.Count == 2),
                $"nested more: a new sub menu with nothing to move in this scene is not built or shown ({string.Join(",", Names(d5.expressionsMenu))} / {string.Join(",", uiRoot5)})");
            var v2 = new AvmpVariant { id = "n2", displayName = "N2" };
            family.variants.Add(v2);
            var d6 = Avatar();
            d6.expressionsMenu.controls.Insert(0, Item("A0"));
            Orderer().Apply(d6, family, v2);
            var async6 = Sub(d6.expressionsMenu, "Async");
            var uiAsync6 = AvmpMenuOrderModel.Rows(family, v2, "Async").Select(r => r.itemName).ToList();
            Check(async6 != null && Names(async6).SequenceEqual(new[] { "A0" }) && AvmpMenuOrderModel.Rows(family, v2, "").Any(r => r.itemName == "Async") && uiAsync6.SequenceEqual(new[] { "A0" }),
                $"nested more: the same sub menu is built and shown where its items exist ({(async6 != null ? string.Join(",", Names(async6)) : "none")} / {string.Join(",", uiAsync6)})");
            // 作りたての空の Sub Menu は、画面には出る
            AvmpMenuOrderModel.AddSubMenu(family, v, "", "Fresh");
            Check(AvmpMenuOrderModel.Rows(family, v, "").Any(r => r.newSubMenu && r.itemName == "Fresh") && AvmpMenuOrderModel.Targets(family, v).Contains("Fresh"),
                "nested more: a freshly added empty sub menu is shown");

            // 自分で作った More(名前のあるアセット)は普通の Sub Menu のまま
            family.menuOrders.Clear();
            family.menuOrders.Add(new AvmpMenuOrder { path = "More", items = { new AvmpMenuOrderItem { itemName = "U2" }, new AvmpMenuOrderItem { itemName = "U1" } } });
            var go3 = new GameObject("OwnMoreAvatar");
            made.Add(go3);
            var d3 = go3.AddComponent<VRCAvatarDescriptor>();
            d3.expressionsMenu = Menu("Root", Item("A"), Link("More", Menu("More", Item("U1"), Item("U2"))));
            Orderer().Apply(d3, family, v);
            var own = Sub(d3.expressionsMenu, "More");
            Check(Names(d3.expressionsMenu).SequenceEqual(new[] { "A", "More" }) && own != null && Names(own).SequenceEqual(new[] { "U2", "U1" })
                  && v.lastBuildMenus.Any(x => x.path == "More"),
                $"nested more: a More menu made by the user is kept and ordered ({string.Join(",", Names(d3.expressionsMenu))} / {(own != null ? string.Join(",", Names(own)) : "none")})");
        }
        finally
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
        }
    }

    /// <summary>名前に words(空白区切り、どれか 1 つ)を含むテストだけを回す。</summary>
    static void RunOnly(string words)
    {
        var log = new StringBuilder();
        var failed = 0;
        void Check(bool ok, string what)
        {
            log.AppendLine($"{(ok ? "PASS" : "FAIL")} {what}");
            if (!ok) failed++;
        }
        var keys = words.Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        var chosen = Sections.Where(x => keys.Any(k => x.name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        var lastFamily = EditorUserSettings.GetConfigValue("AVMP.LastFamily");
        try
        {
            if (chosen.Count == 0)
            {
                failed++;
                log.AppendLine($"FAIL no test matches \"{words}\" (tests: {string.Join(", ", Sections.Select(x => x.name))})");
            }
            else
            {
                for (var i = UnityEngine.SceneManagement.SceneManager.sceneCount - 1; i >= 0; i--)
                {
                    var left = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                    if ((left.path.StartsWith(Dir + "/") || string.IsNullOrEmpty(left.path)) && UnityEngine.SceneManagement.SceneManager.sceneCount > 1)
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(left, true);
                }
                if (AssetDatabase.IsValidFolder(Dir)) AssetDatabase.DeleteAsset(Dir);
                AssetDatabase.CreateFolder("Assets/AvmpTest", "Generated");
                AvmpEditSceneGenerator.Folder = $"{Dir}/AVMPscenes";
                foreach (var (name, run) in chosen)
                {
                    try { run(Check); }
                    catch (Exception e)
                    {
                        failed++;
                        log.AppendLine($"EXCEPTION ({name}) {e}");
                    }
                }
            }
        }
        finally
        {
            AvmpEditSceneGenerator.Folder = AvmpEditSceneGenerator.DefaultFolder;
            Undo.ClearAll();
            EditorUserSettings.SetConfigValue("AVMP.LastFamily", lastFamily);
        }
        log.Insert(0, $"RESULT {(failed == 0 ? "OK" : $"{failed} FAILED")} (only: {string.Join(", ", chosen.Select(x => x.name))})\n");
        File.WriteAllText(ResultPath, log.ToString());
        Debug.Log("[AvmpTest]\n" + log);
    }

    static VRCAvatarDescriptor BuildAvatar(AvatarFamily family, string variantId, List<GameObject> created, VRCExpressionsMenu menu = null, Action<GameObject> prepare = null)
    {
        var go = new GameObject($"AvmpTestAvatar_{variantId}");
        created.Add(go);
        go.AddComponent<Animator>();
        var desc = go.AddComponent<VRCAvatarDescriptor>();
        desc.customizeAnimationLayers = true;
        desc.baseAnimationLayers = new[]
        {
            Layer(VRCAvatarDescriptor.AnimLayerType.Base),
            Layer(VRCAvatarDescriptor.AnimLayerType.Additive),
            Layer(VRCAvatarDescriptor.AnimLayerType.Gesture),
            Layer(VRCAvatarDescriptor.AnimLayerType.Action),
            Layer(VRCAvatarDescriptor.AnimLayerType.FX),
        };
        desc.specialAnimationLayers = new[]
        {
            Layer(VRCAvatarDescriptor.AnimLayerType.Sitting),
            Layer(VRCAvatarDescriptor.AnimLayerType.TPose),
            Layer(VRCAvatarDescriptor.AnimLayerType.IKPose),
        };
        if (menu != null)
        {
            desc.customExpressions = true;
            desc.expressionsMenu = menu;
            desc.expressionParameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            desc.expressionParameters.parameters = new VRCExpressionParameters.Parameter[0];
        }
        var binding = go.AddComponent<AvmpVariantBinding>();
        binding.family = family;
        binding.variantId = variantId;
        prepare?.Invoke(go);

        AvatarProcessor.ProcessAvatar(go);
        return go.GetComponent<VRCAvatarDescriptor>();
    }

    static VRCAvatarDescriptor.CustomAnimLayer Layer(VRCAvatarDescriptor.AnimLayerType t) =>
        new VRCAvatarDescriptor.CustomAnimLayer { type = t, isDefault = true };

    static List<string> FxLayers(VRCAvatarDescriptor d)
    {
        var fx = d.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
        return fx == null ? new List<string>() : fx.layers.Select(l => l.name).ToList();
    }

    static AnimatorController MakeController(string file, string layerName, string param)
    {
        var c = AnimatorController.CreateAnimatorControllerAtPath($"{Dir}/{file}.controller");
        c.AddParameter(param, AnimatorControllerParameterType.Bool);
        c.AddLayer(layerName);
        var layers = c.layers;
        layers[1].defaultWeight = 1;
        layers[1].stateMachine.AddState("Idle");
        c.layers = layers;
        c.RemoveLayer(0);
        return c;
    }

    /// <summary>生成・再生成で、編集用 scene のアバターの AVMP Variant がその scene を指すようになるか(元の scene は変えない)。</summary>
    /// <summary>Module の印は付いているが Prefab のインスタンスではない物があっても、再生成が止まらない。</summary>
    static void CheckNotPrefabInstances(System.Action<bool, string> check)
    {
        var gimGo = new GameObject("NpGim");
        new GameObject("Inner").transform.SetParent(gimGo.transform);
        gimGo.AddComponent<UnityEngine.Animations.ParentConstraint>();
        gimGo.AddComponent<UnityEngine.Animations.LookAtConstraint>();
        var gimPrefab = PrefabUtility.SaveAsPrefabAsset(gimGo, $"{Dir}/NpGim.prefab");
        gimGo.name = "NpRem";
        var remPrefab = PrefabUtility.SaveAsPrefabAsset(gimGo, $"{Dir}/NpRem.prefab");
        Object.DestroyImmediate(gimGo);
        var mGim = ScriptableObject.CreateInstance<AvatarModule>();
        mGim.prefab = gimPrefab;
        mGim.prefabObjectName = "NpGim";
        AssetDatabase.CreateAsset(mGim, $"{Dir}/NpGim.asset");
        var mRem = ScriptableObject.CreateInstance<AvatarModule>();
        mRem.prefab = remPrefab;
        mRem.prefabObjectName = "NpRem";
        AssetDatabase.CreateAsset(mRem, $"{Dir}/NpRem.asset");
        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        family.modules.Add(mGim);
        family.modules.Add(mRem);
        family.commonModules.Add(mGim);
        family.commonModules.Add(mRem);
        AssetDatabase.CreateAsset(family, $"{Dir}/Np.family.asset");

        // scene で作った物に、そのまま印を付けた状態
        var sc = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
        var av = new GameObject("NpAvatar");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(av, sc);
        av.AddComponent<VRCAvatarDescriptor>();
        var beforeGo = new GameObject("Before");
        beforeGo.transform.SetParent(av.transform);
        foreach (var (name, m) in new[] { ("NpGim", mGim), ("NpRem", mRem) })
        {
            var go = new GameObject(name);
            go.transform.SetParent(av.transform);
            go.transform.localPosition = new Vector3(0, 1, 0);
            var inner = new GameObject("Inner");
            inner.transform.SetParent(go.transform);
            go.AddComponent<AvmpModuleInstance>().module = m;
            if (m != mGim) continue;
            // アバター側への参照と、中への参照
            go.AddComponent<UnityEngine.Animations.ParentConstraint>().AddSource(new UnityEngine.Animations.ConstraintSource { sourceTransform = beforeGo.transform, weight = 0.5f });
            go.AddComponent<UnityEngine.Animations.LookAtConstraint>().AddSource(new UnityEngine.Animations.ConstraintSource { sourceTransform = inner.transform, weight = 1 });
        }
        var afterGo = new GameObject("After");
        afterGo.transform.SetParent(av.transform);
        // 外から中への参照
        afterGo.AddComponent<UnityEngine.Animations.LookAtConstraint>().AddSource(new UnityEngine.Animations.ConstraintSource { sourceTransform = av.transform.Find("NpGim/Inner"), weight = 1 });
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc, $"{Dir}/Np.unity");
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
        var v = new AvmpVariant { id = "np", displayName = "np", sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/Np.unity") };
        family.variants.Add(v);
        EditorUtility.SetDirty(family);
        var copy = $"{AvmpEditSceneGenerator.Folder}/Np.unity";

        T Look<T>(System.Func<GameObject, T> f)
        {
            var s2 = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(copy, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try { return f(s2.GetRootGameObjects().First(r => r.name == "NpAvatar")); }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(s2, true); }
        }

        var asked = new List<string>();
        var rep = AvmpEditSceneGenerator.Run(family, null, null, (vv, list) => { asked.AddRange(list.Select(i => i.name)); return AvmpReplaceChoice.Keep; });
        var lines = rep.scenes.SelectMany(x => x.lines).ToList();
        check(rep.errors.Count == 0 && asked.OrderBy(x => x).SequenceEqual(new[] { "NpGim", "NpRem" }) && lines.Count(l => l.Contains("Prefab のインスタンスではない")) == 2,
            $"not prefab: generating does not stop, names the objects ({string.Join(" / ", rep.errors.Concat(lines))})");

        // 無効にした物は、記録できないことをバックアップの確認で知らせる
        family.commonModules.Remove(mRem);
        EditorUtility.SetDirty(family);
        var lost = new List<string>();
        rep = AvmpEditSceneGenerator.Run(family, null, (vv, l) => { lost.AddRange(l); return AvmpBackupChoice.NoBackup; });
        check(rep.errors.Count == 0 && lost.Any(l => l.StartsWith("NpRem:") && l.Contains("Prefab のインスタンスではない")) && Look(a => a.transform.Find("NpRem") == null),
            $"not prefab: disabling one warns that its changes cannot be kept ({string.Join(" / ", rep.errors.Concat(lost))})");

        // キャンセルすると scene は変えない
        var before = File.ReadAllText(copy);
        rep = AvmpEditSceneGenerator.Run(family, null, null, (vv, list) => AvmpReplaceChoice.Cancel);
        check(rep.errors.Count == 1 && File.ReadAllText(copy) == before, "not prefab: cancelling leaves the scene as it is");

        // 途中で止まったら、scene と Family への変更を取り消す
        family.commonModules.Add(mRem);
        EditorUtility.SetDirty(family);
        var records = v.removedRecords.Count;
        AvmpEditSceneGenerator.FailForTest = _ => throw new System.Exception("test failure");
        try { rep = AvmpEditSceneGenerator.Run(family); }
        finally { AvmpEditSceneGenerator.FailForTest = null; }
        check(rep.errors.Count == 1 && rep.errors[0].Contains("test failure") && rep.errors[0].Contains("取り消し") && v.removedRecords.Count == records
              && File.ReadAllText(copy) == before && rep.entry == null,
            $"not prefab: a failure in the middle undoes the scene's changes ({string.Join(" / ", rep.errors)}; records {records} -> {v.removedRecords.Count})");

        // 置き換える
        family.commonModules.Remove(mRem);
        EditorUtility.SetDirty(family);
        var orderBefore = Look(a => string.Join(",", a.transform.Cast<Transform>().Select(t => t.name)));
        rep = AvmpEditSceneGenerator.Run(family, null, null, (vv, list) => AvmpReplaceChoice.Replace);
        lines = rep.scenes.SelectMany(x => x.lines).ToList();
        var state = Look(a =>
        {
            var g = a.transform.Find("NpGim");
            var pc = g != null ? g.GetComponent<UnityEngine.Animations.ParentConstraint>() : null;
            var la = g != null ? g.GetComponent<UnityEngine.Animations.LookAtConstraint>() : null;
            var outer = a.transform.Find("After").GetComponent<UnityEngine.Animations.LookAtConstraint>();
            return (g != null && PrefabUtility.GetCorrespondingObjectFromSource(g.gameObject) == gimPrefab && g.GetComponent<AvmpModuleInstance>()?.module == mGim
                    && g.GetSiblingIndex() == 1 && g.localPosition == new Vector3(0, 1, 0) && a.GetComponentsInChildren<AvmpModuleInstance>(true).Length == 1
                    && pc.sourceCount == 1 && pc.GetSource(0).sourceTransform == a.transform.Find("Before") && Mathf.Approximately(pc.GetSource(0).weight, 0.5f)
                    && la.sourceCount == 1 && la.GetSource(0).sourceTransform == g.Find("Inner")
                    && outer.sourceCount == 1 && outer.GetSource(0).sourceTransform == g.Find("Inner"),
                string.Join(",", a.transform.Cast<Transform>().Select(t => t.name)) + $" before={orderBefore} src={(g != null ? PrefabUtility.GetCorrespondingObjectFromSource(g.gameObject)?.name : "none")} mark={g?.GetComponent<AvmpModuleInstance>()?.module?.name} pos={g?.localPosition} marks={a.GetComponentsInChildren<AvmpModuleInstance>(true).Length} pc={pc?.sourceCount}:{(pc != null && pc.sourceCount > 0 ? pc.GetSource(0).sourceTransform?.name + "/" + pc.GetSource(0).weight : "")} la={la?.sourceCount}:{(la != null && la.sourceCount > 0 ? la.GetSource(0).sourceTransform?.name : "")} outer={outer.sourceCount}:{(outer.sourceCount > 0 ? outer.GetSource(0).sourceTransform?.parent?.name + "/" + outer.GetSource(0).sourceTransform?.name : "")}");
        });
        check(rep.errors.Count == 0 && state.Item1 && lines.Any(l => l.Contains("置き換えました")),
            $"not prefab: replacing makes it an instance of the module's prefab in the same place ({state.Item2}; {string.Join(" / ", rep.errors.Concat(lines))})");
        var asked2 = 0;
        AvmpEditSceneGenerator.Run(family, null, null, (vv, list) => { asked2++; return AvmpReplaceChoice.Keep; });
        check(asked2 == 0, "not prefab: not asked again after replacing");

        // Prefab と作りが違う物は置き換えない
        var odd = new GameObject("NpGim");
        new GameObject("Inner").transform.SetParent(odd.transform);
        new GameObject("Extra").transform.SetParent(odd.transform);
        var oddMark = odd.AddComponent<AvmpModuleInstance>();
        oddMark.module = mGim;
        var why = AvmpSceneSync.ReplaceProblem(oddMark);
        check(why != null && why.Contains("Extra") && AvmpSceneSync.ReplaceWithPrefab(oddMark) == null && odd != null,
            $"not prefab: one whose structure differs from the prefab is not replaced ({why})");
        Object.DestroyImmediate(odd);
    }

    /// <summary>Module の中からアバター側への参照を記録し、ほかの scene に置いたときにつなぎ直す。</summary>
    static void CheckAvatarReferences(System.Action<bool, string> check)
    {
        void Body(GameObject av, bool dupChest, bool noBody)
        {
            av.AddComponent<VRCAvatarDescriptor>();
            var arm = new GameObject("Armature").transform;
            arm.SetParent(av.transform);
            new GameObject("Chest", typeof(Rigidbody)).transform.SetParent(arm);
            if (dupChest) new GameObject("Chest", typeof(Rigidbody)).transform.SetParent(arm);
            new GameObject("Hand", typeof(Rigidbody)).transform.SetParent(arm);
            if (!noBody) new GameObject("Body").AddComponent<SkinnedMeshRenderer>().transform.SetParent(av.transform);
        }
        string MakeScene(string name, bool withGimmick, bool dupChest = false, bool noBody = false)
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
            var path = $"{Dir}/Ref_{name}.unity";
            try
            {
            var av = new GameObject("RefAv");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(av, sc);
            Body(av, dupChest, noBody);
            if (withGimmick)
            {
                var gim = new GameObject("RefGim");
                gim.transform.SetParent(av.transform);
                var chest = av.transform.Find("Armature/Chest");
                var hand = av.transform.Find("Armature/Hand");
                // 配列の中の参照
                var pc = gim.AddComponent<UnityEngine.Animations.ParentConstraint>();
                pc.AddSource(new UnityEngine.Animations.ConstraintSource { sourceTransform = chest, weight = 1 });
                pc.AddSource(new UnityEngine.Animations.ConstraintSource { sourceTransform = hand, weight = 1 });
                // 同じ型の Component が 2 つ
                var socket = new GameObject("Socket");
                socket.transform.SetParent(gim.transform);
                socket.AddComponent<FixedJoint>().connectedBody = chest.GetComponent<Rigidbody>();
                socket.AddComponent<FixedJoint>().connectedBody = hand.GetComponent<Rigidbody>();
                // Component(SkinnedMeshRenderer)への参照
                socket.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.5f, new Renderer[] { av.transform.Find("Body").GetComponent<SkinnedMeshRenderer>() }) });
            }
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc, path);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
            return path;
        }
        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        AssetDatabase.CreateAsset(family, $"{Dir}/Ref.family.asset");
        foreach (var (id, path) in new[] { ("ra", MakeScene("a", true)), ("rb", MakeScene("b", false)), ("rc", MakeScene("c", false, dupChest: true)), ("rd", MakeScene("d", false, noBody: true)) })
        {
            var sa = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            family.variants.Add(new AvmpVariant { id = id, displayName = id, sceneHint = sa, originalScene = sa });
        }
        EditorUtility.SetDirty(family);
        AssetDatabase.SaveAssetIfDirty(family);

        // scene の物から Module を作る
        AvatarModule module = null;
        var log = new List<string>();
        var scA = UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"{Dir}/Ref_a.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
        try
        {
            var gim = scA.GetRootGameObjects().First(r => r.name == "RefAv").transform.Find("RefGim").gameObject;
            var src = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromScene.Find(gim, out var reason);
            check(src != null, $"avatar refs: the gimmick can become a module ({reason})");
            if (src == null) return;
            var others = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromScene.Scan(src);
            module = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromScene.Apply(src, "RefGim", true, others, log);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scA);
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scA, true); }
        var refs = module.avatarReferences;
        check(refs.Count == 5 && refs.Count(r => r.targetType == "ParentConstraint") == 2 && refs.Any(r => r.targetType == "FixedJoint" && r.targetIndex == 1 && r.referencePath == "Armature/Hand" && r.referenceType == "Rigidbody")
              && refs.Any(r => r.targetType == "LODGroup" && r.referenceType == "SkinnedMeshRenderer" && r.referencePath == "Body") && log.Any(l => l.Contains("記録")),
            $"avatar refs: the module records its references to the avatar ({string.Join(", ", refs.Select(r => $"{r.targetPath}/{r.targetType}#{r.targetIndex}.{r.propertyPath}->{r.referencePath}({r.referenceType})"))})");

        string Copy(string id) => AssetDatabase.GetAssetPath(family.FindVariant(id).sceneHint);
        // つながっている先(アバタールートからのパス)。空なら null
        string P(Transform root, Object o)
        {
            var t = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
            return t == null ? null : t.IsChildOf(root) ? AvmpInstanceRecorder.PathFrom(root, t) : "outside:" + t.name;
        }
        string Links(string scenePath)
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var av = sc.GetRootGameObjects().First(r => r.name == "RefAv").transform;
                return Read(av);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
        }
        string Read(Transform av)
        {
            var gim = av.Find("RefGim");
            if (gim == null) return "none";
            var pc = gim.GetComponent<UnityEngine.Animations.ParentConstraint>();
            var la = gim.Find("Socket").GetComponents<FixedJoint>();
            var lod = gim.Find("Socket").GetComponent<LODGroup>().GetLODs();
            return string.Join(",", new[] { P(av, pc.GetSource(0).sourceTransform), P(av, pc.GetSource(1).sourceTransform), P(av, la[0].connectedBody), P(av, la[1].connectedBody),
                P(av, lod.Length > 0 && lod[0].renderers.Length > 0 ? lod[0].renderers[0] : null) }.Select(x => x ?? "null"));
        }
        const string all = "Armature/Chest,Armature/Hand,Armature/Chest,Armature/Hand,Body";

        // 作った scene 以外に置く
        var rep = AvmpEditSceneGenerator.Run(family);
        var msgs = rep.scenes.SelectMany(x => x.lines).ToList();
        check(rep.errors.Count == 0 && family.variants.All(x => x.HasEditScene), $"avatar refs: generated ({string.Join(" / ", rep.errors)})");
        if (rep.errors.Count > 0) return;
        check(rep.errors.Count == 0 && Links(Copy("ra")) == all && Links(Copy("rb")) == all,
            $"avatar refs: placed in another scene, every reference points at that avatar ({Links(Copy("rb"))}; {string.Join(" / ", rep.errors)})");
        check(Links(Copy("rc")) == "null,Armature/Hand,null,Armature/Hand,Body" && msgs.Count(l => l.Contains("RefGim") && l.Contains("Armature/Chest") && l.Contains("決められない")) == 2,
            $"avatar refs: an ambiguous path stays empty and is reported ({Links(Copy("rc"))}; {string.Join(" / ", msgs.Where(l => l.Contains("Chest")))})");
        check(msgs.Any(l => l.Contains("LODGroup") && l.Contains("Body") && l.Contains("見つからない")),
            $"avatar refs: a missing target is reported ({string.Join(" / ", msgs.Where(l => l.Contains("Body")))})");

        // scene で変えた参照・空にした参照は、無効 → 有効にしても変えない
        void EditB(System.Action<Transform> edit)
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Copy("rb"), UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                edit(sc.GetRootGameObjects().First(r => r.name == "RefAv").transform);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
        }
        void SetSource(Component c, int i, Transform t)
        {
            var so = new SerializedObject(c);
            so.FindProperty($"m_Sources.Array.data[{i}].sourceTransform").objectReferenceValue = t;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
        EditB(av =>
        {
            SetSource(av.Find("RefGim").GetComponent<UnityEngine.Animations.ParentConstraint>(), 0, av.Find("Armature/Hand"));
            var joint = av.Find("RefGim/Socket").GetComponents<FixedJoint>()[1];
            joint.connectedBody = null;
            PrefabUtility.RecordPrefabInstancePropertyModifications(joint);
        });
        var rb = family.FindVariant("rb");
        family.FindVariant("rb").excludedCommon.Add(module);
        EditorUtility.SetDirty(family);
        rep = AvmpEditSceneGenerator.Run(family, new[] { rb });
        var removed = Links(Copy("rb"));
        family.FindVariant("rb").excludedCommon.Remove(module);
        EditorUtility.SetDirty(family);
        rep = AvmpEditSceneGenerator.Run(family, new[] { rb });
        check(removed == "none" && Links(Copy("rb")) == "Armature/Hand,Armature/Hand,Armature/Chest,null,Body",
            $"avatar refs: disabling and enabling keeps a changed and an emptied reference ({removed} -> {Links(Copy("rb"))}; {string.Join(" / ", rep.errors)})");

        // 前から置いてあるインスタンスで、Prefab のまま空の参照はつなぐ
        EditB(av =>
        {
            var so = new SerializedObject(av.Find("RefGim/Socket").GetComponent<LODGroup>());
            var prop = so.FindProperty("m_LODs.Array.data[0].renderers.Array.data[0].renderer");
            PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
        });
        var reverted = Links(Copy("rb"));
        rep = AvmpEditSceneGenerator.Run(family, new[] { rb });
        check(reverted.EndsWith(",null") && Links(Copy("rb")) == "Armature/Hand,Armature/Hand,Armature/Chest,null,Body",
            $"avatar refs: an existing instance gets an empty reference linked ({reverted} -> {Links(Copy("rb"))})");

        // scene を複製しても、つながったまま
        var dup = AvmpNewScene.Duplicate(family, family.FindVariant("ra"), "Ref_dup", out var dupRep);
        check(dup != null && dupRep.errors.Count == 0 && Links(AssetDatabase.GetAssetPath(dup.sceneHint)) == all,
            $"avatar refs: a duplicated scene keeps the references ({string.Join(" / ", dupRep.errors)})");

        // ビルドで Prefab から置くときもつなぐ
        var built = BuildAvatar(family, "rb", new List<GameObject>(), null, go => Body(go, false, false));
        check(Read(built.transform) == all, $"avatar refs: a build places the module with its references linked ({Read(built.transform)})");
        Object.DestroyImmediate(built.gameObject);
    }

    static void CheckEditSceneBinding(System.Action<bool, string> check)
    {
        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        AssetDatabase.CreateAsset(family, $"{Dir}/Bind.family.asset");

        void Edit(string path, System.Action<VRCAvatarDescriptor[]> edit)
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                edit(sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VRCAvatarDescriptor>(true)).ToArray());
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
        }
        // 保存したファイルを開き直して見る
        List<(AvatarFamily family, string id)> Read(string path)
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                return sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpVariantBinding>(true)).Select(b => (b.family, b.variantId)).ToList();
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true); }
        }
        AvmpVariant Add(string id, System.Action<UnityEngine.SceneManagement.Scene> fill)
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
            fill(sc);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc, $"{Dir}/Bind_{id}.unity");
            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(sc, true);
            var v = new AvmpVariant { id = id, displayName = id, sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>($"{Dir}/Bind_{id}.unity") };
            family.variants.Add(v);
            return v;
        }
        GameObject Avatar(UnityEngine.SceneManagement.Scene sc, string boundTo)
        {
            var go = new GameObject("BindAvatar");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, sc);
            go.AddComponent<VRCAvatarDescriptor>();
            if (boundTo == null) return go;
            var b = go.AddComponent<AvmpVariantBinding>();
            b.family = family;
            b.variantId = boundTo;
            return go;
        }

        var street = Add("street", sc => Avatar(sc, "street"));
        var dress = Add("dress", sc => Avatar(sc, "street")); // street の scene を複製した物
        var sleep = Add("sleep", sc => Avatar(sc, null));
        // アバターの Prefab に AVMP Variant が入っていて、別の scene を指している
        var prefabGo = new GameObject("BindPrefab", typeof(VRCAvatarDescriptor), typeof(AvmpVariantBinding));
        prefabGo.GetComponent<AvmpVariantBinding>().family = family;
        prefabGo.GetComponent<AvmpVariantBinding>().variantId = "street";
        var prefab = PrefabUtility.SaveAsPrefabAsset(prefabGo, $"{Dir}/BindPrefab.prefab");
        Object.DestroyImmediate(prefabGo);
        var inst = Add("prefab", sc => PrefabUtility.InstantiatePrefab(prefab, sc));
        var two = Add("two", sc => { Avatar(sc, null); Avatar(sc, "street"); });
        EditorUtility.SetDirty(family);

        var sources = family.variants.ToDictionary(v => v.id, v => $"{Dir}/Bind_{v.id}.unity");
        var before = sources.ToDictionary(x => x.Key, x => File.ReadAllText(x.Value));
        string Copy(AvmpVariant v) => $"{Dir}/AVMPscenes/Bind_{v.id}.unity";
        void Expect(AvmpVariant v, string what)
        {
            var found = Read(Copy(v));
            check(found.Count == 1 && found[0].family == family && found[0].id == v.id, $"binding: {what} ({string.Join(",", found.Select(f => $"{(f.family != null ? f.family.name : "null")}/{f.id}"))})");
        }

        var rep = AvmpEditSceneGenerator.Run(family);
        check(rep.errors.Count == 1 && rep.errors[0].StartsWith("two:"), $"binding: only the scene with two unbound avatars is an error ({string.Join(" / ", rep.errors)})");
        Expect(street, "generate keeps a correct one");
        Expect(dress, "generate fixes one that points to another scene");
        Expect(sleep, "generate adds a missing one");
        Expect(inst, "generate fixes one that comes from the avatar prefab");
        var twoFound = Read(Copy(two));
        check(twoFound.Count == 1 && twoFound[0].id == "street", "binding: nothing is bound when the avatar cannot be decided");
        check(sources.All(x => File.ReadAllText(x.Value) == before[x.Key]), "binding: the original scenes are untouched");

        // 編集用 scene を、前の版で作ったような食い違った状態にする
        Edit(Copy(street), a => a.Single().GetComponent<AvmpVariantBinding>().family = null);
        Edit(Copy(dress), a => a.Single().GetComponent<AvmpVariantBinding>().variantId = "street");
        Edit(Copy(sleep), a => Object.DestroyImmediate(a.Single().GetComponent<AvmpVariantBinding>()));
        check(Read(Copy(dress)).Single().id == "street" && Read(Copy(sleep)).Count == 0, "binding: test setup");
        rep = AvmpEditSceneGenerator.Run(family, new[] { street, dress, sleep, inst });
        check(rep.errors.Count == 0, $"binding: regenerate without errors ({string.Join(" / ", rep.errors)})");
        Expect(street, "regenerate fixes a missing family");
        Expect(dress, "regenerate fixes one that points to another scene");
        Expect(sleep, "regenerate adds a missing one");
        Expect(inst, "regenerate keeps the prefab instance's one");
    }

    static VRCExpressionsMenu MakeMenu(params (string label, string param)[] toggles)
    {
        var m = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        m.controls = toggles.Select(t => new VRCExpressionsMenu.Control
        {
            name = t.label, type = VRCExpressionsMenu.Control.ControlType.Toggle,
            parameter = new VRCExpressionsMenu.Control.Parameter { name = t.param }, value = 1,
        }).ToList();
        return m;
    }

    static T Save<T>(T asset, string name) where T : Object
    {
        AssetDatabase.CreateAsset(asset, $"{Dir}/{name}.asset");
        return asset;
    }
}
