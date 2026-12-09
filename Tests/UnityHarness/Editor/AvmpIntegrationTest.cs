using System;
using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP;
using MonakaLabo.AVMP.Editor.Integrate;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

/// <summary>統合 第1段階(スキャンと分類)のテスト。3 つの scene を作って照合結果を確かめる。</summary>
static class AvmpIntegrationTest
{
    public static void Run(string dir, Action<bool, string> check)
    {
        var sub = $"{dir}/Integ";
        AssetDatabase.CreateFolder(dir, "Integ");

        // 素体のパッケージ: 未改変の FX、関係の薄い FX、Gesture、素体 Prefab
        AssetDatabase.CreateFolder(sub, "Vendor");
        var vendor = $"{sub}/Vendor";
        var baseFx = NewFx($"{vendor}/Vendor_FX.controller");
        AddGestureLayer(baseFx, vendor, "base");
        var oldFx = NewFx($"{vendor}/Vendor_FX_Old.controller");
        AddToggle(oldFx, vendor, "old", "Unrelated", "Unrelated");
        NewFx($"{vendor}/Vendor_Gesture.controller");
        var vendorGo = new GameObject("VendorAvatar");
        vendorGo.AddComponent<Animator>();
        var vendorDesc = vendorGo.AddComponent<VRCAvatarDescriptor>();
        // 素体に最初から付いている服(scene B だけ非表示にする)と、どの scene でも表示している部分
        foreach (var part in new[] { "BaseCloth", "BaseBody" })
        {
            var pgo = new GameObject(part);
            pgo.transform.SetParent(vendorGo.transform, false);
            pgo.AddComponent<MeshRenderer>();
        }
        vendorDesc.customizeAnimationLayers = true;
        vendorDesc.baseAnimationLayers = new[]
        {
            new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = false, animatorController = baseFx },
        };
        var vendorAvatar = PrefabUtility.SaveAsPrefabAsset(vendorGo, $"{vendor}/VendorAvatar.prefab");
        Object.DestroyImmediate(vendorGo);

        // MA 対応 Prefab(ギミック)と衣装 Prefab
        var gimmickGo = new GameObject("Sparkle");
        var maParams = gimmickGo.AddComponent<ModularAvatarParameters>();
        maParams.parameters = new List<ParameterConfig> { new ParameterConfig { nameOrPrefix = "Sparkle", syncType = ParameterSyncType.Bool } };
        var gimmickPrefab = PrefabUtility.SaveAsPrefabAsset(gimmickGo, $"{sub}/Sparkle.prefab");
        Object.DestroyImmediate(gimmickGo);
        var costumeGo = new GameObject("Costume_C");
        costumeGo.AddComponent<ModularAvatarMergeArmature>();
        // 部分: Coat / Hood(Prefab で非表示 = 衣装のメニューで切り替える物) / Belt(scene C で非表示にする)
        foreach (var part in new[] { "Coat", "Hood", "Belt" })
        {
            var pgo = new GameObject(part);
            pgo.transform.SetParent(costumeGo.transform, false);
            pgo.AddComponent<MeshRenderer>();
            if (part == "Hood") pgo.SetActive(false);
        }
        var costumePrefab = PrefabUtility.SaveAsPrefabAsset(costumeGo, $"{sub}/Costume_C.prefab");
        Object.DestroyImmediate(costumeGo);

