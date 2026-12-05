using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP
{
    /// <summary>衣装ごとの定義。</summary>
    [Serializable]
    public class AvmpVariant
    {
        [Tooltip("内部ID(英数字)。作成後は変更しない")]
        public string id;
        public string displayName;

        public List<AvatarModule> modules = new List<AvatarModule>();
        [Tooltip("共通Moduleのうち、このバリアントでは外すもの")]
        public List<AvatarModule> excludedCommon = new List<AvatarModule>();
        public List<AvmpParameterOverride> parameterOverrides = new List<AvmpParameterOverride>();

        [Tooltip("任意。ウィンドウから開くためのシーン参照(SceneAsset は Editor 専用なので Object で持つ)")]
        public UnityEngine.Object sceneHint;

        [Tooltip("最後に確認した、この scene のアバターの Blueprint ID(重複チェック用。AVMP が自動で更新する)")]
        public string knownBlueprintId;
        [Tooltip("Blueprint ID を最後に確認した日時(空なら未確認)")]
        public string blueprintCheckedAt;

        [Tooltip("scene のアバターの Expression Parameters(同期ビット数の集計用。scene を開いたときに AVMP が自動で更新する)")]
        public VRCExpressionParameters sceneDescriptorParameters;
        [Tooltip("scene のアバターに直接置いた MA コンポーネントが足すパラメータ(同期ビット数の集計用。AVMP が自動で更新する)")]
        public List<AvmpParameter> sceneParameters = new List<AvmpParameter>();
        [Tooltip("scene のパラメータを最後に読んだ日時(空なら未確認)")]
        public string sceneParametersReadAt;

        [Header("ビルド時の実測")]
        [Tooltip("前回のビルド(アップロード / Build & Test)で、最終的に同期パラメータが使った bit 数。-1 ならまだビルドしていない")]
        public int lastBuildBits = -1;
        [Tooltip("そのとき AVMP が数えていた bit 数(差は VRCFury など、AVMP が数えられない物が足した分)")]
        public int lastBuildCountedBits = -1;
        [Tooltip("前回のビルドの日時")]
        public string lastBuildAt;

        [Tooltip("前回のビルドで出来上がったメニュー(並べ替える前)の、各階層の項目名")]
        public List<AvmpMenuSnapshot> lastBuildMenus = new List<AvmpMenuSnapshot>();

        /// <summary>前回のビルドで、AVMP が数えきれなかった bit 数(VRCFury などが足した分)。まだビルドしていなければ null。</summary>
        public int? UncountedBits => lastBuildBits >= 0 && lastBuildCountedBits >= 0 ? lastBuildBits - lastBuildCountedBits : (int?)null;

        [Header("編集用 scene")]
        [Tooltip("AVMP で生成する前から使っていた scene(生成後は使わない。開いたら警告する)。空ならまだ生成していない")]
        public UnityEngine.Object originalScene;
        [Tooltip("編集用 scene を最後に生成・再生成した日時(空ならまだ生成していない)")]
        public string generatedAt;
        [Tooltip("編集用 scene から取り除いた Module の、取り除く前の状態(また入れたときに戻す)。Module ごとに最新の 1 件")]
        public List<AvmpInstanceRecord> removedRecords = new List<AvmpInstanceRecord>();

        /// <summary>編集用 scene を生成済みか(sceneHint が生成した scene を指している)。</summary>
        public bool HasEditScene => originalScene != null;

        /// <summary>このバリアントでの実効値(上書きを適用したコピー)。Type と Name は上書きしない。</summary>
        public AvmpParameter Effective(AvmpParameter p)
        {
            var o = parameterOverrides.LastOrDefault(x => x.name == p.name);
            if (o == null) return p;
            return new AvmpParameter
            {
                name = p.name,
                type = p.type,
                defaultValue = o.overrideDefault ? o.defaultValue : p.defaultValue,
                saved = o.overrideSaved ? o.saved : p.saved,
                synced = o.overrideSynced ? o.synced : p.synced,
            };
        }
    }

    /// <summary>
    /// 1つの素体アバターについて、共通部分とバリアント(衣装違い)をまとめた定義。
    /// </summary>
    [CreateAssetMenu(menuName = "AVMP/Avatar Family", fileName = "NewFamily")]
    public class AvatarFamily : ScriptableObject
    {
        [Header("Base(アバター標準)")]
        public AvmpBaseMode baseMode = AvmpBaseMode.UseDescriptor;
        public RuntimeAnimatorController baseFx;
        public RuntimeAnimatorController baseGesture;
        public RuntimeAnimatorController baseAction;
        public VRCExpressionsMenu baseMenu;
        public VRCExpressionParameters baseParameters;

        [Header("Menu")]
        public List<AvmpMenuSlot> menuSlots = new List<AvmpMenuSlot>();
        [Tooltip("メニューごとの並び順(同じメニューに複数の Module が入るときの順番)")]
        public List<AvmpMenuOrder> menuOrders = new List<AvmpMenuOrder>();

        [Header("Modules")]
        [Tooltip("この Family の Module の一覧(ライブラリ)。どの scene にも入っていない Module もここに残る")]
        public List<AvatarModule> modules = new List<AvatarModule>();
        public List<AvatarModule> commonModules = new List<AvatarModule>();
        public List<AvmpVariant> variants = new List<AvmpVariant>();

        [Header("編集用 scene")]
        [Tooltip("編集用 scene の生成・再生成の履歴")]
        public AvmpHistory history;

        public AvmpVariant FindVariant(string variantId) => variants.FirstOrDefault(v => v.id == variantId);

        public AvmpMenuSlot FindSlot(string slotId) => menuSlots.FirstOrDefault(s => s.id == slotId);

        /// <summary>
        /// この Family の Module すべて(ライブラリ + 共通 + 各バリアント。重複なし、ライブラリの順を先に)。
        /// 古い Family はライブラリが空なので、使われている Module から集める。
        /// </summary>
        public IEnumerable<AvatarModule> AllModules() =>
            modules.Concat(commonModules).Concat(variants.SelectMany(v => v.modules)).Where(m => m != null).Distinct();

        /// <summary>
        /// バリアントに入る Module を合成順で返す(共通 − 除外 → 個別)。
        /// </summary>
        public IEnumerable<AvatarModule> ResolveModules(AvmpVariant variant)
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
