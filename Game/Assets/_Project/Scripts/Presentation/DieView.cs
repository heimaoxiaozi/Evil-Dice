using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DiceCombat
{
    /// 一颗 3D 骰子：真实物理滚动，停下后看哪一面朝上。
    /// 面的顺序：0 上(+Y) 1 下(-Y) 2 右(+X) 3 左(-X) 4 前(+Z) 5 后(-Z)
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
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

        readonly TextMesh[] _labels = new TextMesh[6];
        Renderer _rend;
        MaterialPropertyBlock _mpb;
        Color _baseColor;
        public bool selected, blocked, sealedDie, dimmed, smashing;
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
            v.UseArtMesh(def.look, mat);
            v.Body = go.GetComponent<Rigidbody>();
            v.Body.mass = 1f;
            v.Body.linearDamping = 0.2f;
            v.Body.angularDamping = 0.4f;
            v.Body.interpolation = RigidbodyInterpolation.Interpolate;
            v.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = go.GetComponent<BoxCollider>();
            col.material = new PhysicsMaterial("Dice") { bounciness = 0.35f, dynamicFriction = 0.5f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
            for (int i = 0; i < 6; i++) { v._labels[i] = v.MakeLabel(i); v._icons[i] = v.MakeIcon(i); }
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
            if (!_artTex.TryGetValue(look, out var tex)) { tex = Resources.Load<Texture2D>("Dice/Die_" + look); _artTex[look] = tex; }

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
            if (tex != null) { _tex = tex; _baseColor = Color.white; }

            // 墨线描边（Resources/Shaders/DiceInk）
            if (_inkMat == null) { var sh = Shader.Find("DiceCombat/DiceInk"); if (sh != null) { _inkMat = new Material(sh); _inkMat.SetFloat("_Width", 0.022f); } }
            if (_inkMat != null)
            {
                var ink = new GameObject("Ink");
                ink.transform.SetParent(vis.transform, false);
                ink.AddComponent<MeshFilter>().sharedMesh = _artMesh;
                var ir = ink.AddComponent<MeshRenderer>(); ir.sharedMaterial = _inkMat;
                if (isCore)   // 本命骰：金色描边，一眼认出是你最重要的那颗
                {
                    if (_goldInk == null) { _goldInk = new Material(_inkMat); _goldInk.SetColor("_Color", new Color(.95f, .72f, .25f)); _goldInk.SetFloat("_Width", 0.03f); }
                    ir.sharedMaterial = _goldInk;
                }
                ir.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        Texture2D _tex;
        static Material _inkMat, _goldInk;

        TextMesh MakeLabel(int i)
        {
            var go = new GameObject("Face" + i);
            go.transform.SetParent(transform, false);
            Vector3 n = Dirs[i];
            go.transform.localPosition = n * 0.502f;
            Vector3 up = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            go.transform.localRotation = Quaternion.LookRotation(-n, up);
            var tm = go.AddComponent<TextMesh>();
            tm.font = UIKit.Font;
            tm.fontSize = 64;
            tm.characterSize = 0.084f;   // 字号降到 64（省字体贴图），characterSize 放大保持一样大
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
            return tm;
        }

        // —— 特殊面图案（Resources/Icons：骷髅、爆、眼、问号、荆棘）——
        readonly SpriteRenderer[] _icons = new SpriteRenderer[6];
        static readonly Dictionary<FaceKind, Sprite> _iconCache = new Dictionary<FaceKind, Sprite>();
        public static Sprite Icon(FaceKind k)
        {
            if (_iconCache.TryGetValue(k, out var s)) return s;
            string n = k switch { FaceKind.Skull => "skull", FaceKind.Boom => "boom", FaceKind.Eye => "eye", FaceKind.Wild => "wild", FaceKind.Thorn => "thorn", _ => null };
            var tex = n == null ? null : Resources.Load<Texture2D>("Icons/" + n);
            s = tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), tex.width / 0.72f);
            _iconCache[k] = s;
            return s;
        }
        SpriteRenderer MakeIcon(int i)
        {
            var go = new GameObject("Icon" + i);
            go.transform.SetParent(transform, false);
            Vector3 n = Dirs[i];
            go.transform.localPosition = n * 0.506f;
            Vector3 up = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            go.transform.localRotation = Quaternion.LookRotation(-n, up);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.enabled = false;
            return sr;
        }

        public void Refresh()
        {
            var faces = def.faces;
            for (int i = 0; i < 6; i++)
            {
                var f = i < faces.Count ? faces[i] : Face.Num(0);
                var icon = f.IsNumber ? null : Icon(f.kind);
                _icons[i].sprite = icon;
                _icons[i].enabled = icon != null;
                _labels[i].text = icon != null ? "" : f.Label;   // 有图案就不显示字
                _labels[i].color = LabelColor(f);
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
                DieLook.Wood => (0f, .2f),
                _ => (.15f, .4f),
            };
            _mpb.SetFloat("_Metallic", metal);
            _mpb.SetFloat("_Smoothness", smooth);
            _rend.SetPropertyBlock(_mpb);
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
                _ => new Color(0.1f, 0.07f, 0.05f),                // 本命骰：羊皮底、墨字
            };
        }

        /// 现在朝上的是第几面。
        public int TopIndex()
        {
            int best = 0; float bd = -2;
            for (int i = 0; i < 6; i++)
            {
                float d = Vector3.Dot(transform.TransformDirection(Dirs[i]), Vector3.up);
                if (d > bd) { bd = d; best = i; }
            }
            return best;
        }
        public float Flatness() => Vector3.Dot(transform.TransformDirection(Dirs[TopIndex()]), Vector3.up);
        public Face TopFace => def.faces[TopIndex()];

        /// 让第 i 面朝上、文字正对镜头（+Z 为上）。
        public Quaternion RotationFor(int i)
        {
            Quaternion r = Quaternion.FromToRotation(transform.rotation * Dirs[i], Vector3.up) * transform.rotation;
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
            var col = GetComponent<BoxCollider>();
            if (col) col.isTrigger = !solid;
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
