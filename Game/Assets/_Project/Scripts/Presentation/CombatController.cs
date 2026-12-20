using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 战斗流程：意图 → 掷骰 → 留骰重掷 → 分盾和招式 → 出招结算 → 下一回合；战后换骰、刻面。
    public class CombatController : MonoBehaviour
    {
        // —— 旁白（Darkest Dungeon 式，一句一句随机挑）——
        static readonly string[] NarrRoll = { "骨头在桌上滚动，像是在挣扎……", "命运从指缝间落下。", "骰子在石板上低语。", "掷出去的，收不回来。" };
        static readonly string[] NarrReroll = { "再赌一次，代价自负。", "贪心，是另一种勇气。" };
        static readonly string[] NarrClash = { "铁与骨相撞，火星四溅！", "两股力量在黑暗中咬合。" };
        static readonly string[] NarrBig = { "一击，干净利落。", "它的骨头裂开了！", "这一下，连墓窖都在颤抖。" };
        static readonly string[] NarrHurt = { "血，渗进了石缝。", "痛楚让人清醒。", "再挨几下，就要倒下了。" };
        static readonly string[] NarrLow = { "呼吸越来越重……", "死亡在耳边数着骰点。" };
        static readonly string[] NarrPerfect = { "分毫不差的格挡！", "它的攻击撞上了一堵墙。" };
        static readonly string[] NarrKill = { "那东西不再动了。", "墓窖又安静了一些。" };
        static readonly string[] NarrFirstMe = { "你比它快了一步。", "先下手为强。" };
        static readonly string[] NarrFirstFoe = { "它抢先了……", "黑暗中，它先动了。" };
        static readonly string[] NarrSmash = { "骨头碎裂的声音。", "砸碎它的命运！" };
        static string Pick(string[] a) => a[Random.Range(0, a.Length)];

        enum Phase { Intro, Intent, Busy, Keep, Assign, Result }

        public CombatBootstrap boot;
        public DiceTray tray;
        public CombatUI ui;
        public Sfx sfx;

        // 一局（run）的状态
        int _hp = 30, _maxHp = 30, _enemyIdx;
        DieDefinition _core;
        readonly List<DieDefinition> _pub = new List<DieDefinition>();
        List<DieDefinition> _pubSnap;   // 开打前的普通骰：诅咒、腐臭只在这一场有效，打完换回来
        int _curses;                    // 尸巫这一场诅咒了几面（最多 3）
        bool _cheatPending;
        int _chips;                     // 筹码：打赢得，商店和事件用
        readonly List<string> _charms = new List<string>();   // 护符（最多 3 个）
        readonly List<string> _moves = new List<string>();    // 装备的招式（不含斩击、格挡、聚魔这三个基本招式）
        int _slots = Moves.StartSlots;                        // 招式槽：开局 2 格，打赢每个 Boss 多 1 格
        readonly List<string> _spellsOn = new List<string>(); // 这回合要放的法术
        readonly Dictionary<string, List<(int die, Sym sym)>> _place = new Dictionary<string, List<(int die, Sym sym)>>();   // 招式卡 → 放进去的骰子
        readonly HashSet<int> _frozen = new HashSet<int>();   // 冰锥冻住的敌人骰子
        Plan _chosen;
        bool _tuned, _tuning;           // 这回合用过筹码改点了吗 / 正在选要改的骰子
        int _streak; bool _jokerNext;
        bool _dazeNext;                 // 震慑：你的大骰掷到最大面，他下回合先手骰 -3
        int _revives;
        int _poison; bool _dragNext;    // 中毒（剩几回合）、拖下水（下回合锁一颗普通骰）
        int _poisonDmg = 2; string _poisonName = "中毒";
        int _dragCount = 1, _shuffleNext, _spellTax, _spellTaxNext;
        bool _noRerollNext, _noReroll, _threatNext;
        readonly List<EnemyDefinition> _plan = new List<EnemyDefinition>();   // 这一局的 20 场
        static readonly string[] ActNames = { "墓窖", "沼泽", "血祭坛", "王座" };
        static readonly int[] ActTheme = { 0, 2, 4, 5 };   // 每一幕用哪个地板颜色
        int Act => _enemyIdx / 5;
        int Pos => _enemyIdx % 5;   // 0～2 普通、3 精英、4 Boss                   // 恶魔的交易：这一局复活过几次（最多 2 次，20 / 40 筹码）   // 连胜：连两回合招式打中 → 下回合你的骰第一次掷当 Joker
        const int TuneCost = 5;
        readonly List<CombatModel.Result.Row> _notes = new List<CombatModel.Result.Row>();   // 这回合发生的事（先手骰、骷髅、暴食……），显示成纸条
        readonly HashSet<string> _tips = new HashSet<string>();   // 教学弹窗：每种只弹一次

        void Note(string icon, string text, string num = "", CombatModel.Result.Kind kind = CombatModel.Result.Kind.Note)
        {
            _notes.Add(new CombatModel.Result.Row { icon = icon, text = text, num = num, kind = kind });
            ui.ShowNotes(_notes);
        }
        /// 教学：第一场才弹，每种只弹一次，按「知道了」关
        void Tip(string key, string title, string body)
        {
            if (!Tutorial || _tips.Contains(key) || ui.ModalOpen) return;
            _tips.Add(key);
            ui.Modal(title, body, ("知道了", null, () => ui.CloseModal()));
        }
        readonly List<int> _events = new List<int>();   // 这一局还没碰过的事件（打乱顺序）             // 恶魔赌徒出千：下回合把你一颗骰子翻成最小

        // 每一层的地板颜色：他的地盘、你的地盘
        static readonly (Color foe, Color mine)[] Themes =
        {
            (new Color(.5f, .24f, .21f), new Color(.64f, .49f, .34f)),   // 墓窖
            (new Color(.42f, .4f, .42f), new Color(.6f, .5f, .38f)),     // 刑场
            (new Color(.26f, .38f, .26f), new Color(.5f, .52f, .38f)),   // 沼泽
            (new Color(.34f, .35f, .37f), new Color(.52f, .5f, .46f)),   // 地牢
            (new Color(.5f, .12f, .12f), new Color(.6f, .38f, .32f)),    // 血祭坛
            (new Color(.62f, .5f, .2f), new Color(.24f, .2f, .17f)),     // 王座：金与黑
        };

        // 一场 / 一回合的状态
        CombatModel _m;
        Phase _phase;
        int _rerolls;
        readonly HashSet<int> _sel = new HashSet<int>(), _block = new HashSet<int>(), _sealed = new HashSet<int>();
        readonly Dictionary<int, int> _smash = new Dictionary<int, int>();   // 你的骰子 → 砸掉的敌人骰子
        bool _enemyRolled;
        static DieDefinition D6(DieLook look)
        {
            var d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = "先手骰"; d.look = look; d.faces = Face.Numbers(1, 2, 3, 4, 5, 6);
            return d;
        }
        bool Tutorial => _enemyIdx == 0 && _m != null && _m.turn <= 2;

        public void Begin()
        {
            AudioListener.volume = SoundOn ? 1f : 0f;
            _core = boot.coreDie.Clone();
            _pub.Clear(); _pub.Add(boot.publicDie.Clone()); _pub.Add(boot.publicDie.Clone());
            if (!boot.enemies.Any(x => x.id == "witch")) boot.enemies.AddRange(EnemyDice.ExtraFloors());   // 第三到第六层
            if (!boot.specialDice.Any(x => x.displayName == "双子骰")) boot.specialDice.AddRange(SpecialDice.Extra());   // 新的 8 种特殊骰
            ui.onStatus = ShowCharms;
            ui.onCard = OnCard;
            BuildPlan(null);
            _events.Clear(); _events.AddRange(Enumerable.Range(0, 6).OrderBy(_ => Random.value));
            ui.SetChips(_chips);
            // ?test=shop / ?test=event 直接看商店、事件
            string u0 = Application.absoluteURL ?? "";
            if (u0.Contains("test=shop")) { _chips = 100; ui.SetChips(_chips); StartFight(0); ui.CloseModal(); Shop(() => StartFight(1)); return; }
            if (u0.Contains("test=event")) { _chips = 30; ui.SetChips(_chips); StartFight(0); ui.CloseModal(); NextEvent(() => StartFight(1)); return; }
            ui.onRules = ShowRules;
            ui.onPortrait = ShowEnemySheet;
            ui.SetPlayer(_hp, _maxHp);
            ShowCore();
            // 测试用：网址加 ?test=boss 直接打第二层 Boss（你的骰先升到 d8）；?test=d12 你的骰直接是 d12
            string url = Application.absoluteURL ?? "";
            // ?test=floor3 … ?test=floor6 直接打第几层（你的骰按那时候大概的大小）
            // ?test=floor1 … ?test=floor20 直接打第几场（你的骰按那时候大概的大小）；?test=boss 第一个 Boss
            int tf = 0;
            for (int k = 20; k >= 1; k--) if (url.Contains("test=floor" + k)) { tf = k; break; }
            if (url.Contains("test=boss")) tf = 5;
            if (tf > 0 || url.Contains("test=d12"))
            {
                if (tf == 0) tf = 5;
                int a = (tf - 1) / 5;
                int to = url.Contains("test=d12") ? 12 : tf == 1 ? 6 : new[] { 8, 10, 12, 12 }[a];
                for (int v = _core.faces.Count + 1; v <= to; v++) _core.faces.Add(Face.Num(v));
                // 测试：直接装好几个招式（含法术），魔力先给 10
                _moves.Clear(); _moves.AddRange(new[] { "enchant", "dual", "riposte", "fire", "curse" }); _slots = 5;
                ShowCore(); StartFight(Mathf.Min(tf - 1, _plan.Count - 1)); _m.mana = 10;
                return;
            }
            ShowHome();
        }

        // —— 首页：骰盘上三颗骰子一直掷，每次都翻成 6 6 6 ——
        Coroutine _homeLoop;
        bool _camSaved; Rect _camRect; Vector3 _camPos; Quaternion _camRot;
        readonly List<DieView> _homeDice = new List<DieView>();
        const string SoundKey = "evildice_sound";
        static bool SoundOn => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        void ShowHome()
        {
            var sv = RunSave.Load();
            string sub = sv == null ? null : $"第 {sv.idx / 5 + 1} 幕 · {ActNames[Mathf.Clamp(sv.idx / 5, 0, 3)]} {sv.idx % 5 + 1}/5";
            System.Action cont = null;
            if (sv != null) cont = () => { sfx?.Click(); LeaveHome(); Restore(sv); };
            ui.ShowHome(sub, cont, () =>
            {
                sfx?.Click();
                if (sv == null) { LeaveHome(); IntroPage1(); return; }
                ui.Modal("开始新的一局？", "上一局的存档会删掉，没办法再接着打。",
                    ("确定，重新开始", null, () => { RunSave.Clear(); ui.CloseModal(); LeaveHome(); IntroPage1(); }),
                    ("取消", null, () => ui.CloseModal()));
            }, () => { sfx?.Click(); ShowRules(); },
            () => SoundOn ? "音效：开" : "音效：关",
            () => { PlayerPrefs.SetInt(SoundKey, SoundOn ? 0 : 1); PlayerPrefs.Save(); AudioListener.volume = SoundOn ? 1f : 0f; sfx?.Click(); });
            var th = Themes[0]; tray.SetTheme(th.foe, th.mine);
            // 镜头：放低、斜着看过去，只照桌子那一段
            var cam = Camera.main;
            if (cam != null && !_camSaved) { _camRect = cam.rect; _camPos = cam.transform.position; _camRot = cam.transform.rotation; _camSaved = true; }
            if (cam != null)
            {
                cam.rect = new Rect(0, CombatUI.HomeTableY0, 1, CombatUI.HomeTableY1 - CombatUI.HomeTableY0);
                cam.transform.SetPositionAndRotation(new Vector3(0, 12.7f, -9.4f), Quaternion.Euler(55f, 0, 0));
            }
            tray.Clear(); _homeDice.Clear();   // 用一般的骰子（排成一排、没有「你」的名牌）
            foreach (var look in new[] { DieLook.Core, DieLook.Blood, DieLook.Rot })
                { var hd = tray.Add(D6(look), false, boot.Mat(look)); hd.showSym = false; hd.Refresh(); _homeDice.Add(hd); }   // 首页不分谁的骰子：不画光圈
            _homeLoop = StartCoroutine(HomeLoop());
        }
        IEnumerator HomeLoop()
        {
            yield return new WaitForSeconds(.4f);
            while (true)
            {
                foreach (var d in _homeDice) if (d) d.ClearOverride();
                yield return tray.Throw(_homeDice, null);
                yield return new WaitForSeconds(.7f);
                foreach (var d in _homeDice) if (d) d.SetOverride(Face.Num(6));   // 恶魔出千：全部变成 6
                sfx?.Bell(); ui.HomeEyesFlash();
                yield return new WaitForSeconds(3.5f);
            }
        }
        void LeaveHome()
        {
            if (_homeLoop != null) StopCoroutine(_homeLoop);
            _homeLoop = null;
            tray.Clear(); _homeDice.Clear();
            ui.HideHome();
            var cam = Camera.main;
            if (cam != null && _camSaved) { cam.rect = _camRect; cam.transform.SetPositionAndRotation(_camPos, _camRot); }
        }

        // —— 开场说明：分页，一页只讲一件事 ——
        static List<Face> F(params int[] v) => Face.Numbers(v);
        void IntroPage1()
        {
            ui.Modal("骰子战斗 · 1/3　点数 + 符号", "你每回合掷 3 颗骰子。每一面有<b>点数</b>和<b>符号</b>：\n<color=#e8605a><b>攻</b></color> 打人　<color=#6fa2e0><b>防</b></color> 挡伤害　<color=#b48ae8><b>魔</b></color> 存魔力\n符号决定这颗骰子做什么，点数决定多强（攻、防骰再 +2，魔骰再 +1）。");
            ui.AddModalFaceRow(_core.faces, DieLook.Core, "<b>你的骰</b>（金边那颗）：一直跟着你，打赢会变强、能刻面。", 58f, 1, true);
            ui.AddModalFaceRow(_pub[0].faces, DieLook.Wood, "<b>普通骰</b> × 2：1防 2魔 3攻 4防 5魔 6攻，可以换成特殊骰。", 58f, 2, true);
            ui.AddModalChoice("下一页", null, IntroPage2);
        }
        void IntroPage2()
        {
            ui.Modal("骰子战斗 · 2/3　招式", "掷完可以挑不满意的骰子重掷（最多 2 次）。然后从几个<b>出招方案</b>里挑一个：\n\n<b>基本招式</b>（一直都有）\n·\u00A0斩击：攻骰点数加起来打他\n·\u00A0格挡：防骰点数加起来当盾\n·\u00A0聚魔：魔骰点数存成魔力（放法术用）\n\n<b>装备的招式</b>：放在招式槽里（开局 2 格，打赢 Boss 多 1 格），例如附魔斩（1 攻 + 1 魔：真伤）、双刃、圣盾、火球……精英、Boss、黑市都拿得到。\n\n<b>通用加成</b>：对子那两颗 ×2；顺子每颗 +2；三颗一样 ×1.5。");
            ui.AddModalChoice("下一页", null, IntroPage3);
        }
        void IntroPage3()
        {
            ui.Modal("骰子战斗 · 3/3　先手", "每回合双方先掷一颗<b>先手骰</b>，赢的人选：<b>抢攻</b>（先出手，第一下 +2）或<b>观望</b>（让对方先掷，看清再出招）。他也会掷骰，掷出什么就出什么招。\n\n出发前先挑一颗特殊骰、一个招式。");
            ui.AddModalChoice("开始", null, () =>
                PickSpecialDie("出发前", "三颗里挑一颗特殊骰带进墓窖，换掉一颗普通骰：", () => PickMove("出发前：第一个招式", 3, () => StartFight(0)), 3));
        }

        // —— 一场 ——
        void StartFight(int i)
        {
            _enemyIdx = i;
            var e = _plan[i];
            Save();   // 每一场开打前自动存档（关掉游戏下次从这一场开始）
            _poison = 0; _dragNext = false; _dragCount = 1; _shuffleNext = 0; _spellTax = _spellTaxNext = 0; _noRerollNext = _noReroll = false; _threatNext = false;
            // 背景音乐已拿掉（2026-12-20）
            _m = new CombatModel(_hp, _maxHp, e);
            _m.charms = new HashSet<string>(_charms); _m.coreSides = _core.faces.Count;
            _streak = 0; _jokerNext = false;
            _pubSnap = _pub.Select(p => p.Clone()).ToList();
            _curses = 0; _cheatPending = false;
            var th = Themes[ActTheme[Mathf.Clamp(i / 5, 0, 3)]];
            tray.SetTheme(th.foe, th.mine);
            string extra = "";
            if (e.id == "corpse")   // 腐臭：一颗普通骰变成腐骨骰（这一场）
            {
                int w = _pub.FindIndex(p => p.look == DieLook.Wood); if (w < 0) w = _pub.Count - 1;
                var rot = ScriptableObject.CreateInstance<DieDefinition>();
                rot.displayName = "腐骨骰"; rot.look = DieLook.Rot; rot.description = "腐臭：这一场变成 1 1 2 2 3 3";
                rot.faces = Face.Numbers(1, 1, 2, 2, 3, 3);
                string was = _pub[w].displayName;
                _pub[w] = rot; ShowCore();
                extra = $"\n\n<color=#c0d080><b>腐臭</b></color>：你的{was}烂掉了，这一场变成腐骨骰（1 1 2 2 3 3）。";
            }
            ui.SetEnemy(e, _m.enemyHp, _m.enemyArmor);
            ui.SetLog(""); ui.SetPreview(""); ui.HideReport();
            tray.Clear();
            _phase = Phase.Intro;
            ui.SetDealer(DealerIntro(e));
            RefreshCards(null);
            SheetModal(e, $"{e.floorName}：{e.displayName}", extra, "战斗", () => { ui.CloseModal(); sfx.Enemy(EnemyDice.SoundId(e), "roar"); NextTurn(); });
        }

        void NextTurn()
        {
            _m.turn++;
            SealFx.ReleaseAll();   // 上回合锁住的骰子：铁链断开
            _sel.Clear(); _block.Clear(); _sealed.Clear(); _smash.Clear(); _rerolls = 0;
            _m.rolled = null; _enemyRolled = false;
            tray.Clear();
            _phase = Phase.Busy;
            ui.SetLog(""); ui.SetPreview(""); ui.SetButtons(); ui.HideReport(); _notes.Clear(); _tuned = false; _tuning = false;
            _spellsOn.Clear(); _frozen.Clear(); _chosen = null; _place.Clear();
            _noReroll = _noRerollNext; _noRerollNext = false;
            _spellTax = _spellTaxNext; _spellTaxNext = 0;
            // 恶魔赌徒第二阶段：每回合翻一张规则牌
            _m.rule = _m.phase2 && _m.enemy.id == "gambler" ? Random.Range(1, 4) : 0;
            PlanGen.RuleAtk = _m.rule == 1 ? 3 : 0; PlanGen.RuleDefMul = _m.rule == 2 ? 2 : 1;
            if (_m.rule > 0) Note("牌", "规则牌 · " + FoeBook.RuleNames[_m.rule]);
            if (_m.minions > 0) Note("鼠", $"小尸鼠 × {_m.minions}：每只每回合咬你 2，你每一下会先打死一只");
            if (_poison > 0)   // 中毒：每回合开始扣 2 血
            {
                _poison--; _m.hp -= _poisonDmg; _hp = _m.hp;
                ui.Float($"{_poisonName} -{_poisonDmg}", new Color(.6f, 1f, .4f), .27f, 70); sfx.Hurt();
                Note("毒", $"{_poisonName}：扣 {_poisonDmg} 血（还剩 {_poison} 回合）", $"-{_poisonDmg}", CombatModel.Result.Kind.Take);
                RefreshTop();
                if (_m.hp <= 0) { Lose(); return; }
            }
            StartCoroutine(Initiative());
        }

        // —— 先手骰：双方各掷一颗，大的先出手（平手算你）——
        IEnumerator Initiative()
        {
            var e = _m.enemy;
            if (_m.enemyStunned)
            {
                _m.playerFirst = true; _m.playerRush = false; _m.enemyRush = false;
                RefreshTop();
                ui.SetHint("他倒在地上：这回合他不会出手。");
                ui.SetButtons(("掷骰", null, true, Roll));
                _phase = Phase.Intent;
                yield break;
            }
            ui.SetIntent("掷先手骰……");
            var mine = tray.AddTemp(D6(_core.look), true, false, boot.Mat(_core.look));
            var foe = tray.AddTemp(D6(EnemyDice.Look(e)), false, true, boot.Mat(EnemyDice.Look(e)));
            bool done = false;
            yield return tray.Throw(new List<DieView> { mine, foe }, () => done = true);
            while (!done) yield return null;
            int myBonus = (_m.seeNext ? 3 : 0) + (_charms.Contains("seer") ? 2 : 0); _m.seeNext = false;
            int daze = _dazeNext ? 3 : 0; _dazeNext = false;
            int scared = _threatNext ? 3 : 0; _threatNext = false; myBonus -= scared;
            int pv = mine.TopFace.value + myBonus, ev = foe.TopFace.value + EnemyDice.InitBonus(e) - daze;
            bool iWon = pv >= ev;   // 平手算你
            _m.playerRush = false; _m.enemyRush = false;
            string detail = $"先手骰：你 {mine.TopFace.value}{(myBonus > 0 ? "+" + myBonus : myBonus < 0 ? myBonus.ToString() + "（威吓）" : "")} 对 他 {foe.TopFace.value}{(EnemyDice.InitBonus(e) > 0 ? "+" + EnemyDice.InitBonus(e) : "")}{(daze > 0 ? "-3（震慑）" : "")}";
            ui.Float(iWon ? "你赢了先手骰" : "他赢了先手骰", iWon ? new Color(.95f, .85f, .55f) : new Color(1f, .45f, .35f), .52f, 72);
            ui.Narrate(Pick(iWon ? NarrFirstMe : NarrFirstFoe));
            sfx.Bell();
            yield return new WaitForSeconds(.9f);
            tray.ClearTemps();
            Note("先", detail);

            // 赢的人选：抢攻（先出手，伤害 +2）还是观望（让对方先掷，看清再出招）
            if (iWon)
            {
                RefreshTop();
                ui.SetIntent("你赢了先手骰", "抢攻还是观望？");
                ui.SetHint("你赢了先手骰：选抢攻还是观望。");
                Tip("choose", "赢了先手骰：你来选", "<b>抢攻</b>：你先出手，第一下伤害 <b>+2</b>。伤害先打出去，打死或击倒他，他这回合就出不了手；打出 <b>10 以上</b>还能<b>打断</b>他的技能。但你看不到他要出什么招。\n\n<b>观望</b>：让他先掷。你看清楚他的招式，再决定要多挡还是多打。");
                int pick = 0;
                _phase = Phase.Intent;
                ui.SetButtons(("抢攻", "先出手 · 伤害 +2", true, () => pick = 1), ("观望", "让他先掷，看清再出招", false, () => pick = 2));
                while (pick == 0) yield return null;
                ui.SetButtons();
                _m.playerFirst = pick == 1;
                _m.playerRush = pick == 1;
                Note(pick == 1 ? "抢" : "望", pick == 1 ? "你抢攻：这回合伤害 +2" : "你观望：让他先掷");
            }
            else
            {
                bool rush = EnemyDice.Rushes(e, _m.enemyHp);
                _m.playerFirst = !rush;
                _m.enemyRush = rush;
                Note(rush ? "抢" : "望", rush ? $"{e.displayName}抢攻：他先掷，伤害 +2" : $"{e.displayName}观望：你先出招");
            }

            if (!_m.playerFirst)
            {
                yield return EnemyRoll();
                ui.SetHint(_m.enemyRush ? "他抢攻：看清他的骰子，再掷骰。" : "你观望：看清他的骰子，再掷骰。");
                Tip("second", "你是后手", "他先掷，招式已经摆在上面了。\n\n后手的好处：你看得到他要出什么招，可以选防多一点的方案、用诅咒或封印压他，或用冰锥冻住他一颗骰子。");
            }
            else
            {
                RefreshTop();
                ui.SetHint(_m.playerRush ? "你抢攻：他还没掷骰，先出招。" : "他观望：你先出招，看不到他的招。");
            }
            _phase = Phase.Intent;
            ui.SetButtons(("掷骰", null, true, Roll));
        }

        // —— 敌人掷骰 ——
        IEnumerator EnemyRoll()
        {
            var e = _m.enemy;
            var look = EnemyDice.Look(e);
            var list = new List<DieView>();
            for (int i = 0; i < EnemyDice.Count(e, _m.enemyHp); i++) list.Add(tray.AddFoe(EnemyDice.MakeDie(e), boot.Mat(look)));
            ui.SetIntent($"{e.displayName}在掷骰……");
            bool done = false;
            yield return tray.Throw(list, () => done = true);
            while (!done) yield return null;
            _enemyRolled = true;
            RecalcEnemy();
            RefreshTop();
            var it = _m.Current;
            if (it.kind == IntentKind.Attack && it.rank >= 1) sfx.Enemy(EnemyDice.SoundId(e), "roar", .6f);
        }

        List<int> EnemyVals(bool skipSmashed = true) => tray.Foes.Where(f => !skipSmashed || (!_smash.ContainsValue(f.index) && !_frozen.Contains(f.index))).Select(f => f.TopFace.value).ToList();
        List<Face> EnemyFaces() => tray.Foes.Where(f => f && !_smash.ContainsValue(f.index) && !_frozen.Contains(f.index)).Select(f => f.TopFace).ToList();
        void RecalcEnemy()
        {
            if (!_enemyRolled) return;
            var it = EnemyDice.Decide(_m.enemy, EnemyFaces(), _m.FoeContext());
            if (_m.enemyRush && it.kind == IntentKind.Attack && it.hitList != null) { it.hitList[0] += CombatModel.RushBonus; it.head = (it.head ?? "") + "（抢攻 +2）"; }
            else if (_m.enemyRush && it.kind == IntentKind.Attack)   // 抢攻 +2
            {
                it.damage += CombatModel.RushBonus;
                if (it.head != null) it.head = it.head.Replace($"攻 {it.damage - CombatModel.RushBonus}", $"攻 {it.damage}");
                string f = it.formula ?? ""; int k = f.LastIndexOf("= ");
                it.formula = k >= 0 ? f.Substring(0, k) + $"+ {CombatModel.RushBonus}（抢攻）= {it.damage}" : $"{f} + {CombatModel.RushBonus}（抢攻）= {it.damage}";
            }
            _m.rolled = it;
        }

        void RefreshTop()
        {
            ui.SetEnemy(_m.enemy, _m.enemyHp, _m.enemyArmor);
            ui.SetPlayer(_m.hp, _m.maxHp); ui.SetMana(_m.mana);
            var tags = new List<string>();
            if (_m.carryShield > 0) tags.Add($"<color=#8fb8ec>护盾 {_m.carryShield}</color>");
            if (_poison > 0) tags.Add($"<color=#9ed06a>{_poisonName} {_poison}</color>");
            if (_sealed.Count > 0) tags.Add($"<color=#aaaaaa>锁骰 {_sealed.Count}</color>");
            if (_noReroll) tags.Add("<color=#d0a060>不能重掷</color>");
            if (_spellTax > 0) tags.Add($"<color=#d07070>法术 +{_spellTax}</color>");
            ui.SetPlayerStatus(string.Join("　", tags));
            string order = _m.playerFirst ? "你先手" : "他先手";
            if (_m.enemyStunned) ui.SetIntent("倒地", "他这回合不能行动");
            else if (!_enemyRolled) ui.SetIntent(order, "他还没掷骰");
            else
            {
                var vals = tray.Foes.Select(f => _smash.ContainsValue(f.index) ? "<color=#7a6a55>✕</color>" : _frozen.Contains(f.index) ? $"<color=#9cd4ff>冰{f.TopFace.Text}</color>" : $"<color={Face.SymColor(f.TopFace.Symbol)}>{f.TopFace.Text}</color>");
                var it = _m.Current;
                string detail = !string.IsNullOrEmpty(it.formula) ? it.formula : it.head != null ? "" : CombatModel.IntentText(it);
                ui.SetIntent(CombatModel.IntentHead(it), $"{order} · 掷出 {string.Join(" ", vals)}\n{detail}");
            }
            ui.SetNext(_m.seeNext ? "窥视：下回合先手骰 +3" : "");
        }

        // —— 掷骰 ——
        void Roll()
        {
            _phase = Phase.Busy; ui.SetButtons(); ui.SetHint("");
            var all = new List<DieView> { tray.Add(_core, true, boot.Mat(_core.look)) };
            foreach (var p in _pub) all.Add(tray.Add(p, false, boot.Mat(p.look)));
            if (_m.extraNextTurn) { all.Add(tray.Add(boot.publicDie, false, boot.Mat(DieLook.Wood))); _m.extraNextTurn = false; }
            foreach (var d in all) d.onClick = OnDieClicked;
            ui.Narrate(Pick(NarrRoll));
            StartCoroutine(tray.Throw(all, () => StartCoroutine(AfterThrow(all, true))));
        }

        IEnumerator AfterThrow(List<DieView> thrown, bool first)
        {
            var msg = new List<string>();
            // 爆：多一颗骰子（最多 4 颗）
            if (tray.Dice.Count < 4 && thrown.Any(d => d.TopFace.kind == FaceKind.Boom))
            {
                var extra = tray.Add(boot.publicDie, false, boot.Mat(DieLook.Wood)); extra.onClick = OnDieClicked;
                Note("爆", "爆：多掷一颗！");
                bool done = false; yield return tray.Throw(new List<DieView> { extra }, () => done = true);
                while (!done) yield return null;
                thrown.Add(extra);
            }
            // 骷髅自伤
            int sk = thrown.Count(d => d.TopFace.kind == FaceKind.Skull);
            if (sk > 0) { _m.hp -= 2 * sk; Note("骷", "掷到骷髅：自伤", $"-{2 * sk}", CombatModel.Result.Kind.Take); ui.Float($"-{2 * sk}", new Color(1f, .4f, .35f), .36f); sfx.Skull(); }
            if (thrown.Any(d => d.TopFace.kind == FaceKind.Eye)) { _m.seeNext = true; Note("窥", "窥视：下回合先手骰 +3"); }
            if (thrown.Any(d => d.TopFace.kind == FaceKind.Thorn)) Note("棘", "荆棘：他打你会被反伤 3");

            if (first && _jokerNext && tray.Dice.Count > 0)   // 连胜奖励：你的骰这次当 Joker
            {
                _jokerNext = false;
                tray.Dice[0].SetOverride(Face.Of(FaceKind.Wild));
                ui.Float("连胜！Joker", new Color(1f, .85f, .4f), .5f, 64);
                Note("连", "连胜：你的骰当 Joker（别重掷它）");
            }
            if (!first && _rerolls == 1 && _charms.Contains("lead"))   // 灌铅：第一次重掷后，点数最小那颗 +1
            {
                DieView low = null;
                foreach (var d in tray.Dice) { var f = d.TopFace; if (f.IsNumber && (low == null || f.value < low.TopFace.value)) low = d; }
                if (low != null) { int v = low.TopFace.value; low.SetOverride(Face.Num(v + 1, low.TopFace.Symbol)); Note("铅", $"灌铅：{v} → {v + 1}"); }
            }
            if (first)
            {
                // 完美格挡：你的骰 +1
                if (_m.perfectNext)
                {
                    _m.perfectNext = false;
                    var c = tray.Dice[0]; var f = c.TopFace;
                    if (f.IsNumber && f.value < 6)
                    {
                        int target = _core.faces.FindIndex(x => x.IsNumber && x.value == f.value + 1);
                        if (target >= 0) { tray.ShowFace(c, target); Note("盾", "完美格挡：你的骰 +1"); ui.Float("+1", new Color(1f, .85f, .4f), .5f); }
                    }
                }
                // 出千：上回合恶魔赌徒出千，把你点数最大的那颗翻成最小
                if (_cheatPending)
                {
                    _cheatPending = false;
                    DieView best = null; int bv = int.MinValue;
                    foreach (var d in thrown) { var f = d.TopFace; if (f.IsNumber && f.value > bv) { bv = f.value; best = d; } }
                    if (best != null)
                    {
                        int lo = -1, lv = int.MaxValue;
                        for (int k = 0; k < best.def.faces.Count; k++) { var f = best.def.faces[k]; if (f.IsNumber && f.value < lv) { lv = f.value; lo = k; } }
                        if (lo >= 0 && lv < bv)
                        {
                            yield return new WaitForSeconds(.3f);
                            tray.ShowFace(best, lo); best.Refresh();
                            sfx.Play("padlock", .6f);
                            ui.Float("出千！", new Color(1f, .8f, .3f), .5f, 70);
                            Note("千", $"出千：你的{best.def.displayName} {bv} 被翻成 {lv}", "", CombatModel.Result.Kind.Take);
                        }
                    }
                }
                // 暴食：第 2、4 回合封印一颗普通骰
                bool glut = _m.enemy.trait == EnemyTrait.Gluttony && (_m.turn == 2 || _m.turn == 4) && !_m.enemyStunned;
                bool drag = _dragNext; _dragNext = false;   // 水鬼：拖下水
                if (glut || drag)
                {
                    var cand = Enumerable.Range(1, tray.Dice.Count - 1).OrderBy(_ => Random.value).ToList();
                    int nLock = glut ? 1 : Mathf.Min(_dragCount, cand.Count); _dragCount = 1;
                    foreach (var si in cand.Take(nLock))
                    {
                        _sealed.Add(si); tray.Dice[si].sealedDie = true; tray.Dice[si].Refresh();
                        SealFx.Seal(tray.Dice[si], bite: glut);   // 獠牙咬住 → 铁链锁住（咬声在特效里播）
                        Note("锁", (glut ? $"暴食：咬住你的{tray.Dice[si].def.displayName}" : $"拖下水：你的{tray.Dice[si].def.displayName}被拖住") + "（点它、花一次重掷可以解开）", "", CombatModel.Result.Kind.Take);
                    }
                    yield return new WaitForSeconds(.9f);
                }
            }
            RefreshTop();
            if (_m.hp <= 0) { Lose(); yield break; }

            if (first && _shuffleNext > 0)   // 发牌人洗牌：重掷你点数最大的几颗
            {
                var big = tray.Dice.Where(d => d.TopFace.IsNumber).OrderByDescending(d => d.TopFace.value).Take(_shuffleNext).ToList();
                _shuffleNext = 0;
                if (big.Count > 0)
                {
                    ui.Float("洗牌！", new Color(1f, .8f, .3f), .5f, 70);
                    Note("洗", $"洗牌：他重掷了你的 {string.Join("、", big.Select(d => d.TopFace.Text))}", "", CombatModel.Result.Kind.Take);
                    bool sd = false; yield return tray.Throw(big, () => sd = true);
                    while (!sd) yield return null;
                }
            }
            int maxR = _noReroll ? 0 : 2;
            if (_noReroll && first) Note("祷", "祷告：这回合不能重掷", "", CombatModel.Result.Kind.Take);
            if (_rerolls >= maxR) { ToAssign(""); yield break; }
            _phase = Phase.Keep;
            UpdatePreview();
            ui.HideReport();   // 战报收起来，别挡骰子
            ui.SetHint("点骰子 → 点招式卡放进去。也可以选骰子重掷。");
            if (first) Tip("cards", "把骰子放进招式卡", "<b>先点一颗骰子，再点一张招式卡</b>，骰子就放进卡上符号对得上的格子（Joker 哪一格都能放）。格子放满，卡就会发动。\n\n没放进卡的骰子自动当<b>基本招式</b>：攻 → 斩击、防 → 格挡、魔 → 聚魔。\n\n不满意？选几颗按<b>重掷</b>（第 1 次免费，第 2 次掉 2 血）。懒得想就按<b>自动</b>。\n法术卡点一下就是要放／不放，花魔力。");
            LiveButtons();
        }

        void Reroll()
        {
            if (_sel.Count == 0) { ui.SetHint("先点选要重掷的骰子。"); return; }
            if (_rerolls == 1 && !_charms.Contains("lucky")) { _m.hp -= 2; ui.Float("-2", new Color(1f, .4f, .35f), .36f); }
            if (_m.enemy.id == "knight" && _m.enemyHp > 0)   // 嗜血：你每重掷一次，他回 4 血
            {
                _m.enemyHp = Mathf.Min(_m.enemy.maxHp, _m.enemyHp + 4);
                ui.Float("嗜血 +4", new Color(.9f, .3f, .3f), .84f, 60);
                ui.SetLog("<b>嗜血</b>：你重掷，堕落骑士回了 4 血");
                RefreshTop();
            }
            _rerolls++;
            var list = _sel.Select(i => tray.Dice[i]).ToList();
            foreach (var i in _sel) Unplace(i);
            foreach (var d in list) d.ClearOverride();
            foreach (var d in list) d.selected = false;
            _sel.Clear();
            foreach (var d in tray.Dice) d.Refresh();
            _phase = Phase.Busy; ui.SetButtons();
            ui.Narrate(Pick(NarrReroll));
            StartCoroutine(tray.Throw(list, () => StartCoroutine(AfterThrow(list, false))));
        }

        void ToAssign(string pre)
        {
            _phase = Phase.Assign;
            foreach (var d in tray.Dice) { d.selected = false; d.Refresh(); }
            _sel.Clear();
            StartCoroutine(tray.Arrange());
            UpdatePreview();
            ui.HideReport();
            ui.SetHint("点骰子 → 点招式卡放进去，好了就按「出招」。");
            LiveButtons();
        }

        void AssignButtons() => LiveButtons();
        void LiveButtons()
        {
            var b = new List<(string, string, bool, System.Action)> { ("自动", "最好的放法", false, AutoPlace) };
            if (_phase == Phase.Keep) b.Add(("重掷", _rerolls == 0 || _charms.Contains("lucky") ? "选中的 · 免费" : "选中的 · 掉 2 血", false, Reroll));
            else if (!_tuned && _chips >= TuneCost) b.Add(("改点", $"{TuneCost} 筹码 · ±1", false, StartTune));
            b.Add(("出招", null, true, Go));
            ui.SetButtons(b.ToArray());
        }

        // —— 骰子装进招式卡 ——
        bool Live => _phase == Phase.Keep || _phase == Phase.Assign;
        string PlacedIn(int die) { foreach (var kv in _place) if (kv.Value.Any(x => x.die == die)) return kv.Key; return null; }
        void Unplace(int die) { foreach (var kv in _place) kv.Value.RemoveAll(x => x.die == die); }
        List<(string id, List<(int die, Sym sym)> dice)> Choice() => _place.Where(kv => kv.Value.Count > 0).Select(kv => (kv.Key, kv.Value.ToList())).ToList();
        Plan CurrentPlan() => PlanGen.FromChoice(Faces(), Unusable(), Choice(), _moves, PlanCtx());
        static readonly Dictionary<string, string> CardShort = new Dictionary<string, string>
        {
            ["dual"] = "两下，各 +2", ["stab"] = "穿甲 · 要 5 点以上", ["triple"] = "第三下 ×2", ["execute"] = "合计 12+：×1.5 击倒",
            ["riposte"] = "盾 + 他打你就反击", ["wall"] = "盾，一半留到下回合", ["enchant"] = "攻+魔，穿甲", ["holy"] = "盾 + 回血", ["trinity"] = "三样各 ×1.5",
        };
        static Color KindCol(MoveKind k) => k switch { MoveKind.Atk => new Color(.5f, .17f, .13f), MoveKind.Def => new Color(.18f, .28f, .46f), MoveKind.Link => new Color(.4f, .25f, .12f), MoveKind.Spell => new Color(.33f, .19f, .47f), _ => new Color(.28f, .26f, .23f) };

        void AutoPlace()
        {
            if (!Live) return;
            var best = MakePlans().FirstOrDefault();
            _place.Clear();
            if (best != null) foreach (var (id, dice) in best.choice) _place[id] = dice.ToList();
            foreach (var d in tray.Dice) d.selected = false;
            _sel.Clear();
            sfx.Click();
            UpdatePreview();
        }

        void Go()
        {
            if (!Live) return;
            _chosen = CurrentPlan();
            foreach (var d in tray.Dice) { d.selected = false; d.dimmed = false; d.Refresh(); }
            _sel.Clear();
            StartCoroutine(Fight());
        }

        void OnCard(string id)
        {
            if (ui.ModalOpen) return;
            if (!Live || _m == null) { ShowCard(id); return; }
            if (string.IsNullOrEmpty(id)) { ShowCard(id); return; }
            if (id == "basic")
            {
                if (_sel.Count == 0) { ui.Modal("基本招式", "没放进招式卡的骰子会自动用：\n<color=#e8605a>攻</color> → 斩击（加起来打）\n<color=#6fa2e0>防</color> → 格挡（加起来当盾）\n<color=#b48ae8>魔</color> → 聚魔（存成魔力）\n\n先点骰子再点这张，就是把骰子从招式卡拿回来。", ("知道了", null, () => ui.CloseModal())); ui.SetDismissable(true); return; }
                foreach (var i in _sel) { Unplace(i); tray.Dice[i].selected = false; }
                _sel.Clear(); UpdatePreview(); return;
            }
            var m = Moves.Get(id); if (m == null) return;
            if (m.kind == MoveKind.Passive) { ShowCard(id); return; }
            if (m.kind == MoveKind.Spell) { ToggleSpell(id); return; }
            if (!_place.TryGetValue(id, out var list)) _place[id] = list = new List<(int die, Sym sym)>();
            if (_sel.Count == 0)
            {
                if (list.Count > 0) { list.Clear(); sfx.Click(); UpdatePreview(); }
                else ShowCard(id);
                return;
            }
            var faces = Faces();
            string fail = null;
            foreach (var i in _sel.OrderBy(x => x).ToList())
            {
                var f = faces[i];
                bool wild = f.kind == FaceKind.Wild;
                if (!f.IsNumber && !wild) { fail = $"「{f.Label}」不能放进招式卡"; continue; }
                Unplace(i);
                var taken = list.Select(x => x.sym).ToList();
                Sym slot = Sym.None;
                foreach (var sy in m.slots)
                {
                    if (taken.Remove(sy)) continue;          // 这格已经有骰子
                    if (wild || sy == f.Symbol) { slot = sy; break; }
                }
                if (slot == Sym.None) { fail = wild ? $"{m.name}的格子满了" : $"{m.name}没有空的「{Face.SymName(f.Symbol)}」格"; continue; }
                list.Add((i, slot));
                _sel.Remove(i); tray.Dice[i].selected = false;
            }
            if (fail != null) { ui.SetHint(fail); sfx.Play("padlock", .3f); }
            else { ui.SetHint("好了就按「出招」。点卡上的骰子（或再点这张卡）可以拿回来。"); sfx.Click(); }
            UpdatePreview();
        }

        void ToggleSpell(string id)
        {
            var m = Moves.Get(id);
            if (id == "pact")
            {
                if (_m.hp <= 6) { ui.SetHint("血太少，不能血祭。"); return; }
                _m.hp -= 5; _m.mana = Mathf.Min(Moves.ManaCap, _m.mana + 8); sfx.Hurt(); RefreshTop();
                ui.Float("血祭 +8 魔力", new Color(.75f, .55f, .95f), .36f, 56);
                UpdatePreview(); return;
            }
            if (_m.rule == 3) { ui.SetHint("空桌：这回合不能用法术。"); return; }
            bool on = _spellsOn.Contains(id);
            if (on) { _spellsOn.Remove(id); if (id == "ice") Freeze(-1); sfx.Click(); UpdatePreview(); return; }
            if (_m.mana - SpellCost() < Cost(id)) { ui.SetHint($"魔力不够：{m.name}要 {Cost(id)}。"); return; }
            if (id == "ice")
            {
                if (!_enemyRolled || _m.enemyStunned) { ui.SetHint("冰锥要等他掷完骰子才能用。"); return; }
                PickFreeze(); return;
            }
            _spellsOn.Add(id); sfx.Play("padlock", .4f);
            ui.SetHint($"{m.name}：出招时放（{Cost(id)} 魔力）。再点一次取消。");
            UpdatePreview();
        }

        PlanGen.Ctx PlanCtx()
        {
            var it = _m.Current;
            bool acts = !_m.enemyStunned && !_spellsOn.Contains("seal");
            int inc = _enemyRolled && acts && it.kind == IntentKind.Attack ? (it.hitList != null ? it.hitList.Sum() : _m.TotalIncoming(it)) : 0;
            if (!_enemyRolled && acts) inc = 6;   // 你先手：还不知道他出什么，大概估一下
            if (_spellsOn.Contains("curse")) inc = Mathf.Max(0, inc - 4);
            return new PlanGen.Ctx { enemyHp = _m.enemyHp, enemyArmor = _m.enemyArmor + (_enemyRolled && acts ? it.shield : 0), incoming = inc, mana = _m.mana, enemyActs = acts };
        }
        List<Plan> MakePlans() => PlanGen.Make(Faces(), Unusable(), _moves, PlanCtx());
        int Cost(string id) => (Moves.Get(id)?.cost ?? 0) + (id == "pact" ? 0 : _spellTax);
        int SpellCost() => _spellsOn.Sum(Cost);

        /// 出招：列出几个方案 + 你装备的法术
        void ShowPlans()
        {
            if (_phase != Phase.Assign) return;
            var faces = Faces();
            var plans = MakePlans();
            string dice = string.Join("　", faces.Select((f, i) => _sealed.Contains(i) ? "<color=#777777>锁</color>" : $"<color={Face.SymColor(f.Symbol)}>{f.Text}</color>"));
            var it = _m.Current;
            string foe = _m.enemyStunned ? "他倒地，这回合不能行动" : _enemyRolled ? $"他：{CombatModel.IntentHead(it)}" : "他还没掷骰（你先手）";
            ui.Modal("出招", $"你的骰：{dice}\n{foe}　·　魔力 <color=#b48ae8>{_m.mana - SpellCost()}</color>/{Moves.ManaCap}");
            foreach (var p in plans)
            {
                float fat = _m.FatigueMul(p);
                string sub = p.Sub + (p.notes.Count > 0 ? "\n" + string.Join(" · ", p.notes) : "") + (fat < 1f ? $"\n<color=#ff9a5c>恶魔看穿 {CombatModel.FatigueLabel(fat)}</color>" : "");
                var pick = p;
                ui.AddModalChoice(p.Title, sub, () => { ui.CloseModal(); _chosen = pick; StartCoroutine(Fight()); });
            }
            foreach (var id in _moves.Where(Moves.IsSpell))
            {
                var m = Moves.Get(id);
                if (id == "pact")
                {
                    ui.AddModalChoice("法术 · 血祭", $"扣 5 血，马上得 8 魔力（现在血 {_m.hp}）", () =>
                    {
                        if (_m.hp <= 6) { ui.SetHint("血太少，不能血祭。"); return; }
                        _m.hp -= 5; _m.mana = Mathf.Min(Moves.ManaCap, _m.mana + 8); sfx.Hurt(); RefreshTop(); ShowPlans();
                    });
                    continue;
                }
                bool on = _spellsOn.Contains(id);
                bool afford = on || _m.mana - SpellCost() >= Cost(id);
                if (_m.rule == 3) { ui.AddModalChoice($"法术 · {m.name}", "空桌：这回合不能用法术", () => { }); continue; }
                bool iceBad = id == "ice" && !on && (!_enemyRolled || _m.enemyStunned);
                string sub = iceBad ? "他还没掷骰，现在不能用" : afford ? m.desc + (_spellTax > 0 ? $"（血刺：贵 {_spellTax}）" : "") : $"魔力不够（要 {Cost(id)}）";
                ui.AddModalChoice((on ? "✓ 已选 · " : "法术 · ") + $"{m.name}　{Cost(id)} 魔力", sub, () =>
                {
                    if (!on && (!afford || iceBad)) return;
                    if (id == "ice" && !on) { PickFreeze(); return; }
                    if (on) _spellsOn.Remove(id); else _spellsOn.Add(id);
                    if (id == "ice") Freeze(-1);
                    ShowPlans();
                });
            }
            ui.AddModalChoice("先看看骰盘", "关掉这个，按下面的「出招」再打开", () => ui.CloseModal());
        }

        /// 冰锥：挑一颗他的骰子冻住（冻技骰就取消技能）
        void PickFreeze()
        {
            var foes = tray.Foes.Where(f => f && !_smash.ContainsValue(f.index)).ToList();
            ui.Modal("冰锥：冻哪一颗？", "冻住的骰子这回合不算。冻「技」就取消他的技能。");
            foreach (var f in foes)
            {
                var ff = f;
                ui.AddModalChoice($"<color={Face.SymColor(f.TopFace.Symbol)}>{f.TopFace.Text}</color>", f.TopFace.kind == FaceKind.Skill ? "取消他的技能" : f.TopFace.Symbol == Sym.Atk ? "少打你这么多" : "他的盾少这么多", () => { ui.CloseModal(); _spellsOn.Add("ice"); Freeze(ff.index); UpdatePreview(); });
            }
            ui.AddModalChoice("算了", null, () => ui.CloseModal());
        }
        void Freeze(int idx)
        {
            foreach (var i in _frozen) { tray.Foes[i].sealedDie = false; tray.Foes[i].Refresh(); }
            _frozen.Clear();
            if (idx >= 0) { _frozen.Add(idx); tray.Foes[idx].sealedDie = true; tray.Foes[idx].Refresh(); }
            RecalcEnemy(); RefreshTop();
        }

        // —— 筹码改点：花 5 筹码把一颗骰子 +1 或 -1（一回合一次）——
        void StartTune()
        {
            _tuning = true;
            ui.SetHint("点一颗骰子来改点（再按一次「改点」取消）。");
            ui.SetButtons(("取消改点", null, false, () => { _tuning = false; ui.SetHint(""); LiveButtons(); }));
        }
        void TuneDie(DieView d)
        {
            var f = d.TopFace;
            if (!f.IsNumber) { ui.SetHint("只能改数字面。"); return; }
            int v = f.value, mx = d.MaxNumber;
            var ch = new List<(string, string, System.Action)>();
            if (v + 1 <= Mathf.Max(mx, 6)) ch.Add(($"+1：{v} → {v + 1}", null, () => ApplyTune(d, v + 1)));
            if (v - 1 >= 1) ch.Add(($"-1：{v} → {v - 1}", null, () => ApplyTune(d, v - 1)));
            ch.Add(("算了", null, () => ui.CloseModal()));
            ui.Modal($"改点（{TuneCost} 筹码）", $"把这颗{d.def.displayName}的 {v} 改成：", ch.ToArray());
        }
        void ApplyTune(DieView d, int nv)
        {
            ui.CloseModal();
            Chips(-TuneCost); _tuned = true; _tuning = false;
            d.SetOverride(Face.Num(nv, d.TopFace.Symbol));
            sfx.Play("padlock", .5f);
            ui.Float($"改成 {nv}", new Color(1f, .85f, .4f), .5f, 60);
            Note("改", $"改点：花 {TuneCost} 筹码，改成 {nv}");
            ui.SetHint("");
            UpdatePreview(); AssignButtons();
        }

        void OnDieClicked(DieView d)
        {
            int i = d.index;
            var f = d.TopFace;
            if (!f.IsNumber) ui.SetLog($"「{f.Label}」{Face.Name(f.kind)}：{Face.Desc(f.kind)}");
            if (_sealed.Contains(i))
            {
                if (_phase == Phase.Keep && _rerolls < 2 && !_noReroll)   // 花一次重掷解开
                {
                    _sealed.Remove(i); d.sealedDie = false; SealFx.Release(d); _rerolls++; d.Refresh();
                    ui.SetHint($"解开了！用掉一次重掷（还剩 {2 - _rerolls} 次）。");
                    UpdatePreview();
                    if (_rerolls >= 2) ToAssign("");
                    else LiveButtons();
                    return;
                }
                SealFx.Rattle(tray.Dice[i]); ui.SetHint(_phase == Phase.Keep ? "这颗被锁住了：没有重掷次数可以解开。" : "这颗被锁住了，这回合不能用。"); return;
            }
            if (_tuning && _phase == Phase.Assign) { TuneDie(d); return; }
            if (f.IsNumber) ui.SetLog($"{f.value} 点 · <color={Face.SymColor(f.Symbol)}>{Face.SymName(f.Symbol)}</color>");
            if (Live)
            {
                if (PlacedIn(i) != null && !_sel.Contains(i)) { Unplace(i); UpdatePreview(); ui.SetHint("拿回来了。"); }
                else { if (!_sel.Remove(i)) _sel.Add(i); d.selected = _sel.Contains(i); ui.SetHint(_sel.Count > 0 ? "再点一张招式卡放进去" + (_phase == Phase.Keep ? "，或按「重掷」" : "") + "。" : ""); }
            }
            else if (_phase == Phase.Assign && false)
            {
                if (_smash.ContainsKey(i)) { Unsmash(i); }
                else if (_block.Contains(i))
                {
                    _block.Remove(i); d.blocked = false;
                    int target = BestSmashTarget(i);
                    if (target < 0 && _enemyRolled && !_m.playerFirst && tray.Foes.Any(f => f.Sides > d.Sides))
                        ui.SetHint($"d{d.Sides} 砸不碎他的 d{tray.Foes.Max(f => f.Sides)}：小骰砸不碎大骰。");
                    if (target >= 0)
                    {
                        _smash[i] = target; d.smashing = true; d.smashTarget = tray.Foes[target];
                        tray.Foes[target].sealedDie = true; tray.Foes[target].Refresh();
                        RecalcEnemy(); RefreshTop();
                    }
                }
                else { _block.Add(i); d.blocked = true; }
            }
            else return;
            d.Refresh();
            StartCoroutine(tray.Arrange());
            UpdatePreview();
        }

        void Unsmash(int i)
        {
            var d = tray.Dice[i];
            if (_smash.TryGetValue(i, out int t)) { tray.Foes[t].sealedDie = false; tray.Foes[t].Refresh(); }
            _smash.Remove(i); d.smashing = false; d.smashTarget = null;
            RecalcEnemy(); RefreshTop();
        }

        /// 这颗骰子能砸哪颗敌人骰子：点数要大于或等于它；挑砸掉后他威胁最小的那颗。没得砸就回传 -1。
        int BestSmashTarget(int i)
        {
            if (!_enemyRolled || _m.playerFirst) return -1;
            var f = tray.Dice[i].TopFace;
            int power = f.IsNumber ? f.value : f.kind == FaceKind.Wild ? 6 : 0;
            if (power <= 0) return -1;
            int best = -1; float bestThreat = float.MaxValue;
            foreach (var foe in tray.Foes)
            {
                if (_smash.ContainsValue(foe.index) || foe.TopFace.value > power) continue;
                if (foe.Sides > tray.Dice[i].Sides) continue;   // 小骰子砸不碎大骰子
                var rest = tray.Foes.Where(x => x != foe && !_smash.ContainsValue(x.index)).Select(x => x.TopFace.value).ToList();
                var it = EnemyDice.Decide(_m.enemy, rest);
                float threat = _m.TotalIncoming(it) + it.rank * 5 + it.armor * .5f + it.heal * .5f;
                if (threat < bestThreat) { bestThreat = threat; best = foe.index; }
            }
            return best;
        }

        List<Face> Faces() => tray.Dice.Select(d => d.TopFace).ToList();
        IEnumerable<int> AttackIdx() => Enumerable.Range(0, tray.Dice.Count).Where(i => !_block.Contains(i) && !_sealed.Contains(i) && !_smash.ContainsKey(i));
        HashSet<int> Unusable() { var u = new HashSet<int>(_sealed); foreach (var k in _smash.Keys) u.Add(k); return u; }

        void UpdatePreview()
        {
            if (!Live || _m == null) { RefreshCards(null); return; }
            var p = CurrentPlan();
            float fat = _m.FatigueMul(p);
            var bits = new List<string>();
            if (p.Damage > 0 || p.counter > 0) bits.Add($"<color=#ff8a7a>伤害 {p.Damage}</color>" + (p.counter > 0 ? $"+反击{p.counter}" : ""));
            if (p.shield > 0) bits.Add($"<color=#8fb8ec>盾 {p.shield}</color>");
            if (p.mana > 0) bits.Add($"<color=#c9a8f0>魔力 +{p.mana}</color>");
            if (p.heal > 0) bits.Add($"回 {p.heal}");
            foreach (var sp in _spellsOn) bits.Add(Moves.Name(sp));
            string s = bits.Count == 0 ? "这回合：什么都没有" : "这回合：" + string.Join(" · ", bits);
            if (fat < 1f) s += $"  <color=#ff9a5c>看穿 {CombatModel.FatigueLabel(fat)}</color>";
            ui.SetPreview(s);
            RefreshCards(p);
            for (int i = 0; i < tray.Dice.Count; i++) { tray.Dice[i].dimmed = PlacedIn(i) != null; tray.Dice[i].Refresh(); }
        }

        // —— 出招 ——
        IEnumerator Fight()
        {
            _phase = Phase.Busy; ui.SetButtons(); ui.SetHint("");

            // 砸骰：你的骰子撞上去，把他的骰子砸碎
            if (_smash.Count > 0)
            {
                var smashers = _smash.Keys.Select(i => tray.Dice[i]).ToList();
                yield return tray.Punch(smashers);
                sfx.Smash(); ui.Shake(16); ui.SparkFx(.6f); ui.Narrate(Pick(NarrSmash));
                foreach (var t in _smash.Values) tray.Foes[t].gameObject.SetActive(false);
                yield return new WaitForSeconds(.35f);
            }

            // 你先手：他等你出完招才掷骰
            if (!_enemyRolled && !_m.enemyStunned)
            {
                yield return EnemyRoll();
                yield return new WaitForSeconds(.6f);
            }

            var faces = Faces();
            var intent = _m.Current;
            bool enemyActs = !_m.enemyStunned;
            // 「血」面：出招时朝上（没被锁住），每面回 3 血
            int coins = Enumerable.Range(0, faces.Count).Count(i => faces[i].kind == FaceKind.Coin && !Unusable().Contains(i));
            if (coins > 0) { Chips(3 * coins); ui.Float($"+{3 * coins} 筹码", new Color(1f, .8f, .3f), .23f, 64); }
            int bloods = Enumerable.Range(0, faces.Count).Count(i => faces[i].kind == FaceKind.Blood && !Unusable().Contains(i));
            if (bloods > 0)
            {
                int heal = Mathf.Min(_maxHp - _m.hp, 3 * bloods);
                _m.hp += heal;
                ui.Float($"+{heal}", new Color(.5f, 1f, .55f), .27f, 80);
                sfx.Perfect();
                RefreshTop();
            }
            int cost = SpellCost();
            _m.mana = Mathf.Max(0, _m.mana - cost);
            var plan = _chosen ?? MakePlans().FirstOrDefault();
            var r = _m.Resolve(plan, _spellsOn, faces, Unusable());
            if (_spellsOn.Count > 0) r.rows.Add(new CombatModel.Result.Row { icon = "魔", text = $"法术：{string.Join("、", _spellsOn.Select(Moves.Name))}（花 {cost} 魔力）", num = "", kind = CombatModel.Result.Kind.Note });
            if (coins > 0) r.rows.Insert(0, new CombatModel.Result.Row { icon = "金", text = $"金币 × {coins}：拿到筹码", num = $"+{3 * coins}", kind = CombatModel.Result.Kind.Note });
            if (bloods > 0) r.rows.Insert(0, new CombatModel.Result.Row { icon = "血", text = $"血面 × {bloods}：回血", num = $"+{3 * bloods}", kind = CombatModel.Result.Kind.Note });

            var atkDice = (plan?.use ?? new Dictionary<int, string>()).Where(kv => kv.Value != "格挡" && kv.Value != "聚魔" && kv.Key < tray.Dice.Count).Select(kv => tray.Dice[kv.Key]).ToList();
            var foeDice = tray.Foes.Where(f => f && f.gameObject.activeSelf).ToList();
            if (r.clash) { sfx.Clash(); ui.Float("拼招！", new Color(1f, .9f, .7f), .62f, 90); ui.Flash(new Color(1f, .6f, .3f)); ui.SparkFx(.62f); ui.Narrate(Pick(NarrClash)); UIKit.Vibrate(); }

            IEnumerator Mine()
            {
                if (r.playerCancelled) yield break;
                if (atkDice.Count > 0) yield return tray.Punch(atkDice);
                if (r.dealt > 0)
                {
                    sfx.Hit(r.bigHit);
                    if (_m.enemyHp > 0) sfx.Enemy(EnemyDice.SoundId(_m.enemy), "hurt", .8f);
                    ui.Float($"-{r.dealt}", r.bigHit ? new Color(1f, .7f, .28f) : new Color(1f, .87f, .54f), .9f, r.bigHit ? 110 : 86);   // 砸在他的血条上
                    ui.HitPortrait();
                    ui.SlashFx(r.bigHit);
                    if (r.bigHit) { ui.Shake(28); UIKit.Vibrate(); if (!r.clash) ui.Narrate(Pick(NarrBig)); }
                }
                yield return new WaitForSeconds(.3f);
            }
            IEnumerator Theirs()
            {
                if (!enemyActs || r.enemyCancelled) yield break;
                if (intent.kind == IntentKind.Attack && !r.clashWon && foeDice.Count > 0) yield return tray.Punch(foeDice);
                if (intent.kind == IntentKind.Attack) sfx.Enemy(EnemyDice.SoundId(_m.enemy), "attack");
                else if (intent.kind == IntentKind.Buff && intent.heal > 0) sfx.Enemy(EnemyDice.SoundId(_m.enemy), "eat");
                else if (intent.kind == IntentKind.Defend) sfx.Block();
                if (r.blocked > 0) { sfx.Block(); ui.Float($"格挡 {r.blocked}", new Color(.6f, .77f, 1f), .5f, 54); }
                if (r.taken > 0) { sfx.Hurt(); ui.ClawFx(); ui.Float($"-{r.taken}", new Color(1f, .4f, .35f), .27f, r.taken >= 10 ? 104 : 86); ui.Flash(new Color(.8f, .1f, .1f)); if (r.taken >= 10) { ui.Shake(24); UIKit.Vibrate(); } }
                if (r.perfect) { sfx.Perfect(); ui.StarFx(.44f); ui.Narrate(Pick(NarrPerfect)); ui.Float("完美格挡！", new Color(1f, .85f, .4f), .44f, 60); }
                yield return new WaitForSeconds(.3f);
            }
            if (_m.playerFirst) { yield return Mine(); yield return Theirs(); }
            else { yield return Theirs(); yield return Mine(); }

            if (r.reflected > 0) { sfx.Hurt(); ui.Float($"反弹 -{r.reflected}", new Color(1f, .4f, .35f), .27f, 70); }
            if (r.stolen > 0) ui.Float($"抽成 -{r.stolen}", new Color(1f, .8f, .3f), .23f, 64);
            // —— 怪物技能（被打断、封印、倒地时不发动）——
            string sk = enemyActs && !r.enemyCancelled && !r.skillCanceled ? intent.skill : null;
            int skN = intent.skillN;
            if (sk == "curse" && _m.hp > 0)
            {
                for (int n = 0; n < (skN >= 2 ? 2 : 1) && _curses < 3; n++)
                {
                    var cands = new List<(int die, int face)>();
                    for (int a2 = 0; a2 < _pub.Count; a2++)
                        for (int b2 = 0; b2 < _pub[a2].faces.Count; b2++) if (_pub[a2].faces[b2].IsNumber) cands.Add((a2, b2));
                    if (cands.Count == 0) break;
                    var c = cands[Random.Range(0, cands.Count)];
                    string old = _pub[c.die].faces[c.face].Text;
                    _pub[c.die].faces[c.face] = Face.Of(FaceKind.Skull);
                    _curses++; ShowCore(); sfx.Skull();
                    ui.Float("诅咒！", new Color(.6f, .9f, .5f), .36f, 70);
                    r.Add("咒", $"诅咒：你的{_pub[c.die].displayName}上的 {old} 变成骷髅", "", CombatModel.Result.Kind.Take, "诅咒");
                }
            }
            if (sk == "poison") { _poison = 3; _poisonDmg = skN >= 2 ? 3 : 2; _poisonName = "中毒"; r.Add("毒", $"中毒：接下来 3 回合，每回合扣 {_poisonDmg}", "", CombatModel.Result.Kind.Take, "中毒"); }
            if (sk == "bite") { _poison = Mathf.Max(_poison, skN >= 2 ? 3 : 1); _poisonDmg = 2; _poisonName = "流血"; r.Add("咬", $"流血：接下来 {_poison} 回合，每回合扣 2", "", CombatModel.Result.Kind.Take, "流血"); }
            if (sk == "drag") { _dragNext = true; _dragCount = skN >= 2 ? 2 : 1; r.Add("拖", $"拖下水：下回合锁住你 {_dragCount} 颗骰（花一次重掷可以解开）", "", CombatModel.Result.Kind.Take, "拖下水"); }
            if (sk == "pray" && skN >= 2) { _noRerollNext = true; r.Add("祷", "祷告：你下回合不能重掷", "", CombatModel.Result.Kind.Take, "祷告"); }
            if (sk == "thorn" && skN >= 2) { _spellTaxNext = 2; r.Add("刺", "血刺：你下回合的法术都贵 2", "", CombatModel.Result.Kind.Take, "血刺"); }
            if (sk == "threat" && skN < 2) { _threatNext = true; r.Add("吓", "威吓：你下回合先手骰 -3", "", CombatModel.Result.Kind.Take, "威吓"); }
            if (sk == "chips" && _chips > 0) { int lost = Mathf.Min(skN >= 2 ? 10 : 5, _chips); Chips(-lost); r.Add("金", "吞金：它偷走你的筹码", $"-{lost}", CombatModel.Result.Kind.Take, "吞金"); }
            if (sk == "shuffle") { _shuffleNext = skN >= 2 ? 2 : 1; r.Add("洗", $"洗牌：你下次掷骰后，他会重掷你最大的 {_shuffleNext} 颗", "", CombatModel.Result.Kind.Take, "洗牌"); }
            if (sk == "cheat" && skN < 2) { _cheatPending = true; r.Add("千", "出千：下回合他会把你最大的骰翻成最小", "", CombatModel.Result.Kind.Note, "出千"); }
            // Boss 第二阶段
            if (r.phase2Now && FoeBook.All.TryGetValue(_m.enemy.id, out var fbk) && fbk.phase2Text != null)
            {
                sfx.Enemy(EnemyDice.SoundId(_m.enemy), "roar"); ui.Shake(30); ui.Flash(new Color(.6f, 0f, 0f)); UIKit.Vibrate();
                ui.Float("第二阶段！", new Color(1f, .35f, .25f), .6f, 96);
                r.Add("怒", fbk.phase2Text, "", CombatModel.Result.Kind.Buff, "第二阶段");
            }
            // 震慑：你的大骰（d8 以上）掷到最大面 → 他下回合先手骰 -3
            if (tray.Dice.Count > 0 && tray.Dice[0].MaxNumber > 6 && !Unusable().Contains(0) && tray.Dice[0].TopFace.IsNumber && tray.Dice[0].TopFace.value == tray.Dice[0].MaxNumber && _m.enemyHp > 0)
            { _dazeNext = true; r.Add("震", "震慑：他下回合先手骰 -3", "", CombatModel.Result.Kind.Note, "震慑"); }
            // 连胜：连续两回合招式打中 → 下回合你的骰第一次掷当 Joker
            if (r.dealt > 0 && !r.playerCancelled) { _streak++; if (_streak >= 2) { _streak = 0; _jokerNext = true; r.Add("连", "连胜：下回合你的骰当 Joker", "", CombatModel.Result.Kind.Note, "连胜"); } }
            else _streak = 0;
            ui.SetPreview("");
            ui.SetHint("");
            ui.ShowReport(r.rows);   // 战报条：留着，按「下一回合」才收起来
            RefreshTop();
            _hp = _m.hp;
            if (_m.hp <= 0) { yield return new WaitForSeconds(.6f); Lose(); yield break; }
            if (_m.enemyHp <= 0) { sfx.Enemy(EnemyDice.SoundId(_m.enemy), "die"); sfx.Play("kill", .8f); ui.Narrate(Pick(NarrKill)); yield return new WaitForSeconds(.8f); Win(); yield break; }
            if (r.taken >= 8 && !r.perfect) ui.Narrate(_m.hp <= _maxHp * .3f ? Pick(NarrLow) : Pick(NarrHurt));
            if (r.phase2Now) ui.SetDealer(Pick(new[] { "有意思。让它认真点。", "别以为赢定了。", "加注！" }));
            else if (r.dealt >= 15) ui.SetDealer(Pick(new[] { "漂亮的一手。", "哦？运气不错嘛。", "再来啊。" }));
            else if (_m.hp <= _maxHp * .3f) ui.SetDealer(Pick(new[] { "你的血快不够押了。", "要不要考虑……认输？", "我闻到了恐惧。" }));
            RefreshCards(null);
            _phase = Phase.Result;
            ui.SetButtons(("下一回合", null, true, NextTurn));
        }

        // —— 一场结束 ——
        void Lose()
        {
            ui.SetDealer(Pick(new[] { "庄家通吃。", "这一局，归我了。" }));
            System.Action restart = () => { RunSave.Clear(); UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex); };
            // 恶魔的交易：用筹码复活，回一半血，这一场继续（一局最多 2 次：20、40 筹码）
            if (_revives < 2)
            {
                int cost = _revives == 0 ? 20 : 40;
                int half = Mathf.CeilToInt(_maxHp / 2f);
                bool ok = _chips >= cost;
                var ch = new List<(string, string, System.Action)>();
                if (ok) ch.Add(($"付 {cost} 筹码", $"回到 {half}/{_maxHp} 血，这一场继续（还剩 {1 - _revives} 次机会）", () =>
                {
                    ui.CloseModal();
                    Chips(-cost); _revives++;
                    _m.hp = half; _hp = half;
                    sfx.Perfect(); ui.Flash(new Color(.9f, .7f, .2f)); ui.Float("复活", new Color(1f, .85f, .4f), .5f, 90);
                    RefreshTop();
                    if (_m.enemyHp <= 0) { Win(); return; }
                    _phase = Phase.Result;
                    ui.SetButtons(("下一回合", null, true, NextTurn));
                }));
                ch.Add(("放弃，重新开始", null, restart));
                ui.Modal("恶魔的交易", $"你倒在{_m.enemy.displayName}脚下。\n黑暗里伸出一只手：「给我 {cost} 筹码，我再给你一次机会。」\n\n你有 {_chips} 筹码。" + (ok ? "" : $"\n<color=#ff9a5c>筹码不够（要 {cost}）。</color>"), ch.ToArray());
                return;
            }
            ui.Modal("你倒下了", $"{_m.enemy.displayName}拖着你的身体走进黑暗。\n恶魔不再跟你做交易了。", ("重新开始", null, restart));
        }

        void RestorePub()
        {
            if (_pubSnap == null) return;
            for (int k = 0; k < _pub.Count && k < _pubSnap.Count; k++) _pub[k] = _pubSnap[k];
            _pubSnap = null; ShowCore();
        }

        void Win()
        {
            sfx.Win();
            string lifted = _curses > 0 ? "她倒下了，诅咒跟着解除，你的骰子变回原样。\n" : _m.enemy.id == "corpse" ? "腐臭散了，你的骰子变回原样。\n" : "";
            RestorePub();
            _hp = Mathf.Min(_maxHp, _m.hp + 10);
            ui.SetPlayer(_hp, _maxHp);
            if (_enemyIdx >= _plan.Count - 1)
            {
                RunSave.Clear();
                ui.Modal("你赢了整场赌局", "恶魔赌徒的金骰滚下王座，碎成粉末。\n四幕、二十场，全部打穿了。\n\n请告诉 Claude：哪一场太难、哪一场太简单、哪个怪的招最讨厌。",
                    ("再玩一次", null, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex)));
                return;
            }
            bool boss = Pos == 4, elite = Pos == 3;
            if (boss) { _hp = _maxHp; ui.SetPlayer(_hp, _maxHp); }   // 打完一幕回满血
            int gain = (boss ? 30 : elite ? 20 : 12) + (_charms.Contains("miser") ? 6 : 0);
            _chips += gain; ui.SetChips(_chips);
            int nextAct = Act + 1;
            System.Action toNext = () => StartFight(_enemyIdx + 1);
            System.Action after = boss ? (System.Action)(() => ActIntro(nextAct, toNext)) : () => Door(Pos, toNext);
            string healText = boss ? $"这一幕打完了，血回满（{_hp}/{_maxHp}）" : $"你回了 10 点血（现在 {_hp}/{_maxHp}，血会带到下一场）";
            System.Action loot = () => PickSpecialDie("战利品", lifted + $"{healText}，你搜到 {gain} 筹码。\n从它身上找到一颗骰子，可以换掉一颗普通骰：", after, 2);
            if (boss && _slots < Moves.MaxSlots) _slots++;   // 打赢 Boss：招式槽多 1 格
            System.Action lootMove = (boss || elite) ? (System.Action)(() => PickMove(boss ? $"Boss 掉了招式书（招式槽变成 {_slots} 格）" : "精英掉了招式书", 3, loot)) : loot;
            System.Action loot2 = (boss || elite) ? (System.Action)(() => PickCharm(boss ? "Boss 掉了护符" : "精英掉了护符", 3, lootMove)) : loot;   // 精英、Boss 一定掉护符（三选一）和招式书
            if (boss || _enemyIdx == 0) UpgradeCore(loot2); else loot2();   // 打赢第 1 场和每个 Boss：你的骰可以升阶
        }

        // —— 二选一的门：每场普通战、精英战之后 ——
        void Door(int pos, System.Action next)
        {
            (string, string, System.Action) ev = ("事件", "随机遇到一件事（可能好、可能坏）", () => NextEvent(next));
            (string, string, System.Action) shop = ("黑市", $"用筹码买东西（你有 {_chips}）", () => Shop(next));
            (string, string, System.Action) camp = ("营火", $"回血、升阶、刻面或换面（现在 {_hp}/{_maxHp}）", () => Camp(next));
            var pair = pos switch { 0 => (ev, shop), 1 => (camp, ev), 2 => (shop, ev), _ => (camp, shop) };
            ui.Modal("前面有两扇门", pos == 3 ? "下一场是这一幕的 Boss。先选一扇门：" : "选一扇走进去：", pair.Item1, pair.Item2);
        }

        // —— 新的一幕 ——
        void ActIntro(int act, System.Action next)
        {
            string[] lines =
            {
                "",
                "墓窖的尽头是一片沼泽。空气里都是腐烂的味道，水里有东西在动。\n这一幕的怪会<b>诅咒</b>你的骰子、让你<b>中毒</b>。",
                "沼泽后面是一座血祭坛。这里的东西靠吸血活着。\n这一幕的怪会<b>吸你的血</b>，打它们也要付出代价。",
                "最后是恶魔的赌场。骰子是他们的，规则也是他们的。\n这一幕的怪会<b>出千</b>、偷你的<b>筹码</b>。",
            };
            ui.Modal($"第 {act + 1} 幕 · {ActNames[Mathf.Clamp(act, 0, 3)]}", lines[Mathf.Clamp(act, 0, 3)], ("前进", null, () => { ui.CloseModal(); next(); }));
        }

        // —— 这一局的 20 场 ——
        EnemyDefinition EnemyFor(string id)
        {
            if (EnemySpecs.All.TryGetValue(id, out var sp)) return EnemySpecs.Make(sp);
            return boot.enemies.First(x => x.id == id);
        }
        void BuildPlan(string[] ids)
        {
            if (ids == null)
            {
                var acts = new[]
                {
                    (new[] { "archer", "rats" }, "keeper", "exec"),
                    (new[] { "witch", "toad", "drowned" }, "priest", "corpse"),
                    (new[] { "bats", "acolyte", "flagellant" }, "nun", "knight"),
                    (new[] { "golem", "bouncer", "fiend" }, "dealer", "gambler"),
                };
                var list = new List<string>();
                for (int a = 0; a < 4; a++)
                {
                    var normals = acts[a].Item1.OrderBy(_ => Random.value).ToList();
                    if (a == 0) normals.Insert(0, "ghoul");   // 第一场固定是食尸鬼（教学）
                    list.AddRange(normals.Take(3)); list.Add(acts[a].Item2); list.Add(acts[a].Item3);
                }
                ids = list.ToArray();
            }
            _plan.Clear();
            for (int k = 0; k < ids.Length; k++)
            {
                var e = EnemyFor(ids[k]);
                int a = k / 5, p = k % 5;
                e.floorName = $"第{a + 1}幕 · {ActNames[a]} " + (p == 4 ? "Boss" : p == 3 ? "精英" : $"{p + 1}/5");
                _plan.Add(e);
            }
        }

        // —— 自动存档 ——
        void Save()
        {
            if ((Application.absoluteURL ?? "").Contains("test=")) return;   // 测试网址不存档，免得盖掉真正的进度
            var sv = new RunSave
            {
                plan = _plan.Select(e => e.id).ToArray(), idx = _enemyIdx, hp = _hp, maxHp = _maxHp, chips = _chips, revives = _revives,
                core = RunSave.Enc(_core.faces), charms = _charms.ToArray(), events = _events.ToArray(),
                pubName = _pub.Select(d => d.displayName).ToArray(), pubLook = _pub.Select(d => (int)d.look).ToArray(), pubFaces = _pub.Select(d => RunSave.Enc(d.faces)).ToArray(),
                moves = _moves.ToArray(), slots = _slots,
            };
            sv.Write();
        }
        void Restore(RunSave sv)
        {
            BuildPlan(sv.plan);
            _hp = sv.hp; _maxHp = sv.maxHp; _chips = sv.chips; _revives = sv.revives;
            _core.faces = RunSave.Dec(sv.core);
            _charms.Clear(); _charms.AddRange(sv.charms);
            _moves.Clear(); if (sv.moves != null) _moves.AddRange(sv.moves.Where(id => Moves.Get(id) != null));
            _slots = sv.slots > 0 ? sv.slots : Moves.StartSlots + Mathf.Clamp(sv.idx / 5, 0, 3);   // 旧存档：照打到第几幕给槽
            _events.Clear(); _events.AddRange(sv.events);
            _pub.Clear();
            for (int k = 0; k < sv.pubName.Length; k++)
            {
                var src = boot.specialDice.FirstOrDefault(d => d.displayName == sv.pubName[k]) ?? boot.publicDie;
                var d = src.Clone(); d.displayName = sv.pubName[k]; d.look = (DieLook)sv.pubLook[k]; d.faces = RunSave.Dec(sv.pubFaces[k]);
                _pub.Add(d);
            }
            ui.SetPlayer(_hp, _maxHp); RefreshStatus(); ShowCore();
            StartFight(Mathf.Clamp(sv.idx, 0, _plan.Count - 1));
        }

        /// 营火：三选一
        void Camp(System.Action next)
        {
            int n = _core.faces.Count;
            var choices = new List<(string, string, System.Action)>
            {
                ("回 15 血", $"现在 {_hp}/{_maxHp} → {Mathf.Min(_maxHp, _hp + 15)}/{_maxHp}", () => { _hp = Mathf.Min(_maxHp, _hp + 15); ui.SetPlayer(_hp, _maxHp); next(); }),
            };
            if (n < 12) choices.Add(($"你的骰升一阶：d{n} → d{n + 2}", "点数更大，但比较难凑对子", () => UpgradeCore(next, false)));
            choices.Add(("刻一面", "用骨片把你的骰的一面刻成特殊面或数字", () => Engrave(next)));
            choices.Add(("换面", "你的骰和另一颗骰子各拿一面互换", () => SwapFaces(next)));
            ui.Modal("营火", "火光里你终于能喘口气。只能做一件事：", choices.ToArray());
        }

        /// 打赢这一层：你的骰升级一阶（d6 → d8 → d10 → d12，最多 d12），多出来的面之后可以刻。
        void UpgradeCore(System.Action next) => UpgradeCore(next, true);
        void UpgradeCore(System.Action next, bool ask)
        {
            int n = _core.faces.Count;
            if (n >= 12) { next(); return; }
            if (ask)   // 可以拒绝：留着小骰子凑组合，或升成大骰子打大伤害
            {
                var pre = new List<Face>(_core.faces); for (int v = n + 1; v <= n + 2; v++) pre.Add(Face.Num(v));
                ui.Modal($"你的骰可以升阶：d{n} → d{n + 2}", "<b>升阶</b>：多了大点数，散点更痛、盾更厚，还有大骰专属招式（重锤、巨人一击）；但大点数凑不到普通骰的对子、顺子。\n<b>不升</b>：留着小骰子凑组合，最大血 +5。");
                ui.AddModalFaceRow(_core.faces, DieLook.Core, $"现在：d{n}", 40f, 1, true);
                ui.AddModalFaceRow(pre, DieLook.Core, $"升阶后：d{n + 2}", 40f, 1, true);
                ui.AddModalChoice($"升阶 d{n} → d{n + 2}", null, () => UpgradeCore(next, false));
                ui.AddModalChoice("不升：最大血 +5", $"{_maxHp} → {_maxHp + 5}", () => { _maxHp += 5; _hp += 5; ui.SetPlayer(_hp, _maxHp); next(); });
                return;
            }
            var before = new List<Face>(_core.faces);
            _core.faces.Add(Face.Num(n + 1)); _core.faces.Add(Face.Num(n + 2));
            ShowCore();
            ui.Modal($"你的骰升级：d{n} → d{n + 2}", $"多了 {n + 1} 和 {n + 2} 两面：点数更大，打散点更痛；但面多了，凑对子和顺子会比较难。\n多出来的面可以用骨片刻成别的。");
            ui.AddModalFaceRow(before, DieLook.Core, $"之前：d{n}", 40f, 1, true);
            ui.AddModalFaceRow(_core.faces, DieLook.Core, $"现在：d{n + 2}", 40f, 1, true);
            ui.AddModalChoice("好", null, next);
            if (_m != null) _m.coreSides = _core.faces.Count;
        }

        // —— 营火换面：你的骰的一面 ↔ 另一颗骰子的一面 ——
        void SwapFaces(System.Action next)
        {
            ui.Modal("换面 1/3", "先点你的骰上要换出去的那一面：");
            ui.AddModalFaceSlots(_core.faces, DieLook.Core, a =>
            {
                var ch = _pub.Select((p, k) => (p.displayName, p.description, (System.Action)(() =>
                {
                    ui.Modal("换面 3/3", $"点{p.displayName}上要换过来的那一面：");
                    ui.AddModalFaceSlots(p.faces, p.look, b =>
                    {
                        var fb = p.faces[b];
                        bool same = _core.faces[a].kind == fb.kind && _core.faces[a].value == fb.value;
                        if (!same && Capped(fb)) { CapRefused(fb, () => SwapFaces(next)); return; }
                        var fa = _core.faces[a]; _core.faces[a] = fb; p.faces[b] = fa;
                        ShowCore();
                        ui.Modal("换好了", "");
                        ui.AddModalFaceRow(_core.faces, DieLook.Core, "你的骰", 40f, 1, true);
                        ui.AddModalFaceRow(p.faces, p.look, p.displayName, 40f, 1, true);
                        ui.AddModalChoice("好", null, next);
                    });
                }))).ToList();
                ch.Add(("算了", null, () => Camp(next)));
                ui.Modal("换面 2/3", "跟哪一颗骰子换？", ch.ToArray());
            });
            ui.AddModalChoice("算了", null, () => Camp(next));
        }

        // —— 护符 ——
        void PickCharm(string title, int count, System.Action next, System.Action onTake = null)
        {
            var pool = Charms.All.Where(c => !_charms.Contains(c.id)).OrderBy(_ => Random.value).Take(count).ToList();
            if (pool.Count == 0) { next(); return; }
            var ch = pool.Select(c => ($"{c.name}", c.desc, (System.Action)(() => TakeCharm(c.id, next, onTake)))).ToList();
            ch.Add(("不要", null, next));
            ui.Modal(title, $"挑一个护符（被动效果，一局最多带 {Charms.Max} 个）。你现在有 {_charms.Count} 个。", ch.ToArray());
        }
        void TakeCharm(string id, System.Action next, System.Action onTake)
        {
            if (_charms.Count < Charms.Max) { _charms.Add(id); onTake?.Invoke(); RefreshStatus(); next(); return; }
            var ch = _charms.Select((c, i) => ($"丢掉 {Charms.Name(c)}", Charms.Desc(c), (System.Action)(() => { _charms[i] = id; onTake?.Invoke(); RefreshStatus(); next(); }))).ToList();
            ch.Add(("算了，不换", null, next));
            ui.Modal($"换上 {Charms.Name(id)}", $"你已经带着 {Charms.Max} 个护符了，要丢掉哪一个？", ch.ToArray());
        }
        void RefreshStatus() { ui.SetChips(_chips); ui.SetCharmCount(_charms.Count); }

        // —— 招式书：三选一装进招式槽；槽满了要换掉一个 ——
        void PickMove(string title, int count, System.Action next, System.Action onTake = null)
        {
            bool first = _moves.Count == 0;   // 第一个招式：只给用骰子的招式（法术、被动还没魔力 / 没用处）
            var pool = Moves.All.Where(m => !_moves.Contains(m.id) && (!first || (m.kind != MoveKind.Spell && m.kind != MoveKind.Passive))).OrderBy(_ => Random.value).Take(count).ToList();
            if (pool.Count == 0) { next(); return; }
            var ch = pool.Select(m => ($"{m.name}　<size=30>{m.KindName}</size>", m.kind == MoveKind.Spell ? $"{m.cost} 魔力：{m.desc}" : m.desc, (System.Action)(() => TakeMove(m.id, next, onTake)))).ToList();
            ch.Add(("不要", null, next));
            ui.Modal(title, $"挑一个招式装上。招式槽 {_moves.Count}/{_slots}。", ch.ToArray());
        }
        void TakeMove(string id, System.Action next, System.Action onTake)
        {
            if (_moves.Count < _slots) { _moves.Add(id); onTake?.Invoke(); next(); return; }
            var ch = _moves.Select((c, i) => ($"换掉 {Moves.Name(c)}", Moves.Get(c).desc, (System.Action)(() => { _moves[i] = id; onTake?.Invoke(); next(); }))).ToList();
            ch.Add(("算了，不换", null, next));
            ui.Modal($"装上 {Moves.Name(id)}", $"招式槽满了（{_slots} 格），要换掉哪一个？", ch.ToArray());
        }
        void ShowCharms()
        {
            if (ui.ModalOpen) return;
            string body = _charms.Count == 0 ? "你还没有护符。Boss 一定会掉，黑市骰贩也有卖。" : string.Join("\n\n", _charms.Select(c => $"<b>{Charms.Name(c)}</b>：{Charms.Desc(c)}"));
            string mv = _moves.Count == 0 ? "还没有装备招式。" : string.Join("\n", _moves.Select(id => "·\u00A0" + Moves.Get(id).Line));
            ui.Modal($"招式 {_moves.Count}/{_slots} · 护符 {_charms.Count}/{Charms.Max} · 筹码 {_chips}", $"<b>招式</b>（斩击、格挡、聚魔一直都有）\n{mv}\n\n<b>护符</b>\n" + body + $"\n\n筹码：出招前可以花 {TuneCost} 筹码把一颗骰子 ±1（一回合一次）。", ("知道了", null, () => ui.CloseModal()));
            ui.SetDismissable(true);
        }

        void PickSpecialDie(string title, string body, System.Action next, int limit = 0, System.Action onTake = null)
        {
            var owned = _pub.Select(p => p.displayName).ToList();
            var opts = boot.specialDice.Where(d => !owned.Contains(d.displayName)).ToList();
            if (limit > 0) opts = opts.OrderBy(_ => Random.value).Take(limit).ToList();
            if (opts.Count == 0) { next(); return; }
            var choices = opts.Select(d => (d.displayName, d.description, (System.Action)(() =>
            {
                int i = _pub.FindIndex(p => p.look == DieLook.Wood);
                if (i >= 0) { _pub[i] = d.Clone(); onTake?.Invoke(); ShowCore(); next(); return; }
                // 两颗都已经是特殊骰：让你选换掉哪一颗
                var swap = _pub.Select((p, idx) => ($"换掉 {p.displayName}", p.description, (System.Action)(() => { _pub[idx] = d.Clone(); onTake?.Invoke(); ShowCore(); next(); }))).ToList();
                swap.Add(("算了，不换", null, next));
                ui.Modal($"换上 {d.displayName}", "你的两颗普通骰都已经换成特殊骰了。要换掉哪一颗？", swap.ToArray());
            }))).ToList();
            choices.Add(("不换", "保留普通骰", () => next()));
            ui.Modal(title, body, choices.ToArray());
            // 号码改成小骰面：点数用圆点、骷髅用图案，放在按钮上半部正中间
            for (int k = 0; k < opts.Count && k < ui.LastChoices.Count; k++)
                DiceFaceUI.Strip(ui.LastChoices[k].transform, opts[k].faces, opts[k].look, 56f, new Vector2(.15f, .42f), new Vector2(.85f, .84f), TextAnchor.MiddleCenter, true);   // 上面留白，不贴木牌边
            if (ui.LastChoices.Count > opts.Count)
                DiceFaceUI.Strip(ui.LastChoices[opts.Count].transform, Face.Numbers(1, 2, 3, 4, 5, 6), DieLook.Wood, 56f, new Vector2(.15f, .42f), new Vector2(.85f, .84f), TextAnchor.MiddleCenter, true);   // 上面留白，不贴木牌边
        }

        // —— 黑市骰贩：营火之后 ——
        readonly HashSet<string> _bought = new HashSet<string>();
        void Shop(System.Action next) { _bought.Clear(); ShopPage(next); }
        void ShopPage(System.Action next)
        {
            ui.SetChips(_chips);
            ui.SetIntent("黑市骰贩", "用筹码买东西");
            var items = new List<(string id, string name, string desc, int cost, System.Action buy)>
            {
                ("meat", "腐肉", $"回 10 血（现在 {_hp}/{_maxHp}）", 12, () => { _chips -= 12; _bought.Add("meat"); _hp = Mathf.Min(_maxHp, _hp + 10); ui.SetPlayer(_hp, _maxHp); ShopPage(next); }),
                ("bone", "骨片", "你的骰刻一面（特殊面或数字）", 25, () => Engrave(() => ShopPage(next), () => { _chips -= 25; _bought.Add("bone"); })),
                ("die", "一颗特殊骰", "两颗里挑一颗，换掉一颗普通骰", 20, () => PickSpecialDie("骰贩的货", "挑一颗：", () => ShopPage(next), 2, () => { _chips -= 20; _bought.Add("die"); })),
                ("book", "招式书", "三个招式里挑一个装上", 30, () => PickMove("骰贩的招式书", 3, () => ShopPage(next), () => { _chips -= 30; _bought.Add("book"); })),
                ("charm", "护符", "两个里挑一个（被动效果）", 35, () => PickCharm("骰贩的护符", 2, () => ShopPage(next), () => { _chips -= 35; _bought.Add("charm"); })),
                ("pact", "血契", $"最大血 +5（{_maxHp} → {_maxHp + 5}）", 30, () => { _chips -= 30; _bought.Add("pact"); _maxHp += 5; _hp += 5; ui.SetPlayer(_hp, _maxHp); ShopPage(next); }),
            };
            var choices = new List<(string, string, System.Action)>();
            foreach (var it in items)
            {
                if (it.id == "die" && !boot.specialDice.Any(d => !_pub.Any(p => p.displayName == d.displayName))) continue;
                if (_bought.Contains(it.id)) { choices.Add(($"{it.name}　（已买）", it.desc, () => { })); continue; }
                bool ok = _chips >= it.cost;
                choices.Add(($"{it.name}　{it.cost} 筹码", ok ? it.desc : $"{it.desc}\n筹码不够", ok ? it.buy : () => { }));
            }
            choices.Add(("离开", "往下一层走", () => { ui.CloseModal(); next(); }));
            ui.Modal("黑市骰贩", $"一个没有脸的商人，摊子上摆满了骨头和骰子。\n你有 <b>{_chips}</b> 筹码，每样只卖一个。", choices.ToArray());
        }

        // —— 随机事件：第 1、3、5 层之后 ——
        DieDefinition _ghostDieCache;
        DieDefinition _ghostDie => _ghostDieCache ? _ghostDieCache : (_ghostDieCache = MakeD6("鬼魂的骰子", DieLook.Bone));
        static DieDefinition MakeD6(string name, DieLook look)
        {
            var d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = name; d.look = look; d.faces = Face.Numbers(1, 2, 3, 4, 5, 6);
            return d;
        }

        void NextEvent(System.Action next)
        {
            if (_events.Count == 0) _events.AddRange(Enumerable.Range(0, 6).OrderBy(_ => Random.value));   // 6 个都碰过了就重新洗牌
            int ev = _events[0]; _events.RemoveAt(0);
            tray.Clear();
            System.Action leave = () => { ui.CloseModal(); next(); };
            switch (ev)
            {
                case 0: EvShrine(next, leave); break;
                case 1: EvGhost(next, leave); break;
                case 2: EvWell(next, leave); break;
                case 3: EvAltar(next, leave); break;
                case 4: EvRemains(next, leave); break;
                default: EvWheel(next, leave); break;
            }
        }

        void Hurt(int n) { _hp = Mathf.Max(1, _hp - n); ui.SetPlayer(_hp, _maxHp); sfx.Hurt(); ui.Flash(new Color(.8f, .1f, .1f)); }
        void Chips(int n) { _chips = Mathf.Max(0, _chips + n); ui.SetChips(_chips); }
        void Result(string title, string body, System.Action next) => ui.Modal(title, body, ("继续", null, () => { ui.CloseModal(); next(); }));

        /// 事件里的掷骰：真的丢在骰盘上
        IEnumerator EventRoll(List<(DieDefinition def, bool core, bool foe)> specs, System.Action<List<DieView>> done)
        {
            ui.CloseModal(); tray.Clear();
            var list = new List<DieView>();
            foreach (var sp in specs) list.Add(sp.foe ? tray.AddFoe(sp.def, boot.Mat(sp.def.look)) : tray.Add(sp.def, sp.core, boot.Mat(sp.def.look)));
            ui.Narrate(Pick(NarrRoll));
            bool fin = false;
            yield return tray.Throw(list, () => fin = true);
            while (!fin) yield return null;
            yield return new WaitForSeconds(.7f);
            done(list);
        }

        void EvShrine(System.Action next, System.Action leave)
        {
            int n = _core.faces.Count, need = n / 2 + 1;
            ui.SetIntent("残缺的赌神像", "");
            ui.Modal("残缺的赌神像", $"一尊缺了半张脸的神像，手里捧着一个空碗。碗边刻着：「掷吧」。\n\n掷你的骰（d{n}）：掷到 <b>{need} 以上</b>得 20 筹码；掷不到扣 5 血。（百搭算成功，其他特殊面算失败）",
                ("掷你的骰", $"成功 +20 筹码 / 失败 -5 血", () => StartCoroutine(EventRoll(new List<(DieDefinition, bool, bool)> { (_core, true, false) }, l =>
                {
                    var f = l[0].TopFace; bool win = f.kind == FaceKind.Wild || (f.IsNumber && f.value >= need);
                    if (win) { Chips(20); sfx.Perfect(); Result("神像笑了", $"你掷出 {(f.IsNumber ? f.value.ToString() : Face.Name(f.kind))}。碗里多了 20 筹码。", next); }
                    else { Hurt(5); Result("神像不满意", $"你掷出 {(f.IsNumber ? f.value.ToString() : Face.Name(f.kind))}。碗边的刀口割了你一下，-5 血。", next); }
                }))),
                ("离开", null, leave));
        }

        void EvGhost(System.Action next, System.Action leave)
        {
            ui.SetIntent("鬼魂赌徒", "");
            ui.Modal("鬼魂赌徒", "一个半透明的赌徒坐在桌边，推过来一颗骰子：「比大小。赢了，我教你刻骰子；输了，我要你的血。」\n\n各掷一颗 d6：你大 → 免费刻一面；他大 → -8 血；平手什么都不发生。",
                ("跟他比", "赢：免费刻一面 / 输：-8 血", () => StartCoroutine(EventRoll(new List<(DieDefinition, bool, bool)> { (boot.publicDie, false, false), (_ghostDie, false, true) }, l =>
                {
                    int me = l[0].TopFace.value, him = l[1].TopFace.value;
                    if (me > him) { sfx.Perfect(); ui.Modal("你赢了", $"你 {me} 对 他 {him}。鬼魂叹了口气，递给你一块骨片。", ("去刻", null, () => Engrave(next))); }
                    else if (me < him) { Hurt(8); Result("你输了", $"你 {me} 对 他 {him}。他伸手穿过你的胸口，-8 血。", next); }
                    else Result("平手", $"你 {me} 对 他 {him}。鬼魂笑着散掉了。", next);
                }))),
                ("离开", null, leave));
        }

        void EvWell(System.Action next, System.Action leave)
        {
            ui.SetIntent("贪婪之井", "");
            var ch = new List<(string, string, System.Action)>();
            if (_chips >= 10) ch.Add(("丢 10 筹码", $"回 10 血（现在 {_hp}/{_maxHp}）", () => { Chips(-10); _hp = Mathf.Min(_maxHp, _hp + 10); ui.SetPlayer(_hp, _maxHp); Result("井水涌上来", "你喝了一口，伤口合上了。+10 血。", next); }));
            if (_chips >= 20) ch.Add(("丢 20 筹码", $"最大血 +5（{_maxHp} → {_maxHp + 5}）", () => { Chips(-20); _maxHp += 5; _hp += 5; ui.SetPlayer(_hp, _maxHp); Result("井底有东西在看你", "你觉得身体变重了一点。最大血 +5。", next); }));
            ch.Add(("离开", null, leave));
            ui.Modal("贪婪之井", $"一口深不见底的井，井底传来筹码碰撞的声音。\n你有 <b>{_chips}</b> 筹码。" + (_chips < 10 ? "\n（你的筹码不够丢）" : ""), ch.ToArray());
        }

        void EvAltar(System.Action next, System.Action leave)
        {
            ui.SetIntent("血之祭坛", "");
            bool any = boot.specialDice.Any(d => !_pub.Any(p => p.displayName == d.displayName));
            var ch = new List<(string, string, System.Action)>();
            if (any && _hp > 6) ch.Add(("割手献血", "-6 血，换一颗特殊骰（两颗里挑一颗）", () => { Hurt(6); PickSpecialDie("祭坛吐出两颗骰子", "挑一颗：", next, 2); }));
            ch.Add(("离开", null, leave));
            ui.Modal("血之祭坛", "石台上的凹槽还是湿的。只要一点血，它就会吐出骰子。" + (!any ? "\n（祭坛是空的，你已经有全部的特殊骰）" : _hp <= 6 ? "\n（你的血太少了）" : ""), ch.ToArray());
        }

        void EvRemains(System.Action next, System.Action leave)
        {
            ui.SetIntent("骰匠的遗骸", "");
            ui.Modal("骰匠的遗骸", "一具握着刻刀的骸骨。刀还很利。\n\n让它在你的骰上随便刻一刀：随机一面变成随机特殊面（可能是好东西，也可能是骷髅）。",
                ("让它刻", "免费，但完全随机", () =>
                {
                    var pool = new[] { FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn, FaceKind.Blood, FaceKind.Skull };
                    var k = pool[Random.Range(0, pool.Length)];
                    if (k == FaceKind.Wild && Capped(Face.Of(FaceKind.Wild))) k = FaceKind.Blood;   // Joker 满了就刻成血
                    int i = Random.Range(0, _core.faces.Count);
                    var before = new List<Face>(_core.faces);
                    string old = _core.faces[i].IsNumber ? _core.faces[i].value.ToString() : Face.Name(_core.faces[i].kind);
                    _core.faces[i] = Face.Of(k); ShowCore();
                    if (k == FaceKind.Skull) sfx.Skull(); else sfx.Perfect();
                    ui.Modal(k == FaceKind.Skull ? "刻到骷髅……" : "刻好了", $"你的骰上的「{old}」变成了「{Face.Of(k).Label}」{Face.Name(k)}：{Face.Desc(k)}");
                    ui.AddModalFaceRow(before, DieLook.Core, "之前", 40f, 1, true);
                    ui.AddModalFaceRow(_core.faces, DieLook.Core, "现在", 40f, 1, true);
                    ui.AddModalChoice("继续", null, () => { ui.CloseModal(); next(); });
                }),
                ("离开", null, leave));
        }

        void EvWheel(System.Action next, System.Action leave)
        {
            ui.SetIntent("命运之轮", "");
            ui.Modal("命运之轮", "一个生锈的轮盘，指针停在一颗骰子上。\n\n掷一颗 d6：\n·\u00A01–2 → -6 血\n·\u00A03–4 → +15 筹码\n·\u00A05–6 → 你的骰免费升一阶",
                ("掷", null, () => StartCoroutine(EventRoll(new List<(DieDefinition, bool, bool)> { (boot.publicDie, false, false) }, l =>
                {
                    int v = l[0].TopFace.value;
                    if (v <= 2) { Hurt(6); Result($"掷出 {v}", "轮盘的齿轮咬住了你的手，-6 血。", next); }
                    else if (v <= 4 || _core.faces.Count >= 12) { Chips(15); Result($"掷出 {v}", "轮盘吐出一把筹码，+15。", next); }
                    else { sfx.Perfect(); UpgradeCore(next); }
                }))),
                ("离开", null, leave));
        }

        // 刻面上限：你的骰最多 2 个 Joker；同一个点数最多 2 面
        public const int FaceCap = 2;
        int CoreCount(Face f) => _core.faces.Count(x => f.kind == FaceKind.Wild ? x.kind == FaceKind.Wild : x.IsNumber && f.IsNumber && x.value == f.value);
        bool Capped(Face f) => (f.kind == FaceKind.Wild || f.IsNumber) && CoreCount(f) >= FaceCap;
        void CapRefused(Face f, System.Action back)
        {
            string what = f.kind == FaceKind.Wild ? "Joker" : $"「{f.value}」";
            ui.Modal("刻不下去", $"你的骰上已经有 {FaceCap} 个{what}了（同一个点数、Joker 最多 {FaceCap} 面）。");
            ui.AddModalFaceRow(_core.faces, DieLook.Core, "你的骰", 40f, 1, true);
            ui.AddModalChoice("换一个", null, back);
        }

        System.Action _onEngraved;   // 刻完才扣钱（商店）
        void Engrave(System.Action next, System.Action onEngraved = null)
        {
            _onEngraved = onEngraved;
            var pool = new List<FaceKind> { FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn, FaceKind.Blood, FaceKind.Skull };
            if (Capped(Face.Of(FaceKind.Wild))) pool.Remove(FaceKind.Wild);
            var picks = pool.OrderBy(_ => Random.value).Take(3).ToList();
            var choices = picks.Select(k => ($"「{Face.Of(k).Label}」{Face.Name(k)}", Face.Desc(k), (System.Action)(() => ChooseSlot(k, next)))).ToList();
            choices.Add(("刻成数字", "把一面改成你要的点数和符号（攻 / 防 / 魔）", () => ChooseNumber(next)));
            choices.Add(("不刻了", null, next));
            ui.Modal("战利品：一块骨片", "可以刻成你的骰的一个特殊面。先选要刻的面。", choices.ToArray());
        }

        void ChooseNumber(System.Action next)
        {
            ui.Modal("刻成数字", $"先选要刻的点数（同一个点数最多 {FaceCap} 面，已经满的不会出现）：");
            int max = Mathf.Max(6, _core.faces.Count);
            var nums = new List<Face>(); for (int v = 1; v <= max; v++) if (!Capped(Face.Num(v))) nums.Add(Face.Num(v));
            ui.AddModalFaceSlots(nums, DieLook.Core, i =>
            {
                int v = nums[i].value;
                ui.Modal($"刻上 {v}", "这一面要什么符号？",
                    ($"{v} 攻", "打人", () => SlotFor(Face.Num(v, Sym.Atk), next)),
                    ($"{v} 防", "挡伤害", () => SlotFor(Face.Num(v, Sym.Def), next)),
                    ($"{v} 魔", "存魔力", () => SlotFor(Face.Num(v, Sym.Mag), next)));
            });
        }
        void SlotFor(Face f, System.Action next)
        {
            ui.Modal($"刻上 {f.Text}", "点你的骰上要换掉的那一面。");
            ui.AddModalFaceSlots(_core.faces, DieLook.Core, j => { _core.faces[j] = f; _onEngraved?.Invoke(); _onEngraved = null; ShowCore(); next(); }, true);
        }

        void ChooseSlot(FaceKind k, System.Action next)
        {
            ui.Modal($"刻上「{Face.Of(k).Label}」{Face.Name(k)}", "点你的骰上要换掉的那一格。");
            ui.AddModalFaceSlots(_core.faces, DieLook.Core, i =>
            {
                _core.faces[i] = Face.Of(k);
                _onEngraved?.Invoke(); _onEngraved = null;
                ShowCore();
                next();
            });
        }

        void ShowCore()
        {
            ui.SetCoreFaces(_core.faces, _pub);
        }

        /// 敌人资料：招式表每一行前面放骰面例子（掷出这样就是这一招）
        void SheetModal(EnemyDefinition e, string title, string extra, string button, System.Action act)
        {
            var (head, moves, tail) = EnemyDice.SheetParts(e);
            string intro = head.Split(new[] { "\n\n" }, System.StringSplitOptions.None)[0];
            string warn = (extra ?? "").Trim('\n', ' ');
            string ctr = CombatModel.CounterText(e.id);
            if (ctr != null) warn = (warn.Length > 0 ? warn + "\n" : "") + "克制 · " + ctr;
            var c = new Color(.82f, .75f, .62f);
            if (warn.Length > 0)
            {
                ui.Modal(title, "");
                ui.AddModalText($"<color=#ff9a5c><b>【这一场开场就生效】</b>\n{System.Text.RegularExpressions.Regex.Replace(warn, "</?color[^>]*>", "")}</color>", 44, Color.white);
                ui.AddModalText(intro, 40, c);
            }
            else ui.Modal(title, intro);
            if (FoeBook.TryGet(e, out var fb))
            {
                ui.AddModalText($"<color=#e0b060><b>它的骰子</b></color>：{EnemyDice.LookName(EnemyDice.Look(e))} d{fb.Sides} × {fb.count}（攻打你、防是它这回合的盾、技发动技能）", 40, c);
                ui.AddModalFaceRow(fb.faces, EnemyDice.Look(e), "", fb.Sides > 8 ? 40f : 50f, 1, true);
                ui.AddModalText(FoeBook.Sheet(fb, e), 40, c);
            }
            if (!string.IsNullOrEmpty(tail)) ui.AddModalText(tail, 40, c);
            ui.AddModalChoice(button, null, act);
        }

        void ShowEnemySheet()
        {
            if (_m == null || ui.ModalOpen) return;
            SheetModal(_m.enemy, _m.enemy.displayName, "", "知道了", () => ui.CloseModal());
            ui.SetDismissable(true);
        }

        // —— 庄家的台词 ——
        string DealerIntro(EnemyDefinition e)
        {
            if (Pos == 4) return Pick(new[] { "这一只是我的王牌。", "Boss 上桌了。押上你的命吧。", $"{e.displayName}……它从来没输过。" });
            if (Pos == 3) return Pick(new[] { "精英上桌，赌注加倍。", "这只不好对付，我很期待。" });
            return Pick(new[] { $"下一位：{e.displayName}。", "坐好，开局了。", "押什么？命吗？", "这只饿了三天，你小心。", "掷吧，我在看。" });
        }

        // —— 招式卡：两栏，格子里放骰子 ——
        void RefreshCards(Plan plan)
        {
            bool live = Live && _m != null;
            var faces = live ? Faces() : null; var un = live ? Unusable() : null;
            var cards = new List<CombatUI.CardView>();
            foreach (var id in _moves)
            {
                var m = Moves.Get(id); if (m == null) continue;
                var c = new CombatUI.CardView { id = id, title = m.name, col = KindCol(m.kind), lit = live };
                if (m.kind == MoveKind.Spell)
                {
                    bool on = _spellsOn.Contains(id);
                    c.on = on;
                    c.lit = live && (on || id == "pact" || _m.mana - SpellCost() >= Cost(id));
                    c.title = $"{m.name}　<size=24>{(id == "pact" ? "扣 5 血" : Cost(id) + " 魔力")}</size>";
                    c.text = (on ? "<b>✓ 要放</b>　" : "") + m.desc;
                }
                else if (m.kind == MoveKind.Passive) { c.lit = false; c.text = "被动 · " + m.desc.Replace("被动：", ""); }
                else
                {
                    var placed = _place.TryGetValue(id, out var l) ? l : new List<(int die, Sym sym)>();
                    var rem = placed.ToList();
                    foreach (var sy in m.slots)
                    {
                        int k = rem.FindIndex(x => x.sym == sy);
                        if (k >= 0 && faces != null) { var f = faces[rem[k].die]; c.slots.Add((sy, f.kind == FaceKind.Wild ? "J" : f.value.ToString())); rem.RemoveAt(k); }
                        else c.slots.Add((sy, null));
                    }
                    c.text = CardShort.TryGetValue(id, out var sh) ? sh : m.desc;
                    if (live && placed.Count > 0)
                    {
                        var ds = PlanGen.CardDice(faces, un, placed);
                        if (PlanGen.Valid(id, ds)) { c.on = true; c.text = "<b>" + (plan?.parts.FirstOrDefault(x => x.StartsWith(m.name)) ?? m.name) + "</b>"; }
                        else c.text = $"<color=#ffb07a>{PlanGen.Why(id)}</color>";
                    }
                }
                cards.Add(c);
            }
            for (int k = _moves.Count; k < _slots; k++) cards.Add(new CombatUI.CardView { id = "", title = "空槽", text = "精英、Boss 掉招式书", col = new Color(.16f, .14f, .12f) });
            var basic = new CombatUI.CardView { id = "basic", title = "基本招式", col = new Color(.26f, .22f, .17f), lit = live };
            var bp = plan?.parts.Where(x => x.StartsWith("斩击") || x.StartsWith("格挡") || x.StartsWith("聚魔")).ToList();
            basic.text = bp != null && bp.Count > 0 ? string.Join("　", bp) : "剩下的骰子：攻→斩击 防→格挡 魔→聚魔";
            cards.Add(basic);
            ui.SetCards(cards);
        }
        void ShowCard(string id)
        {
            if (ui.ModalOpen) return;
            if (string.IsNullOrEmpty(id)) { ui.Modal("空的招式槽", "精英、Boss 会掉招式书，黑市也有卖（30 筹码）。", ("知道了", null, () => ui.CloseModal())); ui.SetDismissable(true); return; }
            var m = Moves.Get(id);
            ui.Modal($"{m.name}　{m.KindName}", m.kind == MoveKind.Spell ? $"{Cost(id)} 魔力：{m.desc}\n\n掷完骰子后点这张卡就是要放，再点取消。" : m.desc + (m.slots.Length > 0 ? $"\n\n格子：{string.Join(" ", m.slots.Select(Face.SymName))}。先点骰子再点这张卡，骰子就放进符号对得上的格子。" : ""), ("知道了", null, () => ui.CloseModal()));
            ui.SetDismissable(true);
        }

        void ShowRules()
        {
            ui.Modal("规则", "一回合：掷先手骰（大的赢，平手算你；赢的人选抢攻或观望）→ 后手的人看着对方的骰子再掷 → 掷 3 颗（你的骰 + 2 颗普通骰）→ 选骰重掷（最多 2 次，第 2 次掉 2 血）→ 从几个出招方案里挑一个 → 出招\n\n" +
                "点数 + 符号：每一面有点数和符号。<color=#e8605a>攻</color> 打人、<color=#6fa2e0>防</color> 挡伤害、<color=#b48ae8>魔</color> 存魔力。普通骰是 1防 2魔 3攻 4防 5魔 6攻。\n\n" +
                "基本招式（一直都有）：斩击＝攻骰点数加起来打；格挡＝防骰点数加起来当盾；聚魔＝魔骰点数存成魔力（一场最多 20，下一场归零）。骰子本身的力量：每颗攻骰、防骰 +2，魔骰 +1（方案里的数字已经加好）。\n" +
                "装备的招式：放在招式槽（开局 2 格，打赢每个 Boss 多 1 格，最多 5 格）。精英、Boss 掉招式书，黑市 30 筹码也有卖。点右上角「护符 · 筹码」那一行看你装了什么。\n" +
                "通用加成：对子那两颗 ×2；顺子每颗 +2；三颗一样 ×1.5。Joker 当 6，符号随你用。\n" +
                "恶魔看穿：连续用同一个装备的招式，第 2 次伤害 -30%，第 3 次起 -60%；换一招就重置。\n\n" +
                "怪物的骰子：也是点数 + 符号。攻相加打你、防相加是它这回合的盾（打完就没了）、技发动它的专属技能（两颗技是强化版）。对子、顺子加成它也有。Boss 血剩一半会进入第二阶段。\n打断：你先手、这回合打出 10 以上，它的技能发动不了。冰锥可以挑一颗它的骰子冻住（冻技就取消技能）。被锁住的骰子：点它、花一次重掷可以解开。\n\n" +
                "抢攻（先手）：第一下 +2，先打出去；先手打死或击倒他，他这回合就出不了手，但看不到他的招。\n观望：让对方先掷，看清再选方案。\n\n" +
                "一局：4 幕 × 5 场（3 场普通 → 精英 → Boss），一共 20 场。每打完一场自动存档。\n血量：会带到下一场，每打赢一场回 10 血；打完一幕（打赢 Boss）回满血。「血」面出招时朝上回 3 血。\n筹码：普通 12、精英 20、Boss 30。每场普通战和精英战之后有两扇门二选一：事件、黑市、营火。\n" +
                "你的骰：打赢第 1 场和每个 Boss 可以升一阶（也可以不升，最大血 +5） d6 → d8 → d10 → d12，点数更大。\n营火：回 15 血 / 你的骰升一阶 / 刻一面 / 换面，四选一。\n刻面上限：你的骰最多 2 个 Joker，同一个点数最多 2 面。\n" +
                "改点：出招前花 5 筹码把一颗骰子 ±1（一回合一次）。\n连胜：连续两回合打中，下回合你的骰第一次掷当 Joker。\n倒下时：恶魔的交易，付 20 筹码复活（第二次 40），回一半血继续打，一局最多两次。\n\n" +
                "特殊面：" + string.Join("；", new[] { FaceKind.Skull, FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn, FaceKind.Blood }.Select(k => $"「{Face.Of(k).Label}」{Face.Name(k)}：{Face.Desc(k)}")),
                ("知道了", null, () => ui.CloseModal()));
        }
    }
}
