using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCombat
{
    /// 竖屏 UI（参考分辨率 1080×1920）。上方：敌人；中间：3D 骰盘（镜头画面）；下方：你和按钮。
    public class CombatUI : MonoBehaviour
    {
        public const float TopFrac = 0.31f, BottomFrac = 0.47f;   // 骰盘占中间 22%，上面什么都不盖   // 上下面板占屏幕的比例，中间留给 3D 骰盘

        // 精致化配色（5 色）：深黑底、羊皮黄、警示红、友方绿、文字白金；外加木色按钮
        // 配色 2「冷石」（2026-12-20）：蓝灰石底、亮白字、金色 = 现在可以点
        static readonly Color Bg = new Color32(0x10, 0x13, 0x16, 0xFF);
        static readonly Color Parch = new Color32(0xE6, 0xEB, 0xF0, 0xFF);
        static readonly Color Card = new Color32(0x21, 0x29, 0x30, 0xFF);
        static readonly Color GoldHi = new Color32(0xFF, 0xD3, 0x6A, 0xFF);
        static readonly Color Blood = new Color32(0x8E, 0x2A, 0x25, 0xFF);     // 警示红（血条、出招）
        static readonly Color Green = new Color32(0x4D, 0x8B, 0x61, 0xFF);
        static readonly Color Txt = new Color32(0xEE, 0xF1, 0xF4, 0xFF);
        static readonly Color Muted = new Color32(0x93, 0xA1, 0xAD, 0xFF);
        static readonly Color Btn = new Color32(0x3C, 0x48, 0x54, 0xFF);       // 冷石按钮
        static readonly Color Gold = Parch;
        static readonly Color Ink = new Color(0.07f, 0.05f, 0.03f);
        // 字号 3 级
        const int L1 = 52, L2 = 42, L3 = 38;   // 字放大、留白（思源黑体加粗）   // 放大一级（手机上看得清楚）

        public RectTransform root;
        Text _chips;
        Text _eName, _eFloor, _eHp, _eArmor, _intent, _trait, _next, _pHp, _hint, _preview, _log, _core;
        HpBar _eBar, _pBar;
        Image _portrait, _portraitBg, _flash;
        Text _portraitHolder, _narr, _intentHead, _logText;
        Image _logTag;
        RectTransform _buttons, _modal, _modalBody, _floatLayer;
        readonly List<Button> _btnPool = new List<Button>();
        public Action onRules, onPortrait, onStatus, onSettings;
        int _chipN, _charmN;

        public void Build()
        {
            UIKit.EnsureEventSystem();
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1080, 1920);
            sc.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            root = UIKit.Rect("Root", transform); UIKit.Stretch(root);

            // —— 上：你（左）对峙怪物（右），意图泡泡在中间 ——
            var top = UIKit.Panel("Top", root, Bg, false).rectTransform; UIKit.Anchor(top, 0, 1 - TopFrac, 1, 1);
            _eFloor = UIKit.Title(UIKit.Label("Floor", top, "", 32, new Color(.82f, .85f, .88f), TextAnchor.MiddleLeft)); UIKit.Anchor(_eFloor.rectTransform, .03f, .88f, .5f, .99f);
            _eFloor.horizontalOverflow = HorizontalWrapMode.Overflow;
            _chips = UIKit.Label("Chips", top, "", 30, new Color(.9f, .74f, .36f), TextAnchor.MiddleRight); UIKit.Anchor(_chips.rectTransform, .6f, .88f, .85f, .99f); _chips.fontSize = 26;
            _chips.raycastTarget = true;   // 点一下看护符、招式、骰子
            var cbtn = _chips.gameObject.AddComponent<Button>(); cbtn.transition = Selectable.Transition.None;
            cbtn.onClick.AddListener(() => onStatus?.Invoke());
            _chips.enabled = false; _chips.raycastTarget = false;   // 2026-12-21 精修：骰子/护符数量收进 ⚙
            var gear = UIKit.MakeButton("Gear", top, "", null, Btn, Parch, () => onSettings?.Invoke());
            RoundIcon(gear, .8f);
            var gi = UIKit.Panel("G", gear.transform, new Color(.85f, .88f, .9f), false); gi.sprite = GearSp; gi.raycastTarget = false; UIKit.Stretch(gi.rectTransform, 16, 16, 16, 16);
            var rules = UIKit.MakeButton("Rules", top, "?", null, Btn, Parch, () => onRules?.Invoke());
            RoundIcon(rules, .91f);
            var rlab = UIKit.Title(rules.GetComponentInChildren<Text>()); rlab.text = "?"; rlab.fontSize = 40; rlab.alignment = TextAnchor.MiddleCenter;
            Stretch0(rlab.rectTransform);
            // 你：金框 + 你的骰（点一下看骰子和招式）
            var hero = UIKit.InkPanel("Hero", top, new Color(.13f, .16f, .19f, 1f)); UIKit.Anchor(hero.rectTransform, .03f, .32f, .3f, .86f);
            UIKit.Frame(hero.transform, new Color(1f, .82f, .45f), 10f, 1.1f);
            _heroT = UIKit.Label("HeroT", hero.transform, "<b>你</b>\n<size=24>点我看骰子</size>", 60, Parch); UIKit.Stretch(_heroT.rectTransform);
            hero.gameObject.SetActive(false);   // 2026-12-21 重排：拿掉「你」的框，你的血、魂火、盾放在血条那一行
            var meHit = UIKit.Panel("MeHit", top, new Color(0, 0, 0, 0), false); UIKit.Anchor(meHit.rectTransform, .0f, .0f, .5f, .19f); meHit.raycastTarget = true;
            var hbtn = meHit.gameObject.AddComponent<Button>(); hbtn.transition = Selectable.Transition.None;
            hbtn.onClick.AddListener(() => onStatus?.Invoke());
            _pBar = HpBar.Build(top, .05f, .1f, .45f, .18f, Green, true, UIKit.Font);
            _pStatus = UIKit.Label("PStatus", top, "", 26, new Color(.8f, .9f, .7f), TextAnchor.MiddleLeft); UIKit.Anchor(_pStatus.rectTransform, .03f, .03f, .5f, .18f);
            // 怪物：大立绘 + 血条 + 名字
            _portraitBg = UIKit.InkPanel("PortraitBg", top, new Color(.13f, .16f, .19f, 1f)); UIKit.Anchor(_portraitBg.rectTransform, .51f, .2f, .97f, .86f);   // 怪物在右边，跟它的血条同一边
            _portrait = UIKit.Panel("Portrait", _portraitBg.transform, new Color(1, 1, 1, 0), false); UIKit.Stretch(_portrait.rectTransform, 12, 0, 12, 12);
            _portrait.preserveAspect = true;
            _portraitHolder = UIKit.Label("Holder", _portraitBg.transform, "", L3, Muted); UIKit.Stretch(_portraitHolder.rectTransform);
            UIKit.Frame(_portraitBg.transform, Color.white, 10f, 1.1f);
            _portraitBg.raycastTarget = true;   // 点立绘 → 看资料
            var pbtn = _portraitBg.gameObject.AddComponent<Button>(); pbtn.transition = Selectable.Transition.None;
            pbtn.onClick.AddListener(() => onPortrait?.Invoke());
            _eBar = HpBar.Build(top, .55f, .1f, .95f, .18f, new Color32(0x9E, 0x2B, 0x25, 0xFF), false, UIKit.Font);
            _eName = UIKit.Title(UIKit.Label("Name", _portraitBg.transform, "", 38, Txt, TextAnchor.UpperLeft)); UIKit.Anchor(_eName.rectTransform, .05f, .82f, .97f, .97f);
            _eName.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f);
            _eArmor = UIKit.Label("Armor", top, "", 24, new Color(.62f, .74f, .9f), TextAnchor.MiddleLeft); UIKit.Anchor(_eArmor.rectTransform, .5f, .0f, .6f, .03f);
            _trait = UIKit.Label("Trait", top, "", 22, Muted); UIKit.Anchor(_trait.rectTransform, .62f, .86f, .97f, .875f); _trait.enabled = false;
            // 意图泡泡（中间）
            var intentCard = UIKit.Panel("IntentCard", top, new Color32(0x26, 0x1F, 0x1D, 0xFF), true);   // 2026-12-21：暗石底（照样本）
            var cardRt = intentCard.rectTransform; UIKit.Anchor(cardRt, .03f, .37f, .49f, .86f); _intentCard = intentCard;
            { var io = intentCard.gameObject.AddComponent<Outline>(); io.effectColor = new Color32(0x6A, 0x3E, 0x32, 0xFF); io.effectDistance = new Vector2(3, -3); }
            { var ish = intentCard.gameObject.AddComponent<Shadow>(); ish.effectColor = new Color(0, 0, 0, .6f); ish.effectDistance = new Vector2(0, -8); }
            { var ihi = UIKit.Panel("Hi", intentCard.transform, new Color(1, 1, 1, .06f), false); UIKit.Anchor(ihi.rectTransform, 0, 1, 1, 1); ihi.rectTransform.offsetMin = new Vector2(10, -3); ihi.rectTransform.offsetMax = new Vector2(-10, -1); }
            _intentHead = UIKit.Title(UIKit.Label("IntentHead", cardRt, "", 46, new Color(1f, .42f, .31f), TextAnchor.MiddleCenter)); UIKit.Anchor(_intentHead.rectTransform, .05f, .55f, .95f, .95f);
            _intent = UIKit.Label("Intent", cardRt, "", 26, new Color(.9f, .84f, .81f), TextAnchor.UpperCenter); UIKit.Anchor(_intent.rectTransform, .05f, .04f, .95f, .55f);
            _intent.lineSpacing = 1.1f;
            _intentIcon = UIKit.Panel("IntentIcon", cardRt, new Color(1f, .4f, .28f), false); _intentIcon.raycastTarget = false;
            { var irt = _intentIcon.rectTransform; irt.anchorMin = irt.anchorMax = new Vector2(.5f, .86f); irt.sizeDelta = new Vector2(58, 58); }
            _intentIcon.enabled = false;
            _brkBg = UIKit.Panel("BrkBg", cardRt, new Color(0, 0, 0, .6f), false); UIKit.Anchor(_brkBg.rectTransform, .08f, .02f, .92f, .06f);
            _brkFill = UIKit.Panel("BrkFill", _brkBg.transform, new Color(.66f, .2f, .16f), false); _brkFill.type = Image.Type.Filled; _brkFill.fillMethod = Image.FillMethod.Horizontal; _brkFill.sprite = null; UIKit.Stretch(_brkFill.rectTransform);
            _brkBg.gameObject.SetActive(false);
            _intent.verticalOverflow = VerticalWrapMode.Overflow;
            _next = UIKit.Label("Next", top, "", 26, Muted); UIKit.Anchor(_next.rectTransform, .03f, .2f, .49f, .36f);

            // —— 下：招式卡 + 按钮 ——
            var bot = UIKit.Panel("Bottom", root, Bg, false).rectTransform; UIKit.Anchor(bot, 0, 0, 1, BottomFrac);
            // 战报一行：骰盘下面，只显示最新一句；点一下看全部
            var logBg = UIKit.Panel("LogLine", bot, new Color32(0x1A, 0x20, 0x26, 0xFF), false); UIKit.Anchor(logBg.rectTransform, 0, .94f, 1, 1); logBg.raycastTarget = true;
            _logLine = UIKit.Label("LogLineT", logBg.transform, "", 30, GoldHi, TextAnchor.MiddleCenter); UIKit.Stretch(_logLine.rectTransform, 16, 0, 16, 0);
            _logLine.horizontalOverflow = HorizontalWrapMode.Wrap; _logLine.verticalOverflow = VerticalWrapMode.Truncate; _logLine.raycastTarget = false;
            _logLine.resizeTextForBestFit = true; _logLine.resizeTextMinSize = 18; _logLine.resizeTextMaxSize = 30;
            var lbtn = logBg.gameObject.AddComponent<Button>(); lbtn.transition = Selectable.Transition.None;
            lbtn.onClick.AddListener(ShowLogSheet);
            _preview = UIKit.Label("Preview", bot, "", 36, Parch); UIKit.Anchor(_preview.rectTransform, .03f, .885f, .97f, .94f);
            _preview.horizontalOverflow = HorizontalWrapMode.Overflow; _preview.verticalOverflow = VerticalWrapMode.Truncate;
            _preview.enabled = false;   // 2026-12-21：样本没有这一行
            _hint = UIKit.Label("Hint", bot, "", 30, new Color(.78f, .71f, .58f), TextAnchor.MiddleCenter); UIKit.Anchor(_hint.rectTransform, .03f, .845f, .97f, .885f); _hint.fontSize = 26;
            _hint.enabled = false;   // 2026-12-21 精修：提示跟战报合成一行
            _hint.horizontalOverflow = HorizontalWrapMode.Overflow; _hint.verticalOverflow = VerticalWrapMode.Overflow;
            _cards = UIKit.Rect("Cards", bot); UIKit.Anchor(_cards, .02f, .165f, .98f, .93f);
            _buttons = UIKit.Rect("Buttons", bot); UIKit.Anchor(_buttons, .03f, .015f, .97f, .155f);
            var hl = _buttons.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 18; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childControlHeight = true;
            _core = UIKit.Label("Core", bot, "", L3, Muted, TextAnchor.MiddleLeft); UIKit.Anchor(_core.rectTransform, 0, 0, 0, 0); _core.enabled = false;

            // 战斗记录：不再常驻一大段，改成骰盘下方浮出的一张羊皮纸条，几秒后淡掉
            _log = UIKit.Label("Log", bot, "", L3, Txt, TextAnchor.UpperLeft);
            UIKit.Anchor(_log.rectTransform, .04f, .5f, .96f, .74f);
            _log.enabled = false;
            _logTag = UIKit.Panel("LogTag", root, Parch, false);
            UIKit.Anchor(_logTag.rectTransform, .1f, 1 - TopFrac - .075f, .9f, 1 - TopFrac - .01f);   // 骰盘上方，不挡骰子
            _logText = UIKit.Label("LogText", _logTag.transform, "", L3, new Color(.25f, .17f, .1f)); UIKit.Stretch(_logText.rectTransform, 24, 6, 24, 6);
            _logTag.gameObject.SetActive(false);

            // 旁白（骰盘上方，斜体，过一会淡掉）
            _narr = UIKit.Label("Narration", root, "", L3, Muted, TextAnchor.MiddleCenter);
            _narr.fontStyle = FontStyle.Italic;
            UIKit.Anchor(_narr.rectTransform, .05f, 1 - TopFrac - .05f, .95f, 1 - TopFrac - .005f);
            _narr.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f);

            // 烛光里的灰尘
            var motes = UIKit.Rect("Motes", root); UIKit.Anchor(motes, 0, BottomFrac, 1, 1 - TopFrac);
            motes.gameObject.AddComponent<DustMotes>().Init(motes);

            // 骰盘四周压暗（烛光感）
            var vigTex = Resources.Load<Texture2D>("UI/vignette");
            if (vigTex != null)
            {
                var vig = UIKit.Panel("Vignette", root, Color.white, false);
                vig.sprite = Sprite.Create(vigTex, new Rect(0, 0, vigTex.width, vigTex.height), new Vector2(.5f, .5f));
                UIKit.Anchor(vig.rectTransform, 0, BottomFrac, 1, 1 - TopFrac);
                vig.transform.SetSiblingIndex(0);
                vig.transform.SetSiblingIndex(2);   // 在上下面板之后、文字之前
            }

            _floatLayer = UIKit.Rect("Floats", root); UIKit.Stretch(_floatLayer);
            _flash = UIKit.Panel("Flash", root, new Color(1, 1, 1, 0), false); UIKit.Stretch(_flash.rectTransform);

            // —— 弹窗 ——
            var dim = UIKit.Panel("Modal", root, new Color(0, 0, 0, .85f), false); UIKit.Stretch(dim.rectTransform); dim.raycastTarget = true;
            _modal = dim.rectTransform;
            var cardImg = UIKit.InkPanel("Card", _modal, new Color(.13f, .16f, .19f)); cardImg.raycastTarget = true;
            var card = cardImg.rectTransform; UIKit.Anchor(card, .05f, .12f, .95f, .88f); _modalCard = card;
            // 只有「知道了」的说明框：点外面的暗处、或右上角 × 都能关
            var dimBtn = dim.gameObject.AddComponent<Button>(); dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(() => { if (_dismissable) CloseModal(); });
            _closeX = UIKit.MakeButton("CloseX", _modal, "×", null, Btn, Parch, () => { if (_dismissable) CloseModal(); });
            var cx = (RectTransform)_closeX.transform; cx.anchorMin = cx.anchorMax = new Vector2(.95f, .88f); cx.pivot = new Vector2(.75f, .75f); cx.sizeDelta = new Vector2(110, 110);
            var cxt = _closeX.GetComponentInChildren<Text>(); cxt.fontSize = 56; cxt.alignment = TextAnchor.MiddleCenter;
            UIKit.Frame(card, Color.white, 8f, 1.2f);
            var scroll = card.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false;
            var vp = UIKit.Rect("Viewport", card); UIKit.Stretch(vp, 30, 30, 30, 30); vp.gameObject.AddComponent<RectMask2D>();
            // 透明的「接手指」底：没有它，手指按在字上拖不动（字不接触控），长内容就卷不下去、按不到最下面的按钮
            var hit = vp.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true;
            scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 40; scroll.inertia = true;
            _modalBody = UIKit.Rect("Body", vp);
            _modalBody.anchorMin = new Vector2(0, 1); _modalBody.anchorMax = new Vector2(1, 1); _modalBody.pivot = new Vector2(.5f, 1);
            _modalBody.sizeDelta = Vector2.zero; _modalBody.anchoredPosition = Vector2.zero; // 宽度跟视窗一样，否则左右各被裁掉一截
            var vl = _modalBody.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 18; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false;
            _modalBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = vp; scroll.content = _modalBody;
            _modal.gameObject.SetActive(false);
        }

        static void Stretch0(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        /// 粗血条：木框 + 暗槽 + 填色，数字在正中间。
        (Image fill, Text label) ThickBar(RectTransform parent, float x0, float y0, float x1, float y1, Color c)
        {
            var frame = UIKit.Panel("BarFrame", parent, new Color32(0x5A, 0x43, 0x30, 0xFF), false); UIKit.Anchor(frame.rectTransform, x0, y0, x1, y1);
            var slot = UIKit.Panel("Slot", frame.transform, new Color(.08f, .06f, .05f), false); UIKit.Stretch(slot.rectTransform, 5, 5, 5, 5);
            var fill = UIKit.Panel("Fill", slot.transform, c, false); UIKit.Stretch(fill.rectTransform, 0, 0, 0, 0);
            fill.type = Image.Type.Filled; fill.sprite = null; fill.fillMethod = Image.FillMethod.Horizontal;
            var t = UIKit.Label("Num", frame.transform, "", 34, Txt); UIKit.Stretch(t.rectTransform); t.verticalOverflow = VerticalWrapMode.Overflow;
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f);
            return (fill, t);
        }

        Image Bar(RectTransform parent, float x0, float y0, float x1, float y1, Color c)
        {
            var bg = UIKit.Panel("BarBg", parent, Ink, false); UIKit.Anchor(bg.rectTransform, x0, y0, x1, y1);
            var fill = UIKit.Panel("Fill", bg.transform, c, false); UIKit.Stretch(fill.rectTransform, 6, 6, 6, 6);
            fill.type = Image.Type.Filled; fill.sprite = null; fill.fillMethod = Image.FillMethod.Horizontal;
            return fill;
        }

        // —— 更新 ——
        public void SetEnemy(EnemyDefinition e, int hp, int armor)
        {
            _eName.text = $"<b>{e.displayName}</b>"; _eFloor.text = e.floorName;
            _eBar.Set(hp, e.maxHp, armor);
            _eArmor.text = "";   // 护甲改成血条上的蓝色一段
            _trait.text = "点立绘看招式表";
            var pic = e.portrait;
            if (pic == null)   // 还没有正式立绘：用 Resources/Portraits/<id> 的剪影
            {
                var tex = Resources.Load<Texture2D>("Portraits/" + e.id);   // 每只怪都有自己的剪影
                if (tex != null) pic = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100);
            }
            if (pic) { _portrait.sprite = pic; _portrait.type = Image.Type.Simple; _portrait.preserveAspect = true; _portrait.color = Color.white; _portraitHolder.text = ""; _portraitBg.color = new Color(e.tint.r * .3f + .12f, e.tint.g * .3f + .1f, e.tint.b * .3f + .07f, 1f); }
            else { _portrait.sprite = null; _portrait.color = new Color(1, 1, 1, 0); _portraitBg.color = new Color(e.tint.r * .35f, e.tint.g * .35f, e.tint.b * .35f, 1); _portraitHolder.text = $"<b>{e.displayName}</b>\n<size=22>（立绘位置）</size>"; }
        }
        public void SetChips(int n) { _chipN = n; RefreshStatus(); }
        // —— 骨骰地牢精修（2026-12-20）——
        Text _heroT; Image _intentIcon, _brkBg, _brkFill;
        static readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();
        /// Resources/BoneIcons 里的图标（game-icons.net，CC BY 3.0，白色，可染色）
        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_icons.TryGetValue(name, out var sp)) return sp;
            var tex = Resources.Load<Texture2D>("BoneIcons/" + name);
            sp = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100) : null;
            _icons[name] = sp; return sp;
        }
        public void SetHero(string s) { if (_heroT) CjkWrap.Set(_heroT, s); }
        public void SetIntentIcon(string icon)
        {
            var sp = Icon(icon); _intentIcon.enabled = sp != null; if (sp) _intentIcon.sprite = sp;
            _intentIcon.preserveAspect = true;
            var hr = _intentHead.rectTransform; UIKit.Anchor(hr, .05f, .5f, .95f, sp != null ? .8f : .95f);
        }
        /// 破势进度条：p 0~1；p < 0 = 不显示
        public void SetBreak(float p, bool broken)
        {
            _brkBg.gameObject.SetActive(p >= 0);
            if (p >= 0) { _brkFill.fillAmount = Mathf.Clamp01(p); _brkFill.color = broken ? new Color(.45f, .8f, .35f) : new Color(1f, .62f, .3f); }
        }
        // 小标签（图标 + 字）：怪物在血条下面，你在你的血条下面
        RectTransform _foeTags, _myTags;
        RectTransform TagRow(ref RectTransform row, bool foe)
        {
            if (row) return row;
            row = UIKit.Rect(foe ? "FoeTags" : "MyTags", _pStatus.transform.parent);
            if (foe) UIKit.Anchor(row, .52f, .0f, .97f, .095f); else UIKit.Anchor(row, .25f, .0f, .49f, .095f);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childAlignment = foe ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childControlHeight = true;
            return row;
        }
        public void SetTags(bool foe, IList<(string icon, string text, Color col)> tags)
        {
            var row = foe ? TagRow(ref _foeTags, true) : TagRow(ref _myTags, false);
            if (!foe) _pStatus.text = "";
            for (int i = row.childCount - 1; i >= 0; i--) Destroy(row.GetChild(i).gameObject);
            foreach (var (icon, text, col) in tags)
            {
                var g = UIKit.Rect("Tag", row);
                var hl = g.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 3; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childAlignment = TextAnchor.MiddleLeft;
                var sp = Icon(icon);
                if (sp)
                {
                    var im = UIKit.Panel("I", g, col, false); im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false;
                    var le = im.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 38; le.preferredHeight = 38;
                }
                var t = UIKit.Label("T", g, $"<b>{text}</b>", 30, Txt, TextAnchor.MiddleLeft); t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
                var le2 = t.gameObject.AddComponent<LayoutElement>(); le2.preferredWidth = t.preferredWidth + 2;
            }
        }
        // 立绘：挨打抖一下、闪红；怒气满了一圈红光
        Coroutine _hitCo, _rageCo;
        public void PortraitHit(bool big)
        {
            if (_hitCo != null) StopCoroutine(_hitCo);
            _hitCo = StartCoroutine(PortraitHitAnim(big));
        }
        IEnumerator PortraitHitAnim(bool big)
        {
            var rt = _portrait.rectTransform; var home = rt.anchoredPosition;
            float amp = big ? 22f : 12f;
            for (float t = 0; t < .35f; t += Time.deltaTime)
            {
                float k = 1 - t / .35f;
                rt.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70f) * amp * k, 0);
                _portrait.color = Color.Lerp(Color.white, new Color(1f, .35f, .3f), k);
                yield return null;
            }
            rt.anchoredPosition = home; _portrait.color = Color.white;
        }
        public void SetRageGlow(bool on)
        {
            if (on && _rageCo == null) _rageCo = StartCoroutine(RageGlow());
            if (!on && _rageCo != null) { StopCoroutine(_rageCo); _rageCo = null; var o = _portraitBg.GetComponent<Outline>(); if (o) Destroy(o); }
        }
        IEnumerator RageGlow()
        {
            var o = _portraitBg.GetComponent<Outline>(); if (o == null) o = _portraitBg.gameObject.AddComponent<Outline>();
            o.effectDistance = new Vector2(6, -6);
            while (true) { float k = (Mathf.Sin(Time.time * 5f) + 1) / 2; o.effectColor = new Color(1f, .2f, .1f, .35f + .55f * k); yield return null; }
        }
        // 按钮发光（例如大招可以放了）
        Coroutine _glowCo;
        public void GlowButton(int index)
        {
            if (_glowCo != null) { StopCoroutine(_glowCo); _glowCo = null; }
            if (index < 0 || index >= _btnPool.Count) return;
            _glowCo = StartCoroutine(GlowAnim(_btnPool[index]));
        }
        IEnumerator GlowAnim(Button b)
        {
            var img = b ? b.GetComponent<Image>() : null; if (!img) yield break;
            var o = img.gameObject.AddComponent<Outline>(); o.effectDistance = new Vector2(5, -5);
            var c0 = img.color;
            while (b) { float k = (Mathf.Sin(Time.time * 6f) + 1) / 2; o.effectColor = new Color(1f, .75f, .3f, .4f + .6f * k); img.color = Color.Lerp(c0, new Color(1f, .7f, .35f), .25f * k); yield return null; }
        }
        // 骰子飞进卡片；数字从卡片飞到怪物
        readonly Dictionary<string, RectTransform> _cardRects = new Dictionary<string, RectTransform>();
        public void FlyToCard(Vector3 world, string cardId, Color col, string text)
        {
            var cam = Camera.main; if (!cam || !_cardRects.TryGetValue(cardId, out var card) || !card) return;
            Vector3 from = cam.WorldToScreenPoint(world);
            StartCoroutine(FlyChip(from, card, col, text));
        }
        IEnumerator FlyChip(Vector3 from, RectTransform card, Color col, string text)
        {
            var chip = UIKit.Panel("Chip", _floatLayer, col, true); chip.raycastTarget = false;
            var rt = chip.rectTransform; rt.sizeDelta = new Vector2(76, 76);
            var lab = UIKit.Label("T", rt, $"<b>{text}</b>", 40, Color.white); UIKit.Stretch(lab.rectTransform); lab.raycastTarget = false;
            chip.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .8f);
            for (float t = 0; t < 1; t += Time.deltaTime / .28f)
            {
                if (!card) break;
                float e = 1 - (1 - t) * (1 - t);
                var to = card.position;
                rt.position = Vector3.Lerp(from, to, e) + new Vector3(0, Mathf.Sin(e * Mathf.PI) * 90f, 0);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, .7f, e);
                yield return null;
            }
            Destroy(chip.gameObject);
            if (card) StartCoroutine(Punch(card));
        }
        IEnumerator Punch(RectTransform r)
        {
            for (float t = 0; t < 1 && r; t += Time.deltaTime / .18f) { r.localScale = Vector3.one * (1f + .07f * Mathf.Sin(t * Mathf.PI)); yield return null; }
            if (r) r.localScale = Vector3.one;
        }
        public void FlyToFoe(string cardId, string text, Color col)
        {
            if (!_cardRects.TryGetValue(cardId, out var card) || !card) return;
            StartCoroutine(FlyNumber(card.position, text, col));
        }
        IEnumerator FlyNumber(Vector3 from, string text, Color col)
        {
            var lab = UIKit.Label("Num", _floatLayer, $"<b>{text}</b>", 70, col); lab.raycastTarget = false;
            lab.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f);
            var rt = lab.rectTransform; rt.sizeDelta = new Vector2(300, 100);
            var to = _portraitBg.rectTransform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / .35f)
            {
                float e = t * t;
                rt.position = Vector3.Lerp(from, to, e) + new Vector3(0, Mathf.Sin(t * Mathf.PI) * 120f, 0);
                rt.localScale = Vector3.one * Mathf.Lerp(.8f, 1.3f, t);
                yield return null;
            }
            Destroy(lab.gameObject);
        }
        // —— 骨骰地牢 ——
        public void SetTopRight(string s) => _chips.text = s;
        public void SetFoeHp(int hp, int max, int armor) => _eBar.Set(hp, max, armor);
        /// 怪物出手：立绘往前扑（放大、往左下冲），一道爪痕
        public void PortraitLunge() => StartCoroutine(LungeAnim());
        IEnumerator LungeAnim()
        {
            var rt = _portraitBg.rectTransform; var home = rt.anchoredPosition;
            for (float t = 0; t < 1; t += Time.deltaTime / .32f)
            {
                float k = Mathf.Sin(t * Mathf.PI);
                rt.anchoredPosition = home + new Vector2(-70f, -60f) * k;
                rt.localScale = Vector3.one * (1f + .14f * k);
                yield return null;
            }
            rt.anchoredPosition = home; rt.localScale = Vector3.one;
        }
        public void ClawFx(float y01) => Burst("slash_03", y01, 640, UnityEngine.Random.Range(-30, 30), new Color(1f, .25f, .2f), .3f, 1.2f);
        Button _autoBtn, _speedBtn; Action _autoAct, _speedAct;
        /// 顶部的「全自动」开关 + 速度切换（×1 / ×2）
        public void SetAutoToggle(string text, bool on, Action act, string speed, Action speedAct)
        {
            _autoAct = act; _speedAct = speedAct;
            // 2026-12-21 精修：开关收进 ⚙；只有全自动开着时，顶栏出现「全自动中 ✕」可以点停
            if (_autoBtn == null)
            {
                _autoBtn = UIKit.MakeButton("Auto", _chips.transform.parent, "", null, new Color32(0x6A, 0x4A, 0x14, 0xFF), Txt, () => _autoAct?.Invoke());
                UIKit.Anchor((RectTransform)_autoBtn.transform, .43f, .875f, .74f, .99f);
                var tl = _autoBtn.GetComponentInChildren<Text>(); tl.fontSize = 28; Stretch0(tl.rectTransform);
            }
            CjkWrap.Set(_autoBtn.GetComponentInChildren<Text>(), $"<b>全自动中 {speed} ✕</b>");
            _autoBtn.gameObject.SetActive(on);
            return;
#pragma warning disable CS0162
            if (_speedBtn == null)
            {
                _speedBtn = UIKit.MakeButton("Speed", _chips.transform.parent, speed, null, Btn, Txt, () => _speedAct?.Invoke());
                UIKit.Anchor((RectTransform)_speedBtn.transform, .5f, .875f, .59f, .995f);
                var sl = _speedBtn.GetComponentInChildren<Text>(); sl.fontSize = 28; Stretch0(sl.rectTransform);
            }
            CjkWrap.Set(_speedBtn.GetComponentInChildren<Text>(), $"<b>{speed}</b>");
            if (_autoBtn == null)
            {
                _autoBtn = UIKit.MakeButton("Auto", _chips.transform.parent, text, null, Btn, Txt, () => _autoAct?.Invoke());
                UIKit.Anchor((RectTransform)_autoBtn.transform, .3f, .875f, .49f, .995f);
                var tl = _autoBtn.GetComponentInChildren<Text>(); tl.fontSize = 28; Stretch0(tl.rectTransform);
            }
            CjkWrap.Set(_autoBtn.GetComponentInChildren<Text>(), $"<b>{text}</b>");
            _autoBtn.GetComponent<Image>().color = on ? new Color32(0x6A, 0x4A, 0x14, 0xFF) : Btn;
#pragma warning restore CS0162
        }
        public void SetPlayerBar(int hp, int max, string suffix) { _php = hp; _pmax = max; _pBar.Set(hp, max, 0, suffix); }
        public void SetFoe(string name, string floor, string portraitId, Color tint, int hp, int max, int armor, string tags)
        {
            _eName.text = name;
            _eName.verticalOverflow = VerticalWrapMode.Overflow;
            _eFloor.text = floor;
            _eBar.Set(hp, max, armor);
            _eArmor.text = "";
            if (_lastPortrait != portraitId)
            {
                _lastPortrait = portraitId;
                var tex = Resources.Load<Texture2D>("Portraits/" + portraitId);
                if (tex != null) { _portrait.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100); _portrait.type = Image.Type.Simple; _portrait.preserveAspect = true; _portrait.color = Color.white; _portraitHolder.text = ""; }
                _portraitBg.color = new Color(.13f, .16f, .19f, 1f);
                if (_portrait.sprite && _portrait.sprite.texture) _portrait.sprite.texture.filterMode = FilterMode.Point;   // 像素图不要糊
            }
        }
        string _lastPortrait;
        public void SetCharmCount(int n) { _charmN = n; RefreshStatus(); }
        void RefreshStatus() => _chips.text = $"护符 {_charmN}/3 · 筹码 {_chipN}";
        int _mana = -1, _php, _pmax;
        public void SetPlayer(int hp, int max) { _php = hp; _pmax = max; _pBar.Set(hp, max, 0, _mana >= 0 ? $"<color=#c9a8f0>　魔力 {_mana}</color>" : ""); }
        public void SetMana(int m) { _mana = m; if (_pmax > 0) SetPlayer(_php, _pmax); }
        public void SetIntent(string s) { _intent.fontSize = 36; CjkWrap.Set(_intentHead, ""); CjkWrap.Set(_intent, s); }
        /// 意图卡：大字（招式 + 伤害）+ 小字（谁先手、掷出什么、算式）。
        public void SetIntent(string head, string sub)
        {
            // 算式太长时缩小字，最多两行，不跑出羊皮纸卡
            _intent.fontSize = 36;
            CjkWrap.Set(_intent, sub);
            int lines = (_intent.text ?? "").Split('\n').Length;
            while (lines > 2 && _intent.fontSize > 24) { _intent.fontSize -= 4; CjkWrap.Set(_intent, sub); lines = _intent.text.Split('\n').Length; }
            bool changed = CjkWrap.Raw(_intentHead) != head && !string.IsNullOrEmpty(head);
            CjkWrap.Set(_intentHead, head); CjkWrap.Set(_intent, sub);
            if (changed) { if (_unroll != null) StopCoroutine(_unroll); _unroll = StartCoroutine(Unroll((RectTransform)_intentHead.transform.parent)); }
        }
        Coroutine _unroll;
        /// 意图卡像卷轴一样展开。
        IEnumerator Unroll(RectTransform card)
        {
            card.pivot = new Vector2(0f, .5f); card.anchoredPosition = Vector2.zero;
            float t = 0;
            while (t < 1) { t += Time.deltaTime / .28f; float e = 1 - (1 - t) * (1 - t); card.localScale = new Vector3(Mathf.Lerp(.05f, 1f, e), 1, 1); yield return null; }
            card.localScale = Vector3.one;
        }
        public void SetNext(string s) => _next.text = s;
        // —— 恶魔庄家说的话 ——
        Text _dealer;
        public void SetDealer(string s) { }   // 新版不再有庄家台词
        // —— 招式卡：两栏；每张卡有格子，点骰子再点卡就放进去 ——
        RectTransform _cards;
        Text _pStatus;
        public Action<string> onCard;
        public void SetPlayerStatus(string s) { if (_pStatus) CjkWrap.Set(_pStatus, s); }
        public class CardView
        {
            public string id, title, text;
            public Color col;
            public bool lit, on;
            public List<(Sym sym, string face)> slots = new List<(Sym, string)>();
            public List<string> slotLabels;
            public bool tile;     // 基本卡：最上面一排小方块
            public string icon;   // 卡片右上角的小图标（BoneIcons）   // 空格子上写的字（例如「攻≥5」）；没给就写符号
        }
        public void SetCards(IList<CardView> cards)
        {
            if (_cards == null) return;
            for (int i = _cards.childCount - 1; i >= 0; i--) Destroy(_cards.GetChild(i).gameObject);
            _cardRects.Clear();
            // 2026-12-21 精修：斩击 / 格挡 / 魔弹 / 保留 排成最上面一排小方块，其他卡两栏
            var tiles = cards.Where(c => c.tile).ToList();
            var big = cards.Where(c => !c.tile).ToList();
            int rows = Mathf.Max(2, Mathf.CeilToInt(big.Count / 2f));
            float tileH = tiles.Count > 0 ? .25f : 0f;
            float h = (1f - tileH) / rows;
            for (int i = 0; i < tiles.Count; i++)
            {
                float w = 1f / Mathf.Max(4, tiles.Count);
                var rt = CardBase(tiles[i], new Vector2(i * w + .005f, 1 - tileH + .012f), new Vector2((i + 1) * w - .005f, 1 - .006f));
                var c = tiles[i];
                var t = UIKit.Title(UIKit.Label("T", rt, c.title, 30, Txt, TextAnchor.UpperCenter)); UIKit.Anchor(t.rectTransform, 0, .55f, 1, 1); t.rectTransform.offsetMax = new Vector2(0, -8);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (c.slots.Count > 0)
                {
                    var (sy, face) = c.slots[0];
                    string empty = c.slotLabels != null && c.slotLabels.Count > 0 ? c.slotLabels[0] : Face.SymName(sy);
                    Socket(rt, c.col, face, empty, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 10), new Vector2(Mathf.Max(96, empty.Length * 30 + 30), 58));
                }
            }
            for (int i = 0; i < big.Count; i++)
            {
                var c = big[i];
                int r = i / 2, col = i % 2;
                float top = 1 - tileH - r * h;
                var rt = CardBase(c, new Vector2(col * .5f + .006f, top - h + .01f), new Vector2((col + 1) * .5f - .006f, top - .01f));
                var t = UIKit.Title(UIKit.Label("T", rt, c.title, 34, Txt, TextAnchor.UpperLeft)); UIKit.Anchor(t.rectTransform, 0, .6f, 1, 1);
                t.rectTransform.offsetMin = new Vector2(26, 0); t.rectTransform.offsetMax = new Vector2(-56, -10);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                var d = UIKit.Label("D", rt, c.text ?? "", 24, Muted, TextAnchor.MiddleLeft);
                UIKit.Anchor(d.rectTransform, 0, .38f, 1, .62f);
                d.rectTransform.offsetMin = new Vector2(26, 0); d.rectTransform.offsetMax = new Vector2(-10, 0);
                d.horizontalOverflow = HorizontalWrapMode.Wrap; d.verticalOverflow = VerticalWrapMode.Truncate;
                d.resizeTextForBestFit = true; d.resizeTextMinSize = 18; d.resizeTextMaxSize = 24;
                d.raycastTarget = false;
                bool wide = c.slotLabels != null && c.slotLabels.Exists(x => x.Length > 1);
                int cw = wide ? 100 : 62; float x0 = 26;
                for (int k = 0; k < c.slots.Count; k++)
                {
                    var (sy, face) = c.slots[k];
                    string empty = c.slotLabels != null && k < c.slotLabels.Count ? c.slotLabels[k] : Face.SymName(sy);
                    Socket(rt, c.col, face, empty, Vector2.zero, Vector2.zero, new Vector2(x0 + k * (cw + 10), 12), new Vector2(cw, 54));
                }
            }
        }
        /// 顶栏的圆形石头按钮（照样本）
        void RoundIcon(Button b, float x)
        {
            var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(x, .932f); rt.sizeDelta = new Vector2(84, 84);
            var img = b.GetComponent<Image>(); img.sprite = UIKit.Circle; img.type = Image.Type.Simple; img.color = new Color32(0x26, 0x2E, 0x36, 0xFF);
            var o = b.gameObject.AddComponent<Outline>(); o.effectColor = new Color32(0x5A, 0x66, 0x72, 0xFF); o.effectDistance = new Vector2(2, -2);
        }
        /// 石头按钮：圆角暗石 + 细边 + 上缘高光 + 底下影子；主按钮是金色
        static void StoneBtn(Button b, bool primary)
        {
            var img = b.GetComponent<Image>(); img.sprite = UIKit.Round; img.type = Image.Type.Sliced;
            img.color = primary ? new Color32(0x8A, 0x63, 0x22, 0xFF) : new Color32(0x2E, 0x37, 0x41, 0xFF);
            var o = b.gameObject.AddComponent<Outline>(); o.effectColor = primary ? new Color32(0xD8, 0xA8, 0x4A, 0xFF) : new Color32(0x4D, 0x59, 0x66, 0xFF); o.effectDistance = new Vector2(2, -2);
            var sh = b.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .7f); sh.effectDistance = new Vector2(0, -7);
            var hi = UIKit.Panel("Hi", b.transform, new Color(1, 1, 1, primary ? .16f : .09f), false); hi.raycastTarget = false;
            UIKit.Anchor(hi.rectTransform, 0, 1, 1, 1); hi.rectTransform.offsetMin = new Vector2(12, -4); hi.rectTransform.offsetMax = new Vector2(-12, -1);
            hi.transform.SetAsFirstSibling();
        }
        static Sprite _gear;
        static Sprite GearSp => _gear ??= MakeTex(96, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
            float tooth = Mathf.Repeat(ang / (Mathf.PI * 2) * 8f, 1f); tooth = Mathf.Min(tooth, 1 - tooth);
            float outer = tooth < .2f ? .92f : .7f;
            float a = Mathf.Clamp01((outer - r) * 40f) * Mathf.Clamp01((r - .3f) * 40f);
            return a;
        });

        /// 一张卡的底：暗石 + 上缘高光 + 下缘厚度 + 左边发光色条 + 右上图标
        RectTransform CardBase(CardView c, Vector2 aMin, Vector2 aMax)
        {
            string id = c.id; bool bright = c.lit || c.on;
            var img = UIKit.Panel("Card", _cards, c.on ? new Color32(0x2C, 0x36, 0x40, 0xFF) : new Color32(0x22, 0x29, 0x31, 0xFF), true);
            img.raycastTarget = true;
            var rt = img.rectTransform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _cardRects[id ?? ""] = rt;
            var cg = img.gameObject.AddComponent<CanvasGroup>(); cg.alpha = bright ? 1f : .38f;
            var edge = img.gameObject.AddComponent<Outline>(); edge.effectColor = c.on ? GoldHi : new Color32(0x3A, 0x44, 0x4F, 0xFF); edge.effectDistance = c.on ? new Vector2(4, -4) : new Vector2(2, -2);
            var sh = img.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .55f); sh.effectDistance = new Vector2(0, -6);
            var hi = UIKit.Panel("Hi", rt, new Color(1, 1, 1, .07f), false); hi.raycastTarget = false;
            UIKit.Anchor(hi.rectTransform, 0, 1, 1, 1); hi.rectTransform.offsetMin = new Vector2(8, -3); hi.rectTransform.offsetMax = new Vector2(-8, -1);
            var lo = UIKit.Panel("Lo", rt, new Color(0, 0, 0, .3f), false); lo.raycastTarget = false;
            UIKit.Anchor(lo.rectTransform, 0, 0, 1, 0); lo.rectTransform.offsetMin = new Vector2(6, 1); lo.rectTransform.offsetMax = new Vector2(-6, 6);
            if (!c.tile)
            {
                var glow = UIKit.Panel("Glow", rt, new Color(c.col.r, c.col.g, c.col.b, .22f), false); glow.raycastTarget = false;
                var grt = glow.rectTransform; grt.anchorMin = new Vector2(0, 0); grt.anchorMax = new Vector2(0, 1); grt.pivot = new Vector2(0, .5f); grt.sizeDelta = new Vector2(22, -8); grt.anchoredPosition = new Vector2(3, 0);
                var strip = UIKit.Panel("Strip", rt, c.col, false); strip.raycastTarget = false;
                var srt = strip.rectTransform; srt.anchorMin = new Vector2(0, 0); srt.anchorMax = new Vector2(0, 1); srt.pivot = new Vector2(0, .5f); srt.sizeDelta = new Vector2(8, -8); srt.anchoredPosition = new Vector2(3, 0);
            }
            var btn = img.gameObject.AddComponent<Button>(); btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { Sfx.Instance?.Click(); onCard?.Invoke(id); });
            var csp = Icon(c.icon);
            if (csp)
            {
                var ci = UIKit.Panel("Icon", rt, new Color(c.col.r, c.col.g, c.col.b, c.tile ? .55f : .9f), false); ci.sprite = csp; ci.preserveAspect = true; ci.raycastTarget = false;
                var cr = ci.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(1, 1); cr.pivot = new Vector2(1, 1); cr.anchoredPosition = new Vector2(-8, -8); float isz = c.tile ? 28 : 40; cr.sizeDelta = new Vector2(isz, isz);
            }
            return rt;
        }
        /// 格子：凹进去的槽（上面一道暗影、下面一道亮边）；放了骰子就变白底黑字
        void Socket(RectTransform card, Color col, string face, string empty, Vector2 aMin, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var solid = Color.Lerp(col, Color.black, .45f); solid.a = 1;
            var cell = UIKit.Panel("Slot", card, face != null ? new Color(.93f, .95f, .97f) : solid, true);
            var crt = cell.rectTransform; crt.anchorMin = crt.anchorMax = aMin; crt.pivot = pivot;
            crt.anchoredPosition = pos; crt.sizeDelta = size; cell.raycastTarget = false;
            if (face == null)
            {
                var ins = UIKit.Panel("In", crt, new Color(0, 0, 0, .45f), false); ins.raycastTarget = false;
                UIKit.Anchor(ins.rectTransform, 0, 1, 1, 1); ins.rectTransform.offsetMin = new Vector2(4, -7); ins.rectTransform.offsetMax = new Vector2(-4, -2);
                var lip = cell.gameObject.AddComponent<Shadow>(); lip.effectColor = new Color(1, 1, 1, .12f); lip.effectDistance = new Vector2(0, -2);
            }
            else { var o = cell.gameObject.AddComponent<Outline>(); o.effectColor = col; o.effectDistance = new Vector2(3, -3); }
            var lt = UIKit.Label("F", cell.transform, $"<b>{face ?? empty}</b>", face != null ? 32 : 26, face != null ? new Color(.08f, .1f, .12f) : Color.white); UIKit.Stretch(lt.rectTransform);
            lt.raycastTarget = false;
        }
        string _hintStr = "", _logStr = "";
        public void SetHint(string s) { _hintStr = s ?? ""; CjkWrap.Set(_hint, s); RenderLogLine(); }
        void RenderLogLine()
        {
            if (_logLine == null) return;
            string log = _logStr;
            int max = string.IsNullOrEmpty(_hintStr) ? 26 : 14;
            if (log.Length > max) log = log.Substring(0, max - 1) + "…";
            string h = string.IsNullOrEmpty(_hintStr) ? "" : $"<color=#ff9a7a>{_hintStr}</color>";
            _logLine.text = string.IsNullOrEmpty(log) ? h : string.IsNullOrEmpty(h) ? log : log + "　" + h;
        }

        // —— 战报条：出招后一行一件事，留在血条和按钮之间，按「下一回合」才收起来 ——
        RectTransform _report; Coroutine _reportCo;
        public void HideReport() { if (_reportCo != null) StopCoroutine(_reportCo); if (_report) Destroy(_report.gameObject); _report = null; _hint.enabled = true; }
        /// 出招结果：占满血条和按钮中间（提示收起来）
        public void ShowReport(IList<CombatModel.Result.Row> rows) => Report(rows, true, 0);
        /// 这回合发生的事：最多 2 行，留下面一行给提示
        public void ShowNotes(IList<CombatModel.Result.Row> rows)
        {
            int shown = _report ? _report.childCount : 0;   // 之前已经出现的行不再弹，只有最新那条弹出来
            int total = rows == null ? 0 : Mathf.Min(rows.Count, 2);
            Report(rows, false, Mathf.Clamp(Mathf.Min(shown, total - 1), 0, 2));
        }
        void Report(IList<CombatModel.Result.Row> rows, bool full, int skipAnim)
        {
            HideReport();
            if (rows == null || rows.Count == 0) return;

            _report = UIKit.Rect("Report", root);   // 骰盘上方浮出来
            float rTop = 1 - TopFrac - .01f;
            UIKit.Anchor(_report, .05f, rTop - (full ? .17f : .09f), .95f, rTop);
            _report.SetSiblingIndex(_floatLayer.GetSiblingIndex());
            var list = full ? rows : rows.Skip(Mathf.Max(0, rows.Count - 2)).ToList();   // 纸条只留最新两条
            int n = full ? Mathf.Min(5, list.Count) : list.Count;
            _reportCo = StartCoroutine(ReportIn(list, n, 2, skipAnim));   // 一两行时一行占一半，字大一点
        }
        IEnumerator ReportIn(IList<CombatModel.Result.Row> rows, int n, int minSlots, int skipAnim)
        {
            float slot = 1f / Mathf.Max(minSlots, n);   // 一行的高度
            int fs = n >= 5 ? 27 : n >= 4 ? 30 : n == 3 ? 34 : 38, ns = n >= 5 ? 36 : n >= 4 ? 40 : n == 3 ? 48 : 56;
            for (int i = 0; i < n; i++)
            {
                if (!_report) yield break;
                var r = rows[i];
                Color numC = r.kind switch
                {
                    CombatModel.Result.Kind.Deal => new Color(.66f, .42f, .05f),
                    CombatModel.Result.Kind.Take => new Color(.6f, .13f, .1f),
                    CombatModel.Result.Kind.Buff => new Color(.2f, .36f, .58f),
                    _ => new Color(.35f, .27f, .18f),
                };
                Color badge = r.kind switch
                {
                    CombatModel.Result.Kind.Deal => new Color(.72f, .5f, .14f),
                    CombatModel.Result.Kind.Take => Blood,
                    CombatModel.Result.Kind.Buff => new Color(.26f, .4f, .6f),
                    _ => new Color(.42f, .34f, .24f),
                };
                float top = 1f - i * slot, bot = top - slot;
                var row = UIKit.Panel("Row", _report, Parch, false).rectTransform;
                UIKit.Anchor(row, 0, bot, 1, top); row.offsetMin = new Vector2(0, 5); row.offsetMax = new Vector2(0, -5);
                var b = UIKit.Panel("Badge", row, badge, false).rectTransform;
                b.anchorMin = new Vector2(0, .5f); b.anchorMax = new Vector2(0, .5f); b.pivot = new Vector2(0, .5f);
                float bs = Mathf.Min(56, row.rect.height > 1 ? row.rect.height - 12 : 48);
                b.sizeDelta = new Vector2(bs, bs); b.anchoredPosition = new Vector2(12, 0);
                var bt = UIKit.Label("I", b, r.icon, fs - 4, Parch); UIKit.Stretch(bt.rectTransform);
                var t = UIKit.Label("T", row, r.text, fs, new Color(.2f, .14f, .09f), TextAnchor.MiddleLeft);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = new Vector2(bs + 26, 0); t.rectTransform.offsetMax = new Vector2(-150, 0);
                // 一行放不下就把字缩小，不让它折成两行压到别的条
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                {
                    float avail = Mathf.Max(100f, row.rect.width - (bs + 26) - (string.IsNullOrEmpty(r.num) ? 16 : 150));
                    string plain = System.Text.RegularExpressions.Regex.Replace(r.text ?? "", "<[^>]+>", "");
                    float units = 0; foreach (char ch in plain) units += ch < 0x2E80 ? .55f : 1f;
                    if (units * t.fontSize > avail) t.fontSize = Mathf.Max(22, Mathf.FloorToInt(avail / Mathf.Max(1f, units)));
                    CjkWrap.Set(t, r.text);
                }
                if (!string.IsNullOrEmpty(r.num))
                {
                    var num = UIKit.Label("N", row, $"<b>{r.num}</b>", ns, numC, TextAnchor.MiddleRight);
                    num.rectTransform.anchorMin = new Vector2(1, 0); num.rectTransform.anchorMax = Vector2.one;
                    num.rectTransform.offsetMin = new Vector2(-150, 0); num.rectTransform.offsetMax = new Vector2(-16, 0);
                    num.horizontalOverflow = HorizontalWrapMode.Overflow;
                }
                if (i < skipAnim) continue;   // 已经显示过的行不再弹一次
                // 一行一行弹出来
                row.localScale = new Vector3(1f, .2f, 1f);
                for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / .14f) { if (!row) yield break; row.localScale = new Vector3(1f, Mathf.Lerp(.2f, 1f, k), 1f); yield return null; }
                if (row) row.localScale = Vector3.one;
                yield return new WaitForSecondsRealtime(.12f);
            }
        }
        public void SetPreview(string s) => CjkWrap.Set(_preview, s);
        Coroutine _logCo;
        /// 战斗记录：在骰盘下方浮出一张纸条，几秒后淡掉（重要的数字另外会飘字）。
        Text _logLine; readonly List<string> _logHist = new List<string>();
        public void ClearLogHistory() { _logHist.Clear(); _logStr = ""; if (_logLine) _logLine.text = ""; }
        void ShowLogSheet()
        {
            if (ModalOpen || _logHist.Count == 0) return;
            nextSheet = true;
            Modal("战报", string.Join("\n", _logHist.Skip(Mathf.Max(0, _logHist.Count - 14))), ("知道了", null, CloseModal));
        }
        public void SetLog(string s)
        {
            if (_logLine != null)   // 新版：战报只写在骰盘下面那一行
            {
                if (string.IsNullOrEmpty(s)) return;
                foreach (var part in s.Split('；', '\n')) if (!string.IsNullOrWhiteSpace(part)) _logHist.Add(part);
                _logStr = s.Replace("\n", "；");
                RenderLogLine();
                return;
            }
            CjkWrap.Set(_log, s);
            if (_logCo != null) StopCoroutine(_logCo);
            if (string.IsNullOrEmpty(s)) { _logTag.gameObject.SetActive(false); return; }
            _logCo = StartCoroutine(LogAnim(s));
        }
        IEnumerator LogAnim(string s)
        {
            var lines = s.Split('\n');
            CjkWrap.Set(_logText, string.Join("　", lines));
            var rt = _logTag.rectTransform;
            float h = .075f * Mathf.Clamp(lines.Length, 1, 3) / 1.6f + .03f;
            rt.anchorMin = new Vector2(.06f, 1 - TopFrac - .01f - h); rt.anchorMax = new Vector2(.94f, 1 - TopFrac - .01f);   // 骰盘最上面，不挡你的骰子
            _logTag.gameObject.SetActive(true);
            float t = 0;
            while (t < 4.5f)
            {
                t += Time.deltaTime;
                float a = t < .25f ? t / .25f : t > 3.7f ? 1 - (t - 3.7f) / .8f : 1;
                _logTag.color = new Color(Parch.r, Parch.g, Parch.b, a); _logText.color = new Color(.25f, .17f, .1f, a);
                yield return null;
            }
            _logTag.gameObject.SetActive(false);
        }

        Coroutine _narrCo;
        /// 旁白：骰盘上方出现一句斜体字，几秒后淡掉。
        public void Narrate(string s)
        {
            if (_narrCo != null) StopCoroutine(_narrCo);
            _narrCo = StartCoroutine(NarrAnim(s));
        }
        IEnumerator NarrAnim(string s)
        {
            CjkWrap.Set(_narr, $"「{s}」");
            float t = 0; var c = Muted;
            while (t < 3.2f) { t += Time.deltaTime; c.a = t < .4f ? t / .4f : (t > 2.4f ? 1 - (t - 2.4f) / .8f : 1); _narr.color = c; yield return null; }
            _narr.text = "";
        }
        public void SetCore(string s) => _core.text = s;

        public void SetButtons(params (string text, string sub, bool primary, Action act)[] btns)
        {
            foreach (var b in _btnPool) Destroy(b.gameObject);
            _btnPool.Clear();
            foreach (var b in btns)
            {
                var btn = UIKit.MakeButton("Btn", _buttons, b.text, b.sub, b.primary ? new Color32(0x9A, 0x70, 0x2A, 0xFF) : Btn, Txt, b.act);
                var lab = btn.GetComponentInChildren<Text>(); lab.fontSize = L2;
                UIKit.Title(lab); StoneBtn(btn, b.primary);
                lab.text = string.IsNullOrEmpty(b.sub) ? b.text : $"{b.text}\n<size=28><color=#{(b.primary ? "F3DCA8" : "AEB9C3")}>{b.sub}</color></size>";
                _btnPool.Add(btn);
            }
        }

        // —— 弹窗 ——
        bool _dismissable; Button _closeX;
        public void SetDismissable(bool on) { _dismissable = on; _closeX.gameObject.SetActive(on); }
        /// 下一个 Modal 从卡片区升起（只盖住下半部，骰子和怪物一直看得到）
        public bool nextSheet;
        RectTransform _modalCard;
        public void Modal(string title, string body, params (string text, string sub, Action act)[] choices)
        {
            bool sheet = nextSheet; nextSheet = false;
            _modal.anchorMin = Vector2.zero; _modal.anchorMax = new Vector2(1, sheet ? BottomFrac : 1); _modal.offsetMin = _modal.offsetMax = Vector2.zero;
            _modal.GetComponent<Image>().color = new Color(0, 0, 0, sheet ? .55f : .85f);
            if (_modalCard) UIKit.Anchor(_modalCard, sheet ? .02f : .05f, sheet ? .02f : .12f, sheet ? .98f : .95f, sheet ? .985f : .88f);
            var cxr = (RectTransform)_closeX.transform; cxr.anchorMin = cxr.anchorMax = sheet ? new Vector2(.98f, .985f) : new Vector2(.95f, .88f);
            _dismissable = choices.Length == 1 && choices[0].text == "知道了";
            _closeX.gameObject.SetActive(_dismissable);
            for (int i = _modalBody.childCount - 1; i >= 0; i--) { var c = _modalBody.GetChild(i); c.SetParent(null, false); Destroy(c.gameObject); }   // 先拿出来再删，不然旧内容会影响这一页的排版
            LastChoices.Clear();
            AddModalText($"<b>{title}</b>", 52, Txt);
            if (!string.IsNullOrEmpty(body)) AddModalText(body, 40, new Color(.82f, .75f, .62f));   // 说明框字放大，框那么大不要字那么小
            foreach (var c in choices)
            {
                var b = UIKit.MakeButton("Choice", _modalBody, c.text, c.sub, Btn, Txt, c.act);
                b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                var le = b.gameObject.AddComponent<LayoutElement>(); le.minHeight = string.IsNullOrEmpty(c.sub) ? 120 : 170;
                LastChoices.Add(b);
            }
            if (!_modal.gameObject.activeSelf) Sfx.Instance?.Page();
            _modal.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_modalBody);
        }
        public void AddModalText(string s, int size, Color c)
        {
            var t = UIKit.Label("T", _modalBody, s, size, c, TextAnchor.UpperLeft);
            t.gameObject.AddComponent<LayoutElement>();
        }
        /// 一排可点的骰面（刻面时选要换掉的那一面）。
        public void AddModalFaceSlots(IList<Face> faces, DieLook look, Action<int> onPick, bool sym = false)
        {
            AddModalSlots(new string[faces.Count], onPick);
            var row = _modalBody.GetChild(_modalBody.childCount - 1);
            for (int i = 0; i < faces.Count && i < row.childCount; i++)
            {
                var cell = DiceFaceUI.Face(row.GetChild(i), faces[i], look, 86f, sym);
                cell.anchorMin = cell.anchorMax = new Vector2(.5f, .5f); cell.anchoredPosition = Vector2.zero;
            }
        }
        /// 一排可点的格子（刻面时选要换掉的格子）。
        public void AddModalSlots(IList<string> labels, Action<int> onPick)
        {
            var row = UIKit.Rect("Slots", _modalBody);
            var g = row.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(120, 120); g.spacing = new Vector2(14, 14);
            row.gameObject.AddComponent<LayoutElement>().minHeight = 140 * Mathf.CeilToInt(labels.Count / 6f);
            for (int i = 0; i < labels.Count; i++)
            {
                int k = i;
                var b = UIKit.MakeButton("Slot", row, labels[i], null, new Color(.3f, .22f, .15f), Gold, () => onPick(k));
                b.GetComponentInChildren<Text>().fontSize = 48;
            }
        }
        /// 在说明框里加一行：左边一排小骰面，右边一段说明。
        public void AddModalFaceRow(IList<Face> faces, DieLook look, string text, float size = 58f, int copies = 1, bool sym = false)
        {
            var row = UIKit.Rect("FaceRow", _modalBody);
            float w = faces.Count * size * 1.18f + 10;
            int lines = Mathf.Max(1, Mathf.CeilToInt(text.Length / 15f));
            row.gameObject.AddComponent<LayoutElement>().minHeight = Mathf.Max(size + 16, 52 * lines + 10) * copies;
            for (int c = 0; c < copies; c++)
            {
                float y0 = 1f - (c + 1f) / copies, y1 = 1f - (float)c / copies;
                var strip = DiceFaceUI.Strip(row, faces, look, size, new Vector2(0, y0), new Vector2(0, y1), TextAnchor.MiddleLeft, sym);
                strip.sizeDelta = new Vector2(w, 0); strip.pivot = new Vector2(0, .5f); strip.anchoredPosition = Vector2.zero;
            }
            var t = UIKit.Label("T", row, text, 40, Txt, TextAnchor.MiddleLeft);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(w + 18, 0); t.rectTransform.offsetMax = Vector2.zero;
        }

        /// 在说明框最后加一个选项按钮。
        public Button AddModalChoice(string text, string sub, Action act)
        {
            var b = UIKit.MakeButton("Choice", _modalBody, text, sub, Btn, Txt, act);
            b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            b.gameObject.AddComponent<LayoutElement>().minHeight = string.IsNullOrEmpty(sub) ? 120 : 170;
            LastChoices.Add(b);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_modalBody);   // 一页建完重新排版（不然说明文字有时只排半宽）
            return b;
        }

        /// 底部那行：你的骰 + 普通骰，用小骰面显示。
        public void SetCoreFaces(IList<Face> core, IList<DieDefinition> pubs)
        {
            _core.text = "";
            if (_coreRow != null) Destroy(_coreRow.gameObject);
            return;   // 新版：骰面放在「点我看骰子」里，不占底部
            _coreRow = UIKit.Rect("CoreFaces", _core.transform.parent);
            UIKit.Anchor(_coreRow, .05f, .0f, .95f, .145f);   // 底部这一块放大：字和小骰面都大一点
            float s1 = core.Count > 8 ? 34f : 40f;
            var l1 = UIKit.Label("L", _coreRow, "你的骰", 34, Txt, TextAnchor.MiddleLeft); UIKit.Anchor(l1.rectTransform, 0, .5f, .22f, 1);
            DiceFaceUI.Strip(_coreRow, core, DieLook.Core, s1, new Vector2(.22f, .5f), new Vector2(1, 1), TextAnchor.MiddleLeft, true);
            var l2 = UIKit.Label("L", _coreRow, "普通骰", 34, Txt, TextAnchor.MiddleLeft); UIKit.Anchor(l2.rectTransform, 0, 0, .22f, .5f);
            for (int i = 0; i < pubs.Count; i++)
            {
                float x0 = .22f + i * .39f;
                DiceFaceUI.Strip(_coreRow, pubs[i].faces, pubs[i].look, 34f, new Vector2(x0, 0), new Vector2(x0 + .38f, .5f), TextAnchor.MiddleLeft, true);
            }
        }
        RectTransform _coreRow;

        /// 最近一次 Modal 建出来的选项按钮（可以在上面加骰面）。
        public readonly List<Button> LastChoices = new List<Button>();

        public void CloseModal() => _modal.gameObject.SetActive(false);

        // —— 首页（恶魔坐庄）：恶魔剪影坐在赌桌后面，骰盘在中间，台词和按钮在下面 ——
        public const float HomeTableY0 = .2f, HomeTableY1 = .62f;   // 首页时骰盘占的范围（镜头也照这个）
        RectTransform _home;
        Image _eyeL, _eyeR;
        readonly List<GameObject> _hidden = new List<GameObject>();
        Coroutine _blink;
        public bool HomeOpen => _home != null;
        public void HideHome()
        {
            if (_flicker != null) StopCoroutine(_flicker); _flicker = null;
            if (_blink != null) StopCoroutine(_blink); _blink = null;
            if (_home) Destroy(_home.gameObject); _home = null;
            foreach (var g in _hidden) if (g) g.SetActive(true);
            _hidden.Clear();
        }
        public void ShowHome(string contSub, Action onCont, Action onNew, Action onRules, Func<string> soundLabel, Action onSound)
        {
            HideHome();
            // 战斗画面的上下面板先收起来，首页完全换一个样子
            foreach (Transform c in root)
                if (c != _modal && c != _floatLayer && c != _flash.transform && c.gameObject.activeSelf) { _hidden.Add(c.gameObject); c.gameObject.SetActive(false); }
            _home = UIKit.Rect("Home", root); UIKit.Stretch(_home);
            _home.SetSiblingIndex(_floatLayer.GetSiblingIndex());
            var gold = new Color32(0xE9, 0xC2, 0x7A, 0xFF);
            var night = new Color32(0x0D, 0x0A, 0x08, 0xFF);
            var top = UIKit.Panel("HomeTop", _home, night, false).rectTransform; UIKit.Anchor(top, 0, HomeTableY1, 1, 1);
            var bot = UIKit.Panel("HomeBot", _home, night, false).rectTransform; UIKit.Anchor(bot, 0, 0, 1, HomeTableY0);
            // 他背后一团暗红的烛光
            var glow = UIKit.Panel("Glow", _home, new Color(.62f, .2f, .1f, .55f), false); glow.sprite = Radial(); glow.raycastTarget = false;
            UIKit.Anchor(glow.rectTransform, .02f, HomeTableY1 - .03f, .98f, .93f);
            // 恶魔剪影（下半身被桌子挡住）
            var tex = Resources.Load<Texture2D>("Portraits/gambler");
            var dev = UIKit.Panel("Devil", _home, Color.white, false); dev.raycastTarget = false; dev.preserveAspect = true;
            if (tex != null) dev.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100);
            UIKit.Anchor(dev.rectTransform, .2f, HomeTableY1 - .005f, .8f, .9f);
            Image Eye(float x)
            {
                var e = UIKit.Panel("Eye", dev.transform, new Color(1f, .8f, .35f), false); e.sprite = UIKit.Circle; e.raycastTarget = false;
                var rt = e.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(x, .619f); rt.sizeDelta = new Vector2(26, 26);
                return e;
            }
            _eyeL = Eye(.461f); _eyeR = Eye(.539f);
            // 桌缘：一条金线，像他坐在桌子后面
            var edge = UIKit.Panel("Edge", _home, new Color32(0x7A, 0x4A, 0x1E, 0xFF), false); UIKit.Anchor(edge.rectTransform, 0, HomeTableY1 - .004f, 1, HomeTableY1 + .002f);
            var title = UIKit.Label("Title", _home, "骨骰地牢", 128, gold); UIKit.Anchor(title.rectTransform, .03f, .905f, .97f, .985f);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(.35f, .05f, .03f, .9f);
            var en = UIKit.Label("En", _home, "B O N E   D I C E   D U N G E O N", 30, Muted); UIKit.Anchor(en.rectTransform, .05f, .882f, .95f, .91f);
            var quote = UIKit.Label("Quote", bot, "「往下走，别回头」", 44, new Color32(0xC9, 0xA4, 0x6A, 0xFF)); UIKit.Anchor(quote.rectTransform, .05f, .74f, .95f, .97f);
            var sit = UIKit.MakeButton("Sit", bot, "下地牢", contSub, Blood, Parch, onCont ?? onNew); UIKit.Anchor((RectTransform)sit.transform, .16f, .34f, .84f, .7f);
            // 最下面一排小字按钮
            var row = UIKit.Rect("Row", bot); UIKit.Anchor(row, .04f, .03f, .96f, .27f);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 12; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childControlHeight = true;
            var clear = new Color(0, 0, 0, 0);
            if (onCont != null) UIKit.MakeButton("New", row, "新的一局", null, clear, Muted, onNew);
            UIKit.MakeButton("HRules", row, "规则", null, clear, Muted, onRules);
            Button snd = null;
            snd = UIKit.MakeButton("Sound", row, soundLabel(), null, clear, Muted, () => { onSound(); CjkWrap.Set(snd.GetComponentInChildren<Text>(), soundLabel()); });
            _blink = StartCoroutine(Blink());
        }
        // —— 骨骰地牢首页（C 像素怪物群像，2026-12-20）：火把下一排像素怪物，骨王在中间，前面一颗骨骰 ——
        readonly List<Image> _homeMons = new List<Image>();
        readonly List<Image> _homeFlames = new List<Image>();
        Image _homeBlack; Coroutine _flicker;
        public void ShowBoneHome(string sub, Action onStart, Action onRules, Func<string> soundLabel, Action onSound)
        {
            HideHome();
            foreach (Transform c in root)
                if (c != _modal && c != _floatLayer && c != _flash.transform && c.gameObject.activeSelf) { _hidden.Add(c.gameObject); c.gameObject.SetActive(false); }
            _home = UIKit.Rect("Home", root); UIKit.Stretch(_home);
            _home.SetSiblingIndex(_floatLayer.GetSiblingIndex());
            _homeMons.Clear(); _homeFlames.Clear();
            var gold = new Color32(0xE9, 0xC2, 0x7A, 0xFF);
            var bg = UIKit.Panel("HomeBg", _home, new Color32(0x0C, 0x0E, 0x11, 0xFF), false); UIKit.Stretch(bg.rectTransform);
            var glow = UIKit.Panel("Glow", _home, new Color(1f, .6f, .25f, .28f), false); glow.sprite = Radial(); glow.raycastTarget = false;
            UIKit.Anchor(glow.rectTransform, -.1f, .3f, 1.1f, .72f);
            var floor = UIKit.Panel("Floor", _home, new Color32(0x1E, 0x22, 0x27, 0xFF), false); UIKit.Anchor(floor.rectTransform, 0, .3f, 1, .4f);
            var floor2 = UIKit.Panel("Floor2", _home, new Color32(0x14, 0x17, 0x1A, 0xFF), false); UIKit.Anchor(floor2.rectTransform, 0, .22f, 1, .3f);
            var title = UIKit.Label("Title", _home, "<b>骨骰地牢</b>", 140, gold); UIKit.Anchor(title.rectTransform, .02f, .83f, .98f, .95f);
            var ol = title.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(.35f, .2f, .05f, 1f); ol.effectDistance = new Vector2(0, -6);
            var sh = title.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(1f, .65f, .2f, .35f); sh.effectDistance = new Vector2(0, 0);
            var en = UIKit.Label("En", _home, "B O N E   D I C E   D U N G E O N", 30, Muted); UIKit.Anchor(en.rectTransform, .05f, .8f, .95f, .83f);
            // 怪物：左 骷髅弓手、中 骨王（最大、站高一点）、右 女巫和食尸鬼
            Image Mon(string id, float cx, float y0, float hgt)
            {
                var tex = Resources.Load<Texture2D>("Portraits/" + id);
                var im = UIKit.Panel("Mon", _home, Color.white, false); im.raycastTarget = false; im.preserveAspect = true;
                if (tex != null) { tex.filterMode = FilterMode.Point; im.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, 0), 100); }
                UIKit.Anchor(im.rectTransform, cx - hgt * .6f, y0, cx + hgt * .6f, y0 + hgt * .56f);
                _homeMons.Add(im); return im;
            }
            Mon("bone_archer", .17f, .345f, .22f);
            Mon("bone_witch", .73f, .345f, .2f);
            Mon("bone_ghoul", .88f, .33f, .19f);
            Mon("bone_king", .45f, .36f, .36f);
            // 火把
            void Torch(float x)
            {
                var pole = UIKit.Panel("Pole", _home, new Color32(0x4A, 0x33, 0x20, 0xFF), false); UIKit.Anchor(pole.rectTransform, x - .008f, .52f, x + .008f, .62f);
                var tg = UIKit.Panel("TGlow", _home, new Color(1f, .55f, .2f, .45f), false); tg.sprite = Radial(); tg.raycastTarget = false; UIKit.Anchor(tg.rectTransform, x - .14f, .55f, x + .14f, .71f);
                var fl = UIKit.Panel("Flame", _home, new Color(1f, .72f, .3f), false); fl.sprite = UIKit.Circle; fl.raycastTarget = false; UIKit.Anchor(fl.rectTransform, x - .022f, .62f, x + .022f, .655f);
                _homeFlames.Add(tg); _homeFlames.Add(fl);
            }
            Torch(.06f); Torch(.94f);
            // 骨骰
            var die = UIKit.Panel("Die", _home, new Color32(0xE4, 0xD6, 0xB2, 0xFF), true); UIKit.Anchor(die.rectTransform, .44f, .305f, .56f, .365f);
            die.rectTransform.localRotation = Quaternion.Euler(0, 0, 8);
            die.gameObject.AddComponent<Outline>().effectColor = new Color(.3f, .2f, .1f, 1f);
            var dl = UIKit.Label("6", die.transform, "<b>6</b>", 64, new Color32(0x4A, 0x34, 0x20, 0xFF)); UIKit.Stretch(dl.rectTransform);
            var best = PlayerPrefs.GetString("bone_best", "");
            var bl = UIKit.Label("Best", _home, string.IsNullOrEmpty(best) ? "" : "最佳纪录：" + best, 28, Muted); UIKit.Anchor(bl.rectTransform, .05f, .18f, .95f, .21f);
            var go = UIKit.MakeButton("Start", _home, "下地牢", sub, Blood, Parch, onStart); UIKit.Anchor((RectTransform)go.transform, .2f, .09f, .8f, .165f);
            var row = UIKit.Rect("Row", _home); UIKit.Anchor(row, .16f, .02f, .84f, .075f);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 40; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childControlHeight = true;
            UIKit.MakeButton("HRules", row, "怎么玩", null, Btn, Muted, onRules);
            Button snd = null;
            snd = UIKit.MakeButton("Sound", row, soundLabel(), null, Btn, Muted, () => { onSound(); CjkWrap.Set(snd.GetComponentInChildren<Text>(), soundLabel()); });
            _homeBlack = UIKit.Panel("Black", _home, new Color(0, 0, 0, 0), false); UIKit.Stretch(_homeBlack.rectTransform); _homeBlack.raycastTarget = false;
            _flicker = StartCoroutine(Flicker());
        }
        IEnumerator Flicker()
        {
            while (_home)
            {
                for (int i = 0; i < _homeFlames.Count; i++)
                {
                    var f = _homeFlames[i]; if (!f) continue;
                    float k = 1f + Mathf.Sin(Time.time * (13f + i * 3f)) * .06f + Mathf.PerlinNoise(Time.time * 6f, i) * .12f;
                    f.rectTransform.localScale = new Vector3(k, k * 1.1f, 1);
                }
                yield return null;
            }
        }
        /// 开场：火把熄灭，怪物只剩红色的轮廓，画面变黑
        public IEnumerator BreakChains()
        {
            foreach (var m in _homeMons) if (m) { var o = m.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1f, .15f, .05f, 0f); o.effectDistance = new Vector2(4, -4); }
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / .6f);
                foreach (var f in _homeFlames) if (f) { var c = f.color; c.a = Mathf.Lerp(c.a, 0, k * .2f); f.color = c; }
                foreach (var m in _homeMons) if (m)
                {
                    m.color = Color.Lerp(Color.white, new Color(.12f, .1f, .1f), k);
                    var o = m.GetComponent<Outline>(); if (o) o.effectColor = new Color(1f, .15f, .05f, k * .9f);
                }
                if (_homeBlack) _homeBlack.color = new Color(0, 0, 0, Mathf.Clamp01((t - .6f) / .6f));
                yield return null;
            }
        }

        IEnumerator Blink()
        {
            while (true)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(2.5f, 5f));
                for (float t = 0; t < .16f; t += Time.deltaTime) { float k = 1 - Mathf.Sin(t / .16f * Mathf.PI) * .9f; SetEyes(1f, k); yield return null; }
                SetEyes(1f, 1f);
            }
        }
        void SetEyes(float size, float squash)
        {
            foreach (var e in new[] { _eyeL, _eyeR }) if (e) e.rectTransform.localScale = new Vector3(size, size * squash, 1);
        }
        /// 骰子翻成 666 时，他的眼睛亮一下
        public void HomeEyesFlash() { if (_home) StartCoroutine(EyesFlash()); }
        IEnumerator EyesFlash()
        {
            for (float t = 0; t < .7f && _home; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / .7f * Mathf.PI);
                SetEyes(1f + k * 1.2f, 1f);
                foreach (var e in new[] { _eyeL, _eyeR }) if (e) e.color = Color.Lerp(new Color(1f, .8f, .35f), new Color(1f, .35f, .2f), k);
                yield return null;
            }
            SetEyes(1f, 1f);
            foreach (var e in new[] { _eyeL, _eyeR }) if (e) e.color = new Color(1f, .8f, .35f);
        }
        static Sprite _radial;
        static Sprite Radial()
        {
            if (_radial) return _radial;
            const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x - n / 2f) / (n / 2f), dy = (y - n / 2f) / (n / 2f);
                float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy)); a = a * a;
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            tex.Apply();
            return _radial = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }
        public bool ModalOpen => _modal.gameObject.activeSelf;

        // —— 打击感 ——
        public void Float(string text, Color c, float y01, int size = 64)
        {
            var t = UIKit.Title(UIKit.Label("Float", _floatLayer, text, size, c));
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f);
            UIKit.Anchor(t.rectTransform, .2f, y01 - .04f, .8f, y01 + .04f);
            StartCoroutine(FloatAnim(t));
        }
        IEnumerator FloatAnim(Text t)
        {
            float a = 0; var rt = t.rectTransform; var p0 = rt.anchoredPosition;
            while (a < 1) { a += Time.deltaTime / 0.9f; rt.anchoredPosition = p0 + new Vector2(0, 120 * a); rt.localScale = Vector3.one * (a < .2f ? Mathf.Lerp(.6f, 1.2f, a / .2f) : 1f); var c = t.color; c.a = 1 - Mathf.Clamp01((a - .5f) * 2); t.color = c; yield return null; }
            Destroy(t.gameObject);
        }
        public void Shake(float strength) => StartCoroutine(ShakeAnim(strength));
        IEnumerator ShakeAnim(float s)
        {
            float t = 0;
            while (t < .35f) { t += Time.deltaTime; root.anchoredPosition = UnityEngine.Random.insideUnitCircle * s * (1 - t / .35f); yield return null; }
            root.anchoredPosition = Vector2.zero;
        }
        public void Flash(Color c) => StartCoroutine(FlashAnim(c));
        IEnumerator FlashAnim(Color c)
        {
            float t = 0;
            while (t < .3f) { t += Time.deltaTime; c.a = .45f * (1 - t / .3f); _flash.color = c; yield return null; }
            _flash.color = new Color(1, 1, 1, 0);
        }
        // —— 特效（Kenney Particle Pack）——
        const float PortraitY = .835f; // 立绘中心在屏幕上的高度（0 底 1 顶）

        /// 你打中敌人：两道交叉刀光（大招再加一颗爆闪）。
        public void SlashFx(bool big)
        {
            var c = big ? new Color(1f, .72f, .3f) : new Color(1f, .93f, .8f);
            Burst("slash_03", PortraitY, big ? 520 : 400, 35, c, .28f, 1.5f);
            Burst("slash_03", PortraitY, big ? 520 : 400, -35, c, .32f, 1.5f, .05f);
            if (big) Burst("star_06", PortraitY, 600, 0, new Color(1f, .8f, .45f), .4f, 2f);
        }
        /// 敌人打中你：三道红色爪痕。
        public void ClawFx()
        {
            for (int i = 0; i < 3; i++)
                Burst("slash_03", .36f, 380, -60, new Color(.95f, .18f, .15f), .35f, 1.2f, i * .04f, new Vector2((i - 1) * 70, 0));
        }
        /// 拼招：火花。
        public void SparkFx(float y01) => Burst("spark_01", y01, 520, UnityEngine.Random.Range(0, 360), new Color(1f, .85f, .5f), .35f, 1.6f);
        /// 完美格挡：金色星光。
        public void StarFx(float y01) => Burst("star_06", y01, 460, 0, new Color(1f, .85f, .4f), .5f, 1.4f);

        void Burst(string fx, float y01, float size, float rot, Color c, float life, float grow, float delay = 0f, Vector2 offset = default)
        {
            var sp = UIKit.Fx(fx);
            if (sp == null) return;
            var rt = UIKit.Rect("Fx", _floatLayer);
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, y01);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = offset;
            rt.localRotation = Quaternion.Euler(0, 0, rot);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp; img.raycastTarget = false; img.color = new Color(c.r, c.g, c.b, 0);
            StartCoroutine(BurstAnim(img, c, life, grow, delay));
        }
        IEnumerator BurstAnim(Image img, Color c, float life, float grow, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            float t = 0; var rt = img.rectTransform;
            while (t < life)
            {
                t += Time.deltaTime; float a = t / life;
                rt.localScale = Vector3.one * Mathf.Lerp(.6f, grow, Mathf.Sqrt(a));
                c.a = a < .2f ? a / .2f : 1 - (a - .2f) / .8f; img.color = c;
                yield return null;
            }
            Destroy(img.gameObject);
        }

        public void HitPortrait() => StartCoroutine(PortraitHit());
        IEnumerator PortraitHit()
        {
            var rt = _portrait.rectTransform; var p0 = rt.anchoredPosition; var c0 = _portraitBg.color; float t = 0;
            var hit = new Color(.75f, .16f, .1f, 1f);   // 底色闪一下血红
            while (t < .3f) { t += Time.deltaTime; rt.anchoredPosition = p0 + new Vector2(Mathf.Sin(t * 80) * 18 * (1 - t / .3f), 0); _portraitBg.color = Color.Lerp(hit, c0, t / .3f); yield return null; }
            rt.anchoredPosition = p0; _portraitBg.color = c0;
        }
            // ================= 2026-12-21 精修：能量珠 + 8 个特效 =================
        Image[] _orbs; Image _intentCard; Coroutine _ultCo;
        /// 能量：玩家血条下面 5 颗蓝珠（亮 = 有）
        public void SetOrbs(int n, int max = 5)
        {
            if (_orbs == null)
            {
                var row = UIKit.Rect("Orbs", _pStatus.transform.parent); UIKit.Anchor(row, .035f, .012f, .245f, .085f);
                _orbs = new Image[max];
                for (int i = 0; i < max; i++)
                {
                    var o = UIKit.Panel("Orb", row, Color.white, false); o.sprite = UIKit.Circle; o.raycastTarget = false;
                    var rt = o.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(i / (float)(max - 1) * .86f + .07f, .5f); rt.sizeDelta = new Vector2(36, 36);
                    o.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
                    _orbs[i] = o;
                }
            }
            for (int i = 0; i < _orbs.Length; i++) OrbOn(i, i < n);
        }
        void OrbOn(int i, bool on)
        {
            var o = _orbs[i]; var ol = o.GetComponent<Outline>();
            o.color = on ? new Color(.45f, .85f, 1f) : new Color(.08f, .12f, .16f);
            ol.effectColor = on ? new Color(.6f, .9f, 1f, .9f) : new Color(.24f, .33f, .4f, 1f);
            ol.effectDistance = on ? new Vector2(4, -4) : new Vector2(2, -2);
        }
        Vector3 OrbPos(int i) => _orbs != null && i >= 0 && i < _orbs.Length ? _orbs[i].rectTransform.position : _pBar.transform.position;

        /// 怪物要放大招：招式卡红光一闪一闪
        public void SetIntentUlt(bool on)
        {
            if (on && _ultCo == null) _ultCo = StartCoroutine(UltPulse());
            if (!on && _ultCo != null) { StopCoroutine(_ultCo); _ultCo = null; var o = _intentCard.GetComponent<Outline>(); if (o) { o.effectColor = new Color(0, 0, 0, .8f); o.effectDistance = new Vector2(1, -1); } }
        }
        IEnumerator UltPulse()
        {
            var o = _intentCard.GetComponent<Outline>(); if (o == null) o = _intentCard.gameObject.AddComponent<Outline>();
            o.effectDistance = new Vector2(7, -7);
            while (true) { float k = (Mathf.Sin(Time.unscaledTime * 4.5f) + 1) / 2; o.effectColor = new Color(1f, .22f, .12f, .3f + .65f * k); yield return null; }
        }

        // —— 小粒子（UI 上跑，不吃 3D）——
        static Sprite _soft, _shard, _ring, _link;
        static Sprite MakeTex(int n, Func<float, float, float> a)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float u = (x + .5f) / n * 2 - 1, v = (y + .5f) / n * 2 - 1; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a(u, v)))); }
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }
        static Sprite Soft => _soft ??= MakeTex(32, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f); });
        static Sprite ShardSp => _shard ??= MakeTex(32, (u, v) => (v > -.8f && v < .9f && Mathf.Abs(u) < (.9f - v) * .55f) ? 1 : 0);
        static Sprite RingSp => _ring ??= MakeTex(128, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Mathf.Clamp01(1 - Mathf.Abs(r - .85f) * 14f) + Mathf.Clamp01(.85f - r) * .25f; });
        static Sprite LinkSp => _link ??= MakeTex(48, (u, v) => { float x = Mathf.Abs(u) / .55f, y = Mathf.Abs(v) / .9f; float r = Mathf.Sqrt(x * x + y * y); return Mathf.Clamp01(1 - Mathf.Abs(r - .8f) * 7f); });
        float Px => root ? root.lossyScale.x : 1f;   // 画布单位 → 屏幕像素

        /// 从 pos（屏幕座标）喷出 n 颗粒子
        public void Particles(Vector3 pos, int n, Color c, float speed, float gravity, float size, float life, Sprite sp = null, bool spin = false, Vector2 dir = default, float spread = 360f)
            => StartCoroutine(PartCo(pos, n, c, speed, gravity, size, life, sp ?? Soft, spin, dir, spread));
        IEnumerator PartCo(Vector3 pos, int n, Color c, float speed, float gravity, float size, float life, Sprite sp, bool spin, Vector2 dir, float spread)
        {
            var ps = new List<(RectTransform rt, Image im, Vector2 v, float rot, float l)>();
            float baseAng = dir == default ? 0 : Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++)
            {
                var im = UIKit.Panel("P", _floatLayer, c, false); im.sprite = sp; im.raycastTarget = false;
                var rt = im.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); float sz = size * UnityEngine.Random.Range(.6f, 1.3f); rt.sizeDelta = new Vector2(sz, sz);
                rt.position = pos;
                float ang = (baseAng + UnityEngine.Random.Range(-spread / 2, spread / 2)) * Mathf.Deg2Rad;
                var v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed * UnityEngine.Random.Range(.35f, 1f);
                ps.Add((rt, im, v, UnityEngine.Random.Range(-720f, 720f), life * UnityEngine.Random.Range(.7f, 1.2f)));
            }
            float t = 0, px = Px;
            while (t < life * 1.2f)
            {
                float dt = Time.unscaledDeltaTime; t += dt;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i]; if (!p.rt) continue;
                    p.v.y -= gravity * dt; p.v *= 1 - 1.6f * dt; ps[i] = p;
                    p.rt.position += (Vector3)(p.v * dt * px);
                    if (spin) p.rt.Rotate(0, 0, p.rot * dt);
                    float k = Mathf.Clamp01(t / p.l); var cc = c; cc.a = c.a * (1 - k * k); p.im.color = cc;
                }
                yield return null;
            }
            foreach (var p in ps) if (p.rt) Destroy(p.rt.gameObject);
        }
        /// 一圈光往外扩
        public void RingFx(Vector3 pos, Color c, float from, float to, float life)
            => StartCoroutine(RingCo(pos, c, from, to, life));
        IEnumerator RingCo(Vector3 pos, Color c, float from, float to, float life)
        {
            var im = UIKit.Panel("Ring", _floatLayer, c, false); im.sprite = RingSp; im.raycastTarget = false;
            var rt = im.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.position = pos;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / life)
            {
                float e = 1 - (1 - t) * (1 - t); float s = Mathf.Lerp(from, to, e); rt.sizeDelta = new Vector2(s, s);
                var cc = c; cc.a = c.a * (t < .2f ? t / .2f : 1 - (t - .2f) / .8f); im.color = cc; yield return null;
            }
            Destroy(rt.gameObject);
        }

        // ① 掷骰落地：每颗骰子扬一点灰，画面轻震
        public void DustFx(IList<Vector3> worldPos)
        {
            var cam = Camera.main; if (!cam) return;
            foreach (var w in worldPos) Particles(cam.WorldToScreenPoint(w) + new Vector3(0, -30 * Px, 0), 7, new Color(.62f, .56f, .48f, .55f), 260, -60, 30, .5f);
            Shake(5);
        }
        // ② 放进卡片：卡片金光一闪、喷金粉
        public void PlaceFx(string cardId)
        {
            if (!_cardRects.TryGetValue(cardId, out var card) || !card) return;
            Particles(card.position, 12, new Color(1f, .85f, .45f), 420, 0, 18, .45f);
            StartCoroutine(CardGlow(card));
        }
        IEnumerator CardGlow(RectTransform card)
        {
            var o = card.gameObject.AddComponent<Outline>(); o.effectDistance = new Vector2(7, -7);
            for (float t = 0; t < 1 && card; t += Time.unscaledDeltaTime / .5f) { o.effectColor = new Color(1f, .83f, .42f, 1 - t); yield return null; }
            if (o) Destroy(o);
        }
        // ③ 命中：斩痕 + 停顿 2 帧 + 震屏 + 立绘闪白 + 红色火花
        public void HitFx(bool big)
        {
            var p = _portraitBg.rectTransform.position;
            Burst("slash_03", .855f, big ? 820 : 620, UnityEngine.Random.Range(-40, -10), big ? new Color(1f, .82f, .4f) : new Color(1f, .35f, .25f), .28f, 1.3f, 0f, new Vector2(260, 0));
            Particles(p, big ? 22 : 14, big ? new Color(1f, .8f, .4f) : new Color(1f, .4f, .28f), big ? 900 : 650, 900, 20, .5f);
            StartCoroutine(HitStop(big ? .09f : .05f));
            StartCoroutine(PortraitWhite());
            Shake(big ? 18 : 9);
        }
        IEnumerator HitStop(float sec)
        {
            float ts = Time.timeScale; if (ts < .05f) yield break;
            Time.timeScale = .03f; yield return new WaitForSecondsRealtime(sec);
            if (Time.timeScale < .05f) Time.timeScale = ts;
        }
        IEnumerator PortraitWhite()
        {
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .16f) { _portrait.color = Color.Lerp(new Color(4f, 4f, 4f), Color.white, t); yield return null; }
            _portrait.color = Color.white;
        }
        // ④ 打断：招式卡裂开碎掉，再长回来
        public void BreakFx()
        {
            if (!_intentCard) return;
            var rt = _intentCard.rectTransform; var p = rt.position;
            Particles(p, 18, new Color(.92f, .88f, .8f), 900, 1400, 34, .75f, ShardSp, true);
            Particles(p, 10, new Color(1f, .8f, .4f), 600, 0, 26, .4f);
            Float("打断！", GoldHi, .8f, 72);
            StartCoroutine(BreakCo(rt));
        }
        IEnumerator BreakCo(RectTransform rt)
        {
            var cg = rt.GetComponent<CanvasGroup>(); if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .18f) { rt.localScale = Vector3.one * (1 + .08f * t); cg.alpha = 1 - t; yield return null; }
            yield return new WaitForSecondsRealtime(.35f);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .25f) { rt.localScale = Vector3.one * Mathf.Lerp(.85f, 1f, t); cg.alpha = t; yield return null; }
            rt.localScale = Vector3.one; cg.alpha = 1;
        }
        // ⑤ 没用的骰子变能量：蓝火从骰子飞进能量珠
        public IEnumerator SoulFx(IList<Vector3> worldPos, int soulBefore)
        {
            var cam = Camera.main; if (!cam || worldPos.Count == 0) yield break;
            int k = 0;
            foreach (var w in worldPos)
            {
                int idx = soulBefore + k++; if (idx >= 5) break;
                StartCoroutine(SoulOne(cam.WorldToScreenPoint(w), idx));
                yield return new WaitForSecondsRealtime(.09f);
            }
            yield return new WaitForSecondsRealtime(.5f);
        }
        IEnumerator SoulOne(Vector3 from, int idx)
        {
            Particles(from, 6, new Color(.5f, .9f, 1f, .8f), 200, -120, 26, .4f);
            var im = UIKit.Panel("Soul", _floatLayer, new Color(.55f, .9f, 1f), false); im.sprite = Soft; im.raycastTarget = false;
            var rt = im.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.sizeDelta = new Vector2(64, 64);
            Vector3 to = OrbPos(idx), mid = (from + to) / 2 + new Vector3(UnityEngine.Random.Range(-160f, 160f) * Px, 140 * Px, 0);
            float trail = 0;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .5f)
            {
                float e = t * t; rt.position = Vector3.Lerp(Vector3.Lerp(from, mid, e), Vector3.Lerp(mid, to, e), e);
                trail -= Time.unscaledDeltaTime; if (trail <= 0) { trail = .03f; Particles(rt.position, 1, new Color(.4f, .8f, 1f, .6f), 30, 0, 26, .3f); }
                yield return null;
            }
            Destroy(rt.gameObject);
            if (_orbs != null && idx < _orbs.Length) { OrbOn(idx, true); StartCoroutine(Punch(_orbs[idx].rectTransform)); RingFx(to, new Color(.6f, .9f, 1f), 30, 110, .35f); }
        }
        // ⑥ 挡住：蓝色护盾罩一下 + 火花
        public void ShieldFx()
        {
            var p = _pBar.transform.position + new Vector3(0, 160 * Px, 0);
            RingFx(p, new Color(.55f, .8f, 1f, .9f), 120, 420, .45f);
            Particles(p, 14, new Color(1f, .9f, .55f), 700, 500, 16, .4f);
        }
        // ⑦ 中毒：血条闪绿、毒滴往下掉
        public void PoisonFx(bool foe)
        {
            var bar = (foe ? _eBar : _pBar).transform as RectTransform;
            StartCoroutine(BarFlash(bar.GetComponent<Image>(), new Color(.45f, .95f, .35f)));
            for (int i = 0; i < 6; i++)
                Particles(bar.position + new Vector3(UnityEngine.Random.Range(-150f, 150f) * Px, -10 * Px, 0), 1, new Color(.5f, .95f, .4f), 40, 900, 22, .7f, null, false, Vector2.down, 30);
        }
        IEnumerator BarFlash(Image im, Color c)
        {
            if (!im) yield break; var c0 = im.color;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .5f) { im.color = Color.Lerp(c, c0, t); yield return null; }
            im.color = c0;
        }
        // ⑧ 数字锁打开：金光 + 锁链断开飞散
        public void LockFx()
        {
            var p = _portraitBg.rectTransform.position;
            RingFx(p, new Color(1f, .85f, .45f), 60, 700, .6f);
            Particles(p, 16, new Color(.85f, .78f, .6f), 800, 1200, 44, .8f, LinkSp, true);
            Particles(p, 14, new Color(1f, .9f, .55f), 500, 0, 30, .5f);
            Flash(new Color(1f, .85f, .45f));
        }
    }
}
