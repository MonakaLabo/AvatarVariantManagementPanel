using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Validation
{
    public enum AvmpSeverity
    {
        Info,
        Warning,
        Error,
    }

    public class AvmpIssue
    {
        public AvmpSeverity severity;
        public string message;
        public Object context;

        public AvmpIssue(AvmpSeverity severity, string message, Object context = null)
        {
            this.severity = severity;
            this.message = message;
            this.context = context;
        }
    }

    /// <summary>Family 全体を静的に検証する(設計書 6章)。</summary>
    public static class AvmpValidator
    {
        public const int MaxSyncedBits = 256;
        public const int MaxMenuControls = 8;

        public static List<AvmpIssue> Validate(AvatarFamily family)
        {
            var issues = new List<AvmpIssue>();
            if (family == null) return issues;

            var allModules = family.AllModules().ToList();

            CheckSlots(family, allModules, issues);
            CheckParameterConsistency(allModules, issues);
            foreach (var variant in family.variants) CheckVariant(family, variant, issues);
            CheckBlueprints(family, issues);
            EditScene.AvmpEditSceneCheck.Check(family, issues);

            return issues;
        }

        /// <summary>
        /// バリアントの同期ビット数。Module(定義 + Prefab 内の MA)、Base または scene の Expression Parameters、
        /// scene のアバターに直接置いた MA を、同じ名前は1回だけ数える。
        /// </summary>
        public static int CountSyncedBits(AvatarFamily family, AvmpVariant variant) =>
            Sum(SceneSources(family, variant), _ => true);

        /// <summary>
        /// 推定のビット数 = AVMP が数えた分 + 前回のビルドで数えきれなかった分(VRCFury などが足した分)。
        /// まだビルドしていなければ、AVMP が数えた分(最低値)。
        /// </summary>
        public static int EstimateSyncedBits(int counted, AvmpVariant variant) => counted + (variant.UncountedBits ?? 0);

        public static int EstimateSyncedBits(AvatarFamily family, AvmpVariant variant) => EstimateSyncedBits(CountSyncedBits(family, variant), variant);

        /// <summary>scene の合計のうち、共通部分以外(個別 Module・scene 側のパラメータ)が足すビット数。</summary>
        public static int CountIndividualSyncedBits(AvatarFamily family, AvmpVariant variant) => CountSceneBits(family, variant).individual;

        /// <summary>scene のビット数の合計(CountSyncedBits)と、そのうち共通部分以外の分。1 回で両方を数える。</summary>
        public static (int total, int individual) CountSceneBits(AvatarFamily family, AvmpVariant variant)
        {
            var sources = SceneSources(family, variant).ToList();
            return (Sum(sources, _ => true), Sum(sources, common => !common));
        }

        /// <summary>共通部分の同期ビット数(Base の Expression Parameters + 共通 Module)。</summary>
        public static int CountCommonSyncedBits(AvatarFamily family)
        {
            var sources = family.commonModules.Where(m => m != null)
                .SelectMany(m => AvmpHierarchyParameters.OfModule(m)).Select(p => (p, true))
                .Concat(AvmpHierarchyParameters.From(family.baseParameters).Select(p => (p, true)));
            return Sum(sources, _ => true);
        }

        /// <summary>Module 1つのビット数(Prefab 内の MA を含む)。total は全部を同期したとき、synced は実際に同期するもの。</summary>
        public static (int total, int synced) ModuleBits(AvatarModule m)
        {
            int total = 0, synced = 0;
            var names = new HashSet<string>();
            foreach (var p in AvmpHierarchyParameters.OfModule(m))
            {
                if (string.IsNullOrEmpty(p.name) || !names.Add(p.name)) continue;
                total += p.type == AvmpParameterType.Bool ? 1 : 8;
                synced += p.SyncedBits;
            }
            return (total, synced);
        }

        /// <summary>
        /// scene のパラメータの出どころを順に返す(common = 共通部分から来たもの)。
        /// Base は「Base で差し替える」なら Family の Base、そうでなければ scene の Descriptor(未確認なら Family の Base)。
        /// </summary>
        static IEnumerable<(AvmpParameter p, bool common)> SceneSources(AvatarFamily family, AvmpVariant variant)
        {
            var excluded = new HashSet<AvatarModule>(variant.excludedCommon);
            foreach (var m in family.commonModules.Where(m => m != null && !excluded.Contains(m)))
            {
                foreach (var p in AvmpHierarchyParameters.OfModule(m, variant, family)) yield return (p, true);
            }

            var useFamilyBase = family.baseMode == AvmpBaseMode.OverrideDescriptor && family.baseParameters != null
                                || variant.sceneDescriptorParameters == null;
            var baseParams = useFamilyBase ? family.baseParameters : variant.sceneDescriptorParameters;
            foreach (var p in AvmpHierarchyParameters.From(baseParams)) yield return (p, useFamilyBase);

            foreach (var m in variant.modules.Where(m => m != null && !family.commonModules.Contains(m)))
            {
                foreach (var p in AvmpHierarchyParameters.OfModule(m, variant, family)) yield return (p, false);
            }
            foreach (var p in variant.sceneParameters) yield return (p, false);
        }

        // 同じ名前は最初の1回だけ数え、filter に合うものを足す
        static int Sum(IEnumerable<(AvmpParameter p, bool common)> sources, System.Func<bool, bool> filter)
        {
            var names = new HashSet<string>();
            var bits = 0;
            foreach (var (p, common) in sources)
            {
                if (p == null || string.IsNullOrEmpty(p.name) || !names.Add(p.name)) continue;
                if (filter(common)) bits += p.SyncedBits;
            }
            return bits;
        }

        /// <summary>scene ごとの Blueprint ID(最後に確認した値)の重複・未設定。</summary>
        static void CheckBlueprints(AvatarFamily family, List<AvmpIssue> issues)
        {
            string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
            foreach (var g in family.variants.Where(v => !string.IsNullOrEmpty(v.knownBlueprintId)).GroupBy(v => v.knownBlueprintId).Where(g => g.Count() > 1))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                    $"{string.Join(", ", g.Select(Label))} のアバターが同じ Blueprint ID({g.Key})です。このままアップロードすると、後からアップロードした衣装で上書きされます。" +
                    "片方の scene の Blueprint ID を外して(scene カードを右クリック →「Blueprint ID を外す」)、新しいアバターとしてアップロードしてください。"));
            }
            foreach (var v in family.variants.Where(v => !string.IsNullOrEmpty(v.blueprintCheckedAt) && string.IsNullOrEmpty(v.knownBlueprintId)))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Info, $"{Label(v)}: Blueprint ID が未割り当てです(初回アップロード時に自動割り当て)。"));
            }
        }

        static void CheckSlots(AvatarFamily family, List<AvatarModule> modules, List<AvmpIssue> issues)
        {
            var slotIds = new HashSet<string>(family.menuSlots.Select(s => s.id));
            foreach (var m in modules)
            {
                foreach (var e in m.menuEntries.Where(e => !string.IsNullOrEmpty(e.slotId) && !slotIds.Contains(e.slotId)))
                {
                    issues.Add(new AvmpIssue(AvmpSeverity.Error, $"{m.name}: 存在しない Slot '{e.slotId}' を指定しています", m));
                }
            }

            foreach (var slot in family.menuSlots.Where(s => s.menu != null))
            {
                var count = slot.menu.controls.Count + modules.SelectMany(m => m.menuEntries)
                    .Where(e => e.slotId == slot.id && e.menu != null).Sum(e => e.menu.controls.Count);
                if (count > MaxMenuControls)
                {
                    issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                        $"Slot '{slot.id}' の項目数が最大 {count} 個になります({MaxMenuControls} 個まで)", slot.menu));
                }
            }
        }

        static void CheckParameterConsistency(List<AvatarModule> modules, List<AvmpIssue> issues)
        {
            var defs = modules
                .SelectMany(m => m.parameters.Where(p => !string.IsNullOrEmpty(p.name)).Select(p => (module: m, param: p)))
                .GroupBy(x => x.param.name);

            foreach (var g in defs)
            {
                var list = g.ToList();
                if (list.Count < 2) continue;
                var where = string.Join(", ", list.Select(x => x.module.name));
                if (list.Select(x => x.param.type).Distinct().Count() > 1)
                {
                    issues.Add(new AvmpIssue(AvmpSeverity.Error, $"Parameter '{g.Key}' の型が Module 間で異なります({where})", list[0].module));
                }
                else if (list.Select(x => (x.param.defaultValue, x.param.saved, x.param.synced)).Distinct().Count() > 1)
                {
                    issues.Add(new AvmpIssue(AvmpSeverity.Warning, $"Parameter '{g.Key}' の Default/Saved/Synced が Module 間で異なります({where})", list[0].module));
                }
            }
        }

        static void CheckVariant(AvatarFamily family, AvmpVariant variant, List<AvmpIssue> issues)
        {
            if (string.IsNullOrEmpty(variant.id))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Error, $"Variant '{variant.displayName}' の ID が空です", family));
            }

            var bits = CountSyncedBits(family, variant);
            if (bits > MaxSyncedBits)
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Error, $"{variant.id}: Synced Parameter が {bits}/{MaxSyncedBits} bit で上限を超えています", family));
            }
            else if (variant.UncountedBits.HasValue && EstimateSyncedBits(bits, variant) > MaxSyncedBits)
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                    $"{variant.id}: Synced Parameter が推定 {EstimateSyncedBits(bits, variant)}/{MaxSyncedBits} bit で上限を超えそうです(AVMP の自動集計 {bits} bits + 前回のビルドで VRCFury などが追加した {variant.UncountedBits.Value} bits)", family));
            }

            foreach (var m in variant.excludedCommon.Where(m => m != null && !family.commonModules.Contains(m)))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning, $"{variant.id}: '{m.name}' は共通 Module ではない為、無効化指定は無効です", m));
            }

            var names = new HashSet<string>(family.ResolveModules(variant).SelectMany(m => m.parameters).Select(p => p.name));
            foreach (var o in variant.parameterOverrides.Where(o => !names.Contains(o.name)))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning, $"{variant.id}: 上書き対象の Parameter '{o.name}' がどの Module にもありません", family));
            }
        }
    }
}
