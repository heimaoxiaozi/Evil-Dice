using UnityEditor;
using UnityEngine;

namespace DiceCombat.EditorTools
{
    /// 自动设定素材的导入方式，免得 Unity 默认压缩把像素花边和特效弄糊。
    public class DiceCombatTextureImport : AssetPostprocessor
    {
        public override uint GetVersion() => 4;

        /// 骰子模型要能在运行时读顶点（多面骰从碰撞体模型算出每一面的方向）。
        void OnPreprocessModel()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.Contains("/_Project/Resources/Dice/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.isReadable = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;   // 不用模型自带的材质（mtl 文件本来就没附）
        }

        void OnPreprocessTexture()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.Contains("/_Project/Resources/")) return;
            var ti = (TextureImporter)assetImporter;
            if (path.Contains("/Resources/UI/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.filterMode = path.EndsWith("/frame.png") ? FilterMode.Point : FilterMode.Bilinear;   // 像素花边用点采样，手绘墨线用平滑
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = true;
            }
            else if (path.Contains("/Resources/FX/") || path.Contains("/Resources/Portraits/") || path.Contains("/Resources/Icons/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
