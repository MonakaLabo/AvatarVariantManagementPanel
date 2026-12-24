using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MonakaLabo.AVMP.Editor.Integrate;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>生成・再生成で、scene 1 つに何をするか(確認の画面に出す)。</summary>
    public class AvmpGeneratePreview
    {
        public AvmpVariant variant;
        /// <summary>初回の生成(元の scene をコピーする)か。</summary>
        public bool firstTime;
        public string sourcePath;
        public string destPath;
        public readonly List<AvatarModule> add = new List<AvatarModule>();
        public readonly List<AvatarModule> remove = new List<AvatarModule>();
        /// <summary>前回の記録から入れ外しが変わった、Prefab の無い Module(scene には何もしない。アップロード時に反映される)。</summary>
        public readonly List<AvatarModule> withoutPrefab = new List<AvatarModule>();
        /// <summary>生成できない理由(scene が未設定など)。空なら生成できる。</summary>
        public string problem;

        public bool HasChanges => firstTime || add.Count > 0 || remove.Count > 0;
    }

    /// <summary>生成・再生成の結果。</summary>
    /// <summary>再生成の前にバックアップを取るか(記録では戻せない変更があるときに聞く)。</summary>
    public enum AvmpBackupChoice { Backup, Cancel, NoBackup }

    /// <summary>Prefab のインスタンスではない Module を、再生成の前に置き換えるか。</summary>
    public enum AvmpReplaceChoice { Replace, Cancel, Keep }

    public class AvmpGenerateReport
    {
        public AvmpHistoryEntry entry;
        /// <summary>scene ごとの結果(見出し → メッセージ)。</summary>
        public readonly List<(string scene, List<string> lines)> scenes = new List<(string, List<string>)>();
        public readonly List<string> errors = new List<string>();
    }

    /// <summary>
    /// 編集用 scene を生成・再生成する(差分の反映)。
    /// 初回は元の scene を Assets/AVMPscenes/ にコピーし、Family の scene をコピーした方に切り替える。
    /// scene は開いて反映し、保存する。こちらで開いた scene は閉じる。履歴に 1 件残す。
    /// </summary>
    public static class AvmpEditSceneGenerator
    {
        public const string DefaultFolder = "Assets/AVMPscenes";
        /// <summary>編集用 scene と履歴を置くフォルダ(テストのときだけ変える)。</summary>
        public static string Folder = DefaultFolder;
        /// <summary>テスト用: 反映の後、保存の前に呼ぶ(例外を投げて、途中で止まったときを試す)。</summary>
        public static Action<AvmpVariant> FailForTest;

        /// <summary>何をするかを調べる(何も変えない。scene も開かない)。再生成の増減は、前回の記録と今の設定の違いから出す。</summary>
        public static List<AvmpGeneratePreview> Preview(AvatarFamily family)
        {
            var list = new List<AvmpGeneratePreview>();
            foreach (var v in family.variants)
            {
                var p = new AvmpGeneratePreview { variant = v, firstTime = !v.HasEditScene, sourcePath = ScenePath(v) };
                list.Add(p);
                if (p.sourcePath == null)
                {
                    p.problem = "scene が設定されていません";
                    continue;
                }
                p.destPath = p.firstTime ? $"{Folder}/{Path.GetFileName(p.sourcePath)}" : p.sourcePath;
                if (p.firstTime && File.Exists(p.destPath))
                {
                    p.problem = $"{p.destPath} が既に存在します(別の scene と同じ名前です。どちらかの名前を変更してください)";
                    continue;
                }
                var present = p.firstTime ? new List<AvatarModule>() : Present(family, v);
                var wanted = Wanted(family, v);
                p.add.AddRange(wanted.Where(m => !present.Contains(m)));
                p.remove.AddRange(present.Where(m => !wanted.Contains(m)));
                if (!p.firstTime) p.withoutPrefab.AddRange(ToggledWithoutPrefab(family, v));
            }
            return list;
        }

        /// <summary>最後の履歴の設定と比べて、入れ外しが変わった Prefab の無い Module。</summary>
        static IEnumerable<AvatarModule> ToggledWithoutPrefab(AvatarFamily family, AvmpVariant v)
        {
            var last = family.history != null && family.history.entries.Count > 0 ? family.history.entries[family.history.entries.Count - 1].settings : null;
            var vs = last?.variants.FirstOrDefault(x => x.variantId == v.id);
            if (vs == null) return Enumerable.Empty<AvatarModule>();
            var excluded = new HashSet<AvatarModule>(vs.excludedCommon);
            var before = new HashSet<AvatarModule>(last.commonModules.Where(m => m != null && !excluded.Contains(m)).Concat(vs.modules.Where(m => m != null)));
            var now = new HashSet<AvatarModule>(family.ResolveModules(v));
            return now.Where(m => !before.Contains(m)).Concat(before.Where(m => !now.Contains(m))).Where(m => m.prefab == null && !m.IsChild && !m.IsAvatarParts).Distinct().ToList();
        }

        /// <summary>生成済みで、設定と編集用 scene が食い違っているか(左の scene のカードに印を出す)。</summary>
        public static bool NeedsRegenerate(AvatarFamily family, AvmpVariant v)
        {
            if (!v.HasEditScene) return false;
            var present = Present(family, v);
            var wanted = Wanted(family, v);
            if (wanted.Count != present.Count || wanted.Any(m => !present.Contains(m))) return true;
            // Family から除去した子 Module の部分を、まだ隠したままにしている
            var all = new HashSet<AvatarModule>(family.AllModules());
            return LastOps(family, v)?.hiddenParts.Any(m => m != null && !all.Contains(m)) == true;
        }

        /// <summary>
        /// 生成・再生成する。targets を省くと全 scene。
        /// 開いている scene に保存していない変更があるときは、呼ぶ前に保存を確認しておくこと(ここでは聞かない)。
        /// </summary>
        /// <remarks>
        /// askBackup: 再生成で取り除くインスタンスに、記録では戻せない変更(ヒントになるもの)があるときに呼ぶ。
        /// 渡すのは scene と、その変更の説明。null なら聞かずに進める(テスト用)。
        /// askReplace: Module の印は付いているが Prefab のインスタンスではない物があるときに呼ぶ。null なら置き換えない。
        /// </remarks>
        public static AvmpGenerateReport Run(AvatarFamily family, IEnumerable<AvmpVariant> targets = null,
            Func<AvmpVariant, List<string>, AvmpBackupChoice> askBackup = null,
            Func<AvmpVariant, List<AvmpModuleInstance>, AvmpReplaceChoice> askReplace = null)
        {
            var report = new AvmpGenerateReport();
            var stamp = AvmpInstanceRecorder.FileStamp(DateTime.Now);
            var previews = Preview(family).Where(p => targets == null || targets.Contains(p.variant)).ToList();
            var entry = new AvmpHistoryEntry
            {
                at = AvmpInstanceRecorder.Now(),
                kind = previews.All(p => p.firstTime) ? AvmpHistoryKind.Generate : AvmpHistoryKind.Regenerate,
            };
            EnsureFolder(Folder);
            Undo.RecordObject(family, "AVMP: 編集用 scene を生成");

            foreach (var p in previews)
            {
                var v = p.variant;
                var label = string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
                if (!string.IsNullOrEmpty(p.problem))
                {
                    report.errors.Add($"{label}: {p.problem}");
                    continue;
                }

                if (p.firstTime)
                {
                    if (!AssetDatabase.CopyAsset(p.sourcePath, p.destPath))
                    {
                        report.errors.Add($"{label}: {p.sourcePath} を {p.destPath} にコピーできませんでした");
                        continue;
                    }
                }

                var scene = SceneManager.GetSceneByPath(p.destPath);
                var opened = false;
                var undoStart = -1;
                try
                {
                    if (!scene.isLoaded)
                    {
                        scene = EditorSceneManager.OpenScene(p.destPath, OpenSceneMode.Additive);
                        opened = true;
                    }
                    var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                    if (avatar == null)
                    {
                        report.errors.Add($"{label}: {p.destPath} にアバターが見つかりません");
                        continue;
                    }
                    // Module の印は付いているが Prefab のインスタンスではない物
                    var notPrefab = AvmpSceneSync.NotPrefabInstances(avatar.gameObject);
                    var replace = new List<AvmpModuleInstance>();
                    if (notPrefab.Count > 0)
                    {
                        var choice = askReplace != null ? askReplace(v, notPrefab) : AvmpReplaceChoice.Keep;
                        if (choice == AvmpReplaceChoice.Cancel)
                        {
                            report.errors.Add($"{label}: キャンセルしました(scene は変更していません)");
                            continue;
                        }
                        // 取り除く物は置き換えない
                        var removing = AvmpSceneSync.Plan(family, v, avatar.gameObject).toRemove;
                        if (choice == AvmpReplaceChoice.Replace) replace.AddRange(notPrefab.Where(i => AvmpSceneSync.ReplaceProblem(i) == null && !removing.Contains(i)));
                    }
                    string backupPath = null;
                    if (!p.firstTime && askBackup != null)
                    {
                        var lost = UnrecordedChanges(family, v, avatar.gameObject);
                        lost.AddRange(replace.Select(i => $"{i.module.name}: Prefab のインスタンスに置き換えます(値と参照は引き継ぎます)"));
                        if (lost.Count > 0)
                        {
                            var choice = askBackup(v, lost);
                            if (choice == AvmpBackupChoice.Cancel)
                            {
                                report.errors.Add($"{label}: キャンセルしました(scene は変更していません)");
                                continue;
                            }
                            if (choice == AvmpBackupChoice.Backup)
                            {
                                try
                                {
                                    backupPath = AvmpRollback.Backup(family, v, stamp, "regenerate");
                                }
                                catch (Exception e)
                                {
                                    report.errors.Add($"{label}: バックアップできませんでした({e.Message})。この scene の再生成を中止しました。");
                                    continue;
                                }
                            }
                        }
                    }
                    // ここから先で止まったら、この scene と Family への変更を取り消す
                    Undo.IncrementCurrentGroup();
                    undoStart = Undo.GetCurrentGroup();
                    var replaced = new List<string>();
                    foreach (var i in replace)
                    {
                        var label2 = $"{i.name}(Module「{i.module.name}」)";
                        if (AvmpSceneSync.ReplaceWithPrefab(i) != null) replaced.Add(label2);
                    }
                    var kept = AvmpSceneSync.NotPrefabInstances(avatar.gameObject);
                    var result = AvmpSceneSync.Sync(family, v, avatar.gameObject, LastOps(family, v));
                    FailForTest?.Invoke(v);
                    // 元の scene を複製して登録した場合など、別の scene を指したまま(または無い)だと、ビルドがその scene の物にならない
                    AvmpEdit.Bind(avatar.gameObject, family, v);
                    EditorSceneManager.SaveScene(scene);
                    if (p.firstTime)
                    {
                        v.originalScene = v.sceneHint;
                        v.sceneHint = AssetDatabase.LoadAssetAtPath<SceneAsset>(p.destPath);
                    }
                    v.generatedAt = entry.at;
                    entry.scenes.Add(result.ops);

                    var lines = new List<string>();
                    if (p.firstTime) lines.Add($"{p.sourcePath} をコピーして作成しました");
                    if (backupPath != null) lines.Add($"再生成の前にバックアップしました: {backupPath}");
                    lines.Add(Describe(result.ops));
                    foreach (var r in replaced) lines.Add($"{r} を、Module の Prefab のインスタンスに置き換えました。");
                    foreach (var i in kept.Where(i => i != null))
                        lines.Add($"{i.name}(Module「{i.module.name}」)は Prefab のインスタンスではないので、scene での変更を記録できません。"
                                  + (AvmpSceneSync.ReplaceProblem(i) is string why ? $"置き換えられません: {why}" : ""));
                    lines.AddRange(result.messages);
                    report.scenes.Add(($"{label}({p.destPath})", lines));
                }
                catch (Exception e)
                {
                    var reverted = false;
                    if (undoStart >= 0)
                    {
                        try { Undo.RevertAllDownToGroup(undoStart); reverted = true; }
                        catch (Exception e2) { Debug.LogException(e2); }
                    }
                    Debug.LogException(e);
                    report.errors.Add($"{label}: {e.Message}" + (reverted ? "(途中で止まったので、この scene への変更は取り消しました)" : ""));
                }
                finally
                {
                    if (opened && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                }
            }

            if (entry.scenes.Count > 0)
            {
                entry.settings = AvmpSettingsSnapshotUtil.Capture(family);
                entry.summary = Summary(family, entry);
                EnsureHistory(family).entries.Add(entry);
                EditorUtility.SetDirty(family.history);
                report.entry = entry;
            }
            EditorUtility.SetDirty(family);
            AssetDatabase.SaveAssets();
            AvmpOriginalSceneWarning.Invalidate();
            return report;
        }

        /// <summary>
        /// 再生成で取り除く Module のインスタンスにある、記録では戻せない変更(追加した子 GameObject など)。何も変えない。
        /// </summary>
        public static List<string> UnrecordedChanges(AvatarFamily family, AvmpVariant v, GameObject avatar) =>
            AvmpSceneSync.Plan(family, v, avatar).toRemove
                .Where(i => i.module != null)
                .SelectMany(i => AvmpInstanceRecorder.Capture(i.gameObject, avatar.transform).hints.Select(h => $"{i.module.name}: {h}"))
                .ToList();

        /// <summary>Family の履歴のアセット(なければ Family と同じフォルダに {Family 名}_History.asset を作る)。</summary>
        public static AvmpHistory EnsureHistory(AvatarFamily family)
        {
            if (family.history != null) return family.history;
            var h = ScriptableObject.CreateInstance<AvmpHistory>();
            AssetDatabase.CreateAsset(h, AssetDatabase.GenerateUniqueAssetPath($"{FamilyFolder(family)}/{family.name}_History.asset"));
            family.history = h;
            EditorUtility.SetDirty(family);
            return h;
        }

        internal static string FamilyFolder(AvatarFamily family) =>
            Path.GetDirectoryName(AssetDatabase.GetAssetPath(family))?.Replace('\\', '/') ?? "Assets";

        /// <summary>
        /// 履歴のアセットが Family と別のフォルダ(前の版は編集用 scene のフォルダに作っていた)にあれば、Family のフォルダへ移す。
        /// 移したら新しいパス、移さなければ null。参照は GUID なので切れない。
        /// </summary>
        public static string MoveHistoryNextToFamily(AvatarFamily family)
        {
            if (family == null || family.history == null) return null;
            var from = AssetDatabase.GetAssetPath(family.history);
            var dir = FamilyFolder(family);
            if (string.IsNullOrEmpty(from) || Path.GetDirectoryName(from)?.Replace('\\', '/') == dir) return null;
            if (!AssetDatabase.IsMainAsset(family.history)) return null;
            var to = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{Path.GetFileName(from)}");
            var error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogWarning($"[AVMP] 履歴を {to} に移せませんでした: {error}");
                return null;
            }
            return to;
        }

        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        /// <summary>この scene の、最後の生成・再生成・ロールバックの操作(なければ null)。</summary>
        public static AvmpSceneOps LastOps(AvatarFamily family, AvmpVariant v)
        {
            if (family.history == null) return null;
            for (var i = family.history.entries.Count - 1; i >= 0; i--)
            {
                var ops = family.history.entries[i].scenes.FirstOrDefault(s => s.variantId == v.id);
                if (ops != null) return ops;
            }
            return null;
        }

        /// <summary>前回の操作の後に、編集用 scene にあったはずの Module(子 Module は、親があって隠していなかったもの)。</summary>
        static List<AvatarModule> PlacedModules(AvatarFamily family, AvmpVariant v)
        {
            var ops = LastOps(family, v);
            if (ops == null) return new List<AvatarModule>();
            var parents = ops.instances.Select(r => r.module).Where(m => m != null).Distinct().ToList();
            var hidden = new HashSet<AvatarModule>(ops.hiddenParts.Where(m => m != null));
            // アバター本体の部分の子 Module は、隠していなければある(親のインスタンスは無い)
            parents.AddRange(AvmpParts.AvatarParents(family));
            return parents.Where(m => !m.IsAvatarParts)
                .Concat(parents.SelectMany(family.Children).Where(c => !hidden.Contains(c))).Distinct().ToList();
        }

        /// <summary>
        /// 編集用 scene にある Module。scene が開いていれば、Prefab のある Module は実際のインスタンスで判断する
        /// (手で消した・残っているインスタンスも再生成の対象にする)。開いていなければ前回の記録から出す。
        /// </summary>
        static List<AvatarModule> Present(AvatarFamily family, AvmpVariant v)
        {
            var placed = PlacedModules(family, v);
            var path = ScenePath(v);
            var scene = path != null ? SceneManager.GetSceneByPath(path) : default;
            if (!scene.IsValid() || !scene.isLoaded) return placed;
            var inScene = new HashSet<AvatarModule>(scene.GetRootGameObjects().SelectMany(AvmpSceneSync.Instances).Select(i => i.module).Where(m => m != null));
            // 実物の無い Module(子 Module は親が無ければ無い)を外し、記録に無い実物を足す
            bool Missing(AvatarModule m) =>
                (m.prefab != null && !inScene.Contains(m)) || (m.parent != null && m.parent.prefab != null && !inScene.Contains(m.parent));
            return placed.Where(m => !Missing(m)).Concat(inScene.Where(m => !placed.Contains(m))).Distinct().ToList();
        }

        /// <summary>編集用 scene に置くはずの Module(Prefab のあるものと、その子 Module)。</summary>
        static List<AvatarModule> Wanted(AvatarFamily family, AvmpVariant v) =>
            family.ResolveModules(v).Where(m => m.prefab != null || (m.parent != null && (m.parent.prefab != null || m.parent.IsAvatarParts))).Distinct().ToList();

        static string ScenePath(AvmpVariant v)
        {
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            return string.IsNullOrEmpty(path) || !path.EndsWith(".unity") ? null : path;
        }

        /// <summary>1 つの scene の操作の説明(例: 置いた 3 / 取り除いた 1)。</summary>
        public static string Describe(AvmpSceneOps ops)
        {
            var parts = new List<string>();
            if (ops.placed.Count > 0) parts.Add("配置済み: " + string.Join(", ", ops.placed.Select(ModuleName)));
            if (ops.removed.Count > 0) parts.Add("除去済み: " + string.Join(", ", ops.removed.Select(ModuleName)));
            if (ops.partsShown.Count > 0) parts.Add("表示した部分: " + string.Join(", ", ops.partsShown.Where(m => m != null).Select(m => m.name)));
            if (ops.partsHidden.Count > 0) parts.Add("隠した部分: " + string.Join(", ", ops.partsHidden.Where(m => m != null).Select(m => m.name)));
            if (parts.Count == 0) parts.Add("変更無し");
            return string.Join(" / ", parts);
        }

        /// <summary>要約(例: Snz: +Hood −Socks / aftersex: +Hood)。</summary>
        public static string Summary(AvatarFamily family, AvmpHistoryEntry entry) =>
            string.Join(" / ", entry.scenes.Select(s =>
            {
                var v = family.FindVariant(s.variantId);
                var name = v == null ? s.variantId : string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
                var changes = s.placed.Select(r => "+" + ModuleName(r)).Concat(s.removed.Select(r => "−" + ModuleName(r)))
                    .Concat(s.partsShown.Where(m => m != null).Select(m => "+" + m.name)).Concat(s.partsHidden.Where(m => m != null).Select(m => "−" + m.name)).ToList();
                return $"{name}: {(changes.Count == 0 ? "変更無し" : string.Join(" ", changes))}";
            }));

        /// <summary>記録の Module の名前。今の名前を出し、Module を消していたときだけ記録した時点の名前。</summary>
        public static string ModuleName(AvmpInstanceRecord r) =>
            r.module != null ? r.module.name : $"(削除済み){r.moduleName ?? r.objectName}";
    }
}
