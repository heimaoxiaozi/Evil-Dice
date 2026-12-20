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

        // —— 恶魔看穿：连续用同一招（散点不算）伤害打折，换一招就重置 ——
        public string lastMove; public int repeat;   // 上一招的名字、已经连续用了几次
        public static bool Watched(Move mv) => mv != null && mv.rank >= 1 && !mv.counter;
        /// 这一招再用一次会被看穿几次（0 = 没被看穿）
        public int RepeatCount(Move mv) => Watched(mv) && mv.name == lastMove ? repeat : 0;
        public float FatigueMul(Move mv)
        {
            int n = RepeatCount(mv);
            if (n <= 0) return 1f;
            if (enemy.id == "gambler") return n >= 2 ? 0f : .4f;   // 庄家规矩：看穿得更快，第 3 次直接打断
            return n >= 2 ? .4f : .7f;
        }
        public static string FatigueLabel(float mul) => mul <= 0 ? "被庄家打断" : $"-{Mathf.RoundToInt((1 - mul) * 100)}%";

        // —— 后期精英和 Boss 的克制特质 ——
        public static string CounterText(string id) => id switch
        {
            "nun" => "圣痕：你每掷出一个 6 或 Joker，她回 3 血。",
            "knight" => "盾墙：对子、豹子打他伤害 -30%；顺子（连击）每一下 +2。",
            "dealer" => "看牌：豹子（包括 6-6-6 魔王）打他伤害减半。",
            "gambler" => "庄家规矩：恶魔看穿更快——同一招第 2 次 -60%，第 3 次直接被打断。",
            _ => null,
        };
        /// 克制特质改招式的伤害（每一下）；返回说明（没有改动回 null）
        public string CounterMod(Move mv, List<int> hits)
        {
            if (mv == null || mv.counter || hits.Count == 0) return null;
            string id = enemy.id;
            if (id == "knight" && (mv.rank == 1 || mv.rank == 3)) { for (int i = 0; i < hits.Count; i++) hits[i] = Mathf.Max(1, (int)System.Math.Round(hits[i] * .7)); return "盾墙 -30%"; }
            if (id == "knight" && mv.rank == 2) { for (int i = 0; i < hits.Count; i++) hits[i] += 2; return "盾墙：顺子每下 +2"; }
            if (id == "dealer" && mv.rank == 3) { for (int i = 0; i < hits.Count; i++) hits[i] = Mathf.Max(1, hits[i] / 2); return "看牌 -50%"; }
            return null;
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

        /// 结算一回合。faces：你所有骰子的面；block：拿去格挡的索引；unusable：被封印或拿去砸骰的索引。
        /// 先手的一方先生效：先手把对方打倒（或击倒）时，对方这回合就不出手。
        public Result Resolve(IReadOnlyList<Face> faces, ICollection<int> block, ICollection<int> unusable)
        {
            var r = new Result();
            var it = Current;
            var atk = Enumerable.Range(0, faces.Count).Where(i => !block.Contains(i) && !unusable.Contains(i));
            var mv = MoveEval.Best(faces, atk, coreSides);
            int blk = block.Sum(i => faces[i].IsNumber ? faces[i].value : faces[i].kind == FaceKind.Wild ? 6 : 0);
            if (blk > 0 && charms.Contains("plate")) blk += 2;   // 骨盾
            // 荆棘：朝上、没被锁住，他这回合打到你就反伤 3（不用拿去当盾）
            bool thorn = Enumerable.Range(0, faces.Count).Any(i => faces[i].kind == FaceKind.Thorn && !unusable.Contains(i));
            bool stunnedNow = enemyStunned;
            bool enemyAttacks = it.kind == IntentKind.Attack && !stunnedNow;

            var myHits = mv == null ? new List<int>() : (mv.hits != null ? mv.hits.ToList() : new List<int> { mv.damage });
            if (playerRush && myHits.Count > 0) myHits[0] += RushBonus;   // 抢攻 +2（加在第一下）
            if (mv != null && !mv.counter && myHits.Count > 0)
            {
                if (mv.rank == 1 && charms.Contains("fang")) myHits[0] += 2;                 // 磨利的牙
                if (mv.rank == 2 && charms.Contains("chain")) myHits.Add(myHits.Min());      // 连环锁
            }
            string counterNote = CounterMod(mv, myHits);
            float fat = FatigueMul(mv);
            if (fat < 1f && myHits.Count > 0)
            {
                int n = RepeatCount(mv) + 1;
                if (fat <= 0) myHits.Clear();
                else for (int h = 0; h < myHits.Count; h++) myHits[h] = Mathf.Max(1, (int)System.Math.Round(myHits[h] * fat));
                r.Add("看", $"恶魔看穿：连续第 {n} 次{mv.name} {FatigueLabel(fat)}", "", Result.Kind.Note, $"<b>恶魔看穿</b>：连续第 {n} 次{mv.name}，{FatigueLabel(fat)}");
            }
            if (counterNote != null && myHits.Count > 0) r.Add("克", $"{enemy.displayName}的{counterNote}", "", Result.Kind.Note, $"{enemy.displayName}的{counterNote}");
            var enemyHits = enemyAttacks ? Enumerable.Repeat(it.damage, Mathf.Max(1, it.hits)).ToList() : new List<int>();

            // 铁律：铁面刽子手举盾的回合，盾一定先生效，对子不能无视护甲
            bool ironLaw = enemy.trait == EnemyTrait.IronLaw && it.kind == IntentKind.Defend && !stunnedNow;
            bool enemyArmorDone = false;
            if (ironLaw) { enemyArmor += it.armor; enemyArmorDone = true; }
            // 招架（堕落骑士）：护甲先生效，你打他会被反弹
            bool parry = it.kind == IntentKind.Defend && it.reflect > 0 && !stunnedNow;
            if (parry && !enemyArmorDone) { enemyArmor += it.armor; enemyArmorDone = true; }

            if (mv != null && mv.counter)
            {
                myHits.Clear();
                if (enemyAttacks) { enemyHits.Clear(); enemyHp -= 10; r.dealt += 10; r.Add("攻", "蛇眼：挡下他的攻击并反弹", "-10", Result.Kind.Deal, "<b>蛇眼</b>：挡下他的攻击，反弹 <b>10</b>"); }
                else { enemyHp -= 3; r.dealt += 3; r.Add("攻", "蛇眼：他没出手", "-3", Result.Kind.Deal, "<b>蛇眼</b>：他没出手，只打出 3"); }
            }
            else if (enemyAttacks && mv != null && block.Count == 0 && !playerFirst)   // 拼招只属于看得到他骰子的后手
            {
                r.clash = true;
                int ePow = it.rank * 100 + it.damage * Mathf.Max(1, it.hits);
                if (mv.unbreakable || mv.Power > ePow) { r.clashWon = true; enemyHits.Clear(); if (charms.Contains("drum")) for (int h = 0; h < myHits.Count; h++) myHits[h] = (int)System.Math.Round(myHits[h] * 1.5); r.Add("拼", $"拼招赢了：打断他的{it.name}", "", Result.Kind.Note, $"<b>拼招赢了！</b>你的{mv.name}打断了他的{it.name}"); }
                else if (mv.Power < ePow) { myHits.Clear(); r.Add("拼", $"拼招输了：{mv.name}被打断", "", Result.Kind.Note, $"<b>拼招输了</b>，你的{mv.name}被{it.name}打断"); }
                else r.Add("拼", "拼招平手：两边都打中", "", Result.Kind.Note, "拼招平手，两边都打中");
            }

            bool knockedNow = false;
            void Mine()
            {
                if (myHits.Count == 0) return;
                int dealt = 0;
                foreach (var h in myHits)
                {
                    int d = h;
                    if (!mv.pierce || ironLaw) { int ab = Mathf.Min(enemyArmor, d); enemyArmor -= ab; d -= ab; }
                    enemyHp -= d; dealt += d;
                }
                r.dealt += dealt;
                r.bigHit = dealt >= 15;
                if (dealt >= 10 && charms.Contains("bat")) { hp = System.Math.Min(maxHp, hp + 2); r.Add("蝠", "吸血蝠：回血", "+2", Result.Kind.Note, "吸血蝠：回 2 血"); }
                r.Add("攻", $"你的{mv.name} → {enemy.displayName}" + (mv.pierce && !ironLaw ? "<size=26>　无视护甲</size>" : "") + (mv.pierce && ironLaw ? "<size=26>　铁律：不能无视护甲</size>" : ""), $"-{dealt}", Result.Kind.Deal,
                    $"你的 <b>{mv.name}</b>（{mv.RankLabel}）造成 <b>{dealt}</b> 伤害" + (mv.pierce && !ironLaw ? "（无视护甲）" : "") + (mv.pierce && ironLaw ? "（<b>铁律</b>：不能无视护甲）" : ""));
                if (parry) { hp -= it.reflect; r.reflected = it.reflect; r.Add("弹", "招架：攻击被弹回来 → 你", $"-{it.reflect}", Result.Kind.Take, $"<b>招架</b>：他把你的攻击弹回来，你受到 <b>{it.reflect}</b>"); }
                if (mv.stun && enemyHp > 0)
                {
                    if (playerFirst) knockedNow = true;   // 先手击倒：他这回合直接倒下
                    else { stunNext = true; r.Add("晕", "他被打倒，下一回合不能行动", "", Result.Kind.Note, "他被打倒在地，下一回合不能行动"); }
                }
                if (mv.extraNext) { extraNextTurn = true; r.Add("起", "起手式：下一回合多掷一颗", "", Result.Kind.Note, "<b>起手式</b>：下一回合多掷一颗"); }
            }

            void Enemy()
            {
                if (stunnedNow) { r.Add("晕", $"{enemy.displayName}还倒在地上", "", Result.Kind.Note, $"{enemy.displayName}还倒在地上"); return; }
                if (it.kind == IntentKind.Attack)
                {
                    if (enemyHits.Count == 0) return;
                    r.enemyLanded = true;
                    int b = blk, taken = 0;
                    foreach (var h in enemyHits) { int ab = Mathf.Min(b, h); b -= ab; taken += h - ab; }
                    r.blocked = Mathf.Min(blk, enemyHits.Sum());
                    hp -= taken; r.taken = taken;
                    r.Add(r.blocked > 0 ? "盾" : "伤", $"{it.name} {enemyHits.Sum()}" + (r.blocked > 0 ? $" · 盾挡 {r.blocked}" : "") + " → 你", taken > 0 ? $"-{taken}" : "0", Result.Kind.Take,
                        $"{enemy.displayName}的{it.name}" + (r.blocked > 0 ? $"被挡掉 {r.blocked}，" : "") + $"你受到 <b>{taken}</b> 伤害");
                    if (thorn) { enemyHp -= 3; r.Add("棘", $"荆棘反伤 → {enemy.displayName}", "-3", Result.Kind.Deal, "荆棘反伤 3"); }
                    if (blk > 0 && blk == enemyHits.Sum()) { perfectNext = true; r.perfect = true; if (charms.Contains("oath")) { hp = System.Math.Min(maxHp, hp + 3); r.Add("誓", "铁誓：完美格挡回血", "+3", Result.Kind.Note, "铁誓：回 3 血"); } r.Add("盾", "完美格挡！下回合你的骰 +1", "", Result.Kind.Note, "<b>完美格挡！</b>下回合你的骰 +1"); }
                    if (it.special == "steal") { hp -= 2; enemyHp = Mathf.Min(enemy.maxHp, enemyHp + 2); r.stolen = 2; r.Add("偷", "抽成：他偷走你的血", "-2", Result.Kind.Take, "<b>抽成</b>：他从你身上偷走 2 血"); }
                }
                else if (it.kind == IntentKind.Defend) { if (!enemyArmorDone) enemyArmor += it.armor; r.Add("护", $"{enemy.displayName}{it.name}" + (it.reflect > 0 ? $"<size=26>　打他反弹 {it.reflect}</size>" : ""), $"+{it.armor}", Result.Kind.Buff, $"{enemy.displayName}{it.name}，护甲 +{it.armor}"); }
                else if (it.armor > 0 || it.heal > 0) { r.enemyLanded = true;  enemyArmor += it.armor; enemyHp = Mathf.Min(enemy.maxHp, enemyHp + it.heal); r.Add(it.heal > 0 ? "回" : "护", $"{enemy.displayName}{it.name}" + (it.armor > 0 && it.heal > 0 ? $"<size=26>　护甲 +{it.armor}</size>" : ""), it.heal > 0 ? $"+{it.heal}" : $"+{it.armor}", Result.Kind.Buff, $"{enemy.displayName}{it.name}：护甲 +{it.armor}，回血 {it.heal}"); }
                else r.Add("…", $"{enemy.displayName}{it.name}", "", Result.Kind.Note, $"{enemy.displayName}{it.name}");
            }

            if (playerFirst)
            {
                Mine();
                if (!stunnedNow && (enemyHp <= 0 || knockedNow))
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

            if (faces.Count(f => f.kind == FaceKind.Skull) >= 2)
            {
                hp -= 6; enemyHp -= 12; r.selfDamage += 6; r.dealt += 12;
                r.Add("骷", "献祭：你付出 6 血", "-12", Result.Kind.Deal, "<b>献祭</b>：两颗骷髅！你付出 6 血，他受到 <b>12</b> 真实伤害");
            }

            // 圣痕（血之修女）：每个朝上的 6 或 Joker 让她回 3 血
            if (enemy.id == "nun" && enemyHp > 0)
            {
                int n6 = faces.Count(f => (f.IsNumber && f.value == 6) || f.kind == FaceKind.Wild);
                if (n6 > 0) { int heal = System.Math.Min(3 * n6, enemy.maxHp - enemyHp); if (heal > 0) { enemyHp += heal; r.Add("圣", $"圣痕：{n6} 个 6/Joker，她回血", $"+{heal}", Result.Kind.Buff, $"<b>圣痕</b>：她回 {heal} 血"); } }
            }
            // 记下这一招（看穿用）；全拿去当盾没出招时不重置
            if (Watched(mv)) { if (mv.name == lastMove) repeat++; else { lastMove = mv.name; repeat = 1; } }
            else if (mv != null) { lastMove = null; repeat = 0; }

            if (stunnedNow) enemyStunned = false;
            if (stunNext) { enemyStunned = true; stunNext = false; }
            return r;
        }
    }
}
