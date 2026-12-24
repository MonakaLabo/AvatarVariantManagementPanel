using System.Collections.Generic;
using UnityEngine;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// 1ギミック分の「パラメータ + レイヤー + メニュー + 付随Prefab」の束。
    /// 標準機能・共通ギミック・衣装トグルのどれも Module として表す。
    /// </summary>
    [CreateAssetMenu(menuName = "MonakaLabo/AVMP/Module", fileName = "NewModule")]
    public class AvatarModule : ScriptableObject
    {
        [TextArea] public string description;
        public List<string> tags = new List<string>();

        public List<AvmpParameter> parameters = new List<AvmpParameter>();
        public List<AvmpLayer> layers = new List<AvmpLayer>();
        public List<AvmpMenuEntry> menuEntries = new List<AvmpMenuEntry>();

        [Tooltip("任意。ビルド時にアバター直下へ生成する Prefab(MA 利用の外部ギミックなど)")]
        public GameObject prefab;

        [Tooltip("任意。Prefab を生成する時の名前(空欄なら Prefab の名前)")]
        public string prefabObjectName;

        [Tooltip("任意。Prefab を生成する親(アバタールートからのパス。空欄ならアバター直下)")]
        public string prefabParentPath;

        [Tooltip("Prefab 内の MA Menu Installer の配置先(Menu 名のパス)")]
        public List<AvmpMenuRetarget> menuRetargets = new List<AvmpMenuRetarget>();

        [Tooltip("Prefab の中からアバター側の物への参照。置くときに、そのアバターの同じパスの物につなぎ直す")]
        public List<AvmpAvatarReference> avatarReferences = new List<AvmpAvatarReference>();

        [Tooltip("編集用 scene で、Scene ビューの表示だけを隠す(Hierarchy の目のアイコン)。ビルドには影響しない")]
        public bool hideWhileEditing;

        [Header("子 Module")]
        [Tooltip("任意。この Module が子 Module なら親の Module(親の Prefab の中の GameObject 1 つを有効・無効にする)")]
        public AvatarModule parent;

        [Tooltip("子 Module の時、対象の GameObject の、親の Prefab のルートからのパス")]
        public string partPath;

        [Tooltip("アバター本体の部分(最初から付いている服など)をまとめる親か。子 Module の部分は、scene のアバターのルートから探す")]
        public bool avatarParts;

        [Tooltip("アバター本体の部分をまとめる親の時、元のアバターの Prefab(参照するだけで、配置はしない)")]
        public GameObject avatarPrefab;

        [Header("状態の Module")]
        [Tooltip("子 Module の時、部分を消すのではなく、BlendShape・マテリアルの値を書き込む Module か(無効にすると Prefab の値に戻す)")]
        public bool stateOnly;

        [Tooltip("状態の Module の時、書き込む BlendShape の値")]
        public List<AvmpBlendShapeValue> blendShapes = new List<AvmpBlendShapeValue>();

        [Tooltip("状態の Module の時、書き込むマテリアル(スロットごと)")]
        public List<AvmpMaterialSlot> materials = new List<AvmpMaterialSlot>();

        [Header("出し入れのトグル")]
        [Tooltip("衣装メニューウィザードで作った出し入れ(ビルド時に MA のトグルにする)")]
        public List<AvmpGeneratedToggle> toggles = new List<AvmpGeneratedToggle>();

        [Tooltip("排他の組の同期のしかた(bit を最少にするか、int で一瞬のずれなく同期するか)")]
        public AvmpTogglePackMode togglePackMode = AvmpTogglePackMode.Bits;

        /// <summary>状態の Module(部分の値を書き込む子 Module)か。</summary>
        public bool IsState => stateOnly && parent != null;

        /// <summary>子 Module(親の Prefab の中の 1 部分)か。</summary>
        public bool IsChild => parent != null;

        /// <summary>アバター本体の部分をまとめる親か(子 Module の部分パスはアバターのルートから)。</summary>
        public bool IsAvatarParts => avatarParts && prefab == null;
    }
}
