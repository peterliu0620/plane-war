using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// Phase 6：把 WarFX（Rainy1024 战争特效包）里的彩色贴图复制进 Resources/WarFX，
    /// 供 Fx 粒子系统加载。Fx.ResolveShape 优先用这些真实贴图，加载不到回退程序化软光斑。
    ///
    /// 为什么只挑「彩色」贴图：WarFX 绝大多数贴图是 A8 单通道 alpha（给 ParticleSystem
    /// 的 Add 材质用），SpriteRenderer 直接用会显示成灰块；只有 FlamesBig / NukeFlames /
    /// SmokeNoise 这类 RGBA 彩色贴图适合直接当粒子 sprite。
    ///
    /// 菜单：Tools → Starfall → 复制 WarFX 特效贴图到 Resources
    /// 命令行：-executeMethod PlaneWar.WarFxTextureSetup.CopyWarFx
    /// </summary>
    public static class WarFxTextureSetup
    {
        // 源（Mobile 版，体积小）：文件名 -> Resources 里的新名字
        private static readonly string[] Sources =
        {
            "Assets/WarFX Assets/WarFX/Mobile/Textures/Flames/WFXM_T_FlamesBig.tga",
            "Assets/WarFX Assets/WarFX/Mobile/Textures/Flames/WFXM_T_NukeFlames.tga",
            "Assets/WarFX Assets/WarFX/Mobile/Textures/Smoke/WFXM_T_SmokeNoise.tga"
        };
        private static readonly string[] Names = { "flame", "nuke", "smoke" };

        private const string DstDir = "Assets/Resources/WarFX";

        [MenuItem("Tools/Starfall/复制 WarFX 特效贴图到 Resources")]
        public static void CopyWarFx()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(DstDir))
                AssetDatabase.CreateFolder("Assets/Resources", "WarFX");

            int ok = 0;
            for (int i = 0; i < Sources.Length; i++)
            {
                string src = Sources[i];
                string dst = DstDir + "/" + Names[i] + ".tga";

                if (!File.Exists(src))
                {
                    Debug.LogWarning("[WarFX] 缺少源 " + src);
                    continue;
                }
                if (File.Exists(dst)) AssetDatabase.DeleteAsset(dst);
                if (!AssetDatabase.CopyAsset(src, dst))
                {
                    Debug.LogWarning("[WarFX] 复制失败 " + src);
                    continue;
                }

                // 转成 Sprite 导入（源是给 ParticleSystem 用的 Default 导入，不是 Sprite）
                var imp = AssetImporter.GetAtPath(dst) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.alphaIsTransparency = true;
                    imp.SaveAndReimport();
                }
                ok++;
                Debug.Log("[WarFX] 复制并转 Sprite：" + Names[i]);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WarFX] WARFX_TEX_OK copied=" + ok + "/" + Names.Length);
            Verify();
        }

        public static void Verify()
        {
            int found = 0;
            foreach (string n in Names)
                if (Resources.Load<Sprite>("WarFX/" + n) != null) found++;
            Debug.Log("[WarFX] WARFX_TEX_VERIFY found=" + found + "/" + Names.Length);
        }
    }
}
