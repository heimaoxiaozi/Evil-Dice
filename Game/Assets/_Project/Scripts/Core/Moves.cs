using System.Collections.Generic;
using System.Linq;

namespace DiceCombat
{
    /// 招式种类：攻击、防守、连携（混合符号）、法术（花魔力）、被动
    public enum MoveKind { Atk, Def, Link, Spell, Passive }

    public class MoveDef
    {
        public string id, name, desc;
        public MoveKind kind;
        public int cost;   // 法术要的魔力
        public Sym[] slots = new Sym[0];   // 招式卡上的空格：要放什么符号的骰子
        public int minFill;                // 最少要放几颗（处刑 2～3 颗）；0 = 全部放满
        public string KindName => kind switch { MoveKind.Atk => "攻击", MoveKind.Def => "防守", MoveKind.Link => "连携", MoveKind.Spell => "法术", _ => "被动" };
        public string Line => kind == MoveKind.Spell ? $"{name}（{cost} 魔力）：{desc}" : $"{name}：{desc}";
    }

    /// 招式表。斩击 / 格挡 / 聚魔是基本招式，一直都在；其他要装进招式槽才能用。
    public static class Moves
    {
        public const int StartSlots = 2, MaxSlots = 5, ManaCap = 20;
        public static readonly MoveDef[] All =
        {
            new MoveDef { id = "dual", slots = new[] { Sym.Atk, Sym.Atk },    name = "双刃",     kind = MoveKind.Atk,  desc = "2 颗攻骰分开打两下，每下 +2" },
            new MoveDef { id = "stab", slots = new[] { Sym.Atk },    name = "破甲刺",   kind = MoveKind.Atk,  desc = "1 颗 5 点以上的攻骰：这一击无视护甲" },
            new MoveDef { id = "triple", slots = new[] { Sym.Atk, Sym.Atk, Sym.Atk },  name = "三连斩",   kind = MoveKind.Atk,  desc = "3 颗攻骰打三下，最后一下 ×2" },
            new MoveDef { id = "execute", slots = new[] { Sym.Atk, Sym.Atk, Sym.Atk }, minFill = 2, name = "处刑",     kind = MoveKind.Atk,  desc = "攻骰点数合计 12 以上：×1.5，并把他击倒" },
            new MoveDef { id = "riposte", slots = new[] { Sym.Def, Sym.Atk }, name = "反击架势", kind = MoveKind.Link, desc = "1 防 + 1 攻：挡住他，再用攻骰 ×1.5 打回去（他没攻击就照常打）" },
            new MoveDef { id = "wall", slots = new[] { Sym.Def, Sym.Def },    name = "铁壁",     kind = MoveKind.Def,  desc = "2 颗防骰：盾的一半留到下回合" },
            new MoveDef { id = "enchant", slots = new[] { Sym.Atk, Sym.Mag }, name = "附魔斩",   kind = MoveKind.Link, desc = "1 攻 + 1 魔：两颗点数加起来打，无视护甲" },
            new MoveDef { id = "holy", slots = new[] { Sym.Def, Sym.Mag },    name = "圣盾",     kind = MoveKind.Link, desc = "1 防 + 1 魔：盾 = 两颗相加，再回魔骰一半的血" },
            new MoveDef { id = "trinity", slots = new[] { Sym.Atk, Sym.Def, Sym.Mag }, name = "三位一体", kind = MoveKind.Link, desc = "攻、防、魔各一颗：三颗效果全部 ×1.5" },
            new MoveDef { id = "thorns",  name = "荆棘甲",   kind = MoveKind.Passive, desc = "被动：这回合有用防骰，他每打你一下反伤 3" },
            new MoveDef { id = "fire",    name = "火球",     kind = MoveKind.Spell, cost = 6, desc = "8 伤害，无视护甲" },
            new MoveDef { id = "curse",   name = "诅咒",     kind = MoveKind.Spell, cost = 4, desc = "他这回合伤害 -4" },
            new MoveDef { id = "drain",   name = "吸血",     kind = MoveKind.Spell, cost = 5, desc = "多打 5，回 5 血" },
            new MoveDef { id = "seal",    name = "封印",     kind = MoveKind.Spell, cost = 9, desc = "他这回合不能出手" },
            new MoveDef { id = "ice",     name = "冰锥",     kind = MoveKind.Spell, cost = 5, desc = "冻住他点数最大的一颗骰子，招式重算（他掷完才能用）" },
            new MoveDef { id = "pact",    name = "血祭",     kind = MoveKind.Spell, cost = 0, desc = "扣 5 血，马上得 8 魔力" },
        };
        public static MoveDef Get(string id) => All.FirstOrDefault(m => m.id == id);
        public static string Name(string id) => Get(id)?.name ?? id;
        public static bool IsSpell(string id) => Get(id)?.kind == MoveKind.Spell;
    }

