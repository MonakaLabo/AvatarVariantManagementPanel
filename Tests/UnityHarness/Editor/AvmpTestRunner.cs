using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MonakaLabo.AVMP;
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
            File.Delete(Trigger);
            Run();
        };
    }

    [MenuItem("Tools/AVMP/Run Self Test")]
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
        try
        {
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
            Check(AssetDatabase.GetAssetPath(created1) == $"{Dir}/Modules/Hoodie.asset" && v1.modules.Contains(created1), "edit: create module asset next to family");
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
                w.top = AvmpWindow.TopTab.Manage; w.sub = AvmpWindow.SubTab.Parameter; w.selectedVariantId = null; Draw("manage / no scene");
                AvmpEdit.SetOverride(family, va, commonA, AvmpOverrideField.Synced, 0);
                w.selectedVariantId = "a"; Draw("manage / scene a (with override)");
                w.selectedVariantId = "b"; Draw("manage / scene b (excluded common)");
                w.sub = AvmpWindow.SubTab.Menu; Draw("manage / menu placeholder");
                AvmpEdit.SetPrefab(outfit, gimmickPrefab, "Gimmick_A", "Armature");
                w.sub = AvmpWindow.SubTab.Prefab; w.selectedVariantId = null; Draw("manage / prefab / no scene");
                w.selectedVariantId = "a"; Draw("manage / prefab / scene a (shared outfit)");
                w.selectedVariantId = "b"; Draw("manage / prefab / scene b (excluded common)");
                w.top = AvmpWindow.TopTab.Edit; w.sub = AvmpWindow.SubTab.Parameter; w.editingModule = common; Draw("edit / parameter");
                w.sub = AvmpWindow.SubTab.Layer; Draw("edit / layer");
                w.sub = AvmpWindow.SubTab.Prefab; w.editingModule = outfit; Draw("edit / prefab");
                w.editingModule = null; Draw("edit / no module");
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
        }

        log.Insert(0, $"RESULT {(failed == 0 ? "OK" : $"{failed} FAILED")}\n");
        File.WriteAllText(ResultPath, log.ToString());
        Debug.Log("[AvmpTest]\n" + log);
    }

    static VRCAvatarDescriptor BuildAvatar(AvatarFamily family, string variantId, List<GameObject> created)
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
        var binding = go.AddComponent<AvmpVariantBinding>();
        binding.family = family;
        binding.variantId = variantId;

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
