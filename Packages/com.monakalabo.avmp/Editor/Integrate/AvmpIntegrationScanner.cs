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
            DecideBase(family, result);
            Classify(result);
            CollectAvatarParts(result);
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
                scan.error = "scene が設定されていません。";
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
                    scan.error = $"scene を開けませんでした: {e.Message}";
                    return scan;
                }
            }
            try
            {
                var desc = FindAvatar(scene, family, v, scan);
                if (desc != null)
                {
                    scan.avatarName = desc.name;
                    var claimed = new HashSet<GameObject>();
                    var refs = SceneReferences(desc);
                    ScanPrefabs(desc, scan, claimed);
                    ScanSceneObjects(desc, scan, claimed);
                    foreach (var g in scan.gimmicks) CheckMovable(desc, g, refs);
                    NoteLayerControl(desc, scan);
                    ScanDescriptor(desc, scan);
                    foreach (var g in scan.gimmicks.Where(g => g.kind == AvmpGimmickKind.SceneObject)) g.fingerprint = Fingerprint(g);
                    ScanNotes(desc, scan, claimed);
                    ScanAvatarParts(desc, scan, claimed);
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            return scan;
        }

        internal static VRCAvatarDescriptor FindAvatar(Scene scene, AvatarFamily family, AvmpVariant v, SceneScan scan)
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
                ? "scene にアバター(VRC Avatar Descriptor)が見つかりません。"
                : $"アバターが {avatars.Length} 体あります。対象のアバターに AVMP Variant を付けてください。";
            return null;
        }

        // ---------------- Descriptor(FX / パラメータ / メニュー) ----------------

        void ScanDescriptor(VRCAvatarDescriptor desc, SceneScan scan)
        {
            var fx = FxController(desc);
            scan.sceneFx = fx;
            (scan.originalFx, scan.originalParams) = OriginalDefinition(desc);

            var exprParams = (desc.customExpressions && desc.expressionParameters != null && desc.expressionParameters.parameters != null)
                ? desc.expressionParameters.parameters.Where(p => p != null && !string.IsNullOrEmpty(p.name))
                    .GroupBy(p => p.name).ToDictionary(g => g.Key, g => g.First())
                : new Dictionary<string, VRCExpressionParameters.Parameter>();
            var menuItems = desc.customExpressions ? CollectMenu(desc.expressionsMenu) : new List<(VRCExpressionsMenu, int, string)>();

            // シーン内 MA ギミック・Prefab が定義するパラメータは、そちらの候補に任せる
            var claimedParams = new HashSet<string>(scan.gimmicks.SelectMany(g => g.parameters).Select(p => p.name));
            foreach (var g in scan.gimmicks.Where(g => g.kind == AvmpGimmickKind.SceneObject))
            {
                foreach (var name in g.menuParameters.Where(n => !g.parameters.Any(p => p.name == n)))
                {
                    if (!exprParams.ContainsKey(name) || claimedParams.Contains(name)) continue;
                    g.parameters.Add(Parameter(name, exprParams, new Dictionary<string, AnimatorControllerParameter>()));
                    g.keys.Add("p:" + name);
                    claimedParams.Add(name);
                }
            }
            var componentParams = ComponentParameters(desc);

            // ノード: p:パラメータ名 / l:レイヤー番号 / m:メニュー項目番号 を union-find でまとめる
            var uf = new UnionFind();
            var layers = fx != null ? fx.layers : new AnimatorControllerLayer[0];
            var animatorParams = fx != null
                ? fx.parameters.GroupBy(p => p.name).ToDictionary(g => g.Key, g => g.First())
                : new Dictionary<string, AnimatorControllerParameter>();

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
            foreach (var p in exprParams.Keys.Where(p => !claimedParams.Contains(p))) uf.Add($"p:{p}");

            foreach (var group in uf.Groups())
            {
                // MA 側で定義されたパラメータ・それを操作するメニューだけのかたまりは、Descriptor の候補にしない
                if (group.All(n => n[0] != 'l' && (n[0] != 'p' || claimedParams.Contains(n.Substring(2))))) continue;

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
                            g.layers.Add(new ScannedLayer
                            {
                                controller = fx, index = li, name = layers[li].name, hash = _fp.Layer(layers[li]),
                                animatedPaths = AvmpFingerprint.AnimatedPaths(layers[li]),
                            });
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
                    ?? g.layers.Select(l => l.name).FirstOrDefault() ?? "(名前無し)";
                g.fingerprint = Fingerprint(g);
                // パラメータだけで、レイヤー・メニュー・Contact/PhysBone のどこからも使われていないもの
                g.unused = g.layers.Count == 0 && g.menuItems.Count == 0 && g.parameters.All(p => !componentParams.Contains(p.name));
                scan.gimmicks.Add(g);
            }
        }

        /// <summary>Contact Receiver / PhysBone などが書き込むパラメータ名(PhysBone は接尾辞付きも含める)。</summary>
        static HashSet<string> ComponentParameters(VRCAvatarDescriptor desc)
        {
            var set = new HashSet<string>();
            foreach (var c in desc.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c == null) continue;
                var type = c.GetType().Name;
                if (!type.Contains("ContactReceiver") && !type.Contains("PhysBone")) continue;
                var prop = new SerializedObject(c).FindProperty("parameter");
                if (prop == null || prop.propertyType != SerializedPropertyType.String || string.IsNullOrEmpty(prop.stringValue)) continue;
                set.Add(prop.stringValue);
                if (type.Contains("PhysBone"))
                {
                    foreach (var suffix in new[] { "_IsGrabbed", "_IsPosed", "_Angle", "_Stretch", "_Squish" }) set.Add(prop.stringValue + suffix);
                }
            }
            return set;
        }

        /// <summary>既定値・Saved は scene ごとの上書きにできるので、指紋には含めない。</summary>
        static string Fingerprint(ScannedGimmick g) => AvmpFingerprint.Sha(
            g.kind + "#"
            + string.Join(";", g.parameters.Select(p => $"{p.name}:{p.type}:{p.animatorOnly}").OrderBy(s => s)) + "#"
            + string.Join(";", g.layers.Select(l => $"{l.name}|{l.hash}")) + "#"
            + string.Join(";", g.menuItems.Select(m => $"{m.path}|{m.hash}").OrderBy(s => s)));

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

        internal static AnimatorController FxController(VRCAvatarDescriptor desc)
        {
            if (desc == null || !desc.customizeAnimationLayers || desc.baseAnimationLayers == null) return null;
            var fx = desc.baseAnimationLayers.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX);
            return fx.isDefault ? null : fx.animatorController as AnimatorController;
        }

        /// <summary>アバターの元 Prefab をたどり、最も元の Descriptor の FX とパラメータを返す。</summary>
        static (AnimatorController, VRCExpressionParameters) OriginalDefinition(VRCAvatarDescriptor desc)
        {
            AnimatorController fx = null;
            VRCExpressionParameters prms = null;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(desc);
            while (src != null)
            {
                var f = FxController(src);
                if (f != null)
                {
                    fx = f;
                    prms = src.expressionParameters;
                }
                src = PrefabUtility.GetCorrespondingObjectFromSource(src);
            }
            return (fx, prms);
        }

        // ---------------- Base(素体標準)の判定: Family 全体で1つの基準 ----------------

        void DecideBase(AvatarFamily family, IntegrationResult result)
        {
            var scans = result.scenes.Where(s => s.error == null).ToList();
            AnimatorController baseFx = family.baseFx as AnimatorController;
            VRCExpressionParameters baseParams = family.baseParameters;

            if (baseFx != null)
            {
                if (baseParams == null) baseParams = scans.Select(s => s.originalParams).FirstOrDefault(p => p != null);
                result.notes.Add($"Base(アバター標準)は、基準となる FX「{baseFx.name}」で判定しました。");
            }
            else
            {
                var originals = scans.Select(s => s.originalFx).Where(f => f != null).Distinct().ToList();
                if (originals.Count == 0)
                {
                    result.notes.Add("元のアバターの Prefab の FX が見つからない為、Base は未判定です。基準となる FX に、アバターのパッケージに付属する未改変の FX を設定すると判定できます。");
                    result.baseUndetermined = true;
                    return;
                }
                if (originals.Count > 1)
                {
                    result.notes.Add($"scene によって元のアバターの Prefab の FX が異なる({string.Join(", ", originals.Select(o => o.name))})為、Base は未判定です。基準となる FX を設定してください。");
                    result.baseUndetermined = true;
                    return;
                }
                var users = scans.Where(s => s.sceneFx == originals[0]).Select(s => s.variantLabel).ToList();
                if (users.Count > 0)
                {
                    result.notes.Add($"{string.Join(", ", users)} のアバターが、元のアバターの Prefab の FX「{originals[0].name}」をそのまま使っています。改変で書き換わっている可能性がある為、Base は未判定です。アバターのパッケージに付属する未改変の FX を基準となる FX に設定すると判定できます。");
                    result.unverifiedBaseFx = originals[0];
                    result.baseUndetermined = true;
                    return;
                }
                baseFx = originals[0];
                baseParams = scans.Select(s => s.originalParams).FirstOrDefault(p => p != null);
                result.notes.Add($"Base(アバター標準)は、元のアバターの Prefab の FX「{baseFx.name}」を基準に判定しました。");
            }

            var baseLayers = new HashSet<string>(baseFx.layers.Select(l => $"{l.name}|{_fp.Layer(l)}"));
            var baseParamNames = new HashSet<string>(baseParams?.parameters?.Where(p => p != null).Select(p => p.name) ?? new string[0]);
            foreach (var g in scans.SelectMany(s => s.gimmicks).Where(g => g.kind == AvmpGimmickKind.Descriptor))
            {
                g.isBase = (g.layers.Count > 0 || g.parameters.Count > 0)
                    && g.layers.All(l => baseLayers.Contains($"{l.name}|{l.hash}"))
                    && g.parameters.All(p => baseParamNames.Contains(p.name) || p.animatorOnly);
            }
        }

        // ---------------- MA 対応 Prefab ----------------

        static void ScanPrefabs(VRCAvatarDescriptor desc, SceneScan scan, HashSet<GameObject> claimed)
        {
            void Walk(Transform t)
            {
                var go = t.gameObject;
                if (go != desc.gameObject && PrefabUtility.IsAnyPrefabInstanceRoot(go))
                {
                    // 衣装(Merge Armature)・アクセサリー(Bone Proxy)・ギミックを区別せず、Prefab 単位で 1 つの Module にする
                    if (HasGimmickComponents(go) || HasAttachComponents(go))
                    {
                        scan.gimmicks.Add(PrefabGimmick(go, scan.variantId, desc.transform));
                        claimed.Add(go);
                        return;
                    }
                }
                foreach (Transform child in t) Walk(child);
            }
            Walk(desc.transform);
        }

        /// <summary>アバターに着せる・付ける為の MA コンポーネント(衣装の Merge Armature、アクセサリーの Bone Proxy)。</summary>
        static bool HasAttachComponents(GameObject go) =>
            go.GetComponentsInChildren<ModularAvatarMergeArmature>(true).Length > 0
            || go.GetComponentsInChildren<ModularAvatarBoneProxy>(true).Length > 0;

        static bool HasGimmickComponents(GameObject go) =>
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
            };
            // scene 毎のオーバーライド(BlendShape など)はインスタンスと一緒に scene に残すので、同じ Prefab なら同じ Module にする
            g.prefabHasOverrides = OverrideSignature(go).Length > 0;
            g.fingerprint = "prefab:" + guid;
            g.keys.Add("prefab:" + guid);
            AddMaParameters(g, go);
            // 衣装(Merge Armature)なら、メッシュのある直下の部分を子 Module の候補にする(この scene で表示しているかも)
            if (asset != null && go.GetComponentsInChildren<ModularAvatarMergeArmature>(true).Length > 0)
            {
                foreach (var path in Windows.AvmpEdit.PartCandidates(asset))
                {
                    // Prefab で表示している部分を、この scene で非表示・EditorOnly にしていたら「隠している」
                    // (Prefab で最初から非表示の部分は、衣装のメニューで切り替える物なので隠していない扱い)
                    var t = go.transform.Find(path);
                    var a = asset.transform.Find(path);
                    if (t == null || a == null) continue;
                    var hidden = (a.gameObject.activeSelf && !t.gameObject.activeSelf) || (t.CompareTag("EditorOnly") && !a.CompareTag("EditorOnly"));
                    g.partsShown[path] = !hidden;
                }
            }
            return g;
        }

        static void AddMaParameters(ScannedGimmick g, GameObject go)
        {
            foreach (var p in go.GetComponentsInChildren<ModularAvatarParameters>(true).SelectMany(m => m.parameters))
            {
                if (string.IsNullOrEmpty(p.nameOrPrefix) || p.internalParameter || p.isPrefix) continue;
                var name = string.IsNullOrEmpty(p.remapTo) ? p.nameOrPrefix : p.remapTo;
                if (g.parameters.Any(x => x.name == name)) continue;
                g.parameters.Add(new ScannedParameter
                {
                    name = name,
                    type = p.syncType == ParameterSyncType.Int ? AvmpParameterType.Int
                        : p.syncType == ParameterSyncType.Float ? AvmpParameterType.Float : AvmpParameterType.Bool,
                    defaultValue = p.defaultValue,
                    saved = p.saved,
                    synced = p.syncType != ParameterSyncType.NotSynced && !p.localOnly,
                    animatorOnly = p.syncType == ParameterSyncType.NotSynced,
                });
            }
        }

        // ---------------- Prefab 化されていないシーン内の MA ギミック ----------------

        /// <summary>
        /// アバター直下の子オブジェクトのうち、MA の Merge Animator / Parameters / Menu Installer / Menu Item / Merge Armature / Bone Proxy を含むもの
        /// (Prefab として扱ったものを除く)を、子オブジェクト単位で候補にする。
        /// </summary>
        void ScanSceneObjects(VRCAvatarDescriptor desc, SceneScan scan, HashSet<GameObject> claimed)
        {
            foreach (Transform child in desc.transform)
            {
                var go = child.gameObject;
                bool Free(Component c) => !claimed.Any(r => c.transform.IsChildOf(r.transform));
                var merges = go.GetComponentsInChildren<ModularAvatarMergeAnimator>(true).Where(Free).ToArray();
                var prms = go.GetComponentsInChildren<ModularAvatarParameters>(true).Where(Free).ToArray();
                var installers = go.GetComponentsInChildren<ModularAvatarMenuInstaller>(true).Where(Free).ToArray();
                var items = go.GetComponentsInChildren<ModularAvatarMenuItem>(true).Where(Free).ToArray();
                var attaches = go.GetComponentsInChildren<ModularAvatarMergeArmature>(true).Where(Free).Count()
                               + go.GetComponentsInChildren<ModularAvatarBoneProxy>(true).Where(Free).Count();
                if (merges.Length + prms.Length + installers.Length + items.Length + attaches == 0) continue;

                var g = new ScannedGimmick
                {
                    variantId = scan.variantId,
                    kind = AvmpGimmickKind.SceneObject,
                    displayName = go.name,
                    prefabInstancePath = go.name,
                };
                g.keys.Add("obj:" + go.name);
                foreach (var m in merges)
                {
                    if (!(m.animator is AnimatorController ac)) continue;
                    for (var i = 0; i < ac.layers.Length; i++)
                    {
                        g.layers.Add(new ScannedLayer
                        {
                            controller = ac, index = i, name = ac.layers[i].name, hash = $"{m.layerType}:{_fp.Layer(ac.layers[i])}",
                            animatedPaths = AvmpFingerprint.AnimatedPaths(ac.layers[i]),
                        });
                    }
                }
                foreach (var p in prms) AddMaParameters(g, p.gameObject);
                foreach (var inst in installers.Where(i => i.menuToAppend != null))
                {
                    foreach (var (menu, ci, path) in CollectMenu(inst.menuToAppend))
                    {
                        g.menuItems.Add(new ScannedMenuItem { menu = menu, controlIndex = ci, path = path.Replace("Root", inst.menuToAppend.name), hash = AvmpFingerprint.MenuControl(menu.controls[ci]) });
                        g.menuParameters.UnionWith(MenuParameters(menu.controls[ci]));
                    }
                }
                foreach (var item in items)
                {
                    var ctl = item.Control;
                    g.menuItems.Add(new ScannedMenuItem
                    {
                        path = AnimationUtility.CalculateTransformPath(item.transform, desc.transform),
                        hash = ctl != null ? AvmpFingerprint.MenuControl(ctl) : "",
                    });
                    if (ctl != null) g.menuParameters.UnionWith(MenuParameters(ctl));
                }
                g.fingerprint = Fingerprint(g);
                scan.gimmicks.Add(g);
                claimed.Add(go);
            }
        }

        // ---------------- 適用で移せるかの確認 ----------------

        /// <summary>Prefab のオーバーライドを文字列にする(位置・名前など置き場所の違いは除く)。</summary>
        static string OverrideSignature(GameObject instance)
        {
            var ignored = new HashSet<string> { "m_Name", "m_RootOrder", "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
                "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w",
                "m_LocalEulerAnglesHint.x", "m_LocalEulerAnglesHint.y", "m_LocalEulerAnglesHint.z" };
            var source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            var mods = (PrefabUtility.GetPropertyModifications(instance) ?? new PropertyModification[0])
                .Where(m => m.target != null)
                .Where(m => !(ignored.Contains(m.propertyPath) && (m.target == source || m.target == source?.transform)))
                .Select(m => $"{m.target.GetType().Name}:{m.target.name}:{m.propertyPath}={m.value}|{(m.objectReference != null ? m.objectReference.name : "")}");
            var added = PrefabUtility.GetAddedComponents(instance).Select(a => "+c:" + a.instanceComponent.GetType().Name)
                .Concat(PrefabUtility.GetAddedGameObjects(instance).Select(a => "+g:" + a.instanceGameObject.name))
                .Concat(PrefabUtility.GetRemovedComponents(instance).Select(r => "-c:" + r.assetComponent.GetType().Name));
            return string.Join("\n", mods.Concat(added).OrderBy(x => x));
        }

        /// <summary>アバター内のコンポーネントが持つ、シーン内オブジェクトへの直接参照(参照元, プロパティ, 参照先)。</summary>
        static List<(Component from, string property, Transform to)> SceneReferences(VRCAvatarDescriptor desc)
        {
            var list = new List<(Component, string, Transform)>();
            var skip = new HashSet<string> { "m_GameObject", "m_Script", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_Father", "m_Children" };
            foreach (var c in desc.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                // MA はパスで参照を持つので、Prefab にしても切れない
                var ns = c.GetType().Namespace ?? "";
                if (ns.StartsWith("nadena.dev.modular_avatar")) continue;
                var it = new SerializedObject(c).GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || skip.Contains(it.name)) continue;
                    var o = it.objectReferenceValue;
                    if (o == null || EditorUtility.IsPersistent(o)) continue;
                    var t = o is GameObject go ? go.transform : o is Component oc ? oc.transform : null;
                    if (t != null) list.Add((c, it.propertyPath, t));
                }
            }
            return list;
        }

        static void CheckMovable(VRCAvatarDescriptor desc, ScannedGimmick g, List<(Component from, string property, Transform to)> refs)
        {
            if (g.kind == AvmpGimmickKind.Descriptor) return;
            var root = desc.transform.Find(g.prefabInstancePath);
            if (root == null) return;
            if (g.kind == AvmpGimmickKind.SceneObject && PrefabUtility.IsPartOfPrefabInstance(root.gameObject))
            {
                g.blockReasons.Add("元のアバターなどの Prefab の一部である為、Prefab として保存できません");
                return;
            }
            if (g.kind == AvmpGimmickKind.Prefab && PrefabUtility.GetOutermostPrefabInstanceRoot(root.gameObject) != root.gameObject)
            {
                g.blockReasons.Add("別の Prefab の中に存在します");
                return;
            }
            // Prefab のインスタンスは scene にそのまま残して Module の印を付けるので、参照は切れない
            if (g.kind == AvmpGimmickKind.Prefab) return;
            string P(Transform t) => AnimationUtility.CalculateTransformPath(t, desc.transform);
            var outbound = refs.Where(r => r.from.transform.IsChildOf(root) && !r.to.IsChildOf(root))
                .Select(r => $"{P(r.from.transform)} の {r.from.GetType().Name} → {P(r.to)}");
            var inbound = refs.Where(r => !r.from.transform.IsChildOf(root) && r.to.IsChildOf(root))
                .Select(r => $"{P(r.from.transform)} の {r.from.GetType().Name} → {P(r.to)}");
            var all = outbound.Concat(inbound).Distinct().ToList();
            if (all.Count > 0)
            {
                g.blockReasons.Add("scene 内の別 GameObject と直接参照し合っている為、Prefab にすると参照が切れてしまいます: "
                    + string.Join(", ", all.Take(3)) + (all.Count > 3 ? $" 他 {all.Count - 3} 件" : ""));
            }
        }

        /// <summary>レイヤー番号で FX を操作する Animator Layer Control があれば注記する(移すと番号がずれる)。</summary>
        static void NoteLayerControl(VRCAvatarDescriptor desc, SceneScan scan)
        {
            var fx = FxController(desc);
            if (fx == null) return;
            var found = new List<string>();
            void Walk(AnimatorStateMachine sm, string layer)
            {
                var behaviours = sm.behaviours.Concat(sm.states.SelectMany(s => s.state.behaviours));
                if (behaviours.OfType<VRC.SDK3.Avatars.Components.VRCAnimatorLayerControl>().Any(b => b.playable == VRC.SDKBase.VRC_AnimatorLayerControl.BlendableLayer.FX))
                {
                    found.Add(layer);
                }
                foreach (var c in sm.stateMachines) Walk(c.stateMachine, layer);
            }
            foreach (var l in fx.layers.Where(l => l.stateMachine != null)) Walk(l.stateMachine, l.name);
            if (found.Count > 0)
            {
                scan.warnings.Add($"FX の Layer 番号を指定して動作する Animator Layer Control があります({string.Join(", ", found.Distinct())})。適用すると Layer 番号がずれる為、適用後に動作を確認してください。");
            }
        }

        // ---------------- 対象外のものの注記 ----------------

        static void ScanNotes(VRCAvatarDescriptor desc, SceneScan scan, HashSet<GameObject> claimed)
        {
            bool Free(Component c) => !claimed.Any(r => c.transform.IsChildOf(r.transform));

            var vrcFury = desc.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(c => c != null && c.GetType().FullName != null && c.GetType().FullName.StartsWith("VF.")).ToArray();
            if (vrcFury.Length > 0) scan.notes.Add($"VRCFury の Component {vrcFury.Length} 個(AVMP 対象外)");

            var loose = desc.GetComponentsInChildren<AvatarTagComponent>(true).Where(Free).ToArray();
            if (loose.Length > 0)
            {
                var kinds = loose.GroupBy(c => c.GetType().Name.Replace("ModularAvatar", "MA "))
                    .Select(g => $"{g.Key}×{g.Count()}");
                scan.notes.Add($"衣装・アバター本体に付いた MA Component(AVMP 対象外・scene に残す): {string.Join(", ", kinds)}");
            }
        }

        /// <summary>アバター本体の直下で、ギミックでも Armature でもない部分(最初から付いている服など)の表示を記録する。</summary>
        static void ScanAvatarParts(VRCAvatarDescriptor desc, SceneScan scan, HashSet<GameObject> claimed)
        {
            scan.avatarPrefab = Windows.AvmpEdit.SourcePrefab(desc.gameObject);
            foreach (Transform t in desc.transform)
            {
                if (t.name.ToLowerInvariant().Contains("armature")) continue;
                if (claimed.Any(c => c.transform.IsChildOf(t) || t.IsChildOf(c.transform))) continue;
                if (t.GetComponentInChildren<AvmpModuleInstance>(true) != null) continue;
                var hiddenByAvmp = t.GetComponent<AvmpDisabledPart>() != null;
                scan.avatarParts[t.name] = !hiddenByAvmp && t.gameObject.activeSelf && !t.CompareTag("EditorOnly");
            }
        }

        /// <summary>scene によって表示・非表示が違う、アバター本体の部分を集める(2 つ以上の scene にあるもの)。</summary>
        static void CollectAvatarParts(IntegrationResult result)
        {
            var scanned = result.scenes.Where(s => s.error == null).ToList();
            foreach (var path in scanned.SelectMany(s => s.avatarParts.Keys).Distinct())
            {
                var where = scanned.Where(s => s.avatarParts.ContainsKey(path)).ToList();
                if (where.Count < 2 || where.Select(s => s.avatarParts[path]).Distinct().Count() < 2) continue;
                var part = new ScannedPart { path = path };
                foreach (var s in where) part.shown[s.variantId] = s.avatarParts[path];
                result.avatarParts.Add(part);
            }
            result.avatarPrefab = scanned.Select(s => s.avatarPrefab).FirstOrDefault(p => p != null);
            var avatarName = result.avatarPrefab != null ? result.avatarPrefab.name
                : scanned.Select(s => s.avatarName).FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? "Avatar";
            result.avatarPartsName = avatarName;
        }

        // ======================= scene 間の分類 =======================

        public static void Classify(IntegrationResult result)
        {
            var scanned = result.scenes.Where(s => s.error == null).Select(s => s.variantId).ToList();
            foreach (var s in result.scenes)
            {
                var unused = s.gimmicks.Where(g => g.unused).SelectMany(g => g.parameters).Select(p => p.name).ToList();
                if (unused.Count > 0)
                {
                    s.notes.Add($"未使用の Parameter(FX・Menu・Contact/PhysBone からの参照無し。候補から除外): {string.Join(", ", unused)}");
                }
            }
            var all = result.scenes.SelectMany(s => s.gimmicks).Where(g => !g.unused).ToList();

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

            var clusterNo = 0;
            foreach (var cluster in uf.Groups())
            {
                clusterNo++;
                var gimmicks = cluster.Select(int.Parse).OrderBy(i => i).Select(i => all[i]).ToList();
                var byFingerprint = gimmicks.GroupBy(g => g.fingerprint).ToList();
                var conflict = byFingerprint.Count > 1;
                foreach (var fpGroup in byFingerprint)
                {
                    // 同じ scene に同じ指紋が複数ある場合は、2つ目以降を別候補にする
                    var pending = fpGroup.ToList();
                    while (pending.Count > 0)
                    {
                        var cand = new IntegrationCandidate { conflict = conflict, cluster = clusterNo };
                        foreach (var g in pending.ToList())
                        {
                            if (cand.members.ContainsKey(g.variantId)) continue;
                            cand.members[g.variantId] = g;
                            pending.Remove(g);
                        }
                        var rep = cand.Representative;
                        cand.name = rep.displayName;
                        cand.kind = rep.kind;
                        foreach (var path in cand.members.Values.SelectMany(m => m.partsShown.Keys).Distinct())
                        {
                            var part = new ScannedPart { path = path };
                            foreach (var m in cand.members) part.shown[m.Key] = m.Value.partsShown.TryGetValue(path, out var on) && on;
                            cand.parts.Add(part);
                        }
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

        /// <summary>同じかたまりにある2つの候補の、中身の違いを説明する。label は variantId → scene の表示名。</summary>
        public static List<string> DescribeDifferences(IntegrationCandidate a, IntegrationCandidate b, System.Func<string, string> label = null)
        {
            if (label == null) label = id => id;
            var A = string.Join(", ", a.members.Keys.Select(label));
            var B = string.Join(", ", b.members.Keys.Select(label));
            var diffs = new List<string>();
            var ga = a.Representative;
            var gb = b.Representative;
            if (ga.kind != gb.kind) diffs.Add($"種類が異なる({ga.kind} / {gb.kind})");

            var pa = ga.parameters.ToDictionary(p => p.name);
            var pb = gb.parameters.ToDictionary(p => p.name);
            foreach (var n in pa.Keys.Except(pb.Keys)) diffs.Add($"Parameter {n} が {A} にだけある");
            foreach (var n in pb.Keys.Except(pa.Keys)) diffs.Add($"Parameter {n} が {B} にだけある");
            foreach (var n in pa.Keys.Intersect(pb.Keys))
            {
                if (pa[n].type != pb[n].type) diffs.Add($"Parameter {n} の変数型が異なる({pa[n].type} / {pb[n].type})");
                else if (pa[n].animatorOnly != pb[n].animatorOnly) diffs.Add($"Parameter {n} が片方の Expression Parameters に無い");
            }

            var la = ga.layers.GroupBy(l => l.name).ToDictionary(g => g.Key, g => g.First());
            var lb = gb.layers.GroupBy(l => l.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var n in la.Keys.Except(lb.Keys)) diffs.Add($"Layer {n} が {A} にだけある");
            foreach (var n in lb.Keys.Except(la.Keys)) diffs.Add($"Layer {n} が {B} にだけある");
            foreach (var n in la.Keys.Intersect(lb.Keys).Where(n => la[n].hash != lb[n].hash))
            {
                var onlyA = la[n].animatedPaths.Except(lb[n].animatedPaths).ToList();
                var onlyB = lb[n].animatedPaths.Except(la[n].animatedPaths).ToList();
                if (onlyA.Count + onlyB.Count > 0)
                {
                    diffs.Add($"Layer {n} の animation の対象が異なる({A}: {Short(onlyA)} / {B}: {Short(onlyB)})");
                }
                else
                {
                    diffs.Add($"Layer {n} の中身(State・Transition・animation の値)が異なる");
                }
            }

            var ma = new HashSet<string>(ga.menuItems.Select(m => m.path));
            var mb = new HashSet<string>(gb.menuItems.Select(m => m.path));
            foreach (var n in ma.Except(mb)) diffs.Add($"Menu の項目 {n} が {A} にだけある");
            foreach (var n in mb.Except(ma)) diffs.Add($"Menu の項目 {n} が {B} にだけある");
            foreach (var n in ma.Intersect(mb))
            {
                if (ga.menuItems.First(m => m.path == n).hash != gb.menuItems.First(m => m.path == n).hash) diffs.Add($"Menu の項目 {n} の設定が異なる");
            }
            if (ga.kind == AvmpGimmickKind.Prefab && ga.prefabAsset != gb.prefabAsset) diffs.Add("Prefab アセットが異なる");
            if (diffs.Count == 0) diffs.Add("細部が異なる(詳細はレポートを参照)");
            return diffs;
        }

        static string Short(List<string> paths) =>
            paths.Count == 0 ? "無し" : string.Join(", ", paths.Take(3)) + (paths.Count > 3 ? $" 他 {paths.Count - 3} 件" : "");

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
