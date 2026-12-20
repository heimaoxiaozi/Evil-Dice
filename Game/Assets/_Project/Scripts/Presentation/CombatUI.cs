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
        public const float TopFrac = 0.30f, BottomFrac = 0.30f;   // 上下面板占屏幕的比例，中间留给 3D 骰盘

        // 精致化配色（5 色）：深黑底、羊皮黄、警示红、友方绿、文字白金；外加木色按钮
        static readonly Color Bg = new Color32(0x1A, 0x17, 0x14, 0xFF);
        static readonly Color Parch = new Color32(0xDC, 0xCB, 0xAA, 0xFF);
        static readonly Color Blood = new Color32(0x8E, 0x2A, 0x25, 0xFF);     // 警示红（血条、出招）
        static readonly Color Green = new Color32(0x4D, 0x8B, 0x61, 0xFF);
        static readonly Color Txt = new Color32(0xE1, 0xD6, 0xC1, 0xFF);
        static readonly Color Muted = new Color32(0x7F, 0x75, 0x63, 0xFF);
        static readonly Color Btn = new Color32(0x3A, 0x2C, 0x1E, 0xFF);       // 深木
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
        public Action onRules, onPortrait, onStatus;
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

            // —— 上：敌人 ——
            var top = UIKit.Panel("Top", root, Bg, false).rectTransform; UIKit.Anchor(top, 0, 1 - TopFrac, 1, 1);
            // 最上面一条：恶魔庄家（小）+ 他说的话 + 第几幕
            var dealerTex = Resources.Load<Texture2D>("Portraits/gambler");
            var dealer = UIKit.Panel("Dealer", top, Color.white, false); dealer.raycastTarget = false; dealer.preserveAspect = true;
            if (dealerTex != null) dealer.sprite = Sprite.Create(dealerTex, new Rect(0, 0, dealerTex.width, dealerTex.height), new Vector2(.5f, .5f), 100);
            UIKit.Anchor(dealer.rectTransform, .01f, .855f, .12f, 1f);
            _dealer = UIKit.Label("DealerLine", top, "", 32, new Color32(0xC9, 0xA4, 0x6A, 0xFF), TextAnchor.MiddleLeft); UIKit.Anchor(_dealer.rectTransform, .12f, .86f, .62f, .99f);
            _dealer.fontStyle = FontStyle.Italic;
            _eFloor = UIKit.Label("Floor", top, "", 30, Muted, TextAnchor.MiddleRight); UIKit.Anchor(_eFloor.rectTransform, .6f, .86f, .845f, .99f);
            // 右边一栏：名字、血条、意图泡泡
            _eName = UIKit.Label("Name", top, "", L1, Txt, TextAnchor.MiddleLeft); UIKit.Anchor(_eName.rectTransform, .46f, .73f, .97f, .85f);
            var rules = UIKit.MakeButton("Rules", top, "?", null, Btn, Parch, () => onRules?.Invoke()); UIKit.Anchor((RectTransform)rules.transform, .855f, .845f, .95f, .975f);
            rules.GetComponentInChildren<Text>().fontSize = 48; rules.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            Stretch0(rules.GetComponentInChildren<Text>().rectTransform);
            _eBar = HpBar.Build(top, .5f, .625f, .93f, .715f, new Color32(0x9E, 0x2B, 0x25, 0xFF), false, UIKit.Font);
            _eArmor = UIKit.Label("Armor", top, "", 28, new Color(.62f, .74f, .9f), TextAnchor.MiddleLeft); UIKit.Anchor(_eArmor.rectTransform, .46f, .56f, .6f, .62f);
            _chips = UIKit.Label("Chips", top, "", 32, new Color(.9f, .74f, .36f), TextAnchor.MiddleRight); UIKit.Anchor(_chips.rectTransform, .46f, .555f, .97f, .62f);
            _chips.raycastTarget = true;   // 点一下看护符和筹码用法
            var cbtn = _chips.gameObject.AddComponent<Button>(); cbtn.transition = Selectable.Transition.None;
            cbtn.onClick.AddListener(() => onStatus?.Invoke());

            // 立绘在左，意图卡在右（羊皮纸：大字招式 + 小字算式）
            _portraitBg = UIKit.InkPanel("PortraitBg", top, new Color(.23f, .18f, .13f, 1f)); UIKit.Anchor(_portraitBg.rectTransform, .03f, .06f, .43f, .85f);   // 打手：大立绘
            _portrait = UIKit.Panel("Portrait", _portraitBg.transform, new Color(1, 1, 1, 0), false); UIKit.Stretch(_portrait.rectTransform, 12, 0, 12, 12);
            _portrait.preserveAspect = true;
            _portraitHolder = UIKit.Label("Holder", _portraitBg.transform, "", L3, Muted); UIKit.Stretch(_portraitHolder.rectTransform);
            UIKit.Frame(_portraitBg.transform, Color.white, 10f, 1.1f);
            _portraitBg.raycastTarget = true;   // 点立绘 → 看招式表
            var pbtn = _portraitBg.gameObject.AddComponent<Button>(); pbtn.transition = Selectable.Transition.None;
            pbtn.onClick.AddListener(() => onPortrait?.Invoke());
            _trait = UIKit.Label("Trait", top, "", 24, Muted); UIKit.Anchor(_trait.rectTransform, .03f, .0f, .43f, .06f);

            var intentCard = UIKit.Panel("IntentCard", top, Parch, false);
            var cardRt = intentCard.rectTransform; UIKit.Anchor(cardRt, .46f, .07f, .97f, .54f);
            intentCard.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .8f);
            _intentHead = UIKit.Label("IntentHead", cardRt, "", 64, new Color(.48f, .1f, .08f), TextAnchor.MiddleLeft); UIKit.Anchor(_intentHead.rectTransform, .08f, .55f, .94f, .92f);
            _intent = UIKit.Label("Intent", cardRt, "", 36, new Color(.3f, .22f, .14f), TextAnchor.UpperLeft); UIKit.Anchor(_intent.rectTransform, .08f, .08f, .94f, .53f);
            _intent.lineSpacing = 1.15f;
            _intent.verticalOverflow = VerticalWrapMode.Overflow;   // 不用 Best Fit：中文字体 + Best Fit 会让字体贴图无限重建（网页版爆栈）
            _next = UIKit.Label("Next", top, "", 24, Muted); UIKit.Anchor(_next.rectTransform, .46f, .0f, .97f, .06f);

            // —— 下：你 ——
            var bot = UIKit.Panel("Bottom", root, Bg, false).rectTransform; UIKit.Anchor(bot, 0, 0, 1, BottomFrac);
            _preview = UIKit.Label("Preview", bot, "", 44, Parch); UIKit.Anchor(_preview.rectTransform, .05f, .87f, .95f, .985f);
            _preview.horizontalOverflow = HorizontalWrapMode.Overflow; _preview.verticalOverflow = VerticalWrapMode.Truncate;   // 一行，不会往上压到骰盘
            _pBar = HpBar.Build(bot, .07f, .77f, .93f, .85f, Green, true, UIKit.Font);
            _hint = UIKit.Label("Hint", bot, "", L3, new Color(.78f, .71f, .58f), TextAnchor.MiddleCenter); UIKit.Anchor(_hint.rectTransform, .03f, .485f, .97f, .565f);
            _hint.horizontalOverflow = HorizontalWrapMode.Overflow; _hint.verticalOverflow = VerticalWrapMode.Overflow;   // 提示只有一行，不会压到血条和按钮
            _buttons = UIKit.Rect("Buttons", bot); UIKit.Anchor(_buttons, .05f, .27f, .95f, .47f);
            var hl = _buttons.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 24; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childControlHeight = true;
            _core = UIKit.Label("Core", bot, "", L3, Muted, TextAnchor.MiddleLeft); UIKit.Anchor(_core.rectTransform, .04f, .03f, .96f, .17f);
            _cards = UIKit.Rect("Cards", bot); UIKit.Anchor(_cards, .03f, .15f, .97f, .265f);   // 装备的招式牌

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
            var cardImg = UIKit.InkPanel("Card", _modal, new Color(.2f, .155f, .115f)); cardImg.raycastTarget = true;
            var card = cardImg.rectTransform; UIKit.Anchor(card, .05f, .12f, .95f, .88f);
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
        public void SetDealer(string s) { if (_dealer) CjkWrap.Set(_dealer, string.IsNullOrEmpty(s) ? "" : $"庄家：「{s}」"); }
        // —— 招式牌：装备的招式一排；这回合用得上的亮起来 ——
        RectTransform _cards;
        public Action<string> onCard;
        public void SetMoveCards(IList<(string id, string name, string tag, Color col, bool lit)> cards)
        {
            if (_cards == null) return;
            for (int i = _cards.childCount - 1; i >= 0; i--) Destroy(_cards.GetChild(i).gameObject);
            int n = Mathf.Max(cards.Count, 1);
            float w = 1f / Mathf.Max(n, 4);
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; string id = c.id;
                var bg = c.lit ? c.col : Color.Lerp(c.col, Bg, .6f);
                var b = UIKit.MakeButton("Card", _cards, c.name, c.tag, bg, c.lit ? Parch : Muted, () => onCard?.Invoke(id));
                var rt = (RectTransform)b.transform; rt.anchorMin = new Vector2(i * w + .005f, 0); rt.anchorMax = new Vector2((i + 1) * w - .005f, 1); rt.offsetMin = rt.offsetMax = Vector2.zero;
                var tl = b.GetComponentInChildren<Text>();
                tl.fontSize = 30; tl.alignment = TextAnchor.MiddleCenter; tl.horizontalOverflow = HorizontalWrapMode.Overflow; tl.verticalOverflow = VerticalWrapMode.Overflow;
                tl.lineSpacing = .9f;
                CjkWrap.Set(tl, string.IsNullOrEmpty(c.tag) ? $"<b>{c.name}</b>" : $"<b>{c.name}</b>\n<size=20>{c.tag}</size>");
                if (c.lit) b.gameObject.AddComponent<Outline>().effectColor = new Color(1f, .82f, .4f, .9f);
            }
        }
        public void SetHint(string s) => CjkWrap.Set(_hint, s);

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
            _hint.enabled = !full;
            _report = UIKit.Rect("Report", _hint.transform.parent);
            UIKit.Anchor(_report, .05f, full ? .485f : .57f, .95f, .765f);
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
        public void SetLog(string s)
        {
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
            rt.anchorMin = new Vector2(.06f, BottomFrac + .01f); rt.anchorMax = new Vector2(.94f, BottomFrac + .01f + h);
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
                var btn = UIKit.MakeButton("Btn", _buttons, b.text, b.sub, b.primary && b.text == "出招" ? Blood : Btn, Txt, b.act);
                var lab = btn.GetComponentInChildren<Text>(); lab.fontSize = L2;
                _btnPool.Add(btn);
            }
        }

        // —— 弹窗 ——
        bool _dismissable; Button _closeX;
        public void SetDismissable(bool on) { _dismissable = on; _closeX.gameObject.SetActive(on); }
        public void Modal(string title, string body, params (string text, string sub, Action act)[] choices)
        {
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
            var title = UIKit.Label("Title", _home, "恶魔赌局", 128, gold); UIKit.Anchor(title.rectTransform, .03f, .905f, .97f, .985f);
            title.gameObject.AddComponent<Outline>().effectColor = new Color(.35f, .05f, .03f, .9f);
            var en = UIKit.Label("En", _home, "E V I L   D I C E", 34, Muted); UIKit.Anchor(en.rectTransform, .05f, .882f, .95f, .91f);
            var quote = UIKit.Label("Quote", bot, "「坐下吧，该你了」", 44, new Color32(0xC9, 0xA4, 0x6A, 0xFF)); UIKit.Anchor(quote.rectTransform, .05f, .74f, .95f, .97f);
            var sit = UIKit.MakeButton("Sit", bot, "坐下", contSub, Blood, Parch, onCont ?? onNew); UIKit.Anchor((RectTransform)sit.transform, .16f, .34f, .84f, .7f);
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
            var t = UIKit.Label("Float", _floatLayer, $"<b>{text}</b>", size, c);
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
    }
}
