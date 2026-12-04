using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using nadena.dev.modular_avatar.core;
using UnityEditor;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>Module のカードに出す情報。</summary>
    public class AvmpModuleInfo
    {
        public AvatarModule module;
        public string name;
        public int totalBits;
        public int syncedBits;
        /// <summary>メニューを入れる先(親メニュー)の名前。空ならメニューなし(unavailable)。</summary>
        public List<string> menuParents = new List<string>();
        public int layerCount;
        public bool isCommon;
        /// <summary>この Module が入っている scene(共通なら除外していない scene)。</summary>
        public List<AvmpVariant> references = new List<AvmpVariant>();
        /// <summary>同じ名前の Module が Family に他にもある。</summary>
        public bool duplicateName;

        public const string RootMenuName = "ルート";

        public static AvmpModuleInfo Build(AvatarFamily family, AvatarModule m)
        {
            var (total, synced) = AvmpValidator.ModuleBits(m);
            return new AvmpModuleInfo
            {
                module = m,
                name = m.name,
                totalBits = total,
                syncedBits = synced,
                menuParents = MenuParents(family, m),
                layerCount = m.layers.Count(l => l.controller != null),
                isCommon = family.commonModules.Contains(m),
                references = AvmpEdit.UsedBy(family, m).ToList(),
                duplicateName = family.AllModules().Count(x => x.name == m.name) > 1,
            };
        }

        public static List<AvmpModuleInfo> BuildAll(AvatarFamily family) =>
            family.AllModules().Select(m => Build(family, m)).ToList();

        /// <summary>
        /// メニュー項目と、Prefab 内の Menu Installer が入る先の名前。
        /// Slot なら Slot のメニューの名前、階層指定なら最後のサブメニューの名前、空ならルート。
        /// </summary>
        public static List<string> MenuParents(AvatarFamily family, AvatarModule m)
        {
            var names = new List<string>();
            foreach (var e in m.menuEntries.Where(e => e.menu != null))
            {
                if (!string.IsNullOrEmpty(e.slotId))
                {
                    var slot = family.FindSlot(e.slotId);
                    names.Add(slot?.menu != null ? slot.menu.name : slot?.displayName ?? e.slotId);
                }
                else names.Add(LastName(e.targetPath));
            }
            if (m.prefab != null)
            {
                // Prefab 内の Menu Installer。付け替えの記録があればその階層、なければ指しているメニュー(空ならルート)
                foreach (var inst in m.prefab.GetComponentsInChildren<ModularAvatarMenuInstaller>(true))
                {
                    var path = AnimationUtility.CalculateTransformPath(inst.transform, m.prefab.transform);
                    var index = System.Array.IndexOf(inst.GetComponents<ModularAvatarMenuInstaller>(), inst);
                    var r = m.menuRetargets?.FirstOrDefault(x => (x.installerPath ?? "") == path && x.installerIndex == index);
                    names.Add(r != null ? LastName(r.targetPath) : inst.installTargetMenu != null ? inst.installTargetMenu.name : RootMenuName);
                }
            }
            return names.Distinct().ToList();
        }

        static string LastName(string path) =>
            string.IsNullOrEmpty(path) ? RootMenuName : path.Split('/').Last();

        /// <summary>カードの「menu」欄の文字。</summary>
        public string MenuLabel => menuParents.Count == 0 ? "unavailable" : string.Join(", ", menuParents);

        /// <summary>カードの「parameters」欄の文字。</summary>
        public string BitsLabel => $"{totalBits} bits (synced {syncedBits} bits)";
    }
}
