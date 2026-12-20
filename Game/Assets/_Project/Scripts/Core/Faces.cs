using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    public enum FaceKind { Number, Skull, Boom, Eye, Wild, Thorn, Blood, Coin, Skill }
    /// 你的骰子数字面上的符号：攻（打人）、防（挡伤害）、魔（存魔力）。None = 按点数自动给（1防 2魔 3攻 4防 5魔 6攻 …）
    public enum Sym { None, Atk, Def, Mag }

    /// 骰子的一面：数字面（1~6）或特殊面。
    [Serializable]
    public struct Face
    {
        public FaceKind kind;
        [Range(0, 20)] public int value;
        public Sym sym;
        public string tag;   // 骨骰地牢：符文面（暴、毒、盾、万），显示在数字下面

        public static Face Num(int v) => new Face { kind = FaceKind.Number, value = v };
        public static Face Num(int v, Sym s) => new Face { kind = FaceKind.Number, value = v, sym = s };
        /// 这一面实际的符号（没指定就按点数：1防 2魔 3攻 4防 5魔 6攻，7 以上照这个规律循环）
        public Sym Symbol => kind != FaceKind.Number ? Sym.None : sym != Sym.None ? sym : DefaultSym(value);
        public static Sym DefaultSym(int v) => (((v - 1) % 3 + 3) % 3) switch { 0 => Sym.Def, 1 => Sym.Mag, _ => Sym.Atk };
        public static string SymName(Sym s) => s switch { Sym.Atk => "攻", Sym.Def => "防", Sym.Mag => "魔", _ => "" };
        public static string SymColor(Sym s) => s switch { Sym.Atk => "#e8605a", Sym.Def => "#6fa2e0", Sym.Mag => "#b48ae8", _ => "#cccccc" };
        /// 显示用：例如「5攻」
        public string Text => kind == FaceKind.Number ? $"{value}{SymName(Symbol)}" : Label;
        public static Face Of(FaceKind k) => new Face { kind = k, value = 0 };

        public bool IsNumber => kind == FaceKind.Number;
        public bool CanCombo => kind == FaceKind.Number || kind == FaceKind.Wild;

        public string Label => kind switch
        {
            FaceKind.Number => value.ToString(),
            FaceKind.Skull => "骷",
            FaceKind.Boom => "爆",
            FaceKind.Eye => "窥",
            FaceKind.Wild => "J",
            FaceKind.Thorn => "棘",
            FaceKind.Blood => "血",
            FaceKind.Coin => "金",
            FaceKind.Skill => "技",
            _ => "?"
        };

        public static string Name(FaceKind k) => k switch
        {
            FaceKind.Skull => "骷髅", FaceKind.Boom => "爆", FaceKind.Eye => "窥视",
            FaceKind.Wild => "Joker", FaceKind.Thorn => "荆棘", FaceKind.Blood => "血", FaceKind.Coin => "金币", FaceKind.Skill => "技能", _ => "数字"
        };

        public static string Desc(FaceKind k) => k switch
        {
            FaceKind.Skull => "没有点数和符号；掷到时你自伤 2。同时两颗骷髅触发「献祭」",
            FaceKind.Boom => "多掷一颗骰子（最多 4 颗）",
            FaceKind.Eye => "下一回合先手骰 +3，更容易抢到先手",
            FaceKind.Wild => "当 6 点，符号随你用（攻、防、魔都行），自动算最好的方案",
            FaceKind.Thorn => "没有点数；朝上时他打你会被反伤 3",
            FaceKind.Blood => "没有点数；出招时朝上就回 3 血",
            FaceKind.Coin => "没有点数；出招时朝上得 3 筹码",
            _ => ""
        };

        public static List<Face> Numbers(params int[] vs)
        {
            var l = new List<Face>();
            foreach (var v in vs) l.Add(Num(v));
            return l;
        }
    }
}
