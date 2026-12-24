#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 工程准备工具（仅手动调用，不在编辑器启动时自动执行）。
    ///
    /// 交付包已自带场景、Build Settings、以及生成好的预制体与动画资产，
    /// 所以「打开工程直接点 Play」不需要运行本脚本。
    /// 刻意去掉 [InitializeOnLoad] + delayCall：自动 SaveAssets 会在全新导入时
    /// 引发额外的资源刷新／域重载，是批处理导入卡在脚本编译阶段的隐患。
    ///
    /// 菜单用途：
    ///   PlaneWar/生成预制体与动画资产  —— 重建 Resources/Prefabs 与 Resources/Animation
    ///   PlaneWar/生成场景并加入 Build Settings
    ///   PlaneWar/输入系统设为 Both      —— 并入别的工程时用
    /// 批处理可用 -executeMethod 调用。
    /// </summary>
    public static class PlaneWarSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/PlaneWar.unity";
        private const string PrefabDir = "Assets/Resources/Prefabs";
        private const string AnimDir = "Assets/Resources/Animation";

        // ---------- 预制体与动画资产（第 5 周预制体 / 第 8 周动画） ----------

        [MenuItem("PlaneWar/生成预制体与动画资产")]
        public static void CreateAssets()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder(PrefabDir);
            EnsureFolder(AnimDir);

            CreateEnemyPrefab();
            CreateBulletPrefab();
            CreatePickupPrefab();

            CreateAnimator("TitleBreath", BuildBreathClip(), true);
            CreateAnimator("FadeIn", BuildFadeInClip(), false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("PLANEWAR_ASSETS_OK prefabs=" + CountPrefabs()
                      + " controllers=" + CountControllers());
        }

        private static void CreateEnemyPrefab()
        {
            var go = new GameObject("Enemy");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 6;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;

            go.AddComponent<EnemyShip>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Enemy.prefab");
            Object.DestroyImmediate(go);
        }

        private static void CreateBulletPrefab()
        {
            var go = new GameObject("Bullet");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 7;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;

            go.AddComponent<Bullet>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Bullet.prefab");
            Object.DestroyImmediate(go);
        }

        private static void CreatePickupPrefab()
        {
            var go = new GameObject("Pickup");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 8;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;

            go.AddComponent<Pickup>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Pickup.prefab");
            Object.DestroyImmediate(go);
        }

        /// <summary>标题呼吸：2.4 秒一个来回，只改 localScale，不引用任何贴图。</summary>
        private static AnimationClip BuildBreathClip()
        {
            var clip = new AnimationClip { name = "TitleBreath" };
            var scale = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1.2f, 1.065f),
                new Keyframe(2.4f, 1f));
            var one = AnimationCurve.Constant(0f, 2.4f, 1f);
            clip.SetCurve("", typeof(Transform), "m_LocalScale.x", scale);
            clip.SetCurve("", typeof(Transform), "m_LocalScale.y", scale);
            clip.SetCurve("", typeof(Transform), "m_LocalScale.z", one);
            return clip;
        }

        /// <summary>结算标题淡入：从 0.85 倍放大到 1.05 再回 1.0，配合透明度更直观。</summary>
        private static AnimationClip BuildFadeInClip()
        {
            var clip = new AnimationClip { name = "FadeIn" };
            var scale = new AnimationCurve(
                new Keyframe(0f, 0.86f),
                new Keyframe(0.35f, 1.06f),
                new Keyframe(0.6f, 1f));
            var one = AnimationCurve.Constant(0f, 0.6f, 1f);
            clip.SetCurve("", typeof(Transform), "m_LocalScale.x", scale);
            clip.SetCurve("", typeof(Transform), "m_LocalScale.y", scale);
            clip.SetCurve("", typeof(Transform), "m_LocalScale.z", one);
            return clip;
        }

        private static void CreateAnimator(string name, AnimationClip clip, bool loop)
        {
            string clipPath = AnimDir + "/" + name + ".anim";
            string ctrlPath = AnimDir + "/" + name + ".controller";

            AssetDatabase.DeleteAsset(clipPath);
            AssetDatabase.DeleteAsset(ctrlPath);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, clipPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddMotion(clip);
            AssetDatabase.SaveAssets();
        }

        private static int CountPrefabs()
        {
            int n = 0;
            string[] names = { "Enemy", "Bullet", "Pickup" };
            for (int i = 0; i < names.Length; i++)
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + names[i] + ".prefab") != null) n++;
            return n;
        }

        private static int CountControllers()
        {
            int n = 0;
            string[] names = { "TitleBreath", "FadeIn" };
            for (int i = 0; i < names.Length; i++)
                if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimDir + "/" + names[i] + ".controller") != null) n++;
            return n;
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

        // ---------- 场景 ----------

        [MenuItem("PlaneWar/生成场景并加入 Build Settings")]
        public static void BuildScene()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            foreach (var s in list)
            {
                if (s.path == ScenePath) { found = true; break; }
            }
            if (!found)
            {
                list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("PLANEWAR_SCENE_OK path=" + ScenePath
                      + " buildScenes=" + EditorBuildSettings.scenes.Length);
        }

        /// <summary>并入默认使用新输入系统的工程时，把输入处理改成 Both。</summary>
        [MenuItem("PlaneWar/输入系统设为 Both（并入其它工程时用）")]
        public static void SetInputBothMenu()
        {
            try { SetInputBoth(); Debug.Log("PLANEWAR_INPUT_BOTH_OK"); }
            catch (System.Exception e) { Debug.LogWarning("PLANEWAR_INPUT_BOTH_FAIL " + e.Message); }
        }

        /// <summary>供批处理编译验证调用：能执行到这一行说明脚本已全部编译通过。</summary>
        public static void VerifyBuild()
        {
            // 真正用 Resources.Load 取一遍：路径大小写写错、资源没打进 Resources，
            // AssetDatabase 数文件照样是 3，但这里会返回 null——这才是运行时会踩的坑。
            int loadPrefabs = 0;
            if (Resources.Load<GameObject>("Prefabs/Enemy") != null) loadPrefabs++;
            if (Resources.Load<GameObject>("Prefabs/Bullet") != null) loadPrefabs++;
            if (Resources.Load<GameObject>("Prefabs/Pickup") != null) loadPrefabs++;

            int loadCtrls = 0;
            if (Resources.Load<RuntimeAnimatorController>("Animation/TitleBreath") != null) loadCtrls++;
            if (Resources.Load<RuntimeAnimatorController>("Animation/FadeIn") != null) loadCtrls++;

            // Phase 6：验证程序化音频合成不抛异常（4 首 BGM + 5 个新音效）
            int audioOk = 0;
            string[] audioKeys = { "bgm_menu", "bgm_battle", "bgm_boss", "bgm_space",
                                   "shield", "shift", "victory", "click", "boss" };
            for (int i = 0; i < audioKeys.Length; i++)
                if (AudioSynth.Clip(audioKeys[i]) != null) audioOk++;

            // Phase 6：WarFX 特效贴图是否就位（复制过则 1，否则回退程序化软光斑）
            int warfx = Resources.Load<Sprite>("WarFX/flame") != null ? 1 : 0;

            // Phase 7：多关卡数据驱动自检（levels.txt 解析 + 每关波次生成）
            int levelCount = GameConfig.Levels.Count;
            int levelWavesTotal = 0;
            for (int i = 0; i < GameConfig.Levels.Count; i++)
                levelWavesTotal += GameConfig.WavesForLevel(GameConfig.Levels[i]).Count;

            Debug.Log("PLANEWAR_COMPILE_OK scenes=" + EditorBuildSettings.scenes.Length
                      + " waves=" + GameConfig.Waves.Count
                      + " evidence=" + CourseEvidence.Lines().Length
                      + " prefabs=" + CountPrefabs()
                      + " controllers=" + CountControllers()
                      + " resLoadPrefabs=" + loadPrefabs
                      + " resLoadCtrl=" + loadCtrls
                      + " audio=" + audioOk + "/" + audioKeys.Length
                      + " warfx=" + warfx
                      + " levels=" + levelCount
                      + " levelWaves=" + levelWavesTotal);
        }

        private static void SetInputBoth()
        {
            PropertyInfo p = typeof(PlayerSettings).GetProperty(
                "activeInputHandler", BindingFlags.Public | BindingFlags.Static);
            if (p == null || !p.CanWrite) return;

            // 0 = Input Manager(Old), 1 = Input System(New), 2 = Both
            if (p.PropertyType.IsEnum)
                p.SetValue(null, System.Enum.ToObject(p.PropertyType, 2), null);
            else
                p.SetValue(null, System.Convert.ChangeType(2, p.PropertyType), null);
        }
    }
}
#endif
