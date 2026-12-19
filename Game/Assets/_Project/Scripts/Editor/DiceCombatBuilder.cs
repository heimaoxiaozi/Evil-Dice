using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiceCombat.EditorTools
{
    /// 菜单 DiceCombat → Build Scene：一键建立骰子、敌人数据、材质和战斗场景。
    /// 已存在的数据资产不会被覆盖（你在 Inspector 改过的数值会保留）。
    public static class DiceCombatBuilder
    {
        const string Root = "Assets/_Project";

        [MenuItem("DiceCombat/Build Scene", priority = 0)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Folder(Root + "/Data/Dice"); Folder(Root + "/Data/Enemies"); Folder(Root + "/Materials"); Folder(Root + "/Scenes");

            // —— 骰子 ——
            var core = Die("Die_Core", "你的骰", DieLook.Core, "你的骰子。打赢后可以刻上特殊面。", Face.Numbers(1, 2, 3, 4, 5, 6));
            var pub = Die("Die_Public", "普通骰", DieLook.Wood, "普通的木骰。", Face.Numbers(1, 2, 3, 4, 5, 6));
            var bone = Die("Die_Bone", "骨骰", DieLook.Bone, "只有 1、3、5，很容易凑对子", Face.Numbers(1, 1, 3, 3, 5, 5));
            var bloodFaces = Face.Numbers(2, 4, 6, 6, 6); bloodFaces.Add(Face.Of(FaceKind.Skull));
            var blood = Die("Die_Blood", "血骰", DieLook.Blood, "点数大（三面是 6），但有一面骷髅会伤到自己", bloodFaces);

            // —— 敌人 ——
            var ghoul = Enemy("Enemy_Ghoul", e =>
            {
                e.id = "ghoul"; e.displayName = "食尸鬼"; e.floorName = "第一层 · 墓窖"; e.maxHp = 30; e.baseArmor = 0;
                e.trait = EnemyTrait.Gluttony; e.diceCount = 2; e.diceLook = DieLook.Rot; e.traitText = "暴食：每第 2、4 回合封印你一颗普通骰";
                e.intro = "墓窖里啃食尸骨的东西。它不懂防守，只会一直扑上来。\n特质「暴食」：每第 2、4 回合开始，会咬住你一颗普通骰，那一回合不能用。";
                e.tint = new Color(.55f, .75f, .35f);
                e.pattern = new List<IntentDef>
                {
                    new IntentDef { name = "抓挠", kind = IntentKind.Attack, rank = 0, damage = 6 },
                    new IntentDef { name = "抓挠", kind = IntentKind.Attack, rank = 0, damage = 7 },
                    new IntentDef { name = "撕咬", kind = IntentKind.Attack, rank = 1, damage = 11 },
                    new IntentDef { name = "啃食尸骨", kind = IntentKind.Buff, armor = 5, heal = 4 },
                };
            });
            var exec = Enemy("Enemy_Executioner", e =>
            {
                e.id = "exec"; e.displayName = "铁面刽子手"; e.floorName = "第二层 · 刑场"; e.maxHp = 44; e.baseArmor = 3;
                e.trait = EnemyTrait.IronLaw; e.diceCount = 3; e.diceLook = DieLook.Iron; e.initiativeBonus = 1; e.traitText = "铁律：他举盾的回合，对子不能无视护甲";
                e.intro = "戴铁面的刽子手，身上常带 3 点护甲。每第四回合他会举起斧头「处刑」。\n特质「铁律」：他举盾的回合，你的对子不能无视护甲。";
                e.tint = new Color(.7f, .3f, .3f);
                e.pattern = new List<IntentDef>
                {
                    new IntentDef { name = "重劈", kind = IntentKind.Attack, rank = 1, damage = 12 },
                    new IntentDef { name = "举盾", kind = IntentKind.Defend, armor = 8 },
                    new IntentDef { name = "横扫", kind = IntentKind.Attack, rank = 2, damage = 4, hits = 3 },
                    new IntentDef { name = "处刑", kind = IntentKind.Attack, rank = 3, damage = 20, fixedValue = true },
                };
            });

            // —— 材质（URP Lit）——
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { EditorUtility.DisplayDialog("DiceCombat", "找不到 URP Lit shader。请确认项目用的是 Universal 3D 模板。", "好"); return; }
            var mCore = Mat("M_Die_Core", lit, new Color(.86f, .7f, .42f), .45f, 0f);
            var mWood = Mat("M_Die_Wood", lit, new Color(.13f, .1f, .09f), .2f, 0f);
            var mBone = Mat("M_Die_Bone", lit, new Color(.88f, .85f, .76f), .25f, 0f);
            var mBlood = Mat("M_Die_Blood", lit, new Color(.42f, .04f, .06f), .85f, 0f);
            var mFloor = Mat("M_Tray_Felt", lit, new Color(.17f, .165f, .14f), .1f, 0f);
            var mWall = Mat("M_Tray_Wood", lit, new Color(.29f, .2f, .14f), .3f, 0f);
            var textShader = Shader.Find("DiceCombat/DiceText");
            Material mText = null;
            if (textShader != null)
            {
                string tp = Root + "/Materials/M_DiceText.mat";
                mText = AssetDatabase.LoadAssetAtPath<Material>(tp);
                if (mText == null) { mText = new Material(textShader); AssetDatabase.CreateAsset(mText, tp); }
            }

            // —— 场景 ——
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.07f, .05f, .035f);
            cam.fieldOfView = 22f; cam.nearClipPlane = .3f; cam.farClipPlane = 40f;
            camGo.transform.SetPositionAndRotation(new Vector3(0, 15.0f, -3.98f), Quaternion.Euler(75f, 0, 0));
            camGo.AddComponent<AudioListener>();

            var key = new GameObject("Candle Light").AddComponent<Light>();
            key.type = LightType.Directional; key.color = new Color(1f, .82f, .6f); key.intensity = 1.3f; key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(60f, -25f, 0);
            var rim = new GameObject("Rim Light").AddComponent<Light>();
            rim.type = LightType.Point; rim.color = new Color(.6f, .35f, .8f); rim.intensity = 6f; rim.range = 9f;
            rim.transform.position = new Vector3(0, 3f, 3f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.16f, .13f, .18f);

            var boot = new GameObject("CombatBootstrap").AddComponent<CombatBootstrap>();
            boot.coreDie = core; boot.publicDie = pub; boot.specialDice = new List<DieDefinition> { bone, blood };
            boot.enemies = new List<EnemyDefinition> { ghoul, exec };
            boot.coreMat = mCore; boot.woodMat = mWood; boot.boneMat = mBone; boot.bloodMat = mBlood; boot.floorMat = mFloor; boot.wallMat = mWall; boot.diceTextMat = mText;

            string path = Root + "/Scenes/DiceCombat.unity";
            EditorSceneManager.SaveScene(scene, path);
            var list = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("DiceCombat", "战斗场景已生成：\n" + path + "\n\nGame 视图请选竖屏分辨率（例如 1080x1920），然后按 Play。\n骰子和敌人数据在 Assets/_Project/Data，可以直接在 Inspector 改数值。", "好");
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        static DieDefinition Die(string file, string name, DieLook look, string desc, List<Face> faces)
        {
            string p = $"{Root}/Data/Dice/{file}.asset";
            var d = AssetDatabase.LoadAssetAtPath<DieDefinition>(p);
            if (d != null) return d;
            d = ScriptableObject.CreateInstance<DieDefinition>();
            d.displayName = name; d.look = look; d.description = desc; d.faces = faces;
            AssetDatabase.CreateAsset(d, p);
            return d;
        }

        static EnemyDefinition Enemy(string file, System.Action<EnemyDefinition> setup)
        {
            string p = $"{Root}/Data/Enemies/{file}.asset";
            var e = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(p);
            if (e != null) return e;
            e = ScriptableObject.CreateInstance<EnemyDefinition>();
            setup(e);
            AssetDatabase.CreateAsset(e, p);
            return e;
        }

        static Material Mat(string name, Shader s, Color c, float smooth, float metal)
        {
            string p = $"{Root}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
