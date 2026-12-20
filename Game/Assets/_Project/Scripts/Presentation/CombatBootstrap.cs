using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DiceCombat
{
    /// 场景入口。素材引用由菜单 DiceCombat → Build Scene 自动填好，也可以在 Inspector 里改。
    public class CombatBootstrap : MonoBehaviour
    {
        [Header("骰子")]
        public DieDefinition coreDie;
        public DieDefinition publicDie;
        public List<DieDefinition> specialDice = new List<DieDefinition>();

        [Header("敌人（按层顺序）")]
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();

        [Header("材质")]
        public Material coreMat, woodMat, boneMat, bloodMat, floorMat, wallMat, diceTextMat;

        public Material Mat(DieLook l) => l switch
        {
            DieLook.Core => coreMat, DieLook.Bone => boneMat, DieLook.Blood => bloodMat, _ => woodMat
        };

        void Start()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;   // 失去焦点也不暂停（网页版尤其重要）
            DieView.TextMaterial = diceTextMat;
            var sfx = new GameObject("Sfx").AddComponent<Sfx>();

            // Darkest Dungeon 风配色（直接改材质颜色）
            if (floorMat) floorMat.SetColor("_BaseColor", new Color(.085f, .07f, .055f));   // 暗地面，让两边的光和金线显出来
            if (wallMat) wallMat.SetColor("_BaseColor", new Color(.29f, .2f, .14f));

            // 灯光：主光压暗，让两根蜡烛的暖光成为主角；拿掉偏紫的轮廓光
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { l.intensity = 0.8f; l.color = new Color(1f, .85f, .68f); }
                else if (l.name == "Rim Light") l.enabled = false;
            }
            RenderSettings.ambientLight = new Color(.13f, .11f, .1f);

            var tray = new GameObject("DiceTray").AddComponent<DiceTray>();
            tray.sfx = sfx;
            tray.Build(floorMat, wallMat);

            var cam = Camera.main;
            if (cam != null)
            {
                // 3D 骰盘只画在屏幕中间那一段，上下留给 UI
                cam.rect = new Rect(0, CombatUI.BottomFrac, 1, 1 - CombatUI.TopFrac - CombatUI.BottomFrac);
                cam.backgroundColor = new Color(.07f, .05f, .035f);
                // 镜头拉高、接近俯视（75°）：场地更大，掉在半空的骰子也不会看起来跑到对方那边
                cam.fieldOfView = 22f;   // 视角收窄、镜头拉远：近大远小变轻微，三颗骰子看起来一样高
                cam.transform.SetPositionAndRotation(new Vector3(0, 15.0f, -3.98f), Quaternion.Euler(75f, 0, 0));
                var pr = cam.GetComponent<PhysicsRaycaster>();
                if (pr == null) pr = cam.gameObject.AddComponent<PhysicsRaycaster>();
                pr.eventMask = ~(1 << 2); // 不打到 Ignore Raycast 层（骰盘、天花板、玻璃）
            }

            var ui = new GameObject("UI").AddComponent<CombatUI>();
            ui.Build();

            // 骨骰地牢新玩法（2026-12-20）：BoneController；旧的赌局玩法还在 CombatController，网址加 ?old=1 可以看
            if ((Application.absoluteURL ?? "").Contains("old=1"))
            {
                var old = gameObject.AddComponent<CombatController>();
                old.boot = this; old.tray = tray; old.ui = ui; old.sfx = sfx;
                old.Begin();
                return;
            }
            var ctrl = gameObject.AddComponent<BoneController>();
            ctrl.boot = this; ctrl.tray = tray; ctrl.ui = ui; ctrl.sfx = sfx;
            ctrl.Begin();
        }
    }
}
