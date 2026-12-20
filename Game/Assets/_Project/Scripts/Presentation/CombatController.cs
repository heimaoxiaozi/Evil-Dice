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
        bool _cheatPending;             // 恶魔赌徒出千：下回合把你一颗骰子翻成最小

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
            _core = boot.coreDie.Clone();
            _pub.Clear(); _pub.Add(boot.publicDie.Clone()); _pub.Add(boot.publicDie.Clone());
            if (!boot.enemies.Any(x => x.id == "witch")) boot.enemies.AddRange(EnemyDice.ExtraFloors());   // 第三到第六层
            ui.onRules = ShowRules;
            ui.onPortrait = ShowEnemySheet;
            ui.SetPlayer(_hp, _maxHp);
            ShowCore();
            // 测试用：网址加 ?test=boss 直接打第二层 Boss（你的骰先升到 d8）；?test=d12 你的骰直接是 d12
            string url = Application.absoluteURL ?? "";
            // ?test=floor3 … ?test=floor6 直接打第几层（你的骰按那时候大概的大小）
            int tf = 0;
            for (int k = 1; k <= 6; k++) if (url.Contains("test=floor" + k)) tf = k;
            if (url.Contains("test=boss")) tf = 2;
            if (tf > 0 || url.Contains("test=d12"))
            {
                if (tf == 0) tf = 2;
                int to = url.Contains("test=d12") ? 12 : tf switch { 1 => 6, 2 => 8, 3 => 8, 4 => 10, 5 => 10, _ => 12 };
                for (int v = _core.faces.Count + 1; v <= to; v++) _core.faces.Add(Face.Num(v));
                ShowCore(); StartFight(Mathf.Min(tf - 1, boot.enemies.Count - 1));
                return;
            }
            IntroPage1();
        }

        // —— 开场说明：分页，一页只讲一件事 ——
        static List<Face> F(params int[] v) => Face.Numbers(v);
        void IntroPage1()
        {
            ui.Modal("骰子战斗 · 1/3　你的骰子", "你每回合掷 3 颗骰子：");
            ui.AddModalFaceRow(_core.faces, DieLook.Core, "<b>你的骰</b>（金边那颗）：一直跟着你，打赢会变强、能刻上特殊面。");
            ui.AddModalFaceRow(_pub[0].faces, DieLook.Wood, "<b>普通骰</b> × 2：每场带进去，可以换成特殊骰。", 58f, 2);
            ui.AddModalChoice("下一页", null, IntroPage2);
        }
        void IntroPage2()
        {
            ui.Modal("骰子战斗 · 2/3　凑招式", "掷完可以挑不满意的骰子重掷（最多 2 次）。凑出来的组合就是你的招式：");
            ui.AddModalFaceRow(F(6, 3, 1), DieLook.Core, "<b>散点 → 普通攻击</b>：最大那颗");
            ui.AddModalFaceRow(F(4, 4, 1), DieLook.Core, "<b>对子 → 重击</b>：对子 ×2，无视护甲");
            ui.AddModalFaceRow(F(2, 3, 4), DieLook.Core, "<b>顺子 → 连击</b>：每颗打一下");
            ui.AddModalFaceRow(F(5, 5, 5), DieLook.Core, "<b>豹子 → 处决</b>：总和 ×1.5，打倒他");
            ui.AddModalChoice("下一页", null, IntroPage3);
        }
        void IntroPage3()
        {
            ui.Modal("骰子战斗 · 3/3　先手、盾、砸骰", "每回合双方先掷一颗<b>先手骰</b>，大的先出手。他也会掷骰，掷出什么就出什么招。");
            ui.AddModalFaceRow(F(4), DieLook.Wood, "<b>盾</b>：点一下骰子拿去挡，点数 = 挡掉的伤害。");
            ui.AddModalFaceRow(F(5), DieLook.Wood, "<b>砸骰</b>：你后手时再点一下，用点数不比它小的骰子砸碎他一颗骰子，拆掉他的招式。");
            ui.AddModalChoice("开始", null, () =>
                PickSpecialDie("出发前", "先挑一颗特殊骰带进墓窖，换掉一颗普通骰：", () => StartFight(0)));
        }

        // —— 一场 ——
        void StartFight(int i)
        {
            _enemyIdx = i;
            var e = boot.enemies[i];
            // 背景音乐已拿掉（2026-12-20）
            _m = new CombatModel(_hp, _maxHp, e);
            _pubSnap = _pub.Select(p => p.Clone()).ToList();
            _curses = 0; _cheatPending = false;
            var th = Themes[Mathf.Clamp(i, 0, Themes.Length - 1)];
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
            ui.SetLog(""); ui.SetPreview("");
            tray.Clear();
            _phase = Phase.Intro;
            ui.Modal($"{e.floorName}：{e.displayName}", EnemyDice.Sheet(e) + extra, ("战斗", null, () => { ui.CloseModal(); sfx.Enemy(e.id, "roar"); NextTurn(); }));
        }

        void NextTurn()
        {
            _m.turn++;
            SealFx.ReleaseAll();   // 上回合锁住的骰子：铁链断开
            _sel.Clear(); _block.Clear(); _sealed.Clear(); _smash.Clear(); _rerolls = 0;
            _m.rolled = null; _enemyRolled = false;
            tray.Clear();
            _phase = Phase.Busy;
            ui.SetLog(""); ui.SetPreview(""); ui.SetButtons();
            StartCoroutine(Initiative());
        }

        // —— 先手骰：双方各掷一颗，大的先出手（平手算你）——
        IEnumerator Initiative()
        {
            var e = _m.enemy;
            if (_m.enemyStunned)
            {
                _m.playerFirst = true;
                RefreshTop();
                ui.SetHint("他还倒在地上，这回合你先手、他不会出手。");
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
            int myBonus = _m.seeNext ? 3 : 0; _m.seeNext = false;
            int pv = mine.TopFace.value + myBonus, ev = foe.TopFace.value + EnemyDice.InitBonus(e);
            _m.playerFirst = pv >= ev;
            string detail = $"先手骰：你 {mine.TopFace.value}{(myBonus > 0 ? "+3" : "")} 对 他 {foe.TopFace.value}{(EnemyDice.InitBonus(e) > 0 ? "+" + EnemyDice.InitBonus(e) : "")}";
            ui.Float(_m.playerFirst ? "你先手" : "他先手", _m.playerFirst ? new Color(.95f, .85f, .55f) : new Color(1f, .45f, .35f), .52f, 80);
            ui.Narrate(Pick(_m.playerFirst ? NarrFirstMe : NarrFirstFoe));
            sfx.Bell();
            yield return new WaitForSeconds(.9f);
            tray.ClearTemps();

            if (!_m.playerFirst)
            {
                yield return EnemyRoll();
                ui.SetHint(detail + "\n" + (Tutorial ? "他先手，已经掷出招式了。你是后手：看清楚再掷，还能拿骰子去<b>砸碎</b>他的骰子。" : "他先手。看清楚他的骰子，再掷骰。"));
            }
            else
            {
                RefreshTop();
                ui.SetHint(detail + "\n" + (Tutorial ? "你先手！他还没掷骰。你先出招，伤害先打出去——击倒或打死他，他这回合就出不了手。" : "你先手：他还没掷骰，先出招。"));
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
            if (it.kind == IntentKind.Attack && it.rank >= 1) sfx.Enemy(e.id, "roar", .6f);
        }

        List<int> EnemyVals(bool skipSmashed = true) => tray.Foes.Where(f => !skipSmashed || !_smash.ContainsValue(f.index)).Select(f => f.TopFace.value).ToList();
        void RecalcEnemy() { if (_enemyRolled) _m.rolled = EnemyDice.Decide(_m.enemy, EnemyVals()); }

        void RefreshTop()
        {
            ui.SetEnemy(_m.enemy, _m.enemyHp, _m.enemyArmor);
            ui.SetPlayer(_m.hp, _m.maxHp);
            string order = _m.playerFirst ? "你先手" : "他先手";
            if (_m.enemyStunned) ui.SetIntent("倒地", "他这回合不能行动");
            else if (!_enemyRolled) ui.SetIntent(order, "他还没掷骰");
            else
            {
                var vals = tray.Foes.Select(f => _smash.ContainsValue(f.index) ? "<color=#7a6a55>✕</color>" : f.TopFace.value.ToString());
                var it = _m.Current;
                string detail = !string.IsNullOrEmpty(it.formula) ? it.formula : CombatModel.IntentText(it);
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
                msg.Add("<b>爆</b>：多掷一颗！");
                bool done = false; yield return tray.Throw(new List<DieView> { extra }, () => done = true);
                while (!done) yield return null;
                thrown.Add(extra);
            }
            // 骷髅自伤
            int sk = thrown.Count(d => d.TopFace.kind == FaceKind.Skull);
            if (sk > 0) { _m.hp -= 2 * sk; msg.Add($"掷到骷髅，你自伤 {2 * sk}"); ui.Float($"-{2 * sk}", new Color(1f, .4f, .35f), .36f); sfx.Skull(); }
            if (thrown.Any(d => d.TopFace.kind == FaceKind.Eye)) { _m.seeNext = true; msg.Add("<b>窥视</b>：下回合你的先手骰 +3"); }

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
                        if (target >= 0) { tray.ShowFace(c, target); msg.Add("<b>完美格挡</b>：你的骰 +1"); ui.Float("+1", new Color(1f, .85f, .4f), .5f); }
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
                            msg.Add($"<b>出千</b>：他伸手把你的{best.def.displayName}从 {bv} 翻成 {lv}");
                        }
                    }
                }
                // 暴食：第 2、4 回合封印一颗普通骰
                if (_m.enemy.trait == EnemyTrait.Gluttony && (_m.turn == 2 || _m.turn == 4) && !_m.enemyStunned)
                {
                    var cand = Enumerable.Range(1, tray.Dice.Count - 1).ToList();
                    int si = cand[Random.Range(0, cand.Count)];
                    _sealed.Add(si); tray.Dice[si].sealedDie = true; tray.Dice[si].Refresh();
                    SealFx.Seal(tray.Dice[si], bite: true);   // 獠牙咬住 → 铁链锁住（咬声在特效里播）
                    yield return new WaitForSeconds(.9f);
                    msg.Add($"<b>暴食</b>：{_m.enemy.displayName}咬住了你一颗{tray.Dice[si].def.displayName}，这回合不能用");
                }
            }
            RefreshTop();
            if (_m.hp <= 0) { Lose(); yield break; }

            int maxR = 2;
            if (_rerolls >= maxR) { ToAssign(string.Join("\n", msg)); yield break; }
            _phase = Phase.Keep;
            UpdatePreview();
            ui.SetHint(string.Join("\n", msg) + (msg.Count > 0 ? "\n" : "") +
                       (Tutorial && first ? "点选不满意的骰子，按<b>重掷所选</b>（最多 2 次），去凑对子、顺子、豹子。" : "选要重掷的骰子，或按<b>就这样</b>。"));
            ui.SetButtons(("就这样", null, false, () => ToAssign("")),
                          ("重掷所选", _rerolls == 0 ? "免费" : "掉 2 点血", true, Reroll));
        }

        void Reroll()
        {
            if (_sel.Count == 0) { ui.SetHint("先点选要重掷的骰子。"); return; }
            if (_rerolls == 1) { _m.hp -= 2; ui.Float("-2", new Color(1f, .4f, .35f), .36f); }
            if (_m.enemy.id == "knight" && _m.enemyHp > 0)   // 嗜血：你每重掷一次，他回 4 血
            {
                _m.enemyHp = Mathf.Min(_m.enemy.maxHp, _m.enemyHp + 4);
                ui.Float("嗜血 +4", new Color(.9f, .3f, .3f), .84f, 60);
                ui.SetLog("<b>嗜血</b>：你重掷，堕落骑士回了 4 血");
                RefreshTop();
            }
            _rerolls++;
            var list = _sel.Select(i => tray.Dice[i]).ToList();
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
            bool canSmash = _enemyRolled && !_m.playerFirst;
            ui.SetHint((string.IsNullOrEmpty(pre) ? "" : pre + "\n") + (Tutorial
                ? "点骰子把它变成<b>盾</b>（点数 = 格挡）" + (canSmash ? "，再点一次变成<b>砸骰</b>（砸碎他一颗点数不比它大的骰子，拆掉他的招式）" : "") + "，剩下的组成招式。" + (canSmash ? "\n<b>一颗盾都不拿</b>：和他<b>拼招</b>，强的打断弱的。" : "\n你先手：不拼招，你的招式先打出去。")
                : "点骰子切换：<b>盾</b>" + (canSmash ? " → <b>砸骰</b>" : "") + " → 招式。再按<b>出招</b>。"));
            ui.SetButtons(("出招", null, true, () => StartCoroutine(Fight())));
        }

        void OnDieClicked(DieView d)
        {
            int i = d.index;
            var f = d.TopFace;
            if (!f.IsNumber) ui.SetLog($"「{f.Label}」{Face.Name(f.kind)}：{Face.Desc(f.kind)}");
            if (_sealed.Contains(i)) { SealFx.Rattle(tray.Dice[i]); ui.SetHint("这颗被锁住了，这回合不能用。"); return; }
            if (_phase == Phase.Keep) { if (!_sel.Remove(i)) _sel.Add(i); d.selected = _sel.Contains(i); }
            else if (_phase == Phase.Assign)
            {
                if (_smash.ContainsKey(i)) { Unsmash(i); }
                else if (_block.Contains(i))
                {
                    _block.Remove(i); d.blocked = false;
                    int target = BestSmashTarget(i);
                    if (target < 0 && _enemyRolled && !_m.playerFirst && tray.Foes.Any(f => f.Sides > d.Sides))
                        ui.SetHint($"你这颗是 d{d.Sides}，砸不碎他的 d{tray.Foes.Max(f => f.Sides)}：小骰子砸不碎大骰子。");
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
            var faces = Faces();
            var mv = MoveEval.Best(faces, AttackIdx());
            int blk = _block.Sum(i => faces[i].IsNumber ? faces[i].value : faces[i].kind == FaceKind.Wild ? 6 : 0);
            var it = _m.Current;
            string s = mv == null ? "没有出招" : $"{(mv.special ? "★ " : "")}{mv.name} {mv.DamageText}  <size=32>{mv.RankLabel}{(mv.pierce ? "·无视护甲" : "")}{(mv.stun ? "·击倒" : "")}</size>";
            if (blk > 0) s += $"   <color=#9cc4ff>盾 {blk}{(it.kind == IntentKind.Attack && !_m.enemyStunned && blk == _m.TotalIncoming(it) ? " ★完美" : "")}</color>";
            if (_smash.Count > 0) s += $"   <color=#f08a5a>砸碎 {_smash.Count} 颗</color>";
            ui.SetPreview(s);   // 只留一行；先手 / 拼招的说明放在下面的提示文字里，不再挤在这里压到血条
            if (_phase == Phase.Assign && _enemyRolled && it.kind == IntentKind.Attack && !_m.enemyStunned && !_m.playerFirst)
                ui.SetHint(_block.Count > 0 ? "有拿盾：不拼招，两边都打中。\n再点一下骰子可以改成砸骰。" : "没拿盾：会和他拼招，强的打断弱的。\n点骰子可以拿去当盾或砸骰。");
            // 没用到的骰子变暗
            var used = mv?.used ?? new List<int>();
            for (int i = 0; i < tray.Dice.Count; i++)
            {
                var d = tray.Dice[i];
                d.dimmed = _phase == Phase.Assign && !_block.Contains(i) && !_smash.ContainsKey(i) && !used.Contains(i);
                d.Refresh();
            }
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
            var r = _m.Resolve(faces, _block, Unusable());

            var atkDice = AttackIdx().Select(i => tray.Dice[i]).ToList();
            var foeDice = tray.Foes.Where(f => f && f.gameObject.activeSelf).ToList();
            if (r.clash) { sfx.Clash(); ui.Float("拼招！", new Color(1f, .9f, .7f), .62f, 90); ui.Flash(new Color(1f, .6f, .3f)); ui.SparkFx(.62f); ui.Narrate(Pick(NarrClash)); UIKit.Vibrate(); }

            IEnumerator Mine()
            {
                if (r.playerCancelled) yield break;
                if (atkDice.Count > 0) yield return tray.Punch(atkDice);
                if (r.dealt > 0)
                {
                    sfx.Hit(r.bigHit);
                    if (_m.enemyHp > 0) sfx.Enemy(_m.enemy.id, "hurt", .8f);
                    ui.Float($"-{r.dealt}", r.bigHit ? new Color(1f, .7f, .28f) : new Color(1f, .87f, .54f), .84f, r.bigHit ? 96 : 70);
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
                if (intent.kind == IntentKind.Attack) sfx.Enemy(_m.enemy.id, "attack");
                else if (intent.kind == IntentKind.Buff && _m.enemy.id == "ghoul" && intent.heal > 0) sfx.Enemy("ghoul", "eat");
                else if (intent.kind == IntentKind.Defend) sfx.Block();
                if (r.blocked > 0) { sfx.Block(); ui.Float($"格挡 {r.blocked}", new Color(.6f, .77f, 1f), .5f, 54); }
                if (r.taken > 0) { sfx.Hurt(); ui.ClawFx(); ui.Float($"-{r.taken}", new Color(1f, .4f, .35f), .36f); ui.Flash(new Color(.8f, .1f, .1f)); if (r.taken >= 10) { ui.Shake(24); UIKit.Vibrate(); } }
                if (r.perfect) { sfx.Perfect(); ui.StarFx(.44f); ui.Narrate(Pick(NarrPerfect)); ui.Float("完美格挡！", new Color(1f, .85f, .4f), .44f, 60); }
                yield return new WaitForSeconds(.3f);
            }
            if (_m.playerFirst) { yield return Mine(); yield return Theirs(); }
            else { yield return Theirs(); yield return Mine(); }

            if (r.reflected > 0) { sfx.Hurt(); ui.Float($"反弹 -{r.reflected}", new Color(1f, .4f, .35f), .36f, 60); }
            if (r.stolen > 0) ui.Float($"抽成 -{r.stolen}", new Color(1f, .8f, .3f), .3f, 54);
            if (enemyActs && !r.enemyCancelled && r.enemyLanded && intent.special == "curse" && _curses < 3 && _m.hp > 0)
            {
                // 诅咒：你一颗普通骰的一面变成骷髅（这一场）
                var cands = new List<(int die, int face)>();
                for (int a = 0; a < _pub.Count; a++)
                    for (int b = 0; b < _pub[a].faces.Count; b++) if (_pub[a].faces[b].IsNumber) cands.Add((a, b));
                if (cands.Count > 0)
                {
                    var c = cands[Random.Range(0, cands.Count)];
                    int old = _pub[c.die].faces[c.face].value;
                    _pub[c.die].faces[c.face] = Face.Of(FaceKind.Skull);
                    _curses++; ShowCore(); sfx.Skull();
                    ui.Float("诅咒！", new Color(.6f, .9f, .5f), .36f, 70);
                    r.lines.Add($"<b>诅咒</b>：你的{_pub[c.die].displayName}上的 {old} 变成了骷髅（她死了就解除）");
                }
            }
            if (enemyActs && !r.enemyCancelled && r.enemyLanded && intent.special == "cheat")
            {
                _cheatPending = true;
                r.lines.Add("<b>出千</b>：下回合他会偷偷翻你一颗骰子");
            }
            ui.SetLog(string.Join("\n", r.lines));
            RefreshTop();
            _hp = _m.hp;
            if (_m.hp <= 0) { yield return new WaitForSeconds(.6f); Lose(); yield break; }
            if (_m.enemyHp <= 0) { sfx.Enemy(_m.enemy.id, "die"); sfx.Play("kill", .8f); ui.Narrate(Pick(NarrKill)); yield return new WaitForSeconds(.8f); Win(); yield break; }
            if (r.taken >= 8 && !r.perfect) ui.Narrate(_m.hp <= _maxHp * .3f ? Pick(NarrLow) : Pick(NarrHurt));
            _phase = Phase.Result;
            ui.SetButtons(("下一回合", null, true, NextTurn));
        }

        // —— 一场结束 ——
        void Lose()
        {
            ui.Modal("你倒下了", $"{_m.enemy.displayName}拖着你的身体走进黑暗。\n（目前：输一场就重来）",
                ("重新开始", null, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex)));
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
            _hp = Mathf.Min(_maxHp, _m.hp + 6);
            ui.SetPlayer(_hp, _maxHp);
            if (_enemyIdx >= boot.enemies.Count - 1)
            {
                ui.Modal("你赢了整场赌局", "恶魔赌徒的金骰滚下王座，碎成粉末。\n六层都打穿了。\n\n请告诉 Claude：哪一层太难、哪一层太简单、哪个怪的招最讨厌。",
                    ("再玩一次", null, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex)));
                return;
            }
            bool boss = _enemyIdx == 1 || _enemyIdx == 3;   // 第 2、4 层是 Boss：你的骰升阶 + 营火
            System.Action toNext = () => StartFight(_enemyIdx + 1);
            System.Action loot = () => PickSpecialDie("战利品：一颗骰子", lifted + $"你回了 6 点血（现在 {_hp}/{_maxHp}，血会带到下一层）。从它身上找到一颗骰子，可以换掉一颗普通骰。",
                boss ? (System.Action)(() => Camp(toNext)) : toNext);
            if (boss) UpgradeCore(loot); else loot();
        }

        /// 营火：三选一
        void Camp(System.Action next)
        {
            int n = _core.faces.Count;
            var choices = new List<(string, string, System.Action)>
            {
                ("回 15 血", $"现在 {_hp}/{_maxHp} → {Mathf.Min(_maxHp, _hp + 15)}/{_maxHp}", () => { _hp = Mathf.Min(_maxHp, _hp + 15); ui.SetPlayer(_hp, _maxHp); next(); }),
            };
            if (n < 12) choices.Add(($"你的骰升一阶：d{n} → d{n + 2}", "点数更大，但比较难凑对子", () => UpgradeCore(next)));
            choices.Add(("刻一面", "用骨片把你的骰的一面刻成特殊面或数字", () => Engrave(next)));
            ui.Modal("营火", "火光里你终于能喘口气。只能做一件事：", choices.ToArray());
        }

        /// 打赢这一层：你的骰升级一阶（d6 → d8 → d10 → d12，最多 d12），多出来的面之后可以刻。
        void UpgradeCore(System.Action next)
        {
            int n = _core.faces.Count;
            if (n >= 12) { next(); return; }
            var before = new List<Face>(_core.faces);
            _core.faces.Add(Face.Num(n + 1)); _core.faces.Add(Face.Num(n + 2));
            ShowCore();
            ui.Modal($"你的骰升级：d{n} → d{n + 2}", $"多了 {n + 1} 和 {n + 2} 两面：点数更大，打散点更痛；但面多了，凑对子和顺子会比较难。\n多出来的面可以用骨片刻成别的。");
            ui.AddModalFaceRow(before, DieLook.Core, $"之前：d{n}", 40f);
            ui.AddModalFaceRow(_core.faces, DieLook.Core, $"现在：d{n + 2}", 40f);
            ui.AddModalChoice("好", null, next);
        }

        void PickSpecialDie(string title, string body, System.Action next)
        {
            var owned = _pub.Select(p => p.displayName).ToList();
            var opts = boot.specialDice.Where(d => !owned.Contains(d.displayName)).ToList();
            if (opts.Count == 0) { next(); return; }
            var choices = opts.Select(d => (d.displayName, d.description, (System.Action)(() =>
            {
                int i = _pub.FindIndex(p => p.look == DieLook.Wood);
                if (i >= 0) { _pub[i] = d.Clone(); ShowCore(); next(); return; }
                // 两颗都已经是特殊骰：让你选换掉哪一颗
                var swap = _pub.Select((p, idx) => ($"换掉 {p.displayName}", p.description, (System.Action)(() => { _pub[idx] = d.Clone(); ShowCore(); next(); }))).ToList();
                swap.Add(("算了，不换", null, next));
                ui.Modal($"换上 {d.displayName}", "你的两颗普通骰都已经换成特殊骰了。要换掉哪一颗？", swap.ToArray());
            }))).ToList();
            choices.Add(("不换", "保留普通骰", () => next()));
            ui.Modal(title, body, choices.ToArray());
            // 号码改成小骰面：点数用圆点、骷髅用图案，放在按钮上半部正中间
            for (int k = 0; k < opts.Count && k < ui.LastChoices.Count; k++)
                DiceFaceUI.Strip(ui.LastChoices[k].transform, opts[k].faces, opts[k].look, 56f, new Vector2(.15f, .42f), new Vector2(.85f, .84f), TextAnchor.MiddleCenter);   // 上面留白，不贴木牌边
            if (ui.LastChoices.Count > opts.Count)
                DiceFaceUI.Strip(ui.LastChoices[opts.Count].transform, Face.Numbers(1, 2, 3, 4, 5, 6), DieLook.Wood, 56f, new Vector2(.15f, .42f), new Vector2(.85f, .84f), TextAnchor.MiddleCenter);   // 上面留白，不贴木牌边
        }

        void Engrave(System.Action next)
        {
            var pool = new List<FaceKind> { FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn, FaceKind.Skull };
            var picks = pool.OrderBy(_ => Random.value).Take(3).ToList();
            var choices = picks.Select(k => ($"「{Face.Of(k).Label}」{Face.Name(k)}", Face.Desc(k), (System.Action)(() => ChooseSlot(k, next)))).ToList();
            choices.Add(("刻成数字", "把一面改成你想要的点数（例如多刻一个 6，更容易凑 6-6）", () => ChooseNumber(next)));
            choices.Add(("不刻了", null, next));
            ui.Modal("战利品：一块骨片", "可以刻成你的骰的一个特殊面。先选要刻的面。", choices.ToArray());
        }

        void ChooseNumber(System.Action next)
        {
            ui.Modal("刻成数字", "先选要刻的点数：");
            int max = Mathf.Max(6, _core.faces.Count);
            var nums = new List<Face>(); for (int v = 1; v <= max; v++) nums.Add(Face.Num(v));
            ui.AddModalFaceSlots(nums, DieLook.Core, i =>
            {
                var f = nums[i];
                ui.Modal($"刻上 {f.value}", "点你的骰上要换掉的那一面。");
                ui.AddModalFaceSlots(_core.faces, DieLook.Core, j => { _core.faces[j] = f; ShowCore(); next(); });
            });
        }

        void ChooseSlot(FaceKind k, System.Action next)
        {
            ui.Modal($"刻上「{Face.Of(k).Label}」{Face.Name(k)}", "点你的骰上要换掉的那一格。");
            ui.AddModalFaceSlots(_core.faces, DieLook.Core, i =>
            {
                _core.faces[i] = Face.Of(k);
                ShowCore();
                next();
            });
        }

        void ShowCore()
        {
            ui.SetCoreFaces(_core.faces, _pub);
        }

        void ShowEnemySheet()
        {
            if (_m == null || ui.ModalOpen) return;
            ui.Modal(_m.enemy.displayName, EnemyDice.Sheet(_m.enemy), ("知道了", null, () => ui.CloseModal()));
        }

        void ShowRules()
        {
            ui.Modal("规则", "一回合：掷先手骰（大的先出手，平手算你）→ 后手的人看着对方的骰子再掷 → 掷 3 颗（你的骰 + 2 普通骰）→ 选骰重掷（最多 2 次，第 2 次掉 2 血）→ 点骰子分成「盾」「砸骰」和「招式」→ 出招\n\n" +
                "先手：伤害先打出去；先手打死或击倒他，他这回合就出不了手。\n后手：看得到他掷了什么，还能<b>砸骰</b>——用一颗点数不比它小的骰子砸碎他一颗骰子，拆掉他的招式。小骰子砸不碎大骰子（d6 砸不动 d12）。\n\n血量：会带到下一层，每打赢一层回 6 血。\n你的骰：打赢 Boss（第 2、4 层）升一阶 d6 → d8 → d10 → d12，点数更大，但比较难凑招式。\n营火（第 2、4 层之后）：回 15 血 / 你的骰升一阶 / 刻一面，三选一。\n\n" +
                "他的招式表和特质：点上面的立绘查看。\n\n" +
                "散点：普通攻击，伤害 = 最大一颗（怪物的 +2、+1 是它们自己的特质）\n对子：重击，对子点数 ×2，无视护甲\n顺子：连续的点数，连击 3 下（7-8-9 也算）\n豹子：处决，总点数 ×1.5，击倒一回合\n\n" +
                "盾：点数 = 挡掉的伤害，但不能组招式\n完美格挡：盾刚好等于他的伤害 → 下回合你的骰 +1\n拼招：只有你<b>后手</b>（看得到他的骰子）、又不拿盾时才会拼招：等级高的赢，同级比伤害，输的被打断。你先手时不拼招，你的招式先打出去\n\n" +
                "特殊招式：1-2-3 起手式（下回合多一颗）· 4-5-6 天顺（4+5+12）· 1-1-1 蛇眼（挡下并反弹 10）· 6-6-6 魔王（54，不会被打断）· 两颗骷髅 献祭（自伤 6，敌人 12 真伤）\n\n" +
                "特殊面：" + string.Join("；", new[] { FaceKind.Skull, FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn }.Select(k => $"「{Face.Of(k).Label}」{Face.Name(k)}：{Face.Desc(k)}")),
                ("知道了", null, () => ui.CloseModal()));
        }
    }
}
