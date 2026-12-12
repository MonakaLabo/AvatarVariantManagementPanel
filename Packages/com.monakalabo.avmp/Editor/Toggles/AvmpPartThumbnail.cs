using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Toggles
{
    /// <summary>
    /// 部分(衣装のメッシュ)を撮影した小さな画像。非表示の部分も写す(メッシュを焼いて描く)。
    /// 複数の部分を渡すと、まとめて 1 枚に写す。
    /// </summary>
    public static class AvmpPartThumbnail
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static Material _fallback;

        public static void Clear()
        {
            foreach (var t in Cache.Values) if (t != null) Object.DestroyImmediate(t);
            Cache.Clear();
        }

        public static Texture2D Get(IEnumerable<GameObject> parts, int size = 128)
        {
            var list = parts.Where(p => p != null).Distinct().ToList();
            if (list.Count == 0) return null;
            var key = string.Join(",", list.Select(p => p.GetInstanceID())) + "@" + size;
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;
            tex = Render(list, size);
            Cache[key] = tex;
            return tex;
        }

        static Texture2D Render(List<GameObject> parts, int size)
        {
            var meshes = new List<(Mesh mesh, Matrix4x4 matrix, Material[] materials, bool baked)>();
            foreach (var r in parts.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).Distinct())
            {
                if (r is SkinnedMeshRenderer smr)
                {
                    if (smr.sharedMesh == null) continue;
                    var m = new Mesh();
                    try { smr.BakeMesh(m, true); }
                    catch { Object.DestroyImmediate(m); continue; }
                    meshes.Add((m, Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one), smr.sharedMaterials, true));
                }
                else if (r is MeshRenderer mr)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    meshes.Add((mf.sharedMesh, mr.transform.localToWorldMatrix, mr.sharedMaterials, false));
                }
            }
            if (meshes.Count == 0) return null;

            // 写す範囲: 焼いたメッシュの範囲を合わせる
            Bounds? bounds = null;
            foreach (var (mesh, matrix, _, _) in meshes)
            {
                var b = mesh.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (bounds == null) bounds = new Bounds(corner, Vector3.zero);
                    else { var bb = bounds.Value; bb.Encapsulate(corner); bounds = bb; }
                }
            }

            var pru = new PreviewRenderUtility();
            try
            {
                var cam = pru.camera;
                cam.fieldOfView = 30;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.17f, 0.17f, 0.17f, 1);
                var center = bounds.Value.center;
                var radius = Mathf.Max(bounds.Value.extents.magnitude, 0.01f);
                var dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                // 少し上の正面から(アバターは +Z を向いている)
                var dir = Quaternion.Euler(10, 180, 0) * Vector3.forward;
                cam.transform.position = center - dir * dist;
                cam.transform.rotation = Quaternion.LookRotation(dir);
                cam.nearClipPlane = Mathf.Max(0.001f, dist - radius * 2);
                cam.farClipPlane = dist + radius * 2;
                pru.lights[0].intensity = 1.1f;
                pru.lights[0].transform.rotation = Quaternion.Euler(30, 150, 0);
                pru.lights[1].intensity = 0.7f;
                pru.ambientColor = new Color(0.35f, 0.35f, 0.35f);

                pru.BeginStaticPreview(new Rect(0, 0, size, size));
                foreach (var (mesh, matrix, materials, _) in meshes)
                {
                    for (var i = 0; i < mesh.subMeshCount; i++)
                    {
                        var mat = materials != null && materials.Length > 0 ? materials[Mathf.Min(i, materials.Length - 1)] : null;
                        pru.DrawMesh(mesh, matrix, mat != null ? mat : Fallback(), i);
                    }
                }
                pru.Render(true);
                var tex = pru.EndStaticPreview();
                tex.hideFlags = HideFlags.HideAndDontSave;
                return tex;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[AVMP] 部分の撮影に失敗しました: " + e.Message);
                return null;
            }
            finally
            {
                pru.Cleanup();
                foreach (var (mesh, _, _, baked) in meshes) if (baked) Object.DestroyImmediate(mesh);
            }
        }

        static Material Fallback()
        {
            if (_fallback == null) _fallback = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Diffuse.mat");
            return _fallback;
        }
    }
}
