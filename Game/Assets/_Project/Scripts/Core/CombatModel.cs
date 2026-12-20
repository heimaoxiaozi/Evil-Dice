using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 一场战斗的数值状态与结算（不碰画面，方便以后测试和调数值）。
    public class CombatModel
    {
        public int hp, maxHp;
        public EnemyDefinition enemy;
        public int enemyHp, enemyArmor, turn;
        public bool enemyStunned, stunNext, extraNextTurn, perfectNext, seeNext;
        readonly Dictionary<int, IntentDef> _rolled = new Dictionary<int, IntentDef>();

        public CombatModel(int hp, int maxHp, EnemyDefinition e)
        {
            this.hp = hp; this.maxHp = maxHp; enemy = e;
            enemyHp = e.maxHp; enemyArmor = e.baseArmor;
        }

        /// 本回合敌人掷骰得出的招式（没掷骰时为 null）。
        public IntentDef rolled;
        /// 本回合你是否先手（先手骰比较大）。
        public bool playerFirst;
        public HashSet<string> charms = new HashSet<string>();   // 你带着的护符
        public int coreSides = 6;                                // 你的骰是几面骰（大骰专属招式用）
        public bool playerRush, enemyRush;   // 抢攻：赢了先手骰选先出手，这回合伤害 +2
        public const int RushBonus = 2;

        // —— 恶魔看穿：连续用同一个特殊招式（只用基本招式不算）伤害打折，换一招就重置 ——
        public string lastMove; public int repeat;   // 上一招、已经连续用了几次
        public int mana;                             // 魔力（这一场；聚魔 / 魔骰存进来，放法术花掉）
        public int carryShield;                      // 铁壁：留到这回合的盾
        public int RepeatCount(Plan p) => p != null && p.main != null && p.main == lastMove ? repeat : 0;
        public float FatigueMul(Plan p)
        {
            int n = RepeatCount(p);
            if (n <= 0) return 1f;
            if (enemy.id == "gambler") return n >= 2 ? 0f : .4f;   // 庄家规矩：看穿得更快，第 3 次直接打断
            return n >= 2 ? .4f : .7f;
        }
        public static string FatigueLabel(float mul) => mul <= 0 ? "被庄家打断" : $"-{Mathf.RoundToInt((1 - mul) * 100)}%";

        // —— 后期精英和 Boss 的克制特质 ——
        public static string CounterText(string id) => id switch
        {
            "nun" => "圣痕：你每掷出一个 6 或 Joker，她回 3 血。",
            "knight" => "盾墙：斩击（基本攻击）打他 -30%；连携招式每一下 +2。",
            "dealer" => "看牌：三连斩、处刑打他伤害减半。",
            "gambler" => "庄家规矩：恶魔看穿更快——同一招第 2 次 -60%，第 3 次直接被打断。",
            _ => null,
        };
        /// 克制特质改招式的伤害；返回说明（没有改动回 null）
        public string CounterMod(List<Plan.Hit> hits)
        {
            string id = enemy.id, note = null;
            for (int i = 0; i < hits.Count; i++)
            {
                var h = hits[i];
                if (id == "knight" && h.src == "斩击") { h.dmg = Mathf.Max(1, (int)System.Math.Round(h.dmg * .7)); note = "盾墙：斩击 -30%"; }
                else if (id == "knight" && Moves.All.Any(m => m.name == h.src && m.kind == MoveKind.Link)) { h.dmg += 2; note = "盾墙：连携每下 +2"; }
                else if (id == "dealer" && (h.src == "三连斩" || h.src == "处刑")) { h.dmg = Mathf.Max(1, h.dmg / 2); note = "看牌 -50%"; }
                hits[i] = h;
            }
            return note;
        }

        /// 旧版固定意图表（敌人没有骰子时才用）。
        public IntentDef Intent(int t)
        {
            if (_rolled.TryGetValue(t, out var it)) return it;
            var b = enemy.pattern[t % enemy.pattern.Count];
            it = new IntentDef { name = b.name, kind = b.kind, rank = b.rank, damage = b.damage, hits = Mathf.Max(1, b.hits), armor = b.armor, heal = b.heal, fixedValue = b.fixedValue };
            if (it.kind == IntentKind.Attack && !it.fixedValue) it.damage = Mathf.Max(1, it.damage + Random.Range(-1, 2));
            _rolled[t] = it;
            return it;
        }
        public IntentDef Current => rolled ?? (enemy.pattern.Count > 0 ? Intent(turn - 1) : new IntentDef { name = "等待", kind = IntentKind.Buff });

        public static string IntentText(IntentDef it)
        {
            if (it.kind == IntentKind.Attack && !string.IsNullOrEmpty(it.formula)) return $"{it.name}（{Move.RankName[it.rank]}级）：{it.formula}";
            if (it.kind != IntentKind.Attack && !string.IsNullOrEmpty(it.formula)) return $"{it.name}：{it.formula}";
            if (it.kind == IntentKind.Attack) return $"{it.name} {it.damage}{(it.hits > 1 ? " ×" + it.hits : "")}  [{Move.RankName[it.rank]}级]";
            if (it.kind == IntentKind.Defend) return $"{it.name}（护甲 +{it.armor}）";
            if (it.armor == 0 && it.heal == 0) return it.name;
            return $"{it.name}（护甲 +{it.armor}，回血 {it.heal}）";
        }

        /// 意图卡的大字：招式 + 伤害（例如「抓挠 7」「横扫 4×3」「举盾 +8」）。
        public static string IntentHead(IntentDef it)
        {
            if (it.kind == IntentKind.Attack) return $"{it.name} {it.damage}{(it.hits > 1 ? "×" + it.hits : "")}";
            if (it.kind == IntentKind.Defend) return $"{it.name} +{it.armor}";
            if (it.armor > 0 || it.heal > 0) return $"{it.name}";
            return it.name;
        }

        public int TotalIncoming(IntentDef it) => it.kind == IntentKind.Attack ? it.damage * Mathf.Max(1, it.hits) : 0;

        public class Result
        {
            public List<string> lines = new List<string>();
            public int dealt, taken, blocked, selfDamage, reflected, stolen;
            public bool enemyLanded;
            /// 战报条的一行：图标字、说明、右边的大数字、种类（打出 / 受到 / 他加强 / 说明）
            public enum Kind { Note, Deal, Take, Buff }
            public struct Row { public string icon, text, num; public Kind kind; }
            public List<Row> rows = new List<Row>();
            public void Add(string icon, string text, string num, Kind kind, string line) { rows.Add(new Row { icon = icon, text = text, num = num, kind = kind }); lines.Add(line); }   // 他的招真的打出来了（诅咒、出千要看这个）
            public bool clash, clashWon, perfect, bigHit, enemyCancelled, playerCancelled;
        }

        /// 结算一回合。plan：选好的出招方案；spells：这回合放的法术；faces：你所有骰子的面；unusable：被封印的骰子。
        /// 先手的一方先生效：先手把对方打倒（或击倒）时，对方这回合就不出手。
        public Result Resolve(Plan plan, ICollection<string> spells, IReadOnlyList<Face> faces, ICollection<int> unusable)
        {
            var r = new Result();
            var it = Current;
            plan ??= new Plan();
            spells ??= new List<string>();
            bool stunnedNow = enemyStunned;
            bool sealedNow = spells.Contains("seal");
            bool enemyAttacks = it.kind == IntentKind.Attack && !stunnedNow && !sealedNow;
            int shield = plan.shield + carryShield;
            if (carryShield > 0) r.Add("盾", $"铁壁：上回合留下的盾 {carryShield}", "", Result.Kind.Note, "铁壁留盾");
            carryShield = plan.carry;
            if (shield > 0 && charms.Contains("plate")) shield += 2;   // 骨盾
            // 荆棘：朝上没被锁住的荆棘面 + 荆棘甲
            int thornDmg = (Enumerable.Range(0, faces.Count).Any(i => faces[i].kind == FaceKind.Thorn && !unusable.Contains(i)) ? 3 : 0) + plan.thorn;

            var myHits = plan.hits.ToList();
            if (spells.Contains("fire")) myHits.Add(new Plan.Hit { dmg = 8, pierce = true, src = "火球" });
            if (spells.Contains("drain")) myHits.Add(new Plan.Hit { dmg = 5, pierce = false, src = "吸血" });
            if (playerRush && myHits.Count > 0) { var h = myHits[0]; h.dmg += RushBonus; myHits[0] = h; }   // 抢攻 +2（加在第一下）
            if (myHits.Count > 0 && charms.Contains("fang")) { var h = myHits[0]; h.dmg += 2; myHits[0] = h; }                        // 磨利的牙
            if (myHits.Count > 0 && charms.Contains("drum") && playerFirst) { var h = myHits[0]; h.dmg += 3; myHits[0] = h; }         // 战鼓
            if (charms.Contains("chain") && plan.main != null && Moves.Get(plan.main)?.kind == MoveKind.Link) myHits.Add(new Plan.Hit { dmg = 3, src = "连环锁" });
            int counterDmg = plan.counter;
            if (counterDmg > 0 && !enemyAttacks) { myHits.Add(new Plan.Hit { dmg = (int)System.Math.Round(counterDmg / 1.5), src = "反击架势" }); counterDmg = 0; }   // 他没攻击：反击架势照常打
            string counterNote = CounterMod(myHits);
            float fat = FatigueMul(plan);
            if (fat < 1f && (myHits.Count > 0 || counterDmg > 0))
            {
                int n = RepeatCount(plan) + 1;
                if (fat <= 0) { myHits.Clear(); counterDmg = 0; }
                else
                {
                    for (int h = 0; h < myHits.Count; h++) { var x = myHits[h]; x.dmg = Mathf.Max(1, (int)System.Math.Round(x.dmg * fat)); myHits[h] = x; }
                    counterDmg = (int)System.Math.Round(counterDmg * fat);
                }
                string nm = Moves.Name(plan.main);
                r.Add("看", $"恶魔看穿：连续第 {n} 次{nm} {FatigueLabel(fat)}", "", Result.Kind.Note, $"<b>恶魔看穿</b>：连续第 {n} 次{nm}，{FatigueLabel(fat)}");
            }
            if (counterNote != null && myHits.Count > 0) r.Add("克", $"{enemy.displayName}的{counterNote}", "", Result.Kind.Note, $"{enemy.displayName}的{counterNote}");
            var enemyHits = enemyAttacks ? Enumerable.Repeat(it.damage, Mathf.Max(1, it.hits)).ToList() : new List<int>();
            int curse = spells.Contains("curse") ? 4 : 0;
            for (int h = 0; h < enemyHits.Count && curse > 0; h++) { int c = Mathf.Min(curse, enemyHits[h]); enemyHits[h] -= c; curse -= c; }
            if (spells.Contains("curse")) r.Add("咒", "诅咒：他这回合伤害 -4", "", Result.Kind.Note, "诅咒");
            if (sealedNow) r.Add("封", "封印：他这回合不能出手", "", Result.Kind.Note, "封印");

            // 铁律：铁面刽子手举盾的回合，盾一定先生效，无视护甲的招也不能无视
            bool ironLaw = enemy.trait == EnemyTrait.IronLaw && it.kind == IntentKind.Defend && !stunnedNow && !sealedNow;
            bool enemyArmorDone = false;
            if (ironLaw) { enemyArmor += it.armor; enemyArmorDone = true; }
            // 招架（堕落骑士）：护甲先生效，你打他会被反弹
            bool parry = it.kind == IntentKind.Defend && it.reflect > 0 && !stunnedNow && !sealedNow;
            if (parry && !enemyArmorDone) { enemyArmor += it.armor; enemyArmorDone = true; }

            bool knockedNow = false;
            int DealTo(Plan.Hit h)
            {
                int d = h.dmg;
                if (!h.pierce || ironLaw) { int ab = Mathf.Min(enemyArmor, d); enemyArmor -= ab; d -= ab; }
                enemyHp -= d; return d;
            }
            void Mine()
            {
                if (myHits.Count == 0) return;
                int dealt = 0;
                foreach (var h in myHits) dealt += DealTo(h);
                r.dealt += dealt;
                r.bigHit = dealt >= 15;
                if (dealt >= 10 && charms.Contains("bat")) { hp = System.Math.Min(maxHp, hp + 2); r.Add("蝠", "吸血蝠：回血", "+2", Result.Kind.Note, "吸血蝠：回 2 血"); }
                bool anyPierce = myHits.Any(h => h.pierce);
                string what = string.Join("、", myHits.Select(h => h.src).Distinct());
                r.Add("攻", $"你的{what} → {enemy.displayName}" + (anyPierce && !ironLaw ? "<size=26>　有无视护甲</size>" : "") + (anyPierce && ironLaw ? "<size=26>　铁律：不能无视护甲</size>" : ""), $"-{dealt}", Result.Kind.Deal,
                    $"你的 <b>{what}</b> 造成 <b>{dealt}</b> 伤害");
                if (parry) { hp -= it.reflect; r.reflected = it.reflect; r.Add("弹", "招架：攻击被弹回来 → 你", $"-{it.reflect}", Result.Kind.Take, $"<b>招架</b>：他把你的攻击弹回来，你受到 <b>{it.reflect}</b>"); }
                if (plan.stun && enemyHp > 0)
                {
                    if (playerFirst) knockedNow = true;   // 先手击倒：他这回合直接倒下
                    else { stunNext = true; r.Add("晕", "处刑：他被打倒，下一回合不能行动", "", Result.Kind.Note, "他被打倒在地，下一回合不能行动"); }
                }
            }

            void Enemy()
            {
                if (stunnedNow) { r.Add("晕", $"{enemy.displayName}还倒在地上", "", Result.Kind.Note, $"{enemy.displayName}还倒在地上"); return; }
                if (sealedNow) return;
                if (it.kind == IntentKind.Attack)
                {
                    if (enemyHits.Count == 0) return;
                    r.enemyLanded = true;
                    int b = shield, taken = 0;
                    foreach (var h in enemyHits) { int ab = Mathf.Min(b, h); b -= ab; taken += h - ab; }
                    r.blocked = Mathf.Min(shield, enemyHits.Sum());
                    hp -= taken; r.taken = taken;
                    r.Add(r.blocked > 0 ? "盾" : "伤", $"{it.name} {enemyHits.Sum()}" + (r.blocked > 0 ? $" · 盾挡 {r.blocked}" : "") + " → 你", taken > 0 ? $"-{taken}" : "0", Result.Kind.Take,
                        $"{enemy.displayName}的{it.name}" + (r.blocked > 0 ? $"被挡掉 {r.blocked}，" : "") + $"你受到 <b>{taken}</b> 伤害");
                    if (thornDmg > 0) { int t = thornDmg * enemyHits.Count; enemyHp -= t; r.dealt += t; r.Add("棘", $"荆棘反伤 → {enemy.displayName}", $"-{t}", Result.Kind.Deal, $"荆棘反伤 {t}"); }
                    if (counterDmg > 0) { int d = DealTo(new Plan.Hit { dmg = counterDmg, pierce = true }); r.dealt += d; r.Add("反", $"反击架势：打回去 → {enemy.displayName}", $"-{d}", Result.Kind.Deal, $"反击 {d}"); }
                    if (shield > 0 && shield == enemyHits.Sum()) { perfectNext = true; r.perfect = true; if (charms.Contains("oath")) { hp = System.Math.Min(maxHp, hp + 3); r.Add("誓", "铁誓：完美格挡回血", "+3", Result.Kind.Note, "铁誓：回 3 血"); } r.Add("盾", "完美格挡！下回合你的骰 +1", "", Result.Kind.Note, "<b>完美格挡！</b>下回合你的骰 +1"); }
                    if (it.special == "steal") { hp -= 2; enemyHp = Mathf.Min(enemy.maxHp, enemyHp + 2); r.stolen = 2; r.Add("偷", "抽成：他偷走你的血", "-2", Result.Kind.Take, "<b>抽成</b>：他从你身上偷走 2 血"); }
                }
                else if (it.kind == IntentKind.Defend) { if (!enemyArmorDone) enemyArmor += it.armor; r.Add("护", $"{enemy.displayName}{it.name}" + (it.reflect > 0 ? $"<size=26>　打他反弹 {it.reflect}</size>" : ""), $"+{it.armor}", Result.Kind.Buff, $"{enemy.displayName}{it.name}，护甲 +{it.armor}"); }
                else if (it.armor > 0 || it.heal > 0) { r.enemyLanded = true; enemyArmor += it.armor; enemyHp = Mathf.Min(enemy.maxHp, enemyHp + it.heal); r.Add(it.heal > 0 ? "回" : "护", $"{enemy.displayName}{it.name}" + (it.armor > 0 && it.heal > 0 ? $"<size=26>　护甲 +{it.armor}</size>" : ""), it.heal > 0 ? $"+{it.heal}" : $"+{it.armor}", Result.Kind.Buff, $"{enemy.displayName}{it.name}：护甲 +{it.armor}，回血 {it.heal}"); }
                else r.Add("…", $"{enemy.displayName}{it.name}", "", Result.Kind.Note, $"{enemy.displayName}{it.name}");
            }

            if (playerFirst)
            {
                Mine();
                if (!stunnedNow && !sealedNow && (enemyHp <= 0 || knockedNow))
                {
                    r.enemyCancelled = true;
                    r.Add("先", enemyHp <= 0 ? "抢先出手，他来不及反击" : "先手击倒！他这回合出不了手", "", Result.Kind.Note, enemyHp <= 0 ? "你抢先出手，他来不及反击" : "<b>先手击倒！</b>他这回合倒地，出不了手");
                }
                else Enemy();
            }
            else
            {
                Enemy();
                if (hp <= 0 && myHits.Count > 0) { myHits.Clear(); r.playerCancelled = true; r.Add("…", "你还没来得及出手就倒下了", "", Result.Kind.Note, "你还没来得及出手就倒下了"); }
                else Mine();
            }
            if (sealedNow) r.enemyCancelled = true;

            // 回血、魔力
            int heal = plan.heal + (spells.Contains("drain") ? 5 : 0);
            if (heal > 0 && hp > 0) { int hh = Mathf.Min(heal, maxHp - hp); hp += hh; if (hh > 0) r.Add("回", "回血", $"+{hh}", Result.Kind.Note, $"回 {hh} 血"); }
            if (plan.mana > 0) { int before = mana; mana = Mathf.Min(Moves.ManaCap, mana + plan.mana); r.Add("魔", "聚魔：魔力增加", $"+{mana - before}", Result.Kind.Note, $"魔力 +{mana - before}"); }

            if (faces.Count(f => f.kind == FaceKind.Skull) >= 2)
            {
                hp -= 6; enemyHp -= 12; r.selfDamage += 6; r.dealt += 12;
                r.Add("骷", "献祭：你付出 6 血", "-12", Result.Kind.Deal, "<b>献祭</b>：两颗骷髅！你付出 6 血，他受到 <b>12</b> 真实伤害");
            }
            // 圣痕（血之修女）：每个朝上的 6 或 Joker 让她回 3 血
            if (enemy.id == "nun" && enemyHp > 0)
            {
                int n6 = faces.Count(f => (f.IsNumber && f.value == 6) || f.kind == FaceKind.Wild);
                if (n6 > 0) { int hh = System.Math.Min(3 * n6, enemy.maxHp - enemyHp); if (hh > 0) { enemyHp += hh; r.Add("圣", $"圣痕：{n6} 个 6/Joker，她回血", $"+{hh}", Result.Kind.Buff, $"<b>圣痕</b>：她回 {hh} 血"); } }
            }
            // 记下这一招（看穿用）；只用基本招式就重置
            if (plan.main != null) { if (plan.main == lastMove) repeat++; else { lastMove = plan.main; repeat = 1; } }
            else if (plan.parts.Count > 0) { lastMove = null; repeat = 0; }

            if (stunnedNow) enemyStunned = false;
            if (stunNext) { enemyStunned = true; stunNext = false; }
            return r;
        }
    }
}
