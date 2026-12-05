using UnityEngine;
using VRC.SDKBase;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// アバタールートに付け、「どの Family のどのバリアントか」を指定するだけのコンポーネント。
    /// ビルド時に NDMF プラグインが MA コンポーネントへ展開し、自身は削除される。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MonakaLabo/AVMP/AVMP Variant")]
    public class AvmpVariantBinding : MonoBehaviour, IEditorOnly
    {
        public AvatarFamily family;
        public string variantId;

        public AvmpVariant Variant => family != null ? family.FindVariant(variantId) : null;
    }
}