    /// 一个出招方案：哪颗骰子用在哪个招式，算出来的伤害、盾、魔力……
    public class Plan
    {
        public struct Hit { public int dmg; public bool pierce; public string src; }
        public List<Hit> hits = new List<Hit>();
        public int shield, mana, heal, counter, carry, thorn;
        public bool stun;
        public string main;                                  // 用到的特殊招式（恶魔看穿看这个）；只用基本招式时是 null
        public List<string> parts = new List<string>();      // 「附魔斩 9」「格挡 2」
        public List<string> notes = new List<string>();      // 对子、顺子之类的加成
        public Dictionary<int, string> use = new Dictionary<int, string>();   // 骰子 → 招式名
        public List<(string id, List<(int die, Sym sym)> dice)> choice = new List<(string, List<(int, Sym)>)>();   // 放进哪张卡（自动分配用）
        public float score;
        public int Damage => hits.Sum(h => h.dmg);
        public string Title => parts.Count > 0 ? string.Join(" + ", parts) : "没有出招";
        public string Sub
        {
            get
            {
                var s = new List<string>();
                if (Damage > 0 || counter > 0) s.Add($"伤害 {Damage}" + (counter > 0 ? $" + 反击 {counter}" : ""));
                if (shield > 0) s.Add($"盾 {shield}");
                if (mana > 0) s.Add($"魔力 +{mana}");
                if (heal > 0) s.Add($"回 {heal} 血");
                if (stun) s.Add("击倒");
                if (carry > 0) s.Add($"留 {carry} 盾到下回合");
                if (thorn > 0) s.Add($"反伤 {thorn}");
                return string.Join(" · ", s);
            }
        }
        public string Key => Title + "|" + Sub;
    }

    /// 由掷出来的骰子 + 装备的招式，列出所有出招方案，挑几个最好的给玩家选。
    public static class PlanGen
    {
        // 平衡用：每颗攻 / 防 / 魔骰额外加多少（在对子、顺子之后加）
        public static int AtkPlus = 2, DefPlus = 2, MagPlus = 1;   // 骰子本身的力量：攻 +2、防 +2、魔 +1
        public static int RuleAtk = 0, RuleDefMul = 1;              // 恶魔赌徒的规则牌（血桌、铁桌）
        public struct Die { public int idx, raw, v; public Sym sym; public bool wild; }

        /// 对子 ×2、顺子 +2、三颗一样 ×1.5（所有招式通用的加成）；Joker 当 6。
        static List<Die> Values(IReadOnlyList<Face> faces, ICollection<int> unusable, List<string> notes)
        {
            var ds = new List<Die>();
            for (int i = 0; i < faces.Count; i++)
            {
                if (unusable.Contains(i)) continue;
                var f = faces[i];
                if (f.IsNumber) ds.Add(new Die { idx = i, raw = f.value, v = f.value, sym = f.Symbol });
                else if (f.kind == FaceKind.Wild) ds.Add(new Die { idx = i, raw = 6, v = 6, sym = Sym.Atk, wild = true });
            }
            var groups = ds.GroupBy(d => d.raw).ToList();
            var triple = groups.FirstOrDefault(g => g.Count() >= 3);
            if (triple != null)
            {
                for (int k = 0; k < ds.Count; k++) if (ds[k].raw == triple.Key) { var d = ds[k]; d.v = (int)System.Math.Round(d.v * 1.5); ds[k] = d; }
                notes.Add($"三颗 {triple.Key}：×1.5");
            }
            else
                foreach (var g in groups.Where(g => g.Count() == 2))
                {
                    for (int k = 0; k < ds.Count; k++) if (ds[k].raw == g.Key) { var d = ds[k]; d.v *= 2; ds[k] = d; }
                    notes.Add($"对子 {g.Key}-{g.Key}：×2");
                }
            var vals = ds.Select(d => d.raw).Distinct().OrderBy(x => x).ToList();
            for (int s = 0; s + 2 < vals.Count; s++)
                if (vals[s + 1] == vals[s] + 1 && vals[s + 2] == vals[s] + 2)
                {
                    var run = new HashSet<int> { vals[s], vals[s] + 1, vals[s] + 2 };
                    for (int k = 0; k < ds.Count; k++) if (run.Contains(ds[k].raw)) { var d = ds[k]; d.v += 2; ds[k] = d; }
                    notes.Add($"顺子 {vals[s]}-{vals[s] + 2}：每颗 +2");
                    break;
                }
            return ds;
        }

