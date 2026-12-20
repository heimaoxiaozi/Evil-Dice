using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCombat.Bone
{
    // 《骨骰地牢》新核心（2026-12-20，照网页原型 Prototypes/bone-dice-v2.html 搬过来）
    // 怪物不掷骰，意图提前亮出；你掷攻/防/魔骰，点骰子再点卡片，放满马上生效。
    public enum BType { Atk, Def, Mag }
    public enum BKind { Std, Heavy, Light }

    public class BagDie
    {
        public BType t; public BKind k;
        public string[] runes = new string[6];
        public BagDie(BType t, BKind k = BKind.Std) { this.t = t; this.k = k; }
        public int[] Faces => BoneData.Faces(k);
        public string Name => BoneData.TName(t) + BoneData.KName(k);
    }

    public class BDie
    {
        public int id; public BType type; public int val; public string rune = ""; public BKind kind;
        public bool used, locked;
        public BagDie bag;   // 掷出来的那颗；变出来的骰子是 null
        public string Text => BoneData.TName(type) + val + rune;
        public object MemberwiseCloneDie() => MemberwiseClone();
    }

    /// 格子：t = 'a' 攻、'd' 防、'm' 魔、'*' 任一
    public class Slot
    {
        public char t; public int min, max;
        public Slot(char t, int min = 0, int max = 0) { this.t = t; this.min = min; this.max = max; }
        public string Label => BoneData.SlotName(t) + (min > 0 ? "≥" + min : "") + (max > 0 ? "≤" + max : "");
    }

    public class CardDef
    {
        public string id, name, school, desc; public char kind; public bool basic;
        public Slot[] slots;
        public Func<BoneGame, int[], BDie[], string> check;   // null = 不用检查；回传 null = 可以，其他 = 原因
        public Action<BoneGame, int[], BDie[]> fire;
    }

    public class LockDef { public int n; public string eff, txt; }

    public class Move
    {
        public string id, k, txt, sub; public int n, x = 1, brk, pierceIf, poison, big, w = 1;
        public bool eat, bow, lockDie;
        public Func<FoeState, BoneGame, bool> when;
        public int Total => n * Math.Max(1, x);
    }

    public class FoeDef
    {
        public string id, name, portrait, sound, intro; public int hp, rageMax; public bool elite, boss;
        public LockDef lockA, lockB;
        public List<Move> moves; public Move afterAim, desperate, ult;
    }

    public class FoeState
    {
        public FoeDef def; public string name; public int hp, max, armor, poison, minion, rage, rageMax, lastTaken, turnCount;
        public bool plague, frozen, phase2, dspUsed, splitDone; public string affix;
        public LockDef lockNow, lockNext;
        public HashSet<string> flags = new HashSet<string>();
        public List<string> hist = new List<string>();
        public Move forceNext;
        public List<Move> cur = new List<Move>(), nxt = new List<Move>();
        public bool Boss => def.boss; public bool Elite => def.elite;
        public object ShallowCopy() => MemberwiseClone();
    }

    public static class BoneData
    {
        public static string TName(BType t) => t == BType.Atk ? "攻" : t == BType.Def ? "防" : "魔";
        public static string KName(BKind k) => k == BKind.Heavy ? "·重" : k == BKind.Light ? "·轻" : "";
        public static string SlotName(char c) => c == 'a' ? "攻" : c == 'd' ? "防" : c == 'm' ? "魔" : "任";
        public static int[] Faces(BKind k) => k == BKind.Heavy ? new[] { 3, 4, 5, 5, 6, 6 } : k == BKind.Light ? new[] { 1, 1, 2, 2, 3, 4 } : new[] { 1, 2, 3, 4, 5, 6 };
        public static readonly Dictionary<string, string> Runes = new Dictionary<string, string>
        {
            ["暴"] = "暴击：这颗放进的卡效果 ×2", ["毒"] = "毒：用掉时他中毒 2", ["盾"] = "盾：用掉时盾 +3", ["万"] = "万能：可以放进任何符号的格子",
        };
        public static readonly Dictionary<string, string> School = new Dictionary<string, string> { ["heavy"] = "重击", ["poison"] = "毒", ["counter"] = "反击", ["magic"] = "魔法改骰" };

        static Slot S(char t, int min = 0, int max = 0) => new Slot(t, min, max);
        public static readonly Dictionary<string, CardDef> Cards = new Dictionary<string, CardDef>();
        static void C(string id, string name, string school, char kind, string desc, Slot[] slots, Action<BoneGame, int[], BDie[]> fire, Func<BoneGame, int[], BDie[], string> check = null, bool basic = false)
            => Cards[id] = new CardDef { id = id, name = name, school = school, kind = kind, desc = desc, slots = slots, fire = fire, check = check, basic = basic };

        public static readonly string[] Basics = { "slash", "block", "bolt" };
        public static readonly string[] StartCards = { "cleave", "riposte" };

        static BoneData()
        {
            C("slash", "斩击", null, 'a', "伤害 = 点数", new[] { S('a') }, (g, v, d) => g.Hit(v[0]), basic: true);
            C("block", "格挡", null, 'd', "盾 = 点数", new[] { S('d') }, (g, v, d) => g.Shield(v[0]), basic: true);
            C("bolt", "魔弹", null, 'm', "魔法伤害 = 点数，无视护甲", new[] { S('m') }, (g, v, d) => g.Hit(v[0], true), basic: true);
            // 重击
            C("cleave", "重劈", "heavy", 'a', "攻 ≥ 5：伤害 ×2", new[] { S('a', 5) }, (g, v, d) => g.Hit(v[0] * 2));
            C("thunder", "雷霆", "heavy", 'a', "两颗攻都 ≥ 5：伤害 20", new[] { S('a', 5), S('a', 5) }, (g, v, d) => g.Hit(20));
            C("execute", "处决", "heavy", 'a', "他血低于 30%：点数 ×3；否则 = 点数", new[] { S('a') }, (g, v, d) => g.Hit(g.foe.hp < g.foe.max * .3 ? v[0] * 3 : v[0]));
            C("twin", "连刺", "heavy", 'a', "两颗攻点数一样：各 ×2", new[] { S('a'), S('a') }, (g, v, d) => { g.Hit(v[0] * 2); g.Hit(v[1] * 2); }, (g, v, d) => v[0] == v[1] ? null : "两颗点数要一样");
            C("sacri", "献祭之刃", "heavy", 'a', "两颗攻合计 ≥ 10：伤害 = 合计 × 1.5", new[] { S('a'), S('a') }, (g, v, d) => g.Hit((int)Math.Round((v[0] + v[1]) * 1.5)), (g, v, d) => v[0] + v[1] >= 10 ? null : "合计要 10 以上");
            // 毒
            C("venom", "毒刃", "poison", 'a', "攻 ≤ 2：中毒 3（点数 2 就 4）", new[] { S('a', 0, 2) }, (g, v, d) => g.PoisonFoe(2 + v[0]));
            C("corrode", "腐蚀", "poison", 'm', "魔：他的中毒层数翻倍", new[] { S('m') }, (g, v, d) => g.PoisonFoe(g.foe.poison, true));
            C("plague", "瘟疫", "poison", 'm', "魔 ≤ 3：这一场他的中毒不再每回合减少", new[] { S('m', 0, 3) }, (g, v, d) => { g.foe.plague = true; g.Log("瘟疫：毒不会退了"); });
            // 反击 / 陷阱
            C("riposte", "盾反", "counter", 'd', "盾 = 点数，这回合被打时反弹挡住的一半", new[] { S('d') }, (g, v, d) => { g.Shield(v[0]); g.reflect = Math.Max(g.reflect, .5f); });
            C("trap", "尖刺陷阱", "counter", 'd', "他下次攻击时，自己受到 点数×2", new[] { S('d') }, (g, v, d) => { int n = v[0] * 2 * g.Mult; g.trap += n; g.Log($"陷阱埋好了（{n}）"); });
            C("thorn", "荆棘墙", "counter", 'd', "两颗防：盾 = 合计，被打时反弹挡住的 1.5 倍", new[] { S('d'), S('d') }, (g, v, d) => { g.Shield(v[0] + v[1]); g.reflect = 1.5f; });
            C("bonewall", "骨墙", "counter", 'd', "两颗防合计 ≥ 9：盾 = 合计，这一场以后每回合开场多 3 盾", new[] { S('d'), S('d') }, (g, v, d) => { g.Shield(v[0] + v[1]); g.boneWall += 3; g.Log($"骨墙：以后每回合开场盾 +{g.boneWall}"); }, (g, v, d) => v[0] + v[1] >= 9 ? null : "合计要 9 以上");
            C("guard", "铁壁", "counter", 'd', "两颗防：盾 = 合计 +3，一半留到下回合", new[] { S('d'), S('d') }, (g, v, d) => { int s = (v[0] + v[1] + 3) * g.Mult; g.shield += s; g.carry += s / 2; g.Float($"盾 +{s}", FloatKind.Shield); });
            // 魔法改骰
            C("fate", "改命", "magic", 'm', "魔 + 任一颗：把那颗翻到背面（2→5），退回给你", new[] { S('m'), S('*') }, (g, v, d) => { var x = d[1]; g.SetVal(x, 7 - x.val + g.Crystal); x.used = false; g.Log($"改命：变成 {x.val}"); });
            C("split", "劈骰", "magic", '*', "一颗 ≥ 2：拆成两颗（5→3+2）", new[] { S('*', 2) }, (g, v, d) => { var x = d[0]; int a = (x.val + 1) / 2 + g.Crystal, b = x.val / 2; g.NewDie(x.type, a); g.NewDie(x.type, b); g.Log($"劈开：{a} + {b}"); });
            C("hone", "磨刀石", "magic", '*', "一颗 ≤ 4：+2 后退回来", new[] { S('*', 0, 4) }, (g, v, d) => { g.SetVal(d[0], d[0].val + 2 + g.Crystal); d[0].used = false; g.Log($"磨利：{d[0].val}"); });
            C("copy", "复制", "magic", 'm', "魔 ≥ 3 + 任一颗：那颗退回，再多一颗一样的", new[] { S('m', 3), S('*') }, (g, v, d) => { var x = d[1]; x.used = false; var c = g.NewDie(x.type, x.val + g.Crystal); g.Log($"复制出一颗 {c.Text}"); });
            C("fuse", "熔骨炉", "magic", '*', "两颗同色：熔成一颗，点数相加，放回盘上（可以超过 6）", new[] { S('*'), S('*') },
                (g, v, d) => { var t = d[0].rune == "万" ? d[1].type : d[0].type; var x = g.NewDie(t, v[0] + v[1] + g.Crystal); g.Log($"熔成一颗 {x.Text}"); },
                (g, v, d) => d[0].type == d[1].type || d[0].rune == "万" || d[1].rune == "万" ? null : "两颗要同色");
            C("seven", "七星", "magic", '*', "两颗合计正好 7：魂火 +2，再多掷一颗骰子", new[] { S('*'), S('*') },
                (g, v, d) => { g.AddSoul(2); var b = g.bag[g.rng.Next(g.bag.Count)]; var f = b.Faces[g.rng.Next(6)]; var x = g.NewDie(b.t, f); g.Log($"七星：魂火 +2，多了一颗 {x.Text}"); },
                (g, v, d) => v[0] + v[1] == 7 ? null : "合计要正好 7");
            // 魔法攻击
            C("fire", "火球", "magic", 'm', "两颗魔合计 ≥ 7：魔法伤害 14", new[] { S('m'), S('m') }, (g, v, d) => g.Hit(14, true), (g, v, d) => v[0] + v[1] >= 7 ? null : "合计要 7 以上");
            C("ice", "冰锥", "magic", 'm', "魔 ≥ 4：魔法伤害 = 点数，他这回合攻击减半", new[] { S('m', 4) }, (g, v, d) => { g.foe.frozen = true; g.Hit(v[0], true); });
            C("chain", "连锁闪电", "magic", 'm', "魔：打 3 下，每下 = 点数的一半（向上取整），穿甲", new[] { S('m') }, (g, v, d) => { int n = (v[0] + 1) / 2; g.Hit(n, true); g.Hit(n, true); g.Hit(n, true); });

            Pool = Cards.Keys.Where(k => !Cards[k].basic && !StartCards.Contains(k)).ToList();
        }
        public static List<string> Pool;

        public static readonly Dictionary<string, (string name, string school, string desc)> Charms = new Dictionary<string, (string, string, string)>
        {
            ["anvil"] = ("铁砧", "heavy", "攻骰掷出 6 视为 8"),
            ["sac"] = ("毒囊", "poison", "每次上毒多 1 层"),
            ["spike"] = ("骨刺", "counter", "每次挡住攻击，反弹 2"),
            ["crystal"] = ("水晶", "magic", "改骰类的卡（改命、劈骰、磨刀石、复制、熔骨炉）结果再 +1"),
        };
        public static readonly Dictionary<string, (string name, string desc)> Ults = new Dictionary<string, (string, string)>
        {
            ["judge"] = ("骨之审判", "这回合之后放的卡，效果 ×2"),
            ["wall"] = ("亡者之墙", "盾 +25，这回合挡住的全部反弹"),
            ["harvest"] = ("灵魂收割", "盘上剩下的骰子点数合计 ×2，魔法伤害（用掉它们）"),
        };
        public static readonly Dictionary<string, (string name, string desc)> Affixes = new Dictionary<string, (string, string)>
        {
            ["armored"] = ("坚甲", "每回合结束护甲 +4"), ["frenzy"] = ("狂暴", "每过一回合，伤害 +1"),
            ["leech"] = ("吸血", "打中你会回同样多的血"), ["split"] = ("分裂", "第一次倒下会以 40% 血爬起来"),
        };

        static Move M(string id, string k, int n, string txt, int w = 1, int x = 1, string sub = null) => new Move { id = id, k = k, n = n, x = x, txt = txt, sub = sub, w = w };

        public static readonly List<FoeDef> Foes = new List<FoeDef>
        {
            new FoeDef { id = "ghoul", name = "食尸鬼", portrait = "ghoul", sound = "ghoul", hp = 32, rageMax = 4,
                lockA = new LockDef { n = 6, eff = "noHeal", txt = "它再也啃不动了：不能回血" },
                moves = new List<Move> {
                    new Move { id = "bite", k = "atk", n = 7, txt = "咬 7", sub = "你留了骰子的话：吃掉它，回 3 血", eat = true, w = 3 },
                    M("tear", "atk", 4, "撕咬 4 × 2", 2, 2),
                    new Move { id = "gnaw", k = "heal", n = 6, txt = "啃食：回 6 血", w = 2, when = (e, g) => e.hp < e.max * .7 },
                    new Move { id = "guard", k = "armor", n = 5, txt = "缩起来：护甲 5", sub = "你上回合打得太狠", w = 6, when = (e, g) => e.lastTaken >= 12 },
                },
                desperate = M("frenzy", "atk", 10, "拼命狂咬 10"),
                ult = new Move { id = "ult", k = "atk", n = 12, txt = "尸毒狂啃 12", sub = "还让你中毒 3", poison = 3, brk = 7 },
                intro = "墓窖里啃骨头的东西。它要做什么，上面一直亮着。\n它身上有一把骨锁 6：放两颗骰子，合计正好 6 就能打开，它以后不能回血。" },
            new FoeDef { id = "archer", name = "骷髅弓手", portrait = "archer", sound = "exec", hp = 30, rageMax = 5,
                lockA = new LockDef { n = 8, eff = "weakShoot", txt = "弓弦断了：射箭伤害减半" },
                moves = new List<Move> {
                    new Move { id = "shot", k = "atk", n = 10, txt = "射击 10", sub = "你的盾 ≥ 8 时改用穿甲箭 8（无视盾）", bow = true, pierceIf = 8, w = 3 },
                    new Move { id = "volley", k = "atk", n = 4, x = 3, txt = "连射 4 × 3", bow = true, w = 2 },
                    new Move { id = "aim", k = "aim", txt = "瞄准", sub = "下回合射 18", brk = 7, w = 2 },
                    M("back", "armor", 6, "后退：护甲 6", 2),
                    new Move { id = "back2", k = "armor", n = 8, txt = "后退：护甲 8", sub = "你上回合打得太狠", w = 6, when = (e, g) => e.lastTaken >= 12 },
                },
                afterAim = new Move { id = "snipe", k = "atk", n = 18, txt = "狙击 18", bow = true },
                desperate = new Move { id = "last", k = "atk", n = 8, x = 2, txt = "最后两箭 8 × 2", bow = true },
                ult = new Move { id = "ult", k = "atk", n = 7, x = 3, txt = "箭雨 7 × 3", bow = true, brk = 8 },
                intro = "它瞄准的那一回合，打它 7 以上就能打断。护甲挡普通伤害，魔法伤害穿过去。\n你盾太厚的话，它会改用穿甲箭。" },
            new FoeDef { id = "witch", name = "沼泽女巫", portrait = "witch", sound = "witch", hp = 60, elite = true, rageMax = 5,
                lockA = new LockDef { n = 9, eff = "noHex", txt = "法杖裂了：诅咒、毒雾、偷魂失效" },
                moves = new List<Move> {
                    new Move { id = "curse", k = "curse", txt = "诅咒", sub = "你最大的骰子 −2（2 回合）", w = 2, when = (e, g) => g.curse <= 0 },
                    new Move { id = "fog", k = "poison", n = 4, txt = "毒雾", sub = "你中毒 4", w = 2 },
                    M("hit", "atk", 10, "杖击 10", 3),
                    M("claw", "atk", 5, "抓 5 × 2", 2, 2),
                    new Move { id = "soul", k = "soulsteal", n = 2, txt = "偷魂", sub = "你的魂火 −2，她回 6 血", w = 5, when = (e, g) => g.soul >= 3 },
                },
                desperate = M("dsp", "atk", 6, "垂死尖啸 6 × 2", 1, 2),
                ult = new Move { id = "ult", k = "atk", n = 14, txt = "沼泽吞噬 14", sub = "还锁住你 1 颗骰子", lockDie = true, brk = 9 },
                intro = "精英。会诅咒你的骰子、放毒；你魂火攒多了，她会来偷。" },
            new FoeDef { id = "boneking", name = "骨王", portrait = "gambler", sound = "gambler", hp = 100, boss = true, rageMax = 6,
                lockA = new LockDef { n = 11, eff = "noSummon", txt = "召唤阵碎了：不能再叫骷髅，现有的也碎掉" },
                lockB = new LockDef { n = 10, eff = "stun", txt = "锁链缠住他：下回合什么都做不了" },
                moves = new List<Move> {
                    new Move { id = "summon", k = "summon", txt = "召唤骷髅", sub = "骷髅 8 血，先替他挡伤害", w = 4, when = (e, g) => e.minion <= 0 && !e.flags.Contains("noSummon") },
                    new Move { id = "sweep", k = "atk", n = 14, txt = "横扫 14", brk = 10, w = 3 },
                    new Move { id = "bind", k = "lock", txt = "骨锁", sub = "下回合锁你 1 颗骰", w = 2 },
                    M("twin", "atk", 8, "双斩 8 × 2", 3, 2),
                    new Move { id = "spear", k = "atk", n = 10, txt = "骨矛 10", sub = "你的盾 ≥ 10 时无视盾", pierceIf = 10, w = 2 },
                },
                desperate = new Move { id = "end", k = "atk", n = 18, txt = "灭世一击 18", brk = 12 },
                ult = new Move { id = "ult", k = "summon", big = 12, n = 8, txt = "亡灵大军", sub = "召唤 12 血骷髅，再横扫 8", brk = 12 },
                intro = "Boss。血剩一半后每回合做两件事。" },
        };
    }

    public enum FloatKind { Damage, Magic, Shield, Poison, Info, Hurt, Big }

    /// 怪物回合里发生的一件事（画面一件一件演）
    public class FoeEvent
    {
        public string kind;   // move / hit / heal / armor / status / broken / foePoison / myPoison
        public string text; public int n, blocked, dmg, reflect, trap;
        public int hp, foeHp, foeArmor, shield;   // 这件事之后的状态
    }

    /// 一局：4 场（食尸鬼 → 骷髅弓手 → 沼泽女巫 → 骨王）。纯逻辑，不碰 Unity。
    public class BoneGame
    {
        public Random rng = new Random();
        // 一局
        public int hp = 40, maxHp = 40, stage, soul, uid;
        public string ult = "judge";
        public List<BagDie> bag = new List<BagDie> { new BagDie(BType.Atk), new BagDie(BType.Atk), new BagDie(BType.Def), new BagDie(BType.Mag) };
        public List<string> cards = BoneData.StartCards.ToList();
        public List<string> charms = new List<string>();
        // 一场
        public FoeState foe;
        public BDie stash; public int carry, trap, curse, lockNext, pPoison, boneWall, turn; public bool ultFight;
        // 一回合
        public List<BDie> dice = new List<BDie>();
        public int shield, freeReroll, dmgTurn, cardDmg; public float reflect; public bool ultOn, broken, critNow;
        public HashSet<string> used = new HashSet<string>();
        public Dictionary<string, int[]> fill = new Dictionary<string, int[]>();   // 卡 → 放进去的骰子 id（0 = 空）
        public string log = "";
        public List<FoeEvent> foeEvents = new List<FoeEvent>();
        void Ev(string kind, string text = null, int n = 0) => foeEvents.Add(new FoeEvent { kind = kind, text = text, n = n, hp = hp, foeHp = foe.hp, foeArmor = foe.armor, shield = shield });

        // 给画面用的事件
        public Action<string, FloatKind> onFloat;
        public Action<BDie> onDieChanged, onNewDie;
        public void Float(string s, FloatKind k) => onFloat?.Invoke(s, k);
        public void Log(string s) => log = s;
        void AddLog(string s) => log = string.IsNullOrEmpty(log) ? s : log + "；" + s;

        public bool Has(string charm) => charms.Contains(charm);
        public int Crystal => Has("crystal") ? 1 : 0;
        public int Mult => (ultOn && ult == "judge" ? 2 : 1) * (critNow ? 2 : 1);
        public int Eff(BDie d) => Has("anvil") && d.type == BType.Atk && d.val == 6 ? 8 : d.val;
        public FoeDef Def => BoneData.Foes[stage];
        public bool LastStage => stage >= BoneData.Foes.Count - 1;

        // —— 一场开始 ——
        public void StartFight()
        {
            var f = Def;
            foe = new FoeState { def = f, name = f.name, hp = f.hp, max = f.hp, rageMax = f.rageMax,
                affix = f.elite ? Pick(BoneData.Affixes.Keys.ToList()) : f.boss ? Pick(new List<string> { "armored", "frenzy", "leech" }) : null,
                lockNow = f.lockA == null ? null : new LockDef { n = f.lockA.n, eff = f.lockA.eff, txt = f.lockA.txt }, lockNext = f.lockB };
            stash = null; carry = trap = curse = lockNext = pPoison = boneWall = turn = 0; soul = 0; ultFight = false; dice.Clear(); log = "";
            foe.cur = PickTurn(); foe.nxt = PickTurn();
        }
        T Pick<T>(List<T> l) => l[rng.Next(l.Count)];

        Move PickOne()
        {
            var e = foe; var f = e.def;
            if (e.forceNext != null) { var m0 = e.forceNext; e.forceNext = null; return m0; }
            if (e.rage >= e.rageMax) { e.rage = 0; return f.ult; }
            if (f.desperate != null && !e.dspUsed && e.hp < e.max * .3) { e.dspUsed = true; return f.desperate; }
            var h = e.hist; string banned = h.Count >= 2 && h[h.Count - 1] == h[h.Count - 2] ? h[h.Count - 1] : null;
            var c = f.moves.Where(m => m.id != banned && (m.when == null || m.when(e, this))).ToList();
            int tot = c.Sum(m => m.w); int r = rng.Next(tot); Move pick = c[c.Count - 1];
            foreach (var x in c) { r -= x.w; if (r < 0) { pick = x; break; } }
            h.Add(pick.id); if (pick.id == "aim") e.forceNext = f.afterAim;
            return pick;
        }
        List<Move> PickTurn() { var l = new List<Move>(); int n = foe.phase2 ? 2 : 1; for (int i = 0; i < n; i++) l.Add(PickOne()); return l; }
        public List<Move> Intents => foe.cur;

        // —— 一回合开始：先算好要掷哪几颗（留骰会替掉一颗同色的），画面掷完再 ApplyRoll ——
        public List<BagDie> BeginTurn()
        {
            turn++;
            shield = carry + boneWall; carry = 0; reflect = 0; ultOn = false; dmgTurn = 0; broken = false; foe.frozen = false;
            freeReroll = 1; used.Clear(); fill.Clear();
            var roll = bag.ToList();
            if (stash != null) { int i = roll.FindIndex(b => b.t == stash.type); if (i >= 0) roll.RemoveAt(i); }
            return roll;
        }
        /// 掷完：每颗 bag 骰子停在第几面
        public void ApplyRoll(List<(BagDie b, int face)> rolled)
        {
            dice.Clear();
            foreach (var (b, fi) in rolled) dice.Add(new BDie { id = ++uid, type = b.t, kind = b.k, val = b.Faces[fi], rune = b.runes[fi] ?? "", bag = b });
            if (stash != null) { stash.used = false; dice.Add(stash); stash = null; }
            if (curse > 0 && dice.Count > 0)
            {
                var top = dice.OrderByDescending(d => d.val).First(); SetVal(top, Math.Max(1, top.val - 2)); curse--;
                AddLog($"诅咒：你最大的骰子 −2（变 {top.val}）");
            }
            if (lockNext > 0 && dice.Count > 0) { var d = Pick(dice); d.locked = true; lockNext = 0; AddLog("骨锁：你有一颗骰子被锁住了"); onDieChanged?.Invoke(d); }
        }
        /// 模拟用：直接随机掷
        public void RollAll() { var r = BeginTurn(); ApplyRoll(r.Select(b => (b, rng.Next(6))).ToList()); }

        public void SetVal(BDie d, int v) { d.val = v; onDieChanged?.Invoke(d); }
        public BDie NewDie(BType t, int v) { var d = new BDie { id = ++uid, type = t, val = v, kind = BKind.Std }; dice.Add(d); onNewDie?.Invoke(d); return d; }
        public BDie Die(int id) => dice.FirstOrDefault(d => d.id == id) ?? (stash != null && stash.id == id ? stash : null);

        // —— 效果 ——
        public void Hit(int n, bool pierce = false)
        {
            n *= Mult; if (n <= 0) return;
            int left = n;
            if (foe.minion > 0) { int a = Math.Min(foe.minion, left); foe.minion -= a; left -= a; if (foe.minion == 0) AddLog("骷髅碎了"); }
            if (!pierce && foe.armor > 0) { int a = Math.Min(foe.armor, left); foe.armor -= a; left -= a; }
            foe.hp = Math.Max(0, foe.hp - left); dmgTurn += n; cardDmg += n;
            Float("-" + n, pierce ? FloatKind.Magic : n >= 12 ? FloatKind.Big : FloatKind.Damage);
            CheckBreak();
        }
        public void Shield(int n) { n *= Mult; shield += n; Float($"盾 +{n}", FloatKind.Shield); }
        public void PoisonFoe(int n, bool raw = false) { if (!raw) { n *= Mult; if (Has("sac")) n += 1; } if (n <= 0) return; foe.poison += n; Float($"中毒 +{n}", FloatKind.Poison); }
        void CheckBreak()
        {
            var it = Intents[0];
            if (it.brk > 0 && !broken && dmgTurn >= it.brk) { broken = true; Float("打断！", FloatKind.Big); AddLog($"打断了「{it.txt}」！"); AddSoul(1); }
        }
        public void AddSoul(int n) => soul = Math.Min(5, soul + n);

        // —— 卡片 ——
        public const string LockId = "lock", StashId = "stash";
        public CardDef Card(string id)
        {
            if (id == LockId)
            {
                var L = foe.lockNow; if (L == null) return null;
                return new CardDef { id = LockId, name = $"骨锁 {L.n}", kind = '*', desc = $"两颗合计正好 {L.n}：{L.txt}", slots = new[] { new Slot('*'), new Slot('*') },
                    check = (g, v, d) => v[0] + v[1] == L.n ? null : $"合计要正好 {L.n}", fire = (g, v, d) => g.OpenLock() };
            }
            return BoneData.Cards.TryGetValue(id, out var c) ? c : null;
        }
        public IEnumerable<string> CardIds()
        {
            if (foe.lockNow != null) yield return LockId;
            foreach (var b in BoneData.Basics) yield return b;
            foreach (var c in cards) yield return c;
        }
        void OpenLock()
        {
            var L = foe.lockNow; foe.flags.Add(L.eff); if (L.eff == "noSummon") foe.minion = 0;
            Float("骨锁打开！", FloatKind.Big); Log($"骨锁打开：{L.txt}"); AddSoul(1); foe.lockNow = null;
        }
        public bool SlotOk(Slot s, BDie d)
        {
            bool typeOk = s.t == '*' || d.rune == "万" || (s.t == 'a' && d.type == BType.Atk) || (s.t == 'd' && d.type == BType.Def) || (s.t == 'm' && d.type == BType.Mag);
            if (!typeOk) return false;
            int v = Eff(d); if (s.min > 0 && v < s.min) return false; if (s.max > 0 && v > s.max) return false;
            return true;
        }
        public int[] Fill(string id) { if (!fill.TryGetValue(id, out var f)) { var c = Card(id); f = new int[c.slots.Length]; fill[id] = f; } return f; }
        public bool CanTake(string id, BDie d)
        {
            var c = Card(id); if (c == null || used.Contains(id) || d.used || d.locked) return false;
            var f = Fill(id); for (int i = 0; i < c.slots.Length; i++) if (f[i] == 0 && SlotOk(c.slots[i], d)) return true;
            return false;
        }

        /// 把选中的骰子放进卡片。回传：true = 这张卡发动了。
        public bool Place(string id, List<int> sel, out string msg)
        {
            msg = null; var c = Card(id);
            if (c == null) return false;
            if (used.Contains(id)) { msg = $"{c.name}这回合用过了"; return false; }
            var f = Fill(id);
            foreach (var did in sel.ToList())
            {
                var d = Die(did); if (d == null || d.used || d.locked) continue;
                int k = -1; for (int i = 0; i < c.slots.Length; i++) if (f[i] == 0 && SlotOk(c.slots[i], d)) { k = i; break; }
                if (k < 0) { msg = $"{c.name}放不下 {d.Text}"; continue; }
                f[k] = did; d.used = true; sel.Remove(did);
            }
            if (f.Any(x => x == 0)) return false;
            var ds = f.Select(Die).ToArray(); var vals = ds.Select(Eff).ToArray();
            var why = c.check?.Invoke(this, vals, ds);
            if (why != null) { foreach (var d in ds) d.used = false; fill.Remove(id); msg = $"{c.name}：{why}，骰子退回"; return false; }
            cardDmg = 0; Log($"{c.name}：{string.Join(" + ", vals)}");
            critNow = ds.Any(d => d.rune == "暴");
            c.fire(this, vals, ds);
            critNow = false;
            foreach (var d in ds) { if (d.rune == "毒") PoisonFoe(2, true); if (d.rune == "盾") Shield(3); }
            if (cardDmg >= 10) AddSoul(1);
            if (cardDmg > 0) foe.rage = Math.Min(foe.rageMax, foe.rage + 1);
            fill.Remove(id);
            if (id != LockId) used.Add(id);
            return true;
        }
        /// 点一张卡、手上没选骰子：把半放的骰子拿回来
        public bool TakeBack(string id)
        {
            if (!fill.TryGetValue(id, out var f) || f.All(x => x == 0)) return false;
            foreach (var x in f) if (x != 0) { var d = Die(x); if (d != null) d.used = false; }
            fill.Remove(id); return true;
        }
        public bool PutStash(BDie d)
        {
            if (stash != null || d.used || d.locked) return false;
            d.used = true; stash = d; return true;
        }

        public string RerollCostText => freeReroll > 0 ? "这次免费" : "花 1 魂火";
        public bool PayReroll()
        {
            if (freeReroll > 0) { freeReroll--; return true; }
            if (soul >= 1) { soul--; return true; }
            return false;
        }
        public void ApplyReroll(BDie d, int face)
        {
            var faces = d.bag != null ? d.bag.Faces : BoneData.Faces(BKind.Std);
            d.val = faces[face]; d.rune = d.bag != null ? d.bag.runes[face] ?? "" : "";
        }

        public bool CanUlt => soul >= 5 && !ultFight;
        public void Ultimate()
        {
            if (!CanUlt) return;
            soul = 0; ultFight = true;
            Float(BoneData.Ults[ult].name + "！", FloatKind.Big);
            if (ult == "judge") { ultOn = true; Log("骨之审判：之后放的卡效果 ×2"); }
            else if (ult == "wall") { shield += 25; reflect = Math.Max(reflect, 1f); Log("亡者之墙：盾 +25，挡住的全部反弹"); }
            else
            {
                var left = dice.Where(d => !d.used && !d.locked).ToList(); int sum = left.Sum(Eff);
                foreach (var d in left) d.used = true;
                cardDmg = 0; Hit(sum * 2, true); Log($"灵魂收割：{sum} × 2");
            }
        }

        // —— 怪物回合 ——
        public int LeftDice => dice.Count(d => !d.used && !d.locked);
        /// 回传 true = 怪物死了（等胜利处理）
        public bool EndTurn()
        {
            foreach (var k in fill.Keys.ToList()) TakeBack(k);
            log = ""; foeEvents.Clear();
            int burn = LeftDice;
            if (burn > 0) { AddSoul(burn); AddLog($"烧掉 {burn} 颗骰子 → 魂火 +{burn}"); }
            if (foe.poison > 0)
            {
                foe.hp = Math.Max(0, foe.hp - foe.poison); AddLog($"{foe.name}中毒 −{foe.poison}"); Ev("foePoison", null, foe.poison);
                if (!foe.plague) foe.poison--;
                if (foe.hp <= 0) return true;
            }
            var acts = Intents;
            if (foe.flags.Contains("stun")) { foe.flags.Remove("stun"); AddLog($"{foe.name}被锁链缠住，什么都没做"); Ev("status", "被锁住，动不了"); }
            else for (int i = 0; i < acts.Count; i++)
            {
                var it = acts[i];
                if (i == 0 && broken && it.brk > 0)
                {
                    AddLog($"「{it.txt}」被打断"); Ev("broken", it.txt);
                    if (it.id == "aim") foe.nxt = foe.nxt.Select(m => m.id == "snipe" ? new Move { id = "miss", k = "atk", n = 3, txt = "慌乱射击 3", bow = true } : m).ToList();
                    continue;
                }
                Ev("move", it.txt);
                DoIntent(it);
            }
            if (foe.hp <= 0) return true;
            foe.lastTaken = dmgTurn; foe.turnCount++;
            if (foe.affix == "armored") { foe.armor += 4; AddLog("坚甲：护甲 +4"); }
            foe.cur = foe.nxt; foe.nxt = PickTurn();
            if (pPoison > 0) { hp -= pPoison; AddLog($"你中毒 −{pPoison}"); Ev("myPoison", null, pPoison); pPoison--; }
            if (foe.Boss && !foe.phase2 && foe.hp <= foe.max / 2)
            {
                foe.phase2 = true; foe.cur = PickTurn(); foe.nxt = PickTurn();
                if (foe.lockNext != null) { foe.lockNow = new LockDef { n = foe.lockNext.n, eff = foe.lockNext.eff, txt = foe.lockNext.txt }; foe.lockNext = null; }
                AddLog($"{foe.name}狂怒：之后每回合做两件事！身上多了一把新骨锁");
            }
            return false;
        }

        void DoIntent(Move it)
        {
            var e = foe;
            switch (it.k)
            {
                case "atk":
                {
                    int n = it.n; bool pierce = false;
                    if (it.pierceIf > 0 && shield >= it.pierceIf) { pierce = true; if (it.bow) n = 8; AddLog(it.bow ? "你盾太厚，它换了穿甲箭" : "骨矛穿透了你的盾"); }
                    if (it.bow && e.flags.Contains("weakShoot")) n = (n + 1) / 2;
                    if (e.affix == "frenzy") n += e.turnCount;
                    if (e.frozen) n = (n + 1) / 2;
                    for (int i = 0; i < Math.Max(1, it.x); i++) HurtMe(n, pierce);
                    if (it.eat && stash != null) { AddLog($"它吃掉了你留的 {stash.Text}，回 3 血"); stash = null; e.hp = Math.Min(e.max, e.hp + 3); }
                    if (it.poison > 0 && !e.flags.Contains("noHex")) { pPoison += it.poison; AddLog($"你中毒 {it.poison}"); }
                    if (it.lockDie) { lockNext = 1; AddLog("你有一颗骰子会被锁住"); }
                    break;
                }
                case "heal": if (e.flags.Contains("noHeal")) { AddLog("它啃不动了"); Ev("status", "啃不动了"); break; } e.hp = Math.Min(e.max, e.hp + it.n); AddLog($"{e.name}回了 {it.n} 血"); Ev("heal", null, it.n); break;
                case "aim": AddLog("它拉满了弓"); break;
                case "armor": e.armor += it.n; AddLog($"{e.name}护甲 +{it.n}"); Ev("armor", null, it.n); break;
                case "curse": if (e.flags.Contains("noHex")) { AddLog("诅咒失效"); break; } curse = 2; AddLog("你被诅咒了"); Ev("status", "诅咒！"); break;
                case "poison": if (e.flags.Contains("noHex")) { AddLog("毒雾失效"); break; } pPoison += it.n; AddLog($"你中毒 {it.n}"); Ev("status", $"中毒 {it.n}"); break;
                case "soulsteal": if (e.flags.Contains("noHex")) { AddLog("偷魂失效"); break; } soul = Math.Max(0, soul - it.n); e.hp = Math.Min(e.max, e.hp + 6); AddLog($"偷魂：你魂火 −{it.n}，她回 6 血"); Ev("status", $"魂火 −{it.n}"); break;
                case "summon":
                    if (e.flags.Contains("noSummon")) AddLog("召唤阵碎了，什么都没爬出来");
                    else { e.minion = it.big > 0 ? it.big : 8; AddLog($"骷髅爬了出来（{e.minion} 血）"); Ev("status", "骷髅爬出来了"); }
                    if (it.big > 0) HurtMe(it.n, false);
                    break;
                case "lock": lockNext = 1; AddLog("骨锁缠上了你的骰子"); Ev("status", "下回合锁你一颗骰"); break;
            }
        }
        public int lastHurt;
        void HurtMe(int n, bool pierce)
        {
            var e = foe; int trapHit = 0, refl = 0;
            if (trap > 0) { e.hp = Math.Max(0, e.hp - trap); AddLog($"陷阱扎中他 −{trap}"); trapHit = trap; trap = 0; }
            int blocked = pierce ? 0 : Math.Min(shield, n); shield -= blocked; int dmg = n - blocked;
            if (blocked > 0)
            {
                int r = reflect > 0 ? (int)Math.Ceiling(blocked * reflect) : 0; if (Has("spike")) r += 2;
                if (r > 0) { e.hp = Math.Max(0, e.hp - r); AddLog($"反弹 −{r}"); refl = r; }
            }
            if (dmg > 0)
            {
                if (e.affix == "leech") { e.hp = Math.Min(e.max, e.hp + dmg); AddLog($"吸血 +{dmg}"); }
                hp -= dmg; AddSoul(1); lastHurt += dmg;
                AddLog($"你挨了 {dmg}" + (blocked > 0 ? $"（挡掉 {blocked}）" : ""));
            }
            else AddLog($"全挡住了（{blocked}）");
            foeEvents.Add(new FoeEvent { kind = "hit", n = n, blocked = blocked, dmg = dmg, reflect = refl, trap = trapHit, text = pierce ? "穿盾" : null, hp = hp, foeHp = e.hp, foeArmor = e.armor, shield = shield });
        }

        /// 怪物倒下：分裂的精英会爬起来一次。回传 true = 真的赢了
        public bool ConfirmKill()
        {
            if (foe.affix == "split" && !foe.splitDone)
            {
                foe.splitDone = true; foe.hp = (int)Math.Round(foe.max * .4); foe.poison = 0;
                AddLog($"分裂！{foe.name}以 {foe.hp} 血爬了起来"); Float("分裂！", FloatKind.Big);
                return false;
            }
            return true;
        }

        // —— 奖励 ——
        public class Reward { public string title, sub; public Action take; }
        Dictionary<string, int> MySchools()
        {
            var c = new Dictionary<string, int>();
            foreach (var k in cards) { var s = BoneData.Cards[k].school; if (s != null) c[s] = (c.TryGetValue(s, out var n) ? n : 0) + 1; }
            foreach (var k in charms) { var s = BoneData.Charms[k].school; c[s] = (c.TryGetValue(s, out var n) ? n : 0) + 1; }
            return c;
        }
        string Weighted(List<string> l, Func<string, int> w)
        {
            int tot = l.Sum(w); int r = rng.Next(Math.Max(1, tot));
            foreach (var x in l) { r -= w(x); if (r < 0) return x; }
            return l[l.Count - 1];
        }
        public List<Reward> Rewards()
        {
            hp = Math.Min(maxHp, hp + 8);
            var sc = MySchools(); var opts = new List<Reward>();
            int W(string school) => 1 + 2 * (school != null && sc.TryGetValue(school, out var n) ? n : 0);
            if (Def.elite)
            {
                var ch = BoneData.Charms.Keys.Where(k => !charms.Contains(k)).ToList();
                if (ch.Count > 0) { var c = Weighted(ch, k => W(BoneData.Charms[k].school)); var cd = BoneData.Charms[c]; opts.Add(new Reward { title = $"护符：{cd.name}（{BoneData.School[cd.school]}）", sub = cd.desc, take = () => charms.Add(c) }); }
            }
            if (cards.Count < 5)
            {
                var pool = BoneData.Pool.Where(c => !cards.Contains(c)).ToList();
                for (int i = 0; i < 3 && pool.Count > 0; i++)
                {
                    var c = Weighted(pool, k => W(BoneData.Cards[k].school)); pool.Remove(c); var cd = BoneData.Cards[c];
                    opts.Add(new Reward { title = $"招式卡：{cd.name}（{BoneData.School[cd.school]}）", sub = cd.desc, take = () => cards.Add(c) });
                }
            }
            if (bag.Count < 6)
            {
                var t = (BType)rng.Next(3); var k = rng.Next(2) == 0 ? BKind.Heavy : BKind.Light;
                opts.Add(new Reward { title = $"新骰子：{BoneData.TName(t)}{BoneData.KName(k)}骰", sub = "面：" + string.Join(" ", BoneData.Faces(k)), take = () => bag.Add(new BagDie(t, k)) });
            }
            {
                var rune = Pick(BoneData.Runes.Keys.ToList()); var b = Pick(bag); var faces = b.Faces; int fi = Array.IndexOf(faces, faces.Min());
                opts.Add(new Reward { title = $"刻符文「{rune}」：{b.Name}骰的 {faces[fi]} 面", sub = BoneData.Runes[rune], take = () => b.runes[fi] = rune });
            }
            opts.Add(new Reward { title = "回 12 血", sub = $"现在 {hp}/{maxHp}", take = () => hp = Math.Min(maxHp, hp + 12) });
            return opts;
        }

        // ================= 自动放骰（电脑帮你放）=================
        public BoneGame Clone()
        {
            var g = (BoneGame)MemberwiseClone();
            g.rng = new Random(rng.Next());
            g.onFloat = null; g.onDieChanged = null; g.onNewDie = null;
            g.cards = cards.ToList(); g.charms = charms.ToList();
            var map = new Dictionary<BDie, BDie>();
            BDie C(BDie d) { if (d == null) return null; if (!map.TryGetValue(d, out var c)) { c = (BDie)d.MemberwiseCloneDie(); map[d] = c; } return c; }
            g.dice = dice.Select(C).ToList(); g.stash = C(stash);
            g.used = new HashSet<string>(used);
            g.fill = fill.ToDictionary(kv => kv.Key, kv => (int[])kv.Value.Clone());
            var f = (FoeState)foe.ShallowCopy(); f.flags = new HashSet<string>(foe.flags); f.hist = foe.hist.ToList(); g.foe = f;
            return g;
        }
        int Incoming()
        {
            if (foe.flags.Contains("stun")) return 0;
            int n = 0;
            for (int i = 0; i < Intents.Count; i++)
            {
                var m = Intents[i];
                if (i == 0 && broken && m.brk > 0) continue;
                if (m.k == "atk") { int v = m.n; if (foe.frozen) v = (v + 1) / 2; n += v * Math.Max(1, m.x); }
                if (m.k == "summon" && m.big > 0) n += m.n;
            }
            return n;
        }
        /// 这个局面有多好（给电脑比较用）
        double Score(BoneGame start)
        {
            if (foe.hp <= 0) return 10000 - hp;
            double s = 0;
            s += (start.foe.hp - foe.hp) * 1.0 + (start.foe.armor - foe.armor) * .4 + (start.foe.minion - foe.minion) * .6;
            s += (foe.poison - start.foe.poison) * 1.6 + (foe.plague && !start.foe.plague ? 6 : 0);
            int inc = Incoming(), blocked = Math.Min(shield, inc);
            s += blocked * 1.2 + Math.Max(0, shield - inc) * .15 + carry * .5 + (boneWall - start.boneWall) * 2;
            s += Math.Min(trap, Math.Max(1, inc) > 0 ? trap : 0) * .8 + reflect * Math.Min(shield, inc) * .5;
            if (broken && !start.broken) s += 6 + Intents[0].Total * .8;
            if (start.foe.lockNow != null && foe.lockNow == null) s += 9;
            if (foe.frozen && !start.foe.frozen) s += Incoming() * .5;
            s += (soul - start.soul) * .9;
            s += LeftDice * .8;   // 没用的骰子回合结束会烧成魂火
            if (hp - Math.Max(0, inc - shield) <= 0) s -= 500;
            return s;
        }
        /// 找最好的放法：一步一步试所有能放的卡，挑分数最高的，直到再放也不会更好
        public List<(string card, List<int> dice)> AutoPlan()
        {
            var plan = new List<(string, List<int>)>();
            var cur = Clone(); var start = Clone();
            for (int step = 0; step < 10; step++)
            {
                double baseScore = cur.Score(start), best = baseScore + .01; (string, List<int>)? pick = null; BoneGame bestG = null;
                var free = cur.dice.Where(d => !d.used && !d.locked).ToList();
                foreach (var id in cur.CardIds())
                {
                    var c = cur.Card(id); if (c == null || cur.used.Contains(id)) continue;
                    IEnumerable<List<int>> combos = c.slots.Length == 1
                        ? free.Select(d => new List<int> { d.id })
                        : from a in free from b in free where a.id != b.id select new List<int> { a.id, b.id };
                    foreach (var sel in combos)
                    {
                        var t = cur.Clone();
                        var selCopy = sel.ToList();
                        if (!t.Place(id, selCopy, out _)) continue;
                        double sc = t.Score(start);
                        if (sc > best) { best = sc; pick = (id, sel); bestG = t; }
                    }
                }
                if (pick == null) break;
                plan.Add(pick.Value); cur = bestG;
                if (cur.foe.hp <= 0) break;
            }
            return plan;
        }
        /// 大招什么时候放：会打死、他要打很痛、或剩的骰子够多
        public bool AutoWantsUlt(bool beforePlacing)
        {
            if (!CanUlt) return false;
            if (ult == "judge") return beforePlacing && LeftDice >= 3;
            if (ult == "wall") return beforePlacing && Incoming() >= 12;
            return !beforePlacing && dice.Where(d => !d.used && !d.locked).Sum(Eff) * 2 >= Math.Min(12, foe.hp);
        }
        /// 值得重掷的骰子：放不进好位置的小点数
        public List<int> AutoRerollPick(List<(string card, List<int> dice)> plan)
        {
            var usedIds = new HashSet<int>(plan.SelectMany(p => p.dice));
            return dice.Where(d => !d.used && !d.locked && !usedIds.Contains(d.id) && d.bag != null && d.val <= 3).Select(d => d.id).ToList();
        }
    }
}
