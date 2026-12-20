using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DiceCombat
{
    /// 一颗 3D 骰子：真实物理滚动，停下后看哪一面朝上。
    /// d6 面的顺序：0 上(+Y) 1 下(-Y) 2 右(+X) 3 左(-X) 4 前(+Z) 5 后(-Z)
    /// d8 / d10 / d12：面的方向从碰撞体模型算出来（Resources/Dice/LP-D8Collider 等），骰子有几面就用哪个形状。
    [RequireComponent(typeof(Rigidbody))]
    public class DieView : MonoBehaviour, IPointerClickHandler
    {
        public static readonly Vector3[] Dirs = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

        public DieDefinition def;
        public bool isCore;
        public int index;
        public Action<DieView> onClick;
        public Rigidbody Body { get; private set; }

        /// 骰面文字材质（DiceCombat/DiceText，由 CombatBootstrap 指定）。字体贴图在运行时补上。
        public static Material TextMaterial;
        static bool _hooked;
        public static Material LabelMaterial() => TextMat();
        static Material TextMat()
        {
            if (TextMaterial == null) return UIKit.Font.material;
            TextMaterial.mainTexture = UIKit.Font.material.mainTexture;
            if (!_hooked) { _hooked = true; Font.textureRebuilt += f => { if (f == UIKit.Font && TextMaterial) TextMaterial.mainTexture = f.material.mainTexture; }; }
            return TextMaterial;
        }

        // 每一面：方向（本地）、文字位置、文字往上的方向、字的大小
        Vector3[] _dirs = Dirs;
        Vector3[] _facePos, _faceUp;
        float[] _faceScale;
        public int Sides => _dirs.Length;
        Collider _col;
        TextMesh[] _labels = new TextMesh[6];
        TextMesh[] _hi = new TextMesh[6];   // 凹刻效果：字的右下方一道亮边
        Renderer _rend;
        MaterialPropertyBlock _mpb;
        Color _baseColor;
        public bool selected, blocked, sealedDie, dimmed, smashing;
        public bool showSym = true;   // 你的骰子显示符号（敌人、先手骰、事件骰不显示）
        public bool isEnemy;          // 敌人的骰子（从骰盘远端掷进来，排在上排）
        public bool temp;             // 先手骰之类，用完就收走
        public DieView smashTarget;   // 这颗拿去砸哪颗敌人骰子

        public static DieView Create(DieDefinition def, bool core, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = core ? "Die_Core" : "Die_" + def.displayName;
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * 0.9f;
            var v = go.AddComponent<DieView>();
            v.def = def; v.isCore = core;
            v._rend = go.GetComponent<Renderer>();
            v._rend.sharedMaterial = mat;
            v._baseColor = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            v._mpb = new MaterialPropertyBlock();
            v._col = go.GetComponent<BoxCollider>();
            int sides = def.faces.Count;
            if ((sides == 8 || sides == 10 || sides == 12 || sides == 20) && v.UsePolyhedron(sides, mat)) { }
            else v.UseArtMesh(def.look, mat);
            v.Body = go.GetComponent<Rigidbody>();
            v.Body.mass = 1f;
            v.Body.linearDamping = 0.2f;
            v.Body.angularDamping = 0.4f;
            v.Body.interpolation = RigidbodyInterpolation.Interpolate;
            v.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = v._col;
            col.material = new PhysicsMaterial("Dice") { bounciness = 0.35f, dynamicFriction = 0.5f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
            int n = v._dirs.Length;
            v._labels = new TextMesh[n]; v._icons = new SpriteRenderer[n]; v._hi = new TextMesh[n];
            for (int i = 0; i < n; i++) { v._labels[i] = v.MakeLabel(i); v._icons[i] = v.MakeIcon(i); }
            v.Refresh();
            return v;
        }

        // —— 美术骰子（D:\GameResources\full_dice_set，CC0）——
        // 圆角骰子模型 + 按外观换颜色的空白贴图。找不到素材时就保留方块骰子。
        static Mesh _artMesh;
        static bool _artTried;
        static readonly Dictionary<DieLook, Texture2D> _artTex = new Dictionary<DieLook, Texture2D>();

        void UseArtMesh(DieLook look, Material mat)
        {
            if (!_artTried)
            {
                _artTried = true;
                var meshes = Resources.LoadAll<Mesh>("Dice/LP-D6");
                if (meshes != null && meshes.Length > 0) _artMesh = meshes[0];
                else Debug.LogWarning("[DiceCombat] 找不到 Resources/Dice/LP-D6，先用方块骰子。");
            }
            if (_artMesh == null) return;
            bool typed = look == DieLook.Atk || look == DieLook.Def || look == DieLook.Mag;   // 攻防魔骰：骨骰贴图染色
            if (!_artTex.TryGetValue(look, out var tex)) { tex = Resources.Load<Texture2D>("Dice/Die_" + (typed ? "Bone" : look.ToString())); _artTex[look] = tex; }

            // 模型放在子物体上，按模型大小缩放到 1 个单位，碰撞体和骰面文字都不用改
            var vis = new GameObject("Visual");
            vis.transform.SetParent(transform, false);
            vis.AddComponent<MeshFilter>().sharedMesh = _artMesh;
            var r = vis.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Vector3 size = _artMesh.bounds.size;
            float k = 1f / Mathf.Max(0.001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            vis.transform.localScale = Vector3.one * k;
            vis.transform.localPosition = -_artMesh.bounds.center * k;
            _rend.enabled = false;
            _rend = r;
            if (typed) { _tex = Texture2D.whiteTexture; _baseColor = LookColor(look); }   // 攻防魔骰：鲜艳实色，不用贴图（贴图会把颜色弄灰）
            else if (tex != null) { _tex = tex; _baseColor = Color.white; }

            // 墨线描边（Resources/Shaders/DiceInk）
            // 墨线描边已拿掉（2026-12-20）：从斜上方看只露出一半，像坏掉。改成脚下的光圈 + 你的骰整圈金边贴图
            if (UseInk && _inkMat == null) { var sh = Shader.Find("DiceCombat/DiceInk"); if (sh != null) { _inkMat = new Material(sh); _inkMat.SetFloat("_Width", 0.022f); } }
            if (UseInk && _inkMat != null)
            {
                var ink = new GameObject("Ink");
                ink.transform.SetParent(vis.transform, false);
                ink.AddComponent<MeshFilter>().sharedMesh = _artMesh;
                var ir = ink.AddComponent<MeshRenderer>(); ir.sharedMaterial = _inkMat;
                if (isCore)   // 你的骰：金色描边，一眼认出是你最重要的那颗
                {
                    if (_goldInk == null) { _goldInk = new Material(_inkMat); _goldInk.SetColor("_Color", new Color(.95f, .72f, .25f)); _goldInk.SetFloat("_Width", 0.03f); }
                    ir.sharedMaterial = _goldInk;
                }
                ir.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        Texture2D _tex;
        static Material _inkMat, _goldInk;
        const bool UseInk = false;

        // —— 脚下的光圈：你的骰金色、敌人的骰子暗红色 ——
        static Sprite _haloSprite;
        SpriteRenderer _halo;
        static Sprite HaloSprite()
        {
            if (_haloSprite) return _haloSprite;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + .5f) / N * 2 - 1, dy = (y + .5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                // 中间淡、边缘一圈亮、外面柔柔散开
                float ring = Mathf.Exp(-Mathf.Pow((r - .72f) / .12f, 2));
                float fill = Mathf.Clamp01(1 - r / .8f) * .35f;
                float a = Mathf.Clamp01(Mathf.Max(ring, fill)) * Mathf.Clamp01((1 - r) * 6f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            _haloSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), N / 2f);   // 直径 2 个单位
            return _haloSprite;
        }
        // —— 用途图标：当盾 → 蓝盾牌 + 点数；砸骰 → 橘锤子 + 指向目标的线 ——
        static Sprite _shieldSpr, _hammerSpr;
        static Sprite LoadIcon(string n) { var t = Resources.Load<Texture2D>("Icons/" + n); return t ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), t.width / .85f) : null; }
        GameObject _badge; SpriteRenderer _badgeIcon; TextMesh _badgeNum; LineRenderer _smashLine;
        void UpdateBadge()
        {
            bool show = (blocked || smashing) && !sealedDie && gameObject.activeInHierarchy;
            if (!show) { if (_badge) _badge.SetActive(false); if (_smashLine) _smashLine.enabled = false; return; }
            if (_badge == null)
            {
                if (_shieldSpr == null) { _shieldSpr = LoadIcon("badge_shield"); _hammerSpr = LoadIcon("badge_hammer"); }
                _badge = new GameObject("Badge");
                _badgeIcon = _badge.AddComponent<SpriteRenderer>(); _badgeIcon.sortingOrder = 5;
                var tgo = new GameObject("Num"); tgo.transform.SetParent(_badge.transform, false); tgo.transform.localPosition = new Vector3(0, -.02f, -.01f);
                _badgeNum = tgo.AddComponent<TextMesh>(); _badgeNum.font = UIKit.Font; _badgeNum.fontSize = 64; _badgeNum.characterSize = .07f;
                _badgeNum.anchor = TextAnchor.MiddleCenter; _badgeNum.color = Color.white; _badgeNum.fontStyle = FontStyle.Bold;
                var mr = tgo.GetComponent<MeshRenderer>(); mr.sharedMaterial = LabelMaterial(); mr.sortingOrder = 6;
            }
            _badge.SetActive(true);
            var cam = Camera.main;
            var p = transform.position;
            _badge.transform.position = new Vector3(p.x, p.y + 1f, p.z + .65f);
            if (cam) _badge.transform.rotation = cam.transform.rotation;
            if (blocked)
            {
                _badgeIcon.sprite = _shieldSpr;
                var f = TopFace; int v = f.IsNumber ? f.value : f.kind == FaceKind.Wild ? 6 : 0;
                _badgeNum.text = v.ToString();
                if (_smashLine) _smashLine.enabled = false;
            }
            else
            {
                _badgeIcon.sprite = _hammerSpr; _badgeNum.text = "";
                if (smashTarget)
                {
                    if (_smashLine == null)
                    {
                        _smashLine = new GameObject("SmashLine").AddComponent<LineRenderer>();
                        _smashLine.material = new Material(Shader.Find("Sprites/Default"));
                        _smashLine.widthMultiplier = .07f; _smashLine.positionCount = 12; _smashLine.numCapVertices = 4;
                        _smashLine.startColor = new Color(1f, .55f, .2f, .9f); _smashLine.endColor = new Color(1f, .35f, .1f, .9f);
                    }
                    _smashLine.enabled = true;
                    Vector3 a = p + Vector3.up * .6f, b = smashTarget.transform.position + Vector3.up * .6f;
                    for (int i = 0; i < 12; i++) { float t = i / 11f; _smashLine.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .8f); }
                }
            }
        }

        void LateUpdate()
        {
            UpdateBadge();
            if (!isCore && !isEnemy) return;
            if (_halo == null)
            {
                var go = new GameObject("Halo");
                _halo = go.AddComponent<SpriteRenderer>();
                _halo.sprite = HaloSprite();
                _halo.color = isCore ? new Color(1f, .78f, .3f, .55f) : new Color(.75f, .12f, .1f, .45f);
                go.transform.rotation = Quaternion.Euler(90, 0, 0);
                go.transform.localScale = Vector3.one * .95f;
            }
            var p = transform.position;
            _halo.transform.position = new Vector3(p.x, .03f, p.z);
            _halo.enabled = gameObject.activeInHierarchy && !sealedDie;
        }
        void OnDestroy() { if (_halo) Destroy(_halo.gameObject); if (_badge) Destroy(_badge); if (_smashLine) Destroy(_smashLine.gameObject); }
        void OnDisable() { if (_halo) _halo.enabled = false; if (_badge) _badge.SetActive(false); if (_smashLine) _smashLine.enabled = false; }

        // —— d8 / d10 / d12（D:\GameResources\full_dice_set，CC0）——
        static readonly Dictionary<int, (Mesh vis, Mesh col)> _poly = new Dictionary<int, (Mesh, Mesh)>();
        static Mesh LoadMesh(string n) { var m = Resources.LoadAll<Mesh>("Dice/" + n); return m != null && m.Length > 0 ? m[0] : null; }

        /// 底色（多面骰不用贴图，只用颜色；数字照样是我们自己画的字）
        public static Color LookColor(DieLook look) => look switch
        {
            DieLook.Bone => new Color(.86f, .82f, .7f),
            DieLook.Blood => new Color(.55f, .08f, .07f),
            DieLook.Wood => new Color(.3f, .2f, .13f),
            DieLook.Rot => new Color(.3f, .32f, .2f),
            DieLook.Iron => new Color(.32f, .32f, .34f),
            DieLook.Atk => new Color(1f, .2f, .15f),
            DieLook.Def => new Color(.15f, .48f, 1f),
            DieLook.Mag => new Color(.62f, .25f, 1f),
            _ => new Color(.93f, .84f, .64f),
        };

        bool UsePolyhedron(int sides, Material mat)
        {
            if (!_poly.TryGetValue(sides, out var pm)) { pm = (LoadMesh("LP-D" + sides), LoadMesh("LP-D" + sides + "Collider")); _poly[sides] = pm; }
            if (pm.vis == null || pm.col == null) { Debug.LogWarning($"[DiceCombat] 找不到 d{sides} 模型，改用方块骰子。"); return false; }

            // 大小：按「看起来跟方块骰子一样大」调，尖的形状要放大一点
            Vector3 size = pm.col.bounds.size;
            float target = sides == 8 ? 1.5f : sides == 10 ? 1.4f : sides == 20 ? 1.45f : 1.35f;
            float k = target / Mathf.Max(0.001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            Vector3 off = -pm.col.bounds.center * k;

            var vis = new GameObject("Visual");
            vis.transform.SetParent(transform, false);
            vis.transform.localScale = Vector3.one * k; vis.transform.localPosition = off;
            vis.AddComponent<MeshFilter>().sharedMesh = pm.vis;
            var r = vis.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            _rend.enabled = false; _rend = r;
            var ptex = Resources.Load<Texture2D>($"Dice/Die_{def.look}_D{sides}");   // 有做好的多面骰贴图就用（纹理、磨损、金线）
            if (ptex != null) { _tex = ptex; _baseColor = Color.white; }
            else { _tex = Texture2D.whiteTexture; _baseColor = LookColor(def.look); }

            // 碰撞体：换成凸多面体
            var box = GetComponent<BoxCollider>(); if (box) DestroyImmediate(box);
            var cgo = new GameObject("Collider"); cgo.transform.SetParent(transform, false);
            cgo.transform.localScale = Vector3.one * k; cgo.transform.localPosition = off;
            var mc = cgo.AddComponent<MeshCollider>(); mc.sharedMesh = pm.col; mc.convex = true;
            _col = mc;

            // 墨线描边（已关掉，见上面）
            if (UseInk && _inkMat == null) { var sh = Shader.Find("DiceCombat/DiceInk"); if (sh != null) { _inkMat = new Material(sh); _inkMat.SetFloat("_Width", 0.022f); } }
            if (UseInk && _inkMat != null)
            {
                var ink = new GameObject("Ink"); ink.transform.SetParent(vis.transform, false);
                ink.AddComponent<MeshFilter>().sharedMesh = pm.vis;
                var ir = ink.AddComponent<MeshRenderer>(); ir.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (isCore) { if (_goldInk == null) { _goldInk = new Material(_inkMat); _goldInk.SetColor("_Color", new Color(.95f, .72f, .25f)); _goldInk.SetFloat("_Width", 0.03f); } ir.sharedMaterial = _goldInk; }
                else ir.sharedMaterial = _inkMat;
            }

            // 从碰撞体算出每一面：把法线相同的三角形并成一面
            var verts = pm.col.vertices; var tris = pm.col.triangles;
            var normals = new List<Vector3>(); var centers = new List<Vector3>(); var counts = new List<int>(); var radius = new List<float>();
            var faceVerts = new List<List<Vector3>>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]] * k + off, b = verts[tris[t + 1]] * k + off, c = verts[tris[t + 2]] * k + off;
                Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
                if ((a + b + c).sqrMagnitude > 0 && Vector3.Dot(nrm, a + b + c) < 0) nrm = -nrm;   // 一律朝外
                int f = normals.FindIndex(x => Vector3.Dot(x, nrm) > 0.98f);
                if (f < 0) { normals.Add(nrm); faceVerts.Add(new List<Vector3>()); f = normals.Count - 1; }
                foreach (var p in new[] { a, b, c }) if (!faceVerts[f].Exists(q => (q - p).sqrMagnitude < 1e-6f)) faceVerts[f].Add(p);
            }
            int n = normals.Count;
            if (n != sides) { Debug.LogWarning($"[DiceCombat] d{sides} 算出 {n} 面，改用方块骰子。"); }
            _dirs = normals.ToArray();
            _facePos = new Vector3[n]; _faceUp = new Vector3[n]; _faceScale = new float[n];
            for (int i = 0; i < n; i++)
            {
                var fv = faceVerts[i]; Vector3 c = Vector3.zero; foreach (var p in fv) c += p; c /= fv.Count;
                float rOut = 0;   // 外接半径 × cos(π/边数) ≈ 内切半径，决定字多大
                foreach (var p in fv) rOut = Mathf.Max(rOut, (p - c).magnitude);
                float rIn = rOut * Mathf.Cos(Mathf.PI / Mathf.Max(3, fv.Count));
                _facePos[i] = c + _dirs[i] * .004f;
                // 字往上的方向：指向离中心最远的那个顶点（三角形面就是指向尖角）
                Vector3 far = fv[0]; foreach (var p in fv) if ((p - c).sqrMagnitude > (far - c).sqrMagnitude) far = p;
                _faceUp[i] = Vector3.ProjectOnPlane(far - c, _dirs[i]).normalized;
                _faceScale[i] = Mathf.Clamp(rIn / 0.38f, .4f, 1f);
            }
            return true;
        }

        TextMesh MakeLabel(int i)
        {
            var go = new GameObject("Face" + i);
            go.transform.SetParent(transform, false);
            PlaceOnFace(go.transform, i, .502f);
            var tm = go.AddComponent<TextMesh>();
            tm.font = UIKit.Font;
            tm.fontSize = 64;
            tm.characterSize = 0.084f * (_faceScale != null ? _faceScale[i] : 1f);   // 字号 64（省字体贴图），多面骰按面的大小缩字
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
            // 凹刻：同样的字往右下偏一点、颜色较亮，放在墨字后面，看起来像刻进去的槽口边缘
            var hgo = new GameObject("Hi"); hgo.transform.SetParent(go.transform, false);
            hgo.transform.localPosition = new Vector3(.018f, -.018f, .0015f);
            var hm = hgo.AddComponent<TextMesh>();
            hm.font = tm.font; hm.fontSize = tm.fontSize; hm.characterSize = tm.characterSize; hm.anchor = tm.anchor; hm.alignment = tm.alignment;
            hgo.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
            hgo.GetComponent<MeshRenderer>().sortingOrder = 0;      // 亮边一定画在墨字底下
            go.GetComponent<MeshRenderer>().sortingOrder = 1;
            _hi[i] = hm;
            return tm;
        }

        // —— 特殊面图案（Resources/Icons：骷髅、爆、眼、问号、荆棘）——
        SpriteRenderer[] _icons = new SpriteRenderer[6];
        void PlaceOnFace(Transform t, int i, float cubeDist)
        {
            Vector3 n = _dirs[i];
            if (_facePos == null)
            {
                t.localPosition = n * cubeDist;
                Vector3 up = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
                t.localRotation = Quaternion.LookRotation(-n, up);
            }
            else
            {
                t.localPosition = _facePos[i] + n * (cubeDist - .5f);
                t.localRotation = Quaternion.LookRotation(-n, _faceUp[i]);
            }
        }
        static readonly Dictionary<FaceKind, Sprite> _iconCache = new Dictionary<FaceKind, Sprite>();
        public static Sprite Icon(FaceKind k)
        {
            if (_iconCache.TryGetValue(k, out var s)) return s;
            string n = k switch { FaceKind.Skull => "skull", FaceKind.Boom => "boom", FaceKind.Eye => "eye", FaceKind.Wild => "wild", FaceKind.Thorn => "thorn", FaceKind.Blood => "blood", FaceKind.Coin => "coin", _ => null };
            var tex = n == null ? null : Resources.Load<Texture2D>("Icons/" + n);
            s = tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), tex.width / 0.72f);
            _iconCache[k] = s;
            return s;
        }
        SpriteRenderer MakeIcon(int i)
        {
            var go = new GameObject("Icon" + i);
            go.transform.SetParent(transform, false);
            PlaceOnFace(go.transform, i, .506f);
            if (_faceScale != null) go.transform.localScale = Vector3.one * _faceScale[i];
            var sr = go.AddComponent<SpriteRenderer>();
            sr.enabled = false;
            return sr;
        }

        public void Refresh()
        {
            var faces = def.faces;
            for (int i = 0; i < _labels.Length; i++)
            {
                var f = i == _overIdx ? _over : i < faces.Count ? faces[i] : Face.Num(0);
                var icon = f.IsNumber ? null : Icon(f.kind);
                _icons[i].sprite = icon;
                _icons[i].enabled = icon != null;
                _labels[i].text = icon != null ? "" : f.Label;   // 有图案就不显示字
                bool hasTag = !string.IsNullOrEmpty(f.tag);
                bool symOn = icon == null && f.IsNumber && !temp && (showSym || hasTag);
                float baseCs = 0.084f * (_faceScale != null ? _faceScale[i] : 1f);
                // 数字 + 符号都要塞进这一面：两行一起缩小，符号字小一点
                _labels[i].characterSize = symOn ? baseCs * .7f : baseCs;
                _labels[i].lineSpacing = symOn ? .8f : 1f;
                if (symOn) _labels[i].text = $"{f.Label}\n<size=44>{(hasTag ? f.tag : Face.SymName(f.Symbol))}</size>";
                if (_hi[i] != null) { _hi[i].characterSize = _labels[i].characterSize; _hi[i].lineSpacing = _labels[i].lineSpacing; }
                var lc = LabelColor(f);
                _labels[i].color = lc;
                if (_hi[i] != null) { _hi[i].text = _labels[i].text; _hi[i].color = EdgeColor(lc); }
            }
            var c = _baseColor;
            if (sealedDie) c = Color.Lerp(c, Color.black, 0.75f);
            else if (smashing) c = Color.Lerp(c, new Color(0.95f, 0.35f, 0.15f), 0.6f);
            else if (blocked) c = Color.Lerp(c, new Color(0.35f, 0.5f, 0.85f), 0.55f);
            else if (selected) c = Color.Lerp(c, new Color(1f, 0.45f, 0.2f), 0.45f);
            else if (dimmed) c = Color.Lerp(c, Color.black, 0.45f);
            _rend.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", c);
            if (_tex != null) _mpb.SetTexture("_BaseMap", _tex);
            // 每种骰子的质感：铁骰有金属反光、血骰湿亮、骨骰和腐骨骰粗糙
            var (metal, smooth) = def.look switch
            {
                DieLook.Iron => (.85f, .6f),
                DieLook.Blood => (0f, .35f),   // 反光调弱，不再有白色光斑
                DieLook.Bone => (0f, .25f),
                DieLook.Rot => (0f, .08f),
                DieLook.Atk or DieLook.Def or DieLook.Mag => (0f, .5f),
                DieLook.Wood => (0f, .2f),
                _ => (.15f, .4f),
            };
            _mpb.SetFloat("_Metallic", metal);
            _mpb.SetFloat("_Smoothness", smooth);
            _rend.SetPropertyBlock(_mpb);
        }

        /// 凹刻亮边：比骰子底色亮一点（深色字配浅亮边、浅色字配暗边）。
        Color EdgeColor(Color label)
        {
            float lum = label.r * .3f + label.g * .59f + label.b * .11f;
            return lum < .45f ? new Color(1f, .95f, .82f, .35f) : new Color(0f, 0f, 0f, .65f);
        }

        Color LabelColor(Face f)
        {
            if (f.kind == FaceKind.Skull) return def.look == DieLook.Blood ? new Color(1f, 0.92f, 0.8f) : new Color(1f, 0.25f, 0.2f);
            bool lightFace = def.look == DieLook.Core || def.look == DieLook.Bone;
            if (!f.IsNumber) return lightFace ? new Color(0.5f, 0.1f, 0.06f) : new Color(1f, 0.78f, 0.3f);
            return def.look switch
            {
                DieLook.Wood => new Color(0.86f, 0.76f, 0.56f),    // 黑木骰：旧羊皮色字
                DieLook.Blood => new Color(0.95f, 0.82f, 0.55f),   // 血骰：淡金字
                DieLook.Bone => new Color(0.22f, 0.15f, 0.1f),     // 骨骰：深褐墨字
                DieLook.Rot => new Color(0.78f, 0.84f, 0.55f),     // 腐骨骰：病绿字
                DieLook.Iron => new Color(0.95f, 0.55f, 0.25f),    // 铁骰：炭火橙字
                DieLook.Atk or DieLook.Def or DieLook.Mag => Color.white,   // 攻防魔骰：白字
                _ => new Color(0.02f, 0.015f, 0.01f),              // 你的骰（金色）：黑字
            };
        }

        /// 现在朝上的是第几面。
        public int TopIndex()
        {
            int best = 0; float bd = -2;
            for (int i = 0; i < _dirs.Length; i++)
            {
                float d = Vector3.Dot(transform.TransformDirection(_dirs[i]), Vector3.up);
                if (d > bd) { bd = d; best = i; }
            }
            return best;
        }
        public float Flatness() => Vector3.Dot(transform.TransformDirection(_dirs[TopIndex()]), Vector3.up);
        public Face TopFace { get { int i = TopIndex(); if (i == _overIdx) return _over; return i < def.faces.Count ? def.faces[i] : Face.Num(0); } }

        // 这回合暂时改掉朝上那面（筹码改点、Joker 连胜奖励、灌铅）；重掷或下回合就没了
        int _overIdx = -1; Face _over;
        public bool HasOverride => _overIdx >= 0;
        public void SetOverride(Face f) { _overIdx = TopIndex(); _over = f; Refresh(); }
        public void ClearOverride() { if (_overIdx < 0) return; _overIdx = -1; Refresh(); }
        public int MaxNumber => def.faces.Where(x => x.IsNumber).Select(x => x.value).DefaultIfEmpty(6).Max();

        /// 让第 i 面朝上、文字正对镜头（+Z 为上）。
        public Quaternion RotationFor(int i)
        {
            Quaternion r = Quaternion.FromToRotation(transform.rotation * _dirs[i], Vector3.up) * transform.rotation;
            Vector3 labelUp = r * _labels[i].transform.localRotation * Vector3.up;
            labelUp.y = 0;
            if (labelUp.sqrMagnitude > 0.001f)
            {
                float yaw = Vector3.SignedAngle(labelUp.normalized, Vector3.forward, Vector3.up);
                r = Quaternion.AngleAxis(yaw, Vector3.up) * r;
            }
            return r;
        }

        public void OnPointerClick(PointerEventData e) => onClick?.Invoke(this);

        // —— 落地：第一次重重砸到地上时通知骰盘（扬尘、冲击波、震镜头）——
        public Action<DieView, Vector3, float> onImpact;
        bool _impacted;
        public void ResetImpact() => _impacted = false;
        /// 暂时让这颗骰子不跟其他骰子碰撞（别的骰子在掷的时候用），点击照样有效。
        public void SetSolid(bool solid)
        {
            if (_col) _col.isTrigger = !solid;   // 凸多面体碰撞体也支持触发器
        }
        void OnCollisionEnter(Collision c)
        {
            if (_impacted || Body == null || Body.isKinematic) return;
            float v = c.relativeVelocity.magnitude;
            if (v < 2f) return;   // 从 3 米高落下约 7~8 m/s
            _impacted = true;
            onImpact?.Invoke(this, c.contactCount > 0 ? c.GetContact(0).point : transform.position, v);
        }
    }
}
