using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    public enum IntentKind { Attack, Defend, Buff }
    public enum EnemyTrait { None, Gluttony, IronLaw }

    /// 敌人的一个意图。rank：0 散点 / 1 对子 / 2 顺子 / 3 豹子（用来拼招）。
    [Serializable]
    public class IntentDef
    {
        public string name = "抓挠";
        public IntentKind kind = IntentKind.Attack;
        [Range(0, 3)] public int rank;
        public int damage = 6;
        public int hits = 1;
        public int armor;
        public int heal;
        public bool fixedValue;   // 不做 ±1 浮动（例如处刑）
        [NonSerialized] public string formula;   // 算式，例如「最大 5 + 2（利爪）= 7」
        [NonSerialized] public int reflect;      // 打他会反弹的伤害（堕落骑士·招架）
        [NonSerialized] public string special;   // curse 诅咒 / cheat 出千 / steal 偷血
        // —— 新版怪物骰（点数 + 攻 / 防 / 技）——
        [NonSerialized] public int shield;          // 这回合的盾（防骰相加，不累积）
        [NonSerialized] public string skill;        // 技能 id（FoeBook）
        [NonSerialized] public int skillN;          // 掷到几颗技（最多算 2）
        [NonSerialized] public string head;         // 意图卡大字，例如「攻 9 · 盾 3 · 吸血」
        [NonSerialized] public System.Collections.Generic.List<int> hitList;   // 分开打的每一下
    }

    /// 敌人定义。敌人每回合自己掷骰，掷出的牌型决定招式（规则在 EnemyDice.cs）。
    /// pattern 是旧版的固定意图表，只在敌人没有骰子时使用。
    [CreateAssetMenu(menuName = "DiceCombat/Enemy", fileName = "Enemy_")]
    public class EnemyDefinition : ScriptableObject
    {
        public string id = "ghoul";
        public string displayName = "食尸鬼";
        public string floorName = "第一层 · 墓窖";
        public int maxHp = 30;
        public int baseArmor;
        public EnemyTrait trait;
        [TextArea] public string traitText;
        [TextArea] public string intro;
        public Sprite portrait;           // 立绘（AI 出图后拖进来）；空着就显示占位剪影
        public Color tint = new Color(0.6f, 0.4f, 0.6f);
        public List<IntentDef> pattern = new List<IntentDef>();

        [Header("敌人的骰子")]
        [Tooltip("每回合掷几颗；0 = 用默认（食尸鬼 2、刽子手 3）")] public int diceCount;
        public DieLook diceLook = DieLook.Rot;
        [Tooltip("先手骰加成（刽子手 +1）")] public int initiativeBonus;
    }
}
