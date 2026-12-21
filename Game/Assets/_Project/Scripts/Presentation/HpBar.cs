using UnityEngine;
using UnityEngine.UI;

namespace DiceCombat
{
    /// 血条：铁框 + 两端骷髅扣件 + 亮边；掉血时白色拖影慢慢缩回，回血时绿色先亮；
    /// 护甲是一段蓝色接在血后面；（你的血条）25% 以下闪红 + 心跳。
    public class HpBar : MonoBehaviour
    {
        Image _frame, _ghost, _heal, _fill, _shine, _armor;
        Text _label;
        Color _base, _frameCol;
        bool _player;
        float _shown = 1f, _ghostVal = 1f, _ghostHold, _target = 1f, _beat;
        int _hp, _max = 1;

        public static HpBar Build(RectTransform parent, float x0, float y0, float x1, float y1, Color fillCol, bool player, Font font)
        {
            var frame = UIKit.Panel("HpBar", parent, new Color32(0x5A, 0x64, 0x6E, 0xFF), false); UIKit.Anchor(frame.rectTransform, x0, y0, x1, y1);   // 2026-12-21：细铁框（照样本）
            var b = frame.gameObject.AddComponent<HpBar>();
            b._frame = frame; b._frameCol = frame.color; b._base = fillCol; b._player = player;
            // 内框：一圈暗色，再一圈细亮线，像铁框
            var inner = UIKit.Panel("Inner", frame.transform, new Color32(0x0A, 0x0C, 0x0E, 0xFF), false); UIKit.Stretch(inner.rectTransform, 3, 3, 3, 3);
            var slot = UIKit.Panel("Slot", inner.transform, new Color(.06f, .04f, .035f), false); UIKit.Stretch(slot.rectTransform, 3, 3, 3, 3);
            Image Fill(string n, Color c)
            {
                var f = UIKit.Panel(n, slot.transform, c, false); UIKit.Stretch(f.rectTransform);
                f.type = Image.Type.Filled; f.sprite = null; f.fillMethod = Image.FillMethod.Horizontal; f.raycastTarget = false;
                return f;
            }
            b._ghost = Fill("Ghost", new Color(.95f, .9f, .8f));
            b._heal = Fill("Heal", new Color(.55f, 1f, .55f));
            b._fill = Fill("Fill", fillCol);
            b._shine = Fill("Shine", new Color(1f, 1f, 1f, .22f));
            b._shine.rectTransform.anchorMin = new Vector2(0, .62f); b._shine.rectTransform.anchorMax = new Vector2(1, .86f);
            var shade = Fill("Shade", new Color(0, 0, 0, .25f));   // 下半部暗一点，像一管液体
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(1, .3f); shade.fillAmount = 1f; b._shade = shade;
            b._armor = UIKit.Panel("Armor", slot.transform, new Color(.36f, .55f, .82f), false); b._armor.raycastTarget = false;
            b._armor.rectTransform.offsetMin = b._armor.rectTransform.offsetMax = Vector2.zero;
            b._armor.gameObject.SetActive(false);
            // 两端的骷髅扣件
            var sk = DieView.Icon(FaceKind.Skull);
            foreach (var x in new float[0])   // 两端骷髅拿掉（2026-12-21，照样本）
            {
                var cap = UIKit.Panel("Cap", frame.transform, player ? new Color(1f, .82f, .45f) : Color.white, false);
                cap.sprite = sk; cap.preserveAspect = true; cap.raycastTarget = false;
                var rt = cap.rectTransform; rt.anchorMin = new Vector2(x, .5f); rt.anchorMax = new Vector2(x, .5f);
                rt.sizeDelta = new Vector2(86, 86); rt.anchoredPosition = new Vector2(x == 0 ? -6 : 6, 0);
            }
            b._label = UIKit.Label("Num", frame.transform, "", 34, new Color32(0xF1, 0xE4, 0xC8, 0xFF)); UIKit.Stretch(b._label.rectTransform);
            b._label.verticalOverflow = VerticalWrapMode.Overflow; b._label.horizontalOverflow = HorizontalWrapMode.Overflow;
            b._label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f);
            b._label.transform.SetAsLastSibling();
            return b;
        }
        Image _shade;
        bool _init;

        public void Set(int hp, int max, int armor = 0, string suffix = "")
        {
            bool snap = !_init || Mathf.Max(1, max) != _max || (hp >= max && _hp <= 0);   // 新的一场：直接跳到位，不播动画
            _init = true;
            _max = Mathf.Max(1, max);
            float t = Mathf.Clamp01(hp / (float)_max);
            if (snap) { _shown = _ghostVal = _target = t; _heal.fillAmount = 0; }
            else if (t < _target - .0001f) { _ghostVal = Mathf.Max(_ghostVal, _shown); _shown = t; _ghostHold = .6f; }   // 掉血：马上降，白色拖影留着
            else if (t > _target + .0001f) { _heal.fillAmount = t; }                                                  // 回血：绿色先亮，红色再长上去
            _target = t; _hp = hp;
            CjkWrap.Set(_label, $"{Mathf.Max(0, hp)} / {max}" + (armor > 0 ? $"<color=#a9c8f0>　盾 {armor}</color>" : "") + suffix);
            if (armor > 0)
            {
                float a = Mathf.Clamp01(armor / (float)_max), start = Mathf.Min(t, 1f - a);
                var rt = _armor.rectTransform; rt.anchorMin = new Vector2(start, 0); rt.anchorMax = new Vector2(start + a, 1);
                _armor.gameObject.SetActive(true);
            }
            else _armor.gameObject.SetActive(false);
        }

        public bool Danger => _player && _hp > 0 && _hp <= _max * .25f;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_shown < _target) _shown = Mathf.MoveTowards(_shown, _target, dt * .8f);
            if (_ghostHold > 0) _ghostHold -= dt; else _ghostVal = Mathf.MoveTowards(_ghostVal, _shown, dt * .7f);
            if (_ghostVal < _shown) _ghostVal = _shown;
            _fill.fillAmount = _shown; _shine.fillAmount = _shown; _shade.fillAmount = _shown;
            _ghost.fillAmount = _ghostVal;
            if (_heal.fillAmount <= _shown + .001f) _heal.fillAmount = 0;
            if (Danger)
            {
                float p = .5f + .5f * Mathf.Sin(Time.unscaledTime * 7f);
                _fill.color = Color.Lerp(new Color(.75f, .12f, .1f), new Color(1f, .3f, .22f), p);
                _frame.color = Color.Lerp(new Color(.45f, .08f, .06f), new Color(.9f, .2f, .15f), p);
                _beat -= dt;
                if (_beat <= 0) { _beat = 1.1f; Sfx.Instance?.Heartbeat(); }
            }
            else { _fill.color = _base; _frame.color = _frameCol; _beat = 0; }
        }
    }
}
