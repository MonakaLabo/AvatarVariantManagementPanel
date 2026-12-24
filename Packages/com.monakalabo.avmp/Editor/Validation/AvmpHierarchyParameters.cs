using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Validation
{
    /// <summary>
    /// GameObject の階層(Module の Prefab や scene のアバター)にある MA コンポーネントから、
    /// ビルド時に Expression Parameters に載るパラメータを推定する(同期ビット数の集計用)。
    /// </summary>
    public static class AvmpHierarchyParameters
    {
        const string AutoPrefix = "__MA/AutoParam/";

        /// <summary>
        /// MA Parameters で宣言されたもの → MA Menu Item が使うだけのもの(自動パラメータ・未宣言の名前)の順に返す。名前の重複はない。
        /// skipModuleInstances: 編集用 scene に置いた Module のインスタンスの中は数えない(Module の側で数えるので、二重になる)。
        /// </summary>
        public static List<AvmpParameter> Collect(GameObject root, bool skipModuleInstances = false)
        {
            var result = new List<AvmpParameter>();
            if (root == null) return result;
            var names = new HashSet<string>();

            var configs = root.GetComponentsInChildren<ModularAvatarParameters>(true).Where(c => !IsEditorOnly(root, c) && !(skipModuleInstances && c.GetComponentInParent<AvmpModuleInstance>(true) != null))
                .SelectMany(c => c.parameters.Select(p => (c, p))).ToList();
            // 親の MA Parameters で名前を付け替えている(remapTo)ものは、付け替え後の名前で数える
            var remaps = new Dictionary<string, string>();
            foreach (var (_, p) in configs.Where(x => !x.p.isPrefix && !string.IsNullOrEmpty(x.p.remapTo)))
            {
                remaps[p.nameOrPrefix] = p.remapTo;
            }

            foreach (var (c, p) in configs)
            {
                if (p.isPrefix || string.IsNullOrEmpty(p.nameOrPrefix)) continue;
                if (p.syncType == ParameterSyncType.NotSynced) continue; // Expression Parameters に載らない
                var name = remaps.TryGetValue(p.nameOrPrefix, out var to) ? to : p.nameOrPrefix;
                if (p.internalParameter) name = $"{name}${Path(root, c)}"; // MA が他と重ならない名前に変える(ここでは置き場所で区別)
                if (!names.Add(name)) continue;
                result.Add(new AvmpParameter
                {
                    name = name,
                    type = p.syncType == ParameterSyncType.Bool ? AvmpParameterType.Bool
                        : p.syncType == ParameterSyncType.Int ? AvmpParameterType.Int : AvmpParameterType.Float,
                    synced = !p.localOnly,
                    saved = p.saved,
                    defaultValue = p.defaultValue,
                });
            }

            // MA Menu Item: パラメータ名が空なら自動パラメータ(Bool)。名前があって未宣言なら、値が 0/1 だけなら Bool、それ以外は Int
            var items = root.GetComponentsInChildren<ModularAvatarMenuItem>(true)
                .Where(i => !IsEditorOnly(root, i) && !(skipModuleInstances && i.GetComponentInParent<AvmpModuleInstance>(true) != null))
                .Where(i => i.Control != null && (i.Control.type == VRCExpressionsMenu.Control.ControlType.Toggle
                                                  || i.Control.type == VRCExpressionsMenu.Control.ControlType.Button))
                .ToList();
            var undeclared = new Dictionary<string, (bool intValue, bool synced, bool saved)>();
            foreach (var i in items)
            {
                var param = i.Control.parameter?.name;
                if (string.IsNullOrEmpty(param))
                {
                    var auto = $"{AutoPrefix}{Path(root, i)}";
                    if (names.Add(auto)) result.Add(new AvmpParameter { name = auto, type = AvmpParameterType.Bool, synced = i.isSynced, saved = i.isSaved });
                    continue;
                }
                if (names.Contains(param)) continue;
                var isInt = !Mathf.Approximately(i.Control.value, 0) && !Mathf.Approximately(i.Control.value, 1);
                undeclared.TryGetValue(param, out var u);
                undeclared[param] = (u.intValue || isInt, u.synced || i.isSynced, u.saved || i.isSaved);
            }
            foreach (var kv in undeclared)
            {
                names.Add(kv.Key);
                result.Add(new AvmpParameter
                {
                    name = kv.Key, type = kv.Value.intValue ? AvmpParameterType.Int : AvmpParameterType.Bool,
                    synced = kv.Value.synced, saved = kv.Value.saved,
                });
            }
            return result;
        }

        /// <summary>Prefab のアセットの中の MA のパラメータ(Collect の結果を覚えておく。書き換えないこと)。</summary>
        public static IReadOnlyList<AvmpParameter> OfPrefab(GameObject prefab) =>
            AvmpAssetCache.Get(prefab, "parameters", () => Collect(prefab));

        // EditorOnly のオブジェクト(とその子)はビルドで消えるので数えない
        static bool IsEditorOnly(GameObject root, Component c)
        {
            for (var t = c.transform; t != null; t = t.parent)
            {
                if (t.CompareTag("EditorOnly")) return true;
                if (t == root.transform) break;
            }
            return false;
        }

        // scene を開き直しても変わらない識別子(インスタンス ID は毎回変わるため)
        static string Path(GameObject root, Component c) =>
            root.name + "/" + UnityEditor.AnimationUtility.CalculateTransformPath(c.transform, root.transform) + "#" + System.Array.IndexOf(c.GetComponents(c.GetType()), c);

        /// <summary>VRC Expression Parameters の中身を AvmpParameter にする。</summary>
        public static List<AvmpParameter> From(VRCExpressionParameters asset)
        {
            if (asset == null || asset.parameters == null) return new List<AvmpParameter>();
            return asset.parameters.Where(p => p != null && !string.IsNullOrEmpty(p.name)).Select(p => new AvmpParameter
            {
                name = p.name,
                type = p.valueType == VRCExpressionParameters.ValueType.Bool ? AvmpParameterType.Bool
                    : p.valueType == VRCExpressionParameters.ValueType.Int ? AvmpParameterType.Int : AvmpParameterType.Float,
                synced = p.networkSynced,
                saved = p.saved,
                defaultValue = p.defaultValue,
            }).ToList();
        }

        /// <summary>Module のパラメータ(定義 + Prefab 内の MA)。</summary>
        public static IEnumerable<AvmpParameter> OfModule(AvatarModule m, AvmpVariant variant = null, AvatarFamily family = null)
        {
            foreach (var p in m.parameters) yield return variant != null ? variant.Effective(p) : p;
            if (m.prefab != null)
            {
                foreach (var p in OfPrefab(m.prefab)) yield return p;
            }
            // scene で作らないトグル(無効にした子 Module の部分だけのもの)は数えない
            var toggles = Toggles.AvmpTogglePacking.ActiveToggles(family, m, variant);
            foreach (var t in toggles.Where(t => string.IsNullOrEmpty(t.group) && !string.IsNullOrEmpty(t.parameter)))
            {
                yield return new AvmpParameter { name = t.parameter, type = AvmpParameterType.Bool, synced = t.synced, saved = t.saved, defaultValue = t.defaultOn ? 1 : 0 };
            }
            // 排他の組: Menu で操作する int(同期しない)と、詰めた番号の同期 bool
            var groups = Toggles.AvmpTogglePacking.Groups(m, toggles);
            foreach (var g in groups)
                yield return new AvmpParameter { name = g.localParameter, type = AvmpParameterType.Int, synced = false, saved = true, defaultValue = g.DefaultIndex };
            foreach (var pack in Toggles.AvmpTogglePacking.Pack(m, groups))
            {
                if (pack.UsesInt) yield return new AvmpParameter { name = pack.intParameter, type = AvmpParameterType.Int, synced = true, saved = false };
                foreach (var b in pack.bits) yield return new AvmpParameter { name = b, type = AvmpParameterType.Bool, synced = true, saved = false };
            }
        }
    }
}
