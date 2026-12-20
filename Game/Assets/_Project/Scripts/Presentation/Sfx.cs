using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    /// 音效。优先用 Resources/Sfx 里的录音（来自 D:\GameResources\SoundEffect，CC0），
    /// 找不到某个文件时退回代码合成的占位音。
    public class Sfx : MonoBehaviour
    {
        public static Sfx Instance { get; private set; }
        AudioSource _src;
        readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        const int Rate = 44100;

        void Awake()
        {
            Instance = this;
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            // 名字 → 录音文件（同一类放多个，播放时随机挑一个，听起来不会太重复）
            Load("roll", Noise("roll", .35f, .25f, 40f), "roll_1", "roll_2", "roll_3");        // 一把骰子丢出去（Kenney Casino）
            Load("roll1", Noise("roll1", .25f, .2f, 40f), "roll1_1", "roll1_2", "roll1_3");   // 单颗骰子
            Load("land", Thump("land", 180, .08f, .4f), "land_1", "land_2", "land_3");
            LoadPref("hit", Thump("hit", 90, .22f, .8f), new[] { "hit_4", "hit_5", "hit_6" }, "hit_1", "hit_2", "hit_3");   // 攻击：刀砍进肉，三种轮流（Pixabay），没有就用 Kenney
            LoadPref("bighit", Thump("bighit", 55, .45f, 1f), new[] { "bighit_4" }, "bighit_1", "bighit_2", "bighit_3");   // 重击：暗黑重击（Pixabay）
            Load("clash", Tone("clash", 1400, .18f, .35f, true), "clash_1", "clash_2", "clash_3");
            Load("block", Tone("block", 520, .12f, .3f, true), "block_1", "block_2", "block_3");
            LoadPref("smash", Thump("smash", 70, .3f, .9f), new[] { "smash_4", "smash_5", "smash_6" }, "smash_1", "smash_2", "smash_3");   // 砸骰：骨头碎裂（Pixabay），没有就用碎石声（Kenney）
            Load("kill", null, "kill_1");                                                     // 击杀：恐怖重击（Pixabay）
            Load("bell", Tone("bell", 220, .8f, .3f, true), "bell_1");                       // 先手揭晓：低沉钟声
            Load("click", null, "click_1", "click_2");                                        // 木牌按钮
            Load("page", null, "page_1", "page_2");                                           // 翻开弹窗
            LoadPref("hurt", Tone("hurt", 140, .3f, .35f, false), new[] { "hurt_3", "hurt_4" }, "hurt_1", "hurt_2");   // 你受伤：男声痛哼（Pixabay）
            LoadPref("skull", null, new[] { "skull_1" }, "hurt_1", "hurt_2");   // 掷到骷髅头：骨头裂开（Pixabay）
            // 封锁：铁链缠上 / 挂锁扣上 / 铁链断开 / 点被锁的骰子（Pixabay，没有就用格挡、拼招声）
            LoadPref("chain_lock", null, new[] { "chain_lock_1" }, "block_1", "block_2");
            LoadPref("padlock", null, new[] { "padlock_1" }, "click_1");
            LoadPref("chain_break", null, new[] { "chain_break_1" }, "clash_1", "clash_2");
            LoadPref("chain_rattle", null, new[] { "chain_rattle_1" }, "block_3");
            Load("win", Tone("win", 660, .35f, .25f, false));
            Load("perfect", Tone("perfect", 990, .3f, .25f, false), "perfect_1");
            // 敌人
            LoadPref("ghoul_attack", null, new[] { "ghoul_attack_3", "ghoul_attack_4" }, "ghoul_attack_1", "ghoul_attack_2");
            LoadPref("ghoul_eat", null, new[] { "ghoul_eat_3", "ghoul_eat_4" }, "ghoul_eat_1", "ghoul_eat_2");
            LoadPref("ghoul_hurt", null, new[] { "ghoul_hurt_3", "ghoul_hurt_4" }, "ghoul_hurt_1", "ghoul_hurt_2");   // 食尸鬼受伤：丧尸痛叫（Pixabay）
            LoadPref("ghoul_die", null, new[] { "ghoul_die_2" }, "ghoul_die_1");
            // 第三到第六层的怪（Pixabay，打包时下载）
            foreach (var id in new[] { "witch", "corpse", "knight", "gambler" })
                foreach (var w in new[] { "roar", "attack", "hurt", "die", "eat" })
                    Load($"{id}_{w}", null, $"{id}_{w}_1");
            LoadPref("ghoul_roar", null, new[] { "ghoul_roar_2", "ghoul_roar_3" }, "ghoul_roar_1");
            LoadPref("exec_attack", null, new[] { "exec_attack_4", "exec_attack_5" }, "exec_attack_1", "exec_attack_2", "exec_attack_3");
            LoadPref("exec_hurt", null, new[] { "exec_hurt_2", "exec_hurt_3" }, "exec_hurt_1");   // 刽子手受伤：男声痛哼（Pixabay）
            LoadPref("exec_die", null, new[] { "exec_die_2" }, "exec_die_1");
            LoadPref("exec_roar", null, new[] { "exec_roar_2" }, "exec_roar_1");
        }

        /// 先找 primary（通常是 Pixabay 的，没推上 GitHub），一个都没有才用 others。
        void LoadPref(string key, AudioClip fallback, string[] primary, params string[] others)
        {
            Load(key, null, primary);
            if (_clips[key].Length == 0) Load(key, fallback, others);
        }

        // —— 背景环境音（地牢风声 + 滴水，循环）——
        AudioSource _amb1, _amb2;
        public void StartAmbience()
        {
            if (_amb1 != null) return;
            var a = Resources.Load<AudioClip>("Sfx/ambience_dungeon");
            var b = Resources.Load<AudioClip>("Sfx/ambience_drip");
            if (a != null) { _amb1 = gameObject.AddComponent<AudioSource>(); _amb1.clip = a; _amb1.loop = true; _amb1.volume = .45f; _amb1.Play(); }
            if (b != null) { _amb2 = gameObject.AddComponent<AudioSource>(); _amb2.clip = b; _amb2.loop = true; _amb2.volume = .3f; _amb2.Play(); }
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

        public void Roll(int count = 3) => Play(count <= 1 ? "roll1" : "roll", .8f);
        public void Smash() => Play("smash");
        public void Bell() => Play("bell", .7f);
        public void Click() => Play("click", .5f);
        public void Page() => Play("page", .6f);
        public void Land() => Play("land", .6f);
        public void Hit(bool big) => Play(big ? "bighit" : "hit");
        public void Clash() => Play("clash");
        public void Block() => Play("block");
        public void Hurt() => Play("hurt");
        public void Skull() => Play("skull");
        public void Win() => Play("win");
        public void Perfect() => Play("perfect");
        // 低血心跳：咚-咚（程序合成，不用外部音档）
        AudioClip _heart;
        public void Heartbeat()
        {
            if (_heart == null) _heart = Make("heartbeat", .55f, t =>
            {
                float a = t < .2f ? Mathf.Sin(2 * Mathf.PI * 55f * t) * Mathf.Exp(-t * 28f) : 0;
                float t2 = t - .22f; float b = t2 > 0 ? Mathf.Sin(2 * Mathf.PI * 48f * t2) * Mathf.Exp(-t2 * 22f) * .8f : 0;
                return (a + b) * .9f;
            });
            _src.PlayOneShot(_heart, .7f);
        }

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
