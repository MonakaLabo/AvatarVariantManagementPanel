using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>Family の入れ外しの設定(どのカードに何が入っているか、値の上書き)を写す・戻す。履歴で使う。</summary>
    public static class AvmpSettingsSnapshotUtil
    {
        public static AvmpSettingsSnapshot Capture(AvatarFamily family)
        {
            var s = new AvmpSettingsSnapshot { commonModules = family.commonModules.ToList() };
            foreach (var v in family.variants)
            {
                s.variants.Add(new AvmpVariantSettings
                {
                    variantId = v.id,
                    modules = v.modules.ToList(),
                    excludedCommon = v.excludedCommon.ToList(),
                    parameterOverrides = v.parameterOverrides.Select(Copy).ToList(),
                });
            }
            return s;
        }

        /// <summary>
        /// 写しの設定のうち、scene 1 つ分(個別の Module・除外した共通 Module・Parameter の値)に戻す。
        /// 共通 Module の一覧は戻さない(他の scene にも効くので)。写しにその scene が無ければ false。
        /// </summary>
        public static bool RestoreVariant(AvatarFamily family, AvmpVariant v, AvmpSettingsSnapshot s)
        {
            var vs = s?.variants.FirstOrDefault(x => x.variantId == v.id);
            if (vs == null) return false;
            v.modules = vs.modules.ToList();
            v.excludedCommon = vs.excludedCommon.ToList();
            v.parameterOverrides = vs.parameterOverrides.Select(Copy).ToList();
            // 戻した設定で使う Module がライブラリになければ足す
            foreach (var m in v.modules.Where(m => m != null && !family.modules.Contains(m))) family.modules.Add(m);
            EditorUtility.SetDirty(family);
            return true;
        }

        static AvmpParameterOverride Copy(AvmpParameterOverride o) =>
            JsonUtility.FromJson<AvmpParameterOverride>(JsonUtility.ToJson(o));
    }
}
