using System;

namespace MonakaLabo.AVMP
{
    /// <summary>状態の Module が持つ、BlendShape 1 つの値。</summary>
    [Serializable]
    public class AvmpBlendShapeValue
    {
        public string name;
        public float value;
    }

    /// <summary>状態の Module が持つ、マテリアルのスロット 1 つ。</summary>
    [Serializable]
    public class AvmpMaterialSlot
    {
        public int index;
        public UnityEngine.Material material;
    }
}
