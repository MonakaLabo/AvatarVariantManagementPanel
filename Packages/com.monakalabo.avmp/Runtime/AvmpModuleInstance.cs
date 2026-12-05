using UnityEngine;
using VRC.SDKBase;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// 編集用 scene に置いた Module の Prefab のインスタンスに付ける印。
    /// AVMP はこれで「Module のインスタンス」と「それ以外」を見分ける。ビルド時は、これがあれば Prefab から生成せずにこのインスタンスを使う。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MonakaLabo/AVMP/AVMP Module Instance")]
    public class AvmpModuleInstance : MonoBehaviour, IEditorOnly
    {
        public AvatarModule module;
    }
}