        static List<Die> Plus(List<Die> ds)
        {
            for (int k = 0; k < ds.Count; k++) { var d = ds[k]; d.v += d.sym == Sym.Atk ? AtkPlus + RuleAtk : d.sym == Sym.Def ? DefPlus : MagPlus; if (d.sym == Sym.Def) d.v *= RuleDefMul; ds[k] = d; }
            return ds;
        }

        /// 玩家自己把骰子放进招式卡：choice = 每张卡放了哪几颗（骰子编号 + 放进去的格子符号，Joker 用格子的符号）。
        /// 没放的骰子自动去基本招式（攻 → 斩击、防 → 格挡、魔 → 聚魔）。放不满或条件不够的卡不发动，骰子也回到基本招式。
        public static Plan FromChoice(IReadOnlyList<Face> faces, ICollection<int> unusable, List<(string id, List<(int die, Sym sym)> dice)> choice, IList<string> equipped, Ctx ctx)
        {
            var notes = new List<string>();
            var ds = Values(faces, unusable, notes);
            foreach (var (id, dice) in choice)
                foreach (var (di, sy) in dice)
                    for (int k = 0; k < ds.Count; k++) if (ds[k].idx == di && ds[k].wild) { var d = ds[k]; d.sym = sy; ds[k] = d; }
            ds = Plus(ds);
            var chosen = new List<(string id, List<Die> used)>();
            foreach (var (id, dice) in choice)
            {
                var m = Moves.Get(id); if (m == null) continue;
                var used = dice.Select(x => ds.FirstOrDefault(d => d.idx == x.die)).Where(d => ds.Any(z => z.idx == d.idx)).ToList();
                if (!Valid(id, used)) continue;
                chosen.Add((id, used));
            }
            return Build(ds, chosen, notes, equipped.Contains("thorns"), ctx);
        }
        /// 一张卡现在放的骰子（已算加成）：卡上显示数字、判断能不能发动
        public static List<Die> CardDice(IReadOnlyList<Face> faces, ICollection<int> unusable, List<(int die, Sym sym)> dice)
        {
            var ds = Values(faces, unusable, new List<string>());
            for (int k = 0; k < ds.Count; k++) foreach (var (di, sy) in dice) if (ds[k].idx == di && ds[k].wild) { var d = ds[k]; d.sym = sy; ds[k] = d; }
            ds = Plus(ds);
            return dice.Select(x => ds.FirstOrDefault(d => d.idx == x.die)).Where(d => ds.Any(z => z.idx == d.idx)).ToList();
        }
        /// 这张卡现在放的骰子能不能发动
        public static bool Valid(string id, List<Die> used)
        {
            var m = Moves.Get(id); if (m == null) return false;
            int need = m.minFill > 0 ? m.minFill : m.slots.Length;
            if (used.Count < need) return false;
            if (id == "stab" && used[0].raw < 5) return false;
            if (id == "execute" && used.Sum(d => d.v) < 12) return false;
            return true;
        }
        public static string Why(string id) => id == "stab" ? "要 5 点以上的攻骰" : id == "execute" ? "攻骰合计要 12 以上" : "格子还没放满";

        public class Ctx { public int enemyHp = 99, enemyArmor, incoming, mana; public bool enemyActs = true; }

