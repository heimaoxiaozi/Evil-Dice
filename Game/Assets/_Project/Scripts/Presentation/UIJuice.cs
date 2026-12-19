using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DiceCombat
{
    /// 按钮手感：按下去凹一点，放开时溅出几片纸屑。
    public class ButtonPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        Vector3 _base = Vector3.one;
        void Awake() => _base = transform.localScale;
        public void OnPointerDown(PointerEventData e) => transform.localScale = _base * .94f;
        public void OnPointerUp(PointerEventData e)
        {
            transform.localScale = _base;
            var parent = transform.parent; if (parent == null) return;
            var rt = (RectTransform)transform;
            for (int i = 0; i < 4; i++) StartCoroutine(Flake(rt));
        }
        IEnumerator Flake(RectTransform btn)
        {
            var canvas = btn.GetComponentInParent<Canvas>(); if (canvas == null) yield break;
            var img = new GameObject("Flake", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(canvas.transform, false); img.raycastTarget = false;
            img.sprite = UIKit.Circle; img.color = new Color(.45f, .34f, .22f, .8f);   // 木屑色、圆形，不像坏掉的像素
            var r = img.rectTransform; float sz = Random.Range(5f, 9f); r.sizeDelta = new Vector2(sz, sz);
            r.position = btn.position + (Vector3)(Random.insideUnitCircle * 40f);
            var v = new Vector2(Random.Range(-260f, 260f), Random.Range(120f, 360f)); float spin = Random.Range(-400f, 400f);
            float t = 0;
            while (t < .5f)
            {
                t += Time.deltaTime; v.y -= 1100f * Time.deltaTime;
                r.anchoredPosition += v * Time.deltaTime; r.Rotate(0, 0, spin * Time.deltaTime);
                img.color = new Color(.45f, .34f, .22f, .8f * (1 - t / .5f));
                yield return null;
            }
            Destroy(img.gameObject);
        }
    }

    /// 骰盘上方飘着的灰尘（烛光里的微粒），很淡。
    public class DustMotes : MonoBehaviour
    {
        RectTransform _area; Image[] _d; Vector2[] _v;
        public void Init(RectTransform area, int n = 18)
        {
            _area = area; _d = new Image[n]; _v = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var img = new GameObject("Mote", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.transform.SetParent(area, false); img.raycastTarget = false; img.sprite = UIKit.Circle;
                float s = Random.Range(3f, 7f); img.rectTransform.sizeDelta = new Vector2(s, s);
                img.color = new Color(1f, .86f, .6f, Random.Range(.08f, .22f));
                _d[i] = img; Respawn(i, true);
            }
        }
        void Respawn(int i, bool anywhere)
        {
            var size = _area.rect.size;
            _d[i].rectTransform.anchoredPosition = new Vector2(Random.Range(-size.x / 2, size.x / 2), anywhere ? Random.Range(-size.y / 2, size.y / 2) : -size.y / 2);
            _v[i] = new Vector2(Random.Range(-8f, 8f), Random.Range(6f, 18f));
        }
        void Update()
        {
            if (_d == null) return;
            var half = _area.rect.size / 2;
            for (int i = 0; i < _d.Length; i++)
            {
                var r = _d[i].rectTransform;
                r.anchoredPosition += (_v[i] + new Vector2(Mathf.Sin(Time.time * .7f + i) * 6f, 0)) * Time.deltaTime;
                if (r.anchoredPosition.y > half.y || Mathf.Abs(r.anchoredPosition.x) > half.x) Respawn(i, false);
            }
        }
    }
}
