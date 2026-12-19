using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    /// 骰子被封锁的特效：（可选）獠牙咬住 → 铁链交叉锁住 + 挂锁；解封时铁链断开掉落。
    /// 特效挂在一个独立物体上，每帧跟着骰子走、一直面向镜头（骰子本身会转，特效不跟着转）。
    public class SealFx : MonoBehaviour
    {
        static readonly Dictionary<DieView, SealFx> _active = new Dictionary<DieView, SealFx>();

        DieView _die;
        SpriteRenderer _chainA, _chainB, _lock, _marks;
        bool _breaking;

        static Sprite S(string n) => UIKit.Fx(n);
        static Camera Cam => Camera.main;

        /// 锁住一颗骰子。bite = true 时先播獠牙咬住（食尸鬼暴食）。
        public static void Seal(DieView d, bool bite)
        {
            if (d == null || _active.ContainsKey(d)) return;
            var go = new GameObject("SealFx");
            var fx = go.AddComponent<SealFx>();
            fx._die = d;
            _active[d] = fx;
            fx.StartCoroutine(fx.Play(bite));
        }

        /// 解封：铁链断开、掉落、消失。
        public static void Release(DieView d)
        {
            if (d != null && _active.TryGetValue(d, out var fx) && fx != null) fx.Break();
        }

        /// 全部解封（新回合开始时）。
        public static void ReleaseAll()
        {
            foreach (var fx in new List<SealFx>(_active.Values)) if (fx != null) fx.Break();
        }

        // —— 位置：骰子上方、往镜头拉近一点，永远面向镜头 ——
        Vector3 Anchor()
        {
            var cam = Cam;
            var p = _die != null ? _die.transform.position : transform.position;
            p += Vector3.up * .55f;
            if (cam) p += (cam.transform.position - p).normalized * .6f;
            return p;
        }
        void LateUpdate()
        {
            if (_die == null && !_breaking) { Destroy(gameObject); return; }
            if (!_breaking) transform.position = Anchor();
            if (Cam) transform.rotation = Quaternion.LookRotation(Cam.transform.forward, Cam.transform.up);
        }
        void OnDestroy()
        {
            if (_die != null && _active.TryGetValue(_die, out var fx) && fx == this) _active.Remove(_die);
        }

        SpriteRenderer Part(string sprite, string name, float scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = S(sprite); sr.sortingOrder = order;
            go.transform.localScale = Vector3.one * scale;
            return sr;
        }

        IEnumerator Play(bool bite)
        {
            transform.position = Anchor();
            if (Cam) transform.rotation = Quaternion.LookRotation(Cam.transform.forward, Cam.transform.up);
            if (bite) yield return Bite();
            yield return Lock();
        }

        // —— 獠牙咬住 ——
        IEnumerator Bite()
        {
            var up = Part("fang_upper", "JawUp", .32f, 30);
            var dn = Part("fang_upper", "JawDown", .32f, 30);
            dn.flipY = true;
            float far = 1.9f, near = .38f;
            up.transform.localPosition = new Vector3(0, far, 0); dn.transform.localPosition = new Vector3(0, -far, 0);

            // 冲进来、咔地合上
            float t = 0;
            while (t < 1) { t += Time.deltaTime / .16f; float e = t * t; up.transform.localPosition = new Vector3(0, Mathf.Lerp(far, near, e), 0); dn.transform.localPosition = new Vector3(0, -Mathf.Lerp(far, near, e), 0); yield return null; }
            Sfx.Instance?.Play("ghoul_eat", 1f);
            var tray = FindAnyObjectByType<DiceTray>(); if (tray) tray.Shake(.12f);
            UIKit.Vibrate();
            for (int i = 0; i < 7; i++) StartCoroutine(Drop());

            // 咬着抖两下
            t = 0;
            while (t < .28f) { t += Time.deltaTime; float j = Mathf.Sin(t * 70) * .03f; up.transform.localPosition = new Vector3(j, near, 0); dn.transform.localPosition = new Vector3(-j, -near, 0); yield return null; }

            // 留下牙印
            _marks = Part("bitemarks", "BiteMarks", .5f, 20);
            _marks.transform.localPosition = new Vector3(0, -.05f, .05f);

            // 退开、淡出
            t = 0;
            while (t < 1)
            {
                t += Time.deltaTime / .22f;
                up.transform.localPosition = new Vector3(0, Mathf.Lerp(near, far, t), 0); dn.transform.localPosition = new Vector3(0, -Mathf.Lerp(near, far, t), 0);
                var c = new Color(1, 1, 1, 1 - t); up.color = c; dn.color = c;
                yield return null;
            }
            Destroy(up.gameObject); Destroy(dn.gameObject);
        }

        IEnumerator Drop()
        {
            var b = Part("blood_drop", "Blood", Random.Range(.12f, .22f), 31);
            var v = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(.8f, 2.4f), 0);
            float t = 0;
            while (t < .5f && b)
            {
                t += Time.deltaTime; v.y -= 9f * Time.deltaTime;
                b.transform.localPosition += v * Time.deltaTime;
                b.color = new Color(1, 1, 1, 1 - t / .5f);
                yield return null;
            }
            if (b) Destroy(b.gameObject);
        }

        // —— 铁链交叉锁住 + 挂锁 ——
        IEnumerator Lock()
        {
            _chainA = Part("chain", "ChainA", .24f, 25);
            _chainB = Part("chain", "ChainB", .24f, 26);
            _chainA.transform.localRotation = Quaternion.Euler(0, 0, 38);
            _chainB.transform.localRotation = Quaternion.Euler(0, 0, -38);
            var dirA = _chainA.transform.localRotation * Vector3.right;
            var dirB = _chainB.transform.localRotation * Vector3.right;

            // 两条铁链从两侧飞进来
            float t = 0;
            while (t < 1)
            {
                t += Time.deltaTime / .2f; float e = 1 - (1 - t) * (1 - t);
                _chainA.transform.localPosition = -dirA * Mathf.Lerp(2.6f, 0, e);
                _chainB.transform.localPosition = dirB * Mathf.Lerp(2.6f, 0, e);
                yield return null;
            }
            Sfx.Instance?.Play("chain_lock", 1f);
            var tray = FindAnyObjectByType<DiceTray>(); if (tray) tray.Shake(.06f);

            // 挂锁从上面扣下来
            _lock = Part("padlock", "Padlock", .2f, 27);
            t = 0;
            while (t < 1)
            {
                t += Time.deltaTime / .14f;
                _lock.transform.localPosition = new Vector3(0, Mathf.Lerp(.7f, -.02f, t), -.01f);
                _lock.transform.localScale = Vector3.one * Mathf.Lerp(.3f, .2f, t);
                yield return null;
            }
            Sfx.Instance?.Play("padlock", 1f);
        }

        /// 点被锁住的骰子时：铁链抖一下。
        public static void Rattle(DieView d)
        {
            if (d != null && _active.TryGetValue(d, out var fx) && fx != null && !fx._breaking) fx.StartCoroutine(fx.RattleCo());
        }
        IEnumerator RattleCo()
        {
            Sfx.Instance?.Play("chain_rattle", .8f);
            float t = 0;
            while (t < .25f && !_breaking) { t += Time.deltaTime; float j = Mathf.Sin(t * 80) * .05f * (1 - t / .25f); if (_lock) _lock.transform.localRotation = Quaternion.Euler(0, 0, j * 300); yield return null; }
            if (_lock) _lock.transform.localRotation = Quaternion.identity;
        }

        // —— 断开 ——
        void Break()
        {
            if (_breaking) return;
            _breaking = true;
            if (_die != null) _active.Remove(_die);
            StopAllCoroutines();
            StartCoroutine(BreakCo());
        }
        IEnumerator BreakCo()
        {
            Sfx.Instance?.Play("chain_break", 1f);
            var parts = new List<(SpriteRenderer sr, Vector3 v, float spin)>();
            void Fly(SpriteRenderer sr, Vector3 v, float spin) { if (sr) parts.Add((sr, v, spin)); }
            if (_chainA) { var half = Split(_chainA); Fly(_chainA, _chainA.transform.localRotation * Vector3.left * 2.2f + Vector3.up, -220); Fly(half, half.transform.localRotation * Vector3.right * 2.2f + Vector3.up, 260); }
            if (_chainB) { var half = Split(_chainB); Fly(_chainB, _chainB.transform.localRotation * Vector3.left * 2.2f + Vector3.up, 240); Fly(half, half.transform.localRotation * Vector3.right * 2.2f + Vector3.up, -200); }
            Fly(_lock, new Vector3(Random.Range(-.6f, .6f), 1.4f, 0), 300);
            Fly(_marks, Vector3.zero, 0);

            float t = 0;
            while (t < .55f)
            {
                t += Time.deltaTime;
                for (int i = 0; i < parts.Count; i++)
                {
                    var (sr, v, spin) = parts[i];
                    if (!sr) continue;
                    v.y -= 7f * Time.deltaTime; parts[i] = (sr, v, spin);
                    sr.transform.localPosition += v * Time.deltaTime;
                    sr.transform.localRotation *= Quaternion.Euler(0, 0, spin * Time.deltaTime);
                    sr.color = new Color(1, 1, 1, 1 - t / .55f);
                }
                yield return null;
            }
            Destroy(gameObject);
        }

        // 一条铁链从中间断成两截：原本那截只留左半，新的一截是右半
        SpriteRenderer Split(SpriteRenderer chain)
        {
            var sp = chain.sprite; if (sp == null) return null;
            var r = sp.rect; var tex = sp.texture;
            var left = Sprite.Create(tex, new Rect(r.x, r.y, r.width / 2, r.height), new Vector2(1f, .5f), sp.pixelsPerUnit);
            var right = Sprite.Create(tex, new Rect(r.x + r.width / 2, r.y, r.width / 2, r.height), new Vector2(0f, .5f), sp.pixelsPerUnit);
            var other = Instantiate(chain, chain.transform.parent);
            chain.sprite = left; other.sprite = right;
            return other;
        }
    }
}
