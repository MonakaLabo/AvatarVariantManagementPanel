using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Build;
using nadena.dev.modular_avatar.core;
using nadena.dev.ndmf;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

[assembly: ExportsPlugin(typeof(AvmpPlugin))]

namespace MonakaLabo.AVMP.Editor.Build
{
    /// <summary>
    /// AVMP Variant を Modular Avatar のコンポーネントへ展開する。
    /// 合成そのものは MA に任せるため、MA より前(Resolving フェーズ)で動く。
    /// </summary>
    public class AvmpPlugin : Plugin<AvmpPlugin>
    {
        public override string QualifiedName => "com.monakalabo.avmp";
        public override string DisplayName => "Avatar Variant Management Panel";

        protected override void Configure()
        {
            InPhase(BuildPhase.Resolving)
                .BeforePlugin("nadena.dev.modular-avatar")
                .Run("Expand AVMP Variant", ctx =>
                {
                    // 展開する前の scene のメニュー(画面で、scene から消した項目を出さないため)
                    var sceneMenus = AvmpMenuContent.OfScene(ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>());
                    var (family, variant) = Expand(ctx.AvatarRootObject);
                    if (variant != null)
                    {
                        variant.lastBuildSceneMenus = sceneMenus;
                        UnityEditor.EditorUtility.SetDirty(family);
                    }
                    var state = ctx.GetState<AvmpBuildState>();
                    state.family = family;
                    state.variant = variant;
                });
            // メニューの並べ替え。Optimizing は MA と VRCFury の後に動く
            InPhase(BuildPhase.Optimizing)
                .Run("Order AVMP menus", ctx =>
                {
                    var state = ctx.GetState<AvmpBuildState>();
                    if (state.family == null) return;
                    var messages = new List<string>();
                    new AvmpMenuOrderer(o => ctx.IsTemporaryAsset(o) || IsToolTemp(o), o => ctx.AssetSaver.SaveAsset(o), messages)
                        .Apply(ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>(), state.family, state.variant);
                    foreach (var m in messages) Debug.LogWarning("[AVMP] " + m);
                });
        }

        /// <summary>ビルド中の AVMP の状態(どの Family のどの scene か)。</summary>
        class AvmpBuildState
        {
            public AvatarFamily family;
            public AvmpVariant variant;
        }

        /// <summary>ほかのツールがビルド用に作った一時アセット(書き換えてよい)か。</summary>
        static bool IsToolTemp(Object o)
        {
            var path = UnityEditor.AssetDatabase.GetAssetPath(o);
            return path.Contains("/__Generated/") || path.StartsWith("Packages/com.vrcfury.temp/");
        }

