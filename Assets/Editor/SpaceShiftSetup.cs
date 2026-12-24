#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 时空切换资产准备工具（Phase 2，仅手动调用）。
    ///
    /// 3D 环境要在运行时用 Resources.Load 取 prefab，而资源包默认不在 Resources 目录下，
    /// 所以这里把挑选好的环境 prefab 复制到 Assets/Resources/Starfall3D/。
    /// 复制的是 .prefab 本体，它内部对 mesh / material / 贴图的引用都是按 GUID 解析的，
    /// 原始资产仍在原目录，因此不重复占用磁盘、也不会断链。
    ///
    /// 批处理可 -executeMethod 调用：
    ///   PlaneWar.SpaceShiftSetup.CopyEnvPrefabs
    ///   PlaneWar.SpaceShiftSetup.Verify
    /// </summary>
    public static class SpaceShiftSetup
    {
        private const string ResDir = "Assets/Resources/Starfall3D";

        // 源 prefab 路径 → Resources 下的资源名（不含扩展名）
        private static readonly Dictionary<string, string> Prefabs = new Dictionary<string, string>
        {
            { "Assets/Pure Poly/Free Low Poly Nature Pack/Prefabs/PP_Tree_02.prefab", "PP_Tree_02" },
            { "Assets/Pure Poly/Free Low Poly Nature Pack/Prefabs/PP_Tree_10.prefab", "PP_Tree_10" },
            { "Assets/Pure Poly/Free Low Poly Nature Pack/Prefabs/PP_Birch_Tree_05.prefab", "PP_Birch_Tree_05" },
            { "Assets/Pure Poly/Free Low Poly Nature Pack/Prefabs/PP_Rock_Moss_Grown_09.prefab", "PP_Rock_Moss_Grown_09" },
            { "Assets/Pure Poly/Free Low Poly Nature Pack/Prefabs/PP_Rock_Pile_Forest_Moss_05.prefab", "PP_Rock_Pile_Forest_Moss_05" },
            { "Assets/Pure Poly/Free Low Poly Nature Pack/Prefabs/PP_Forest_Mountain_Moss_01.prefab", "PP_Forest_Mountain_Moss_01" },
            { "Assets/coniferous_forest/Prefabs/trees/SM_large_spruce.prefab", "SM_large_spruce" },
            { "Assets/coniferous_forest/Prefabs/trees/SM_pine.prefab", "SM_pine" },
            { "Assets/coniferous_forest/Prefabs/trees/SM_small_spruce.prefab", "SM_small_spruce" },
            { "Assets/Low Poly Fire Particles/Prefabs/Yellow-FireWood.prefab", "Yellow-FireWood" },
        };

        private const string SkyMatSrc = "Assets/M_MoonFlowersSky/M_Sky_MoonFlowersSky.mat";
        private const string SkyMatName = "M_Sky_MoonFlowersSky";

        [MenuItem("PlaneWar/时空切换-复制 3D 环境资产到 Resources")]
        public static void CopyEnvPrefabs()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder(ResDir);

            int ok = 0, miss = 0;
            foreach (var kv in Prefabs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(kv.Key) == null)
                {
                    miss++;
                    Debug.LogWarning("[时空切换] 缺少源 prefab：" + kv.Key);
                    continue;
                }
                string dest = ResDir + "/" + kv.Value + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(dest) == null)
                    AssetDatabase.CopyAsset(kv.Key, dest);
                ok++;
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(SkyMatSrc) != null)
            {
                string dest = ResDir + "/" + SkyMatName + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(dest) == null)
                    AssetDatabase.CopyAsset(SkyMatSrc, dest);
                ok++;
            }
            else
            {
                miss++;
                Debug.LogWarning("[时空切换] 缺少天空盒材质：" + SkyMatSrc);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("SPACESHIFT_ASSETS_OK copied=" + ok + " missing=" + miss);
        }

        /// <summary>批处理校验：真正 Resources.Load 一遍，确认路径与 GUID 解析都正确。</summary>
        public static void Verify()
        {
            int load = 0, miss = 0;
            foreach (var kv in Prefabs)
            {
                if (Resources.Load<GameObject>("Starfall3D/" + kv.Value) != null) load++;
                else miss++;
            }
            int sky = Resources.Load<Material>("Starfall3D/" + SkyMatName) != null ? 1 : 0;
            Debug.Log("SPACESHIFT_VERIFY_OK resPrefabs=" + load + "/" + Prefabs.Count
                      + " sky=" + sky + " miss=" + miss);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(parent)) return;
            parent = parent.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
