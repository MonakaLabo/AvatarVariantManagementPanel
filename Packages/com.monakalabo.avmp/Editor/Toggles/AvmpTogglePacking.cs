using System.Collections.Generic;
using System.Linq;

namespace MonakaLabo.AVMP.Editor.Toggles
{
    /// <summary>排他の組 1 つ(どれか 1 つを表示するか、どれも表示しない)。</summary>
    public class AvmpToggleGroup
    {
        public string name;
        public readonly List<AvmpGeneratedToggle> members = new List<AvmpGeneratedToggle>();
        /// <summary>状態の数(どれも表示しない + 項目の数)。</summary>
        public int Radix => members.Count + 1;
        /// <summary>最初の状態(最初に表示する項目の番号。1 から。どれも表示しないなら 0)。</summary>
        public int DefaultIndex => members.FindIndex(m => m.defaultOn) + 1;
        /// <summary>Menu で操作する、同期しない int の名前。</summary>
        public string localParameter;
    }

    /// <summary>
    /// まとめて詰める組(1 つ以上)。組の状態を混合基数で 1 つの番号にして、その番号を 2 進数の bool か、int 1 つで同期する。
    /// 番号 = Σ 組の状態 × (それより前の組の状態の数の積)。
    /// </summary>
    public class AvmpTogglePack
    {
        public readonly List<AvmpToggleGroup> groups = new List<AvmpToggleGroup>();
        /// <summary>番号を 2 進数で持つ同期 bool の名前(int で同期するときは空)。</summary>
        public readonly List<string> bits = new List<string>();
        /// <summary>番号を持つ同期 int の名前(bool で同期するときは null)。</summary>
        public string intParameter;
        public bool UsesInt => intParameter != null;
        /// <summary>同期ビット数。</summary>
        public int SyncedBits => UsesInt ? 8 : bits.Count;
        /// <summary>番号の数(組の状態の数の積)。</summary>
        public int States => groups.Aggregate(1, (a, g) => a * g.Radix);
        public int DefaultCode => Encode(groups.Select(g => g.DefaultIndex).ToArray());

        public int Encode(int[] digits)
        {
            int code = 0, scale = 1;
            for (var i = 0; i < groups.Count; i++)
            {
                code += digits[i] * scale;
                scale *= groups[i].Radix;
            }
            return code;
        }

        public int[] Decode(int code)
        {
            var digits = new int[groups.Count];
            for (var i = 0; i < groups.Count; i++)
            {
                digits[i] = code % groups[i].Radix;
                code /= groups[i].Radix;
            }
            return digits;
        }
    }

    /// <summary>
    /// 排他の組を、同期ビットが最も少なくなるように詰める。
    /// 状態の数が 2 の累乗でない組(3 択なら 4 通りのうち 1 つが余る)をまとめると、余りを分け合えて bit が減る。
    /// 例: 3 択(4 状態)の組が 3 つ → 組ごとなら 2+2+2 = 6 bit、まとめると 4×4×4 = 64 状態 → 6 bit。
    ///     2 択(3 状態)の組が 3 つ → 組ごとなら 2+2+2 = 6 bit、まとめると 3×3×3 = 27 状態 → 5 bit。
    /// FX の状態の数が増えすぎないよう、1 つにまとめるのは 256 状態(8 bit)まで。
    /// </summary>
    public static class AvmpTogglePacking
    {
        public const int MaxStates = 256;

        public static int Bits(int states)
        {
            var bits = 0;
            while ((1 << bits) < states) bits++;
            return bits;
        }

        /// <summary>Module のトグルの組(同じ group の名前のトグルが 1 つの組。group が空のトグルは組にしない)。</summary>
        public static List<AvmpToggleGroup> Groups(AvatarModule module) => Groups(module, module.toggles);

