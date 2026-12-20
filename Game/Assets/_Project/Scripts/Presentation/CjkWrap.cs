using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCombat
{
    /// 中文断句：Unity 的 Text 只会在空格换行，中英数字混排时会把「+2」甩到下一行、或把整段搬走。
    /// 这里自己量字宽、自己插换行：
    ///   · 中文一个字一个字都可以断
    ///   · 数字和符号（+2、×3、= 10、→）连成一块，不拆开，也不会跑到行首孤零零
    ///   · 「，。、：）」这些不放行首；「（「」不放行尾
    [RequireComponent(typeof(Text))]
    public class CjkWrap : MonoBehaviour
    {
        Text _t; string _raw = ""; float _lastW = -1; string _lastOut;

        public static void Set(Text t, string s)
        {
            var w = t.GetComponent<CjkWrap>(); if (w == null) w = t.gameObject.AddComponent<CjkWrap>();
            w._t = t; w._raw = s ?? ""; w._lastW = -1; w._lastOut = null; w.Apply();
        }
        public static string Raw(Text t) { var w = t.GetComponent<CjkWrap>(); return w ? w._raw : t.text; }

        void OnRectTransformDimensionsChange() { if (_t && Mathf.Abs(_t.rectTransform.rect.width - _lastW) > 1f) Apply(); }
        void OnEnable() { if (_t) Apply(); }

        void Apply()
        {
            if (!_t) _t = GetComponent<Text>();
            if (_lastOut != null && _t.text != _lastOut) _raw = _t.text;   // 别的地方直接改过 .text：以那个为准
            float w = _t.rectTransform.rect.width;
            _lastW = w;
            if (_t.horizontalOverflow == HorizontalWrapMode.Overflow || w < 10f || _t.font == null) _t.text = _raw;
            else _t.text = Wrap(_raw, _t.font, _t.fontSize, w * .97f);
            _lastOut = _t.text;
        }

        const string NoStart = "，。、：；！？）」』》…%·,.:;!?)]";
        const string NoEnd = "（「『《([";
        static bool Num(char c) => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || "+-×÷=→/%～~≤≥.±".IndexOf(c) >= 0;

        struct Atom { public string text; public float width; public bool space; }

        static string Wrap(string raw, Font font, int baseSize, float maxW)
        {
            var outSb = new StringBuilder();
            var paras = raw.Split('\n');
            for (int p = 0; p < paras.Length; p++)
            {
                if (p > 0) outSb.Append('\n');
                outSb.Append(WrapPara(paras[p], font, baseSize, maxW));
            }
            return outSb.ToString();
        }

        static string WrapPara(string s, Font font, int baseSize, float maxW)
        {
            // 1) 切成小块：标签（不占宽）、空格、数字串、一个中文字
            var sizes = new Stack<int>(); sizes.Push(baseSize);
            var atoms = new List<Atom>();
            int i = 0;
            var cur = new StringBuilder(); float curW = 0;
            int paren = 0, parenLen = 0;   // 括号里的短词（8 个字以内）不拆开，例如「（利爪）」
            void Flush() { if (cur.Length > 0) { atoms.Add(new Atom { text = cur.ToString(), width = curW }); cur.Clear(); curW = 0; } }
            float W(char c)
            {
                int sz = sizes.Peek();
                font.RequestCharactersInTexture(c.ToString(), sz, FontStyle.Normal);
                return font.GetCharacterInfo(c, out var ci, sz, FontStyle.Normal) ? ci.advance : sz * .5f;
            }
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '<')   // 富文本标签
                {
                    int e = s.IndexOf('>', i);
                    if (e > i)
                    {
                        string tag = s.Substring(i, e - i + 1);
                        if (tag.StartsWith("<size=")) { int.TryParse(tag.Substring(6, tag.Length - 7), out int z); sizes.Push(z > 0 ? z : sizes.Peek()); }
                        else if (tag == "</size>" && sizes.Count > 1) sizes.Pop();
                        cur.Append(tag);   // 标签黏在当前块上
                        i = e + 1; continue;
                    }
                }
                if (c == ' ')
                {
                    // 数字旁边的空格算进数字串，不当断点
                    bool prevNum = cur.Length > 0 && Num(LastVisible(cur.ToString()));
                    bool nextNum = NextVisible(s, i + 1) is char n && Num(n);
                    if (prevNum || nextNum) { cur.Append('\u00A0'); curW += W(' '); i++; continue; }
                    Flush(); atoms.Add(new Atom { text = " ", width = W(' '), space = true }); i++; continue;
                }
                if (Num(c) || c == '\u00A0')
                {
                    // 数字串：和前一块黏在一起（数字不放行首）
                    cur.Append(c); curW += W(c); i++; continue;
                }
                // 中文或其他字：一个字一块
                if (cur.Length > 0)
                {
                    char last = LastVisible(cur.ToString());
                    bool glue = NoEnd.IndexOf(last) >= 0 || last == '\u00A0' || (Num(last) && NoStart.IndexOf(c) >= 0) || (paren > 0 && parenLen < 8);
                    if (!glue) Flush();
                }
                cur.Append(c); curW += W(c); i++;
                if (c == '（' || c == '「' || c == '(') { paren++; parenLen = 0; }
                else if ((c == '）' || c == '」' || c == ')') && paren > 0) paren--;
                else if (paren > 0) parenLen++;
                // 行首禁则：标点黏到前面
                while (i < s.Length && NoStart.IndexOf(s[i]) >= 0)
                {
                    if ((s[i] == '）' || s[i] == '」' || s[i] == ')') && paren > 0) paren--;
                    cur.Append(s[i]); curW += W(s[i]); i++;
                }
            }
            Flush();
            // 数字串黏到前一个字上（「伤害 +2」不拆）
            for (int k = atoms.Count - 1; k > 0; k--)
            {
                var a = atoms[k];
                if (a.space || a.text.Length == 0) continue;
                char f = FirstVisible(a.text);
                if (Num(f) && !atoms[k - 1].space)
                {
                    atoms[k - 1] = new Atom { text = atoms[k - 1].text + a.text, width = atoms[k - 1].width + a.width };
                    atoms.RemoveAt(k);
                }
            }
            // 2) 一块一块排进去，放不下就换行
            var sb = new StringBuilder(); float x = 0;
            foreach (var a in atoms)
            {
                if (a.space) { if (x > 0) { sb.Append(' '); x += a.width; } continue; }
                if (x > 0 && x + a.width > maxW)
                {
                    while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
                    sb.Append('\n'); x = 0;
                }
                sb.Append(a.text); x += a.width;
            }
            return sb.ToString();
        }

        static char LastVisible(string s)
        {
            for (int i = s.Length - 1; i >= 0; i--)
            {
                if (s[i] == '>') { int b = s.LastIndexOf('<', i); if (b >= 0) { i = b; continue; } }
                return s[i];
            }
            return '\0';
        }
        static char FirstVisible(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '<') { int e = s.IndexOf('>', i); if (e >= 0) { i = e; continue; } }
                return s[i];
            }
            return '\0';
        }
        static char? NextVisible(string s, int from)
        {
            for (int i = from; i < s.Length; i++)
            {
                if (s[i] == '<') { int e = s.IndexOf('>', i); if (e >= 0) { i = e; continue; } }
                return s[i];
            }
            return null;
        }
    }
}