        public static List<Plan> Make(IReadOnlyList<Face> faces, ICollection<int> unusable, IList<string> equipped, Ctx ctx, int max = 4)
        {
            var notes = new List<string>();
            var dice = Values(faces, unusable, notes);
            var moves = equipped.Where(id => { var m = Moves.Get(id); return m != null && m.kind != MoveKind.Spell && m.kind != MoveKind.Passive; }).ToList();
            bool thorns = equipped.Contains("thorns");
            var plans = new Dictionary<string, Plan>();
            // Joker 可以当任何符号：每颗 Joker 各试三种
            var wilds = dice.Where(d => d.wild).Select(d => d.idx).ToList();
            int combos = 1; for (int w = 0; w < wilds.Count; w++) combos *= 3;
            for (int c = 0; c < combos; c++)
            {
                var ds = dice.ToList(); int cc = c;
                for (int k = 0; k < ds.Count; k++) if (ds[k].wild) { var d = ds[k]; d.sym = (Sym)(cc % 3 + 1); cc /= 3; ds[k] = d; }
                ds = Plus(ds);
                Assign(ds, moves, 0, new List<(string id, List<Die> used)>(), p =>
                {
                    var plan = Build(ds, p, notes, thorns, ctx);
                    if (!plans.TryGetValue(plan.Key, out var old) || old.score < plan.score) plans[plan.Key] = plan;
                });
            }
            var all = plans.Values.OrderByDescending(p => p.score).ToList();
            // 挑几个不一样的：最高分、最痛、最硬、最多魔力
            var pick = new List<Plan>();
            void Add(Plan p) { if (p != null && !pick.Contains(p) && pick.Count < max) pick.Add(p); }
            Add(all.FirstOrDefault());
            Add(all.OrderByDescending(p => p.Damage + p.counter).ThenByDescending(p => p.score).FirstOrDefault());
            Add(all.OrderByDescending(p => p.shield).ThenByDescending(p => p.score).FirstOrDefault());
            Add(all.OrderByDescending(p => p.mana).ThenByDescending(p => p.score).FirstOrDefault());
            foreach (var p in all) Add(p);
            return pick;
        }

        // 依序决定每个装备的招式要不要用、用哪几颗骰子（每颗骰子只能用一次）
        static void Assign(List<Die> ds, List<string> moves, int mi, List<(string, List<Die>)> chosen, System.Action<List<(string id, List<Die> used)>> emit)
        {
            if (mi >= moves.Count) { emit(chosen.ToList()); return; }
            Assign(ds, moves, mi + 1, chosen, emit);   // 不用这一招
            var free = ds.Where(d => !chosen.Any(c => c.Item2.Any(u => u.idx == d.idx))).ToList();
            foreach (var use in Options(moves[mi], free))
            {
                chosen.Add((moves[mi], use));
                Assign(ds, moves, mi + 1, chosen, emit);
                chosen.RemoveAt(chosen.Count - 1);
            }
        }

        static IEnumerable<List<Die>> Options(string id, List<Die> free)
        {
            var A = free.Where(d => d.sym == Sym.Atk).ToList();
            var D = free.Where(d => d.sym == Sym.Def).ToList();
            var M = free.Where(d => d.sym == Sym.Mag).ToList();
            IEnumerable<List<Die>> Pairs(List<Die> x) { for (int a = 0; a < x.Count; a++) for (int b = a + 1; b < x.Count; b++) yield return new List<Die> { x[a], x[b] }; }
            IEnumerable<List<Die>> Cross(List<Die> x, List<Die> y) { foreach (var a in x) foreach (var b in y) yield return new List<Die> { a, b }; }
            switch (id)
            {
                case "dual": return Pairs(A);
                case "stab": return A.Where(d => d.raw >= 5).Select(d => new List<Die> { d });
                case "triple": return A.Count >= 3 ? new[] { A.Take(3).ToList() } : new List<Die>[0];
                case "execute":
                    var ex = Pairs(A).ToList();
                    if (A.Count >= 3) ex.Add(A.Take(3).ToList());
                    return ex.Where(l => l.Sum(d => d.v) >= 12);
                case "riposte": return Cross(D, A);
                case "wall": return Pairs(D);
                case "enchant": return Cross(A, M);
                case "holy": return Cross(D, M);
                case "trinity": return A.Count > 0 && D.Count > 0 && M.Count > 0 ? (from a in A from d in D from m in M select new List<Die> { a, d, m }) : new List<Die>[0];
            }
            return new List<Die>[0];
        }

