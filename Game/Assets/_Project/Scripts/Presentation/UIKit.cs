using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DiceCombat
{
    /// 运行时搭 UI 用的小工具：中文字体、圆角贴图、按钮、文字。
    public static class UIKit
    {
        static Font _font;
        static Sprite _round, _circle;

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "Noto Sans SC", "PingFang SC", "Droid Sans Fallback", "Arial" }, 40);
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Sprite Round => _round ??= MakeRound(64, 18);
        public static Sprite Circle => _circle ??= MakeRound(64, 32);

        static Sprite MakeRound(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            int b = Mathf.Min(radius, size / 2 - 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // —— 素材（Resources 里，来自 D:\GameResources 的 Kenney CC0 素材）——
        static Sprite _frame;
        static bool _frameTried;
        static readonly System.Collections.Generic.Dictionary<string, Sprite> _fx = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// 暗黑花边框（Kenney Fantasy UI Borders），九宫格拉伸。找不到素材就返回 null。
        public static Sprite FrameSprite
        {
            get
            {
                if (_frameTried) return _frame;
                _frameTried = true;
                var tex = Resources.Load<Texture2D>("UI/frame");
                if (tex == null) return null;
                tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
                _frame = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(48, 48, 48, 48)); // frame.png 是原图放大 4 倍（192px），角花 48px
                return _frame;
            }
        }

        /// 给一个 UI 块加上花边框。thickness 越大框越粗。
        public static Image Frame(Transform parent, Color c, float pad = 6f, float thickness = 2.6f)
        {
            var sp = FrameSprite;
            if (sp == null) return null;
            var rt = Rect("Frame", parent); Stretch(rt, -pad, -pad, -pad, -pad);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 4f / thickness;
            img.color = c; img.raycastTarget = false;
            return img;
        }

        /// 特效贴图（Kenney Particle Pack）：FX/slash_02 等。
        public static Sprite Fx(string name)
        {
            if (_fx.TryGetValue(name, out var sp)) return sp;
            var tex = Resources.Load<Texture2D>("FX/" + name);
            sp = tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100);
            _fx[name] = sp;
            return sp;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        /// 按父物体的比例摆放（0~1）。
        public static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image Panel(string name, Transform parent, Color c, bool rounded = true)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            if (rounded) { img.sprite = Round; img.type = Image.Type.Sliced; }
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = size; t.color = color; t.alignment = anchor;
            t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static Button MakeButton(string name, Transform parent, string text, string sub, Color bg, Color fg, Action onClick)
        {
            var img = Panel(name, parent, bg);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            var cb = btn.colors; cb.pressedColor = new Color(.75f, .75f, .75f); cb.disabledColor = new Color(1, 1, 1, .35f); btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());
            Frame(img.transform, new Color(.78f, .6f, .34f, .55f), 4f, 2f);
            var label = Label("Text", img.transform, string.IsNullOrEmpty(sub) ? $"<b>{text}</b>" : $"<b>{text}</b>\n<size=26>{sub}</size>", 40, fg);
            Stretch(label.rectTransform, 8, 4, 8, 4);
            return btn;
        }

        public static void SetButtonText(Button b, string text, string sub)
        {
            b.GetComponentInChildren<Text>().text = string.IsNullOrEmpty(sub) ? $"<b>{text}</b>" : $"<b>{text}</b>\n<size=26>{sub}</size>";
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null) go.AddComponent(t); else go.AddComponent<StandaloneInputModule>();
        }

        public static void Vibrate()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