        public static List<AvmpToggleGroup> Groups(AvatarModule module, IEnumerable<AvmpGeneratedToggle> toggles)
        {
            var groups = new List<AvmpToggleGroup>();
            foreach (var t in toggles.Where(t => !string.IsNullOrEmpty(t.group)))
            {
                var g = groups.FirstOrDefault(x => x.name == t.group);
                if (g == null)
                {
                    groups.Add(g = new AvmpToggleGroup { name = t.group, localParameter = $"AVMP/{module.name}/{t.group}" });
                }
                g.members.Add(t);
            }
            return groups;
        }

        /// <summary>
        /// scene で作るトグル。無効にした子 Module の部分しか出し入れしないトグルは、ビルドで作らないので除く
        /// (family か variant が null なら全部)。
        /// </summary>
        public static List<AvmpGeneratedToggle> ActiveToggles(AvatarFamily family, AvatarModule module, AvmpVariant variant) =>
            ActiveToggles(family, module, variant, module?.toggles);

        public static List<AvmpGeneratedToggle> ActiveToggles(AvatarFamily family, AvatarModule module, AvmpVariant variant, List<AvmpGeneratedToggle> toggles)
        {
            if (module == null || toggles == null) return new List<AvmpGeneratedToggle>();
            if (family == null || variant == null) return toggles;
            var active = new HashSet<AvatarModule>(family.ResolveModules(variant));
            var off = family.Children(module).Where(c => !c.IsState && !active.Contains(c) && !string.IsNullOrEmpty(c.partPath)).Select(c => c.partPath).ToList();
            if (off.Count == 0) return toggles;
            bool Gone(string p) => off.Any(o => p == o || p.StartsWith(o + "/"));
            return toggles.Where(t => t.AllParts().Any(p => !Gone(p))).ToList();
        }

        /// <summary>分け方を全部試す組の数の上限(これより多ければ、順に足していく)。</summary>
        public const int ExhaustiveLimit = 9;

        /// <summary>組を詰める。bool の名前は「AVMP/{Module 名}/#{番号}」。</summary>
        public static List<AvmpTogglePack> Pack(AvatarModule module, List<AvmpToggleGroup> groups) => Pack(module, groups, module.togglePackMode);

        /// <summary>
        /// 組を詰める。Bits: 同期 bool「AVMP/{Module 名}/#{番号}」の数を最少にする。
        /// Int: 同期 int「AVMP/{Module 名}/#{番号}」(1 つ 256 通りまで)の数を最少にする。
        /// </summary>
        public static List<AvmpTogglePack> Pack(AvatarModule module, List<AvmpToggleGroup> groups, AvmpTogglePackMode mode)
        {
            var useInt = mode == AvmpTogglePackMode.Int;
            var parts = groups.Count <= ExhaustiveLimit ? BestPartition(groups, useInt) : useInt ? FirstFit(groups) : Greedy(groups);
            var packs = parts.Select(list =>
            {
                var p = new AvmpTogglePack();
                p.groups.AddRange(list.OrderBy(groups.IndexOf));
                return p;
            }).OrderBy(p => groups.IndexOf(p.groups[0])).ToList();
            var n = 0;
            foreach (var p in packs)
            {
                if (useInt) p.intParameter = $"AVMP/{module.name}/#{n++}";
                else for (var b = 0; b < Bits(p.States); b++) p.bits.Add($"AVMP/{module.name}/#{n++}");
            }
            return packs;
        }

