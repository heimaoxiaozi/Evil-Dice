using UnityEngine;

namespace DiceCombat
{
    /// 用代码合成的占位音效（正式版换成录音素材）。
    public class Sfx : MonoBehaviour
    {
        AudioSource _src;
        AudioClip _roll, _land, _hit, _bigHit, _clash, _block, _hurt, _win, _perfect;
        const int Rate = 44100;

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _roll = Noise("roll", .35f, 0.25f, 40f);
            _land = Thump("land", 180, .08f, .4f);
            _hit = Thump("hit", 90, .22f, .8f);
            _bigHit = Thump("bighit", 55, .45f, 1f);
            _clash = Tone("clash", 1400, .18f, .35f, true);
            _block = Tone("block", 520, .12f, .3f, true);
            _hurt = Tone("hurt", 140, .3f, .35f, false);
            _win = Tone("win", 660, .35f, .25f, false);
            _perfect = Tone("perfect", 990, .3f, .25f, false);
        }

        public void Roll() => _src.PlayOneShot(_roll);
        public void Land() => _src.PlayOneShot(_land, .6f);
        public void Hit(bool big) => _src.PlayOneShot(big ? _bigHit : _hit);
        public void Clash() => _src.PlayOneShot(_clash);
        public void Block() => _src.PlayOneShot(_block);
        public void Hurt() => _src.PlayOneShot(_hurt);
        public void Win() => _src.PlayOneShot(_win);
        public void Perfect() => _src.PlayOneShot(_perfect);

        static AudioClip Make(string n, float len, System.Func<float, float> f)
        {
            int count = (int)(Rate * len);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = f(i / (float)Rate);
            var c = AudioClip.Create(n, count, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
        static AudioClip Noise(string n, float len, float vol, float grains) =>
            Make(n, len, t => (Random.value * 2 - 1) * vol * Mathf.Abs(Mathf.Sin(t * grains * Mathf.PI)) * (1 - t / len));
        static AudioClip Thump(string n, float freq, float len, float vol) =>
            Make(n, len, t => Mathf.Sin(2 * Mathf.PI * freq * (1 - t / len * .5f) * t) * vol * Mathf.Exp(-t * 9f / len) + (Random.value - .5f) * .15f * vol * Mathf.Exp(-t * 40f));
        static AudioClip Tone(string n, float freq, float len, float vol, bool metallic) =>
            Make(n, len, t => (Mathf.Sin(2 * Mathf.PI * freq * t) + (metallic ? .6f * Mathf.Sin(2 * Mathf.PI * freq * 2.76f * t) : 0)) * vol * Mathf.Exp(-t * 6f / len));
    }
}
