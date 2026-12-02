using System;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AvatarVariantComposer
{
    public enum AvcParameterType
    {
        Bool,
        Int,
        Float,
    }

    /// <summary>Module が持つパラメータ定義。MA Parameters の1行に変換される。</summary>
    [Serializable]
    public class AvcParameter
    {
        public string name;
        public AvcParameterType type = AvcParameterType.Bool;
        public float defaultValue;
        public bool saved = true;
        public bool synced = true;

        /// <summary>同期に使うビット数(同期しないなら0)。</summary>
        public int SyncedBits => !synced ? 0 : type == AvcParameterType.Bool ? 1 : 8;
    }

    /// <summary>どのPlayableLayerにどのcontrollerを合成するか。MA Merge Animator に変換される。</summary>
    [Serializable]
    public class AvcLayer
    {
        public VRCAvatarDescriptor.AnimLayerType layerType = VRCAvatarDescriptor.AnimLayerType.FX;
        public RuntimeAnimatorController controller;
        public bool matchAvatarWriteDefaults = true;
    }

    /// <summary>どのSlotにどのメニューを差し込むか。MA Menu Installer に変換される。</summary>
    [Serializable]
    public class AvcMenuEntry
    {
        public string slotId;
        public VRCExpressionsMenu menu;
    }

    /// <summary>メニューの差し込み口。外部ギミックのインストール先メニューもここに登録する。</summary>
    [Serializable]
    public class AvcMenuSlot
    {
        public string id;
        public string displayName;
        public VRCExpressionsMenu menu;
        [Tooltip("このSlotが入っている親Slot(空ならルート扱い)")]
        public string parentSlotId;
    }

    /// <summary>バリアント単位でのパラメータ上書き。</summary>
    [Serializable]
    public class AvcParameterOverride
    {
        public string name;
        public bool overrideDefault;
        public float defaultValue;
        public bool overrideSaved;
        public bool saved;
    }

    public enum AvcBaseMode
    {
        /// <summary>Descriptor に設定済みの FX/Menu/Params をそのまま使う。</summary>
        UseDescriptor,
        /// <summary>ビルド時に Descriptor の参照を Family の Base で差し替える。</summary>
        OverrideDescriptor,
    }
}
