using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AvatarVariantComposer.Editor.Build;
using nadena.dev.modular_avatar.core;
using nadena.dev.ndmf;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

[assembly: ExportsPlugin(typeof(AvcPlugin))]

namespace MonakaLabo.AvatarVariantComposer.Editor.Build
{
    /// <summary>
    /// AVC Variant を Modular Avatar のコンポーネントへ展開する。
    /// 合成そのものは MA に任せるため、MA より前(Resolving フェーズ)で動く。
    /// </summary>
    public class AvcPlugin : Plugin<AvcPlugin>
    {
        public override string QualifiedName => "com.monakalabo.avatar-variant-composer";
        public override string DisplayName => "AvatarVariantComposer";

        protected override void Configure()
        {
            InPhase(BuildPhase.Resolving)
                .BeforePlugin("nadena.dev.modular-avatar")
                .Run("Expand AVC Variant", ctx => Expand(ctx.AvatarRootObject));
        }

        internal static void Expand(GameObject avatarRoot)
        {
            var binding = avatarRoot.GetComponent<AvcVariantBinding>();
            if (binding == null) return;

            var family = binding.family;
            var variant = binding.Variant;
            if (family == null || variant == null)
            {
                Debug.LogError($"[AVC] Family またはバリアント '{binding.variantId}' が見つかりません: {avatarRoot.name}");
                Object.DestroyImmediate(binding);
                return;
            }

            if (family.baseMode == AvcBaseMode.OverrideDescriptor)
            {
                ApplyBase(avatarRoot.GetComponent<VRCAvatarDescriptor>(), family);
            }

            var overrides = variant.parameterOverrides.Where(o => !string.IsNullOrEmpty(o.name))
                .GroupBy(o => o.name).ToDictionary(g => g.Key, g => g.Last());

            foreach (var module in family.ResolveModules(variant))
            {
                var go = new GameObject($"AVC_{module.name}");
                go.transform.SetParent(avatarRoot.transform, false);
                AddParameters(go, module, overrides);
                AddLayers(go, module);
                AddMenus(go, module, family);

                if (module.prefab != null)
                {
                    Object.Instantiate(module.prefab, go.transform).name = module.prefab.name;
                }
            }

            Object.DestroyImmediate(binding);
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

        static void AddParameters(GameObject go, AvatarModule module, Dictionary<string, AvcParameterOverride> overrides)
        {
            if (module.parameters.Count == 0) return;

            var ma = go.AddComponent<ModularAvatarParameters>();
            ma.parameters = new List<ParameterConfig>();
            foreach (var p in module.parameters.Where(p => !string.IsNullOrEmpty(p.name)))
            {
                var defaultValue = p.defaultValue;
                var saved = p.saved;
                if (overrides.TryGetValue(p.name, out var o))
                {
                    if (o.overrideDefault) defaultValue = o.defaultValue;
                    if (o.overrideSaved) saved = o.saved;
                }

                ma.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = p.name,
                    syncType = p.type switch
                    {
                        AvcParameterType.Int => ParameterSyncType.Int,
                        AvcParameterType.Float => ParameterSyncType.Float,
                        _ => ParameterSyncType.Bool,
                    },
                    // 非同期でも Expression Parameters には載せる(メニューから操作できるように)
                    localOnly = !p.synced,
                    defaultValue = defaultValue,
                    hasExplicitDefaultValue = true,
                    saved = saved,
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

        static void AddMenus(GameObject go, AvatarModule module, AvatarFamily family)
        {
            foreach (var entry in module.menuEntries.Where(e => e.menu != null))
            {
                var slot = family.FindSlot(entry.slotId);
                if (slot == null || slot.menu == null)
                {
                    Debug.LogError($"[AVC] Module '{module.name}' の Slot '{entry.slotId}' が見つかりません");
                    continue;
                }

                var installer = Child(go, $"Menu_{entry.slotId}_{entry.menu.name}").AddComponent<ModularAvatarMenuInstaller>();
                installer.menuToAppend = entry.menu;
                installer.installTargetMenu = slot.menu;
            }
        }
    }
}
