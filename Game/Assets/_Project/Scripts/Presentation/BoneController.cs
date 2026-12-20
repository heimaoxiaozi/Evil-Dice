using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DiceCombat.Bone;

namespace DiceCombat
{
    /// 《骨骰地牢》新玩法的流程：首页（锁链骨骰）→ 说明 → 选大招 → 4 场战斗 → 奖励。
    /// 逻辑都在 Core/Bone/BoneGame.cs，这里只管画面：掷 3D 骰子、卡片、意图、按钮。
    public class BoneController : MonoBehaviour
    {
        public CombatBootstrap boot;
        public DiceTray tray;
        public CombatUI ui;
        public Sfx sfx;

        BoneGame g;
        readonly Dictionary<int, DieView> _views = new Dictionary<int, DieView>();
        readonly List<int> _sel = new List<int>();
        bool _busy = true;
        const string SoundKey = "evildice_sound";
        static bool SoundOn => PlayerPrefs.GetInt(SoundKey, 1) == 1;

        public void Begin()
        {
            AudioListener.volume = SoundOn ? 1f : 0f;
            tray.solo = true;
            tray.SetTheme(new Color(.22f, .16f, .12f), new Color(.22f, .16f, .12f));
            ui.onCard = OnCard;
            ui.onStatus = ShowBag;
            ui.onRules = () => Help(false);
            ui.onPortrait = ShowFoe;
            string url = Application.absoluteURL ?? "";
            if (url.Contains("test=fight")) { NewRun("judge"); return; }
            ShowHome();
        }

        // ================= 首页：锁链骨骰 =================
        bool _camSaved; Rect _camRect; Vector3 _camPos; Quaternion _camRot;
        DieView _homeDie; Coroutine _homeSpin;
        void ShowHome()
        {
            ui.ShowBoneHome(null, () => StartCoroutine(LeaveHome()), () => { sfx?.Click(); Help(false); },
                () => SoundOn ? "音效：开" : "音效：关",
                () => { PlayerPrefs.SetInt(SoundKey, SoundOn ? 0 : 1); PlayerPrefs.Save(); AudioListener.volume = SoundOn ? 1f : 0f; sfx?.Click(); });
            var cam = Camera.main;
            if (cam != null && !_camSaved) { _camRect = cam.rect; _camPos = cam.transform.position; _camRot = cam.transform.rotation; _camSaved = true; }
            if (cam != null)
            {
                cam.rect = new Rect(0, CombatUI.HomeTableY0, 1, CombatUI.HomeTableY1 - CombatUI.HomeTableY0);
                cam.transform.SetPositionAndRotation(new Vector3(0, 12.7f, -9.4f), Quaternion.Euler(55f, 0, 0));
            }
            tray.Clear();
            var def = ScriptableObject.CreateInstance<DieDefinition>();
            def.displayName = "骨骰"; def.look = DieLook.Bone;
            def.faces = new List<Face> { Face.Num(6), Face.Num(6), Face.Num(6), Face.Num(6), Face.Num(6), Face.Num(6) };
            _homeDie = tray.Add(def, false, boot.Mat(DieLook.Bone));
            _homeDie.showSym = false; _homeDie.Refresh();
            _homeDie.Body.isKinematic = true;
            _homeDie.transform.localScale = Vector3.one * 2.4f;
            _homeDie.transform.position = tray.transform.TransformPoint(new Vector3(0, 2.2f, 0.4f));
            _homeSpin = StartCoroutine(HomeSpin());
        }
        IEnumerator HomeSpin()
        {
            float t = 0;
            while (_homeDie)
            {
                t += Time.deltaTime;
                _homeDie.transform.rotation = Quaternion.Euler(25f + Mathf.Sin(t * .7f) * 12f, t * 28f, Mathf.Sin(t * .5f) * 10f);
                _homeDie.transform.position = tray.transform.TransformPoint(new Vector3(0, 2.2f + Mathf.Sin(t * 1.3f) * .12f, 0.4f));
                yield return null;
            }
        }
        IEnumerator LeaveHome()
        {
            sfx?.Click(); sfx?.Smash();
            if (_homeSpin != null) StopCoroutine(_homeSpin);
            yield return ui.BreakChains();
            if (_homeDie)   // 锁链断了：骰子掉进黑暗
            {
                _homeDie.Body.isKinematic = false;
                _homeDie.Body.angularVelocity = Random.onUnitSphere * 8f;
                _homeDie.Body.linearVelocity = new Vector3(0, -6f, 0);
                _homeDie.SetSolid(false);
            }
            yield return new WaitForSeconds(.7f);
            tray.Clear(); _homeDie = null;
            ui.HideHome();
            var cam = Camera.main;
            if (cam != null && _camSaved) { cam.rect = _camRect; cam.transform.SetPositionAndRotation(_camPos, _camRot); }
            Help(true);
        }