        static Plan Build(List<Die> ds, List<(string id, List<Die> used)> chosen, List<string> notes, bool thorns, Ctx ctx)
        {
            var p = new Plan(); p.notes.AddRange(notes);
            int R(double x) => (int)System.Math.Round(x);
            void Hit(int d, bool pierce, string src) { if (d > 0) p.hits.Add(new Plan.Hit { dmg = d, pierce = pierce, src = src }); }
            var used = new HashSet<int>();
            foreach (var (id, u) in chosen)
            {
                foreach (var d in u) { used.Add(d.idx); p.use[d.idx] = Moves.Name(id); }
                p.choice.Add((id, u.Select(d => (d.idx, d.sym)).ToList()));
                if (p.main == null) p.main = id;
                int Sum(Sym s) => u.Where(d => d.sym == s).Sum(d => d.v);
                switch (id)
                {
                    case "dual": foreach (var d in u) Hit(d.v + 2, false, "双刃"); p.parts.Add($"双刃 {u[0].v + 2}+{u[1].v + 2}"); break;
                    case "stab": Hit(u[0].v, true, "破甲刺"); p.parts.Add($"破甲刺 {u[0].v}"); break;
                    case "triple": Hit(u[0].v, false, "三连斩"); Hit(u[1].v, false, "三连斩"); Hit(u[2].v * 2, false, "三连斩"); p.parts.Add($"三连斩 {u[0].v}+{u[1].v}+{u[2].v * 2}"); break;
                    case "execute": { int x = R(u.Sum(d => d.v) * 1.5); Hit(x, false, "处刑"); p.stun = true; p.parts.Add($"处刑 {x}"); break; }
                    case "riposte": { int sh = Sum(Sym.Def), at = Sum(Sym.Atk); p.shield += sh; if (ctx.incoming > 0 && ctx.enemyActs) { p.counter += R(at * 1.5); p.parts.Add($"反击架势 盾{sh}·反击{R(at * 1.5)}"); } else { Hit(at, false, "反击架势"); p.parts.Add($"反击架势 盾{sh}·打{at}"); } break; }
                    case "wall": { int sh = Sum(Sym.Def); p.shield += sh; p.carry += sh / 2; p.parts.Add($"铁壁 {sh}"); break; }
                    case "enchant": { int x = Sum(Sym.Atk) + Sum(Sym.Mag); Hit(x, true, "附魔斩"); p.parts.Add($"附魔斩 {x}"); break; }
                    case "holy": { int sh = Sum(Sym.Def) + Sum(Sym.Mag), h = Sum(Sym.Mag) / 2; p.shield += sh; p.heal += h; p.parts.Add($"圣盾 {sh}"); break; }
                    case "trinity": { int a = R(Sum(Sym.Atk) * 1.5), sh = R(Sum(Sym.Def) * 1.5), m = R(Sum(Sym.Mag) * 1.5); Hit(a, false, "三位一体"); p.shield += sh; p.mana += m; p.parts.Add($"三位一体 {a}/{sh}/{m}"); break; }
                }
            }
            // 剩下的骰子：攻 → 斩击（合成一下）、防 → 格挡、魔 → 聚魔
            var rest = ds.Where(d => !used.Contains(d.idx)).ToList();
            int ra = rest.Where(d => d.sym == Sym.Atk).Sum(d => d.v), rd = rest.Where(d => d.sym == Sym.Def).Sum(d => d.v), rm = rest.Where(d => d.sym == Sym.Mag).Sum(d => d.v);
            foreach (var d in rest) p.use[d.idx] = d.sym == Sym.Atk ? "斩击" : d.sym == Sym.Def ? "格挡" : "聚魔";
            if (ra > 0) { Hit(ra, false, "斩击"); p.parts.Add($"斩击 {ra}"); }
            if (rd > 0) { p.shield += rd; p.parts.Add($"格挡 {rd}"); }
            if (rm > 0) { p.mana += rm; p.parts.Add($"聚魔 {rm}"); }
            bool usedDef = ds.Any(d => d.sym == Sym.Def && p.use.TryGetValue(d.idx, out var n) && n != "斩击" && n != "聚魔");
            if (thorns && usedDef) p.thorn = 3;
            // 分数：打掉多少血（算护甲）+ 挡掉多少 + 魔力、回血……
            int armor = ctx.enemyArmor, dealt = 0;
            foreach (var h in p.hits) { int x = h.dmg; if (!h.pierce) { int ab = System.Math.Min(armor, x); armor -= ab; x -= ab; } dealt += x; }
            dealt += p.counter;
            float sc = System.Math.Min(dealt, ctx.enemyHp + 5);
            if (dealt >= ctx.enemyHp) sc += 30;
            sc += System.Math.Min(p.shield, ctx.incoming) * 1.1f + p.carry * .4f;
            sc += System.Math.Min(p.mana, Moves.ManaCap - ctx.mana) * .45f + p.heal * .8f + p.thorn * .5f;
            if (p.stun && ctx.enemyActs) sc += ctx.incoming * .6f + 3;
            p.score = sc;
            return p;
        }
    }
}