        var scenesBefore = SceneManager.sceneCount;
        var a = MakeScene(sub, "A", topTarget: "Jacket", wing: true, hatDefault: 1, prefabs: new[] { gimmickPrefab }, vendorAvatar);
        var b = MakeScene(sub, "B", topTarget: "Jacket", wing: false, hatDefault: 0, prefabs: new[] { gimmickPrefab }, vendorAvatar);
        var c = MakeScene(sub, "C", topTarget: "Shirt", wing: false, hatDefault: 0, prefabs: new[] { costumePrefab }, vendorAvatar);

        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        family.baseFx = baseFx;
        foreach (var (id, path) in new[] { ("a", a), ("b", b), ("c", c) })
        {
            family.variants.Add(new AvmpVariant { id = id, displayName = id.ToUpper(), sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) });
        }
        AssetDatabase.CreateAsset(family, $"{sub}/Integ.family.asset");

        // 素体の FX の候補探し
        var search = AvmpBaseFxFinder.Find(family);
        var names = string.Join(", ", search.candidates.Select(x => $"{x.controller.name}{(x.recommended ? "*" : "")}"));
        check(search.candidates.FirstOrDefault()?.controller == baseFx && search.candidates[0].recommended, $"base fx finder: vendor FX recommended ({names}) {search.message}");
        check(search.candidates.Any(x => x.controller == oldFx && !x.recommended) && search.candidates.All(x => x.controller.name != "Vendor_Gesture"),
            "base fx finder: unrelated FX listed but not recommended, Gesture excluded");
        check(SceneManager.sceneCount == scenesBefore, "base fx finder: scenes closed again");

        var result = new AvmpIntegrationScanner().Scan(family);
        check(SceneManager.sceneCount == scenesBefore, "integrate: scanned scenes are closed again");
        check(result.scenes.All(s => s.error == null), "integrate: all scenes scanned " + string.Join(" / ", result.scenes.Select(s => s.error)));

        IntegrationCandidate Find(string name, params string[] members) => result.candidates.FirstOrDefault(x =>
            x.name == name && x.members.Count == members.Length && members.All(x.members.ContainsKey));

        var summary = string.Join(", ", result.candidates.Select(x => $"{x.name}:{x.verdict}[{string.Join("", x.members.Keys)}]{(x.conflict ? "!" : "")}"));
        check(Find("Base_Face", "a", "b", "c")?.verdict == AvmpVerdict.Base, $"integrate: Base_Face is Base ({summary})");
        var hat = Find("Hat", "a", "b", "c");
        check(hat?.verdict == AvmpVerdict.Common && !hat.conflict, "integrate: Hat is Common (separate clip assets, same content; defaults differ)");
        check(hat != null && hat.Representative.layers.Count == 1 && hat.Representative.menuItems.Count == 1 && hat.Representative.parameters.Count == 1,
            "integrate: Hat groups param + layer + menu item");
        var topAb = Find("Top", "a", "b");
        var topC = Find("Top", "c");
        check(topAb?.verdict == AvmpVerdict.Shared && topAb.conflict, "integrate: Top (Jacket) is Shared by A,B with conflict flag");
        check(topC?.verdict == AvmpVerdict.Individual && topC.conflict, "integrate: Top (Shirt) is Individual in C with conflict flag");
        check(Find("Wing", "a")?.verdict == AvmpVerdict.Individual, "integrate: Wing is Individual in A");
        var sparkle = Find("Sparkle", "a", "b");
        check(sparkle?.verdict == AvmpVerdict.Shared && sparkle.kind == AvmpGimmickKind.Prefab, "integrate: MA prefab is Shared (Prefab)");
        check(result.candidates.All(x => x.name != "Leftover") && result.scenes.First(s => s.variantId == "b").notes.Any(n => n.Contains("Leftover")),
            "integrate: unused parameter is reported as a note, not a candidate");
        var report = AvmpScanReport.Build(result);
        check(report.Contains("CONFLICT") && report.Contains("animation の対象が異なる(") && !report.Contains("こちら"), "integrate: report describes conflict differences");
        var costume = Find("Costume_C", "c");
        check(costume?.verdict == AvmpVerdict.Individual && costume.kind == AvmpGimmickKind.Prefab && costume.Representative.blockReasons.Count == 0,
            "integrate: costume prefab (Merge Armature) is a Prefab candidate like any other");
        check(costume != null && costume.parts.Select(x => x.path).SequenceEqual(new[] { "Coat", "Hood", "Belt" })
            && costume.parts[0].shown["c"] && costume.parts[1].shown["c"] && !costume.parts[2].shown["c"] && costume.parts.All(x => x.create),
            $"integrate: costume parts are proposed as children; only the part hidden in the scene counts as hidden ({string.Join(",", costume?.parts.Select(x => $"{x.path}={x.shown["c"]}") ?? new string[0])})");

        check(result.avatarParts.Count == 1 && result.avatarParts[0].path == "BaseCloth" && result.avatarParts[0].create
            && result.avatarParts[0].shown["a"] && !result.avatarParts[0].shown["b"] && result.avatarParts[0].shown["c"] && result.avatarPartsName == "VendorAvatar" && result.avatarPrefab == vendorAvatar,
            $"integrate: an avatar part shown only in some scenes is proposed as a child ({string.Join(",", result.avatarParts.Select(x => x.path))} / {result.avatarPartsName})");

        // 提案画面の描画
        var errors = new List<string>();
        Application.LogCallback onLog = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) errors.Add(msg); };
        Application.logMessageReceived += onLog;
        var w = AvmpIntegrateWindow.Open(family);
        try
        {
            var repaintNow = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var step in new[] { AvmpIntegrateWindow.Step.Prepare, AvmpIntegrateWindow.Step.Review, AvmpIntegrateWindow.Step.Select, AvmpIntegrateWindow.Step.Apply })
            {
                w.result = step == AvmpIntegrateWindow.Step.Prepare ? null : result;
                w.step = step;
                var before = AvmpIntegrateWindow.CompletedGuiCount;
                repaintNow?.Invoke(w, null);
                check(AvmpIntegrateWindow.CompletedGuiCount > before && errors.Count == 0 && w.step == step,
                    $"integrate: window draws step {step} " + string.Join(" | ", errors));
            }
            check(w.selected.Count == AvmpIntegrationApplier.DefaultSelection(result).Count, "integrate: window starts with default selection");
        }
        finally
        {
            Application.logMessageReceived -= onLog;
            w.Close();
        }

        Apply(family, result, gimmickPrefab, costumePrefab, $"{sub}/FX_A.controller", check);
    }

    /// <summary>適用(第2段階)のテスト。</summary>
    static void Apply(AvatarFamily family, IntegrationResult result, GameObject gimmickPrefab, GameObject costumePrefab, string fxAPath, Action<bool, string> check)
    {
        var selection = AvmpIntegrationApplier.DefaultSelection(result);
        check(selection.All(c => c.verdict != AvmpVerdict.Base) && selection.Count == result.candidates.Count(c => c.verdict != AvmpVerdict.Base),
            "apply: default selection = all non-Base candidates");
        var report = AvmpIntegrationApplier.Apply(family, result, selection);
        try
        {
            check(report.applied && report.errors.Count == 0, "apply: applied without errors " + report);
            if (!report.applied) return;

            AvatarModule M(string name) => report.modules.FirstOrDefault(m => m.name == name);
            AvmpVariant V(string id) => family.FindVariant(id);
            var hat = M("Hat");
            check(hat != null && family.commonModules.Count(m => m.parent == null && !m.IsAvatarParts) == 1 && family.commonModules[0] == hat, "apply: Hat registered as the only common module");
            var hatFx = hat?.layers.FirstOrDefault()?.controller as AnimatorController;
            check(hatFx != null && hatFx.layers.Select(l => l.name).SequenceEqual(new[] { "Hat" }) && hatFx.parameters.Select(x => x.name).SequenceEqual(new[] { "Hat" }),
                "apply: Hat module FX has only the Hat layer and parameter");
            check(hat != null && hat.menuEntries.Count == 1 && hat.menuEntries[0].targetPath == "" && hat.menuEntries[0].menu.controls.Single().name == "Hat",
                "apply: Hat module menu goes to root");
            check(hat != null && new[] { ("a", 1f), ("b", 0f), ("c", 0f) }.All(x => Mathf.Approximately(V(x.Item1).Effective(hat.parameters[0]).defaultValue, x.Item2)),
                "apply: per-scene Hat defaults kept as overrides");

            var topAb = M("Top (A,B)");
            var topC = M("Top (C)");
            check(topAb != null && V("a").modules.Contains(topAb) && V("b").modules.Contains(topAb) && !V("c").modules.Contains(topAb), "apply: Top (A,B) in a and b");
            check(topC != null && V("c").modules.Contains(topC), "apply: Top (C) in c");
            check(M("Wing") != null && V("a").modules.Contains(M("Wing")), "apply: Wing in a");
            var sparkle = M("Sparkle");
            check(sparkle != null && sparkle.prefab == gimmickPrefab && sparkle.prefabObjectName == "Sparkle" && sparkle.prefabParentPath == ""
                && V("a").modules.Contains(sparkle) && V("b").modules.Contains(sparkle), "apply: Sparkle prefab module in a and b");
            var costume = M("Costume_C");
            check(costume != null && costume.prefab == costumePrefab && V("c").modules.Contains(costume), "apply: costume prefab module in c, using the original prefab");
            var kids = family.Children(costume).ToList();
            AvatarModule Kid(string path) => kids.FirstOrDefault(k => k.partPath == path);
            check(kids.Count == 3 && V("c").modules.Contains(Kid("Coat")) && V("c").modules.Contains(Kid("Hood")) && !V("c").modules.Contains(Kid("Belt")),
                "apply: costume parts become children, enabled where shown");
            var descC = SceneManager.GetSceneByPath(AssetDatabase.GetAssetPath(family.variants[2].sceneHint))
                .GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>(true)).First();
            var beltC = descC.transform.Find("Costume_C/Belt");
            var beltMark = beltC != null ? beltC.GetComponent<AvmpDisabledPart>() : null;
            check(beltMark != null && beltMark.module == Kid("Belt") && beltMark.wasActive && !beltC.gameObject.activeSelf && beltC.CompareTag("EditorOnly")
                && descC.transform.Find("Costume_C/Hood").GetComponent<AvmpDisabledPart>() == null,
                "apply: the part hidden in the scene is marked as a disabled child (shown again when enabled)");

            var body = report.avatarParts;
            var cloth = body != null ? family.Children(body).SingleOrDefault() : null;
            check(body != null && body.IsAvatarParts && body.avatarPrefab != null && body.avatarPrefab.name == "VendorAvatar" && family.commonModules.Contains(body) && cloth != null && cloth.partPath == "BaseCloth"
                && family.commonModules.Contains(cloth) && V("b").excludedCommon.Contains(cloth) && !V("a").excludedCommon.Contains(cloth),
                "apply: the avatar part becomes a child of an avatar-parts module, disabled in the scene that hid it");
            var descB = SceneManager.GetSceneByPath(AssetDatabase.GetAssetPath(family.variants[1].sceneHint))
                .GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>(true)).First();
            var clothB = descB.transform.Find("BaseCloth");
            check(clothB.GetComponent<AvmpDisabledPart>()?.module == cloth && clothB.GetComponent<AvmpDisabledPart>().wasActive && clothB.CompareTag("EditorOnly"),
                "apply: the avatar part hidden in scene B is marked as disabled");

            var descA = SceneManager.GetSceneByPath(family.variants[0].sceneHint != null ? AssetDatabase.GetAssetPath(family.variants[0].sceneHint) : "")
                .GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>(true)).First();
            var fxA = AssetDatabase.LoadAssetAtPath<AnimatorController>(fxAPath);
            var newFxA = Fx(descA);
            check(newFxA != fxA && newFxA.layers.Select(l => l.name).SequenceEqual(new[] { "Base Layer", "Base_Face" }), "apply: scene A FX replaced by trimmed copy");
            check(fxA.layers.Length == 5, "apply: original FX untouched");
            check(descA.expressionParameters.parameters.Length == 0 && descA.expressionsMenu.controls.Count == 0, "apply: scene A params and menu trimmed");
            AvatarModule Mark() => descA.transform.Find("Sparkle")?.GetComponent<AvmpModuleInstance>()?.module;
            check(descA.transform.Find("Sparkle") != null && Mark() == sparkle, "apply: Sparkle instance stays in scene A, marked as the module's instance");
            var binding = descA.GetComponent<AvmpVariantBinding>();
            check(binding != null && binding.family == family && binding.variantId == "a", "apply: AVMP Variant attached");

            // Undo / Redo
            Undo.PerformUndo();
            check(family.commonModules.Count == 0 && Fx(descA) == fxA && descA.transform.Find("Sparkle") != null && Mark() == null && descA.GetComponent<AvmpVariantBinding>() == null,
                $"apply: one Undo restores family and scene (common={family.commonModules.Count} fx={Fx(descA)?.name} mark={Mark() != null} binding={descA.GetComponent<AvmpVariantBinding>() != null})");
            Undo.PerformRedo();
            check(family.commonModules.Count == 3 && Fx(descA) == newFxA && Mark() == sparkle, "apply: Redo re-applies");

            // ビルドして、元と同じ中身になるか
            var clone = Object.Instantiate(descA.gameObject);
            try
            {
                nadena.dev.ndmf.AvatarProcessor.ProcessAvatar(clone);
                var built = clone.GetComponent<VRCAvatarDescriptor>();
                var layers = Fx(built).layers.Select(l => l.name).ToList();
                check(new[] { "Base_Face", "Hat", "Top", "Wing" }.All(layers.Contains), "apply build: A has Base_Face, Hat, Top, Wing layers: " + string.Join(",", layers));
                var prms = built.expressionParameters.parameters;
                check(new[] { "Hat", "Top", "Wing", "Sparkle" }.All(n => prms.Any(x => x.name == n)), "apply build: A has Hat, Top, Wing, Sparkle parameters");
                check(Mathf.Approximately(prms.First(x => x.name == "Hat").defaultValue, 1), "apply build: A Hat default is 1");
                var menu = built.expressionsMenu.controls.Select(x => x.name).ToList();
                check(new[] { "Hat", "Top", "Wing" }.All(menu.Contains), "apply build: A menu has Hat, Top, Wing: " + string.Join(",", menu));
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }
        finally
        {
            foreach (var path in report.openedScenes)
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    static AnimatorController Fx(VRCAvatarDescriptor d) =>
        d.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;

    static string MakeScene(string dir, string name, string topTarget, bool wing, float hatDefault, GameObject[] prefabs, GameObject vendorAvatar)
    {
        // 開いているシーンが未保存の Untitled だと NewScene(Additive) できないので、空のシーンファイルを作って開く
        var path = $"{dir}/Integ_{name}.unity";
        System.IO.File.WriteAllText(path, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
        AssetDatabase.ImportAsset(path);
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        // 素体 Prefab を置いて、scene ごとに改変する
        var avatar = (GameObject)PrefabUtility.InstantiatePrefab(vendorAvatar, scene);
        avatar.name = $"Avatar_{name}";
        var desc = avatar.GetComponent<VRCAvatarDescriptor>();

        var fx = NewFx($"{dir}/FX_{name}.controller");
        AddGestureLayer(fx, dir, name);
        AddToggle(fx, dir, name, "Hat", "Hat");
        AddToggle(fx, dir, name, "Top", topTarget);
        if (wing) AddToggle(fx, dir, name, "Wing", "Wing");

        var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        menu.controls = new[] { "Hat", "Top" }.Concat(wing ? new[] { "Wing" } : new string[0]).Select(p => new VRCExpressionsMenu.Control
        {
            name = p, type = VRCExpressionsMenu.Control.ControlType.Toggle, value = 1,
            parameter = new VRCExpressionsMenu.Control.Parameter { name = p },
        }).ToList();
        AssetDatabase.CreateAsset(menu, $"{dir}/Menu_{name}.asset");
        var prms = ScriptableObject.CreateInstance<VRCExpressionParameters>();
        prms.parameters = menu.controls.Select(ctl => new VRCExpressionParameters.Parameter
        {
            name = ctl.name, valueType = VRCExpressionParameters.ValueType.Bool, saved = true, networkSynced = true,
            defaultValue = ctl.name == "Hat" ? hatDefault : 0,
        }).ToArray();
        if (name == "B")
        {
            // レイヤーもメニューも無い、残っているだけのパラメータ
            prms.parameters = prms.parameters.Concat(new[] { new VRCExpressionParameters.Parameter { name = "Leftover", valueType = VRCExpressionParameters.ValueType.Bool, saved = true, networkSynced = true } }).ToArray();
        }
        AssetDatabase.CreateAsset(prms, $"{dir}/Params_{name}.asset");

        desc.customizeAnimationLayers = true;
        desc.baseAnimationLayers = new[]
        {
            new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Base, isDefault = true },
            new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Additive, isDefault = true },
            new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Gesture, isDefault = true },
            new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.Action, isDefault = true },
            new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = false, animatorController = fx },
        };
        desc.customExpressions = true;
        desc.expressionsMenu = menu;
        desc.expressionParameters = prms;
        PrefabUtility.RecordPrefabInstancePropertyModifications(desc);

        if (name == "B") avatar.transform.Find("BaseCloth").gameObject.SetActive(false);
        foreach (var p in prefabs)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, scene);
            inst.transform.SetParent(avatar.transform, false);
            var belt = inst.transform.Find("Belt");
            if (belt != null) belt.gameObject.SetActive(false);
        }

        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.CloseScene(scene, true);
        return path;
    }

    static AnimatorController NewFx(string path) => AnimatorController.CreateAnimatorControllerAtPath(path);

    /// <summary>組み込みパラメータ GestureLeft だけを使う表情系レイヤー(全 scene と素体で同じ中身)。</summary>
    static void AddGestureLayer(AnimatorController c, string dir, string suffix)
    {
        if (c.parameters.All(p => p.name != "GestureLeft")) c.AddParameter("GestureLeft", AnimatorControllerParameterType.Int);
        c.AddLayer("Base_Face");
        var layers = c.layers;
        var l = layers[layers.Length - 1];
        l.defaultWeight = 1;
        var idle = l.stateMachine.AddState("Idle");
        var fist = l.stateMachine.AddState("Fist");
        fist.motion = Clip($"{dir}/Face_{suffix}.anim", "Body", "blendShape.smile", 100, typeof(SkinnedMeshRenderer));
        var t = idle.AddTransition(fist);
        t.AddCondition(AnimatorConditionMode.Equals, 1, "GestureLeft");
        t.hasExitTime = false;
        c.layers = layers;
    }

    static void AddToggle(AnimatorController c, string dir, string scene, string param, string targetPath)
    {
        c.AddParameter(param, AnimatorControllerParameterType.Bool);
        c.AddLayer(param);
        var layers = c.layers;
        var l = layers[layers.Length - 1];
        l.defaultWeight = 1;
        var off = l.stateMachine.AddState("Off");
        var on = l.stateMachine.AddState("On");
        on.motion = Clip($"{dir}/{param}_{scene}.anim", targetPath, "m_IsActive", 1, typeof(GameObject));
        var t1 = off.AddTransition(on);
        t1.AddCondition(AnimatorConditionMode.If, 0, param);
        t1.hasExitTime = false;
        var t2 = on.AddTransition(off);
        t2.AddCondition(AnimatorConditionMode.IfNot, 0, param);
        t2.hasExitTime = false;
        c.layers = layers;
    }

    static AnimationClip Clip(string path, string target, string property, float value, Type type)
    {
        var clip = new AnimationClip();
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(target, type, property), AnimationCurve.Constant(0, 0, value));
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }
}
