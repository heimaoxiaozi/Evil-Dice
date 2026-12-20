using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceCombat
{
    /// 自动存档：每一场开打前存一次（手机浏览器关掉也不会丢）。
    [Serializable]
    public class RunSave
    {
        const string Key = "evildice_run_v1";
        public string[] plan; public int idx, hp, maxHp, chips, revives;
        public string core; public string[] charms; public int[] events;
        public string[] pubName; public int[] pubLook; public string[] pubFaces;
        public string[] moves; public int slots;   // 装备的招式、招式槽数

        public static string Enc(IEnumerable<Face> faces) => string.Join(",", faces.Select(f => $"{(int)f.kind}.{f.value}.{(int)f.sym}"));
        public static List<Face> Dec(string s)
        {
            var list = new List<Face>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (var p in s.Split(','))
            {
                var kv = p.Split('.');
                var k = (FaceKind)int.Parse(kv[0]); int v = int.Parse(kv[1]);
                var sy = kv.Length > 2 ? (Sym)int.Parse(kv[2]) : Sym.None;   // 旧存档没有符号：按点数自动给
                list.Add(k == FaceKind.Number ? Face.Num(v, sy) : Face.Of(k));
            }
            return list;
        }
        public void Write() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
        public static RunSave Load()
        {
            if (!PlayerPrefs.HasKey(Key)) return null;
            try { var s = JsonUtility.FromJson<RunSave>(PlayerPrefs.GetString(Key)); return s != null && s.plan != null && s.plan.Length > 0 ? s : null; }
            catch { return null; }
        }
        public static void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
    }
}
