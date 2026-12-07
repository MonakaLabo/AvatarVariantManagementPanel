using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.Core;
using VRC.SDK3A.Editor;
using VRC.SDKBase;
using VRC.SDKBase.Editor.Api;

namespace MonakaLabo.AVMP.Editor.Upload
{
    public enum AvmpUploadState { Waiting, Agreed, Uploading, Done, Failed, Skipped }

    public class AvmpUploadTarget
    {
        public AvmpVariant variant;
        public string scenePath;
        public string blueprintId;
        /// <summary>アップロードできない理由(空ならできる)</summary>
        public string problem;
        public bool selected;
        public AvmpUploadState state;
        public string message;
        public VRCAvatar avatar;

        public string Label => string.IsNullOrEmpty(variant.displayName) ? variant.id : variant.displayName;
    }

    /// <summary>
    /// 全 scene のアバターを続けてアップロードする。VRChat SDK の公開 API(BuildAndUpload)を使う。
    /// 著作権の同意は SDK 自身のダイアログで、アップロードを始める前にまとめて求める(AVMP が代わりに同意することはしない)。
    /// 対象は一度アップロード済み(Blueprint ID がある)のアバターだけ。初回は名前とサムネイルが要るので SDK の画面で行う。
    /// </summary>
    public static class AvmpBatchUpload
    {
        public static List<AvmpUploadTarget> Targets(AvatarFamily family)
        {
            var list = new List<AvmpUploadTarget>();
            foreach (var v in family.variants)
            {
                var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
                var t = new AvmpUploadTarget { variant = v, scenePath = path, blueprintId = v.knownBlueprintId };
                if (!v.HasEditScene) t.problem = "編集用 scene がまだありません";
                else if (string.IsNullOrEmpty(path)) t.problem = "編集用 scene が見つかりません";
                else if (string.IsNullOrEmpty(v.knownBlueprintId)) t.problem = "Blueprint ID がありません(初回のアップロードは VRChat SDK の画面で行ってください)";
                list.Add(t);
            }
            foreach (var g in list.Where(t => string.IsNullOrEmpty(t.problem)).GroupBy(t => t.blueprintId).Where(g => g.Count() > 1))
            {
                foreach (var t in g) t.problem = $"Blueprint ID が他の scene と同じです({string.Join(", ", g.Where(o => o != t).Select(o => o.Label))})。上書きしてしまうので、どちらかの ID を外してください";
            }
            foreach (var t in list) t.selected = string.IsNullOrEmpty(t.problem);
            return list;
        }

        /// <summary>SDK でアップロードできる状態か。できなければ理由。</summary>
        public static string SdkProblem(out IVRCSdkAvatarBuilderApi builder)
        {
            builder = null;
            if (!APIUser.IsLoggedIn) return "VRChat SDK にログインしていません。コントロールパネルを開いてログインしてください。";
            if (!VRCSdkControlPanel.TryGetBuilder(out builder)) return "VRChat SDK のコントロールパネルを開いてください(Builder タブが表示されている必要があります)。";
            return null;
        }

        /// <summary>
        /// 選んだアバターについて、SDK の著作権の同意を先に求める(まだ同意していない物だけ SDK のダイアログが出る)。
        /// 1 つでも同意されなければ false。
        /// </summary>
        public static async Task<bool> AgreeAll(List<AvmpUploadTarget> targets, Action repaint)
        {
            var go = new GameObject("AVMP agreement") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var pm = go.AddComponent<PipelineManager>();
                foreach (var t in targets.Where(t => t.selected))
                {
                    try
                    {
                        t.avatar = await VRCApi.GetAvatar(t.blueprintId, true);
                    }
                    catch (Exception e)
                    {
                        t.state = AvmpUploadState.Failed;
                        t.message = $"VRChat からアバターの情報を取得できませんでした({e.Message})";
                        repaint?.Invoke();
                        continue;
                    }
                    pm.blueprintId = t.blueprintId;
                    try
                    {
                        await VRCCopyrightAgreement.CheckCopyrightAgreement(pm, t.avatar);
                    }
                    catch (Exception e)
                    {
                        t.message = $"同意されませんでした({e.Message})";
                        repaint?.Invoke();
                        return false;
                    }
                    t.state = AvmpUploadState.Agreed;
                    repaint?.Invoke();
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>同意した scene を順に開いてアップロードする。最後に開いていた scene に戻す。</summary>
        public static async Task UploadAll(AvatarFamily family, List<AvmpUploadTarget> targets, IVRCSdkAvatarBuilderApi builder, CancellationToken token, Action repaint)
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var t in targets.Where(t => t.selected && t.state == AvmpUploadState.Agreed))
                {
                    if (token.IsCancellationRequested)
                    {
                        t.state = AvmpUploadState.Skipped;
                        t.message = "中止しました";
                        continue;
                    }
                    t.state = AvmpUploadState.Uploading;
                    t.message = "scene を開いています…";
                    repaint?.Invoke();
                    try
                    {
                        var scene = EditorSceneManager.OpenScene(t.scenePath, OpenSceneMode.Single);
                        var desc = AvmpIntegrationScanner.FindAvatar(scene, family, t.variant, new SceneScan());
                        if (desc == null) throw new Exception("アバターが見つかりません");
                        var pm = desc.GetComponent<PipelineManager>();
                        if (pm == null || pm.blueprintId != t.blueprintId)
                            throw new Exception($"scene の Blueprint ID({(pm == null ? "なし" : pm.blueprintId)})が、確認したもの({t.blueprintId})と違います。Blueprint ID を確認し直してください");
                        t.message = "ビルド・アップロードしています…";
                        repaint?.Invoke();
                        await builder.BuildAndUpload(desc.gameObject, t.avatar, null, token);
                        t.state = AvmpUploadState.Done;
                        t.message = $"アップロードしました({DateTime.Now:HH:mm})";
                    }
                    catch (OperationCanceledException)
                    {
                        t.state = AvmpUploadState.Skipped;
                        t.message = "中止しました";
                    }
                    catch (Exception e)
                    {
                        t.state = AvmpUploadState.Failed;
                        t.message = e.Message;
                    }
                    repaint?.Invoke();
                }
            }
            finally
            {
                if (setup != null && setup.Length > 0 && setup.All(s => !string.IsNullOrEmpty(s.path)))
                {
                    try { EditorSceneManager.RestoreSceneManagerSetup(setup); }
                    catch (Exception e) { Debug.LogWarning($"[AVMP] 元の scene に戻せませんでした: {e.Message}"); }
                }
            }
        }
    }
}
