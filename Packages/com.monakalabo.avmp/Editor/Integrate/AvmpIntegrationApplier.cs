using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>
    /// 統合 第2段階(方針 A): 選んだ候補を Module にして Family に登録し、各 scene のアバターから取り除く。
    /// 元の FX・メニュー・パラメータは書き換えず、取り除いたコピーに差し替える。scene は保存しない。
    /// </summary>
    public static class AvmpIntegrationApplier
    {
        public class Report
        {
            public bool applied;
            public string folder;
            public readonly List<AvatarModule> modules = new List<AvatarModule>();
            /// <summary>作った子 Module(親の Module の部分)</summary>
            public readonly List<AvatarModule> children = new List<AvatarModule>();
            /// <summary>アバター本体の部分をまとめる親 Module(作らなければ null)</summary>
            public AvatarModule avatarParts;
            public readonly List<string> lines = new List<string>();
            public readonly List<string> errors = new List<string>();
            public readonly List<string> openedScenes = new List<string>();
            public override string ToString() => string.Join("\n", errors.Concat(lines));
        }

        // ======================= 選択 =======================

        /// <summary>Base のうち、一部の scene で削除済みのもの(共通 Module にして、その scene では除外する)。</summary>
        public static bool IsPartialBase(IntegrationResult result, IntegrationCandidate c) =>
            c.verdict == AvmpVerdict.Base && Scanned(result).Any(s => !c.members.ContainsKey(s.variantId));

        public static bool IsSelectable(IntegrationResult result, IntegrationCandidate c, out string reason)
        {
            if (c.verdict == AvmpVerdict.Base && !IsPartialBase(result, c))
            {
                reason = "Base は Descriptor に残します";
                return false;
            }
            var blocks = c.members.Values.SelectMany(g => g.blockReasons).Distinct().ToList();
            reason = string.Join(" / ", blocks);
            return blocks.Count == 0;
        }

        public static HashSet<IntegrationCandidate> DefaultSelection(IntegrationResult result) =>
            new HashSet<IntegrationCandidate>(result.candidates.Where(c => IsSelectable(result, c, out _)));

        static IEnumerable<SceneScan> Scanned(IntegrationResult result) => result.scenes.Where(s => s.error == null);

        // ======================= 適用 =======================

        class SceneCtx
        {
            public SceneScan scan;
            public AvmpVariant variant;
            public Scene scene;
            public VRCAvatarDescriptor desc;
        }

        public static Report Apply(AvatarFamily family, IntegrationResult result, ICollection<IntegrationCandidate> selected)
        {
            var report = new Report();
            var chosen = result.candidates.Where(c => selected.Contains(c) && IsSelectable(result, c, out _))
                .OrderBy(c => c.Representative.layers.Count > 0 ? c.Representative.layers.Min(l => l.index) : int.MaxValue)
                .ThenBy(c => c.name, StringComparer.Ordinal).ToList();
            var bodyParts = result.avatarParts.Where(p => p.create).ToList();
            if (chosen.Count == 0 && bodyParts.Count == 0)
            {
                report.errors.Add("移行する候補が選択されていません。");
                return report;
            }

            Undo.IncrementCurrentGroup();
            var undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("AVMP: 統合の適用");

            // ---- scene を開いてアバターを見つけ、スキャン後に変わっていないか確かめる ----
            var scenes = new List<SceneCtx>();
            foreach (var scan in Scanned(result))
            {
                var ctx = new SceneCtx { scan = scan, variant = family.FindVariant(scan.variantId) };
                ctx.scene = SceneManager.GetSceneByPath(scan.scenePath);
                if (!ctx.scene.isLoaded)
                {
                    ctx.scene = EditorSceneManager.OpenScene(scan.scenePath, OpenSceneMode.Additive);
                    report.openedScenes.Add(scan.scenePath);
                }
                ctx.desc = ctx.variant == null ? null : AvmpIntegrationScanner.FindAvatar(ctx.scene, family, ctx.variant, new SceneScan());
                scenes.Add(ctx);
            }
            foreach (var ctx in scenes) Verify(ctx, chosen, report);
            if (report.errors.Count > 0)
            {
                report.errors.Add("何も変更していません。再スキャンしてください。");
                return report;
            }

            // ---- 作成先フォルダ ----
            var familyDir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(family))?.Replace('\\', '/') ?? "Assets";
            var folderName = $"Integrated_{DateTime.Now:yyyyMMdd_HHmmss}";
            report.folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(familyDir, folderName));
            var modulesDir = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(report.folder, "Modules"));
            var scenesDir = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(report.folder, "Scenes"));

            // ---- Module を作って Family に登録 ----
            // アセットの作成は Undo の記録を途中で区切るので、先に全部作ってから Family を記録して変更する
            var usedNames = new HashSet<string>();
            // Module ごとに Modules/{名前}/ を作って、Module と、その FX・Menu・Prefab を入れる
            foreach (var c in chosen)
            {
                var name = ModuleName(c, result, usedNames);
                report.modules.Add(CreateModule(c, scenes, MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.NewModuleFolder(modulesDir, Safe(name)), name));
            }
            var children = new List<(AvatarModule child, ScannedPart part, int parent)>();
            for (var i = 0; i < chosen.Count; i++)
            {
                foreach (var part in chosen[i].parts.Where(p => p.create))
                {
                    children.Add((CreateChild(report.modules[i], part.path, modulesDir), part, i));
                }
            }
            // アバター本体の部分(scene によって表示・非表示が違うもの)
            var bodyChildren = new List<(AvatarModule child, ScannedPart part)>();
            if (bodyParts.Count > 0)
            {
                var body = ScriptableObject.CreateInstance<AvatarModule>();
                body.avatarParts = true;
                body.avatarPrefab = result.avatarPrefab;
                var bodyName = string.IsNullOrWhiteSpace(result.avatarPartsName) ? "AvatarParts" : result.avatarPartsName.Trim();
                var bodyDir = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.NewModuleFolder(modulesDir, Safe(bodyName));
                AssetDatabase.CreateAsset(body, AssetDatabase.GenerateUniqueAssetPath($"{bodyDir}/{Safe(bodyName)}.asset"));
                report.avatarParts = body;
                foreach (var part in bodyParts) bodyChildren.Add((CreateChild(body, part.path, modulesDir), part));
            }
            AssetDatabase.SaveAssets();
            Undo.RecordObject(family, "AVMP: 統合の適用");
            for (var i = 0; i < chosen.Count; i++) Register(family, result, chosen[i], report.modules[i]);
            foreach (var (child, part, i) in children)
            {
                RegisterChild(family, result, chosen[i], report.modules[i], child, part);
                report.children.Add(child);
            }
            if (report.avatarParts != null)
            {
                family.modules.Add(report.avatarParts);
                family.commonModules.Add(report.avatarParts);
                foreach (var (child, part) in bodyChildren)
                {
                    family.modules.Add(child);
                    family.commonModules.Add(child);
                    // 表示していない scene と、その部分が無い scene では無効化する
                    foreach (var s in Scanned(result).Where(s => !part.shown.TryGetValue(s.variantId, out var on) || !on))
                    {
                        family.FindVariant(s.variantId)?.excludedCommon.Add(child);
                    }
                    report.children.Add(child);
                }
            }
            EditorUtility.SetDirty(family);
            report.lines.Add($"Module を {report.modules.Count + (report.avatarParts != null ? 1 : 0)} 個作成しました({report.folder}/Modules)。");
            if (report.children.Count > 0) report.lines.Add($"子 Module を {report.children.Count} 個作成しました。");

            // ---- 各 scene のアバターから取り除く ----
            foreach (var ctx in scenes) TrimScene(family, ctx, chosen, report.modules, scenesDir, report);
            if (report.avatarParts != null) foreach (var ctx in scenes) HideAvatarParts(family, ctx, report.avatarParts);

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undoGroup);
            report.applied = true;
            if (report.openedScenes.Count > 0)
            {
                report.lines.Add($"次の scene を変更しました(未保存): {string.Join(", ", report.openedScenes.Select(Path.GetFileNameWithoutExtension))}");
            }
            report.lines.Add("scene は保存していません。確認してから保存してください。作成したアセットはフォルダに残ります。");
            return report;
        }

        static void Verify(SceneCtx ctx, List<IntegrationCandidate> chosen, Report report)
        {
            var label = ctx.scan.variantLabel;
            if (ctx.desc == null)
            {
                report.errors.Add($"{label}: アバターが見つかりません。");
                return;
            }
            var fx = AvmpIntegrationScanner.FxController(ctx.desc);
            foreach (var c in chosen)
            {
                if (!c.members.TryGetValue(ctx.scan.variantId, out var g)) continue;
                if (g.kind == AvmpGimmickKind.Descriptor)
                {
                    if (g.layers.Count > 0 && fx != ctx.scan.sceneFx)
                    {
                        report.errors.Add($"{label}: スキャン後に FX が変更されています。");
                        return;
                    }
                    var bad = g.layers.FirstOrDefault(l => fx == null || l.index >= fx.layers.Length || fx.layers[l.index].name != l.name);
                    if (bad != null) report.errors.Add($"{label}: スキャン後に FX の Layer「{bad.name}」の位置が変更されています。");
                    var badMenu = g.menuItems.FirstOrDefault(m => m.menu == null || m.controlIndex >= m.menu.controls.Count);
                    if (badMenu != null) report.errors.Add($"{label}: スキャン後に Menu「{badMenu.path}」が変更されています。");
                }
                else if (ctx.desc.transform.Find(g.prefabInstancePath) == null)
                {
                    report.errors.Add($"{label}: スキャン後に「{g.prefabInstancePath}」が見つからなくなりました。");
                }
            }
        }

        // ---------------- Module の作成 ----------------

        static string ModuleName(IntegrationCandidate c, IntegrationResult result, HashSet<string> used)
        {
            var name = c.name;
            // 同名で中身が違う候補は、使っている scene の名前を付けて見分ける
            if (c.conflict)
            {
                name += " (" + string.Join(",", c.members.Keys.Select(id => result.scenes.First(s => s.variantId == id).variantLabel)) + ")";
            }
            var unique = name;
            for (var i = 2; !used.Add(unique); i++) unique = $"{name} {i}";
            return unique;
        }

        static string Safe(string name) => Regex.Replace(name, @"[\\/:*?""<>|]", "_").Trim();

        static AvatarModule CreateModule(IntegrationCandidate c, List<SceneCtx> scenes, string dir, string name)
        {
            var rep = c.Representative;
            var module = ScriptableObject.CreateInstance<AvatarModule>();
            module.description = $"統合で作成({string.Join(", ", c.members.Keys)})";
            var file = Safe(name);

            switch (rep.kind)
            {
                case AvmpGimmickKind.Descriptor:
                    foreach (var p in rep.parameters.Where(p => !p.animatorOnly)) module.parameters.Add(ToParameter(p));
                    if (rep.layers.Count > 0)
                    {
                        var keep = new HashSet<int>(rep.layers.Select(l => l.index));
                        var fx = CopyController(rep.layers[0].controller, keep, $"{dir}/{file}_FX.controller", prune: true,
                            extraParams: module.parameters.Select(p => p.name));
                        module.layers.Add(new AvmpLayer
                        {
                            layerType = VRCAvatarDescriptor.AnimLayerType.FX,
                            controller = fx,
                            // 元の Write Defaults のまま
                            matchAvatarWriteDefaults = false,
                        });
                    }
                    var groups = rep.menuItems.GroupBy(m => ParentMenuPath(m.path)).ToList();
                    for (var i = 0; i < groups.Count; i++)
                    {
                        var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                        menu.controls = groups[i].Select(m => Clone(m.menu.controls[m.controlIndex])).ToList();
                        AssetDatabase.CreateAsset(menu, AssetDatabase.GenerateUniqueAssetPath($"{dir}/{file}_Menu{(groups.Count > 1 ? "_" + (i + 1) : "")}.asset"));
                        module.menuEntries.Add(new AvmpMenuEntry { slotId = "", targetPath = groups[i].Key, menu = menu });
                    }
                    break;

                case AvmpGimmickKind.Prefab:
                case AvmpGimmickKind.SceneObject:
                    var ctx = scenes.First(s => s.scan.variantId == rep.variantId);
                    var go = ctx.desc.transform.Find(rep.prefabInstancePath).gameObject;
                    // Prefab は元の Prefab をそのまま使う(scene 毎のオーバーライドは scene のインスタンスに残る)。
                    // シーン内のオブジェクトは新しい Prefab として保存する(別の scene で有効化したときに置く用)
                    module.prefab = rep.kind == AvmpGimmickKind.Prefab
                        ? rep.prefabAsset
                        : MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromScene.SaveAsModulePrefab(go, AssetDatabase.GenerateUniqueAssetPath($"{dir}/{file}.prefab"));
                    module.prefabObjectName = go.name;
                    var slash = rep.prefabInstancePath.LastIndexOf('/');
                    module.prefabParentPath = slash < 0 ? "" : rep.prefabInstancePath.Substring(0, slash);
                    module.menuRetargets.AddRange(MenuRetargets(go, ctx.desc.expressionsMenu));
                    // アバター側への参照(ほかの scene に置くときにつなぎ直す)
                    module.avatarReferences = EditScene.AvmpAvatarReferences.Collect(go, ctx.desc.transform);
                    break;
            }

            AssetDatabase.CreateAsset(module, AssetDatabase.GenerateUniqueAssetPath($"{dir}/{file}.asset"));
            return module;
        }

        /// <summary>
        /// オブジェクト内の MA Menu Installer のうち、アバターのメニュー(の中のサブメニュー)を入れ先にしているものを、
        /// メニュー名のパスで記録する。ほかの scene ではメニューのアセットが違うので、ビルド時に名前で探し直す。
        /// </summary>
        public static List<AvmpMenuRetarget> MenuRetargets(GameObject go, VRCExpressionsMenu root)
        {
            var list = new List<AvmpMenuRetarget>();
            if (root == null) return list;
            var paths = MenuPaths(root);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                var installers = t.GetComponents<nadena.dev.modular_avatar.core.ModularAvatarMenuInstaller>();
                for (var i = 0; i < installers.Length; i++)
                {
                    var target = installers[i].installTargetMenu;
                    if (target == null || !paths.TryGetValue(target, out var path)) continue;
                    list.Add(new AvmpMenuRetarget
                    {
                        installerPath = t == go.transform ? "" : AnimationUtility.CalculateTransformPath(t, go.transform),
                        installerIndex = i,
                        targetPath = path,
                    });
                }
            }
            return list;
        }

        /// <summary>メニューの中の各サブメニューの、名前のパス(最初に見つかったもの。ルートは "")。</summary>
        public static Dictionary<VRCExpressionsMenu, string> MenuPaths(VRCExpressionsMenu root)
        {
            var paths = new Dictionary<VRCExpressionsMenu, string>();
            var queue = new Queue<(VRCExpressionsMenu menu, string path)>();
            queue.Enqueue((root, ""));
            while (queue.Count > 0)
            {
                var (m, p) = queue.Dequeue();
                if (m == null || paths.ContainsKey(m)) continue;
                paths[m] = p;
                foreach (var c in m.controls.Where(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null && !string.IsNullOrEmpty(c.name) && !c.name.Contains("/")))
                {
                    queue.Enqueue((c.subMenu, p == "" ? c.name : $"{p}/{c.name}"));
                }
            }
            return paths;
        }

        static AvmpParameter ToParameter(ScannedParameter p) => new AvmpParameter
        {
            name = p.name, type = p.type, defaultValue = p.defaultValue, saved = p.saved, synced = p.synced,
        };

        /// <summary>"Root/texture/scale" → "texture"、"Root/scale" → ""。</summary>
        static string ParentMenuPath(string path)
        {
            var parts = path.Split('/').ToList();
            if (parts.Count > 0 && parts[0] == "Root") parts.RemoveAt(0);
            return string.Join("/", parts.Take(Math.Max(0, parts.Count - 1)));
        }

        static VRCExpressionsMenu.Control Clone(VRCExpressionsMenu.Control c) => new VRCExpressionsMenu.Control
        {
            name = c.name,
            icon = c.icon,
            type = c.type,
            parameter = c.parameter == null ? null : new VRCExpressionsMenu.Control.Parameter { name = c.parameter.name },
            value = c.value,
            style = c.style,
            subMenu = c.subMenu,
            subParameters = c.subParameters?.Select(p => p == null ? null : new VRCExpressionsMenu.Control.Parameter { name = p.name }).ToArray(),
            labels = c.labels?.ToArray(),
        };

        /// <summary>controller をコピーし、keep にない番号のレイヤーを消す。prune なら使われないパラメータも消す。</summary>
        static AnimatorController CopyController(AnimatorController src, HashSet<int> keep, string path, bool prune, IEnumerable<string> extraParams = null)
        {
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(src), path)) throw new Exception($"FX をコピーできませんでした: {src.name}");
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            for (var i = c.layers.Length - 1; i >= 0; i--)
            {
                if (!keep.Contains(i)) c.RemoveLayer(i);
            }
            if (prune)
            {
                var used = new HashSet<string>(c.layers.SelectMany(AvmpFingerprint.LayerParameters));
                if (extraParams != null) used.UnionWith(extraParams);
                c.parameters = c.parameters.Where(p => used.Contains(p.name)).ToArray();

                // 先頭のレイヤーは合成時に重み 1 として扱われるので、重み 0 のレイヤーが先頭になるなら空のレイヤーを前に置く
                if (c.layers.Length > 0 && c.layers[0].defaultWeight < 1f)
                {
                    c.AddLayer("AVMP_Empty");
                    var layers = c.layers.ToList();
                    var empty = layers[layers.Count - 1];
                    layers.RemoveAt(layers.Count - 1);
                    layers.Insert(0, empty);
                    c.layers = layers.ToArray();
                }
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>親の Module の部分を指す子 Module のアセットを作る。</summary>
        static AvatarModule CreateChild(AvatarModule parent, string path, string dir)
        {
            var child = ScriptableObject.CreateInstance<AvatarModule>();
            child.parent = parent;
            child.partPath = path;
            var name = $"{parent.name}_{path.Split('/').Last()}";
            // 子 Module は Modules/{親の名前}/ に入れる
            var folder = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFolders.ChildFolder(dir, parent);
            AssetDatabase.CreateAsset(child, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{Safe(name)}.asset"));
            return child;
        }

        // ---------------- Family への登録 ----------------

        /// <summary>子 Module を、部分を表示している scene で有効にする(親が共通なら共通にして、隠している scene で無効化)。</summary>
        static void RegisterChild(AvatarFamily family, IntegrationResult result, IntegrationCandidate c, AvatarModule parent, AvatarModule child, ScannedPart part)
        {
            if (!family.modules.Contains(child)) family.modules.Add(child);
            if (family.commonModules.Contains(parent))
            {
                family.commonModules.Add(child);
                foreach (var kv in part.shown.Where(kv => !kv.Value)) family.FindVariant(kv.Key)?.excludedCommon.Add(child);
            }
            else
            {
                foreach (var kv in part.shown.Where(kv => kv.Value)) family.FindVariant(kv.Key)?.modules.Add(child);
            }
        }

        static void Register(AvatarFamily family, IntegrationResult result, IntegrationCandidate c, AvatarModule module)
        {
            if (!family.modules.Contains(module)) family.modules.Add(module);
            if (c.verdict == AvmpVerdict.Common || IsPartialBase(result, c))
            {
                family.commonModules.Add(module);
                foreach (var s in Scanned(result).Where(s => !c.members.ContainsKey(s.variantId)))
                {
                    family.FindVariant(s.variantId)?.excludedCommon.Add(module);
                }
            }
            else
            {
                foreach (var id in c.members.Keys) family.FindVariant(id)?.modules.Add(module);
            }

            // scene ごとに既定値・Saved・同期が違うものは、その scene の上書きにする
            foreach (var kv in c.members)
            {
                var v = family.FindVariant(kv.Key);
                if (v == null) continue;
                foreach (var def in module.parameters)
                {
                    var p = kv.Value.parameters.FirstOrDefault(x => x.name == def.name);
                    if (p == null) continue;
                    var diffDefault = !Mathf.Approximately(p.defaultValue, def.defaultValue);
                    var diffSaved = p.saved != def.saved;
                    var diffSynced = p.synced != def.synced;
                    if (!diffDefault && !diffSaved && !diffSynced) continue;
                    var o = v.parameterOverrides.LastOrDefault(x => x.name == def.name);
                    if (o == null)
                    {
                        o = new AvmpParameterOverride { name = def.name };
                        v.parameterOverrides.Add(o);
                    }
                    if (diffDefault) { o.overrideDefault = true; o.defaultValue = p.defaultValue; }
                    if (diffSaved) { o.overrideSaved = true; o.saved = p.saved; }
                    if (diffSynced) { o.overrideSynced = true; o.synced = p.synced; }
                }
            }
        }

        // ---------------- scene 側の変更 ----------------

        static void TrimScene(AvatarFamily family, SceneCtx ctx, List<IntegrationCandidate> chosen, List<AvatarModule> modules, string scenesDir, Report report)
        {
            var desc = ctx.desc;
            var layers = new HashSet<int>();
            var parameters = new HashSet<string>();
            var menuItems = new HashSet<(VRCExpressionsMenu, int)>();
            // GameObject は消さずに scene に残し、Module のインスタンスの印を付ける(scene 毎の変更を残す為)
            var objects = new List<(GameObject go, AvatarModule module)>();
            for (var ci = 0; ci < chosen.Count; ci++)
            {
                var c = chosen[ci];
                if (!c.members.TryGetValue(ctx.scan.variantId, out var g)) continue;
                if (g.kind == AvmpGimmickKind.Descriptor)
                {
                    layers.UnionWith(g.layers.Select(l => l.index));
                    parameters.UnionWith(g.parameters.Where(p => !p.animatorOnly).Select(p => p.name));
                    menuItems.UnionWith(g.menuItems.Select(m => (m.menu, m.controlIndex)));
                }
                else
                {
                    objects.Add((desc.transform.Find(g.prefabInstancePath).gameObject, modules[ci]));
                }
            }

            string dir = null;
            string Dir()
            {
                if (dir == null) dir = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(scenesDir, Safe(ctx.variant.id)));
                return dir;
            }

            // 先にコピーのアセットを全部作り、そのあと Descriptor を記録して差し替える
            var done = new List<string>();
            var fx = AvmpIntegrationScanner.FxController(desc);
            AnimatorController newFx = null;
            VRCExpressionParameters newParams = null;
            VRCExpressionsMenu newMenu = null;
            if (layers.Count > 0 && fx != null)
            {
                var keep = new HashSet<int>(Enumerable.Range(0, fx.layers.Length).Where(i => !layers.Contains(i)));
                newFx = CopyController(fx, keep, $"{Dir()}/{fx.name}.controller", prune: false);
            }
            if (parameters.Count > 0 && desc.expressionParameters != null)
            {
                newParams = Object.Instantiate(desc.expressionParameters);
                newParams.parameters = newParams.parameters.Where(p => p == null || !parameters.Contains(p.name)).ToArray();
                AssetDatabase.CreateAsset(newParams, AssetDatabase.GenerateUniqueAssetPath($"{Dir()}/{desc.expressionParameters.name}.asset"));
            }
            var menuCopies = new Dictionary<VRCExpressionsMenu, VRCExpressionsMenu>();
            if (menuItems.Count > 0 && desc.expressionsMenu != null)
            {
                newMenu = TrimMenu(desc.expressionsMenu, menuItems, menuCopies, Dir());
            }
            AssetDatabase.SaveAssets();

            Undo.RecordObject(desc, "AVMP: 統合の適用");
            if (newFx != null)
            {
                var copy = newFx;
                var animLayers = desc.baseAnimationLayers;
                for (var i = 0; i < animLayers.Length; i++)
                {
                    if (animLayers[i].type == VRCAvatarDescriptor.AnimLayerType.FX) animLayers[i].animatorController = copy;
                }
                desc.baseAnimationLayers = animLayers;
                done.Add($"FX の Layer {layers.Count} 個");
            }
            if (newParams != null)
            {
                desc.expressionParameters = newParams;
                done.Add($"Parameter {parameters.Count} 個");
            }
            if (newMenu != null)
            {
                desc.expressionsMenu = newMenu;
                done.Add($"Menu の項目 {menuItems.Count} 個");
            }
            EditorUtility.SetDirty(desc);

            // scene に残る MA Menu Installer の入れ先が、コピーして差し替えたメニューなら、コピーの方に付け替える
            var retargeted = 0;
            foreach (var installer in desc.GetComponentsInChildren<nadena.dev.modular_avatar.core.ModularAvatarMenuInstaller>(true))
            {
                if (installer.installTargetMenu == null) continue;
                if (!menuCopies.TryGetValue(installer.installTargetMenu, out var copy) || copy == installer.installTargetMenu) continue;
                Undo.RecordObject(installer, "AVMP: 統合の適用");
                installer.installTargetMenu = copy;
                EditorUtility.SetDirty(installer);
                retargeted++;
            }

            var resolved = new HashSet<AvatarModule>(family.ResolveModules(ctx.variant));
            foreach (var (go, module) in objects)
            {
                var mark = go.GetComponent<AvmpModuleInstance>();
                if (mark == null) mark = Undo.AddComponent<AvmpModuleInstance>(go);
                Undo.RecordObject(mark, "AVMP: 統合の適用");
                mark.module = module;
                EditorUtility.SetDirty(mark);

                // この scene で隠していた部分は、子 Module を無効にした状態にする(有効に戻すと Prefab と同じ表示に戻る)
                var asset = PrefabUtility.GetCorrespondingObjectFromSource(go);
                foreach (var child in family.Children(module).Where(ch => !resolved.Contains(ch)))
                {
                    var t = EditScene.AvmpParts.Find(go, child);
                    var a = asset != null ? EditScene.AvmpParts.Find(asset, child) : null;
                    if (t == null) continue;
                    EditScene.AvmpParts.Hide(t.gameObject, child, a == null || a.gameObject.activeSelf, a != null ? a.tag : t.tag);
                }
            }
            if (objects.Count > 0) done.Add($"GameObject {objects.Count} 個");

            var binding = desc.GetComponent<AvmpVariantBinding>();
            if (binding == null) binding = Undo.AddComponent<AvmpVariantBinding>(desc.gameObject);
            Undo.RecordObject(binding, "AVMP: 統合の適用");
            binding.family = family;
            binding.variantId = ctx.variant.id;
            EditorUtility.SetDirty(binding);
            EditorSceneManager.MarkSceneDirty(ctx.scene);

            report.lines.Add($"{ctx.scan.variantLabel}: " + (done.Count > 0 ? string.Join("・", done) + "を Module に移行しました。" : "移行したものはありません。") + "AVMP Variant を付けました。"
                + (retargeted > 0 ? $"scene に残る MA Menu Installer {retargeted} 個の配置先を、コピーした Menu に変更しました。" : ""));
        }

        /// <summary>アバター本体の部分のうち、この scene で表示していないものを、子 Module を無効にした状態にする。</summary>
        static void HideAvatarParts(AvatarFamily family, SceneCtx ctx, AvatarModule body)
        {
            if (ctx.desc == null) return;
            var resolved = new HashSet<AvatarModule>(family.ResolveModules(ctx.variant));
            var hidden = 0;
            foreach (var child in family.Children(body).Where(ch => !resolved.Contains(ch)))
            {
                var t = EditScene.AvmpParts.Find(ctx.desc.gameObject, child);
                if (t == null) continue;
                // 有効に戻したら、アバターの Prefab と同じ状態にする(Prefab が無ければ表示する。他の scene では表示している部分なので)
                var a = body.avatarPrefab != null ? EditScene.AvmpParts.Find(body.avatarPrefab, child) : null;
                EditScene.AvmpParts.Hide(t.gameObject, child, a == null || a.gameObject.activeSelf, a != null ? a.tag : t.tag);
                hidden++;
            }
            if (hidden > 0) EditorSceneManager.MarkSceneDirty(ctx.scene);
        }

        /// <summary>メニューから項目を取り除く。変更のある階層だけコピーし、変更のない階層は元のアセットをそのまま使う。</summary>
        static VRCExpressionsMenu TrimMenu(VRCExpressionsMenu menu, HashSet<(VRCExpressionsMenu, int)> remove,
            Dictionary<VRCExpressionsMenu, VRCExpressionsMenu> memo, string dir)
        {
            if (menu == null) return null;
            if (memo.TryGetValue(menu, out var known)) return known;
            memo[menu] = menu; // 循環参照の保険

            var controls = new List<VRCExpressionsMenu.Control>();
            var changed = false;
            for (var i = 0; i < menu.controls.Count; i++)
            {
                if (remove.Contains((menu, i)))
                {
                    changed = true;
                    continue;
                }
                var c = Clone(menu.controls[i]);
                if (c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null)
                {
                    var sub = TrimMenu(c.subMenu, remove, memo, dir);
                    if (sub != c.subMenu)
                    {
                        c.subMenu = sub;
                        changed = true;
                    }
                }
                controls.Add(c);
            }
            if (!changed) return menu;

            var copy = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            copy.controls = controls;
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath($"{dir}/{Safe(menu.name)}.asset"));
            memo[menu] = copy;
            return copy;
        }
    }
}
