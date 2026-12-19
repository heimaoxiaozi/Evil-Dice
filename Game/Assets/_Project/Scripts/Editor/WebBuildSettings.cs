using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DiceCombat.EditorTools
{
    /// 打包网页版（WebGL）前自动套用适合 Cloudflare 的设定：gzip + 浏览器端解压，不需要服务器额外设定。
    /// GitHub Actions 自动打包和本机菜单打包都会经过这里。
    public class WebBuildSettings : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL) return;
            Apply();
        }

        static void Apply()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.runInBackground = true;   // 网页失去焦点（通知、切换视窗）时也继续跑，否则骰子会停在半空
            PlayerSettings.WebGL.nameFilesAsHashes = true;   // 每次打包文件名都不同：手机不会一直用缓存里的旧版
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Embedded;   // 出错时错误讯息显示函数名，方便找问题
            PlayerSettings.defaultWebScreenWidth = 540;
            PlayerSettings.defaultWebScreenHeight = 960;
            PlayerSettings.productName = "Evil Dice";
            PlayerSettings.WebGL.template = "PROJECT:EvilDice";   // 自适应竖屏 9:16 的网页模板（Assets/WebGLTemplates/EvilDice）
        }

        /// 本机打包：输出到 D:\PathOfExileMobile\WebBuild（需要 Unity Hub 装好 Web Build Support）。
        [MenuItem("DiceCombat/打包网页版（WebGL）", priority = 20)]
        static void BuildLocal()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("DiceCombat", "还没有安装 Web Build Support。\n请在 Unity Hub → Installs → 6000.6.12f1 → Add modules 勾选 Web Build Support。", "好");
                return;
            }
            Apply();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "WebBuild"));
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = outDir, target = BuildTarget.WebGL });
            if (r.summary.result == BuildResult.Succeeded) { Debug.Log($"[DiceCombat] 网页版打包完成：{outDir}"); EditorUtility.RevealInFinder(outDir); }
            else Debug.LogError($"[DiceCombat] 网页版打包失败：{r.summary.result}");
        }
    }
}
