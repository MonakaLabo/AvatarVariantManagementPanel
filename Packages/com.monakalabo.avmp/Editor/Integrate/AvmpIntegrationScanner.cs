using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>
    /// 統合 第1段階: 各 scene のアバターを調べ、ギミック単位にまとめて scene 間で分類する(読み取りのみ)。
    /// </summary>
    public class AvmpIntegrationScanner
    {
        readonly AvmpFingerprint _fp = new AvmpFingerprint();

        public IntegrationResult Scan(AvatarFamily family)
        {
            var result = new IntegrationResult();
            foreach (var v in family.variants) result.scenes.Add(ScanVariant(family, v));
            Classify(result);
            return result;
        }

        // ======================= scene 単位 =======================

        SceneScan ScanVariant(AvatarFamily family, AvmpVariant v)
        {
            var scan = new SceneScan
            {
                variantId = v.id,
                variantLabel = string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName,
            };
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            scan.scenePath = path;
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity"))
            {
                scan.error = "シーンが設定されていません。";
                return scan;
            }

            var scene = SceneManager.GetSceneByPath(path);
            var opened = false;
            if (!scene.isLoaded)
            {
                try
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened = true;
                }
                catch (System.Exception e)
                {
                    scan.error = $"シーンを開けませんでした: {e.Message}";
                    return scan;
                }
            }
            try
            {
                var desc = FindAvatar(scene, family, v, scan);
                if (desc != null)
                {
                    scan.avatarName = desc.name;
                    ScanAvatar(desc, family, scan);
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            return scan;
        }

        static VRCAvatarDescriptor FindAvatar(Scene scene, AvatarFamily family, AvmpVariant v, SceneScan scan)
        {
            var avatars = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>(true)).ToArray();
            var bound = avatars.FirstOrDefault(a =>
            {
                var b = a.GetComponent<AvmpVariantBinding>();
                return b != null && b.family == family && b.variantId == v.id;
            });
            if (bound != null) return bound;
            if (avatars.Length == 1) return avatars[0];
            scan.error = avatars.Length == 0
                ? "シーンにアバター(VRC Avatar Descriptor)が見つかりません。"
                : $"アバターが {avatars.Length} 体あります。対象のアバターに AVMP Variant を付けてください。";
            return null;
        }

        void ScanAvatar(VRCAvatarDescriptor desc, AvatarFamily family, SceneScan scan)
        {
            var prefabRoots = new HashSet<GameObject>();
            ScanPrefabs(desc, scan, prefabRoots);
            ScanDescriptor(desc, family, scan);
            ScanNotes(desc, scan, prefabRoots);
        }

        // ---------------- Descriptor(FX / パラメータ / メニュー) ----------------

        void ScanDescriptor(VRCAvatarDescriptor desc, AvatarFamily family, SceneScan scan)
        {
            var fx = FxController(desc);
            var exprParams = (desc.customExpressions && desc.expressionParameters != null && desc.expressionParameters.parameters != null)
                ? desc.expressionParameters.parameters.Where(p => p != null && !string.IsNullOrEmpty(p.name))
                    .GroupBy(p => p.name).ToDictionary(g => g.Key, g => g.First())
                : new Dictionary<string, VRCExpressionParameters.Parameter>();
            var menuItems = desc.customExpressions ? CollectMenu(desc.expressionsMenu) : new List<(VRCExpressionsMenu, int, string)>();

            // Base 判定に使う、素体標準のレイヤー・パラメータ
            var (baseLayers, baseParams, baseNote) = BaseDefinition(desc, family, fx);
            if (baseNote != null) scan.notes.Add(baseNote);

            // ノード: p:パラメータ名 / l:レイヤー番号 / m:メニュー項目番号 を union-find でまとめる
            var uf = new UnionFind();
            var layers = fx != null ? fx.layers : new AnimatorControllerLayer[0];
            var animatorParams = fx != null ? fx.parameters.ToDictionary(p => p.name, p => p) : new Dictionary<string, AnimatorControllerParameter>();

            for (var i = 0; i < layers.Length; i++)
            {
                uf.Add($"l:{i}");
                foreach (var p in AvmpFingerprint.LayerParameters(layers[i]).Where(p => !AvmpBuiltinParameters.Contains(p)))
                {
                    uf.Union($"l:{i}", $"p:{p}");
                }
            }
            for (var i = 0; i < menuItems.Count; i++)
            {
                uf.Add($"m:{i}");
                var c = menuItems[i].Item1.controls[menuItems[i].Item2];
                foreach (var p in MenuParameters(c).Where(p => !AvmpBuiltinParameters.Contains(p)))
                {
                    uf.Union($"m:{i}", $"p:{p}");
                }
            }
            foreach (var p in exprParams.Keys) uf.Add($"p:{p}");

            foreach (var group in uf.Groups())
            {
                var g = new ScannedGimmick { variantId = scan.variantId, kind = AvmpGimmickKind.Descriptor };
                foreach (var node in group.OrderBy(n => n))
                {
                    var id = node.Substring(2);
                    switch (node[0])
                    {
                        case 'p':
                            g.parameters.Add(Parameter(id, exprParams, animatorParams));
                            g.keys.Add("p:" + id);
                            break;
                        case 'l':
                            var li = int.Parse(id);
                            g.layers.Add(new ScannedLayer { controller = fx, index = li, name = layers[li].name, hash = _fp.Layer(layers[li]) });
                            g.keys.Add("l:" + layers[li].name);
                            break;
                        case 'm':
                            var (menu, ci, path) = menuItems[int.Parse(id)];
                            g.menuItems.Add(new ScannedMenuItem { menu = menu, controlIndex = ci, path = path, hash = AvmpFingerprint.MenuControl(menu.controls[ci]) });
                            break;
                    }
                }
                g.layers.Sort((a, b) => a.index.CompareTo(b.index));
                g.displayName = g.menuItems.Select(m => m.path.Split('/').Last()).FirstOrDefault()
                    ?? g.parameters.Select(p => p.name).FirstOrDefault()
                    ?? g.layers.Select(l => l.name).FirstOrDefault() ?? "(名前なし)";
                // 既定値・Saved は scene ごとの上書きにできるので、指紋には含めない
                g.fingerprint = AvmpFingerprint.Sha(
                    string.Join(";", g.parameters.Select(p => $"{p.name}:{p.type}:{p.animatorOnly}").OrderBy(s => s)) + "#"
                    + string.Join(";", g.layers.Select(l => $"{l.name}|{l.hash}")) + "#"
                    + string.Join(";", g.menuItems.Select(m => m.hash).OrderBy(s => s)));
                g.isBase = (g.layers.Count > 0 || g.parameters.Count > 0)
                    && g.layers.All(l => baseLayers.Contains($"{l.name}|{l.hash}"))
                    && g.parameters.All(p => baseParams.Contains(p.name) || p.animatorOnly)
                    && g.menuItems.Count == 0;
                scan.gimmicks.Add(g);
            }
        }

        static ScannedParameter Parameter(string name, Dictionary<string, VRCExpressionParameters.Parameter> expr,
            Dictionary<string, AnimatorControllerParameter> animator)
        {
            if (expr.TryGetValue(name, out var e))
            {
                return new ScannedParameter
                {
                    name = name,
                    type = e.valueType == VRCExpressionParameters.ValueType.Bool ? AvmpParameterType.Bool
                        : e.valueType == VRCExpressionParameters.ValueType.Int ? AvmpParameterType.Int : AvmpParameterType.Float,
                    defaultValue = e.defaultValue,
                    saved = e.saved,
                    synced = e.networkSynced,
                };
            }
            animator.TryGetValue(name, out var a);
            return new ScannedParameter
            {
                name = name,
                type = a == null ? AvmpParameterType.Float
                    : a.type == AnimatorControllerParameterType.Int ? AvmpParameterType.Int
                    : a.type == AnimatorControllerParameterType.Float ? AvmpParameterType.Float : AvmpParameterType.Bool,
                defaultValue = a == null ? 0 : a.type == AnimatorControllerParameterType.Float ? a.defaultFloat
                    : a.type == AnimatorControllerParameterType.Int ? a.defaultInt : a.defaultBool ? 1 : 0,
                animatorOnly = true,
            };
        }

        static IEnumerable<string> MenuParameters(VRCExpressionsMenu.Control c)
        {
            if (!string.IsNullOrEmpty(c.parameter?.name)) yield return c.parameter.name;
            if (c.subParameters == null) yield break;
            foreach (var p in c.subParameters) if (!string.IsNullOrEmpty(p?.name)) yield return p.name;
        }

        /// <summary>メニューを辿り、パラメータを操作する項目を集める(サブメニューを開くだけの項目は構造なので除く)。</summary>
        static List<(VRCExpressionsMenu, int, string)> CollectMenu(VRCExpressionsMenu root)
        {
            var list = new List<(VRCExpressionsMenu, int, string)>();
            var visited = new HashSet<VRCExpressionsMenu>();
            void Walk(VRCExpressionsMenu menu, string path)
            {
                if (menu == null || !visited.Add(menu)) return;
                for (var i = 0; i < menu.controls.Count; i++)
                {
                    var c = menu.controls[i];
                    var p = $"{path}/{c.name}";
                    if (c.type == VRCExpressionsMenu.Control.ControlType.SubMenu) Walk(c.subMenu, p);
                    if (MenuParameters(c).Any()) list.Add((menu, i, p));
                }
            }
            Walk(root, "Root");
            return list;
        }

        static AnimatorController FxController(VRCAvatarDescriptor desc)
        {
            if (!desc.customizeAnimationLayers || desc.baseAnimationLayers == null) return null;
            var fx = desc.baseAnimationLayers.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX);
            return fx.isDefault ? null : fx.animatorController as AnimatorController;
        }

        /// <summary>
        /// 素体標準のレイヤー("名前|指紋")とパラメータ名。Family の Base FX があればそれを、
        /// 無ければアバターの元 Prefab をたどって、最も元の Descriptor の FX を使う。
        /// </summary>
        (HashSet<string>, HashSet<string>, string) BaseDefinition(VRCAvatarDescriptor desc, AvatarFamily family, AnimatorController sceneFx)
        {
            var layers = new HashSet<string>();
            var parameters = new HashSet<string>();
            AnimatorController baseFx = family.baseFx as AnimatorController;
            VRCExpressionParameters baseParams = family.baseParameters;

            if (baseFx == null)
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(desc);
                while (src != null)
                {
                    var fx = FxController(src);
                    if (fx != null)
                    {
                        baseFx = fx;
                        baseParams = src.expressionParameters;
                    }
                    src = PrefabUtility.GetCorrespondingObjectFromSource(src);
                }
            }

            if (baseFx == null) return (layers, parameters, "素体標準(Base)の FX が分からないため、Base の判定をしていません(Family に Base FX を設定すると判定できます)。");
            if (baseFx == sceneFx) return (layers, parameters, "アバターの FX が素体の元 Prefab の FX と同じアセットのため、Base の判定をしていません。");

            foreach (var l in baseFx.layers) layers.Add($"{l.name}|{_fp.Layer(l)}");
            if (baseParams != null && baseParams.parameters != null)
            {
                foreach (var p in baseParams.parameters) if (p != null) parameters.Add(p.name);
            }
            return (layers, parameters, null);
        }

        // ---------------- MA 対応 Prefab ----------------

        static void ScanPrefabs(VRCAvatarDescriptor desc, SceneScan scan, HashSet<GameObject> prefabRoots)
        {
            void Walk(Transform t)
            {
                var go = t.gameObject;
                if (go != desc.gameObject && PrefabUtility.IsAnyPrefabInstanceRoot(go))
                {
                    if (go.GetComponentsInChildren<ModularAvatarMergeArmature>(true).Length > 0)
                    {
                        scan.notes.Add($"衣装 Prefab(対象外・シーンに残す): {go.name}");
                        prefabRoots.Add(go);
                        return;
                    }
                    if (HasFeatures(go))
                    {
                        scan.gimmicks.Add(PrefabGimmick(go, scan.variantId, desc.transform));
                        prefabRoots.Add(go);
                        return;
                    }
                }
                foreach (Transform child in t) Walk(child);
            }
            Walk(desc.transform);
        }

        static bool HasFeatures(GameObject go) =>
            go.GetComponentsInChildren<ModularAvatarMergeAnimator>(true).Length > 0
            || go.GetComponentsInChildren<ModularAvatarParameters>(true).Length > 0
            || go.GetComponentsInChildren<ModularAvatarMenuInstaller>(true).Length > 0
            || go.GetComponentsInChildren<ModularAvatarMenuItem>(true).Length > 0;

        static ScannedGimmick PrefabGimmick(GameObject go, string variantId, Transform avatarRoot)
        {
            var asset = PrefabUtility.GetCorrespondingObjectFromSource(go);
            var assetPath = asset != null ? AssetDatabase.GetAssetPath(asset) : "";
            var guid = AssetDatabase.AssetPathToGUID(assetPath);
            var g = new ScannedGimmick
            {
                variantId = variantId,
                kind = AvmpGimmickKind.Prefab,
                displayName = asset != null ? asset.name : go.name,
                prefabAsset = asset,
                prefabInstancePath = AnimationUtility.CalculateTransformPath(go.transform, avatarRoot),
                prefabHasOverrides = PrefabUtility.HasPrefabInstanceAnyOverrides(go, false),
                fingerprint = "prefab:" + guid,
            };
            g.keys.Add("prefab:" + guid);
            foreach (var p in go.GetComponentsInChildren<ModularAvatarParameters>(true).SelectMany(m => m.parameters))
            {
                if (string.IsNullOrEmpty(p.nameOrPrefix) || p.internalParameter) continue;
                g.parameters.Add(new ScannedParameter
                {
                    name = string.IsNullOrEmpty(p.remapTo) ? p.nameOrPrefix : p.remapTo,
                    type = p.syncType == ParameterSyncType.Int ? AvmpParameterType.Int
                        : p.syncType == ParameterSyncType.Float ? AvmpParameterType.Float : AvmpParameterType.Bool,
                    defaultValue = p.defaultValue,
                    saved = p.saved,
                    synced = p.syncType != ParameterSyncType.NotSynced && !p.localOnly,
                    animatorOnly = p.syncType == ParameterSyncType.NotSynced,
                });
            }
            return g;
        }

        // ---------------- 対象外のものの注記 ----------------

        static void ScanNotes(VRCAvatarDescriptor desc, SceneScan scan, HashSet<GameObject> prefabRoots)
        {
            bool InPrefab(Component c) => prefabRoots.Any(r => c.transform.IsChildOf(r.transform));

            var vrcFury = desc.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(c => c != null && c.GetType().FullName != null && c.GetType().FullName.StartsWith("VF.")).ToArray();
            if (vrcFury.Length > 0) scan.notes.Add($"VRCFury のコンポーネント {vrcFury.Length} 個(対象外)");

            var loose = desc.GetComponentsInChildren<AvatarTagComponent>(true).Where(c => !InPrefab(c)).ToArray();
            if (loose.Length > 0)
            {
                var kinds = loose.GroupBy(c => c.GetType().Name.Replace("ModularAvatar", "MA "))
                    .Select(g => $"{g.Key}×{g.Count()}");
                scan.notes.Add($"Prefab 外の MA コンポーネント(対象外・シーンに残す): {string.Join(", ", kinds)}");
            }
        }

        // ======================= scene 間の分類 =======================

        public static void Classify(IntegrationResult result)
        {
            var scanned = result.scenes.Where(s => s.error == null).Select(s => s.variantId).ToList();
            var all = result.scenes.SelectMany(s => s.gimmicks).ToList();

            // 名前キーを共有するギミック同士を、scene をまたいで1つのかたまりにする
            var uf = new UnionFind();
            var owner = new Dictionary<string, int>();
            for (var i = 0; i < all.Count; i++)
            {
                uf.Add(i.ToString());
                foreach (var k in all[i].keys)
                {
                    if (owner.TryGetValue(k, out var j)) uf.Union(i.ToString(), j.ToString());
                    else owner[k] = i;
                }
            }

            foreach (var cluster in uf.Groups())
            {
                var gimmicks = cluster.Select(int.Parse).OrderBy(i => i).Select(i => all[i]).ToList();
                var byFingerprint = gimmicks.GroupBy(g => g.fingerprint).ToList();
                var conflict = byFingerprint.Count > 1;
                foreach (var fpGroup in byFingerprint)
                {
                    // 同じ scene に同じ指紋が複数ある場合は、2つ目以降を別候補にする
                    var pending = fpGroup.ToList();
                    while (pending.Count > 0)
                    {
                        var cand = new IntegrationCandidate { conflict = conflict };
                        foreach (var g in pending.ToList())
                        {
                            if (cand.members.ContainsKey(g.variantId)) continue;
                            cand.members[g.variantId] = g;
                            pending.Remove(g);
                        }
                        var rep = cand.Representative;
                        cand.name = rep.displayName;
                        cand.kind = rep.kind;
                        cand.verdict = cand.members.Values.All(g => g.isBase) ? AvmpVerdict.Base
                            : scanned.Count > 1 && scanned.All(cand.members.ContainsKey) ? AvmpVerdict.Common
                            : cand.members.Count >= 2 ? AvmpVerdict.Shared
                            : AvmpVerdict.Individual;
                        result.candidates.Add(cand);
                    }
                }
            }

            result.candidates.Sort((a, b) =>
            {
                var c = a.verdict.CompareTo(b.verdict);
                return c != 0 ? c : string.CompareOrdinal(a.name, b.name);
            });
        }

        // ======================= union-find =======================

        class UnionFind
        {
            readonly Dictionary<string, string> _parent = new Dictionary<string, string>();

            public void Add(string x)
            {
                if (!_parent.ContainsKey(x)) _parent[x] = x;
            }

            string Find(string x)
            {
                Add(x);
                while (_parent[x] != x)
                {
                    _parent[x] = _parent[_parent[x]];
                    x = _parent[x];
                }
                return x;
            }

            public void Union(string a, string b)
            {
                var ra = Find(a);
                var rb = Find(b);
                if (ra != rb) _parent[ra] = rb;
            }

            public IEnumerable<List<string>> Groups() =>
                _parent.Keys.ToList().GroupBy(Find).Select(g => g.ToList());
        }
    }
}
