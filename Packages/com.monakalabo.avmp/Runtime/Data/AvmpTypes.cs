using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP
{
    public enum AvmpParameterType
    {
        Bool,
        Int,
        Float,
    }

    /// <summary>Module が持つパラメータ定義。MA Parameters の1行に変換される。</summary>
    [Serializable]
    public class AvmpParameter
    {
        public string name;
        public AvmpParameterType type = AvmpParameterType.Bool;
        public float defaultValue;
        public bool saved = true;
        public bool synced = true;

        /// <summary>同期に使うビット数(同期しないなら0)。</summary>
        public int SyncedBits => !synced ? 0 : type == AvmpParameterType.Bool ? 1 : 8;
    }

    /// <summary>どのPlayableLayerにどのcontrollerを合成するか。MA Merge Animator に変換される。</summary>
    [Serializable]
    public class AvmpLayer
    {
        public VRCAvatarDescriptor.AnimLayerType layerType = VRCAvatarDescriptor.AnimLayerType.FX;
        public RuntimeAnimatorController controller;
        public bool matchAvatarWriteDefaults = true;
    }

    /// <summary>どのSlotにどのメニューを差し込むか。MA Menu Installer に変換される。</summary>
    [Serializable]
    public class AvmpMenuEntry
    {
        [Tooltip("Slot。空欄なら targetPath で指定した階層に入れる")]
        public string slotId;
        [Tooltip("slotId が空欄の時: アバターの Menu の階層を Menu 名で指定(texture/sub など)。空欄ならルート")]
        public string targetPath;
        public VRCExpressionsMenu menu;
    }

    /// <summary>
    /// Module の Prefab に入っている MA Menu Installer の入れ先を、メニュー名のパスで持つ。
    /// scene ごとにメニューのアセットが違っても(コピーして改変していても)、ビルド時にそのアバターのメニューから同じ場所を探して付け替える。
    /// </summary>
    /// <summary>
    /// Prefab の中の Component から、アバター側の物への参照(Prefab には保存できない)。
    /// Module を scene に置くとき・ビルドで置くときに、そのアバターで同じパスの物を探してつなぎ直す。
    /// </summary>
    [Serializable]
    public class AvmpAvatarReference
    {
        [Tooltip("参照を持つ Component の、Prefab のルートからのパス(空欄ならルート)")]
        public string targetPath;
        public string targetType;
        [Tooltip("同じ GameObject に同じ型の Component が複数ある時の番号")]
        public int targetIndex;
        public string propertyPath;
        [Tooltip("参照先の、アバタールートからのパス(空欄ならルート)")]
        public string referencePath;
        [Tooltip("参照先の型の名前(GameObject なら GameObject)")]
        public string referenceType;
        [Tooltip("同じ GameObject に同じ型の Component が複数ある時の番号")]
        public int referenceIndex;
    }

    [Serializable]
    public class AvmpMenuRetarget
    {
        [Tooltip("Menu Installer が付いている GameObject の、Prefab のルートからのパス(空欄ならルート)")]
        public string installerPath;
        [Tooltip("同じ GameObject に Menu Installer が複数ある時の番号")]
        public int installerIndex;
        [Tooltip("配置先の Menu の階層(Sub Menu の名前を / で区切る。空欄ならルート)")]
        public string targetPath;
    }

    /// <summary>
    /// メニューの並びの 1 項目。Module(その Module が入れる項目をまとめて)か、Module ではない項目の名前。
    /// moveFrom なら、fromPath のメニューにある itemName の項目を、このメニューに移してくる(VRCFury がルートに置く SPS など)。
    /// newSubMenu なら、itemName という名前の空の Sub Menu を作る(ほかの項目を移してまとめる先)。
    /// </summary>
    [Serializable]
    public class AvmpMenuOrderItem
    {
        public AvatarModule module;
        [Tooltip("Module ではない項目の名前(module が空欄の時)")]
        public string itemName;
        [Tooltip("別の Menu から移動してくる項目か")]
        public bool moveFrom;
        [Tooltip("moveFrom の時、元の Menu の階層(Sub Menu の名前を / で区切る。空欄ならルート)")]
        public string fromPath;
        [Tooltip("ビルド時に、itemName という名前の空の Sub Menu をこのメニューに作るか(ほかの項目を移して、まとめるため)")]
        public bool newSubMenu;
    }

    /// <summary>1 つのメニューの並び順(Family で 1 つ。scene は自分に入っているものだけをこの順で並べる)。</summary>
    [Serializable]
    public class AvmpMenuOrder
    {
        [Tooltip("並べ替える Menu の階層(Sub Menu の名前を / で区切る。空欄ならルート)")]
        public string path;
        public List<AvmpMenuOrderItem> items = new List<AvmpMenuOrderItem>();
    }

    /// <summary>Menu の項目に付けるアイコン(Menu の並びで設定。ビルドの最後に差し替える)。</summary>
    [Serializable]
    public class AvmpMenuIcon
    {
        [Tooltip("項目が入っている Menu の階層(Sub Menu の名前を / で区切る。空欄ならルート)")]
        public string path;
        public string itemName;
        public Texture2D icon;
    }

    /// <summary>ビルドで出来上がったメニューの 1 階層の項目名(並べ替える前。VRCFury などが足した項目を画面に出すため)。</summary>
    [Serializable]
    public class AvmpMenuSnapshot
    {
        public string path;
        public List<string> names = new List<string>();
    }

    /// <summary>メニューの差し込み口。外部ギミックのインストール先メニューもここに登録する。</summary>
    [Serializable]
    public class AvmpMenuSlot
    {
        public string id;
        public string displayName;
        public VRCExpressionsMenu menu;
        [Tooltip("この Slot が入っている親 Slot(空欄ならルート扱い)")]
        public string parentSlotId;
    }

    /// <summary>バリアント単位でのパラメータ上書き。</summary>
    [Serializable]
    public class AvmpParameterOverride
    {
        public string name;
        public bool overrideDefault;
        public float defaultValue;
        public bool overrideSaved;
        public bool saved;
        [Tooltip("共通 Parameter をこの Variant だけ Local 専用にする等。自分以外が見た挙動が変わる")]
        public bool overrideSynced;
        public bool synced;
    }

    /// <summary>トグルで書き込む BlendShape(Shrink など)。</summary>
    [Serializable]
    public class AvmpToggleShape
    {
        [Tooltip("SkinnedMeshRenderer の、アバタールートからのパス")]
        public string rendererPath;
        public string shapeName;
        public float value = 100;
    }

    /// <summary>
    /// 衣装メニューウィザードで作る出し入れ 1 つ。ビルド時に MA Menu Item・Object Toggle・Shape Changer にする。
    /// </summary>
    [Serializable]
    public class AvmpGeneratedToggle
    {
        [Tooltip("出し入れする部分の、Module のインスタンスのルートからのパス(空欄ならインスタンス全体。アバター本体の部分ならアバタールートから)")]
        public string partPath;
        [Tooltip("Menu の項目名")]
        public string label;
        [Tooltip("使うパラメータの名前")]
        public string parameter;
        [Tooltip("最初は表示するか")]
        public bool defaultOn = true;
        public bool saved = true;
        public bool synced = true;
        [Tooltip("排他の組の名前(同じ名前のトグルは、どれか 1 つだけを表示する。空欄なら組にしない)")]
        public string group;
        [Tooltip("入れる Menu の階層(Sub Menu の名前を / で区切る。空欄ならルート。無ければ作る)")]
        public string menuPath;
        [Tooltip("表示している間に書き込む BlendShape(Shrink など)")]
        public List<AvmpToggleShape> shapes = new List<AvmpToggleShape>();

        [Tooltip("一緒に出し入れするほかの部分(Module のインスタンスからの相対パス)")]
        public List<string> extraParts = new List<string>();
        [Tooltip("Menu のアイコン(選んだ画像。空欄なら autoIcon を使う)")]
        public Texture2D icon;
        [Tooltip("部分の画像から自動で作ったアイコン")]
        public Texture2D autoIcon;

        /// <summary>Menu に付けるアイコン(選んだ画像、なければ自動で作った画像)。</summary>
        public Texture2D Icon => icon != null ? icon : autoIcon;

        /// <summary>このトグルで出し入れする部分(partPath と extraParts)。</summary>
        public IEnumerable<string> AllParts()
        {
            yield return partPath ?? "";
            if (extraParts == null) yield break;
            foreach (var p in extraParts) yield return p ?? "";
        }
    }

    /// <summary>排他の組の同期のしかた。</summary>
    public enum AvmpTogglePackMode
    {
        /// <summary>同期 bool に詰めて bit を最少にする(切り替えの瞬間、ほかの人には一瞬別の組み合わせが見えることがある)。</summary>
        Bits,
        /// <summary>同期 int(8 bit)に詰める(値が一度に切り替わるので、一瞬のずれはない)。</summary>
        Int,
    }

    public enum AvmpBaseMode
    {
        /// <summary>Descriptor に設定済みの FX/Menu/Params をそのまま使う。</summary>
        UseDescriptor,
        /// <summary>ビルド時に Descriptor の参照を Family の Base で差し替える。</summary>
        OverrideDescriptor,
    }
}
