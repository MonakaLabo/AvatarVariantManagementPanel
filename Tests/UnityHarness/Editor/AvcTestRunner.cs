using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MonakaLabo.AvatarVariantComposer;
using MonakaLabo.AvatarVariantComposer.Editor.Validation;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

/// <summary>
/// Temp/avc_run_test を作ると実行。テスト用の Family / Module / アバターを生成し、
/// NDMF でビルドして結果を検証、Temp/avc_test_result.txt に書き出す。
/// </summary>
[InitializeOnLoad]
static class AvcTestRunner
{
    const string Trigger = "Temp/avc_run_test";
    const string ResultPath = "Temp/avc_test_result.txt";
    const string Dir = "Assets/AvcTest/Generated";
    static double _next;

    static AvcTestRunner()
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

    [MenuItem("Tools/AvatarVariantComposer/Run Self Test")]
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
            AssetDatabase.CreateFolder("Assets/AvcTest", "Generated");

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
            common.parameters.Add(new AvcParameter { name = "Common_A", type = AvcParameterType.Bool, saved = true, synced = true });
            common.layers.Add(new AvcLayer { controller = MakeController("FX_Common", "AVC_Test_Common", "Common_A") });
            common.menuEntries.Add(new AvcMenuEntry { slotId = "root", menu = Save(MakeMenu(("Common A", "Common_A")), "Menu_Common") });
            Save(common, "Common.module");

            var outfit = ScriptableObject.CreateInstance<AvatarModule>();
            outfit.parameters.Add(new AvcParameter { name = "Outfit_Top", type = AvcParameterType.Bool, defaultValue = 1, saved = true, synced = true });
            outfit.parameters.Add(new AvcParameter { name = "Outfit_Local", type = AvcParameterType.Float, synced = false });
            outfit.layers.Add(new AvcLayer { controller = MakeController("FX_Outfit", "AVC_Test_Outfit", "Outfit_Top") });
            outfit.menuEntries.Add(new AvcMenuEntry { slotId = "outfit", menu = Save(MakeMenu(("Top", "Outfit_Top")), "Menu_Outfit") });
            Save(outfit, "Outfit.module");

            // --- Family ---
            var family = ScriptableObject.CreateInstance<AvatarFamily>();
            family.baseMode = AvcBaseMode.OverrideDescriptor;
            family.baseFx = baseFx;
            family.baseMenu = rootMenu;
            family.baseParameters = baseParams;
            family.menuSlots.Add(new AvcMenuSlot { id = "root", menu = rootMenu });
            family.menuSlots.Add(new AvcMenuSlot { id = "outfit", menu = outfitMenu, parentSlotId = "root" });
            family.commonModules.Add(common);
            family.variants.Add(new AvcVariant { id = "a", displayName = "A", modules = { outfit } });
            family.variants.Add(new AvcVariant
            {
                id = "b", displayName = "B", modules = { outfit }, excludedCommon = { common },
                parameterOverrides = { new AvcParameterOverride { name = "Outfit_Top", overrideDefault = true, defaultValue = 0 } },
            });
            Save(family, "Test.family");

            // --- Validator ---
            var issues = AvcValidator.Validate(family);
            Check(issues.All(i => i.severity != AvcSeverity.Error), $"validator: no errors ({string.Join(" / ", issues.Select(i => i.message))})");
            Check(AvcValidator.CountSyncedBits(family, family.variants[0]) == 8 + 1 + 1, "validator: variant a = 10 bits (Int 8 + 2 Bool)");
            Check(AvcValidator.CountSyncedBits(family, family.variants[1]) == 8 + 1, "validator: variant b = 9 bits (common excluded)");

            var bad = ScriptableObject.CreateInstance<AvatarModule>();
            bad.parameters.Add(new AvcParameter { name = "Common_A", type = AvcParameterType.Int });
            bad.menuEntries.Add(new AvcMenuEntry { slotId = "nope", menu = outfitMenu });
            family.variants[0].modules.Add(bad);
            var badIssues = AvcValidator.Validate(family);
            Check(badIssues.Any(i => i.severity == AvcSeverity.Error && i.message.Contains("型")), "validator: detects type conflict");
            Check(badIssues.Any(i => i.severity == AvcSeverity.Error && i.message.Contains("nope")), "validator: detects missing slot");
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
            Check(aLayers.Contains("AVC_Test_Common") && aLayers.Contains("AVC_Test_Outfit"), "a: module FX layers merged");
            Check(aLayers.IndexOf("AVC_Test_Common") < aLayers.IndexOf("AVC_Test_Outfit"), "a: common layer below variant layer");
            var aRoot = a.expressionsMenu.controls.Select(c => c.name).ToList();
            Check(aRoot.Contains("Common A"), $"a: common menu installed at root ({string.Join(",", aRoot)})");
            var aOutfit = a.expressionsMenu.controls.FirstOrDefault(c => c.name == "Outfit")?.subMenu;
            Check(aOutfit != null && aOutfit.controls.Any(c => c.name == "Top"), "a: outfit menu installed into outfit slot");
            Check(a.GetComponentInChildren<AvcVariantBinding>(true) == null, "a: AVC Variant component removed");

            // --- Build variant b ---
            var b = BuildAvatar(family, "b", created);
            var bParams = b.expressionParameters.parameters.ToDictionary(p => p.name);
            Check(!bParams.ContainsKey("Common_A"), "b: excluded common parameter absent");
            Check(bParams.TryGetValue("Outfit_Top", out var btop) && Mathf.Approximately(btop.defaultValue, 0), "b: Outfit_Top default overridden to 0");
            Check(!FxLayers(b).Contains("AVC_Test_Common"), "b: excluded common layer absent");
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
        Debug.Log("[AvcTest]\n" + log);
    }

    static VRCAvatarDescriptor BuildAvatar(AvatarFamily family, string variantId, List<GameObject> created)
    {
        var go = new GameObject($"AvcTestAvatar_{variantId}");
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
        var binding = go.AddComponent<AvcVariantBinding>();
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
