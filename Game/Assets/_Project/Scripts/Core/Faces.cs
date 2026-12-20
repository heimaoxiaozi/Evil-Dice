using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    public enum FaceKind { Number, Skull, Boom, Eye, Wild, Thorn, Blood, Coin }

    /// 骰子的一面：数字面（1~6）或特殊面。
    [Serializable]
    public struct Face
    {
        public FaceKind kind;
        [Range(0, 20)] public int value;

        public static Face Num(int v) => new Face { kind = FaceKind.Number, value = v };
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
            _ => "?"
        };

        public static string Name(FaceKind k) => k switch
        {
            FaceKind.Skull => "骷髅", FaceKind.Boom => "爆", FaceKind.Eye => "窥视",
            FaceKind.Wild => "Joker", FaceKind.Thorn => "荆棘", FaceKind.Blood => "血", FaceKind.Coin => "金币", _ => "数字"
        };

        public static string Desc(FaceKind k) => k switch
        {
            FaceKind.Skull => "0 点，不能组招式；掷到时你自伤 2。同时两颗骷髅触发「献祭」",
            FaceKind.Boom => "多掷一颗骰子（最多 4 颗）",
            FaceKind.Eye => "下一回合先手骰 +3，更容易抢到先手",
            FaceKind.Wild => "当成 1～6 任何数字，自动算最好的招式",
            FaceKind.Thorn => "0 点，不能组招式；朝上时他打你会被反伤 3（不用拿去当盾）",
            FaceKind.Blood => "0 点，不能组招式；出招时朝上就回 3 血",
            FaceKind.Coin => "0 点，不能组招式；出招时朝上得 3 筹码",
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
