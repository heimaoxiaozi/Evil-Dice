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

        // 一场 / 一回合的状态
        CombatModel _m;
        Phase _phase;
        int _rerolls;
        readonly HashSet<int> _sel = new HashSet<int>(), _block = new HashSet<int>(), _sealed = new HashSet<int>();
        bool Tutorial => _enemyIdx == 0 && _m != null && _m.turn <= 2;

        public void Begin()
        {
            _core = boot.coreDie.Clone();
            _pub.Clear(); _pub.Add(boot.publicDie.Clone()); _pub.Add(boot.publicDie.Clone());
            ui.onRules = ShowRules;
            ui.SetPlayer(_hp, _maxHp);
            ShowCore();
            PickSpecialDie("骰子战斗",
                "你只有一颗本命骰（羊皮色），和两颗黑木公骰。\n敌人会先亮出意图；掷骰、选骰重掷，凑出的牌型就是招式。任何骰子都能拿去当盾，但就不能组招式。\n\n先挑一颗特殊骰带进墓窖，换掉一颗公骰：",
                () => StartFight(0));
        }

        // —— 一场 ——
        void StartFight(int i)
        {
            _enemyIdx = i;
            var e = boot.enemies[i];
            _m = new CombatModel(_hp, _maxHp, e);
            ui.SetEnemy(e, _m.enemyHp, _m.enemyArmor);
            ui.SetLog(""); ui.SetPreview("");
            tray.Clear();
            _phase = Phase.Intro;
            ui.Modal($"{e.floorName}：{e.displayName}", e.intro, ("战斗", null, () => { ui.CloseModal(); sfx.Enemy(e.id, "roar"); NextTurn(); }));
        }

        void NextTurn()
        {
            _m.turn++;
            _sel.Clear(); _block.Clear(); _sealed.Clear(); _rerolls = 0;
            tray.Clear();
            _phase = Phase.Intent;
            RefreshTop();
            ui.SetLog(""); ui.SetPreview("");
            ui.SetHint(Tutorial ? "上面是敌人这回合要做的事。按<b>掷骰</b>。" : "看清他的意图，再掷骰。");
            ui.SetButtons(("掷骰", null, true, Roll));
        }

        void RefreshTop()
        {
            ui.SetEnemy(_m.enemy, _m.enemyHp, _m.enemyArmor);
            ui.SetPlayer(_m.hp, _m.maxHp);
            ui.SetIntent(_m.enemyStunned ? "他倒在地上，这回合不能行动" : "意图：" + CombatModel.IntentText(_m.Current));
            ui.SetNext(_m.seeNext ? "下回合：" + CombatModel.IntentText(_m.Intent(_m.turn)) : "");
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
            if (sk > 0) { _m.hp -= 2 * sk; msg.Add($"掷到骷髅，你自伤 {2 * sk}"); ui.Float($"-{2 * sk}", new Color(1f, .4f, .35f), .36f); sfx.Hurt(); }
            if (thrown.Any(d => d.TopFace.kind == FaceKind.Eye)) { _m.seeNext = true; msg.Add("<b>窥视</b>：你看到了他下一回合的打算"); }

            if (first)
            {
                // 完美格挡：本命骰 +1
                if (_m.perfectNext)
                {
                    _m.perfectNext = false;
                    var c = tray.Dice[0]; var f = c.TopFace;
                    if (f.IsNumber && f.value < 6)
                    {
                        int target = _core.faces.FindIndex(x => x.IsNumber && x.value == f.value + 1);
                        if (target >= 0) { tray.ShowFace(c, target); msg.Add("<b>完美格挡</b>：本命骰 +1"); ui.Float("+1", new Color(1f, .85f, .4f), .5f); }
                    }
                }
                // 暴食：第 2、4 回合封印一颗公骰
                if (_m.enemy.trait == EnemyTrait.Gluttony && (_m.turn == 2 || _m.turn == 4) && !_m.enemyStunned)
                {
                    var cand = Enumerable.Range(1, tray.Dice.Count - 1).ToList();
                    int si = cand[Random.Range(0, cand.Count)];
                    _sealed.Add(si); tray.Dice[si].sealedDie = true; tray.Dice[si].Refresh();
                    sfx.Enemy(_m.enemy.id, "eat");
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
            ui.SetHint((string.IsNullOrEmpty(pre) ? "" : pre + "\n") + (Tutorial
                ? "点骰子把它变成<b>盾</b>（点数 = 格挡），剩下的组成招式。\n拿了盾：两边都打中。<b>一颗盾都不拿</b>：和他<b>拼招</b>，强的打断弱的。"
                : "点骰子切换成<b>盾</b>，再按<b>出招</b>。"));
            ui.SetButtons(("出招", null, true, () => StartCoroutine(Fight())));
        }

        void OnDieClicked(DieView d)
        {
            int i = d.index;
            var f = d.TopFace;
            if (!f.IsNumber) ui.SetLog($"「{f.Label}」{Face.Name(f.kind)}：{Face.Desc(f.kind)}");
            if (_sealed.Contains(i)) { ui.SetHint("这颗被封印了，这回合不能用。"); return; }
            if (_phase == Phase.Keep) { if (!_sel.Remove(i)) _sel.Add(i); d.selected = _sel.Contains(i); }
            else if (_phase == Phase.Assign) { if (!_block.Remove(i)) _block.Add(i); d.blocked = _block.Contains(i); }
            else return;
            d.Refresh();
            StartCoroutine(tray.Arrange());
            UpdatePreview();
        }

        List<Face> Faces() => tray.Dice.Select(d => d.TopFace).ToList();
        IEnumerable<int> AttackIdx() => Enumerable.Range(0, tray.Dice.Count).Where(i => !_block.Contains(i) && !_sealed.Contains(i));

        void UpdatePreview()
        {
            var faces = Faces();
            var mv = MoveEval.Best(faces, AttackIdx());
            int blk = _block.Sum(i => faces[i].IsNumber ? faces[i].value : faces[i].kind == FaceKind.Wild ? 6 : 0);
            var it = _m.Current;
            string s = mv == null ? "没有出招" : $"{(mv.special ? "★ " : "")}{mv.name} {mv.DamageText}  <size=26>{mv.RankLabel}{(mv.pierce ? "·无视护甲" : "")}{(mv.stun ? "·击倒" : "")}</size>";
            if (blk > 0) s += $"   <color=#9cc4ff>盾 {blk}{(it.kind == IntentKind.Attack && !_m.enemyStunned && blk == _m.TotalIncoming(it) ? " ★完美" : "")}</color>";
            if (_phase == Phase.Assign && it.kind == IntentKind.Attack && !_m.enemyStunned)
                s += _block.Count > 0 ? "\n<size=24><color=#9a8f86>有拿盾：不拼招，两边都打中</color></size>" : "\n<size=24><color=#9a8f86>没拿盾：会和他拼招</color></size>";
            ui.SetPreview(s);
            // 没用到的骰子变暗
            var used = mv?.used ?? new List<int>();
            for (int i = 0; i < tray.Dice.Count; i++)
            {
                var d = tray.Dice[i];
                d.dimmed = _phase == Phase.Assign && !_block.Contains(i) && !used.Contains(i);
                d.Refresh();
            }
        }

        // —— 出招 ——
        IEnumerator Fight()
        {
            _phase = Phase.Busy; ui.SetButtons(); ui.SetHint("");
            var faces = Faces();
            int hpBefore = _m.hp;
            var intent = _m.Current;
            bool enemyActs = !_m.enemyStunned;
            var r = _m.Resolve(faces, _block, _sealed);

            var atkDice = AttackIdx().Select(i => tray.Dice[i]).ToList();
            if (r.clash) { sfx.Clash(); ui.Float("拼招！", new Color(1f, .9f, .7f), .62f, 90); ui.Flash(new Color(1f, .6f, .3f)); ui.SparkFx(.62f); ui.Narrate(Pick(NarrClash)); UIKit.Vibrate(); }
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
            yield return new WaitForSeconds(.25f);
            if (enemyActs && _m.enemyHp > 0)
            {
                if (intent.kind == IntentKind.Attack) sfx.Enemy(_m.enemy.id, "attack");
                else if (intent.kind == IntentKind.Buff && _m.enemy.id == "ghoul") sfx.Enemy("ghoul", "eat");
                else sfx.Block();
            }
            if (r.blocked > 0) { sfx.Block(); ui.Float($"格挡 {r.blocked}", new Color(.6f, .77f, 1f), .5f, 54); }
            if (r.taken > 0) { sfx.Hurt(); ui.ClawFx(); ui.Float($"-{r.taken}", new Color(1f, .4f, .35f), .36f); ui.Flash(new Color(.8f, .1f, .1f)); if (r.taken >= 10) { ui.Shake(24); UIKit.Vibrate(); } }
            if (r.perfect) { sfx.Perfect(); ui.StarFx(.44f); ui.Narrate(Pick(NarrPerfect)); ui.Float("完美格挡！", new Color(1f, .85f, .4f), .44f, 60); }

            ui.SetLog(string.Join("\n", r.lines));
            RefreshTop();
            _hp = _m.hp;
            if (_m.hp <= 0) { yield return new WaitForSeconds(.6f); Lose(); yield break; }
            if (_m.enemyHp <= 0) { sfx.Enemy(_m.enemy.id, "die"); ui.Narrate(Pick(NarrKill)); yield return new WaitForSeconds(.8f); Win(); yield break; }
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

        void Win()
        {
            sfx.Win();
            _hp = Mathf.Min(_maxHp, _m.hp + 8);
            ui.SetPlayer(_hp, _maxHp);
            if (_enemyIdx >= boot.enemies.Count - 1)
            {
                ui.Modal("这一层安静了", "里程碑 1 到这里结束。\n请告诉 Claude：骰子的手感、镜头、按钮位置、哪里卡、哪里不清楚。",
                    ("再玩一次", null, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex)));
                return;
            }
            PickSpecialDie("战利品：一颗骰子", "你回了 8 点血。从它的巢穴里找到的，可以换掉一颗公骰。", Engrave);
        }

        void PickSpecialDie(string title, string body, System.Action next)
        {
            var owned = _pub.Select(p => p.displayName).ToList();
            var opts = boot.specialDice.Where(d => !owned.Contains(d.displayName)).ToList();
            if (opts.Count == 0) { next(); return; }
            var choices = opts.Select(d => (d.displayName + "　" + string.Join(" ", d.faces.Select(f => f.Label)), d.description, (System.Action)(() =>
            {
                int i = _pub.FindIndex(p => p.look == DieLook.Wood);
                if (i >= 0) _pub[i] = d.Clone();
                ShowCore(); next();
            }))).ToList();
            choices.Add(("不换", "保留普通公骰", () => next()));
            ui.Modal(title, body, choices.ToArray());
        }

        void Engrave()
        {
            var pool = new List<FaceKind> { FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn, FaceKind.Skull };
            var picks = pool.OrderBy(_ => Random.value).Take(3).ToList();
            var choices = picks.Select(k => ($"「{Face.Of(k).Label}」{Face.Name(k)}", Face.Desc(k), (System.Action)(() => ChooseSlot(k)))).ToList();
            choices.Add(("不刻了", null, () => StartFight(_enemyIdx + 1)));
            ui.Modal("战利品：一块骨片", "可以刻成本命骰的一个特殊面。先选要刻的面。", choices.ToArray());
        }

        void ChooseSlot(FaceKind k)
        {
            ui.Modal($"刻上「{Face.Of(k).Label}」{Face.Name(k)}", "点你本命骰上要换掉的那一格。");
            ui.AddModalSlots(_core.faces.Select(f => f.Label).ToList(), i =>
            {
                _core.faces[i] = Face.Of(k);
                ShowCore();
                StartFight(_enemyIdx + 1);
            });
        }

        void ShowCore()
        {
            ui.SetCore($"本命骰：{string.Join(" ", _core.faces.Select(f => f.Label))}   公骰：{string.Join("、", _pub.Select(p => p.displayName))}");
        }

        void ShowRules()
        {
            ui.Modal("规则", "一回合：看意图 → 掷 3 颗（本命骰 + 2 公骰）→ 选骰重掷（最多 2 次，第 2 次掉 2 血）→ 点骰子分成「盾」和「招式」→ 出招\n\n" +
                "散点：普通攻击，伤害 = 最大一颗\n对子：重击，对子点数 ×2，无视护甲\n顺子：连击 3 下\n豹子：处决，总点数 ×1.5，击倒一回合\n\n" +
                "盾：点数 = 挡掉的伤害，但不能组招式\n完美格挡：盾刚好等于他的伤害 → 下回合本命骰 +1\n拼招：不拿盾时和他对撞，等级高的赢，同级比伤害，输的被打断\n\n" +
                "特殊招式：1-2-3 起手式（下回合多一颗）· 4-5-6 天顺（4+5+12）· 1-1-1 蛇眼（挡下并反弹 10）· 6-6-6 魔王（54，不会被打断）· 两颗骷髅 献祭（自伤 6，敌人 12 真伤）\n\n" +
                "特殊面：" + string.Join("；", new[] { FaceKind.Skull, FaceKind.Boom, FaceKind.Eye, FaceKind.Wild, FaceKind.Thorn }.Select(k => $"「{Face.Of(k).Label}」{Face.Name(k)}：{Face.Desc(k)}")),
                ("知道了", null, () => ui.CloseModal()));
        }
    }
}
