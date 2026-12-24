using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>scene のアバターで、Prefab と違う値 1 つ(BlendShape 1 つ、またはマテリアルのスロット 1 つ)。</summary>
    public class AvmpStateDiff
    {
        /// <summary>アバターのルートからのパス</summary>
        public string path;
        /// <summary>BlendShape の名前(マテリアルなら null)</summary>
        public string blendShape;
        public float value, prefabValue;
        /// <summary>マテリアルのスロット(BlendShape なら -1)</summary>
        public int slot = -1;
        public Material material, prefabMaterial;

        public bool IsMaterial => slot >= 0;
        public string Label => IsMaterial
            ? $"マテリアル {slot}: {(prefabMaterial != null ? prefabMaterial.name : "なし")} → {(material != null ? material.name : "なし")}"
            : $"{blendShape}: {prefabValue:0.##} → {value:0.##}";
    }

    /// <summary>
    /// 状態の Module(部分の BlendShape・マテリアルの値を書き込む子 Module)を扱う。
    /// 有効な scene では値を書き込み、無効な scene では(AVMP が書き込んだ所だけ)Prefab の値に戻す。
    /// </summary>
    public static class AvmpPartStates
    {
        /// <summary>親の元の Prefab の中の、同じ部分(戻す値の元)。</summary>
        public static Transform PrefabPart(AvatarModule child)
        {
            var src = child.parent == null ? null : child.parent.prefab != null ? child.parent.prefab : child.parent.avatarPrefab;
            return src == null || string.IsNullOrEmpty(child.partPath) ? null : src.transform.Find(child.partPath);
        }

        /// <summary>
        /// 部分 go に、状態の Module の値を書き込む(on)か、Prefab の値に戻す(!on。AVMP が書き込んだ印のある時だけ)。
        /// undo なら Undo に記録する(ビルドでは記録しない)。値を変えたら true。
        /// </summary>
        public static bool Apply(GameObject go, AvatarModule child, bool on, bool undo)
        {
            var mark = go.GetComponents<AvmpAppliedState>().FirstOrDefault(a => a.module == child);
            if (!on && mark == null) return false;
            var renderer = go.GetComponent<Renderer>();
            var smr = renderer as SkinnedMeshRenderer;
            var prefabPart = PrefabPart(child);
            var prefabRenderer = prefabPart != null ? prefabPart.GetComponent<Renderer>() : null;
            var prefabSmr = prefabRenderer as SkinnedMeshRenderer;
            var changed = false;

            if (renderer != null)
            {
                if (undo) Undo.RecordObject(renderer, on ? "AVMP: 状態を書き込む" : "AVMP: 状態を戻す");
                if (smr != null && smr.sharedMesh != null)
                {
                    foreach (var b in child.blendShapes)
                    {
                        var i = smr.sharedMesh.GetBlendShapeIndex(b.name);
                        if (i < 0) continue;
                        var pi = prefabSmr != null && prefabSmr.sharedMesh != null ? prefabSmr.sharedMesh.GetBlendShapeIndex(b.name) : -1;
                        var target = on ? b.value : pi >= 0 ? prefabSmr.GetBlendShapeWeight(pi) : 0f;
                        if (Mathf.Approximately(smr.GetBlendShapeWeight(i), target)) continue;
                        smr.SetBlendShapeWeight(i, target);
                        changed = true;
                    }
                }
                var mats = renderer.sharedMaterials;
                var matsChanged = false;
                foreach (var m in child.materials)
                {
                    if (m.index < 0 || m.index >= mats.Length) continue;
                    var target = on ? m.material
                        : prefabRenderer != null && m.index < prefabRenderer.sharedMaterials.Length ? prefabRenderer.sharedMaterials[m.index] : mats[m.index];
                    if (mats[m.index] == target) continue;
                    mats[m.index] = target;
                    matsChanged = true;
                }
                if (matsChanged)
                {
                    renderer.sharedMaterials = mats;
                    changed = true;
                }
            }

            if (on && mark == null)
            {
                var added = undo ? Undo.AddComponent<AvmpAppliedState>(go) : go.AddComponent<AvmpAppliedState>();
                added.module = child;
            }
            else if (!on && mark != null)
            {
                if (undo) Undo.DestroyObjectImmediate(mark);
                else Object.DestroyImmediate(mark);
            }
            return changed;
        }

        /// <summary>
        /// 状態の Module で、このアバター(の中)に書き込んでいないもの。履歴では「隠した部分」と同じに扱う
        /// (書き込んでいる物だけが「scene にある」)。
        /// </summary>
        public static List<AvatarModule> NotApplied(AvatarFamily family, GameObject avatar)
        {
            var applied = new HashSet<AvatarModule>(avatar.GetComponentsInChildren<AvmpAppliedState>(true).Select(a => a.module).Where(m => m != null));
            return family.AllModules().Where(m => m != null && m.IsState && !applied.Contains(m)).Distinct().ToList();
        }

        /// <summary>
        /// scene のアバターで、Prefab と違う BlendShape・マテリアル(Module のインスタンスの中は除く)。
        /// 既に状態の Module が同じ値を持っている物は除く。
        /// </summary>
        public static List<AvmpStateDiff> Diff(AvatarFamily family, AvatarModule parent, GameObject avatar)
        {
            var list = new List<AvmpStateDiff>();
            var prefab = parent != null ? parent.avatarPrefab : null;
            if (avatar == null || prefab == null) return list;
            var states = family.Children(parent).Where(c => c.IsState).ToList();
            foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponentInParent<AvmpModuleInstance>(true) != null) continue;
                var path = AnimationUtility.CalculateTransformPath(r.transform, avatar.transform);
                var pt = prefab.transform.Find(path);
                var pr = pt != null ? pt.GetComponent<Renderer>() : null;
                if (pr == null || pr.GetType() != r.GetType()) continue;
                var state = states.FirstOrDefault(s => s.partPath == path);

                if (r is SkinnedMeshRenderer smr && pr is SkinnedMeshRenderer psmr && smr.sharedMesh != null && psmr.sharedMesh != null)
                {
                    for (var i = 0; i < smr.sharedMesh.blendShapeCount; i++)
                    {
                        var name = smr.sharedMesh.GetBlendShapeName(i);
                        var pi = psmr.sharedMesh.GetBlendShapeIndex(name);
                        var v = smr.GetBlendShapeWeight(i);
                        var pv = pi >= 0 ? psmr.GetBlendShapeWeight(pi) : 0f;
                        if (Mathf.Abs(v - pv) < 0.01f) continue;
                        var stored = state?.blendShapes.FirstOrDefault(b => b.name == name);
                        if (stored != null && Mathf.Abs(stored.value - v) < 0.01f) continue;
                        list.Add(new AvmpStateDiff { path = path, blendShape = name, value = v, prefabValue = pv });
                    }
                }
                var mats = r.sharedMaterials;
                var pmats = pr.sharedMaterials;
                for (var i = 0; i < mats.Length && i < pmats.Length; i++)
                {
                    if (mats[i] == pmats[i]) continue;
                    var stored = state?.materials.FirstOrDefault(m => m.index == i);
                    if (stored != null && stored.material == mats[i]) continue;
                    list.Add(new AvmpStateDiff { path = path, slot = i, material = mats[i], prefabMaterial = pmats[i] });
                }
            }
            return list;
        }

        /// <summary>
        /// 選んだ値を、部分ごとの状態の Module に入れる(無ければ作る。親と同じ所で有効にする)。入れた Module を返す。
        /// </summary>
        public static List<AvatarModule> Store(AvatarFamily family, AvatarModule parent, IEnumerable<AvmpStateDiff> diffs)
        {
            var result = new List<AvatarModule>();
            foreach (var g in diffs.GroupBy(d => d.path))
            {
                var m = family.Children(parent).FirstOrDefault(c => c.IsState && c.partPath == g.Key);
                if (m == null)
                {
                    m = AvmpEdit.CreateModule(family, $"{parent.name}_{g.Key.Split('/').Last()}", parent, x =>
                    {
                        x.parent = parent;
                        x.partPath = g.Key;
                        x.stateOnly = true;
                    });
                    if (family.commonModules.Contains(parent)) AvmpEdit.AddCommonModule(family, m);
                    foreach (var v in family.variants.Where(v => v.modules.Contains(parent))) AvmpEdit.AddVariantModule(family, v, m);
                }
                Undo.RecordObject(m, "AVMP: 状態を全 scene に反映");
                foreach (var d in g)
                {
                    if (d.IsMaterial)
                    {
                        m.materials.RemoveAll(x => x.index == d.slot);
                        m.materials.Add(new AvmpMaterialSlot { index = d.slot, material = d.material });
                    }
                    else
                    {
                        m.blendShapes.RemoveAll(x => x.name == d.blendShape);
                        m.blendShapes.Add(new AvmpBlendShapeValue { name = d.blendShape, value = d.value });
                    }
                }
                m.materials.Sort((a, b) => a.index.CompareTo(b.index));
                EditorUtility.SetDirty(m);
                // 次の部分の Module を作る前に書き出す(理由は AvmpEdit.CreateModule)
                AssetDatabase.SaveAssetIfDirty(m);
                result.Add(m);
            }
            AssetDatabase.SaveAssets();
            return result;
        }
    }
}
