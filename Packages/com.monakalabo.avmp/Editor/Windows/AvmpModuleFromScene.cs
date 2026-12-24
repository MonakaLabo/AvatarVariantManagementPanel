using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// scene に直接置いた物(インストーラーで入れたギミックなど)から Module を作る。
    /// 物は消さずに、Module のインスタンスの印を付ける(統合開始と同じ。scene ごとの変更はインスタンスに残る)。
    /// ほかの scene に同じ物があれば、そちらにも印を付ける。
    /// </summary>
    public static class AvmpModuleFromScene
    {
        /// <summary>選んだ物の出どころ(Family・scene・アバター)。</summary>
        public class Source
        {
            public AvatarFamily family;
            public AvmpVariant variant;
            public VRCAvatarDescriptor avatar;
            public GameObject target;
            /// <summary>アバターのルートからのパス。</summary>
            public string path;
        }

        /// <summary>ほかの scene に、同じ物があるか。</summary>
        public class Other
        {
            public AvmpVariant variant;
            /// <summary>同じ物があるか。</summary>
            public bool found;
            /// <summary>Module を有効にするか。</summary>
            public bool enable;
            public string problem;
        }

        /// <summary>選んだ物から出どころを探す。Module にできなければ null と理由。</summary>
        public static Source Find(GameObject go, out string reason)
        {
            reason = null;
            if (go == null) { reason = "オブジェクトを選んでください。"; return null; }
            var scenePath = go.scene.path;
            foreach (var guid in AssetDatabase.FindAssets("t:AvatarFamily"))
            {
                var family = AssetDatabase.LoadAssetAtPath<AvatarFamily>(AssetDatabase.GUIDToAssetPath(guid));
                if (family == null) continue;
                foreach (var v in family.variants)
                {
                    if (v.sceneHint == null || AssetDatabase.GetAssetPath(v.sceneHint) != scenePath) continue;
                    var desc = AvmpBlueprint.FindLoadedAvatar(family, v);
                    if (desc == null || !go.transform.IsChildOf(desc.transform)) continue;
                    if (go.transform == desc.transform) { reason = "アバターそのものは Module にできません。"; return null; }
                    // アバターのルートより下に、Module のインスタンスの印があるか(ルートの印はアバター本体の部分の Module なので見ない)
                    for (var t = go.transform; t != null && t != desc.transform; t = t.parent)
                    {
                        if (t.GetComponent<AvmpModuleInstance>() == null) continue;
                        reason = t == go.transform ? "もう Module のインスタンスです。" : $"Module「{t.name}」の中にあります。Module の中の部分は、子 Module にしてください。";
                        return null;
                    }
                    return new Source { family = family, variant = v, avatar = desc, target = go, path = AnimationUtility.CalculateTransformPath(go.transform, desc.transform) };
                }
            }
            reason = "AVMP の scene のアバターの中にあるオブジェクトを選んでください。";
            return null;
        }

        /// <summary>ほかの scene に同じ物(同じ場所・同じ名前・同じ Prefab)があるかを調べる。閉じている scene は開いて調べ、閉じる。</summary>
        public static List<Other> Scan(Source src)
        {
            var list = new List<Other>();
            var origin = Origin(src.target);
            foreach (var v in src.family.variants.Where(v => v != src.variant))
            {
                var o = new Other { variant = v };
                list.Add(o);
                try
                {
                    WithScene(src.family, v, false, (desc, _) =>
                    {
                        var t = desc.transform.Find(src.path);
                        o.found = t != null && t.GetComponent<AvmpModuleInstance>() == null && Origin(t.gameObject) == origin;
                    });
                }
                catch (System.Exception e) { o.problem = e.Message; }
                // 同じ物がある scene は有効にする。無い scene も、共通にするなら有効(ビルドで Prefab から置く)
                o.enable = true;
            }
            return list;
        }

        /// <summary>Module を作って、印を付ける。戻り値は作った Module。</summary>
        public static AvatarModule Apply(Source src, string name, bool common, List<Other> others, List<string> log)
        {
            var family = src.family;
            var go = src.target;
            // Prefab に保存すると見分けの鍵が変わるので、先に取っておく
            var origin = Origin(go);
            var module = AvmpEdit.CreateModule(family, name);
            var dir = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(module))?.Replace('\\', '/');
            var prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{module.name}.prefab");
            var prefab = SaveAsModulePrefab(go, prefabPath);
            var slash = src.path.LastIndexOf('/');
            Undo.RecordObject(module, "AVMP: Module を作成");
            AvmpEdit.SetPrefab(module, prefab, go.name, slash < 0 ? "" : src.path.Substring(0, slash));
            module.menuRetargets.AddRange(AvmpIntegrationApplier.MenuRetargets(go, src.avatar.expressionsMenu));
            module.description = $"scene「{src.variant.displayName}」の {go.name} から作成";
            EditorUtility.SetDirty(module);
            log.Add($"Module「{module.name}」と Prefab「{prefabPath}」を作りました。");
            var outside = OutsideReferences(go);
            if (outside.Count > 0)
            {
                log.Add($"{go.name} には、外(アバター側)の物への参照が {outside.Count} 個あります。Prefab には保存できないので、"
                        + "この scene の物には残りますが、ほかの scene に Prefab から置いたときは付け直してください。\n  "
                        + string.Join("\n  ", outside.Take(8)) + (outside.Count > 8 ? $"\n  …ほか {outside.Count - 8} 個" : ""));
            }

            // 有効にする scene
            if (common)
            {
                AvmpEdit.AddCommonModule(family, module);
                foreach (var o in others.Where(o => !o.enable)) AvmpEdit.SetExcluded(family, o.variant, module, true);
            }
            else
            {
                AvmpEdit.SetIncluded(family, src.variant, module, true);
                foreach (var o in others.Where(o => o.enable)) AvmpEdit.SetIncluded(family, o.variant, module, true);
            }

            // 印を付ける: 選んだ物と、ほかの scene の同じ物(有効にする scene だけ)
            Mark(go, module);
            log.Add($"「{src.variant.displayName}」の {go.name} に Module のインスタンスの印を付けました(scene を保存してください)。");
            foreach (var o in others.Where(o => o.enable && o.found))
            {
                try
                {
                    WithScene(family, o.variant, true, (desc, opened) =>
                    {
                        var t = desc.transform.Find(src.path);
                        if (t == null || t.GetComponent<AvmpModuleInstance>() != null || Origin(t.gameObject) != origin) return;
                        Mark(t.gameObject, module);
                        log.Add(opened
                            ? $"「{o.variant.displayName}」の {t.name} に印を付けて、scene を保存しました。"
                            : $"「{o.variant.displayName}」の {t.name} に印を付けました(開いている scene なので、保存してください)。");
                    });
                }
                catch (System.Exception e) { log.Add($"「{o.variant.displayName}」: {e.Message}"); }
            }
            foreach (var o in others.Where(o => o.enable && !o.found))
                log.Add($"「{o.variant.displayName}」には無いので、ビルドのときに Prefab から置きます(再生成すると編集用 scene にも置きます)。");
            AssetDatabase.SaveAssets();
            return module;
        }

        /// <summary>
        /// scene の物を Module の Prefab として保存する。どの Prefab のインスタンスでもない物は、保存した Prefab のインスタンスにする
        /// (そうしないと、印だけ付いて scene での変更を記録できない)。Prefab のインスタンス(の一部)なら、そのままにする。
        /// </summary>
        internal static GameObject SaveAsModulePrefab(GameObject go, string path) =>
            PrefabUtility.IsPartOfPrefabInstance(go)
                ? PrefabUtility.SaveAsPrefabAsset(go, path)
                : PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.UserAction);

        /// <summary>中の Component から、外の scene の物への参照(「パス: Component.項目 → 参照先」)。Prefab には保存できない。</summary>
        public static List<string> OutsideReferences(GameObject go)
        {
            var list = new List<string>();
            var inside = new HashSet<Transform>(go.GetComponentsInChildren<Transform>(true));
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                var p = new SerializedObject(c).GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var r = p.objectReferenceValue;
                    if (r == null || EditorUtility.IsPersistent(r)) continue;
                    var rt = r is Component rc ? rc.transform : r is GameObject rg ? rg.transform : null;
                    if (rt == null || inside.Contains(rt)) continue;
                    var path = AnimationUtility.CalculateTransformPath(c.transform, go.transform);
                    list.Add($"{(path == "" ? go.name : path)}: {c.GetType().Name}.{p.displayName} → {rt.name}");
                }
            }
            return list;
        }

        static void Mark(GameObject go, AvatarModule module)
        {
            var mark = Undo.AddComponent<AvmpModuleInstance>(go);
            mark.module = module;
            EditorUtility.SetDirty(mark);
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        /// <summary>同じ物かを見分ける鍵(Prefab のインスタンスなら元の Prefab、そうでなければ名前)。</summary>
        static string Origin(GameObject go)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            var path = source != null ? AssetDatabase.GetAssetPath(source) : null;
            return string.IsNullOrEmpty(path) ? "name:" + go.name : "prefab:" + path + ":" + source.name;
        }

        /// <summary>scene のアバターで処理する。開いていなければ足して開き、終わったら閉じる(save なら保存してから)。</summary>
        static void WithScene(AvatarFamily family, AvmpVariant v, bool save, System.Action<VRCAvatarDescriptor, bool> action)
        {
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity")) throw new System.Exception("scene のファイルがありません。");
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var desc = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                if (desc == null) throw new System.Exception("scene にアバターが見つかりません。");
                action(desc, opened);
                if (opened && save && scene.isDirty) EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