        // ================= 说明、选大招 =================
        void Help(bool first)
        {
            ui.Modal("怎么玩", "<b>怪物不掷骰</b>：它这回合要做什么，上面一直亮着，还会预告下回合。\n\n" +
                "<b>你掷骰</b>：开局 4 颗——<color=#e8605a>攻</color>、<color=#e8605a>攻</color>、<color=#6fa2e0>防</color>、<color=#b48ae8>魔</color>。以后会拿到重骰（3 4 5 5 6 6）、轻骰（1 1 2 2 3 4），还能刻符文面（暴击、毒、盾、万能）。\n\n" +
                "<b>放进卡片</b>：点骰子，再点卡片，放满马上生效。<b>每张卡一回合只能放一次</b>（基本卡也是）。格子上写着条件，例如「攻≥5」。\n\n" +
                "<color=#e8605a>攻</color>伤害高但会被护甲挡；<color=#6fa2e0>防</color>挡伤害、反弹、陷阱；<color=#b48ae8>魔</color>是魔法伤害（穿甲），还能改骰子、上毒。\n\n" +
                "<b>魂火</b>：挨打、一张卡打出 10 以上、打断、回合结束时没用的骰子（每颗 +1）。满 5 点放大招，一场一次。重掷第 1 次免费，之后每次花 1 魂火。\n\n" +
                "<b>破势</b>：意图写「破势 7」，这回合打它 7 以上就打断。<b>骨锁</b>：放两颗骰子，合计正好那个数字就打开。<b>留骰格</b>：一颗骰子带到下回合。\n\n" +
                "怪物的招式会随机、会看你的状态出招；你每张卡打到它，怒气 +1，满了放大招（提前一回合预告）。",
                (first ? "开始" : "知道了", null, () => { ui.CloseModal(); if (first) PickUlt(); }));
            ui.SetDismissable(!first);
        }
        void PickUlt()
        {
            var opts = BoneData.Ults.Select(kv => (kv.Value.name, kv.Value.desc, (System.Action)(() => { ui.CloseModal(); sfx?.Click(); NewRun(kv.Key); }))).ToArray();
            ui.Modal("选一个大招", "魂火满 5 点可以放，一场一次，每场魂火从 0 开始。", opts);
        }
        void NewRun(string ult)
        {
            g = new BoneGame { ult = ult };
            g.onFloat = OnFloat;
            g.onDieChanged = d => RefreshDie(d);
            g.onNewDie = d => StartCoroutine(SpawnDie(d));
            StartFight();
        }

        // ================= 一场 =================
        void StartFight()
        {
            g.StartFight();
            tray.Clear(); _views.Clear(); _sel.Clear();
            _busy = true;
            RefreshAll();
            ui.SetButtons();
            var f = g.Def; var e = g.foe;
            string af = e.affix != null ? $"\n\n词缀「{BoneData.Affixes[e.affix].name}」：{BoneData.Affixes[e.affix].desc}" : "";
            ui.Modal($"第 {g.stage + 1} 场 · {f.name}", $"{f.intro}{af}\n\n{f.name}：{f.hp} 血", ("开打", null, () => { ui.CloseModal(); sfx?.Enemy(f.sound, "roar"); StartCoroutine(Turn()); }));
        }

