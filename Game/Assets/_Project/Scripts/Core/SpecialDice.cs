using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    /// 新增的 8 种特殊骰（用代码建，不另外做资料档）。开局三选一、战利品两选一、商店都从这里抽。
    public static class SpecialDice
    {
        static Face N(int v) => Face.Num(v);
        static Face K(FaceKind k) => Face.Of(k);

        static DieDefinition Make(string name, DieLook look, string desc, params Face[] faces)
        {
            var d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = name; d.look = look; d.description = desc;
            d.faces = new List<Face>(faces);
            return d;
        }

        public static List<DieDefinition> Extra() => new List<DieDefinition>
        {
            Make("双子骰", DieLook.Bone, "只有 2、4、6，好凑对子，点数又大", N(2), N(2), N(4), N(4), N(6), N(6)),
            Make("狂徒骰", DieLook.Blood, "一半 1、一半 6：赌豹子、蛇眼、魔王", N(1), N(1), N(1), N(6), N(6), N(6)),
            Make("顺骰", DieLook.Wood, "1 到 5 加一面 Joker，顺子流", N(1), N(2), N(3), N(4), N(5), K(FaceKind.Wild)),
            Make("铁壁骰", DieLook.Iron, "3、4 和两面荆棘：荆棘朝上，他打你就被反伤 3", N(3), N(3), N(4), N(4), K(FaceKind.Thorn), K(FaceKind.Thorn)),
            Make("窥视骰", DieLook.Bone, "抢先手：窥视（下回合先手 +3）、爆（多掷一颗）", N(1), N(2), N(3), K(FaceKind.Eye), K(FaceKind.Eye), K(FaceKind.Boom)),
            Make("献祭骰", DieLook.Blood, "两面骷髅、四面 6：两颗骷髅就献祭打 12", K(FaceKind.Skull), K(FaceKind.Skull), N(6), N(6), N(6), N(6)),
            Make("血盟骰", DieLook.Rot, "两面血（出招时回 3 血），边打边回", K(FaceKind.Blood), K(FaceKind.Blood), N(3), N(4), N(5), N(6)),
            Make("贪婪骰", DieLook.Core, "掷到金币得 3 筹码，三面 1 很弱", N(1), N(1), N(1), N(6), N(6), K(FaceKind.Coin)),
        };
    }
}
