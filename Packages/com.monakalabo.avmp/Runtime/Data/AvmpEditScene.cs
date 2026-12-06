using System;
using System.Collections.Generic;
using UnityEngine;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// Module のインスタンスに加えた変更 1 つ(Prefab のオーバーライド 1 行)。
    /// target は Prefab アセットの中のオブジェクト。Prefab の作りが変わって見つからなくなったときのために、パスと型も持つ。
    /// </summary>
    [Serializable]
    public class AvmpPropertyChange
    {
        public UnityEngine.Object target;
        [Tooltip("target の、Prefab のルートからのパス(空欄ならルート)")]
        public string targetPath;
        [Tooltip("target の型の名前(GameObject なら GameObject)")]
        public string targetType;
        public string propertyPath;
        public string value;
        public UnityEngine.Object objectReference;
        [Tooltip("参照先が scene の中の物(アセットに保存できない)の時、そのアバタールートからのパス")]
        public string sceneReferencePath;
        [Tooltip("sceneReferencePath の参照先の型の名前(GameObject なら GameObject)")]
        public string sceneReferenceType;
    }

    /// <summary>
    /// 編集用 scene に置いた Module のインスタンスの状態。
    /// 取り除くときに記録し、また入れたときに戻す。履歴にも使う。
    /// </summary>
    [Serializable]
    public class AvmpInstanceRecord
    {
        public AvatarModule module;
        [Tooltip("記録した時の Module の名前")]
        public string moduleName;
        [Tooltip("インスタンスの GameObject 名")]
        public string objectName;
        [Tooltip("インスタンスの親の、アバタールートからのパス(空欄ならアバター直下)")]
        public string parentPath;
        [Tooltip("同じ親の中での順番")]
        public int siblingIndex = -1;
        public List<AvmpPropertyChange> changes = new List<AvmpPropertyChange>();
        [Tooltip("記録では復元できない変更(追加した子 GameObject・Component など)の説明")]
        public List<string> hints = new List<string>();
        public string recordedAt;
    }

    /// <summary>scene 1 つ分の入れ外しの設定。</summary>
    [Serializable]
    public class AvmpVariantSettings
    {
        public string variantId;
        public List<AvatarModule> modules = new List<AvatarModule>();
        public List<AvatarModule> excludedCommon = new List<AvatarModule>();
        public List<AvmpParameterOverride> parameterOverrides = new List<AvmpParameterOverride>();
    }

    /// <summary>Family の入れ外しの設定の写し(履歴でその時点に戻すため)。</summary>
    [Serializable]
    public class AvmpSettingsSnapshot
    {
        public List<AvatarModule> commonModules = new List<AvatarModule>();
        public List<AvmpVariantSettings> variants = new List<AvmpVariantSettings>();
    }

    public enum AvmpHistoryKind
    {
        /// <summary>初回の生成</summary>
        Generate,
        /// <summary>再生成(差分の反映)</summary>
        Regenerate,
        /// <summary>ロールバック</summary>
        Rollback,
        /// <summary>バックアップからの復元</summary>
        Restore,
    }

    /// <summary>1 回の生成・再生成で、scene 1 つに対して行った操作。</summary>
    [Serializable]
    public class AvmpSceneOps
    {
        public string variantId;
        [Tooltip("編集用 scene のパス")]
        public string scenePath;
        [Tooltip("配置した Module")]
        public List<AvmpInstanceRecord> placed = new List<AvmpInstanceRecord>();
        [Tooltip("除去した Module(除去する前の状態)")]
        public List<AvmpInstanceRecord> removed = new List<AvmpInstanceRecord>();
        [Tooltip("操作の後に scene にあった、全ての Module のインスタンスの状態(手動で動かした位置などを保存)")]
        public List<AvmpInstanceRecord> instances = new List<AvmpInstanceRecord>();
        [Tooltip("隠した子 Module(無効にした部分)")]
        public List<AvatarModule> partsHidden = new List<AvatarModule>();
        [Tooltip("戻した子 Module(有効に戻した部分)")]
        public List<AvatarModule> partsShown = new List<AvatarModule>();
        [Tooltip("操作の後に、隠していた子 Module")]
        public List<AvatarModule> hiddenParts = new List<AvatarModule>();
        [Tooltip("操作の後に、アバターにあった Module ではない物(アバタールートからのパス)")]
        public List<string> nonModulePaths = new List<string>();
        [Tooltip("前回から追加された、Module ではない物(手動作業時のヒント)")]
        public List<string> nonModuleAdded = new List<string>();
        [Tooltip("前回から削除された、Module ではない物(手動作業時のヒント)")]
        public List<string> nonModuleRemoved = new List<string>();
    }

    /// <summary>履歴の 1 件(生成・再生成・ロールバック・復元 1 回分)。</summary>
    [Serializable]
    public class AvmpHistoryEntry
    {
        [Tooltip("日時(yyyy-MM-dd HH:mm:ss)")]
        public string at;
        public AvmpHistoryKind kind;
        [Tooltip("ロールバック・復元で戻した先の件の日時(At)")]
        public string targetAt;
        [Tooltip("ロールバック・復元で戻した先の件の番号(同じ日時の件と見分ける為。日時が合わなければ使わない)")]
        public int targetIndex = -1;
        [Tooltip("要約(scene 名: +object - object)")]
        public string summary;
        [Tooltip("操作の後の、有効化設定")]
        public AvmpSettingsSnapshot settings = new AvmpSettingsSnapshot();
        public List<AvmpSceneOps> scenes = new List<AvmpSceneOps>();
    }

    /// <summary>編集用 scene の生成・再生成の履歴(Family ごと)。scene のファイルはコピーせず、操作の記録だけを持つ。</summary>
    public class AvmpHistory : ScriptableObject
    {
        public List<AvmpHistoryEntry> entries = new List<AvmpHistoryEntry>();
    }
}