        DieDefinition DefFor(BagDie b)
        {
            var def = ScriptableObject.CreateInstance<DieDefinition>();
            def.displayName = b.Name + "骰";
            def.look = Look(b.t);
            var faces = b.Faces; var sym = SymOf(b.t);
            def.faces = new List<Face>();
            for (int i = 0; i < 6; i++) { var f = Face.Num(faces[i], sym); f.tag = b.runes[i]; def.faces.Add(f); }
            return def;
        }
        static DieLook Look(BType t) => t == BType.Atk ? DieLook.Atk : t == BType.Def ? DieLook.Def : DieLook.Mag;
        static Sym SymOf(BType t) => t == BType.Atk ? DiceCombat.Sym.Atk : t == BType.Def ? DiceCombat.Sym.Def : DiceCombat.Sym.Mag;
        DieView MakeView(DieDefinition def)
        {
            var v = tray.Add(def, false, boot.Mat(def.look));
            v.showSym = false; v.onClick = OnDieClicked; v.Refresh();
            return v;
        }

        IEnumerator Turn()
        {
            _busy = true; _sel.Clear(); ui.SetButtons();
            var stash = g.stash;
            var roll = g.BeginTurn();
            tray.Clear(); _views.Clear();
            var rolled = new List<(BagDie b, DieView v)>();
            foreach (var b in roll) rolled.Add((b, MakeView(DefFor(b))));
            DieView stashView = null;
            if (stash != null) stashView = MakeView(DefFor(stash.bag ?? new BagDie(stash.type)));
            var all = rolled.Select(x => x.v).ToList(); if (stashView) all.Add(stashView);
            sfx?.Roll(all.Count);
            bool done = false; yield return tray.Throw(all, () => done = true);
            while (!done) yield return null;
            g.ApplyRoll(rolled.Select(x => (x.b, Mathf.Clamp(x.v.TopIndex(), 0, 5))).ToList());
            for (int i = 0; i < rolled.Count; i++) _views[g.dice[i].id] = rolled[i].v;
            if (stashView) _views[stash.id] = stashView;
            foreach (var d in g.dice) RefreshDie(d);
            _busy = false;
            RefreshAll();
            yield return tray.Arrange();
            if (g.turn == 1 && g.stage == 0) ui.SetHint("点骰子 → 点卡片，放满马上生效。");
        }

        IEnumerator SpawnDie(BDie d)
        {
            var b = new BagDie(d.type);
            var v = MakeView(DefFor(b));
            _views[d.id] = v;
            bool done = false; yield return tray.Throw(new List<DieView> { v }, () => done = true);
            while (!done) yield return null;
            RefreshDie(d); RefreshAll();
        }

        void RefreshDie(BDie d)
        {
            if (!_views.TryGetValue(d.id, out var v) || !v) return;
            var f = Face.Num(d.val, SymOf(d.type)); f.tag = d.rune;
            var top = v.TopFace;
            if (top.value != d.val || (top.tag ?? "") != d.rune) v.SetOverride(f);
            v.sealedDie = d.locked;
            v.selected = _sel.Contains(d.id);
            bool show = !d.used;
            if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show);
            v.Refresh();
        }
        void SyncDice()
        {
            foreach (var d in g.dice) RefreshDie(d);
            if (g.stash != null && _views.TryGetValue(g.stash.id, out var sv) && sv) sv.gameObject.SetActive(false);
            StartCoroutine(tray.Arrange());
        }

        // ================= 点骰子、点卡片 =================
        void OnDieClicked(DieView v)
        {
            if (_busy || ui.ModalOpen) return;
            var id = _views.FirstOrDefault(kv => kv.Value == v).Key;
            var d = g.Die(id); if (d == null || d.used) return;
            if (d.locked) { ui.SetHint("这颗被骨锁锁住了，这回合用不了。"); SealFx.Rattle(v); return; }
            sfx?.Click();
            if (!_sel.Remove(id)) _sel.Add(id);
            ui.SetHint(_sel.Count > 0 ? (string.IsNullOrEmpty(d.rune) ? "" : $"「{d.rune}」{BoneData.Runes[d.rune]}。") + "点一张卡放进去，或按「重掷」。" : "");
            SyncDice(); RefreshCards();
        }

