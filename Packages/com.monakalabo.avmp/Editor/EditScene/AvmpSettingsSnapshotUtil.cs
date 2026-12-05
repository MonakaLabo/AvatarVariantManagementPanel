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

        /// <summary>写しの設定に戻す(Undo できる)。写しにない scene(後から足したもの)はそのまま。</summary>
        public static void Restore(AvatarFamily family, AvmpSettingsSnapshot s, string undoName = "AVMP: 設定を復元する")
        {
            Undo.RecordObject(family, undoName);
            family.commonModules = s.commonModules.ToList();
            foreach (var v in family.variants)
            {
                var vs = s.variants.FirstOrDefault(x => x.variantId == v.id);
                if (vs == null) continue;
                v.modules = vs.modules.ToList();
                v.excludedCommon = vs.excludedCommon.ToList();
                v.parameterOverrides = vs.parameterOverrides.Select(Copy).ToList();
            }
            // 戻した設定で使う Module がライブラリになければ足す
            foreach (var m in family.commonModules.Concat(family.variants.SelectMany(v => v.modules)))
            {
                if (m != null && !family.modules.Contains(m)) family.modules.Add(m);
            }
            EditorUtility.SetDirty(family);
        }

        static AvmpParameterOverride Copy(AvmpParameterOverride o) =>
            JsonUtility.FromJson<AvmpParameterOverride>(JsonUtility.ToJson(o));
    }
}
