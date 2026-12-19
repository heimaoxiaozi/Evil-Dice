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
        public IReadOnlyList<DieView> Foes => _foes;
        public const float PlayerZ = -0.75f, FoeZ = 1.35f;

        public void Build(Material floorMat, Material wallMat)
        {
            Box("Floor", new Vector3(0, -0.1f, 0), new Vector3(halfWidth * 2 + 0.4f, 0.2f, halfDepth * 2 + 0.4f), floorMat, true);
            float h = 1.6f;
            Box("WallL", new Vector3(-halfWidth - 0.15f, h / 2, 0), new Vector3(0.3f, h, halfDepth * 2 + 0.6f), wallMat, true);
            Box("WallR", new Vector3(halfWidth + 0.15f, h / 2, 0), new Vector3(0.3f, h, halfDepth * 2 + 0.6f), wallMat, true);
            Box("WallF", new Vector3(0, h / 2, halfDepth + 0.15f), new Vector3(halfWidth * 2 + 0.6f, h, 0.3f), wallMat, true);
            Box("WallB", new Vector3(0, h / 2, -halfDepth - 0.15f), new Vector3(halfWidth * 2 + 0.6f, 0.35f, 0.3f), wallMat, true);  // 靠镜头的墙做矮，避免挡住骰子
            // 看不见的高墙 + 天花板：四面都封到 6 高，骰子再怎么弹都飞不出去
            Box("Ceiling", new Vector3(0, 6f, 0), new Vector3(halfWidth * 2 + 1.2f, 0.2f, halfDepth * 2 + 1.2f), null, false);
            Box("GlassB", new Vector3(0, 3f, -halfDepth - 0.15f), new Vector3(halfWidth * 2 + 0.6f, 6f, 0.3f), null, false);
            Box("GlassF", new Vector3(0, 3f, halfDepth + 0.15f), new Vector3(halfWidth * 2 + 0.6f, 6f, 0.3f), null, false);
            Box("GlassL", new Vector3(-halfWidth - 0.15f, 3f, 0), new Vector3(0.3f, 6f, halfDepth * 2 + 0.6f), null, false);
            Box("GlassR", new Vector3(halfWidth + 0.15f, 3f, 0), new Vector3(0.3f, 6f, halfDepth * 2 + 0.6f), null, false);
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
            d.isEnemy = true; d.index = _foes.Count;
            d.Body.isKinematic = true; d.transform.localPosition = new Vector3(0, -5, 0);
            _foes.Add(d);
            return d;
        }
        public DieView AddTemp(DieDefinition def, bool core, bool enemy, Material mat)
        {
            var d = DieView.Create(def, core, mat, transform);
            d.isEnemy = enemy; d.temp = true; d.index = _temps.Count;
            d.Body.isKinematic = true; d.transform.localPosition = new Vector3(0, -5, 0);
            _temps.Add(d);
            return d;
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
            sfx?.Roll(which.Count);
            int nMine = 0, nFoe = 0;
            foreach (var d in which) if (d.isEnemy) nFoe++; else nMine++;
            int kMine = 0, kFoe = 0;
            foreach (var d in which)
            {
                d.Body.isKinematic = false;
                int cnt = d.isEnemy ? nFoe : nMine, k = d.isEnemy ? kFoe++ : kMine++;
                float x = -1.4f + 2.8f * (cnt == 1 ? 0.5f : k / (float)(cnt - 1));
                float dir = d.isEnemy ? -1f : 1f;   // 敌人的骰子从远端往你这边掷
                float z = d.isEnemy ? halfDepth - 0.5f : -halfDepth + 0.6f;
                d.transform.position = transform.TransformPoint(new Vector3(x, 2.4f + UnityEngine.Random.Range(0, .4f), z));
                d.transform.rotation = UnityEngine.Random.rotationUniform;
                d.Body.linearVelocity = new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), -1f, dir * UnityEngine.Random.Range(2.5f, 4f));
                d.Body.angularVelocity = UnityEngine.Random.insideUnitSphere * 18f;
            }
            yield return WaitSettle(which);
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
            sfx?.Land();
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
                    d.transform.position = transform.TransformPoint(new Vector3(UnityEngine.Random.Range(-1f, 1f), 1.2f, d.isEnemy ? FoeZ : PlayerZ));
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
            foreach (var d in _temps) Put(d, new Vector3(d.isEnemy ? 1.1f : -1.1f, 0.45f, 0.1f));
            foreach (var d in _dice)
            {
                if (d.smashing && d.smashTarget != null)
                    Put(d, new Vector3(RowX(d.smashTarget.index, _foes.Count), 0.45f, FoeZ - 0.95f));
                else
                    Put(d, new Vector3(RowX(d.index, _dice.Count), 0.45f, d.blocked ? -1.6f : d.selected ? -0.2f : PlayerZ));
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
            PlaceTempLabels();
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
                tm.font = UIKit.Font; tm.fontSize = 120; tm.characterSize = 0.06f;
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
}
