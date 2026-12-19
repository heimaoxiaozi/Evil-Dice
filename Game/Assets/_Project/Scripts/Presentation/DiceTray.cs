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
        public float halfWidth = 2.4f, halfDepth = 1.9f;
        readonly List<DieView> _dice = new List<DieView>();
        public IReadOnlyList<DieView> Dice => _dice;

        public void Build(Material floorMat, Material wallMat)
        {
            Box("Floor", new Vector3(0, -0.1f, 0), new Vector3(halfWidth * 2 + 0.4f, 0.2f, halfDepth * 2 + 0.4f), floorMat, true);
            float h = 1.6f;
            Box("WallL", new Vector3(-halfWidth - 0.15f, h / 2, 0), new Vector3(0.3f, h, halfDepth * 2 + 0.6f), wallMat, true);
            Box("WallR", new Vector3(halfWidth + 0.15f, h / 2, 0), new Vector3(0.3f, h, halfDepth * 2 + 0.6f), wallMat, true);
            Box("WallF", new Vector3(0, h / 2, halfDepth + 0.15f), new Vector3(halfWidth * 2 + 0.6f, h, 0.3f), wallMat, true);
            Box("WallB", new Vector3(0, h / 2, -halfDepth - 0.15f), new Vector3(halfWidth * 2 + 0.6f, 0.35f, 0.3f), wallMat, true);  // 靠镜头的墙做矮，避免挡住骰子
            Box("Ceiling", new Vector3(0, 6f, 0), new Vector3(halfWidth * 2, 0.2f, halfDepth * 2), null, false);                 // 看不见的天花板，防止骰子飞出去
            Box("Glass", new Vector3(0, 3f, -halfDepth - 0.15f), new Vector3(halfWidth * 2 + 0.6f, 6f, 0.3f), null, false);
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
            _dice.Clear();
        }

        public DieView Add(DieDefinition def, bool core, Material mat)
        {
            var d = DieView.Create(def, core, mat, transform);
            d.index = _dice.Count;
            d.Body.isKinematic = true;
            d.transform.localPosition = new Vector3(0, -5, 0);
            _dice.Add(d);
            return d;
        }

        /// 丢出指定的骰子，等全部停下并排好后回调。
        public IEnumerator Throw(IList<DieView> which, Action done)
        {
            sfx?.Roll();
            int k = 0;
            foreach (var d in which)
            {
                d.Body.isKinematic = false;
                float x = -1.4f + 2.8f * (which.Count == 1 ? 0.5f : k / (float)(which.Count - 1));
                d.transform.position = transform.TransformPoint(new Vector3(x, 2.4f + UnityEngine.Random.Range(0, .4f), -halfDepth + 0.6f));
                d.transform.rotation = UnityEngine.Random.rotationUniform;
                d.Body.linearVelocity = new Vector3(UnityEngine.Random.Range(-2f, 2f), -1f, UnityEngine.Random.Range(4.5f, 7f));
                d.Body.angularVelocity = UnityEngine.Random.insideUnitSphere * 22f;
                k++;
            }
            yield return WaitSettle(which);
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
            sfx?.Land();
            yield return Arrange();
            done?.Invoke();
        }

        IEnumerator WaitSettle(IList<DieView> which)
        {
            float t = 0, still = 0;
            yield return new WaitForSeconds(0.3f);
            while (t < 4f)
            {
                bool moving = false;
                foreach (var d in which)
                    if (d.Body.linearVelocity.sqrMagnitude > 0.004f || d.Body.angularVelocity.sqrMagnitude > 0.01f) moving = true;
                still = moving ? 0 : still + Time.deltaTime;
                if (still > 0.2f) break;
                t += Time.deltaTime;
                yield return null;
            }
        }

        /// 把全部骰子排成一排，保持朝上的面不变，文字转正对着镜头。
        public IEnumerator Arrange()
        {
            int n = _dice.Count;
            var from = new List<(Vector3, Quaternion)>();
            var to = new List<(Vector3, Quaternion)>();
            foreach (var d in _dice)
            {
                d.Body.isKinematic = true;
                from.Add((d.transform.position, d.transform.rotation));
                float spacing = n >= 4 ? 1.15f : 1.35f;
                float x = (d.index - (n - 1) / 2f) * spacing;
                float z = d.blocked ? -0.9f : d.selected ? 0.35f : 0f;
                to.Add((transform.TransformPoint(new Vector3(x, 0.45f, z)), d.RotationFor(d.TopIndex())));
            }
            float t = 0;
            while (t < 1)
            {
                t += Time.deltaTime / 0.3f;
                float e = 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3);
                for (int i = 0; i < n; i++)
                {
                    _dice[i].transform.position = Vector3.Lerp(from[i].Item1, to[i].Item1, e);
                    _dice[i].transform.rotation = Quaternion.Slerp(from[i].Item2, to[i].Item2, e);
                }
                yield return null;
            }
        }

        /// 把骰子转到第 i 面朝上（完美格挡 +1 时用）。
        public void ShowFace(DieView d, int i) => d.transform.rotation = d.RotationFor(i);

        /// 拼招时骰子往前撞一下。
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
                for (int i = 0; i < list.Count; i++) list[i].transform.position = start[i] + new Vector3(0, 0.6f * k, 1.2f * k);
                yield return null;
            }
            for (int i = 0; i < list.Count; i++) list[i].transform.position = start[i];
        }
    }
}
