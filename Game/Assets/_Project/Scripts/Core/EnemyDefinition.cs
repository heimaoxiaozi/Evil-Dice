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
    }

    /// 敌人定义。意图按顺序循环，数值每次 ±1 浮动。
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
    }
}
