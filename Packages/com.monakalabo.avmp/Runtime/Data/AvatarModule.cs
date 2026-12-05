using System.Collections.Generic;
using UnityEngine;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// 1ギミック分の「パラメータ + レイヤー + メニュー + 付随Prefab」の束。
    /// 標準機能・共通ギミック・衣装トグルのどれも Module として表す。
    /// </summary>
    [CreateAssetMenu(menuName = "AVMP/Module", fileName = "NewModule")]
    public class AvatarModule : ScriptableObject
    {
        [TextArea] public string description;
        public List<string> tags = new List<string>();

        public List<AvmpParameter> parameters = new List<AvmpParameter>();
        public List<AvmpLayer> layers = new List<AvmpLayer>();
        public List<AvmpMenuEntry> menuEntries = new List<AvmpMenuEntry>();

        [Tooltip("任意。ビルド時にアバター直下へ生成する Prefab(MA 利用の外部ギミックなど)")]
        public GameObject prefab;

        [Tooltip("任意。Prefab を生成する時の名前(空欄なら Prefab の名前)。FX の animation が参照するパスを保つために使う")]
        public string prefabObjectName;

        [Tooltip("任意。Prefab を生成する親(アバタールートからのパス。空欄ならアバター直下)")]
        public string prefabParentPath;

        [Tooltip("Prefab 内の MA Menu Installer の配置先(Menu 名のパス)。統合で自動的に設定される。ビルド時にアバターの Menu から検索して付け替える")]
        public List<AvmpMenuRetarget> menuRetargets = new List<AvmpMenuRetarget>();
    }
}
