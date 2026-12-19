using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 敌人掷骰：掷出的点数 → 牌型 → 这回合的招式。每个敌人有自己的招式表。
    public static class EnemyDice
    {
        public static int Count(EnemyDefinition e) => e.diceCount > 0 ? e.diceCount : (e.id == "exec" ? 3 : 2);
        public static DieLook Look(EnemyDefinition e) => e.id == "exec" ? DieLook.Iron : e.id == "ghoul" ? DieLook.Rot : e.diceLook;
        public static int InitBonus(EnemyDefinition e) => e.initiativeBonus != 0 ? e.initiativeBonus : (e.id == "exec" ? 1 : 0);

        /// 敌人骰子的样子（普通 d6）。
        public static DieDefinition MakeDie(EnemyDefinition e)
        {
            var d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = e.id == "exec" ? "铁骰" : "腐骨骰";
            d.look = Look(e);
            d.faces = Face.Numbers(1, 2, 3, 4, 5, 6);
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

            if (e.id == "exec")
            {
                if (triple) return new IntentDef { name = "处刑", kind = IntentKind.Attack, rank = 3, damage = 20, hits = 1, fixedValue = true };
                if (straight) return new IntentDef { name = "横扫", kind = IntentKind.Attack, rank = 2, damage = 4, hits = 3 };
                if (pair) return new IntentDef { name = "重劈", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2 + 2, hits = 1 };
                if (sum <= 9 && v.Count >= 3) return new IntentDef { name = "举盾", kind = IntentKind.Defend, armor = 8 };
                return new IntentDef { name = "劈砍", kind = IntentKind.Attack, rank = 0, damage = max + 3, hits = 1 };
            }
            if (e.id == "ghoul")
            {
                if (pair) return new IntentDef { name = "撕咬", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2 + 1, hits = 1 };
                if (max >= 4) return new IntentDef { name = "抓挠", kind = IntentKind.Attack, rank = 0, damage = max + 2, hits = 1 };
                return new IntentDef { name = "啃食尸骨", kind = IntentKind.Buff, armor = 5, heal = 4 };
            }
            // 其他敌人：通用规则
            if (triple) return new IntentDef { name = "狂暴", kind = IntentKind.Attack, rank = 3, damage = Mathf.RoundToInt(sum * 1.5f) };
            if (straight) return new IntentDef { name = "连打", kind = IntentKind.Attack, rank = 2, damage = 3, hits = v.Count };
            if (pair) return new IntentDef { name = "重击", kind = IntentKind.Attack, rank = 1, damage = pairVal * 2 };
            return new IntentDef { name = "攻击", kind = IntentKind.Attack, rank = 0, damage = max + 1 };
        }

        /// 招式表（给规则说明看）。
        public static string Table(EnemyDefinition e)
        {
            if (e.id == "exec") return "铁骰 ×3：豹子＝处刑 20；顺子＝横扫 4×3；对子＝重劈（对子点数×2+2）；点数和 ≤9＝举盾 +8 护甲；其他＝劈砍（最大点+3）。先手骰 +1。";
            if (e.id == "ghoul") return "腐骨骰 ×2：对子＝撕咬（对子点数×2+1）；最大点 ≥4＝抓挠（最大点+2）；其他＝啃食尸骨（护甲 +5、回血 4）。";
            return "";
        }
    }
}
