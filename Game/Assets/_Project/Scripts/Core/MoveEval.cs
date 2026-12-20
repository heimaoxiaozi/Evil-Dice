using System.Collections.Generic;
using System.Linq;

namespace DiceCombat
{
    /// 一个招式（由牌型决定）。
    public class Move
    {
        public int rank;              // 0 散点 1 对子 2 顺子 3 豹子
        public string name;
        public int damage;            // 单下伤害（连击时为第一下）
        public int[] hits;            // 连击的每一下；null = 单下
        public bool pierce, stun, counter, unbreakable, extraNext, special;
        public List<int> used = new List<int>();   // 用到的骰子索引
        public string note;           // 额外说明（例如「10 当 4」）

        public static readonly string[] RankName = { "散点", "对子", "顺子", "豹子" };
        public string RankLabel => RankName[rank];
        public int Total => hits != null ? hits.Sum() : damage;
        public int Power => rank * 100 + Total + (counter ? 50 : 0);
        public string DamageText => counter ? "反弹 10" : hits != null ? string.Join("+", hits) : damage.ToString();
    }

    /// 牌型 → 招式。规则与网页原型一致。
    public static class MoveEval
    {
        /// faces[i] 对应骰子 i；只从 candidates 里挑（已排除盾和被封印的骰子）。
        /// coreSides：你的骰是几面骰（第 0 颗是你的骰）。大于 6 时才有「重锤」「巨人一击」。
        public static Move Best(IReadOnlyList<Face> faces, IEnumerable<int> candidates, int coreSides = 6)
        {
            var idx = candidates.Where(i => faces[i].CanCombo).ToList();   // 骷髅等特殊面不参与组招式
            if (idx.Count == 0) return null;
            var best0 = BestCombo(faces, idx);
            // 大点数折算：你的骰 7 以上，凑招式时可以减 6 来算（7 当 1 … 12 当 6）；散点、盾、砸骰仍用大数字
            if (coreSides > 6 && idx.Contains(0) && faces[0].IsNumber && faces[0].value >= 7)
            {
                int v0 = faces[0].value;
                var folded = new List<Face>(faces); folded[0] = Face.Num(v0 - 6);
                var fm = BestCombo(folded, idx);
                if (fm != null && fm.rank >= 1 && fm.used.Contains(0) && (best0 == null || fm.rank > best0.rank || (fm.rank == best0.rank && fm.Power > best0.Power)))
                { fm.note = $"{v0} 当 {v0 - 6}"; best0 = fm; }
            }
            // 大骰专属：你的骰掷出 7 以上
            if (coreSides > 6 && idx.Contains(0) && faces[0].IsNumber && faces[0].value >= 7)
            {
                int cv = faces[0].value;
                // 重锤：你的骰 ≥ 7 + 另外两颗是对子 → 你的骰 + 对子 ×2
                var others = idx.Where(i => i != 0 && faces[i].IsNumber).ToList();
                for (int a = 0; a < others.Count; a++)
                    for (int b = a + 1; b < others.Count; b++)
                        if (faces[others[a]].value == faces[others[b]].value)
                        {
                            int pv = faces[others[a]].value;
                            var m = new Move { rank = 1, name = "重锤", damage = cv + pv * 2, pierce = true, special = true, used = new List<int> { 0, others[a], others[b] } };
                            if (best0 == null || m.rank > best0.rank || (m.rank == best0.rank && m.Power > best0.Power)) best0 = m;
                        }
                // 巨人一击：你的骰掷出最大面 → 散点 ×2
                if (cv == coreSides && (best0 == null || best0.rank == 0))
                    best0 = new Move { rank = 0, name = "巨人一击", damage = cv * 2, special = true, used = new List<int> { 0 } };
            }
            return best0;
        }

        static Move BestCombo(IReadOnlyList<Face> faces, List<int> idx)
        {
            int k = System.Math.Min(3, idx.Count);
            Move best = null;
            foreach (var combo in Combos(idx, k))
            {
                var fs = combo.Select(i => faces[i]).ToList();
                var wild = Enumerable.Range(0, fs.Count).Where(j => fs[j].kind == FaceKind.Wild).ToList();
                foreach (var fill in Fills(wild.Count))
                {
                    var v = fs.Select(f => f.IsNumber ? f.value : 0).ToArray();
                    for (int w = 0; w < wild.Count; w++) v[wild[w]] = fill[w];
                    var m = Of(v);
                    m.used = combo.ToList();
                    if (best == null || m.rank > best.rank || (m.rank == best.rank && m.Power > best.Power)) best = m;
                }
            }
            return best;
        }

        public static Move Of(int[] v)
        {
            var s = v.OrderBy(x => x).ToArray();
            int sum = v.Sum();
            if (v.Length == 3)
            {
                if (s[0] == s[2])
                {
                    if (s[0] == 1) return new Move { rank = 3, name = "蛇眼", damage = 10, counter = true, special = true };
                    if (s[0] == 6) return new Move { rank = 3, name = "魔王", damage = (int)System.Math.Round(sum * 1.5 * 2), stun = true, unbreakable = true, special = true };
                    return new Move { rank = 3, name = "处决", damage = (int)System.Math.Round(sum * 1.5), stun = true };
                }
                if (s[1] == s[0] + 1 && s[2] == s[1] + 1)
                {
                    if (s[0] == 1) return new Move { rank = 2, name = "起手式", hits = new[] { 1, 2, 3 }, damage = 1, extraNext = true, special = true };
                    if (s[0] == 4) return new Move { rank = 2, name = "天顺", hits = new[] { 4, 5, 12 }, damage = 4, special = true };
                    return new Move { rank = 2, name = "连击", hits = s, damage = s[0] };
                }
            }
            if (v.Length >= 2)
            {
                var pairs = s.GroupBy(x => x).Where(g => g.Count() >= 2 && g.Key > 0).Select(g => g.Key).ToList();
                if (pairs.Count > 0) return new Move { rank = 1, name = "重击", damage = pairs.Max() * 2, pierce = true };
            }
            return new Move { rank = 0, name = "普通攻击", damage = s.Length > 0 ? s.Max() : 0 };
        }

        static IEnumerable<List<int>> Combos(List<int> items, int k)
        {
            if (k == 0) { yield return new List<int>(); yield break; }
            for (int i = 0; i <= items.Count - k; i++)
                foreach (var rest in Combos(items.Skip(i + 1).ToList(), k - 1))
                {
                    rest.Insert(0, items[i]);
                    yield return rest;
                }
        }

        static IEnumerable<int[]> Fills(int n)
        {
            if (n == 0) { yield return new int[0]; yield break; }
            foreach (var rest in Fills(n - 1))
                for (int v = 1; v <= 6; v++)
                {
                    var a = new int[n];
                    a[0] = v; System.Array.Copy(rest, 0, a, 1, n - 1);
                    yield return a;
                }
        }
    }
}
