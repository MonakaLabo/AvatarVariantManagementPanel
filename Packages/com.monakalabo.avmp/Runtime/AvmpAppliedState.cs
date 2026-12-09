using UnityEngine;
using VRC.SDKBase;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// 編集用 scene で、状態の Module の値(BlendShape・マテリアル)を書き込んだ GameObject に付ける印。
    /// 印のある GameObject だけ、Module を無効にしたときに Prefab の値に戻す(scene で直接弄った値は触らない)。
    /// </summary>
    [AddComponentMenu("MonakaLabo/AVMP/AVMP Applied State")]
    public class AvmpAppliedState : MonoBehaviour, IEditorOnly
    {
        public AvatarModule module;
    }
}
