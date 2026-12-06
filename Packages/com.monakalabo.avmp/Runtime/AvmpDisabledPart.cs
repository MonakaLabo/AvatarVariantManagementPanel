using UnityEngine;
using VRC.SDKBase;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// 編集用 scene で、無効な子 Module の部分(親の Prefab の中の GameObject)に付ける印。
    /// AVMP はこの部分を非表示・EditorOnly にして、元の状態をここに持つ。子 Module を有効に戻すと元に戻して外す。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MonakaLabo/AVMP/AVMP Disabled Part")]
    public class AvmpDisabledPart : MonoBehaviour, IEditorOnly
    {
        public AvatarModule module;
        [Tooltip("無効にする前に表示していたか")]
        public bool wasActive = true;
        [Tooltip("無効にする前の Tag")]
        public string previousTag = "Untagged";
    }
}
