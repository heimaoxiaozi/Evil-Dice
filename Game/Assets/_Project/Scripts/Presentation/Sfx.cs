using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    /// 音效。优先用 Resources/Sfx 里的录音（来自 D:\GameResources\SoundEffect，CC0），
    /// 找不到某个文件时退回代码合成的占位音。
    public class Sfx : MonoBehaviour
    {
        AudioSource _src;
        readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        const int Rate = 44100;

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            // 名字 → 录音文件（同一类放多个，播放时随机挑一个，听起来不会太重复）
            Load("roll", Noise("roll", .35f, .25f, 40f), "roll_1", "roll_2");
            Load("land", Thump("land", 180, .08f, .4f), "land_1", "land_2", "land_3");
            Load("hit", Thump("hit", 90, .22f, .8f), "hit_1", "hit_2", "hit_3");
            Load("bighit", Thump("bighit", 55, .45f, 1f), "bighit_1");
            Load("clash", Tone("clash", 1400, .18f, .35f, true), "clash_1", "clash_2");
            Load("block", Tone("block", 520, .12f, .3f, true), "block_1", "block_2");
            Load("hurt", Tone("hurt", 140, .3f, .35f, false), "hurt_1", "hurt_2");
            Load("win", Tone("win", 660, .35f, .25f, false));
            Load("perfect", Tone("perfect", 990, .3f, .25f, false));
            // 敌人
            Load("ghoul_attack", null, "ghoul_attack_1", "ghoul_attack_2");
            Load("ghoul_eat", null, "ghoul_eat_1", "ghoul_eat_2");
            Load("ghoul_hurt", null, "ghoul_hurt_1", "ghoul_hurt_2");
            Load("ghoul_die", null, "ghoul_die_1");
            Load("ghoul_roar", null, "ghoul_roar_1");
            Load("exec_attack", null, "exec_attack_1", "exec_attack_2");
            Load("exec_hurt", null, "exec_hurt_1");
            Load("exec_die", null, "exec_die_1");
            Load("exec_roar", null, "exec_roar_1");
        }

        void Load(string key, AudioClip fallback, params string[] files)
        {
            var list = new List<AudioClip>();
            foreach (var f in files) { var c = Resources.Load<AudioClip>("Sfx/" + f); if (c != null) list.Add(c); }
            if (list.Count == 0 && fallback != null) list.Add(fallback);
            _clips[key] = list.ToArray();
        }

        public void Play(string key, float vol = 1f)
        {
            if (!_clips.TryGetValue(key, out var arr) || arr.Length == 0) return;
            _src.pitch = 1f;
            _src.PlayOneShot(arr[Random.Range(0, arr.Length)], vol);
        }

        public void Roll() => Play("roll", .7f);
        public void Land() => Play("land", .6f);
        public void Hit(bool big) => Play(big ? "bighit" : "hit");
        public void Clash() => Play("clash");
        public void Block() => Play("block");
        public void Hurt() => Play("hurt");
        public void Win() => Play("win");
        public void Perfect() => Play("perfect");

        /// 敌人的声音：id 是 EnemyDefinition.id（ghoul / exec），what 是 attack / hurt / die / eat / roar。
        public void Enemy(string id, string what, float vol = 1f) => Play($"{id}_{what}", vol);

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
