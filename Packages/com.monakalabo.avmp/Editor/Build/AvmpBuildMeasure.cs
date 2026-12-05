using System;
using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase.Editor.BuildPipeline;

namespace MonakaLabo.AVMP.Editor.Build
{
    /// <summary>
    /// ビルド(アップロード / Build & Test)の最後に、同期パラメータが実際に使った bit 数を読み、scene ごとに記録する。
    /// AVMP が数えられない物(VRCFury が足すパラメータなど)の分を、次から推定値に足すため。
    /// NDMF・Modular Avatar・VRCFury がすべて終わった後に動くよう、callbackOrder を大きくしている。
    /// </summary>
    public class AvmpBuildMeasure : IVRCSDKPreprocessAvatarCallback
    {
        public int callbackOrder => 100000;

        /// <summary>AVMP が展開したアバター(ビルド用の複製)→ どの scene か、そのとき AVMP が数えた bit 数。</summary>
        static readonly Dictionary<GameObject, (AvatarFamily family, string variantId, int counted)> Pending =
            new Dictionary<GameObject, (AvatarFamily, string, int)>();

        /// <summary>AVMP Variant を展開したときに呼ぶ(Play モードでも呼ばれるが、そのときはビルドの記録をしない)。</summary>
        public static void Register(GameObject avatarRoot, AvatarFamily family, AvmpVariant variant)
        {
            foreach (var dead in Pending.Keys.Where(k => k == null).ToList()) Pending.Remove(dead);
            Pending[avatarRoot] = (family, variant.id, AvmpValidator.CountSyncedBits(family, variant));
        }

        public bool OnPreprocessAvatar(GameObject avatarGameObject)
        {
            try
            {
                if (!Pending.TryGetValue(avatarGameObject, out var p)) return true;
                Pending.Remove(avatarGameObject);
                var desc = avatarGameObject.GetComponent<VRCAvatarDescriptor>();
                var v = p.family != null ? p.family.FindVariant(p.variantId) : null;
                if (desc == null || v == null) return true;
                var bits = desc.customExpressions && desc.expressionParameters != null ? desc.expressionParameters.CalcTotalCost() : 0;
                Record(p.family, v, bits, p.counted);
            }
            catch (Exception e)
            {
                // 記録できなくても、ビルドは止めない
                Debug.LogWarning($"[AVMP] ビルド時の bit 数を記録できませんでした: {e.Message}");
            }
            return true;
        }

        /// <summary>実測を記録する(テストからも呼ぶ)。</summary>
        public static void Record(AvatarFamily family, AvmpVariant v, int bits, int counted)
        {
            v.lastBuildBits = bits;
            v.lastBuildCountedBits = counted;
            v.lastBuildAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            EditorUtility.SetDirty(family);
            AssetDatabase.SaveAssetIfDirty(family);
            var diff = bits - counted;
            Debug.Log($"[AVMP] {(string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName)}: Synced Parameter {bits} bits(AVMP の自動集計 {counted} bits, 差 {(diff >= 0 ? "+" : "")}{diff} bits)");
        }
    }
}
