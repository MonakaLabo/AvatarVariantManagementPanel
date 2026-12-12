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

        /// <summary>
        /// 背景を透明にした Menu のアイコン(黒と白の背景で 2 回撮って、差から透明度を出す)。呼んだ側で破棄する。
        /// </summary>
        public static Texture2D RenderIcon(IEnumerable<GameObject> parts, int size = 256)
        {
            var list = parts.Where(p => p != null).Distinct().ToList();
            if (list.Count == 0) return null;
            // 大きめに撮って、写っている所だけを切り出して縮める(部分が枠いっぱいに写るように)
            var raw = size * 2;
            var black = Render(list, raw, Color.black);
            var white = Render(list, raw, Color.white);
            try
            {
                if (black == null || white == null) return null;
                var b = black.GetPixels();
                var w = white.GetPixels();
                var result = new Color[b.Length];
                for (var i = 0; i < b.Length; i++)
                {
                    var a = Mathf.Clamp01(1 - ((w[i].r - b[i].r) + (w[i].g - b[i].g) + (w[i].b - b[i].b)) / 3f);
                    result[i] = a <= 0.001f ? new Color(0, 0, 0, 0) : new Color(Mathf.Clamp01(b[i].r / a), Mathf.Clamp01(b[i].g / a), Mathf.Clamp01(b[i].b / a), a);
                }
                var full = new Texture2D(raw, raw, TextureFormat.RGBA32, false);
                full.SetPixels(result);
                full.Apply();
                try { return Crop(full, result, raw, size); }
                finally { Object.DestroyImmediate(full); }
            }
            finally
            {
                if (black != null) Object.DestroyImmediate(black);
                if (white != null) Object.DestroyImmediate(white);
            }
        }

        /// <summary>透明でない所を囲む正方形(少し余白を付ける)を切り出して、size × size に縮める。</summary>
        static Texture2D Crop(Texture2D full, Color[] pixels, int raw, int size)
        {
            int minX = raw, minY = raw, maxX = -1, maxY = -1;
            for (var y = 0; y < raw; y++)
            for (var x = 0; x < raw; x++)
            {
                if (pixels[y * raw + x].a < 0.02f) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (maxX < 0) { minX = minY = 0; maxX = maxY = raw - 1; }
            var side = Mathf.Max(maxX - minX, maxY - minY) * 1.12f + 2;
            var cx = (minX + maxX) * 0.5f;
            var cy = (minY + maxY) * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var outPixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = (cx - side * 0.5f + (x + 0.5f) * side / size) / raw;
                var v = (cy - side * 0.5f + (y + 0.5f) * side / size) / raw;
                outPixels[y * size + x] = u < 0 || u > 1 || v < 0 || v > 1 ? new Color(0, 0, 0, 0) : full.GetPixelBilinear(u, v);
            }
            tex.SetPixels(outPixels);
            tex.Apply();
            return tex;
        }

        /// <summary>アイコンを PNG で保存して、Menu のアイコンに向いた設定で読み込む。保存できなければ null。</summary>
        public static Texture2D SaveIcon(IEnumerable<GameObject> parts, string assetPath, int size = 256)
        {
            var tex = RenderIcon(parts, size);
            if (tex == null) return null;
            try
            {
                var full = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? "", assetPath);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full) ?? "");
                System.IO.File.WriteAllBytes(full, tex.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(tex); }
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = size;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Texture2D Render(List<GameObject> parts, int size) => Render(parts, size, new Color(0.17f, 0.17f, 0.17f, 1));

        static Texture2D Render(List<GameObject> parts, int size, Color background)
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
                cam.backgroundColor = background;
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