        void OnCard(string id)
        {
            if (_busy || ui.ModalOpen || g == null) { if (!string.IsNullOrEmpty(id) && g != null) ShowCard(id); return; }
            if (id == BoneGame.StashId)
            {
                if (g.stash != null) { ui.SetHint("留骰格已经有一颗了。"); return; }
                if (_sel.Count != 1) { ui.SetHint("选一颗骰子，再点留骰格：它会带到下回合。"); return; }
                var d = g.Die(_sel[0]);
                if (g.PutStash(d)) { _sel.Clear(); ui.SetHint($"留下 {d.Text}，下回合还在。"); sfx?.Play("padlock", .4f); }
                SyncDice(); RefreshAll(); return;
            }
            if (_sel.Count == 0)
            {
                if (g.TakeBack(id)) { ui.SetHint("拿回来了。"); SyncDice(); RefreshAll(); }
                else ShowCard(id);
                return;
            }
            int hpBefore = g.foe.hp;
            bool fired = g.Place(id, _sel, out var msg);
            if (msg != null) ui.SetHint(msg); else if (!fired) ui.SetHint("还差格子没放满。");
            if (fired)
            {
                ui.SetLog(g.log);
                if (g.foe.hp < hpBefore) { sfx?.Hit(hpBefore - g.foe.hp >= 12); ui.Shake(hpBefore - g.foe.hp >= 12 ? 14 : 6); sfx?.Enemy(g.Def.sound, "hurt", .7f); }
                else sfx?.Block();
                ui.SetHint("");
            }
            SyncDice(); RefreshAll();
            if (g.foe.hp <= 0) StartCoroutine(Killed(false));
        }

        void ShowCard(string id)
        {
            if (ui.ModalOpen) return;
            if (id == BoneGame.StashId) { ui.Modal("留骰格", "选一颗骰子再点这里，它会留到下回合（不用重掷）。\n小心：食尸鬼会吃掉你留的骰子。", ("知道了", null, () => ui.CloseModal())); ui.SetDismissable(true); return; }
            var c = g?.Card(id) ?? BoneData.Cards.GetValueOrDefault(id);
            if (c == null) return;
            string school = c.school != null ? "流派：" + BoneData.School[c.school] : id == BoneGame.LockId ? "骨锁：不算卡片次数" : "基本卡";
            ui.Modal(c.name, $"{c.desc}\n\n格子：{string.Join("、", c.slots.Select(s => s.Label))}\n{school}。每张卡一回合放一次。", ("知道了", null, () => ui.CloseModal()));
            ui.SetDismissable(true);
        }

        void Reroll()
        {
            if (_busy) return;
            if (_sel.Count == 0) { ui.SetHint("先点选要重掷的骰子。"); return; }
            if (!g.PayReroll()) { ui.SetHint("没有魂火了，不能再重掷。"); return; }
            StartCoroutine(RerollCo(_sel.ToList()));
        }
        IEnumerator RerollCo(List<int> ids)
        {
            _busy = true; _sel.Clear(); ui.SetButtons();
            var vs = new List<(BDie d, DieView v)>();
            foreach (var id in ids) { var d = g.Die(id); if (d != null && _views.TryGetValue(id, out var v) && v) { v.ClearOverride(); v.selected = false; v.Refresh(); vs.Add((d, v)); } }
            bool done = false; yield return tray.Throw(vs.Select(x => x.v).ToList(), () => done = true);
            while (!done) yield return null;
            foreach (var (d, v) in vs) { g.ApplyReroll(d, Mathf.Clamp(v.TopIndex(), 0, 5)); RefreshDie(d); }
            _busy = false;
            ui.SetLog($"重掷了 {vs.Count} 颗");
            RefreshAll();
        }

        void Ult()
        {
            if (_busy || !g.CanUlt) return;
            int before = g.foe.hp;
            g.Ultimate(); sfx?.Bell(); ui.SparkFx(.55f);
            ui.SetLog(g.log);
            SyncDice(); RefreshAll();
            if (g.foe.hp < before) { sfx?.Hit(true); ui.Shake(16); }
            if (g.foe.hp <= 0) StartCoroutine(Killed(false));
        }