        /// <summary>
        /// 分け方を全部試して、bit の合計が最も少ないもの(同じなら FX の状態の合計が少ないもの)。
        /// 2 の累乗の状態数の組は、まとめても得をしないので 1 つずつにする。
        /// </summary>
        static List<List<AvmpToggleGroup>> BestPartition(List<AvmpToggleGroup> groups, bool useInt)
        {
            bool PowerOfTwo(int x) => (x & (x - 1)) == 0;
            // int は 1 つ 8 bit なので、2 の累乗の組もまとめた方が得
            var result = useInt ? new List<List<AvmpToggleGroup>>() : groups.Where(g => PowerOfTwo(g.Radix)).Select(g => new List<AvmpToggleGroup> { g }).ToList();
            var rest = useInt ? groups.ToList() : groups.Where(g => !PowerOfTwo(g.Radix)).ToList();
            List<List<AvmpToggleGroup>> best = null;
            int bestBits = int.MaxValue, bestStates = int.MaxValue;
            var current = new List<List<AvmpToggleGroup>>();
            var products = new List<int>();
            void Search(int i)
            {
                if (i == rest.Count)
                {
                    var bits = useInt ? products.Count * 8 : products.Sum(Bits);
                    var states = products.Sum();
                    if (bits < bestBits || (bits == bestBits && states < bestStates))
                    {
                        bestBits = bits;
                        bestStates = states;
                        best = current.Select(l => l.ToList()).ToList();
                    }
                    return;
                }
                var g = rest[i];
                for (var k = 0; k < current.Count; k++)
                {
                    if (products[k] * g.Radix > MaxStates) continue;
                    current[k].Add(g);
                    products[k] *= g.Radix;
                    Search(i + 1);
                    products[k] /= g.Radix;
                    current[k].RemoveAt(current[k].Count - 1);
                }
                current.Add(new List<AvmpToggleGroup> { g });
                products.Add(g.Radix);
                Search(i + 1);
                current.RemoveAt(current.Count - 1);
                products.RemoveAt(products.Count - 1);
            }
            Search(0);
            if (best != null) result.AddRange(best);
            return result;
        }

        /// <summary>組が多いとき(int): 状態の多い組から、入る最初の int に入れる。</summary>
        static List<List<AvmpToggleGroup>> FirstFit(List<AvmpToggleGroup> groups)
        {
            var packs = new List<(List<AvmpToggleGroup> list, int states)>();
            foreach (var g in groups.OrderByDescending(g => g.Radix).ThenBy(groups.IndexOf))
            {
                var k = packs.FindIndex(p => p.states * g.Radix <= MaxStates);
                if (k < 0) packs.Add((new List<AvmpToggleGroup> { g }, g.Radix));
                else
                {
                    packs[k].list.Add(g);
                    packs[k] = (packs[k].list, packs[k].states * g.Radix);
                }
            }
            return packs.Select(p => p.list).ToList();
        }

        /// <summary>組が多いとき: 状態の多い組から、bit の増え方がいちばん少ない所に入れる(同じならまとめる)。</summary>
        static List<List<AvmpToggleGroup>> Greedy(List<AvmpToggleGroup> groups)
        {
            var packs = new List<(List<AvmpToggleGroup> list, int states)>();
            foreach (var g in groups.OrderByDescending(g => g.Radix).ThenBy(groups.IndexOf))
            {
                var best = -1;
                var bestCost = Bits(g.Radix);
                for (var k = 0; k < packs.Count; k++)
                {
                    var states = packs[k].states * g.Radix;
                    if (states > MaxStates) continue;
                    var cost = Bits(states) - Bits(packs[k].states);
                    if (cost <= bestCost && (best < 0 || cost < bestCost))
                    {
                        best = k;
                        bestCost = cost;
                    }
                }
                if (best < 0) packs.Add((new List<AvmpToggleGroup> { g }, g.Radix));
                else
                {
                    packs[best].list.Add(g);
                    packs[best] = (packs[best].list, packs[best].states * g.Radix);
                }
            }
            return packs.Select(p => p.list).ToList();
        }

        /// <summary>組ごとに 2 進数にしたときの bit 数(比べる用)。</summary>
        public static int SeparateBits(IEnumerable<AvmpToggleGroup> groups) => groups.Sum(g => Bits(g.Radix));

        /// <summary>組の項目を 1 つずつ bool にしたときの bit 数(比べる用)。</summary>
        public static int NaiveBits(IEnumerable<AvmpToggleGroup> groups) => groups.Sum(g => g.members.Count);
    }
}
