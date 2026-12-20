using System.Collections.Generic;
using System.Linq;

namespace DiceCombat
{
    /// 怪物的骰子：每面「点数 + 攻 / 防」或「技」（专属技能）。跟你的骰子同一套规则：
    /// 攻骰相加打你、防骰相加是它这回合的盾（不累积）、技发动技能（两颗技 = 强化版）。
    /// 对子 ×2、顺子 +2、三颗一样 ×1.5 也一样适用。
    public class FoeDef
    {
        public string id, skill, skillName, skillText, doubleText, phase2Text;
        public int count = 2, atkPlus;
        public bool split;             // 攻骰分开打（鼠群、鞭刑者）
        public List<Face> faces;
        public int Sides => faces.Count;
    }

    /// 掷骰时需要知道的战况
    public class FoeCtx
    {
        public int playerHp, playerMax, nextAtkBonus, spellsCast, rule;   // rule：恶魔赌徒第二阶段的规则牌（0 没有 1 血桌 2 铁桌 3 空桌）
        public bool phase2;
    }

    public static class FoeBook
    {
        static Face A(int v) => Face.Num(v, Sym.Atk);
        static Face D(int v) => Face.Num(v, Sym.Def);
        static Face S => Face.Of(FaceKind.Skill);
        static List<Face> L(params Face[] f) => f.ToList();

        public static readonly Dictionary<string, FoeDef> All = new Dictionary<string, FoeDef>
        {
            // —— 第 1 幕 · 墓窖（d6）——
            ["ghoul"] = new FoeDef { id = "ghoul", faces = L(A(2), A(3), A(4), A(5), D(2), S), skill = "gnaw", skillName = "啃尸骨", skillText = "回 4 血", doubleText = "回 8 血 + 护甲 3" },
            ["archer"] = new FoeDef { id = "archer", faces = L(A(2), A(3), A(4), A(5), D(1), S), skill = "volley", skillName = "穿心箭", skillText = "这一箭无视你的盾", doubleText = "无视盾，再多射一箭 3" },
            ["rats"] = new FoeDef { id = "rats", count = 4, split = true, faces = L(A(1), A(1), A(2), A(2), D(1), S), skill = "bite", skillName = "咬", skillText = "你流血：下回合 -2", doubleText = "流血 3 回合" },
            ["keeper"] = new FoeDef { id = "keeper", faces = L(A(3), A(4), D(3), D(4), D(5), S), skill = "dig", skillName = "掘墓", skillText = "护甲永久 +3", doubleText = "护甲永久 +3，再回 5 血" },
            ["exec"] = new FoeDef { id = "exec", faces = L(A(3), A(4), A(5), A(6), D(4), S), skill = "execute", skillName = "处刑", skillText = "你的血不到一半时，这回合攻击 ×2", doubleText = "这回合攻击 ×2", phase2Text = "第二阶段：杀红了眼，他的防骰全部当攻骰" },
            // —— 第 2 幕 · 沼泽（d8）——
            ["witch"] = new FoeDef { id = "witch", faces = L(A(2), A(3), A(4), A(5), A(6), D(2), D(3), S), skill = "curse", skillName = "诅咒", skillText = "你一颗普通骰的一面变成骷髅（她死了就解除）", doubleText = "变两面" },
            ["toad"] = new FoeDef { id = "toad", count = 3, faces = L(A(1), A(2), A(3), A(4), A(5), D(2), D(3), S), skill = "poison", skillName = "毒液", skillText = "中毒：接下来 3 回合每回合 -2", doubleText = "每回合 -3" },
            ["drowned"] = new FoeDef { id = "drowned", faces = L(A(3), A(4), A(5), A(6), D(2), D(3), D(4), S), skill = "drag", skillName = "拖下水", skillText = "下回合锁住你一颗骰（花一次重掷可以解开）", doubleText = "锁两颗" },
            ["priest"] = new FoeDef { id = "priest", count = 3, faces = L(A(2), A(3), A(4), D(3), D(4), D(5), S, S), skill = "pray", skillName = "祷告", skillText = "回 6 血", doubleText = "回 6 血，你下回合不能重掷" },
            ["corpse"] = new FoeDef { id = "corpse", count = 2, faces = L(A(3), A(4), A(5), A(6), D(3), D(4), D(5), S), skill = "devour", skillName = "吞噬", skillText = "你这回合的盾减半", doubleText = "你这回合的盾归零", phase2Text = "第二阶段：吐出 2 只小尸鼠，每只每回合咬你 2；你的攻击每一下会先打死一只" },
            // —— 第 3 幕 · 血祭坛（d10）——
            ["bats"] = new FoeDef { id = "bats", count = 4, split = true, faces = L(A(1), A(2), A(2), A(3), A(3), A(4), D(1), D(2), S, S), skill = "drain", skillName = "吸血", skillText = "打你多少就回多少", doubleText = "吸血，再多回 3" },
            ["acolyte"] = new FoeDef { id = "acolyte", faces = L(A(3), A(4), A(5), A(6), A(7), D(3), D(4), D(5), S, S), skill = "sacrifice", skillName = "献祭", skillText = "自己掉 4 血，下回合攻击 +6", doubleText = "下回合攻击 +10" },
            ["flagellant"] = new FoeDef { id = "flagellant", count = 3, split = true, faces = L(A(2), A(3), A(4), A(5), A(6), D(2), D(3), D(4), S, S), skill = "lash", skillName = "鞭笞", skillText = "这回合每一下 +2", doubleText = "每一下 +4" },
            ["nun"] = new FoeDef { id = "nun", faces = L(A(4), A(5), A(6), A(7), A(8), D(4), D(5), D(6), S, S), skill = "thorn", skillName = "血刺", skillText = "吸血：打你多少回多少，再 +3", doubleText = "吸血，你下回合的法术都贵 2" },
            ["knight"] = new FoeDef { id = "knight", count = 2, faces = L(A(3), A(4), A(5), A(6), A(7), D(4), D(5), D(6), S, S), skill = "parry", skillName = "招架", skillText = "这回合你一下打他超过 5，被反弹 3", doubleText = "反弹 6", phase2Text = "第二阶段：你每放一个法术，他的攻击永久 +2" },
            // —— 第 4 幕 · 王座（d12）——
            ["golem"] = new FoeDef { id = "golem", faces = L(A(4), A(5), A(6), A(7), A(8), A(9), D(4), D(5), D(6), D(7), S, S), skill = "crush", skillName = "碾压", skillText = "无视你一半的盾", doubleText = "完全无视你的盾" },
            ["bouncer"] = new FoeDef { id = "bouncer", count = 3, faces = L(A(3), A(4), A(5), A(6), A(7), A(8), D(3), D(4), D(5), D(6), S, S), skill = "threat", skillName = "威吓", skillText = "你下回合先手骰 -3", doubleText = "这回合攻击 +5" },
            ["fiend"] = new FoeDef { id = "fiend", faces = L(A(4), A(5), A(6), A(7), A(8), A(9), A(10), D(4), D(5), D(6), S, S), skill = "chips", skillName = "吞金", skillText = "偷你 5 筹码，自己回 5 血", doubleText = "偷 10 筹码，回 10 血" },
            ["dealer"] = new FoeDef { id = "dealer", count = 3, faces = L(A(3), A(4), A(5), A(6), A(7), A(8), D(4), D(5), D(6), D(7), S, S), skill = "shuffle", skillName = "洗牌", skillText = "你下次掷骰后，他重掷你点数最大的一颗", doubleText = "重掷你最大的两颗" },
            ["gambler"] = new FoeDef { id = "gambler", count = 2, faces = L(A(4), A(5), A(6), A(7), A(8), A(9), A(10), D(5), D(6), D(7), S, S), skill = "cheat", skillName = "出千", skillText = "你下次掷骰后，把你最大的骰翻成最小（花一次重掷可以重掷它）", doubleText = "全押：这回合攻击 ×2", phase2Text = "第二阶段：每回合翻一张规则牌（血桌：双方攻骰 +3／铁桌：双方防骰 ×2／空桌：双方不能用法术和技能）" },
        };