        void EndTurn()
        {
            if (_busy) return;
            StartCoroutine(EndTurnCo());
        }
        IEnumerator EndTurnCo()
        {
            _busy = true; _sel.Clear(); ui.SetButtons(); ui.SetHint("");
            int hp0 = g.hp;
            g.lastHurt = 0;
            bool dead = g.EndTurn();
            ui.SetLog(g.log);
            SyncDice();
            if (!dead) { sfx?.Enemy(g.Def.sound, "attack"); yield return new WaitForSeconds(.25f); }
            if (g.hp < hp0) { sfx?.Hurt(); ui.Shake(12); ui.Flash(new Color(.8f, .1f, .05f)); }
            RefreshAll();
            yield return new WaitForSeconds(.6f);
            if (dead) { yield return Killed(true); yield break; }
            if (g.hp <= 0) { Lose(); yield break; }
            yield return Turn();
        }

        IEnumerator Killed(bool newTurnIfRevived)
        {
            _busy = true; ui.SetButtons();
            if (!g.ConfirmKill())
            {
                ui.SetLog(g.log); RefreshAll(); sfx?.Enemy(g.Def.sound, "roar");
                yield return new WaitForSeconds(.6f);
                if (newTurnIfRevived) yield return Turn(); else { _busy = false; RefreshAll(); }
                yield break;
            }
            sfx?.Enemy(g.Def.sound, "die"); sfx?.Play("kill", .8f);
            yield return new WaitForSeconds(.9f);
            Win();
        }

        void Win()
        {
            sfx?.Win();
            SaveBest(g.stage + 1, true);
            if (g.LastStage)
            {
                ui.Modal("通关！", $"骨王倒下了。剩 {g.hp} 血。\n\n你的卡：{string.Join("、", g.cards.Select(c => BoneData.Cards[c].name))}",
                    ("再下一次地牢", null, () => { ui.CloseModal(); PickUlt(); }));
                return;
            }
            var rw = g.Rewards();
            ui.Modal("赢了！挑一样", $"回了 8 血（{g.hp}/{g.maxHp}）。", rw.Select(r => (r.title, r.sub, (System.Action)(() => { ui.CloseModal(); r.take(); g.stage++; StartFight(); }))).ToArray());
        }
        void Lose()
        {
            SaveBest(g.stage, false);
            ui.Modal("你倒下了", $"倒在第 {g.stage + 1} 场：{g.foe.name}。", ("再来一次", null, () => { ui.CloseModal(); PickUlt(); }));
        }
        void SaveBest(int cleared, bool won)
        {
            int best = PlayerPrefs.GetInt("bone_best_n", 0);
            if (cleared > best)
            {
                PlayerPrefs.SetInt("bone_best_n", cleared);
                PlayerPrefs.SetString("bone_best", cleared >= BoneData.Foes.Count ? "通关骨王" : $"打过第 {cleared} 场（{BoneData.Foes[Mathf.Clamp(cleared - 1, 0, BoneData.Foes.Count - 1)].name}）");
                PlayerPrefs.Save();
            }
        }

        // ================= 画面更新 =================
        void OnFloat(string s, FloatKind k)
        {
            switch (k)
            {
                case FloatKind.Damage: ui.Float(s, new Color(1f, .48f, .42f), .9f, 64); break;
                case FloatKind.Magic: ui.Float(s, new Color(.8f, .62f, 1f), .9f, 64); break;
                case FloatKind.Big: ui.Float(s, new Color(1f, .83f, .4f), .82f, 76); break;
                case FloatKind.Shield: ui.Float(s, new Color(.5f, .7f, 1f), .76f, 54); break;
                case FloatKind.Poison: ui.Float(s, new Color(.62f, .82f, .42f), .88f, 52); break;
                case FloatKind.Hurt: ui.Float(s, new Color(1f, .35f, .3f), .76f, 70); break;
                default: ui.Float(s, Color.white, .8f, 52); break;
            }
        }

