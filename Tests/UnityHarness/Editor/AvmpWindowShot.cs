using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MonakaLabo.AVMP;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Temp/avmp_shot を作ると、AVMP ウィンドウを別に開いて画像(Temp/avmp_shots/*.png)に保存する。見た目の確認用。
/// 中身: 1行目 Family のパス、2行目以降 "名前,幅,高さ,(空),(空),variantId,(空),詳細(Module/Common/Scene),Module名,検索文字,並べ替え"
/// どこかの列に "crop=x:y:幅:高さ" を足すと、その部分だけを切り抜いて保存する(位置は point)
/// </summary>
[InitializeOnLoad]
static class AvmpWindowShot
{
    const string Trigger = "Temp/avmp_shot";
    const string OutDir = "Temp/avmp_shots";
    static double _next;
    static readonly Queue<Action> Steps = new Queue<Action>();
    static double _stepAt;

    static AvmpWindowShot()
    {
        EditorApplication.update += () =>
        {
            var now = EditorApplication.timeSinceStartup;
            if (Steps.Count > 0)
            {
                if (now < _stepAt) return;
                _stepAt = now + 0.6;
                try { Steps.Dequeue()(); }
                catch (Exception e) { File.AppendAllText($"{OutDir}/log.txt", "EXCEPTION " + e + "\n"); }
                return;
            }
            if (now < _next || EditorApplication.isCompiling) return;
            _next = now + 1.0;
            if (!File.Exists(Trigger)) return;
            var lines = File.ReadAllLines(Trigger).Where(l => l.Trim().Length > 0).ToArray();
            File.Delete(Trigger);
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
            var family = AssetDatabase.LoadAssetAtPath<AvatarFamily>(lines[0].Trim());
            if (family == null)
            {
                File.WriteAllText($"{OutDir}/log.txt", "family not found\n");
                return;
            }
            if (lines.Length > 1 && lines[1].Trim() == "existing")
            {
                var i = 0;
                foreach (var ew in Resources.FindObjectsOfTypeAll<AvmpWindow>())
                {
                    var n = i++;
                    var parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ew);
                    if (parent == null || ew.titleContent.text == "AVMP shot")
                    {
                        // 撮影用に開いて閉じ損ねたもの
                        File.AppendAllText($"{OutDir}/log.txt", $"existing{n}: leftover shot window removed\n");
                        UnityEngine.Object.DestroyImmediate(ew);
                        continue;
                    }
                    File.AppendAllText($"{OutDir}/log.txt", $"existing{n}: pos={ew.position} docked={ew.docked} minSize={ew.minSize} host={parent?.GetType().Name} ppp={EditorGUIUtility.pixelsPerPoint}\n");
                    Steps.Enqueue(() => File.WriteAllBytes($"{OutDir}/existing{n}.png", Grab(ew, ew.position).EncodeToPNG()));
                }
            }
            else foreach (var line in lines.Skip(1)) Plan(family, line.Split(','));
            Steps.Enqueue(() => File.AppendAllText($"{OutDir}/log.txt", "DONE\n"));
        };
    }

    /// <summary>画像の名前 → 切り抜く範囲("crop=" の後ろ)</summary>
    static readonly Dictionary<string, string> Crops = new Dictionary<string, string>();

    static void Plan(AvatarFamily family, string[] a)
    {
        // "crop=…" はどの列に書いてもよい(他の列の位置をずらさないよう、先に取り除く)
        var crop = a.FirstOrDefault(c => c.StartsWith("crop="));
        Crops[a[0]] = crop?.Substring(5);
        a = a.Where(c => !c.StartsWith("crop=")).ToArray();
        // 4列目が "Generate" なら、編集用 scene の生成ウィザード(確認の画面)を撮る
        if (a.Length > 3 && a[3] == "Generate")
        {
            PlanGenerate(family, a);
            return;
        }
        // 4列目が "Export" / "Upload" なら、書き出し・一括アップロードのウィザードを撮る(5列目: ステップ、6列目: Module 名)
        if (a.Length > 3 && (a[3] == "Export" || a[3] == "Upload" || a[3] == "AvatarParts" || a[3] == "NewScene" || a[3] == "PartState" || a[3] == "OutfitMenu" || a[3] == "FromScene"))
        {
            PlanShare(family, a);
            return;
        }
        // 4列目が "History" なら履歴のウィンドウを撮る(5列目: 開く件の番号)
        if (a.Length > 3 && a[3] == "History")
        {
            PlanHistory(family, a);
            return;
        }
        AvmpWindow w = null;
        var name = a[0];
        Steps.Enqueue(() =>
        {
            w = ScriptableObject.CreateInstance<AvmpWindow>();
            w.titleContent = new GUIContent("AVMP shot");
            w.family = family;
            // 4・5・7列目は旧タブ用(使わない。列の位置を保つため残す)
            w.selectedVariantId = a.Length > 5 && a[5].Length > 0 ? a[5] : null;
            w.commonSelected = w.selectedVariantId == null;
            // 8列目: 詳細画面(Module / Common / Scene)、9列目: 詳細を出す Module の名前
            if (a.Length > 7 && a[7].Length > 0)
            {
                w.detail = (AvmpWindow.DetailKind)Enum.Parse(typeof(AvmpWindow.DetailKind), a[7]);
                w.detailOnly = true;
            }
            if (a.Length > 8) w.detailModule = family.AllModules().FirstOrDefault(m => m.name == a[8]);
            // 10列目: カードの検索文字、11列目: 並べ替え
            if (a.Length > 9) w.cardQuery.search = a[9];
            if (a.Length > 10 && a[10].Length > 0) w.cardQuery.sort = (AvmpCardSort)Enum.Parse(typeof(AvmpCardSort), a[10]);
            // 13列目: ドラッグしているものとして扱う Prefab のパス(ドロップ先を撮る)
            AvmpWindow.ShotDraggedPrefabs = a.Length > 12 && a[12].Length > 0 ? new List<GameObject> { AssetDatabase.LoadAssetAtPath<GameObject>(a[12]) } : null;
            // 12列目: 子 Module を開く親の Module の名前(; 区切り)
            if (a.Length > 11) foreach (var pn in a[11].Split(';').Where(x => x.Length > 0))
            {
                var pm = family.AllModules().FirstOrDefault(m => m.name == pn);
                if (pm != null) w.partsOpen.Add(pm);
            }
            // 14列目: "menu" なら詳細の「Menu の並び」までスクロールする
            if (a.Length > 13 && a[13] == "menu") w.scrollToMenuOrder = true;
            w.minSize = new Vector2(100, 100);
            w.Show();
            w.position = new Rect(60, 60, float.Parse(a[1]), float.Parse(a[2]));
            w.Repaint();
        });
        Steps.Enqueue(() => w.Repaint());
        Steps.Enqueue(() => w.Repaint());
        Steps.Enqueue(() => w.Repaint());
        Steps.Enqueue(() =>
        {
            var pos = w.position;
            var tex = Grab(w, pos);
            Save(name, tex, a);
            UnityEngine.Object.DestroyImmediate(tex);
            File.AppendAllText($"{OutDir}/log.txt", $"{name}: {pos}\n");
            try { w.Close(); }
            catch { UnityEngine.Object.DestroyImmediate(w); }
            AvmpWindow.ShotDraggedPrefabs = null;
        });
    }

    static void PlanShare(AvatarFamily family, string[] a)
    {
        EditorWindow g = null;
        var name = a[0];
        Steps.Enqueue(() =>
        {
            if (a[3] == "NewScene")
            {
                // 5列目: scene の名前
                var ns = MonakaLabo.AVMP.Editor.EditScene.AvmpNewSceneWindow.Open(family);
                if (a.Length > 4) ns.sceneName = a[4];
                g = ns;
            }
            else if (a[3] == "AvatarParts")
            {
                // 5列目: アバターの Prefab のパス、6列目: チェックを付ける部分(; 区切り)
                // 7列目: 部分を足す親の Module の名前(衣装の Module なら、その Prefab の部分を選ぶ)
                var apParent = a.Length > 6 && a[6].Length > 0 ? family.AllModules().FirstOrDefault(m => m.name == a[6]) : null;
                var ap = MonakaLabo.AVMP.Editor.Windows.AvmpAvatarPartsWindow.Open(family, apParent);
                if (a.Length > 4 && a[4].Length > 0) ap.avatarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(a[4]);
                if (ap.avatarPrefab != null && ap.moduleName.Length == 0) ap.moduleName = ap.avatarPrefab.name;
                if (a.Length > 5) foreach (var part in a[5].Split(';').Where(x => x.Length > 0)) ap.selected.Add(part);
                g = ap;
            }
            else if (a[3] == "OutfitMenu")
            {
                // 5列目: ステップ、6列目: Module の名前、7列目: scene の名前(編集用 scene を開いておく)
                var om = family.AllModules().FirstOrDefault(m => m.name == a[5]);
                var ov = family.variants.FirstOrDefault(v => v.displayName == a[6] || v.id == a[6]);
                var ow = MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Open(family, om, ov);
                if (a[4].Length > 0) ow.step = (MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step)Enum.Parse(typeof(MonakaLabo.AVMP.Editor.Toggles.AvmpOutfitMenuWindow.Step), a[4]);
                // 8列目: 排他の組(部分=組 を ; 区切り)
                if (a.Length > 7) foreach (var pg in a[7].Split(';').Where(x => x.Contains("="))) ow.SetDraftGroup(pg.Split('=')[0], pg.Split('=')[1]);
                // 9列目: 一緒に出し入れ(部分=まとめ先 を ; 区切り)
                if (a.Length > 8) foreach (var pl in a[8].Split(';').Where(x => x.Contains("="))) ow.SetDraftLink(pl.Split('=')[0], pl.Split('=')[1]);
                // 10列目: 選ぶ部分・グループ
                if (a.Length > 9 && a[9].Length > 0) ow.SelectDraft(a[9]);
                // 11列目: compact か full、12列目: カードの中で開くオブジェクトグループ
                if (a.Length > 10) ow.SetDraftView(a[10] != "full", a.Length > 11 ? a[11] : null);
                // 13列目: icons ならアイコンを作る(Assets/AVMPscenes/Icons/)
                if (a.Length > 12 && a[12] == "icons") ow.MakeIconsForShot();
                g = ow;
            }
            else if (a[3] == "FromScene")
            {
                // 5列目: scene の名前(開く)、6列目: アバターからのパス
                var fv = family.variants.FirstOrDefault(v => v.displayName == a[4] || v.id == a[4]);
                var fpath = AssetDatabase.GetAssetPath(fv.sceneHint);
                var fscene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(fpath);
                if (!fscene.isLoaded) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(fpath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                var fdesc = MonakaLabo.AVMP.Editor.Windows.AvmpBlueprint.FindLoadedAvatar(family, fv);
                // 無ければ、撮影用に空のオブジェクトを置く(scene は保存しない)
                var ft = fdesc.transform.Find(a[5]);
                if (ft == null) { ft = new GameObject(a[5]).transform; ft.SetParent(fdesc.transform, false); }
                g = MonakaLabo.AVMP.Editor.Windows.AvmpModuleFromSceneWindow.Open(ft.gameObject);
                g.Focus();
            }
            else if (a[3] == "PartState")
            {
                // 5列目: アバター本体の Module の名前、6列目: 元にする scene の名前(編集用 scene を開いておく)
                var psParent = family.AllModules().FirstOrDefault(m => m.name == a[4]);
                var psSource = family.variants.FirstOrDefault(v => v.displayName == a[5] || v.id == a[5]);
                g = MonakaLabo.AVMP.Editor.Windows.AvmpPartStateWindow.Open(family, psParent, psSource);
            }
            else if (a[3] == "Export")
            {
                var e = MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Open(family, a.Length > 5 ? family.AllModules().FirstOrDefault(m => m.name == a[5]) : null);
                if (a.Length > 4) e.ShowStep((MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Step)Enum.Parse(typeof(MonakaLabo.AVMP.Editor.Share.AvmpExportWindow.Step), a[4]));
                g = e;
            }
            else
            {
                var u = MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Open(family);
                if (a.Length > 4) u.step = (MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Step)Enum.Parse(typeof(MonakaLabo.AVMP.Editor.Upload.AvmpUploadWindow.Step), a[4]);
                g = u;
            }
            g.position = new Rect(60, 60, float.Parse(a[1]), float.Parse(a[2]));
            g.Repaint();
        });
        Steps.Enqueue(() => { g.Focus(); g.Repaint(); });
        Steps.Enqueue(() =>
        {
            var tex = Grab(g, g.position);
            Save(name, tex, a);
            UnityEngine.Object.DestroyImmediate(tex);
            File.AppendAllText($"{OutDir}/log.txt", $"{name}: {g.position}\n");
            g.Close();
        });
    }

    static void PlanGenerate(AvatarFamily family, string[] a)
    {
        MonakaLabo.AVMP.Editor.EditScene.AvmpGenerateWindow g = null;
        var name = a[0];
        Steps.Enqueue(() =>
        {
            g = MonakaLabo.AVMP.Editor.EditScene.AvmpGenerateWindow.Open(family);
            g.position = new Rect(60, 60, float.Parse(a[1]), float.Parse(a[2]));
            g.Repaint();
        });
        Steps.Enqueue(() => g.Repaint());
        Steps.Enqueue(() =>
        {
            var tex = Grab(g, g.position);
            Save(name, tex, a);
            UnityEngine.Object.DestroyImmediate(tex);
            File.AppendAllText($"{OutDir}/log.txt", $"{name}: {g.position}\n");
            g.Close();
        });
    }

    static void PlanHistory(AvatarFamily family, string[] a)
    {
        MonakaLabo.AVMP.Editor.EditScene.AvmpHistoryWindow h = null;
        var name = a[0];
        Steps.Enqueue(() =>
        {
            h = MonakaLabo.AVMP.Editor.EditScene.AvmpHistoryWindow.Open(family);
            if (a.Length > 4 && a[4].Length > 0) h.selected = int.Parse(a[4]);
            h.sceneFilter = a.Length > 5 && a[5].Length > 0 ? a[5] : null;
            h.position = new Rect(60, 60, float.Parse(a[1]), float.Parse(a[2]));
            h.Repaint();
        });
        Steps.Enqueue(() => h.Repaint());
        Steps.Enqueue(() =>
        {
            var tex = Grab(h, h.position);
            Save(name, tex, a);
            UnityEngine.Object.DestroyImmediate(tex);
            File.AppendAllText($"{OutDir}/log.txt", $"{name}: {h.position}\n");
            h.Close();
        });
    }

    /// <summary>
    /// 画像を保存する。"crop=x:y:幅:高さ"(ウィンドウ左上からの位置、point)の指定があれば、その部分だけ切り抜く。
    /// </summary>
    static void Save(string name, Texture2D tex, string[] a)
    {
        if (Crops.TryGetValue(name, out var crop) && crop != null)
        {
            var v = crop.Split(':').Select(float.Parse).ToArray();
            var ppp = tex.width / Mathf.Max(1f, float.Parse(a[1]));
            var x = Mathf.RoundToInt(v[0] * ppp);
            var w = Mathf.Min(Mathf.RoundToInt(v[2] * ppp), tex.width - x);
            var h = Mathf.RoundToInt(v[3] * ppp);
            var y = Mathf.Max(0, tex.height - Mathf.RoundToInt(v[1] * ppp) - h);
            h = Mathf.Min(h, tex.height - y);
            var part = new Texture2D(w, h, TextureFormat.RGB24, false);
            part.SetPixels(tex.GetPixels(x, y, w, h));
            part.Apply();
            File.WriteAllBytes($"{OutDir}/{name}.png", part.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(part);
            return;
        }
        File.WriteAllBytes($"{OutDir}/{name}.png", tex.EncodeToPNG());
    }

    static Texture2D Grab(EditorWindow w, Rect pos)
    {
        // 画面から読む(ウィンドウが前面にあること)
        var ppp = EditorGUIUtility.pixelsPerPoint;
        var width = (int)(pos.width * ppp);
        var height = (int)(pos.height * ppp);
        var parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(w);
        var grab = parent?.GetType().GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (grab != null)
        {
            var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            grab.Invoke(parent, new object[] { rt, new Rect(0, 0, width, height) });
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(width, height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            var px = t.GetPixels32();
            var flipped = new Color32[px.Length];
            for (var y = 0; y < height; y++) Array.Copy(px, y * width, flipped, (height - 1 - y) * width, width);
            // Linear のプロジェクトでは、取り込んだ色が sRGB に変換されて白っぽくなるので戻す
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                var lut = new byte[256];
                for (var i = 0; i < 256; i++) lut[i] = (byte)Mathf.RoundToInt(Mathf.GammaToLinearSpace(i / 255f) * 255f);
                for (var i = 0; i < flipped.Length; i++)
                {
                    var c = flipped[i];
                    flipped[i] = new Color32(lut[c.r], lut[c.g], lut[c.b], c.a);
                }
            }
            t.SetPixels32(flipped);
            t.Apply();
            RenderTexture.active = prev;
            rt.Release();
            return t;
        }
        var colors = UnityEditorInternal.InternalEditorUtility.ReadScreenPixel(pos.position, (int)pos.width, (int)pos.height);
        var tex = new Texture2D((int)pos.width, (int)pos.height, TextureFormat.RGB24, false);
        tex.SetPixels(colors);
        tex.Apply();
        return tex;
    }
}