        public static bool TryGet(EnemyDefinition e, out FoeDef f) { f = null; return e != null && All.TryGetValue(e.id, out f); }
        public static readonly string[] RuleNames = { "", "血桌：双方攻骰 +3", "铁桌：双方防骰 ×2", "空桌：双方不能用法术和技能" };

        /// 掷出来的骰面 → 这回合的意图
        public static IntentDef Decide(EnemyDefinition e, IList<Face> faces, FoeCtx ctx)
        {
            ctx ??= new FoeCtx();
            TryGet(e, out var f);
            var notes = new List<string>();
            var ds = new List<(int raw, int v, Sym s)>();
            int skills = 0;
            foreach (var x in faces)
            {
                if (x.kind == FaceKind.Skill) { skills++; continue; }
                if (!x.IsNumber) continue;
                var s = x.Symbol;
                if (ctx.phase2 && e.id == "exec" && s == Sym.Def) s = Sym.Atk;   // 刽子手第二阶段：防全当攻
                ds.Add((x.value, x.value, s));
            }
            // 对子 ×2、顺子 +2、三颗一样 ×1.5
            var groups = ds.GroupBy(d => d.raw).ToList();
            var tri = groups.FirstOrDefault(g => g.Count() >= 3);
            if (tri != null) { ds = ds.Select(d => d.raw == tri.Key ? (d.raw, (int)System.Math.Round(d.v * 1.5), d.s) : d).ToList(); notes.Add($"三颗 {tri.Key} ×1.5"); }
            else foreach (var g in groups.Where(g => g.Count() == 2)) { ds = ds.Select(d => d.raw == g.Key ? (d.raw, d.v * 2, d.s) : d).ToList(); notes.Add($"对子 {g.Key}-{g.Key} ×2"); }
            var vals = ds.Select(d => d.raw).Distinct().OrderBy(v => v).ToList();
            for (int i = 0; i + 2 < vals.Count; i++)
                if (vals[i + 1] == vals[i] + 1 && vals[i + 2] == vals[i] + 2)
                {
                    var run = new HashSet<int> { vals[i], vals[i] + 1, vals[i] + 2 };
                    ds = ds.Select(d => run.Contains(d.raw) ? (d.raw, d.v + 2, d.s) : d).ToList(); notes.Add($"顺子 +2"); break;
                }
            if (ctx.rule == 1) ds = ds.Select(d => d.s == Sym.Atk ? (d.raw, d.v + 3, d.s) : d).ToList();
            if (ctx.rule == 2) ds = ds.Select(d => d.s == Sym.Def ? (d.raw, d.v * 2, d.s) : d).ToList();
            if (ctx.rule == 3) skills = 0;
            var atks = ds.Where(d => d.s == Sym.Atk).Select(d => d.v + (f?.atkPlus ?? 0)).ToList();
            int shield = ds.Where(d => d.s == Sym.Def).Sum(d => d.v);
            var it = new IntentDef { kind = IntentKind.Buff, hits = 1, damage = 0, name = "" };
            it.shield = shield; it.skillN = System.Math.Min(skills, 2); it.skill = it.skillN > 0 ? f?.skill : null;
            bool split = f != null && f.split;
            int lash = it.skill == "lash" ? (it.skillN >= 2 ? 4 : 2) : 0;
            int bonus = ctx.nextAtkBonus + (e.id == "knight" && ctx.phase2 ? 2 * ctx.spellsCast : 0) + (it.skill == "threat" && it.skillN >= 2 ? 5 : 0);
            if (atks.Count > 0)
            {
                if (split) { it.hits = atks.Count; it.damage = atks.Max(); it.hitList = atks.Select(a => a + lash).ToList(); if (bonus > 0) it.hitList[0] += bonus; }
                else { it.damage = atks.Sum() + bonus; it.hits = 1; }
                int mul = 1;
                if (it.skill == "execute" && (it.skillN >= 2 || ctx.playerHp * 2 < ctx.playerMax)) mul = 2;
                if (it.skill == "cheat" && it.skillN >= 2) mul = 2;
                if (mul > 1) { if (it.hitList != null) it.hitList = it.hitList.Select(h => h * mul).ToList(); else it.damage *= mul; notes.Add("×2"); }
                if (it.skill == "volley" && it.skillN >= 2) { it.hitList = new List<int> { it.damage, 3 }; it.hits = 2; }
                if (it.hitList != null) { it.hits = it.hitList.Count; it.damage = it.hitList.Max(); }
                it.kind = IntentKind.Attack;
            }
            else if (shield > 0) it.kind = IntentKind.Defend;
            // 显示
            var head = new List<string>();
            if (atks.Count > 0) head.Add(it.hitList != null ? $"攻 {string.Join("+", it.hitList)}" : $"攻 {it.damage}");
            if (shield > 0) head.Add($"盾 {shield}");
            if (it.skill != null) head.Add(f.skillName + (it.skillN >= 2 ? "×2" : ""));
            if (head.Count == 0) head.Add("发呆");
            it.name = it.skill != null ? f.skillName : atks.Count > 0 ? "攻击" : shield > 0 ? "举盾" : "发呆";
            it.head = string.Join(" · ", head);
            var detail = new List<string>();
            if (notes.Count > 0) detail.Add(string.Join("、", notes));
            if (bonus > 0) detail.Add($"攻击 +{bonus}");
            if (it.skill != null) detail.Add($"{f.skillName}：{(it.skillN >= 2 ? f.doubleText : f.skillText)}");
            if (ctx.rule > 0) detail.Add(RuleNames[ctx.rule]);
            it.formula = detail.Count > 0 ? string.Join("；", detail) : "";
            it.rank = 0;
            return it;
        }

        /// 开战资料：骰子、技能
        public static string Sheet(FoeDef f, EnemyDefinition e)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color=#e0b060><b>技能 · {f.skillName}</b></color>\n");
            sb.Append($"·\u00A0一颗技：{f.skillText}\n·\u00A0两颗技：{f.doubleText}\n");
            if (f.split) sb.Append("·\u00A0攻骰分开打：每颗打一下（荆棘一下反一次）\n");
            if (f.phase2Text != null) sb.Append($"\n<color=#ff9a5c><b>血剩一半</b></color>：{f.phase2Text.Replace("第二阶段：", "")}\n");
            return sb.ToString();
        }
    }
}
