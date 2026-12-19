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
            DieView.TextMaterial = diceTextMat;
            var sfx = new GameObject("Sfx").AddComponent<Sfx>();

            var tray = new GameObject("DiceTray").AddComponent<DiceTray>();
            tray.sfx = sfx;
            tray.Build(floorMat, wallMat);

            var cam = Camera.main;
            if (cam != null)
            {
                // 3D 骰盘只画在屏幕中间那一段，上下留给 UI
                cam.rect = new Rect(0, CombatUI.BottomFrac, 1, 1 - CombatUI.TopFrac - CombatUI.BottomFrac);
                var pr = cam.GetComponent<PhysicsRaycaster>();
                if (pr == null) pr = cam.gameObject.AddComponent<PhysicsRaycaster>();
                pr.eventMask = ~(1 << 2); // 不打到 Ignore Raycast 层（骰盘、天花板、玻璃）
            }

            var ui = new GameObject("UI").AddComponent<CombatUI>();
            ui.Build();

            var ctrl = gameObject.AddComponent<CombatController>();
            ctrl.boot = this; ctrl.tray = tray; ctrl.ui = ui; ctrl.sfx = sfx;
            ctrl.Begin();
        }
    }
}
