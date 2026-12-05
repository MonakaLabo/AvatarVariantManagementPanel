using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>ロールバックで、scene 1 つに何をするか(確認に出す)。</summary>
    public class AvmpRollbackPreview
    {
        public AvmpVariant variant;
        public string scenePath;
        /// <summary>戻す先の、この scene の状態(その時点までの最後の操作)。</summary>
        public AvmpSceneOps target;
        public readonly List<AvatarModule> add = new List<AvatarModule>();
        public readonly List<AvatarModule> remove = new List<AvatarModule>();
        /// <summary>置いたままで、変更(位置など)だけを戻す Module。</summary>
        public readonly List<AvatarModule> restore = new List<AvatarModule>();
        /// <summary>戻さない理由(その時点ではまだ生成していない、など)。空なら戻す。</summary>
        public string problem;
    }

    /// <summary>scene のバックアップ(zip)の情報。zip の中に avmp_backup.json として入れる。</summary>
    [Serializable]
    public class AvmpBackupInfo
    {
        public string familyGuid;
        public string variantId;
        public string scenePath;
        public string sceneFile;
        public string at;
        /// <summary>バックアップしたときの、履歴の最後の件の番号(戻すときに、その scene の入れ外しの設定もこの件に戻す)。</summary>
        public int historyIndex = -1;

        [NonSerialized] public string zipPath;
    }

    /// <summary>
    /// 編集用 scene のロールバック(履歴の、ある時点の状態に戻す)と、scene のバックアップ(zip)。
    /// 戻すのは: 入れ外しの設定、Module のインスタンス(置く・取り除く・変更)。
    /// 戻さないのは: Module の中身(Prefab 本体・FX・メニュー)、Module ではない物への手作業。
    /// </summary>
    public static class AvmpRollback
    {
        const string InfoEntry = "avmp_backup.json";

        public static string BackupFolder => $"{AvmpEditSceneGenerator.Folder}/backup";

        /// <summary>index の件の時点に戻すと、何が起きるかを調べる(何も変えない)。</summary>
        public static List<AvmpRollbackPreview> Preview(AvatarFamily family, int index)
        {
            var list = new List<AvmpRollbackPreview>();
            if (family.history == null || index < 0 || index >= family.history.entries.Count) return list;
            foreach (var v in family.variants.Where(v => v.HasEditScene))
            {
                var p = new AvmpRollbackPreview { variant = v, scenePath = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null };
                list.Add(p);
                p.target = OpsAt(family, v, index);
                if (string.IsNullOrEmpty(p.scenePath))
                {
                    p.problem = "編集用 scene が見つかりません";
                    continue;
                }
                if (p.target == null)
                {
                    p.problem = "この時点ではまだ生成していません(変更しません)";
                    continue;
                }
                var now = Modules(AvmpEditSceneGenerator.LastOps(family, v));
                var then = Modules(p.target);
                p.add.AddRange(then.Where(m => !now.Contains(m)));
                p.remove.AddRange(now.Where(m => !then.Contains(m)));
                p.restore.AddRange(then.Where(now.Contains));
            }
            return list;
        }

        /// <summary>index の件までで、この scene の最後の操作。</summary>
        public static AvmpSceneOps OpsAt(AvatarFamily family, AvmpVariant v, int index)
        {
            for (var i = Math.Min(index, family.history.entries.Count - 1); i >= 0; i--)
            {
                var ops = family.history.entries[i].scenes.FirstOrDefault(s => s.variantId == v.id);
                if (ops != null) return ops;
            }
            return null;
        }

        static List<AvatarModule> Modules(AvmpSceneOps ops) =>
            ops == null ? new List<AvatarModule>() : ops.instances.Select(r => r.module).Where(m => m != null).Distinct().ToList();

        /// <summary>
        /// index の件の時点に戻す。backup なら、変える scene を先に zip にする。
        /// 開いている scene に保存していない変更があるときは、呼ぶ前に保存を確認しておくこと。
        /// </summary>
        public static AvmpGenerateReport Run(AvatarFamily family, int index, bool backup)
        {
            var report = new AvmpGenerateReport();
            var source = family.history != null && index >= 0 && index < family.history.entries.Count ? family.history.entries[index] : null;
            if (source == null)
            {
                report.errors.Add("ロールバック先の履歴が見つかりません");
                return report;
            }
            var previews = Preview(family, index);
            var entry = new AvmpHistoryEntry { at = AvmpInstanceRecorder.Now(), kind = AvmpHistoryKind.Rollback };

            if (backup)
            {
                var stamp = AvmpInstanceRecorder.FileStamp(DateTime.Now);
                foreach (var p in previews.Where(p => string.IsNullOrEmpty(p.problem)))
                {
                    try
                    {
                        report.scenes.Add(($"バックアップ: {Label(p.variant)}", new List<string> { Backup(family, p.variant, stamp) }));
                    }
                    catch (Exception e)
                    {
                        report.errors.Add($"{Label(p.variant)}: バックアップできませんでした({e.Message})。ロールバックを中止しました。");
                        return report;
                    }
                }
            }

            AvmpSettingsSnapshotUtil.Restore(family, source.settings, "AVMP: ロールバック");

            foreach (var p in previews)
            {
                var v = p.variant;
                if (!string.IsNullOrEmpty(p.problem))
                {
                    report.scenes.Add(($"{Label(v)}", new List<string> { p.problem }));
                    continue;
                }
                WithScene(p.scenePath, scene =>
                {
                    var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                    if (avatar == null)
                    {
                        report.errors.Add($"{Label(v)}: {p.scenePath} にアバターが見つかりません");
                        return;
                    }
                    var messages = new List<string>();
                    var ops = Apply(family, v, avatar.gameObject, p.target, messages);
                    EditorSceneManager.SaveScene(scene);
                    v.generatedAt = entry.at;
                    entry.scenes.Add(ops);
                    var lines = new List<string> { AvmpEditSceneGenerator.Describe(ops) };
                    lines.AddRange(messages);
                    report.scenes.Add(($"{Label(v)}({p.scenePath})", lines));
                }, report.errors, Label(v));
            }

            entry.settings = AvmpSettingsSnapshotUtil.Capture(family);
            entry.summary = $"{source.at} の状態にロールバックした" + (entry.scenes.Count > 0 ? ": " + AvmpEditSceneGenerator.Summary(family, entry) : "");
            AvmpEditSceneGenerator.EnsureHistory(family).entries.Add(entry);
            EditorUtility.SetDirty(family.history);
            report.entry = entry;
            EditorUtility.SetDirty(family);
            AssetDatabase.SaveAssets();
            AvmpOriginalSceneWarning.Invalidate();
            return report;
        }

        /// <summary>アバターの Module のインスタンスを target の状態にする。</summary>
        static AvmpSceneOps Apply(AvatarFamily family, AvmpVariant v, GameObject avatar, AvmpSceneOps target, List<string> messages)
        {
            var root = avatar.transform;
            var ops = new AvmpSceneOps { variantId = v.id, scenePath = avatar.scene.path };
            var records = new Dictionary<AvatarModule, AvmpInstanceRecord>();
            foreach (var r in target.instances)
            {
                if (r.module == null)
                {
                    messages.Add($"{AvmpEditSceneGenerator.ModuleName(r)}: Module が削除されているので配置できません");
                    continue;
                }
                if (!records.ContainsKey(r.module)) records[r.module] = r;
            }

            var done = new HashSet<AvatarModule>();
            foreach (var inst in AvmpSceneSync.Instances(avatar))
            {
                if (inst.module != null && records.TryGetValue(inst.module, out var record) && done.Add(inst.module))
                {
                    // 置いたまま、場所と変更を戻す
                    var parent = string.IsNullOrEmpty(record.parentPath) ? root : root.Find(record.parentPath);
                    if (parent == null) messages.Add($"{inst.module.name}: 配置場所 {record.parentPath} が見つからないので、場所は変更しませんでした。");
                    else if (inst.transform.parent != parent) inst.transform.SetParent(parent, false);
                    foreach (var f in AvmpInstanceRecorder.Apply(record, inst.gameObject, root, true))
                    {
                        messages.Add($"{inst.module.name}: ロールバックできなかった変更 — {f}");
                    }
                    if (record.siblingIndex >= 0) inst.transform.SetSiblingIndex(Mathf.Min(record.siblingIndex, inst.transform.parent.childCount - 1));
                    continue;
                }
                if (inst.module != null && done.Contains(inst.module))
                {
                    messages.Add($"{inst.module.name} のインスタンスが 2 つ以上あります({AvmpInstanceRecorder.PathFrom(root, inst.transform)})。片方を削除してください。");
                    continue;
                }
                // その時点にはなかった → 記録して取り除く
                var removed = AvmpInstanceRecorder.Capture(inst.gameObject, root);
                ops.removed.Add(removed);
                if (inst.module != null) AvmpInstanceRecorder.StoreRemoved(v, removed);
                Undo.DestroyObjectImmediate(inst.gameObject);
            }

            foreach (var pair in records.Where(x => !done.Contains(x.Key)))
            {
                if (pair.Key.prefab == null)
                {
                    messages.Add($"{pair.Key.name}: Prefab が無い為、配置できません");
                    continue;
                }
                AvmpInstanceRecorder.TakeRemoved(v, pair.Key);
                var go = AvmpSceneSync.Place(pair.Key, root, pair.Value, messages);
                ops.placed.Add(AvmpInstanceRecorder.Capture(go, root));
            }

            foreach (var inst in AvmpSceneSync.Instances(avatar))
            {
                ops.instances.Add(AvmpInstanceRecorder.Capture(inst.gameObject, root));
            }
            var previous = AvmpEditSceneGenerator.LastOps(family, v);
            ops.nonModulePaths = AvmpSceneSync.NonModulePaths(avatar);
            if (previous != null)
            {
                ops.nonModuleAdded = ops.nonModulePaths.Except(previous.nonModulePaths).ToList();
                ops.nonModuleRemoved = previous.nonModulePaths.Except(ops.nonModulePaths).ToList();
            }
            return ops;
        }

        // ======================= バックアップ =======================

        /// <summary>編集用 scene を zip にして backup/{scene 名}_{reason}_{日時}.zip に置く。置いたパスを返す。</summary>
        public static string Backup(AvatarFamily family, AvmpVariant v, string stamp, string reason = "rollback")
        {
            var scenePath = AssetDatabase.GetAssetPath(v.sceneHint);
            if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath)) throw new FileNotFoundException("編集用 scene が見つかりません", scenePath);
            Directory.CreateDirectory(BackupFolder);
            var name = Path.GetFileNameWithoutExtension(scenePath);
            var zipPath = $"{BackupFolder}/{name}_{reason}_{stamp}.zip";
            for (var i = 2; File.Exists(zipPath); i++) zipPath = $"{BackupFolder}/{name}_{reason}_{stamp}_{i}.zip";

            var info = new AvmpBackupInfo
            {
                familyGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(family)),
                variantId = v.id,
                scenePath = scenePath,
                sceneFile = Path.GetFileName(scenePath),
                at = AvmpInstanceRecorder.Now(),
                historyIndex = family.history != null ? family.history.entries.Count - 1 : -1,
            };
            using (var fs = new FileStream(zipPath, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                AddFile(zip, scenePath, info.sceneFile);
                using (var w = new StreamWriter(zip.CreateEntry(InfoEntry).Open()))
                {
                    w.Write(JsonUtility.ToJson(info, true));
                }
            }
            AssetDatabase.ImportAsset(zipPath);
            return zipPath;
        }

        static void AddFile(ZipArchive zip, string file, string entryName)
        {
            using (var src = File.OpenRead(file))
            using (var dst = zip.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal).Open())
            {
                src.CopyTo(dst);
            }
        }

        /// <summary>この Family のバックアップ(新しい順)。</summary>
        public static List<AvmpBackupInfo> Backups(AvatarFamily family)
        {
            var list = new List<AvmpBackupInfo>();
            if (!Directory.Exists(BackupFolder)) return list;
            var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(family));
            foreach (var path in Directory.GetFiles(BackupFolder, "*.zip"))
            {
                var info = ReadInfo(path.Replace('\\', '/'));
                if (info != null && info.familyGuid == guid) list.Add(info);
            }
            return list.OrderByDescending(i => i.at).ToList();
        }

        static ZipArchive OpenZip(string path) => new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read);

        static AvmpBackupInfo ReadInfo(string zipPath)
        {
            try
            {
                using (var zip = OpenZip(zipPath))
                {
                    var e = zip.GetEntry(InfoEntry);
                    if (e == null) return null;
                    using (var r = new StreamReader(e.Open()))
                    {
                        var info = JsonUtility.FromJson<AvmpBackupInfo>(r.ReadToEnd());
                        info.zipPath = zipPath;
                        return info;
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// バックアップの zip で編集用 scene を戻す。その scene の入れ外しの設定も、バックアップしたときの履歴の件に戻す。
        /// 開いている scene に保存していない変更があるときは、呼ぶ前に保存を確認しておくこと。
        /// backup が true なら、上書きする前に今の scene をバックアップする(失敗したら何もしない)。
        /// </summary>
        public static AvmpGenerateReport RestoreBackup(AvatarFamily family, AvmpBackupInfo info, bool backup = false)
        {
            var report = new AvmpGenerateReport();
            var v = family.FindVariant(info.variantId);
            if (v == null)
            {
                report.errors.Add($"scene「{info.variantId}」が Family にありません");
                return report;
            }
            var scenePath = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : info.scenePath;
            if (string.IsNullOrEmpty(scenePath))
            {
                report.errors.Add($"{Label(v)}: ロールバック先の scene が不明です");
                return report;
            }

            if (backup)
            {
                try
                {
                    report.scenes.Add(($"バックアップ: {Label(v)}", new List<string> { Backup(family, v, AvmpInstanceRecorder.FileStamp(DateTime.Now), "restore") }));
                }
                catch (Exception e)
                {
                    report.errors.Add($"{Label(v)}: バックアップできませんでした({e.Message})。復元を中止しました。");
                    return report;
                }
            }

            byte[] bytes;
            using (var zip = OpenZip(info.zipPath))
            {
                var e = zip.GetEntry(info.sceneFile);
                if (e == null)
                {
                    report.errors.Add($"{Path.GetFileName(info.zipPath)} に scene が入っていません");
                    return report;
                }
                using (var s = e.Open())
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    bytes = ms.ToArray();
                }
            }

            // 開いていたら、いったん閉じて書き換え、開き直す
            var loaded = SceneManager.GetSceneByPath(scenePath).isLoaded;
            var setup = loaded ? EditorSceneManager.GetSceneManagerSetup() : null;
            if (loaded) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.WriteAllBytes(scenePath, bytes);
            AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
            if (setup != null) EditorSceneManager.RestoreSceneManagerSetup(setup);

            // その scene の入れ外しの設定を戻す
            if (family.history != null && info.historyIndex >= 0 && info.historyIndex < family.history.entries.Count)
            {
                var vs = family.history.entries[info.historyIndex].settings.variants.FirstOrDefault(x => x.variantId == v.id);
                if (vs != null)
                {
                    Undo.RecordObject(family, "AVMP: バックアップから戻す");
                    v.modules = vs.modules.ToList();
                    v.excludedCommon = vs.excludedCommon.ToList();
                    v.parameterOverrides = vs.parameterOverrides.Select(o => JsonUtility.FromJson<AvmpParameterOverride>(JsonUtility.ToJson(o))).ToList();
                    foreach (var m in v.modules.Where(m => m != null && !family.modules.Contains(m))) family.modules.Add(m);
                }
            }

            // 今の scene の状態を履歴に残す(次の再生成の基準にする)
            var entry = new AvmpHistoryEntry { at = AvmpInstanceRecorder.Now(), kind = AvmpHistoryKind.Rollback };
            WithScene(scenePath, scene =>
            {
                var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                if (avatar == null)
                {
                    report.errors.Add($"{Label(v)}: ロールバックした scene にアバターが見つかりません");
                    return;
                }
                var ops = new AvmpSceneOps { variantId = v.id, scenePath = scenePath };
                foreach (var inst in AvmpSceneSync.Instances(avatar.gameObject))
                {
                    ops.instances.Add(AvmpInstanceRecorder.Capture(inst.gameObject, avatar.transform));
                }
                ops.nonModulePaths = AvmpSceneSync.NonModulePaths(avatar.gameObject);
                entry.scenes.Add(ops);
            }, report.errors, Label(v));

            v.generatedAt = entry.at;
            entry.settings = AvmpSettingsSnapshotUtil.Capture(family);
            entry.summary = $"{Label(v)}: バックアップ {Path.GetFileName(info.zipPath)} から復元した";
            AvmpEditSceneGenerator.EnsureHistory(family).entries.Add(entry);
            EditorUtility.SetDirty(family.history);
            EditorUtility.SetDirty(family);
            AssetDatabase.SaveAssets();
            report.entry = entry;
            report.scenes.Add(($"{Label(v)}({scenePath})", new List<string> { $"{Path.GetFileName(info.zipPath)} の内容を復元しました" }));
            return report;
        }

        // ======================= 共通 =======================

        /// <summary>scene を開いて(開いていなければ)action を呼ぶ。こちらで開いた scene は閉じる。</summary>
        static void WithScene(string path, Action<Scene> action, List<string> errors, string label)
        {
            var scene = SceneManager.GetSceneByPath(path);
            var opened = false;
            try
            {
                if (!scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened = true;
                }
                action(scene);
            }
            catch (Exception e)
            {
                errors.Add($"{label}: {e.Message}");
            }
            finally
            {
                if (opened && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
    }
}
