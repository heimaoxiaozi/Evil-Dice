using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    /// 新增的 8 种特殊骰（用代码建，不另外做资料档）。开局三选一、战利品两选一、商店都从这里抽。
    public static class SpecialDice
    {
        static Face N(int v) => Face.Num(v);
        static Face A(int v) => Face.Num(v, Sym.Atk);
        static Face D(int v) => Face.Num(v, Sym.Def);
        static Face M(int v) => Face.Num(v, Sym.Mag);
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
            Make("双子骰", DieLook.Bone, "2、4、6 各两面（一攻一防），好凑对子", A(2), D(2), A(4), D(4), A(6), D(6)),
            Make("狂徒骰", DieLook.Blood, "三面 1、三面 6，全是攻：要嘛很痛要嘛很弱", A(1), A(1), A(1), A(6), A(6), A(6)),
            Make("顺骰", DieLook.Wood, "1 到 5 加一面 Joker，顺子流", A(1), D(2), M(3), A(4), D(5), K(FaceKind.Wild)),
            Make("铁壁骰", DieLook.Iron, "防 3、防 4 和两面荆棘：荆棘朝上，他打你就被反伤 3", D(3), D(3), D(4), D(4), K(FaceKind.Thorn), K(FaceKind.Thorn)),
            Make("窥视骰", DieLook.Bone, "抢先手：窥视（下回合先手 +3）、爆（多掷一颗）", M(1), M(2), M(3), K(FaceKind.Eye), K(FaceKind.Eye), K(FaceKind.Boom)),
            Make("献祭骰", DieLook.Blood, "两面骷髅、四面攻 6：两颗骷髅就献祭打 12", K(FaceKind.Skull), K(FaceKind.Skull), A(6), A(6), A(6), A(6)),
            Make("血盟骰", DieLook.Rot, "两面血（出招时回 3 血），边打边回", K(FaceKind.Blood), K(FaceKind.Blood), A(3), D(4), M(5), A(6)),
            Make("秘法骰", DieLook.Core, "全是魔：3 到 6，法师流的魔力来源", M(3), M(3), M(4), M(5), M(6), K(FaceKind.Coin)),
        };
    }
}
