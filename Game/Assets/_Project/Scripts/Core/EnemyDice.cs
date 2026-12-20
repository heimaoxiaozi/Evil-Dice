using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 敌人掷骰：掷出的点数 → 牌型 → 这回合的招式。每个敌人有自己的招式表。
    public static class EnemyDice
    {
        /// 每回合掷几颗。恶魔赌徒血量低于一半时「加注」多掷一颗。
        public static int Count(EnemyDefinition e, int hp = int.MaxValue) => FoeBook.TryGet(e, out var fb) ? fb.count : EnemySpecs.TryGet(e, out var sp) ? sp.count : e.id switch
        {
            "exec" => 2, "witch" => 3, "corpse" => 2, "knight" => 3,
            "gambler" => hp * 2 < e.maxHp ? 3 : 2,
            _ => e.diceCount > 0 ? e.diceCount : 2,
        };
        public static DieLook Look(EnemyDefinition e) => EnemySpecs.TryGet(e, out var sp) ? sp.look : e.id switch
        {
            "exec" => DieLook.Iron, "ghoul" => DieLook.Rot, "witch" => DieLook.Bone, "corpse" => DieLook.Rot,
            "knight" => DieLook.Blood, "gambler" => DieLook.Core, _ => e.diceLook,
        };
        public static int InitBonus(EnemyDefinition e) => EnemySpecs.TryGet(e, out var sp) ? sp.init : e.id == "gambler" ? 2 : e.initiativeBonus != 0 ? e.initiativeBonus : (e.id == "exec" ? 1 : 0);

        /// 敌人骰子是几面骰（越后面越大）。
        public static int Sides(EnemyDefinition e) => FoeBook.TryGet(e, out var fb) ? fb.Sides : EnemySpecs.TryGet(e, out var sp) ? sp.sides : e.id switch { "exec" => 12, "witch" => 8, "corpse" => 10, "knight" => 10, "gambler" => 20, _ => 6 };

        static readonly Dictionary<string, string> DieNames = new Dictionary<string, string>
        { { "exec", "铁骰 d12" }, { "witch", "骨骰 d8" }, { "corpse", "腐骨骰 d10" }, { "knight", "血骰 d10" }, { "gambler", "金骰 d20" } };

        /// 第三到第六层的敌人（用代码建，不用另外做资料档）。
        public static List<EnemyDefinition> ExtraFloors()
        {
            EnemyDefinition E(string id, string name, string floor, int hp, int armor, Color tint)
            {
                var e = ScriptableObject.CreateInstance<EnemyDefinition>();
                e.id = id; e.displayName = name; e.floorName = floor; e.maxHp = hp; e.baseArmor = armor; e.tint = tint;
                e.diceLook = Look(e);
                return e;
            }
            return new List<EnemyDefinition>
            {
                E("witch", "尸巫", "第三层 · 沼泽", 40, 0, new Color(.35f, .55f, .35f)),
                E("corpse", "巨型腐尸", "第四层 · 地牢", 70, 2, new Color(.5f, .52f, .4f)),
                E("knight", "堕落骑士", "第五层 · 血祭坛", 85, 3, new Color(.7f, .2f, .2f)),
                E("gambler", "恶魔赌徒", "第六层 · 王座", 85, 0, new Color(.75f, .6f, .25f)),
            };
        }

        /// 敌人骰子的样子。
        public static DieDefinition MakeDie(EnemyDefinition e)
        {
            var d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = e.id == "exec" ? "铁骰" : "腐骨骰";
            d.look = Look(e);
            var nums = new int[Sides(e)]; for (int i = 0; i < nums.Length; i++) nums[i] = i + 1;
            d.faces = Face.Numbers(nums);
            if (FoeBook.TryGet(e, out var fb)) d.faces = fb.faces.ToList();   // 新版：点数 + 攻 / 防 / 技
            if (DieNames.TryGetValue(e.id, out var dn)) d.displayName = dn;
            if (EnemySpecs.TryGet(e, out var sp)) d.displayName = sp.dieName;
            d.displayName = $"{LookName(d.look)} d{d.faces.Count}";
            return d;
        }

        public static string LookName(DieLook l) => l switch { DieLook.Iron => "铁骰", DieLook.Bone => "骨骰", DieLook.Blood => "血骰", DieLook.Rot => "腐骨骰", DieLook.Core => "金骰", _ => "黑木骰" };
        /// 新版：用掷出来的骰面决定招式
        public static IntentDef Decide(EnemyDefinition e, IList<Face> faces, FoeCtx ctx) => FoeBook.Decide(e, faces, ctx);

        /// 用剩下（没被砸碎）的点数决定招式。
        public static IntentDef Decide(EnemyDefinition e, IList<int> vals)
        {
            if (EnemySpecs.TryGet(e, out var spec)) return EnemySpecs.Decide(spec, vals);
            if (vals == null || vals.Count == 0)
                return new IntentDef { name = "手足无措", kind = IntentKind.Buff, armor = 0, heal = 0 };
            var v = vals.OrderBy(x => x).ToList();
            int max = v.Last(), sum = v.Sum();
            var groups = v.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).ToList();
            bool triple = groups[0].Count() >= 3;
            bool pair = groups[0].Count() >= 2;
            int pairVal = pair ? groups[0].Key : 0;
            bool straight = v.Count >= 3 && v.Distinct().Count() == v.Count && v.Last() - v.First() == v.Count - 1;

            string P(int k, int add) => add > 0 ? $"对子 {k}×2 + {add} = {k * 2 + add}" : $"对子 {k}×2 = {k * 2}";
            if (e.id == "exec")   // 2 颗 d12：点数大、骰子少
            {
                bool adj = v.Count == 2 && v[1] - v[0] == 1;
                if (pair) return new IntentDef { name = "处刑", kind = IntentKind.Attack, rank = 3, damage = pairVal * 2 + 2, hits = 1, fixedValue = true, formula = P(pairVal, 2) };
                if (adj) return new IntentDef { name = "横扫", kind = IntentKind.Attack, rank = 2, damage = 4, hits = 3, formula = $"相邻 {v[0]}-{v[1]} → 4 × 3 下" };
                if (sum <= 8) return new IntentDef { name = "举盾", kind = IntentKind.Defend, armor = 8, formula = $"点数和 {sum} ≤ 8 → 护甲 +8" };
                return new IntentDef { name = "劈砍", kind = IntentKind.Attack, rank = 0, damage = max, hits = 1, formula = $"最大 {max}" };
            }
            bool adjacent = false; for (int i = 1; i < v.Count; i++) if (v[i] - v[i - 1] == 1) adjacent = true;
            bool close = false; for (int i = 1; i < v.Count; i++) if (v[i] - v[i - 1] <= 2) close = true;
            if (e.id == "witch")   // 3 × d8
            {
                if (pair) return new IntentDef { name = "枯骨爪", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2 + 2, hits = 1, formula = P(pairVal, 2) };
                if (straight) return new IntentDef { name = "诅咒", kind = IntentKind.Attack, rank = 2, damage = 3, hits = 1, special = "curse", formula = "顺子 → 3 伤害，并把你一颗普通骰的一面变成骷髅" };   // 以前是「两颗相邻」，42% 太常出现
                return new IntentDef { name = "阴火", kind = IntentKind.Attack, rank = 0, damage = max, hits = 1, formula = $"最大 {max}" };
            }
            if (e.id == "corpse")   // 2 × d10
            {
                if (pair) return new IntentDef { name = "压碎", kind = IntentKind.Attack, rank = 1, damage = pairVal * 3, hits = 1, formula = $"对子 {pairVal}×3 = {pairVal * 3}" };
                if (sum <= 6) return new IntentDef { name = "进食", kind = IntentKind.Buff, heal = 8, formula = $"点数和 {sum} ≤ 6 → 回血 8" };
                return new IntentDef { name = "撞击", kind = IntentKind.Attack, rank = 0, damage = max + 2, hits = 1, formula = $"最大 {max} + 2 = {max + 2}" };
            }
            if (e.id == "knight")   // 3 × d10
            {
                if (triple || pair) return new IntentDef { name = "斩首", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2 + 3, hits = 1, formula = P(pairVal, 3) };
                if (straight) return new IntentDef { name = "招架", kind = IntentKind.Defend, armor = 10, reflect = 5, formula = "顺子 → 护甲 +10，打他会被反弹 5" };
                return new IntentDef { name = "剑雨", kind = IntentKind.Attack, rank = 0, damage = max + 2, hits = 1, formula = $"最大 {max} + 2 = {max + 2}" };
            }
            if (e.id == "gambler")   // 2 × d20（加注时 3 颗）
            {
                if (triple || pair) return new IntentDef { name = "全押", kind = IntentKind.Attack, rank = 1, damage = pairVal + 10, hits = 1, formula = $"对子 {pairVal} + 10 = {pairVal + 10}" };
                if (close) return new IntentDef { name = "出千", kind = IntentKind.Attack, rank = 0, damage = 3, hits = 1, special = "cheat", formula = "有两颗相差 ≤ 2 → 3 伤害，下回合把你一颗骰子翻成最小" };
                return new IntentDef { name = "抽成", kind = IntentKind.Attack, rank = 0, damage = Mathf.Max(1, max / 2), hits = 1, special = "steal", formula = $"最大 {max} ÷ 2 = {Mathf.Max(1, max / 2)}，再偷你 2 血" };
            }
            if (e.id == "ghoul")
            {
                if (pair) return new IntentDef { name = "撕咬", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2 + 1, hits = 1, formula = P(pairVal, 1) };
                if (max >= 4) return new IntentDef { name = "抓挠", kind = IntentKind.Attack, rank = 0, damage = max + 2, hits = 1, formula = $"最大 {max} + 2（利爪）= {max + 2}" };
                return new IntentDef { name = "啃食尸骨", kind = IntentKind.Buff, armor = 5, heal = 4, formula = $"最大 {max} ≤ 3 → 护甲 +5、回血 4" };
            }
            // 其他敌人：通用规则（散点不加成）
            if (triple) return new IntentDef { name = "狂暴", kind = IntentKind.Attack, rank = 3, damage = Mathf.RoundToInt(sum * 1.5f), formula = $"豹子 总和 {sum}×1.5" };
            if (straight) return new IntentDef { name = "连打", kind = IntentKind.Attack, rank = 2, damage = 3, hits = v.Count, formula = $"顺子 → 3 × {v.Count} 下" };
            if (pair) return new IntentDef { name = "重击", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2, formula = P(pairVal, 0) };
            return new IntentDef { name = "攻击", kind = IntentKind.Attack, rank = 0, damage = max, formula = $"最大 {max}" };
        }

        /// 顶部一行：特质名字 + 提示可以点立绘。
        public static string TraitShort(EnemyDefinition e)
        {
            if (EnemySpecs.TryGet(e, out var spec)) return "点立绘看招式表";
            if (e.id == "ghoul") return "特质：利爪 · 暴食　（点立绘看它的招式表）";
            if (e.id == "exec") return "特质：铁律 · 老练　（点立绘看他的招式表）";
            if (e.id == "witch") return "特质：死灵契约　（点立绘看她的招式表）";
            if (e.id == "corpse") return "特质：腐臭　（点立绘看它的招式表）";
            if (e.id == "knight") return "特质：嗜血　（点立绘看他的招式表）";
            if (e.id == "gambler") return "特质：庄家 · 出千　（点立绘看他的招式表）";
            return e.traitText;
        }

        /// 开战弹窗 / 点立绘时看到的完整资料：介绍 + 招式表 + 特质。
        public static string Sheet(EnemyDefinition e) => EnemySpecs.TryGet(e, out var sp) ? EnemySpecs.Sheet(sp) : SheetBody(e) + "\n·\u00A0" + Stance(e);
        static string SheetBody(EnemyDefinition e)
        {
            const string H = "<color=#e0b060><b>", E = "</b></color>";
            if (e.id == "ghoul") return
                "墓窖里啃食尸骨的东西。它不懂防守，只会一直扑上来。\n\n" +
                H + "它的骰子" + E + "：腐骨骰 × 2\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>撕咬</b>：对子点数 ×2 + 1\n" +
                "·\u00A0散点，最大 ≥ 4 → <b>抓挠</b>：最大 + 2（利爪）\n" +
                "·\u00A0散点，最大 ≤ 3 → <b>啃食尸骨</b>：护甲 +5、回血 4\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>暴食</b>：第 2、4 回合开始时咬住你一颗普通骰，那一回合不能用";
            if (e.id == "exec") return
                "戴铁面的刽子手，第一幕的 Boss。他只掷两颗骰子，但每颗都是 12 面的大铁骰。\n\n" +
                H + "他的骰子" + E + "：铁骰 d12 × 2（1～12）\n" +
                "你的骰子比 d12 小的话，砸不碎他的骰子。\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>处刑</b>：对子点数 ×2 + 2\n" +
                "·\u00A0两颗相邻（例如 7-8）→ <b>横扫</b>：4 × 3 下\n" +
                "·\u00A0点数和 ≤ 8 → <b>举盾</b>：护甲 +8\n" +
                "·\u00A0其他 → <b>劈砍</b>：最大那颗\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>铁律</b>：他有盾的回合，你无视护甲的招也打不穿他的盾\n" +
                "·\u00A0<b>老练</b>：先手骰 +1";
            if (e.id == "witch") return
                "沼泽里替死人说话的巫婆。她不急着杀你，她要弄脏你的骰子。\n\n" +
                H + "她的骰子" + E + "：骨骰 d8 × 3（1～8）\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>枯骨爪</b>：对子点数 ×2 + 2\n" +
                "·\u00A0顺子 → <b>诅咒</b>：3 伤害，并把你一颗普通骰的一面变成骷髅\n" +
                "·\u00A0其他 → <b>阴火</b>：最大那颗\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>死灵契约</b>：诅咒只在这一场有效，她倒下时解除（最多诅咒 2 面）";
            if (e.id == "corpse") return
                "被铁链拴在地牢里的巨大腐尸，第二幕的 Boss。\n\n" +
                H + "它的骰子" + E + "：腐骨骰 d10 × 2（1～10）\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>压碎</b>：对子点数 ×3\n" +
                "·\u00A0点数和 ≤ 6 → <b>进食</b>：回血 8\n" +
                "·\u00A0其他 → <b>撞击</b>：最大 + 2\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>腐臭</b>：开场把你一颗普通骰变成「腐骨骰 1 1 2 2 3 3」，这一场有效\n" +
                "·\u00A0护甲 2";
            if (e.id == "knight") return
                "在血祭坛前跪了一百年的骑士，第三幕的 Boss。你越贪心，他越强。\n\n" +
                H + "他的骰子" + E + "：血骰 d10 × 3（1～10）\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>斩首</b>：对子点数 ×2 + 3\n" +
                "·\u00A0顺子 → <b>招架</b>：护甲 +10，打他会被反弹 5\n" +
                "·\u00A0其他 → <b>剑雨</b>：最大 + 2\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>嗜血</b>：你每重掷一次，他回 4 血\n" +
                "·\u00A0护甲 3";
            if (e.id == "gambler") return
                "坐在王座上的恶魔，最终的庄家。骰子是他的，规则也是他的。\n\n" +
                H + "他的骰子" + E + "：金骰 d20 × 2（1～20）\n" +
                "你的骰子比 d20 小，砸不碎他的骰子。\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>全押</b>：对子点数 + 10\n" +
                "·\u00A0有两颗相差 ≤ 2 → <b>出千</b>：3 伤害，下回合把你一颗骰子翻成最小\n" +
                "·\u00A0其他 → <b>抽成</b>：最大的一半，再偷你 2 血\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>庄家</b>：先手骰 +2";
            return e.intro;
        }

        /// 旧接口：一行招式表。
        public static string Table(EnemyDefinition e) => Sheet(e);
        /// 音效用哪一只的（新怪借用旧怪的叫声）
        public static string SoundId(EnemyDefinition e) => EnemySpecs.TryGet(e, out var sp) ? sp.soundAs : e.id;

        // 招式表每一行配一个例子：掷出这几个点数就是这一招（玩家一看骰面就懂）
        static readonly Dictionary<string, int[][]> Examples = new Dictionary<string, int[][]>
        {
            { "ghoul",   new[] { new[] { 4, 4 }, new[] { 5, 2 }, new[] { 3, 1 } } },
            { "exec",    new[] { new[] { 7, 7 }, new[] { 7, 8 }, new[] { 2, 5 }, new[] { 10, 3 } } },
            { "witch",   new[] { new[] { 5, 5, 2 }, new[] { 3, 4, 5 }, new[] { 2, 5, 7 } } },
            { "corpse",  new[] { new[] { 6, 6 }, new[] { 1, 4 }, new[] { 9, 3 } } },
            { "knight",  new[] { new[] { 7, 7, 2 }, new[] { 4, 5, 6 }, new[] { 9, 2, 6 } } },
            { "gambler", new[] { new[] { 13, 13 }, new[] { 12, 14 }, new[] { 18, 5 } } },
        };
        /// 把资料拆成三段：开头（介绍 + 骰子）、招式表每一行（配例子）、结尾（特质）
        public static (string head, List<(int[] ex, string text)> moves, string tail) SheetParts(EnemyDefinition e)
        {
            string s = Sheet(e);
            const string H = "<color=#e0b060><b>";
            int a = s.IndexOf(H + "招式表"), b = s.IndexOf(H + "特质");
            var moves = new List<(int[], string)>();
            if (a < 0 || b < a) return (s, moves, "");
            string head = s.Substring(0, a).TrimEnd('\n'), tail = s.Substring(b);
            var lines = s.Substring(a, b - a).Split('\n');
            Examples.TryGetValue(e.id, out var ex);
            if (EnemySpecs.TryGet(e, out var spx)) ex = EnemySpecs.Examples(spx);
            int k = 0;
            foreach (var l in lines)
            {
                if (!l.StartsWith("·")) continue;
                string t = l.Substring(1).TrimStart('\u00A0', ' ');
                moves.Add((ex != null && k < ex.Length ? ex[k] : null, t));
                k++;
            }
            return (head, moves, tail);
        }

        /// 他赢了先手骰时：抢攻（先出手，伤害 +2，你看得到他的招）还是观望（你先出招，看不到他的招）
        public static bool Rushes(EnemyDefinition e, int hp) => EnemySpecs.TryGet(e, out var sp)
            ? (sp.stance == 0 || (sp.stance == 2 && hp * 2 >= e.maxHp))
            : e.id switch
        {
            "exec" => false, "knight" => false,
            "gambler" => hp * 2 >= e.maxHp,
            _ => true,   // 食尸鬼、尸巫、巨型腐尸：只会扑上来
        };
        static string Stance(EnemyDefinition e) => e.id switch
        {
            "exec" or "knight" => "<b>沉稳</b>：赢了先手骰会<b>观望</b>，让你先出招、不给你看他的招",
            "gambler" => "<b>赌性</b>：赢了先手骰，血多时<b>抢攻</b>，血少时<b>观望</b>",
            _ => "<b>莽撞</b>：赢了先手骰一定<b>抢攻</b>（伤害 +2，但你看得到它的招）",
        };
    }
}
