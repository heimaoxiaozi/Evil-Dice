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
            public bool enemyLanded;   // 他的招真的打出来了（诅咒、出千要看这个）
            public bool clash, clashWon, perfect, bigHit, enemyCancelled, playerCancelled;
        }

        /// 结算一回合。faces：你所有骰子的面；block：拿去格挡的索引；unusable：被封印或拿去砸骰的索引。
        /// 先手的一方先生效：先手把对方打倒（或击倒）时，对方这回合就不出手。
        public Result Resolve(IReadOnlyList<Face> faces, ICollection<int> block, ICollection<int> unusable)
        {
            var r = new Result();
            var it = Current;
            var atk = Enumerable.Range(0, faces.Count).Where(i => !block.Contains(i) && !unusable.Contains(i));
            var mv = MoveEval.Best(faces, atk);
            int blk = block.Sum(i => faces[i].IsNumber ? faces[i].value : faces[i].kind == FaceKind.Wild ? 6 : 0);
            bool thorn = block.Any(i => faces[i].kind == FaceKind.Thorn);
            bool stunnedNow = enemyStunned;
            bool enemyAttacks = it.kind == IntentKind.Attack && !stunnedNow;

            var myHits = mv == null ? new List<int>() : (mv.hits != null ? mv.hits.ToList() : new List<int> { mv.damage });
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
                if (enemyAttacks) { enemyHits.Clear(); enemyHp -= 10; r.dealt += 10; r.lines.Add("<b>蛇眼</b>：挡下他的攻击，反弹 <b>10</b>"); }
                else { enemyHp -= 3; r.dealt += 3; r.lines.Add("<b>蛇眼</b>：他没出手，只打出 3"); }
            }
            else if (enemyAttacks && mv != null && block.Count == 0 && !playerFirst)   // 拼招只属于看得到他骰子的后手
            {
                r.clash = true;
                int ePow = it.rank * 100 + it.damage * Mathf.Max(1, it.hits);
                if (mv.unbreakable || mv.Power > ePow) { r.clashWon = true; enemyHits.Clear(); r.lines.Add($"<b>拼招赢了！</b>你的{mv.name}打断了他的{it.name}"); }
                else if (mv.Power < ePow) { myHits.Clear(); r.lines.Add($"<b>拼招输了</b>，你的{mv.name}被{it.name}打断"); }
                else r.lines.Add("拼招平手，两边都打中");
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
                r.lines.Add($"你的 <b>{mv.name}</b>（{mv.RankLabel}）造成 <b>{dealt}</b> 伤害" + (mv.pierce && !ironLaw ? "（无视护甲）" : "") + (mv.pierce && ironLaw ? "（<b>铁律</b>：不能无视护甲）" : ""));
                if (parry) { hp -= it.reflect; r.reflected = it.reflect; r.lines.Add($"<b>招架</b>：他把你的攻击弹回来，你受到 <b>{it.reflect}</b>"); }
                if (mv.stun && enemyHp > 0)
                {
                    if (playerFirst) knockedNow = true;   // 先手击倒：他这回合直接倒下
                    else { stunNext = true; r.lines.Add("他被打倒在地，下一回合不能行动"); }
                }
                if (mv.extraNext) { extraNextTurn = true; r.lines.Add("<b>起手式</b>：下一回合多掷一颗"); }
            }

            void Enemy()
            {
                if (stunnedNow) { r.lines.Add($"{enemy.displayName}还倒在地上"); return; }
                if (it.kind == IntentKind.Attack)
                {
                    if (enemyHits.Count == 0) return;
                    r.enemyLanded = true;
                    int b = blk, taken = 0;
                    foreach (var h in enemyHits) { int ab = Mathf.Min(b, h); b -= ab; taken += h - ab; }
                    r.blocked = Mathf.Min(blk, enemyHits.Sum());
                    hp -= taken; r.taken = taken;
                    r.lines.Add($"{enemy.displayName}的{it.name}" + (r.blocked > 0 ? $"被挡掉 {r.blocked}，" : "") + $"你受到 <b>{taken}</b> 伤害");
                    if (thorn && blk > 0) { enemyHp -= 3; r.lines.Add("荆棘反伤 3"); }
                    if (blk > 0 && blk == enemyHits.Sum()) { perfectNext = true; r.perfect = true; r.lines.Add("<b>完美格挡！</b>下回合你的骰 +1"); }
                    if (it.special == "steal") { hp -= 2; enemyHp = Mathf.Min(enemy.maxHp, enemyHp + 2); r.stolen = 2; r.lines.Add("<b>抽成</b>：他从你身上偷走 2 血"); }
                }
                else if (it.kind == IntentKind.Defend) { if (!enemyArmorDone) enemyArmor += it.armor; r.lines.Add($"{enemy.displayName}{it.name}，护甲 +{it.armor}"); }
                else if (it.armor > 0 || it.heal > 0) { r.enemyLanded = true;  enemyArmor += it.armor; enemyHp = Mathf.Min(enemy.maxHp, enemyHp + it.heal); r.lines.Add($"{enemy.displayName}{it.name}：护甲 +{it.armor}，回血 {it.heal}"); }
                else r.lines.Add($"{enemy.displayName}{it.name}");
            }

            if (playerFirst)
            {
                Mine();
                if (!stunnedNow && (enemyHp <= 0 || knockedNow))
                {
                    r.enemyCancelled = true;
                    r.lines.Add(enemyHp <= 0 ? "你抢先出手，他来不及反击" : "<b>先手击倒！</b>他这回合倒地，出不了手");
                }
                else Enemy();
            }
            else
            {
                Enemy();
                if (hp <= 0 && myHits.Count > 0) { myHits.Clear(); r.playerCancelled = true; r.lines.Add("你还没来得及出手就倒下了"); }
                else Mine();
            }

            if (faces.Count(f => f.kind == FaceKind.Skull) >= 2)
            {
                hp -= 6; enemyHp -= 12; r.selfDamage += 6; r.dealt += 12;
                r.lines.Add("<b>献祭</b>：两颗骷髅！你付出 6 血，他受到 <b>12</b> 真实伤害");
            }

            if (stunnedNow) enemyStunned = false;
            if (stunNext) { enemyStunned = true; stunNext = false; }
            return r;
        }
    }
}
