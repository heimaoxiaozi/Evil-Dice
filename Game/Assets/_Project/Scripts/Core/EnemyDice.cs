using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 敌人掷骰：掷出的点数 → 牌型 → 这回合的招式。每个敌人有自己的招式表。
    public static class EnemyDice
    {
        public static int Count(EnemyDefinition e) => e.id == "exec" ? 2 : e.diceCount > 0 ? e.diceCount : 2;   // 刽子手是第二层 Boss：2 颗 d12
        public static DieLook Look(EnemyDefinition e) => e.id == "exec" ? DieLook.Iron : e.id == "ghoul" ? DieLook.Rot : e.diceLook;
        public static int InitBonus(EnemyDefinition e) => e.initiativeBonus != 0 ? e.initiativeBonus : (e.id == "exec" ? 1 : 0);

        /// 敌人骰子是几面骰（Boss 用大骰）。
        public static int Sides(EnemyDefinition e) => e.id == "exec" ? 12 : 6;

        /// 敌人骰子的样子。
        public static DieDefinition MakeDie(EnemyDefinition e)
        {
            var d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = e.id == "exec" ? "铁骰" : "腐骨骰";
            d.look = Look(e);
            var nums = new int[Sides(e)]; for (int i = 0; i < nums.Length; i++) nums[i] = i + 1;
            d.faces = Face.Numbers(nums);
            if (e.id == "exec") d.displayName = "铁骰 d12";
            return d;
        }

        /// 用剩下（没被砸碎）的点数决定招式。
        public static IntentDef Decide(EnemyDefinition e, IList<int> vals)
        {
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
                if (pair) return new IntentDef { name = "处刑", kind = IntentKind.Attack, rank = 3, damage = pairVal * 2 + 4, hits = 1, fixedValue = true, formula = P(pairVal, 4) };
                if (adj) return new IntentDef { name = "横扫", kind = IntentKind.Attack, rank = 2, damage = 4, hits = 3, formula = $"相邻 {v[0]}-{v[1]} → 4 × 3 下" };
                if (sum <= 8) return new IntentDef { name = "举盾", kind = IntentKind.Defend, armor = 8, formula = $"点数和 {sum} ≤ 8 → 护甲 +8" };
                return new IntentDef { name = "劈砍", kind = IntentKind.Attack, rank = 0, damage = max + 1, hits = 1, formula = $"最大 {max} + 1（巨斧）= {max + 1}" };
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
            if (e.id == "ghoul") return "特质：利爪 · 暴食　（点立绘看它的招式表）";
            if (e.id == "exec") return "特质：巨斧 · 铁律 · 老练　（点立绘看他的招式表）";
            return e.traitText;
        }

        /// 开战弹窗 / 点立绘时看到的完整资料：介绍 + 招式表 + 特质。
        public static string Sheet(EnemyDefinition e)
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
                "·\u00A0<b>利爪</b>：散点攻击 +2（这是它的能力，你的散点没有）\n" +
                "·\u00A0<b>暴食</b>：第 2、4 回合开始时咬住你一颗普通骰，那一回合不能用";
            if (e.id == "exec") return
                "戴铁面的刽子手，第二层的Boss。他只掷两颗骰子，但每颗都是 12 面的大铁骰。\n\n" +
                H + "他的骰子" + E + "：铁骰 d12 × 2（1～12）\n" +
                "你的骰子比 d12 小的话，砸不碎他的骰子。\n\n" +
                H + "招式表" + E + "（掷出什么就出什么招）\n" +
                "·\u00A0对子 → <b>处刑</b>：对子点数 ×2 + 4\n" +
                "·\u00A0两颗相邻（例如 7-8）→ <b>横扫</b>：4 × 3 下\n" +
                "·\u00A0点数和 ≤ 8 → <b>举盾</b>：护甲 +8\n" +
                "·\u00A0其他 → <b>劈砍</b>：最大 + 1（巨斧）\n\n" +
                H + "特质" + E + "\n" +
                "·\u00A0<b>巨斧</b>：劈砍 +1\n"  +
                "·\u00A0<b>铁律</b>：他举盾的回合，盾先生效，你的对子不能无视护甲\n" +
                "·\u00A0<b>老练</b>：先手骰 +1";
            return e.intro;
        }

        /// 旧接口：一行招式表。
        public static string Table(EnemyDefinition e) => Sheet(e);
    }
}
