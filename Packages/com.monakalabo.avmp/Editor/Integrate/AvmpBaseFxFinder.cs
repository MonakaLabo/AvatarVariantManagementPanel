using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>
    /// 素体の未改変の FX(Base Fx)の候補を探す。各 scene のアバターの元になった素体 Prefab のフォルダから FX を集め、
    /// 「素体 Prefab に付いているか」「どの scene も直接使っていないか(=改変されていないか)」「scene の FX と一致するレイヤーの割合」で並べる。
    /// </summary>
    public static class AvmpBaseFxFinder
    {
        public class Candidate
        {
            public AnimatorController controller;
            /// <summary>この FX を付けている素体 Prefab の名前</summary>
            public readonly List<string> prefabs = new List<string>();
            /// <summary>この FX をアバターに直接付けている scene(改変済みの可能性が高い)</summary>
            public readonly List<string> usedByScenes = new List<string>();
            public int matchedLayers;
            public int totalLayers;
            public bool recommended;

            public float MatchRatio => totalLayers == 0 ? 0 : (float)matchedLayers / totalLayers;

            /// <summary>候補の説明(1 項目 1 行。ウィザードでは改行して出す)</summary>
            public List<string> Lines
            {
                get
                {
                    var parts = new List<string>();
                    if (prefabs.Count > 0) parts.Add($"アバターの Prefab({string.Join(", ", prefabs.Take(3))})に付いている controller FX");
                    parts.Add($"scene の FX と一致する Layer {matchedLayers} / {totalLayers}");
                    if (usedByScenes.Count > 0) parts.Add($"⚠ {string.Join(", ", usedByScenes)} のアバターが直接使用中(改変済みの可能性があります)");
                    else parts.Add("どの scene のアバターにも直接は付いていません");
                    return parts;
                }
            }

            /// <summary>1 行にまとめた説明(診断用のレポート向け)</summary>
            public string Description => string.Join("。", Lines);
        }

        public class Result
        {
            public readonly List<Candidate> candidates = new List<Candidate>();
            public readonly List<string> searchedFolders = new List<string>();
            public string message;
        }

        public static Result Find(AvatarFamily family)
        {
            var result = new Result();
            var fp = new AvmpFingerprint();
            var sceneFx = new List<(string label, AnimatorController fx)>();
            var folders = new HashSet<string>();

            foreach (var v in family.variants)
            {
                var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity")) continue;
                var scene = SceneManager.GetSceneByPath(path);
                var opened = false;
                if (!scene.isLoaded)
                {
                    try
                    {
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        opened = true;
                    }
                    catch
                    {
                        continue;
                    }
                }
                try
                {
                    var desc = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                    if (desc == null) continue;
                    var label = string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
                    sceneFx.Add((label, AvmpIntegrationScanner.FxController(desc)));
                    foreach (var folder in SourceFolders(desc)) folders.Add(folder);
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }

            result.searchedFolders.AddRange(folders.OrderBy(f => f));
            if (folders.Count == 0)
            {
                result.message = "アバターの Prefab が見つかりませんでした(アバターが Prefab ではない可能性があります)。アバターのパッケージに入っている FX を手動で指定してください。";
                return result;
            }

            // scene の FX にあるレイヤー(名前と中身)
            var sceneLayers = new HashSet<string>(sceneFx.Where(s => s.fx != null).SelectMany(s => s.fx.layers.Select(l => $"{l.name}|{fp.Layer(l)}")));

            // 素体のフォルダにある Prefab が FX として使っているもの
            var prefabFx = new Dictionary<AnimatorController, List<string>>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", folders.ToArray()))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var desc = go != null ? go.GetComponent<VRCAvatarDescriptor>() : null;
                var fx = AvmpIntegrationScanner.FxController(desc);
                if (fx == null) continue;
                if (!prefabFx.TryGetValue(fx, out var list)) prefabFx[fx] = list = new List<string>();
                list.Add(go.name);
            }

            var controllers = AssetDatabase.FindAssets("t:AnimatorController", folders.ToArray())
                .Select(g => AssetDatabase.LoadAssetAtPath<AnimatorController>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null)
                .Where(c => prefabFx.ContainsKey(c) || c.name.ToUpperInvariant().Contains("FX"))
                .Distinct();
            foreach (var c in controllers)
            {
                var cand = new Candidate { controller = c, totalLayers = c.layers.Length };
                if (prefabFx.TryGetValue(c, out var names)) cand.prefabs.AddRange(names.Distinct());
                cand.usedByScenes.AddRange(sceneFx.Where(s => s.fx == c).Select(s => s.label));
                cand.matchedLayers = c.layers.Count(l => sceneLayers.Contains($"{l.name}|{fp.Layer(l)}"));
                result.candidates.Add(cand);
            }

            // 直接使われていない → 素体 Prefab に付いている → 一致の割合 の順
            result.candidates.Sort((a, b) =>
            {
                var x = (a.usedByScenes.Count > 0).CompareTo(b.usedByScenes.Count > 0);
                if (x != 0) return x;
                x = (b.prefabs.Count > 0).CompareTo(a.prefabs.Count > 0);
                if (x != 0) return x;
                return b.MatchRatio.CompareTo(a.MatchRatio);
            });
            var best = result.candidates.FirstOrDefault();
            if (best != null && best.usedByScenes.Count == 0 && best.MatchRatio >= 0.5f) best.recommended = true;
            if (result.candidates.Count == 0) result.message = "アバターのパッケージに FX が見つかりませんでした。フォルダ(Animation/controller など)に入っている FX を手動で指定してください。";
            else if (!result.candidates.Any(c => c.recommended)) result.message = "おすすめできる FX が見つかりませんでした。手動で選択してください。";
            return result;
        }

        /// <summary>アバターの元になった Prefab(入れ子もたどる)のフォルダ。Prefab 用のフォルダならその親も含める。</summary>
        static IEnumerable<string> SourceFolders(VRCAvatarDescriptor desc)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(desc.gameObject);
            while (src != null)
            {
                var path = AssetDatabase.GetAssetPath(src);
                var dir = Path.GetDirectoryName(path)?.Replace('\\', '/');
                // 改変用にコピーした Prefab ではなく、素体のパッケージのフォルダを探したいので、Assets 直下は除く
                if (!string.IsNullOrEmpty(dir) && dir != "Assets")
                {
                    if (Path.GetFileName(dir).ToLowerInvariant().Contains("prefab"))
                    {
                        var parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
                        if (!string.IsNullOrEmpty(parent) && parent != "Assets") dir = parent;
                    }
                    yield return dir;
                }
                src = PrefabUtility.GetCorrespondingObjectFromSource(src);
            }
        }
    }
}
