using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceCombat
{
    /// 骰盘：地板 + 四面墙。负责把骰子丢出去、等它们停下、再整齐排好。
    public class DiceTray : MonoBehaviour
    {
        public Sfx sfx;
        public float halfWidth = 2.6f, halfDepth = 2.2f;
        readonly List<DieView> _dice = new List<DieView>();    // 你的骰子（下排）
        readonly List<DieView> _foes = new List<DieView>();    // 敌人的骰子（上排）
        readonly List<DieView> _temps = new List<DieView>();   // 先手骰等临时骰子
        public IReadOnlyList<DieView> Dice => _dice;
        public bool solo;   // 骨骰地牢：只有你的骰子，排在骰盘中间
        public float MyZ => solo ? 0.15f : PlayerZ;
        public IReadOnlyList<DieView> Foes => _foes;
        public const float PlayerZ = -1.35f, FoeZ = 1.55f;   // 你的骰子往下移，离金线远一点

        public const float MidZ = 0.3f;   // 金线：上面是他的地盘，下面是你的

        /// 场地：没有盘子。一大片暗色地面，金线分成上下两边（他：红光，你：暖光），四面是看不见的墙。
        public void Build(Material floorMat, Material wallMat)
        {
            halfWidth = 3.0f; halfDepth = 2.4f;   // 场地加大（场景里存的旧值一律以这里为准）
            Box("Floor", new Vector3(0, -0.1f, 0), new Vector3(halfWidth * 2 + 0.4f, 0.2f, halfDepth * 2 + 0.4f), null, false);
            Box("Ground", new Vector3(0, -0.16f, 0.6f), new Vector3(18f, 0.1f, 16f), floorMat, true);   // 看得到的地面，铺满整个画面

            // 两块地盘：旧石板（会被烛光照亮），他那边偏暗红、你那边偏暖褐；中间一道嵌进石头的铜条
            var stone = Resources.Load<Texture2D>("Floor/stone");
            if (stone != null && floorMat != null)
            {
                StoneSlab("FoeZone", floorMat, stone, new Color(.5f, .24f, .21f), new Vector3(0, .004f, MidZ + 5f));
                StoneSlab("MyZone", floorMat, stone, new Color(.64f, .49f, .34f), new Vector3(0, .004f, MidZ - 5f));
                var cu = new Material(floorMat); cu.mainTexture = null;
                cu.SetColor("_BaseColor", new Color(.72f, .46f, .2f)); cu.SetFloat("_Metallic", .85f); cu.SetFloat("_Smoothness", .65f);
                Box("CopperLine", new Vector3(0, .012f, MidZ), new Vector3(24f, .025f, .07f), cu, true);
                var cuCol = transform.Find("CopperLine")?.GetComponent<Collider>(); if (cuCol) Destroy(cuCol);   // 铜条只是装饰，不挡骰子
            }
            else
            {
                Flat("FoeZone", Zone(new Color(.36f, .08f, .06f)), new Vector3(0, .005f, MidZ + 5f), new Vector2(24f, 10f));
                Flat("MyZone", Zone(new Color(.45f, .3f, .13f)), new Vector3(0, .005f, MidZ - 5f), new Vector2(24f, 10f));
                Flat("GoldLine", Dash(), new Vector3(0, .01f, MidZ), new Vector2(24f, .09f));
            }
            // 两根蜡烛：左上、右下，暖光只照亮骰子落点
            Candle(new Vector3(-2.7f, 1.5f, 2.1f));
            Candle(new Vector3(2.7f, 1.5f, -2.2f));
            // 小字贴在金线两边的右角，不挡骰子
            // 地盘名字放在各自那块的左边角落，不压金线、不挡骰子
            // 拿掉（2026-12-20，玩家觉得不用强调）：FloorText("他的地盘", new Vector3(-2.35f, .02f, 2.15f), new Color(1f, .45f, .35f, .32f));
            // 拿掉（2026-12-20，玩家觉得不用强调）：FloorText("你的地盘", new Vector3(-2.35f, .02f, -2.3f), new Color(1f, .85f, .5f, .32f));

            // 看不见的高墙 + 天花板：四面都封到 6 高，骰子再怎么弹都飞不出去
            Box("Ceiling", new Vector3(0, 6f, 0), new Vector3(halfWidth * 2 + 1.2f, 0.2f, halfDepth * 2 + 1.2f), null, false);
            Box("GlassB", new Vector3(0, 3f, -halfDepth - 0.15f), new Vector3(halfWidth * 2 + 0.6f, 6f, 0.3f), null, false);
            Box("GlassF", new Vector3(0, 3f, halfDepth + 0.15f), new Vector3(halfWidth * 2 + 0.6f, 6f, 0.3f), null, false);
            Box("GlassL", new Vector3(-halfWidth - 0.15f, 3f, 0), new Vector3(0.3f, 6f, halfDepth * 2 + 0.6f), null, false);
            Box("GlassR", new Vector3(halfWidth + 0.15f, 3f, 0), new Vector3(0.3f, 6f, halfDepth * 2 + 0.6f), null, false);
        }

        /// 黑石祭坛：骰子底下一圈淡金符文圈 + 正上方一盏暖光（2026-12-21 精修）
        public void Altar()
        {
            if (transform.Find("AltarRing")) return;
            var cl = transform.Find("CopperLine"); if (cl) cl.gameObject.SetActive(false);   // 祭坛模式不要中间那条铜线
            int N = 512; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
                float a = 0;
                a += Mathf.Clamp01(1 - Mathf.Abs(r - .94f) * 90f) * .55f;                                     // 外圈
                a += Mathf.Clamp01(1 - Mathf.Abs(r - .86f) * 120f) * .35f;                                    // 内圈
                float dash = Mathf.Repeat(ang / (Mathf.PI * 2) * 48f, 1f) < .55f ? 1f : 0f;
                a += Mathf.Clamp01(1 - Mathf.Abs(r - .7f) * 140f) * .3f * dash;                               // 虚线圈
                float tick = Mathf.Repeat(ang / (Mathf.PI * 2) * 12f, 1f); tick = Mathf.Min(tick, 1 - tick);
                if (r > .86f && r < .94f) a += Mathf.Clamp01(1 - tick * 90f) * .5f;                           // 12 道刻痕
                a += Mathf.Pow(Mathf.Clamp01(1 - r / .9f), 2f) * .18f;                                         // 中间一团暖光
                px[y * N + x] = new Color(1f, .74f, .38f, Mathf.Clamp01(a));
            }
            t.SetPixels(px); t.Apply();
            var sr = Flat("AltarRing", MakeSprite(t), new Vector3(0, .02f, MyZ), new Vector2(5.4f, 5.4f));
            sr.color = new Color(1, 1, 1, .2f);
            var l = new GameObject("AltarLight").AddComponent<Light>();
            l.transform.SetParent(transform, false); l.transform.localPosition = new Vector3(0, 2.2f, MyZ);
            l.type = LightType.Point; l.color = new Color(1f, .72f, .42f); l.intensity = 4f; l.range = 5f; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<CandleFlicker>();
        }

        // —— 场地小工具 ——
        /// 每一层换地板颜色（他的地盘、你的地盘）。
        public void SetTheme(Color foe, Color mine)
        {
            foreach (var (n, c) in new[] { ("FoeZone", foe), ("MyZone", mine) })
            {
                var t = transform.Find(n); if (!t) continue;
                var r = t.GetComponent<Renderer>(); if (!r) continue;
                var m = r.sharedMaterial; if (m == null) continue;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
            }
        }

        void StoneSlab(string n, Material floorMat, Texture2D tex, Color tint, Vector3 pos)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = n; Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = Quaternion.Euler(90, 0, 0);
            q.transform.localScale = new Vector3(24f, 10f, 1f);
            var m = new Material(floorMat);
            m.mainTexture = tex; m.SetTexture("_BaseMap", tex);
            m.mainTextureScale = new Vector2(24f / 2.6f, 10f / 2.6f); m.SetTextureScale("_BaseMap", new Vector2(24f / 2.6f, 10f / 2.6f));
            m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", .12f); m.SetFloat("_Metallic", 0f);
            q.GetComponent<Renderer>().sharedMaterial = m;
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void Candle(Vector3 pos)
        {
            var l = new GameObject("Candle").AddComponent<Light>();
            l.transform.SetParent(transform, false); l.transform.localPosition = pos;
            l.type = LightType.Point; l.color = new Color(1f, .75f, .43f); l.intensity = 6f; l.range = 6f;
            l.shadows = LightShadows.None;
            l.gameObject.AddComponent<CandleFlicker>();
        }
        static Sprite MakeSprite(Texture2D t) { t.wrapMode = TextureWrapMode.Clamp; return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), t.width); }

        /// 边缘渐淡的色块（地盘的光）。
        static Sprite Zone(Color c)
        {
            int W = 128, H = 128; var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                t.SetPixel(x, y, new Color(c.r, c.g, c.b, 1f));   // 纯色
            }
            t.Apply(); return MakeSprite(t);
        }
        /// 金色虚线。
        static Sprite Dash()
        {
            int W = 256, H = 8; var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                t.SetPixel(x, y, (x / 10) % 2 == 0 ? new Color(.85f, .66f, .3f, .9f) : new Color(0, 0, 0, 0));
            t.Apply(); return MakeSprite(t);
        }
        /// 平放在地上的贴图。
        SpriteRenderer Flat(string n, Sprite s, Vector3 pos, Vector2 size)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.drawMode = SpriteDrawMode.Simple;
            go.transform.localScale = new Vector3(size.x / s.bounds.size.x, size.y / s.bounds.size.y, 1);
            return sr;
        }
        void FloorText(string s, Vector3 pos, Color c)
        {
            var go = new GameObject("FloorText"); go.transform.SetParent(transform, false);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var tm = go.AddComponent<TextMesh>(); tm.font = UIKit.Font; tm.fontSize = 64; tm.characterSize = .041f;
            tm.anchor = TextAnchor.MiddleCenter; tm.text = s; tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = DieView.LabelMaterial();
        }
        void ZoneLight(Vector3 pos, Color c, float intensity)
        {
            var l = new GameObject("ZoneLight").AddComponent<Light>(); l.transform.SetParent(transform, false);
            l.transform.localPosition = pos; l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = 4.5f;
        }

        // —— 落地特效：冲击波 + 扬尘 + 震镜头 ——
        static Sprite _ring, _puff;
        static Sprite Ring()
        {
            if (_ring) return _ring;
            int S = 128; var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                float a = Mathf.Clamp01(1 - Mathf.Abs(d - .82f) / .12f);
                t.SetPixel(x, y, new Color(1, .9f, .7f, a * a));
            }
            t.Apply(); return _ring = MakeSprite(t);
        }
        static Sprite Puff()
        {
            if (_puff) return _puff;
            int S = 64; var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                t.SetPixel(x, y, new Color(.6f, .52f, .42f, Mathf.Clamp01(1 - d) * .8f));
            }
            t.Apply(); return _puff = MakeSprite(t);
        }

        /// 掉落中的骰子在地上的影子：越接近地面越小、越深。
        IEnumerator FallShadow(DieView d)
        {
            var go = new GameObject("FallShadow");
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Puff();
            float t = 0;
            while (d && !d.Body.isKinematic && t < 3f)
            {
                t += Time.deltaTime;
                var p = d.transform.position;
                float h = Mathf.Clamp01((p.y - transform.position.y - .45f) / 1.8f);   // 0 = 落地，1 = 最高
                go.transform.position = new Vector3(p.x, transform.position.y + .015f, p.z);
                go.transform.localScale = Vector3.one * Mathf.Lerp(1.1f, 2.6f, h);
                sr.color = new Color(0, 0, 0, Mathf.Lerp(.75f, .18f, h));
                if (h < .02f && t > .3f) break;
                yield return null;
            }
            float f = 0; var c0 = sr.color;
            while (f < .25f) { f += Time.deltaTime; sr.color = new Color(0, 0, 0, c0.a * (1 - f / .25f)); yield return null; }
            Destroy(go);
        }

        float _lastLand;
        void Impact(DieView d, Vector3 p, float v)
        {
            float k = Mathf.Clamp01((v - 2f) / 6f);
            if (Time.time - _lastLand > .07f) { sfx?.Land(); _lastLand = Time.time; }
            StartCoroutine(RingFx(new Vector3(p.x, transform.position.y + .02f, p.z), .5f + k * .5f));
            for (int i = 0; i < 4; i++) StartCoroutine(PuffFx(new Vector3(p.x, transform.position.y + .1f, p.z)));
            Shake(.03f + k * .05f);
        }
        IEnumerator RingFx(Vector3 p, float size)
        {
            var go = new GameObject("ShockRing"); go.transform.position = p; go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Ring();
            float t = 0;
            while (t < .35f) { t += Time.deltaTime; float a = t / .35f; go.transform.localScale = Vector3.one * Mathf.Lerp(.2f, size * 2f, Mathf.Sqrt(a)); sr.color = new Color(1, 1, 1, 1 - a); yield return null; }
            Destroy(go);
        }
        IEnumerator PuffFx(Vector3 p)
        {
            var go = new GameObject("Dust"); var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Puff();
            var dir = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0) * Vector3.forward;
            float life = UnityEngine.Random.Range(.45f, .75f), t = 0, s0 = UnityEngine.Random.Range(.25f, .45f);
            var cam = Camera.main;
            while (t < life)
            {
                t += Time.deltaTime; float a = t / life;
                go.transform.position = p + dir * (a * .9f) + Vector3.up * (a * .45f);
                if (cam) go.transform.rotation = cam.transform.rotation;
                go.transform.localScale = Vector3.one * (s0 + a * .6f);
                sr.color = new Color(1, 1, 1, (1 - a) * .7f);
                yield return null;
            }
            Destroy(go);
        }

        float _shake; Vector3 _camBase; bool _shaking;
        public void Shake(float amount)
        {
            var cam = Camera.main; if (!cam) return;
            if (!_shaking) { _camBase = cam.transform.position; _shaking = true; }
            _shake = Mathf.Max(_shake, amount);
        }
        void LateUpdate()
        {
            if (!_shaking) return;
            var cam = Camera.main; if (!cam) { _shaking = false; return; }
            _shake = Mathf.MoveTowards(_shake, 0, Time.deltaTime * .5f);
            if (_shake <= 0.0005f) { cam.transform.position = _camBase; _shaking = false; return; }
            cam.transform.position = _camBase + UnityEngine.Random.insideUnitSphere * _shake;
        }

        void Box(string n, Vector3 pos, Vector3 size, Material m, bool visible)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n; go.transform.SetParent(transform, false);
            go.layer = 2; // Ignore Raycast：骰盘和看不见的天花板/玻璃不能挡住点骰子
            go.transform.localPosition = pos; go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            if (!visible) r.enabled = false; else if (m) r.sharedMaterial = m;
        }

        public void Clear()
        {
            foreach (var d in _dice) if (d) Destroy(d.gameObject);
            foreach (var d in _foes) if (d) Destroy(d.gameObject);
            _dice.Clear(); _foes.Clear();
            ClearTemps();
        }
        public void ClearTemps()
        {
            foreach (var d in _temps) if (d) Destroy(d.gameObject);
            _temps.Clear();
            foreach (var g in _tempLabels) if (g) Destroy(g);
            _tempLabels.Clear();
        }

        public DieView AddFoe(DieDefinition def, Material mat)
        {
            var d = DieView.Create(def, false, mat, transform);
            d.onImpact = Impact;
            d.isEnemy = true; d.showSym = true; d.index = _foes.Count; d.Refresh();   // 怪物的骰子也显示攻 / 防
            d.Body.isKinematic = true; d.transform.localPosition = new Vector3(0, -5, 0);
            _foes.Add(d);
            return d;
        }
        public DieView AddTemp(DieDefinition def, bool core, bool enemy, Material mat)
        {
            var d = DieView.Create(def, core, mat, transform);
            d.onImpact = Impact;
            d.isEnemy = enemy; d.temp = true; d.showSym = false; d.index = _temps.Count; d.Refresh();
            d.Body.isKinematic = true; d.transform.localPosition = new Vector3(0, -5, 0);
            _temps.Add(d);
            return d;
        }

        public DieView Add(DieDefinition def, bool core, Material mat)
        {
            var d = DieView.Create(def, core, mat, transform);
            d.onImpact = Impact;
            d.index = _dice.Count;
            d.Body.isKinematic = true;
            d.transform.localPosition = new Vector3(0, -5, 0);
            _dice.Add(d);
            return d;
        }

        /// 丢出指定的骰子，等全部停下并排好后回调。
        public IEnumerator Throw(IList<DieView> which, Action done)
        {
            sfx?.Roll(which.Count);
            int nMine = 0, nFoe = 0;
            foreach (var d in which) if (d.isEnemy) nFoe++; else nMine++;
            int kMine = 0, kFoe = 0;
            // 没在掷的骰子暂时穿透，免得把正在掷的骰子卡住（例如重掷中间那颗）
            var others = new List<DieView>();
            foreach (var o in _dice) if (o && !which.Contains(o)) others.Add(o);
            foreach (var o in _foes) if (o && !which.Contains(o)) others.Add(o);
            foreach (var o in _temps) if (o && !which.Contains(o)) others.Add(o);
            foreach (var o in others) o.SetSolid(false);

            int order = 0;
            foreach (var d in which)
            {
                // 一颗接一颗落下，看得出是从上面掉的
                if (order++ > 0 && !d.temp) yield return new WaitForSeconds(.04f);   // 先手骰一起掉；其他几乎同时，只差一点听得到哒哒声
                d.Body.isKinematic = false;
                int cnt = d.isEnemy ? nFoe : nMine, k = d.isEnemy ? kFoe++ : kMine++;
                // 从天而降：落在自己那一边（他：金线上方，你：金线下方）
                float x = cnt == 1 ? UnityEngine.Random.Range(-1.9f, 1.9f)   // 单颗：落在自己那半边任何位置
                                   : -1.8f + 3.6f * k / (float)(cnt - 1) + UnityEngine.Random.Range(-.25f, .25f);
                float z = (d.isEnemy ? FoeZ : MyZ) + UnityEngine.Random.Range(-.25f, .25f);
                d.ResetImpact();
                // 起点在镜头看得到的高度，慢一点落下（约 0.8 秒）
                // 刚体开了插值：只改 transform 会被物理盖回去（骰子留在地底下、看不见），所以连刚体的位置一起改
                var start = transform.TransformPoint(new Vector3(x, 1.8f + UnityEngine.Random.Range(0, .2f), z));
                var rot = UnityEngine.Random.rotationUniform;
                d.Body.position = start; d.Body.rotation = rot;
                d.transform.SetPositionAndRotation(start, rot);
                // 带一点横向的力和足够的旋转，落地后一定会翻滚几圈
                d.Body.linearVelocity = new Vector3(UnityEngine.Random.Range(-.8f, .8f), -1.5f, UnityEngine.Random.Range(-.3f, .3f));   // 比较直地落进自己那一边
                d.Body.angularVelocity = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(14f, 20f);
                StartCoroutine(FallShadow(d));
            }
            yield return WaitSettle(which);
            Shake(.02f);   // 全部停下：轻轻「咚」一下
            Rescue(which);
            // 卡在墙边、斜立的骰子再推一下
            for (int tries = 0; tries < 3; tries++)
            {
                var tilted = new List<DieView>();
                foreach (var d in which) if (d.Flatness() < 0.96f) tilted.Add(d);
                if (tilted.Count == 0) break;
                foreach (var d in tilted)
                {
                    d.Body.linearVelocity = new Vector3(UnityEngine.Random.Range(-1f, 1f), 3f, UnityEngine.Random.Range(-1f, 1f));
                    d.Body.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
                }
                yield return WaitSettle(tilted);
            }
            foreach (var o in others) if (o) o.SetSolid(true);
            yield return Arrange();
            done?.Invoke();
        }

        /// 万一有骰子跑出盘子（掉下去或卡在墙外），放回盘子中间再落一次。
        void Rescue(IList<DieView> which)
        {
            foreach (var d in which)
            {
                if (!d) continue;
                var p = transform.InverseTransformPoint(d.transform.position);
                if (p.y < -0.5f || Mathf.Abs(p.x) > halfWidth || Mathf.Abs(p.z) > halfDepth)
                {
                    d.Body.linearVelocity = Vector3.zero;
                    var back = transform.TransformPoint(new Vector3(UnityEngine.Random.Range(-1f, 1f), 1.2f, d.isEnemy ? FoeZ : MyZ));
                    d.Body.position = back; d.transform.position = back;
                    d.Body.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;
                }
            }
        }

        IEnumerator WaitSettle(IList<DieView> which)
        {
            float t = 0, still = 0;
            yield return new WaitForSeconds(0.3f);
            while (t < 4f)
            {
                Rescue(which);   // 万一有骰子掉出场地，马上放回来，不用等
                bool moving = false;
                foreach (var d in which)
                    if (d.Body.linearVelocity.sqrMagnitude > 0.004f || d.Body.angularVelocity.sqrMagnitude > 0.01f) moving = true;
                still = moving ? 0 : still + Time.deltaTime;
                if (still > 0.2f) break;
                t += Time.deltaTime;
                yield return null;
            }
        }

        static float RowX(int i, int n) => (i - (n - 1) / 2f) * (n >= 4 ? 1.15f : 1.35f);

        /// 把骰子排好：敌人的在上排、你的在下排（盾往后退、选中的往前、砸骰的贴到目标前面），文字转正对着镜头。
        public IEnumerator Arrange()
        {
            var all = new List<DieView>(); var to = new List<(Vector3, Quaternion)>(); var from = new List<(Vector3, Quaternion)>();
            void Put(DieView d, Vector3 local)
            {
                d.Body.isKinematic = true;
                all.Add(d); from.Add((d.transform.position, d.transform.rotation));
                to.Add((transform.TransformPoint(local), d.RotationFor(d.TopIndex())));
            }
            foreach (var d in _foes) Put(d, new Vector3(RowX(d.index, _foes.Count), 0.45f, FoeZ));
            foreach (var d in _temps) Put(d, new Vector3(0, 0.45f, d.isEnemy ? FoeZ : PlayerZ));
            if (solo)   // 只排还在盘上的骰子；超过 5 颗分两排
            {
                var act = new List<DieView>(); foreach (var d in _dice) if (d && d.gameObject.activeSelf) act.Add(d);
                int n = act.Count, per = n > 5 ? (n + 1) / 2 : Mathf.Max(1, n);
                for (int i = 0; i < n; i++)
                {
                    int row = i / per, col = i % per, inRow = row == 0 ? Mathf.Min(per, n) : n - per;
                    float z = n > 5 ? (row == 0 ? 0.8f : -0.5f) : 0.15f;
                    if (act[i].selected) z += 0.45f;
                    Put(act[i], new Vector3(RowX(col, inRow), act[i].selected ? 0.75f : 0.45f, z));
                }
            }
            else foreach (var d in _dice)
            {
                if (d.smashing && d.smashTarget != null)
                    Put(d, new Vector3(RowX(d.smashTarget.index, _foes.Count), 0.45f, FoeZ - 0.95f));
                else
                    Put(d, new Vector3(RowX(d.index, _dice.Count), 0.45f, d.blocked ? -2.0f : d.selected ? -0.75f : PlayerZ));
            }
            float t = 0;
            while (t < 1)
            {
                t += Time.deltaTime / 0.3f;
                float e = 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3);
                for (int i = 0; i < all.Count; i++)
                {
                    if (!all[i]) continue;
                    all[i].transform.position = Vector3.Lerp(from[i].Item1, to[i].Item1, e);
                    all[i].transform.rotation = Quaternion.Slerp(from[i].Item2, to[i].Item2, e);
                }
                yield return null;
            }
            // PlaceTempLabels();   // 先手骰头上的「你」「他」拿掉（2026-12-20）
        }

        // —— 先手骰头上的名牌（「你」「他」）——
        readonly List<GameObject> _tempLabels = new List<GameObject>();
        void PlaceTempLabels()
        {
            foreach (var g in _tempLabels) if (g) Destroy(g);
            _tempLabels.Clear();
            foreach (var d in _temps)
            {
                if (!d) continue;
                var go = new GameObject("TempLabel");
                go.transform.SetParent(transform, false);
                go.transform.position = d.transform.position + new Vector3(0, 0.95f, 0.35f);
                go.transform.rotation = Quaternion.Euler(60f, 0, 0);   // 面向镜头
                var tm = go.AddComponent<TextMesh>();
                tm.font = UIKit.Font; tm.fontSize = 64; tm.characterSize = 0.1125f;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                tm.text = d.isEnemy ? "他" : "你";
                tm.color = d.isEnemy ? new Color(1f, .42f, .32f) : new Color(1f, .86f, .5f);
                go.GetComponent<MeshRenderer>().sharedMaterial = DieView.LabelMaterial();
                _tempLabels.Add(go);
            }
        }

        /// 把骰子转到第 i 面朝上（完美格挡 +1 时用）。
        public void ShowFace(DieView d, int i) => d.transform.rotation = d.RotationFor(i);

        /// 拼招时骰子往前撞一下（敌人的骰子往你这边撞）。
        public IEnumerator Punch(IEnumerable<DieView> which)
        {
            var list = new List<DieView>(which);
            var start = new List<Vector3>();
            foreach (var d in list) start.Add(d.transform.position);
            float t = 0;
            while (t < 1)
            {
                t += Time.deltaTime / 0.25f;
                float k = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                for (int i = 0; i < list.Count; i++) if (list[i]) list[i].transform.position = start[i] + new Vector3(0, 0.6f * k, (list[i].isEnemy ? -1.2f : 1.2f) * k);
                yield return null;
            }
            for (int i = 0; i < list.Count; i++) if (list[i]) list[i].transform.position = start[i];
        }
    }

    /// 烛光轻轻闪动。
    public class CandleFlicker : MonoBehaviour
    {
        Light _l; float _base, _seed;
        void Awake() { _l = GetComponent<Light>(); _base = _l.intensity; _seed = UnityEngine.Random.value * 100f; }
        void Update() { _l.intensity = _base * (0.9f + 0.1f * Mathf.PerlinNoise(_seed, Time.time * 2.2f)); }
    }
}
