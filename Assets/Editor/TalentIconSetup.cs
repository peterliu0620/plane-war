using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// Phase 5：把 LAYERLAB 剑图标复制进 Resources/TalentIcons，供天赋树「火力线」节点加载。
    /// LAYERLAB 包本身在 Assets/Layer Lab（非 Resources），运行时 Resources.Load 拿不到，
    /// 所以用一个编辑器菜单把它们复制进 Resources，让天赋树真正用上这个外部资源包。
    ///
    /// 菜单：Tools → Starfall → 复制天赋图标到 Resources
    /// 命令行：-executeMethod PlaneWar.TalentIconSetup.CopyIcons
    /// </summary>
    public static class TalentIconSetup
    {
        private const string SrcDir = "Assets/Layer Lab/2D Icons-Sword/Icons";
        private const string DstDir = "Assets/Resources/TalentIcons";

        [MenuItem("Tools/Starfall/复制天赋图标到 Resources")]
        public static void CopyIcons()
        {
            string[] names = { "sword_01.png", "sword_02.png", "sword_03.png" };

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(DstDir))
                AssetDatabase.CreateFolder("Assets/Resources", "TalentIcons");

            int ok = 0;
            foreach (string n in names)
            {
                string src = SrcDir + "/" + n;
                string dst = DstDir + "/" + n;
                if (!File.Exists(src))
                {
                    Debug.LogWarning("[TalentIcon] 缺少源 " + src);
                    continue;
                }
                if (AssetDatabase.CopyAsset(src, dst))
                {
                    ok++;
                    Debug.Log("[TalentIcon] 复制 " + n);
                }
                else
                {
                    Debug.LogWarning("[TalentIcon] 复制失败 " + n);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TalentIcon] TALENT_ICON_OK copied=" + ok + "/3");

            Verify();
        }

        public static void Verify()
        {
            int found = 0;
            foreach (string n in new[] { "sword_01", "sword_02", "sword_03" })
                if (Resources.Load<Sprite>("TalentIcons/" + n) != null) found++;
            Debug.Log("[TalentIcon] TALENT_ICON_VERIFY found=" + found + "/3");
        }
    }
}
