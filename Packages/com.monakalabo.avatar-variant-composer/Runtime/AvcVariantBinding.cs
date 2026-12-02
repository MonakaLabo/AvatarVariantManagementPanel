using UnityEngine;
using VRC.SDKBase;

namespace MonakaLabo.AvatarVariantComposer
{
    /// <summary>
    /// アバタールートに付け、「どの Family のどのバリアントか」を指定するだけのコンポーネント。
    /// ビルド時に NDMF プラグインが MA コンポーネントへ展開し、自身は削除される。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("AvatarVariantComposer/AVC Variant")]
    public class AvcVariantBinding : MonoBehaviour, IEditorOnly
    {
        public AvatarFamily family;
        public string variantId;

        public AvcVariant Variant => family != null ? family.FindVariant(variantId) : null;
    }
}
