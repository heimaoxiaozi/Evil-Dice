using System.Collections.Generic;
using System.Linq;

namespace DiceCombat
{
    /// 护符：被动效果。Boss 一定掉、商店也卖，一局最多带 3 个。
    public static class Charms
    {
        public const int Max = 3;
        public static readonly (string id, string name, string desc)[] All =
        {
            ("fang",  "磨利的牙", "对子类招式伤害 +2"),
            ("chain", "连环锁",   "顺子类招式多打一下（再打一次最小那颗）"),
            ("oath",  "铁誓",     "完美格挡时回 3 血"),
            ("lead",  "灌铅",     "第一次重掷后，点数最小那颗 +1"),
            ("drum",  "战鼓",     "拼招赢了，伤害 ×1.5"),
            ("bat",   "吸血蝠",   "一次打出 10 以上伤害时，回 2 血"),
            ("miser", "守财奴",   "每打赢一层多拿 6 筹码"),
            ("seer",  "先知之眼", "先手骰 +2"),
            ("plate", "骨盾",     "有拿盾时，盾的点数 +2"),
            ("lucky", "赌徒硬币", "第 2 次重掷不扣血"),
        };
        public static string Name(string id) => All.FirstOrDefault(c => c.id == id).name ?? id;
        public static string Desc(string id) => All.FirstOrDefault(c => c.id == id).desc ?? "";
    }
}
