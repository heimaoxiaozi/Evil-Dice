using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    public enum DieLook { Core, Wood, Bone, Blood, Rot, Iron, Atk, Def, Mag }   // Atk/Def/Mag：骨骰地牢的攻、防、魔骰   // Rot 腐骨骰（食尸鬼）、Iron 铁骰（刽子手）

    /// 一颗骰子的定义（六个面 + 外观）。在 Project 里右键 Create → DiceCombat → Die 可以新增。
    [CreateAssetMenu(menuName = "DiceCombat/Die", fileName = "Die_")]
    public class DieDefinition : ScriptableObject
    {
        public string displayName = "普通骰";
        public DieLook look = DieLook.Wood;
        [TextArea] public string description;
        public List<Face> faces = Face.Numbers(1, 2, 3, 4, 5, 6);

        public DieDefinition Clone()
        {
            var c = CreateInstance<DieDefinition>();
            c.displayName = displayName; c.look = look; c.description = description;
            c.faces = new List<Face>(faces);
            c.name = name + "(Run)";
            return c;
        }
    }
}
