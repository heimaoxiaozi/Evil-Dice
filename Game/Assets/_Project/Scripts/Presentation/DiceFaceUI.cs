using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCombat
{
    /// 在 UI 上画一排小骰面（点数用圆点，特殊面用图案），代替「1 1 3 3 5 5」这种数字。
    public static class DiceFaceUI
    {
        // 每种骰子的面色 / 点色（跟场上的骰子一致）
        public static (Color bg, Color pip) Colors(DieLook look) => look switch
        {
            DieLook.Bone  => (new Color(.86f, .82f, .7f),  new Color(.22f, .15f, .1f)),
            DieLook.Blood => (new Color(.55f, .08f, .07f), new Color(.95f, .82f, .55f)),
            DieLook.Wood  => (new Color(.3f, .2f, .13f),   new Color(.86f, .76f, .56f)),
            DieLook.Rot   => (new Color(.3f, .32f, .2f),   new Color(.78f, .84f, .55f)),
            DieLook.Iron  => (new Color(.25f, .25f, .27f), new Color(.95f, .55f, .25f)),
            _             => (new Color(.93f, .84f, .64f), new Color(.1f, .07f, .05f)),   // 你的骰：羊皮
        };

        // 3×3 格子里的点位（0~8，左上起）
        static readonly int[][] Pips =
        {
            new int[0], new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 },
            new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 },
        };

        /// 一颗小骰面。
        /// 符号的点色：攻红、防蓝、魔紫
        public static Color SymPip(Sym s) => s switch { Sym.Atk => new Color(.86f, .2f, .16f), Sym.Def => new Color(.22f, .5f, .9f), Sym.Mag => new Color(.62f, .32f, .9f), _ => Color.white };
        public static RectTransform Face(Transform parent, Face f, DieLook look, float size, bool sym = false)
        {
            var (bg, pip) = Colors(look);
            if (sym && f.IsNumber) pip = SymPip(f.Symbol);   // 你的骰子：点的颜色 = 符号
            var cell = UIKit.Panel("Face", parent, bg);
            cell.raycastTarget = false;
            var rt = cell.rectTransform; rt.sizeDelta = new Vector2(size, size);
            var le = cell.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = size; le.preferredHeight = le.minHeight = size;
            var o = cell.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .8f); o.effectDistance = new Vector2(2, -2);

            if (f.IsNumber && f.value >= 1 && f.value <= 6)
            {
                float d = size * .2f;
                foreach (int p in Pips[f.value])
                {
                    var dot = new GameObject("Pip", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    dot.transform.SetParent(rt, false); dot.sprite = UIKit.Circle; dot.color = pip; dot.raycastTarget = false;
                    var drt = dot.rectTransform; drt.anchorMin = drt.anchorMax = new Vector2(.5f, .5f);
                    drt.sizeDelta = new Vector2(d, d);
                    drt.anchoredPosition = new Vector2((p % 3 - 1) * size * .28f, (1 - p / 3) * size * .28f);
                }
            }
            else
            {
                var icon = DieView.Icon(f.kind);
                if (icon != null)
                {
                    var img = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    img.transform.SetParent(rt, false); img.sprite = icon; img.preserveAspect = true; img.raycastTarget = false;
                    img.color = Color.white;   // 骷髅改成骨白色图案，不再染红
                    UIKit.Anchor(img.rectTransform, .1f, .1f, .9f, .9f);
                }
                else
                {
                    var t = UIKit.Label("L", rt, f.Label, Mathf.RoundToInt(size * .55f), pip);
                    t.raycastTarget = false;
                }
            }
            return rt;
        }

        /// 一排六面，放进 parent 的指定区域。
        public static RectTransform Strip(Transform parent, IList<Face> faces, DieLook look, float size, Vector2 anchorMin, Vector2 anchorMax, TextAnchor align = TextAnchor.MiddleRight, bool sym = false)
        {
            var row = UIKit.Rect("Faces", parent);
            row.anchorMin = anchorMin; row.anchorMax = anchorMax; row.offsetMin = row.offsetMax = Vector2.zero;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = size * .18f; h.childAlignment = align;
            h.childControlWidth = h.childControlHeight = false; h.childForceExpandWidth = h.childForceExpandHeight = false;
            foreach (var f in faces) Face(row, f, look, size, sym);
            return row;
        }
    }
}
