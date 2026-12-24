using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using nadena.dev.modular_avatar.core;
using UnityEditor;

namespace MonakaLabo.AVMP.Editor.Windows
{
    public enum AvmpCardSort { Registered, Name, Bits, References, IncludedFirst }
    public enum AvmpCardInclusion { All, Included, NotIncluded }

    /// <summary>Module カードの検索・絞り込み・並べ替えの条件。</summary>
    [System.Serializable]
    public class AvmpCardQuery
    {
        public string search = "";
        public AvmpCardSort sort = AvmpCardSort.Registered;
        public AvmpCardInclusion inclusion = AvmpCardInclusion.All;
        public bool needPrefab, needMenu, needFx;
        public string tag = "";

        /// <summary>何か絞り込んでいるか(並べ替えは含まない)。</summary>
        public bool IsFiltering => !string.IsNullOrWhiteSpace(search) || inclusion != AvmpCardInclusion.All || needPrefab || needMenu || needFx || !string.IsNullOrEmpty(tag);

        public void ClearFilter()
        {
            search = "";
            inclusion = AvmpCardInclusion.All;
            needPrefab = needMenu = needFx = false;
            tag = "";
        }

        /// <summary>
        /// 条件に合うカードを並べて返す。検索は名前・説明・タグ(大文字小文字を区別しない。空白区切りはすべてを含むもの)。
        /// target は左で選んでいる scene(共通部分なら null)。「入っている」はそのカードに入っているか。
        /// included を渡すと、「入っている」の判定(絞り込み・入っている順)にそれを使う(クリックでカードが動かないように、画面側が固定した状態を渡す)。
        /// </summary>
        public List<AvmpModuleInfo> Apply(AvatarFamily family, AvmpVariant target, IEnumerable<AvmpModuleInfo> infos, System.Func<AvatarModule, bool> included = null)
        {
            included = included ?? (m => AvmpEdit.IsIncluded(family, target, m));
            var words = (search ?? "").Split(new[] { ' ', '　' }, System.StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLowerInvariant()).ToArray();
            var list = infos.Where(i =>
            {
                var m = i.module;
                if (words.Length > 0)
                {
                    var hay = (i.name + "\n" + m.description + "\n" + string.Join("\n", m.tags)).ToLowerInvariant();
                    if (!words.All(hay.Contains)) return false;
                }
                if (inclusion != AvmpCardInclusion.All && included(m) != (inclusion == AvmpCardInclusion.Included)) return false;
                if (needPrefab && m.prefab == null) return false;
                if (needMenu && i.menuParents.Count == 0) return false;
                if (needFx && i.layerCount == 0) return false;
                if (!string.IsNullOrEmpty(tag) && !m.tags.Contains(tag)) return false;
                return true;
            });
            switch (sort)
            {
                case AvmpCardSort.Name: list = list.OrderBy(i => i.name, System.StringComparer.OrdinalIgnoreCase); break;
                case AvmpCardSort.Bits: list = list.OrderByDescending(i => i.syncedBits).ThenByDescending(i => i.totalBits); break;
                case AvmpCardSort.References: list = list.OrderByDescending(i => i.references.Count); break;
                case AvmpCardSort.IncludedFirst: list = list.OrderBy(i => included(i.module) ? 0 : 1); break;
            }
            return list.ToList();
        }
    }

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

        public static AvmpModuleInfo Build(AvatarFamily family, AvatarModule m) =>
            Build(family, m, AvmpEdit.UsedBy(family, m).ToList(), family.AllModules().Count(x => x.name == m.name) > 1);

        static AvmpModuleInfo Build(AvatarFamily family, AvatarModule m, List<AvmpVariant> references, bool duplicateName)
        {
            var (total, synced) = AvmpValidator.ModuleBits(m);
            return new AvmpModuleInfo
            {
                module = m,
                name = m.name,
                totalBits = total,
                syncedBits = synced,
                menuParents = MenuParents(family, m),
                layerCount = LayerCount(m),
                isCommon = family.commonModules.Contains(m),
                references = references,
                duplicateName = duplicateName,
            };
        }

        /// <summary>
        /// アバターに合成されるアニメーターのレイヤーの数。Module の FX と、Prefab の中の MA Merge Animator の分を足す。
        /// </summary>
        public static int LayerCount(AvatarModule m) =>
            m.layers.Where(l => l.controller != null).Sum(l => Count(l.controller))
            + PrefabMergeAnimators(m).Sum(a => Count(a.animator));

        /// <summary>Prefab の中の MA Merge Animator(アニメーターが設定されているもの)。</summary>
        public static IEnumerable<ModularAvatarMergeAnimator> PrefabMergeAnimators(AvatarModule m) =>
            m.prefab == null ? Enumerable.Empty<ModularAvatarMergeAnimator>()
                : AvmpAssetCache.Get(m.prefab, "mergeAnimators", () => m.prefab.GetComponentsInChildren<ModularAvatarMergeAnimator>(true)).Where(a => a != null && a.animator != null);

        static int Count(UnityEngine.RuntimeAnimatorController c)
        {
            if (c is UnityEngine.AnimatorOverrideController o) c = o.runtimeAnimatorController;
            return c is UnityEditor.Animations.AnimatorController ac ? AvmpAssetCache.Get(ac, "layers", () => ac.layers.Length) : (c != null ? 1 : 0);
        }

        public static List<AvmpModuleInfo> BuildAll(AvatarFamily family)
        {
            // scene ごとの有効な Module と、名前の重なりは、Module ごとに数え直さず 1 回で調べる
            var modules = family.AllModules().ToList();
            var enabled = family.variants.Select(v => (variant: v, modules: new HashSet<AvatarModule>(family.ResolveModules(v)))).ToList();
            var duplicates = new HashSet<string>(modules.GroupBy(m => m.name).Where(g => g.Count() > 1).Select(g => g.Key));
            return modules.Select(m => Build(family, m, enabled.Where(e => e.modules.Contains(m)).Select(e => e.variant).ToList(), duplicates.Contains(m.name))).ToList();
        }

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
                foreach (var (inst, path, index) in Installers(m.prefab))
                {
                    if (inst == null) continue;
                    var r = m.menuRetargets?.FirstOrDefault(x => (x.installerPath ?? "") == path && x.installerIndex == index);
                    names.Add(r != null ? LastName(r.targetPath) : inst.installTargetMenu != null ? inst.installTargetMenu.name : RootMenuName);
                }
            }
            return names.Distinct().ToList();
        }

        static List<(ModularAvatarMenuInstaller inst, string path, int index)> Installers(UnityEngine.GameObject prefab) =>
            AvmpAssetCache.Get(prefab, "installers", () => prefab.GetComponentsInChildren<ModularAvatarMenuInstaller>(true)
                .Select(i => (i, AnimationUtility.CalculateTransformPath(i.transform, prefab.transform), System.Array.IndexOf(i.GetComponents<ModularAvatarMenuInstaller>(), i)))
                .ToList());

        static string LastName(string path) =>
            string.IsNullOrEmpty(path) ? RootMenuName : path.Split('/').Last();

        /// <summary>カードの「menu」欄の文字。</summary>
        public string MenuLabel => menuParents.Count == 0 ? "unavailable" : string.Join(", ", menuParents);

        /// <summary>カードの「parameters」欄の文字。</summary>
        public string BitsLabel => $"{totalBits} bits (synced {syncedBits} bits)";
    }
}
