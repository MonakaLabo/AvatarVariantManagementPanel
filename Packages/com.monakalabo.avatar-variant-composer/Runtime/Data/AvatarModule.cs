using System.Collections.Generic;
using UnityEngine;

namespace MonakaLabo.AvatarVariantComposer
{
    /// <summary>
    /// 1ギミック分の「パラメータ + レイヤー + メニュー + 付随Prefab」の束。
    /// 標準機能・共通ギミック・衣装トグルのどれも Module として表す。
    /// </summary>
    [CreateAssetMenu(menuName = "AvatarVariantComposer/Module", fileName = "NewModule")]
    public class AvatarModule : ScriptableObject
    {
        [TextArea] public string description;
        public List<string> tags = new List<string>();

        public List<AvcParameter> parameters = new List<AvcParameter>();
        public List<AvcLayer> layers = new List<AvcLayer>();
        public List<AvcMenuEntry> menuEntries = new List<AvcMenuEntry>();

        [Tooltip("任意。ビルド時にアバター直下へ生成する Prefab(MA対応の外部ギミックなど)")]
        public GameObject prefab;
    }
}