        void RefreshAll()
        {
            if (g == null || g.foe == null) return;
            var e = g.foe; var f = e.def;
            var tags = new List<string>();
            if (e.minion > 0) tags.Add($"<color=#cccccc>骷髅 {e.minion}</color>");
            if (e.poison > 0) tags.Add($"<color=#9ed06a>中毒 {e.poison}{(e.plague ? "·瘟疫" : "")}</color>");
            if (e.frozen) tags.Add("<color=#9cd4ff>冰冻</color>");
            if (e.affix != null) tags.Add($"<color=#ffb070>{BoneData.Affixes[e.affix].name}</color>");
            if (e.phase2) tags.Add("<color=#ff8a6a>狂怒</color>");
            tags.Add($"<color=#ff9a7a>怒 {new string('▮', e.rage)}{new string('▯', e.rageMax - e.rage)}</color>");
            string floor = $"第 {g.stage + 1} 场 / {BoneData.Foes.Count}" + (f.elite ? " · 精英" : f.boss ? " · Boss" : "") + $" · 回合 {g.turn}";
            var tint = f.boss ? new Color(.6f, .45f, .2f) : f.elite ? new Color(.3f, .5f, .35f) : new Color(.45f, .4f, .3f);
            ui.SetFoe(e.name, floor, f.portrait, tint, e.hp, e.max, e.armor, string.Join(" ", tags));
            ui.SetTopRight($"骰子 {g.bag.Count} · 护符 {g.charms.Count}");
            // 意图
            var it = g.Intents;
            string head = string.Join(" + ", it.Select(m => m.txt));
            var subs = new List<string>();
            foreach (var m in it) if (!string.IsNullOrEmpty(m.sub)) subs.Add(m.sub);
            var brk = it[0].brk;
            if (brk > 0) subs.Add(g.broken ? "<color=#3a7a2a><b>已打断！</b></color>" : $"<color=#8a2a1a><b>破势 {brk}</b></color>：这回合打它 {brk} 以上就打断（已打 {g.dmgTurn}）");
            ui.SetIntent(g.broken && brk > 0 ? "<color=#888888>" + head + "</color>" : head, string.Join("\n", subs));
            ui.SetNext("下回合：" + string.Join(" + ", e.nxt.Select(m => m.txt)) + (e.rage >= e.rageMax ? "　<color=#ff8a6a>怒气满了！</color>" : ""));
            // 你
            string soul = new string('●', g.soul) + new string('○', 5 - g.soul);
            ui.SetPlayerBar(Mathf.Max(0, g.hp), g.maxHp, $"<color=#ffc070>　魂火 {soul}</color>");
            var mt = new List<string>();
            if (g.shield > 0) mt.Add($"<color=#8fb8ec>盾 {g.shield}</color>");
            if (g.trap > 0) mt.Add($"陷阱 {g.trap}");
            if (g.reflect > 0) mt.Add($"反弹 ×{g.reflect:0.#}");
            if (g.pPoison > 0) mt.Add($"<color=#9ed06a>中毒 {g.pPoison}</color>");
            if (g.curse > 0) mt.Add($"<color=#c79cff>诅咒 {g.curse}</color>");
            if (g.lockNext > 0) mt.Add("<color=#aaaaaa>下回合锁骰</color>");
            if (g.ultOn) mt.Add("<color=#ffb050>审判 ×2</color>");
            foreach (var c in g.charms) mt.Add($"<color=#e0b45c>{BoneData.Charms[c].name}</color>");
            ui.SetPlayerStatus(string.Join("　", mt));
            RefreshCards();
            // 预览
            int left = g.LeftDice;
            ui.SetPreview(_busy ? "" : left > 0 ? $"盘上还有 {left} 颗骰子" : "骰子都用完了，按「结束回合」");
            if (_busy) ui.SetButtons();
            else
            {
                var u = BoneData.Ults[g.ult];
                ui.SetButtons(("重掷", g.RerollCostText, false, Reroll),
                              (u.name, g.ultFight ? "这场用过了" : $"魂火 {g.soul}/5", false, Ult),
                              ("结束回合", left > 0 ? $"剩 {left} 颗 → 魂火 +{left}" : "他出手", true, EndTurn));
            }
        }

        static Sym SlotSym(char t) => t == 'a' ? DiceCombat.Sym.Atk : t == 'd' ? DiceCombat.Sym.Def : t == 'm' ? DiceCombat.Sym.Mag : DiceCombat.Sym.None;
        static Color KindCol(char k) => k switch { 'a' => new Color(.5f, .17f, .13f), 'd' => new Color(.18f, .28f, .46f), 'm' => new Color(.33f, .19f, .47f), _ => new Color(.4f, .3f, .15f) };

