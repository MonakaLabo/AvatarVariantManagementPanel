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
        [Tooltip("内部 ID(英数字)。作成後は変更しない")]
        public string id;
        public string displayName;

        public List<AvatarModule> modules = new List<AvatarModule>();
        [Tooltip("共通 Module のうち、この Variant では無効化するもの")]
        public List<AvatarModule> excludedCommon = new List<AvatarModule>();
        public List<AvmpParameterOverride> parameterOverrides = new List<AvmpParameterOverride>();

        [Tooltip("任意。ウィンドウから開くための scene 参照")]
        public UnityEngine.Object sceneHint;

        [Tooltip("最後に確認した、この scene のアバターの Blueprint ID")]
        public string knownBlueprintId;
        [Tooltip("Blueprint ID を最後に確認した日時(空欄なら未確認)")]
        public string blueprintCheckedAt;

        [Tooltip("scene のアバターの Expression Parameters")]
        public VRCExpressionParameters sceneDescriptorParameters;
        [Tooltip("scene のアバターに直接配置した MA Component が追加する Parameter")]
        public List<AvmpParameter> sceneParameters = new List<AvmpParameter>();
        [Tooltip("scene の Parameter を最後に読み込んだ日時(空欄なら未確認)")]
        public string sceneParametersReadAt;

        [Header("ビルド時の実測")]
        [Tooltip("前回のビルド(アップロード / Build & Test)で、最終的に Synced Parameter が使用した bit 数。-1 ならまだビルドしていない")]
        public int lastBuildBits = -1;
        [Tooltip("その時の AVMP の自動集計")]
        public int lastBuildCountedBits = -1;
        [Tooltip("前回のビルドの日時")]
        public string lastBuildAt;

        [Tooltip("前回のビルドで生成された Menu(並べ替える前)の、各階層の項目名")]
        public List<AvmpMenuSnapshot> lastBuildMenus = new List<AvmpMenuSnapshot>();

        [Tooltip("前回のビルドの始め(MA・VRCFury より前)の、scene のアバターの Menu の各階層の項目名。scene から消した項目を、前回のビルドの記録からも出さないため")]
        public List<AvmpMenuSnapshot> lastBuildSceneMenus = new List<AvmpMenuSnapshot>();

        /// <summary>前回のビルドで、AVMP が数えきれなかった bit 数(VRCFury などが足した分)。まだビルドしていなければ null。</summary>
        public int? UncountedBits => lastBuildBits >= 0 && lastBuildCountedBits >= 0 ? lastBuildBits - lastBuildCountedBits : (int?)null;

        [Header("編集用 scene")]
        [Tooltip("AVMP で生成する前から使っていた scene(生成後は使いません)。空欄ならまだ生成していない")]
        public UnityEngine.Object originalScene;
        [Tooltip("編集用 scene を最後に生成・再生成した日時(空欄ならまだ生成していない)")]
        public string generatedAt;
        [Tooltip("編集用 scene から除去した Module の、除去する前の状態")]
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
    [CreateAssetMenu(menuName = "MonakaLabo/AVMP/Avatar Family", fileName = "NewFamily")]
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
        [Tooltip("Menu 毎の並び順(同じ Menu に複数の Module が入る時の順番)")]
        public List<AvmpMenuOrder> menuOrders = new List<AvmpMenuOrder>();
        [Tooltip("Menu の項目に付けるアイコン(Menu の並びで設定)")]
        public List<AvmpMenuIcon> menuIcons = new List<AvmpMenuIcon>();

        [Header("Modules")]
        [Tooltip("この Family の Module の一覧(ライブラリ)。どの scene でも有効になっていない Module もここに残る")]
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
        /// バリアントで有効化している Module を合成順で返す(共通 − 無効化 → 個別)。子 Module は親が無効でもそのまま返す(カードの表示用)。
        /// </summary>
        public IEnumerable<AvatarModule> ListedModules(AvmpVariant variant)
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

        /// <summary>
        /// バリアントに入る Module を合成順で返す(共通 − 無効化 → 個別)。親が入っていない子 Module は入らない。
        /// </summary>
        public IEnumerable<AvatarModule> ResolveModules(AvmpVariant variant)
        {
            var listed = ListedModules(variant).ToList();
            var set = new HashSet<AvatarModule>(listed);
            return listed.Where(m => m.parent == null || set.Contains(m.parent));
        }

        /// <summary>この Family にある、親の子 Module(ライブラリの順)。</summary>
        public IEnumerable<AvatarModule> Children(AvatarModule parent) =>
            parent == null ? Enumerable.Empty<AvatarModule>() : AllModules().Where(m => m.parent == parent);
    }
}