        internal static (AvatarFamily family, AvmpVariant variant) Expand(GameObject avatarRoot)
        {
            var binding = avatarRoot.GetComponent<AvmpVariantBinding>();
            if (binding == null) return (null, null);

            var family = binding.family;
            var variant = binding.Variant;
            if (family == null || variant == null)
            {
                Debug.LogError($"[AVMP] Family もしくは Variant '{binding.variantId}' が見つかりません: {avatarRoot.name}");
                Object.DestroyImmediate(binding);
                return (null, null);
            }

            // ビルドの最後に実測と比べるため、今の数えを覚えておく
            AvmpBuildMeasure.Register(avatarRoot, family, variant);

            if (family.baseMode == AvmpBaseMode.OverrideDescriptor)
            {
                ApplyBase(avatarRoot.GetComponent<VRCAvatarDescriptor>(), family);
            }

            // 編集用 scene に置いた Module のインスタンス。入っている Module はこれを使い(Prefab から生成しない)、
            // 入っていない Module のものは取り除く(再生成していないときのため)
            var wanted = family.ResolveModules(variant).ToList();
            var placed = new Dictionary<AvatarModule, GameObject>();
            foreach (var inst in avatarRoot.GetComponentsInChildren<AvmpModuleInstance>(true))
            {
                if (inst == null) continue;
                var go = inst.gameObject;
                if (inst.module == null || !wanted.Contains(inst.module) || placed.ContainsKey(inst.module))
                {
                    Debug.LogWarning($"[AVMP] '{go.name}' は無効な Module のインスタンスなので、ビルドでは除外します。AVMP ウィンドウで scene を再生成してください。");
                    Object.DestroyImmediate(go);
                    continue;
                }
                placed[inst.module] = go;
                Object.DestroyImmediate(inst);
            }

            var toggles = new Toggles.AvmpToggleBuilder(avatarRoot, null);
            foreach (var module in family.ResolveModules(variant))
            {
                var go = new GameObject($"AVMP_{module.name}");
                go.transform.SetParent(avatarRoot.transform, false);
                AddParameters(go, module, variant);
                AddLayers(go, module);
                AddMenus(go, module, family, avatarRoot.GetComponent<VRCAvatarDescriptor>());

                GameObject instance = null;
                if (placed.TryGetValue(module, out var placedInstance))
                {
                    instance = placedInstance;
                    Retarget(placedInstance, module, avatarRoot.GetComponent<VRCAvatarDescriptor>());
                }
                else if (module.prefab != null)
                {
                    // 元のシーンと同じ親・同じ名前で置く(FX のアニメーションが参照するパスを保つ)
                    var parent = string.IsNullOrEmpty(module.prefabParentPath) ? null : avatarRoot.transform.Find(module.prefabParentPath);
                    if (parent == null && !string.IsNullOrEmpty(module.prefabParentPath))
                    {
                        Debug.LogWarning($"[AVMP] Module '{module.name}' の生成先 '{module.prefabParentPath}' が見つからない為、この Module をアバター直下に配置します");
                    }
                    instance = Object.Instantiate(module.prefab, parent != null ? parent : avatarRoot.transform);
                    instance.name = string.IsNullOrEmpty(module.prefabObjectName) ? module.prefab.name : module.prefabObjectName;
                    foreach (var p in EditScene.AvmpAvatarReferences.Link(module, instance, avatarRoot.transform, false)) Debug.LogWarning("[AVMP] " + p);
                    Retarget(instance, module, avatarRoot.GetComponent<VRCAvatarDescriptor>());
                }

                // 子 Module: 無効な部分を取り除く
                if (instance != null) EditScene.AvmpParts.ApplyForBuild(family, instance, module, wanted);
                // 衣装メニューウィザードで作った出し入れ
                toggles.Add(module, instance != null ? instance : module.IsAvatarParts ? avatarRoot : null);
            }
            // Family から除去した子 Module の部分は、編集用 scene で隠したままでも元に戻す
            EditScene.AvmpParts.ReleaseRemoved(family, avatarRoot, null, false);
            // アバター本体の部分(最初から付いている服など): 無効な部分を取り除く
            foreach (var parent in EditScene.AvmpParts.AvatarParents(family)) EditScene.AvmpParts.ApplyForBuild(family, avatarRoot, parent, wanted);
            toggles.Install();

            Object.DestroyImmediate(binding);
            return (family, variant);
        }

        /// <summary>
        /// Prefab 内の MA Menu Installer の入れ先を、このアバターのメニューで同じ名前の場所に付け替える
        /// (統合で作った Module は、元にした scene のメニューのアセットを指しているため)。
        /// </summary>
        internal static void Retarget(GameObject instance, AvatarModule module, VRCAvatarDescriptor descriptor)
        {
            if (module.menuRetargets == null) return;
            foreach (var r in module.menuRetargets)
            {
                var t = string.IsNullOrEmpty(r.installerPath) ? instance.transform : instance.transform.Find(r.installerPath);
                var installers = t != null ? t.GetComponents<ModularAvatarMenuInstaller>() : new ModularAvatarMenuInstaller[0];
                if (r.installerIndex < 0 || r.installerIndex >= installers.Length)
                {
                    Debug.LogWarning($"[AVMP] Module '{module.name}' の Menu Installer '{r.installerPath}' が見つかりません");
                    continue;
                }
                var target = ResolveMenuPath(descriptor, r.targetPath);
                if (target == null && !string.IsNullOrEmpty(r.targetPath))
                {
                    Debug.LogWarning($"[AVMP] Module '{module.name}' の Menu 階層 '{r.targetPath}' が見つからない為、Menu のルートに入れます");
                }
                installers[r.installerIndex].installTargetMenu = target;
            }
        }