        void RefreshCards()
        {
            if (g == null || g.foe == null) return;
            var list = new List<CombatUI.CardView>();
            var sel = _sel.Select(g.Die).Where(d => d != null).ToList();
            foreach (var id in g.CardIds())
            {
                var c = g.Card(id); if (c == null) continue;
                var f = g.fill.TryGetValue(id, out var ff) ? ff : null;
                var cv = new CombatUI.CardView { id = id, title = c.name, text = c.desc, col = id == BoneGame.LockId ? new Color(.45f, .33f, .1f) : c.basic ? new Color(.26f, .21f, .17f) : KindCol(c.kind), slotLabels = new List<string>() };
                for (int i = 0; i < c.slots.Length; i++)
                {
                    var d = f != null && f[i] != 0 ? g.Die(f[i]) : null;
                    cv.slots.Add((SlotSym(c.slots[i].t), d != null ? g.Eff(d).ToString() : null));
                    cv.slotLabels.Add(c.slots[i].Label);
                }
                bool usedUp = g.used.Contains(id);
                cv.lit = !_busy && !usedUp;
                cv.on = !usedUp && sel.Count > 0 && sel.Any(d => g.CanTake(id, d));
                if (usedUp) cv.text = "这回合用过了";
                else if (c.school != null) cv.title = $"{c.name}<size=18>  {BoneData.School[c.school]}</size>";
                list.Add(cv);
            }
            var st = new CombatUI.CardView { id = BoneGame.StashId, title = "留骰格", col = new Color(.2f, .17f, .14f), lit = !_busy && g.stash == null, slotLabels = new List<string> { "任" } };
            st.slots.Add((DiceCombat.Sym.None, g.stash != null ? g.stash.val.ToString() : null));
            st.text = g.stash != null ? $"留着 {g.stash.Text}，下回合还在" : "放一颗，带到下回合";
            st.on = g.stash == null && sel.Count == 1;
            list.Add(st);
            ui.SetCards(list);
        }

        // ================= 看资料 =================
        void ShowBag()
        {
            if (g == null || ui.ModalOpen) return;
            string bag = string.Join("\n", g.bag.Select(b => $"·\u00A0{b.Name}骰：{string.Join(" ", b.Faces.Select((v, i) => v + (b.runes[i] ?? "")))}"));
            string cards = string.Join("\n", g.cards.Select(c => $"·\u00A0{BoneData.Cards[c].name}：{BoneData.Cards[c].desc}"));
            string charms = g.charms.Count == 0 ? "还没有（精英会掉）" : string.Join("\n", g.charms.Select(c => $"·\u00A0{BoneData.Charms[c].name}：{BoneData.Charms[c].desc}"));
            var u = BoneData.Ults[g.ult];
            ui.Modal("你的骰子和招式", $"<b>骰子</b>\n{bag}\n\n<b>招式卡</b>（最多 5 张）\n{cards}\n\n<b>护符</b>\n{charms}\n\n<b>大招</b>：{u.name}——{u.desc}", ("知道了", null, () => ui.CloseModal()));
            ui.SetDismissable(true);
        }
        void ShowFoe()
        {
            if (g == null || g.foe == null || ui.ModalOpen) return;
            var e = g.foe; var f = e.def;
            string moves = string.Join("\n", f.moves.Select(m => $"·\u00A0{m.txt}" + (m.sub != null ? $"（{m.sub}）" : "")));
            string lk = e.lockNow != null ? $"\n\n<b>骨锁 {e.lockNow.n}</b>：{e.lockNow.txt}" : "";
            string af = e.affix != null ? $"\n\n<b>词缀 {BoneData.Affixes[e.affix].name}</b>：{BoneData.Affixes[e.affix].desc}" : "";
            ui.Modal(f.name, $"{f.intro}\n\n<b>招式</b>\n{moves}\n·\u00A0拼命：{f.desperate?.txt}\n·\u00A0怒气大招：{f.ult.txt}{lk}{af}", ("知道了", null, () => ui.CloseModal()));
            ui.SetDismissable(true);
        }
    }
}
