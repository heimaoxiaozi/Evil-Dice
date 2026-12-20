using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 用资料定义的敌人（20 关扩充用）：招式表 = 一条一条「掷出什么 → 出什么招」。
    /// 旧的 6 只（食尸鬼、刽子手、尸巫、巨型腐尸、堕落骑士、恶魔赌徒）还是在 EnemyDice 里手写。
    public enum Cond { Pair, Triple, Straight, Adjacent, Close2, SumLE, SumGE, MaxGE, MaxLE, Else }
    public enum Basis { Flat, Max, Sum, PairVal, HalfMax }

    public class MoveRule
    {
        public Cond cond; public int n;
        public string name;
        public IntentKind kind = IntentKind.Attack;
        public Basis basis = Basis.Max; public int mul = 1, add, flat, hits = 1;
        public int armor, heal, reflect;
        public string special, specialText;   // poison 中毒 / drain 吸血 / drag 拖下水 / chips 偷筹码 / curse / cheat / steal
        public int[] ex;                      // 招式表里的例子骰面
    }

    public class EnemySpec
    {
        public string id, name, dieName, intro, soundAs, portraitAs;
        public int hp, armor, sides = 6, count = 2, init;
        public DieLook look = DieLook.Bone;
        public int stance;                    // 0 莽撞（一定抢攻） 1 沉稳（观望） 2 看血量
        public bool elite;
        public Color tint = new Color(.5f, .4f, .3f);
        public (string name, string desc)[] traits = new (string, string)[0];
        public List<MoveRule> rules = new List<MoveRule>();
    }

    public static class EnemySpecs
    {
        static MoveRule R(Cond c, int n, string name, Basis b, int mul = 1, int add = 0, int hits = 1, string sp = null, string spText = null, int[] ex = null, int flat = 0)
            => new MoveRule { cond = c, n = n, name = name, basis = b, mul = mul, add = add, hits = hits, special = sp, specialText = spText, ex = ex, flat = flat };
        static MoveRule Def(Cond c, int n, string name, int armor, int[] ex) => new MoveRule { cond = c, n = n, name = name, kind = IntentKind.Defend, armor = armor, ex = ex };
        static MoveRule Buff(Cond c, int n, string name, int heal, int armor, int[] ex) => new MoveRule { cond = c, n = n, name = name, kind = IntentKind.Buff, heal = heal, armor = armor, ex = ex };

        public static readonly Dictionary<string, EnemySpec> All = new List<EnemySpec>
        {
            // —— 第 1 幕 墓窖 ——
            new EnemySpec { id = "archer", name = "骷髅弓手", dieName = "骨骰 d8", hp = 30, sides = 8, count = 2, look = DieLook.Bone, init = 2, stance = 1, soundAs = "exec", portraitAs = "exec", tint = new Color(.6f, .6f, .5f),
                intro = "墓窖深处的骷髅，手里的弓还没烂。它喜欢站远一点，等你先出手。",
                traits = new[] { ("眼尖", "先手骰 +2") },
                rules = { R(Cond.Pair, 0, "穿心箭", Basis.PairVal, 2, 2, ex: new[] { 4, 4 }), R(Cond.MaxGE, 7, "连射", Basis.Flat, flat: 3, hits: 2, ex: new[] { 7, 2 }), R(Cond.Else, 0, "射击", Basis.Max, ex: new[] { 5, 3 }) } },
            new EnemySpec { id = "rats", name = "尸鼠群", dieName = "腐骨骰 d6", hp = 26, sides = 6, count = 4, look = DieLook.Rot, soundAs = "ghoul", portraitAs = "ghoul", tint = new Color(.45f, .4f, .3f),
                intro = "一整窝啃尸体长大的老鼠。一只不可怕，一群会把你啃光。",
                traits = new[] { ("鼠群", "每回合掷 4 颗骰子") },
                rules = { R(Cond.Triple, 0, "鼠潮", Basis.Sum, ex: new[] { 2, 2, 2, 5 }), R(Cond.Pair, 0, "撕咬", Basis.PairVal, 2, ex: new[] { 5, 5, 1, 3 }), R(Cond.Else, 0, "乱咬", Basis.Flat, flat: 2, hits: 3, ex: new[] { 1, 3, 5, 6 }) } },
            new EnemySpec { id = "keeper", name = "守墓人", dieName = "铁骰 d10", hp = 48, armor = 3, sides = 10, count = 2, look = DieLook.Iron, elite = true, stance = 1, soundAs = "exec", portraitAs = "exec", tint = new Color(.4f, .4f, .45f),
                intro = "看守墓窖的人，铲子比刽子手的斧头还重。（精英：打赢一定掉护符）",
                traits = new[] { ("厚皮", "护甲 3") },
                rules = { R(Cond.Pair, 0, "铲击", Basis.PairVal, 2, 3, ex: new[] { 6, 6 }), Def(Cond.SumGE, 15, "掘墓", 8, new[] { 9, 7 }), R(Cond.Else, 0, "挥铲", Basis.Max, 1, 1, ex: new[] { 7, 3 }) } },
            // —— 第 2 幕 沼泽 ——
            new EnemySpec { id = "toad", name = "毒蛙", dieName = "腐骨骰 d6", hp = 32, sides = 6, count = 3, look = DieLook.Rot, soundAs = "corpse", portraitAs = "corpse", tint = new Color(.35f, .55f, .3f),
                intro = "比狗还大的蛙，舌头上全是毒。",
                rules = { R(Cond.Pair, 0, "毒舌", Basis.PairVal, 2, ex: new[] { 3, 3, 5 }), R(Cond.Straight, 0, "毒雾", Basis.Flat, flat: 2, sp: "poison", spText: "你中毒 3 回合（每回合开始扣 2 血）", ex: new[] { 2, 3, 4 }), R(Cond.Else, 0, "跳扑", Basis.Max, ex: new[] { 6, 1, 4 }) } },
            new EnemySpec { id = "drowned", name = "水鬼", dieName = "骨骰 d8", hp = 36, sides = 8, count = 2, look = DieLook.Bone, soundAs = "witch", portraitAs = "witch", tint = new Color(.3f, .45f, .5f),
                intro = "沼泽底下伸出来的手。被抓住，就别想用那颗骰子。",
                rules = { R(Cond.Pair, 0, "溺水", Basis.PairVal, 2, 2, ex: new[] { 5, 5 }), R(Cond.Adjacent, 0, "拖下水", Basis.Flat, flat: 3, sp: "drag", spText: "下回合锁住你一颗普通骰", ex: new[] { 4, 5 }), R(Cond.Else, 0, "爪击", Basis.Max, ex: new[] { 8, 2 }) } },
            new EnemySpec { id = "priest", name = "沼泽祭司", dieName = "骨骰 d8", hp = 58, armor = 2, sides = 8, count = 3, look = DieLook.Bone, elite = true, stance = 1, soundAs = "witch", portraitAs = "witch", tint = new Color(.3f, .5f, .35f),
                intro = "尸巫的老师。会回血，也会诅咒。（精英：打赢一定掉护符）",
                traits = new[] { ("护甲 2", "") },
                rules = { Buff(Cond.Pair, 0, "泥沼仪式", 10, 0, new[] { 6, 6, 1 }), R(Cond.Straight, 0, "大诅咒", Basis.Flat, flat: 4, sp: "curse", spText: "把你一颗普通骰的一面变成骷髅", ex: new[] { 3, 4, 5 }), R(Cond.Else, 0, "腐蚀之触", Basis.Max, 1, 2, ex: new[] { 8, 2, 5 }) } },
            // —— 第 3 幕 血祭坛 ——
            new EnemySpec { id = "bats", name = "血蝠群", dieName = "血骰 d6", hp = 34, sides = 6, count = 4, look = DieLook.Blood, soundAs = "ghoul", portraitAs = "gambler", tint = new Color(.55f, .15f, .15f),
                intro = "祭坛顶上倒挂的蝙蝠。咬你一口，它就胖一圈。",
                rules = { R(Cond.Pair, 0, "吸血", Basis.PairVal, 2, sp: "drain", spText: "你掉多少血，它就回多少", ex: new[] { 4, 4, 1, 6 }), R(Cond.Else, 0, "群咬", Basis.Flat, flat: 2, hits: 3, ex: new[] { 1, 3, 5, 6 }) } },
            new EnemySpec { id = "acolyte", name = "祭坛侍僧", dieName = "血骰 d10", hp = 44, armor = 2, sides = 10, count = 2, look = DieLook.Blood, stance = 1, soundAs = "knight", portraitAs = "knight", tint = new Color(.5f, .2f, .2f),
                intro = "替骑士守祭坛的侍僧，用自己的血加持自己。",
                traits = new[] { ("护甲 2", "") },
                rules = { Buff(Cond.Pair, 0, "献血", 8, 4, new[] { 5, 5 }), R(Cond.SumGE, 14, "血刃", Basis.Max, 1, 3, ex: new[] { 9, 7 }), R(Cond.Else, 0, "刺击", Basis.Max, ex: new[] { 6, 2 }) } },
            new EnemySpec { id = "flagellant", name = "鞭刑者", dieName = "铁骰 d8", hp = 48, sides = 8, count = 3, look = DieLook.Iron, soundAs = "knight", portraitAs = "knight", tint = new Color(.45f, .25f, .2f),
                intro = "一边鞭打自己，一边鞭打你。",
                rules = { R(Cond.Pair, 0, "鞭笞", Basis.PairVal, 2, 2, ex: new[] { 6, 6, 1 }), R(Cond.Straight, 0, "连鞭", Basis.Flat, flat: 4, hits: 3, ex: new[] { 5, 6, 7 }), R(Cond.Else, 0, "抽打", Basis.Max, 1, 1, ex: new[] { 8, 3, 1 }) } },
            new EnemySpec { id = "nun", name = "血之修女", dieName = "血骰 d12", hp = 66, armor = 2, sides = 12, count = 2, look = DieLook.Blood, elite = true, stance = 1, soundAs = "witch", portraitAs = "witch", tint = new Color(.6f, .1f, .15f),
                intro = "祭坛的修女，祷告时会把你的血吸过去。（精英：打赢一定掉护符）",
                traits = new[] { ("护甲 2", "") },
                rules = { Buff(Cond.Pair, 0, "血祷", 12, 0, new[] { 7, 7 }), R(Cond.Adjacent, 0, "血刺", Basis.Flat, flat: 3, hits: 3, sp: "drain", spText: "你掉多少血，她就回多少", ex: new[] { 8, 9 }), R(Cond.Else, 0, "苦修鞭", Basis.Max, 1, 2, ex: new[] { 11, 4 }) } },
            // —— 第 4 幕 王座 ——
            new EnemySpec { id = "golem", name = "骰子魔像", dieName = "铁骰 d12", hp = 62, armor = 5, sides = 12, count = 2, look = DieLook.Iron, stance = 1, soundAs = "corpse", portraitAs = "corpse", tint = new Color(.45f, .42f, .38f),
                intro = "用输家的骰子堆成的魔像，硬得要命。",
                traits = new[] { ("石皮", "护甲 5") },
                rules = { R(Cond.Pair, 0, "压碎", Basis.PairVal, 2, ex: new[] { 9, 9 }), Def(Cond.SumLE, 8, "石化", 10, new[] { 3, 4 }), R(Cond.Else, 0, "石拳", Basis.Max, ex: new[] { 10, 2 }) } },
            new EnemySpec { id = "bouncer", name = "赌场打手", dieName = "血骰 d10", hp = 52, sides = 10, count = 3, look = DieLook.Blood, soundAs = "exec", portraitAs = "exec", tint = new Color(.5f, .35f, .25f),
                intro = "恶魔赌场的打手，专门对付赖账的人。",
                rules = { R(Cond.Pair, 0, "重拳", Basis.PairVal, 2, 3, ex: new[] { 7, 7, 2 }), R(Cond.Straight, 0, "连环拳", Basis.Flat, flat: 5, hits: 3, ex: new[] { 4, 5, 6 }), R(Cond.Else, 0, "推搡", Basis.Max, 1, 2, ex: new[] { 9, 2, 5 }) } },
            new EnemySpec { id = "fiend", name = "筹码恶鬼", dieName = "金骰 d20", hp = 52, sides = 20, count = 2, look = DieLook.Core, stance = 2, soundAs = "gambler", portraitAs = "gambler", tint = new Color(.7f, .55f, .2f),
                intro = "专吃筹码的小恶鬼。你身上的钱，它闻得到。",
                rules = { R(Cond.Pair, 0, "吞金", Basis.PairVal, 1, sp: "chips", spText: "偷走你 5 筹码", ex: new[] { 11, 11 }), R(Cond.Close2, 0, "偷血", Basis.Flat, flat: 3, sp: "steal", spText: "再偷你 2 血", ex: new[] { 12, 14 }), R(Cond.Else, 0, "撒币", Basis.HalfMax, ex: new[] { 18, 5 }) } },
            new EnemySpec { id = "dealer", name = "发牌人", dieName = "金骰 d12", hp = 68, armor = 3, sides = 12, count = 3, look = DieLook.Core, elite = true, stance = 2, soundAs = "gambler", portraitAs = "gambler", tint = new Color(.6f, .5f, .2f),
                intro = "恶魔赌徒的发牌人。手很快，你眨眼的时候它就动过手脚了。（精英：打赢一定掉护符）",
                traits = new[] { ("护甲 3", "") },
                rules = { R(Cond.Pair, 0, "发牌", Basis.PairVal, 2, 4, ex: new[] { 8, 8, 3 }), R(Cond.Straight, 0, "洗牌", Basis.Flat, flat: 4, sp: "cheat", spText: "下回合把你点数最大的骰子翻成最小", ex: new[] { 6, 7, 8 }), R(Cond.Else, 0, "切牌", Basis.Max, 1, 1, ex: new[] { 11, 2, 6 }) } },
        }.ToDictionary(s => s.id);

        public static bool TryGet(EnemyDefinition e, out EnemySpec s) { s = null; return e != null && All.TryGetValue(e.id, out s); }

        public static EnemyDefinition Make(EnemySpec s)
        {
            var e = ScriptableObject.CreateInstance<EnemyDefinition>();
            e.id = s.id; e.displayName = s.name; e.maxHp = s.hp; e.baseArmor = s.armor; e.tint = s.tint; e.diceLook = s.look;
            e.intro = s.intro;
            return e;
        }

        static bool Match(MoveRule r, List<int> v, out int pairVal)
        {
            var groups = v.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).ToList();
            pairVal = groups[0].Count() >= 2 ? groups[0].Key : 0;
            int max = v.Last(), sum = v.Sum();
            bool distinct = v.Distinct().Count() == v.Count;
            switch (r.cond)
            {
                case Cond.Pair: return groups[0].Count() >= 2;
                case Cond.Triple: return groups[0].Count() >= 3;
                case Cond.Straight:
                    // 有三颗连续（例如 3-4-5），不一定要全部
                    var d = v.Distinct().ToList();
                    for (int i = 0; i + 2 < d.Count; i++) if (d[i + 1] == d[i] + 1 && d[i + 2] == d[i] + 2) return true;
                    return false;
                case Cond.Adjacent: for (int i = 1; i < v.Count; i++) if (v[i] - v[i - 1] == 1) return true; return false;
                case Cond.Close2: for (int i = 1; i < v.Count; i++) if (v[i] - v[i - 1] >= 1 && v[i] - v[i - 1] <= 2) return true; return false;
                case Cond.SumLE: return sum <= r.n;
                case Cond.SumGE: return sum >= r.n;
                case Cond.MaxGE: return max >= r.n;
                case Cond.MaxLE: return max <= r.n;
                default: return true;
            }
        }

        public static IntentDef Decide(EnemySpec s, IList<int> vals)
        {
            if (vals == null || vals.Count == 0) return new IntentDef { name = "手足无措", kind = IntentKind.Buff };
            var v = vals.OrderBy(x => x).ToList();
            int max = v.Last(), sum = v.Sum();
            foreach (var r in s.rules)
            {
                if (!Match(r, v, out int pv)) continue;
                var it = new IntentDef { name = r.name, kind = r.kind, armor = r.armor, heal = r.heal, special = r.special, reflect = r.reflect, hits = Mathf.Max(1, r.hits) };
                string cond = CondText(r);
                if (r.kind == IntentKind.Attack)
                {
                    int baseV = r.basis switch { Basis.Max => max, Basis.Sum => sum, Basis.PairVal => pv, Basis.HalfMax => Mathf.Max(1, max / 2), _ => 0 };
                    it.damage = r.basis == Basis.Flat ? r.flat : baseV * r.mul + r.add;
                    it.rank = r.cond == Cond.Pair ? 1 : r.cond == Cond.Straight ? 2 : r.cond == Cond.Triple ? 3 : 0;
                    string calc = r.basis switch
                    {
                        Basis.Flat => it.hits > 1 ? $"{r.flat} × {it.hits} 下" : $"{r.flat}",
                        Basis.PairVal => $"对子 {pv}" + (r.mul != 1 ? $"×{r.mul}" : "") + (r.add != 0 ? $" + {r.add}" : "") + $" = {it.damage}",
                        Basis.Max => $"最大 {max}" + (r.mul != 1 ? $"×{r.mul}" : "") + (r.add != 0 ? $" + {r.add} = {it.damage}" : ""),
                        Basis.Sum => $"点数和 {sum}" + (r.mul != 1 ? $"×{r.mul}" : "") + (r.add != 0 ? $" + {r.add}" : "") + $" = {it.damage}",
                        Basis.HalfMax => $"最大 {max} ÷ 2 = {it.damage}",
                        _ => ""
                    };
                    it.formula = (r.cond == Cond.Else || r.cond == Cond.Pair ? "" : cond + " → ") + calc + (r.specialText != null ? $"，{r.specialText}" : "");
                }
                else if (r.kind == IntentKind.Defend) it.formula = $"{cond} → 护甲 +{r.armor}";
                else it.formula = $"{cond} → " + (r.heal > 0 ? $"回血 {r.heal}" : "") + (r.heal > 0 && r.armor > 0 ? "、" : "") + (r.armor > 0 ? $"护甲 +{r.armor}" : "");
                return it;
            }
            return new IntentDef { name = "攻击", kind = IntentKind.Attack, damage = max, formula = $"最大 {max}" };
        }

        static string CondText(MoveRule r) => r.cond switch
        {
            Cond.Pair => "对子", Cond.Triple => "豹子", Cond.Straight => "顺子（三颗连续）", Cond.Adjacent => "有两颗相邻",
            Cond.Close2 => "有两颗相差 ≤ 2", Cond.SumLE => $"点数和 ≤ {r.n}", Cond.SumGE => $"点数和 ≥ {r.n}",
            Cond.MaxGE => $"最大 ≥ {r.n}", Cond.MaxLE => $"最大 ≤ {r.n}", _ => "其他",
        };

        static string EffectText(MoveRule r)
        {
            if (r.kind == IntentKind.Defend) return $"护甲 +{r.armor}";
            if (r.kind == IntentKind.Buff) return (r.heal > 0 ? $"回血 {r.heal}" : "") + (r.heal > 0 && r.armor > 0 ? "、" : "") + (r.armor > 0 ? $"护甲 +{r.armor}" : "");
            string b = r.basis switch
            {
                Basis.Flat => r.hits > 1 ? $"{r.flat} × {r.hits} 下" : $"{r.flat} 伤害",
                Basis.PairVal => "对子点数" + (r.mul != 1 ? $" ×{r.mul}" : "") + (r.add != 0 ? $" + {r.add}" : ""),
                Basis.Max => "最大那颗" + (r.mul != 1 ? $" ×{r.mul}" : "") + (r.add != 0 ? $" + {r.add}" : ""),
                Basis.Sum => "点数和" + (r.mul != 1 ? $" ×{r.mul}" : "") + (r.add != 0 ? $" + {r.add}" : ""),
                Basis.HalfMax => "最大的一半",
                _ => ""
            };
            return b + (r.specialText != null ? $"，{r.specialText}" : "");
        }

        public static string Sheet(EnemySpec s)
        {
            const string H = "<color=#e0b060><b>", E = "</b></color>";
            var sb = new System.Text.StringBuilder();
            sb.Append(s.intro).Append("\n\n");
            sb.Append(H + "它的骰子" + E + $"：{s.dieName} × {s.count}（1～{s.sides}）\n\n");
            sb.Append(H + "招式表" + E + "（掷出什么就出什么招）\n");
            foreach (var r in s.rules) sb.Append("·\u00A0").Append(CondText(r)).Append(" → <b>").Append(r.name).Append("</b>：").Append(EffectText(r)).Append('\n');
            sb.Append('\n').Append(H + "特质" + E + "\n");
            foreach (var t in s.traits) sb.Append("·\u00A0<b>").Append(t.name).Append("</b>").Append(string.IsNullOrEmpty(t.desc) ? "" : "：" + t.desc).Append('\n');
            sb.Append(s.stance == 0 ? "·\u00A0<b>莽撞</b>：赢了先手骰一定抢攻（伤害 +2，但你看得到它的招）"
                    : s.stance == 1 ? "·\u00A0<b>沉稳</b>：赢了先手骰会观望，让你先出招、不给你看它的招"
                    : "·\u00A0<b>狡猾</b>：赢了先手骰，血多时抢攻，血少时观望");
            if (s.elite) sb.Append("\n·\u00A0<b>精英</b>：打赢一定掉护符");
            return sb.ToString();
        }

        public static int[][] Examples(EnemySpec s) => s.rules.Select(r => r.ex).ToArray();
    }
}
