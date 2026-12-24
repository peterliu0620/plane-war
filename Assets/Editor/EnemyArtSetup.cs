using UnityEditor;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// Phase 4：把资源包里的野猪（hsdsz/Creature）PNG 序列帧复制到 Resources，
    /// 供 EnemyShip 运行时用 Resources.Load 加载做序列帧动画。
    ///
    /// 野猪的 PNG 导入后 textureType 已经是 Sprite，用 AssetDatabase.CopyAsset
    /// 连 .meta 一起搬，import settings 不变；运行时加载不到时退回像素形状，保证能跑。
    /// </summary>
    public static class EnemyArtSetup
    {
        private const string SrcDir = "Assets/Creature/Boar";
        private const string DstDir = "Assets/Resources/EnemyArt/Boar";

        // 只用跑步循环（冲锋）、受击、死亡这几个动作，其余（frozen/shocked 等）不搬
        private static readonly string[] Frames =
        {
            "run", "trot", "walk", "idle",
            "hurt1", "hurt2", "hurt3",
            "die", "attack_2"
        };

        [MenuItem("PlaneWar/Phase4/复制野猪序列帧到 Resources")]
        public static void CopyBoarArt()
        {
            int ok = 0, miss = 0;
            foreach (string f in Frames)
            {
                string src = SrcDir + "/" + f + ".png";
                string dst = DstDir + "/" + f + ".png";
                if (!AssetDatabase.LoadAssetAtPath<Texture2D>(src))
                {
                    miss++;
                    Debug.LogWarning("[Phase4] 缺少源图 " + src);
                    continue;
                }
                if (!AssetDatabase.IsValidFolder("Assets/Resources/EnemyArt")) AssetDatabase.CreateFolder("Assets/Resources", "EnemyArt");
                if (!AssetDatabase.IsValidFolder(DstDir)) AssetDatabase.CreateFolder("Assets/Resources/EnemyArt", "Boar");
                AssetDatabase.CopyAsset(src, dst);
                ok++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("ENEMY_ART_OK copied=" + ok + " missing=" + miss);
        }

        /// <summary>批处理验证：确认资源已就位，返回可加载数量。</summary>
        [MenuItem("PlaneWar/Phase4/验证野猪序列帧")]
        public static void Verify()
        {
            int found = 0;
            foreach (string f in Frames)
            {
                var s = Resources.Load<Sprite>("EnemyArt/Boar/" + f);
                if (s != null) found++;
            }
            Debug.Log("ENEMY_ART_VERIFY found=" + found + "/" + Frames.Length);
        }
    }
}
