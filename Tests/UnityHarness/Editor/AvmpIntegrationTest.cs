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

        // 素体標準の FX(Base 判定用)
        var baseFx = NewFx($"{sub}/BaseFx.controller");
        AddGestureLayer(baseFx, sub, "base");

        // MA 対応 Prefab(ギミック)と衣装 Prefab
        var gimmickGo = new GameObject("Sparkle");
        var maParams = gimmickGo.AddComponent<ModularAvatarParameters>();
        maParams.parameters = new List<ParameterConfig> { new ParameterConfig { nameOrPrefix = "Sparkle", syncType = ParameterSyncType.Bool } };
        var gimmickPrefab = PrefabUtility.SaveAsPrefabAsset(gimmickGo, $"{sub}/Sparkle.prefab");
        Object.DestroyImmediate(gimmickGo);
        var costumeGo = new GameObject("Costume_C");
        costumeGo.AddComponent<ModularAvatarMergeArmature>();
        var costumePrefab = PrefabUtility.SaveAsPrefabAsset(costumeGo, $"{sub}/Costume_C.prefab");
        Object.DestroyImmediate(costumeGo);

        var scenesBefore = SceneManager.sceneCount;
        var a = MakeScene(sub, "A", topTarget: "Jacket", wing: true, hatDefault: 1, prefabs: new[] { gimmickPrefab });
        var b = MakeScene(sub, "B", topTarget: "Jacket", wing: false, hatDefault: 0, prefabs: new[] { gimmickPrefab });
        var c = MakeScene(sub, "C", topTarget: "Shirt", wing: false, hatDefault: 0, prefabs: new[] { costumePrefab });

        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        family.baseFx = baseFx;
        foreach (var (id, path) in new[] { ("a", a), ("b", b), ("c", c) })
        {
            family.variants.Add(new AvmpVariant { id = id, displayName = id.ToUpper(), sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) });
        }
        AssetDatabase.CreateAsset(family, $"{sub}/Integ.family.asset");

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
        check(report.Contains("CONFLICT") && report.Contains("animation が動かす対象が違う"), "integrate: report describes conflict differences");
        check(result.scenes.First(s => s.variantId == "c").notes.Any(n => n.Contains("Costume_C")), "integrate: costume prefab reported as out of scope");

        // 提案画面の描画
        var errors = new List<string>();
        Application.LogCallback onLog = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) errors.Add(msg); };
        Application.logMessageReceived += onLog;
        var w = AvmpIntegrateWindow.Open(family);
        try
        {
            w.result = result;
            var repaintNow = typeof(EditorWindow).GetMethod("RepaintImmediately", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var before = AvmpIntegrateWindow.CompletedGuiCount;
            repaintNow?.Invoke(w, null);
            check(AvmpIntegrateWindow.CompletedGuiCount > before && errors.Count == 0, "integrate: proposal window draws " + string.Join(" | ", errors));
        }
        finally
        {
            Application.logMessageReceived -= onLog;
            w.Close();
        }
    }

    static string MakeScene(string dir, string name, string topTarget, bool wing, float hatDefault, GameObject[] prefabs)
    {
        // 開いているシーンが未保存の Untitled だと NewScene(Additive) できないので、空のシーンファイルを作って開く
        var path = $"{dir}/Integ_{name}.unity";
        System.IO.File.WriteAllText(path, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
        AssetDatabase.ImportAsset(path);
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        var avatar = new GameObject($"Avatar_{name}");
        SceneManager.MoveGameObjectToScene(avatar, scene);
        avatar.AddComponent<Animator>();
        var desc = avatar.AddComponent<VRCAvatarDescriptor>();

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

        foreach (var p in prefabs)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, scene);
            inst.transform.SetParent(avatar.transform, false);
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