        static void ApplyBase(VRCAvatarDescriptor descriptor, AvatarFamily family)
        {
            if (descriptor == null) return;

            descriptor.customizeAnimationLayers = true;
            var layers = descriptor.baseAnimationLayers;
            for (var i = 0; i < layers.Length; i++)
            {
                var controller = layers[i].type switch
                {
                    VRCAvatarDescriptor.AnimLayerType.FX => family.baseFx,
                    VRCAvatarDescriptor.AnimLayerType.Gesture => family.baseGesture,
                    VRCAvatarDescriptor.AnimLayerType.Action => family.baseAction,
                    _ => null,
                };
                if (controller == null) continue;
                layers[i].animatorController = controller;
                layers[i].isDefault = false;
            }
            descriptor.baseAnimationLayers = layers;

            if (family.baseMenu != null || family.baseParameters != null)
            {
                descriptor.customExpressions = true;
                if (family.baseMenu != null) descriptor.expressionsMenu = family.baseMenu;
                if (family.baseParameters != null) descriptor.expressionParameters = family.baseParameters;
            }
        }

        static void AddParameters(GameObject go, AvatarModule module, AvmpVariant variant)
        {
            if (module.parameters.Count == 0) return;

            var ma = go.AddComponent<ModularAvatarParameters>();
            ma.parameters = new List<ParameterConfig>();
            foreach (var p in module.parameters.Where(p => !string.IsNullOrEmpty(p.name)).Select(variant.Effective))
            {
                ma.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = p.name,
                    syncType = p.type switch
                    {
                        AvmpParameterType.Int => ParameterSyncType.Int,
                        AvmpParameterType.Float => ParameterSyncType.Float,
                        _ => ParameterSyncType.Bool,
                    },
                    // 非同期でも Expression Parameters には載せる(メニューから操作できるように)
                    localOnly = !p.synced,
                    defaultValue = p.defaultValue,
                    hasExplicitDefaultValue = true,
                    saved = p.saved,
                });
            }
        }

        static void AddLayers(GameObject go, AvatarModule module)
        {
            foreach (var layer in module.layers.Where(l => l.controller != null))
            {
                var merge = Child(go, $"Layer_{layer.layerType}_{layer.controller.name}").AddComponent<ModularAvatarMergeAnimator>();
                merge.animator = layer.controller;
                merge.layerType = layer.layerType;
                // アニメーションのパスはアバタールート基準で作られている前提
                merge.pathMode = MergeAnimatorPathMode.Absolute;
                merge.matchAvatarWriteDefaults = layer.matchAvatarWriteDefaults;
            }
        }

        // MA コンポーネントは1オブジェクト1つにしておく(複数付けの挙動に依存しない)
        static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static void AddMenus(GameObject go, AvatarModule module, AvatarFamily family, VRCAvatarDescriptor descriptor)
        {
            foreach (var entry in module.menuEntries.Where(e => e.menu != null))
            {
                if (string.IsNullOrEmpty(entry.slotId))
                {
                    // 階層をメニュー名で指定(空ならルート)。scene ごとにメニューのコピーが違っても同じ場所に入る
                    var target = ResolveMenuPath(descriptor, entry.targetPath);
                    if (target == null && !string.IsNullOrEmpty(entry.targetPath))
                    {
                        Debug.LogWarning($"[AVMP] Module '{module.name}' の Menu 階層 '{entry.targetPath}' が見つからない為、Menu のルートに入れます");
                    }
                    var rootInstaller = Child(go, $"Menu_{entry.menu.name}").AddComponent<ModularAvatarMenuInstaller>();
                    rootInstaller.menuToAppend = entry.menu;
                    rootInstaller.installTargetMenu = target;
                    continue;
                }

                var slot = family.FindSlot(entry.slotId);
                if (slot == null || slot.menu == null)
                {
                    Debug.LogError($"[AVMP] Module '{module.name}' の Slot '{entry.slotId}' が存在しません");
                    continue;
                }

                var installer = Child(go, $"Menu_{entry.slotId}_{entry.menu.name}").AddComponent<ModularAvatarMenuInstaller>();
                installer.menuToAppend = entry.menu;
                installer.installTargetMenu = slot.menu;
            }
        }

        /// <summary>Descriptor のメニューを、サブメニューの名前で辿る。空ならルート(null = MA がルートとして扱う)。</summary>
        internal static VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu ResolveMenuPath(VRCAvatarDescriptor descriptor, string path)
        {
            if (string.IsNullOrEmpty(path) || descriptor == null) return null;
            var menu = descriptor.expressionsMenu;
            foreach (var name in path.Split('/'))
            {
                if (menu == null) return null;
                var c = menu.controls.FirstOrDefault(x => x.type == VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType.SubMenu && x.name == name);
                menu = c?.subMenu;
            }
            return menu;
        }
    }
}
