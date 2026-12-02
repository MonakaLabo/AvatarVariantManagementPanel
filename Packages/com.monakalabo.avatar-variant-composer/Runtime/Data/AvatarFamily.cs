using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AvatarVariantComposer
{
    /// <summary>衣装ごとの定義。</summary>
    [Serializable]
    public class AvcVariant
    {
        [Tooltip("内部ID(英数字)。作成後は変更しない")]
        public string id;
        public string displayName;

        public List<AvatarModule> modules = new List<AvatarModule>();
        [Tooltip("共通Moduleのうち、このバリアントでは外すもの")]
        public List<AvatarModule> excludedCommon = new List<AvatarModule>();
        public List<AvcParameterOverride> parameterOverrides = new List<AvcParameterOverride>();

        [Tooltip("任意。ウィンドウから開くためのシーン参照(SceneAsset は Editor 専用なので Object で持つ)")]
        public UnityEngine.Object sceneHint;
    }

    /// <summary>
    /// 1つの素体アバターについて、共通部分とバリアント(衣装違い)をまとめた定義。
    /// </summary>
    [CreateAssetMenu(menuName = "AvatarVariantComposer/Avatar Family", fileName = "NewFamily")]
    public class AvatarFamily : ScriptableObject
    {
        [Header("Base(素体標準)")]
        public AvcBaseMode baseMode = AvcBaseMode.UseDescriptor;
        public RuntimeAnimatorController baseFx;
        public RuntimeAnimatorController baseGesture;
        public RuntimeAnimatorController baseAction;
        public VRCExpressionsMenu baseMenu;
        public VRCExpressionParameters baseParameters;

        [Header("Menu")]
        public List<AvcMenuSlot> menuSlots = new List<AvcMenuSlot>();

        [Header("Modules")]
        public List<AvatarModule> commonModules = new List<AvatarModule>();
        public List<AvcVariant> variants = new List<AvcVariant>();

        public AvcVariant FindVariant(string variantId) => variants.FirstOrDefault(v => v.id == variantId);

        public AvcMenuSlot FindSlot(string slotId) => menuSlots.FirstOrDefault(s => s.id == slotId);

        /// <summary>
        /// バリアントに入る Module を合成順で返す(共通 − 除外 → 個別)。
        /// </summary>
        public IEnumerable<AvatarModule> ResolveModules(AvcVariant variant)
        {
            var excluded = new HashSet<AvatarModule>(variant?.excludedCommon ?? new List<AvatarModule>());
            foreach (var m in commonModules)
            {
                if (m != null && !excluded.Contains(m)) yield return m;
            }
            if (variant == null) yield break;
            foreach (var m in variant.modules)
            {
                if (m != null) yield return m;
            }
        }
    }
}
