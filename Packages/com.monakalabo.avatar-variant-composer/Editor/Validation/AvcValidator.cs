using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MonakaLabo.AvatarVariantComposer.Editor.Validation
{
    public enum AvcSeverity
    {
        Info,
        Warning,
        Error,
    }

    public class AvcIssue
    {
        public AvcSeverity severity;
        public string message;
        public Object context;

        public AvcIssue(AvcSeverity severity, string message, Object context = null)
        {
            this.severity = severity;
            this.message = message;
            this.context = context;
        }
    }

    /// <summary>Family 全体を静的に検証する(設計書 6章)。</summary>
    public static class AvcValidator
    {
        public const int MaxSyncedBits = 256;
        public const int MaxMenuControls = 8;

        public static List<AvcIssue> Validate(AvatarFamily family)
        {
            var issues = new List<AvcIssue>();
            if (family == null) return issues;

            var allModules = family.commonModules.Concat(family.variants.SelectMany(v => v.modules))
                .Where(m => m != null).Distinct().ToList();

            CheckSlots(family, allModules, issues);
            CheckParameterConsistency(allModules, issues);
            foreach (var variant in family.variants) CheckVariant(family, variant, issues);

            return issues;
        }

        /// <summary>バリアントの同期ビット数(Base の Expression Parameters を含む)。</summary>
        public static int CountSyncedBits(AvatarFamily family, AvcVariant variant)
        {
            var names = new HashSet<string>();
            var bits = 0;
            foreach (var p in family.ResolveModules(variant).SelectMany(m => m.parameters))
            {
                if (string.IsNullOrEmpty(p.name) || !names.Add(p.name)) continue;
                bits += p.SyncedBits;
            }
            if (family.baseParameters != null && family.baseParameters.parameters != null)
            {
                foreach (var p in family.baseParameters.parameters)
                {
                    if (p == null || !p.networkSynced || !names.Add(p.name)) continue;
                    bits += p.valueType == VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters.ValueType.Bool ? 1 : 8;
                }
            }
            return bits;
        }

        static void CheckSlots(AvatarFamily family, List<AvatarModule> modules, List<AvcIssue> issues)
        {
            var slotIds = new HashSet<string>(family.menuSlots.Select(s => s.id));
            foreach (var m in modules)
            {
                foreach (var e in m.menuEntries.Where(e => !slotIds.Contains(e.slotId)))
                {
                    issues.Add(new AvcIssue(AvcSeverity.Error, $"{m.name}: 存在しない Slot '{e.slotId}' を指しています", m));
                }
            }

            foreach (var slot in family.menuSlots.Where(s => s.menu != null))
            {
                var count = slot.menu.controls.Count + modules.SelectMany(m => m.menuEntries)
                    .Where(e => e.slotId == slot.id && e.menu != null).Sum(e => e.menu.controls.Count);
                if (count > MaxMenuControls)
                {
                    issues.Add(new AvcIssue(AvcSeverity.Warning,
                        $"Slot '{slot.id}' の項目数が最大 {count} 個になります(1階層 {MaxMenuControls} 個まで)", slot.menu));
                }
            }
        }

        static void CheckParameterConsistency(List<AvatarModule> modules, List<AvcIssue> issues)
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
                    issues.Add(new AvcIssue(AvcSeverity.Error, $"パラメータ '{g.Key}' の型が Module 間で異なります({where})", list[0].module));
                }
                else if (list.Select(x => (x.param.defaultValue, x.param.saved, x.param.synced)).Distinct().Count() > 1)
                {
                    issues.Add(new AvcIssue(AvcSeverity.Warning, $"パラメータ '{g.Key}' の既定値/Saved/Synced が Module 間で異なります({where})", list[0].module));
                }
            }
        }

        static void CheckVariant(AvatarFamily family, AvcVariant variant, List<AvcIssue> issues)
        {
            if (string.IsNullOrEmpty(variant.id))
            {
                issues.Add(new AvcIssue(AvcSeverity.Error, $"バリアント '{variant.displayName}' の id が空です", family));
            }

            var bits = CountSyncedBits(family, variant);
            if (bits > MaxSyncedBits)
            {
                issues.Add(new AvcIssue(AvcSeverity.Error, $"{variant.id}: 同期パラメータが {bits}/{MaxSyncedBits} bit で上限を超えています", family));
            }

            foreach (var m in variant.excludedCommon.Where(m => m != null && !family.commonModules.Contains(m)))
            {
                issues.Add(new AvcIssue(AvcSeverity.Warning, $"{variant.id}: '{m.name}' は共通 Module ではないため除外指定は無効です", m));
            }

            var names = new HashSet<string>(family.ResolveModules(variant).SelectMany(m => m.parameters).Select(p => p.name));
            foreach (var o in variant.parameterOverrides.Where(o => !names.Contains(o.name)))
            {
                issues.Add(new AvcIssue(AvcSeverity.Warning, $"{variant.id}: 上書き対象のパラメータ '{o.name}' がどの Module にもありません", family));
            }
        }
    }
}
