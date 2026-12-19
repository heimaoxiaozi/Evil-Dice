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
        public bool selected, blocked, sealedDie, dimmed;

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
            v.Body = go.GetComponent<Rigidbody>();
            v.Body.mass = 1f;
            v.Body.linearDamping = 0.2f;
            v.Body.angularDamping = 0.4f;
            v.Body.interpolation = RigidbodyInterpolation.Interpolate;
            v.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = go.GetComponent<BoxCollider>();
            col.material = new PhysicsMaterial("Dice") { bounciness = 0.35f, dynamicFriction = 0.5f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
            for (int i = 0; i < 6; i++) v._labels[i] = v.MakeLabel(i);
            v.Refresh();
            return v;
        }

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
            tm.fontSize = 120;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
            return tm;
        }

        public void Refresh()
        {
            var faces = def.faces;
            for (int i = 0; i < 6; i++)
            {
                var f = i < faces.Count ? faces[i] : Face.Num(0);
                _labels[i].text = f.Label;
                _labels[i].color = LabelColor(f);
            }
            var c = _baseColor;
            if (sealedDie) c = Color.Lerp(c, Color.black, 0.75f);
            else if (blocked) c = Color.Lerp(c, new Color(0.35f, 0.5f, 0.85f), 0.55f);
            else if (selected) c = Color.Lerp(c, new Color(1f, 0.45f, 0.2f), 0.45f);
            else if (dimmed) c = Color.Lerp(c, Color.black, 0.45f);
            _rend.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", c);
            _rend.SetPropertyBlock(_mpb);
        }

        Color LabelColor(Face f)
        {
            if (f.kind == FaceKind.Skull) return new Color(1f, 0.25f, 0.2f);
            if (!f.IsNumber) return new Color(1f, 0.78f, 0.3f);
            return def.look switch
            {
                DieLook.Wood => new Color(0.92f, 0.9f, 0.85f),
                DieLook.Blood => new Color(1f, 0.82f, 0.35f),
                DieLook.Bone => new Color(0.25f, 0.2f, 0.15f),
                _ => new Color(0.3f, 0.18f, 0.05f),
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
    }
}
