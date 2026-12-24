using System.Collections.Generic;
using UnityEngine;

namespace PlaneWar
{
    /// <summary>
    /// 3D 时空环境（Phase 2）：把资源包里的低多边形森林 / 针叶林 / 篝火 / 天空盒
    /// 拼成一个「纵深走廊」，实现 2D 弹幕空域 → 3D 纵深战场的视觉切换。
    ///
    /// 设计要点：
    ///   ① 只从 Resources/Starfall3D 取 prefab（Phase 0 已用编辑器脚本把需要的资产复制进去）；
    ///   ② 所有 3D 物件都放在游戏平面 z&gt;0 的前方，相机切透视后它们自然向后收窄，形成景深；
    ///   ③ 每帧向相机方向滚动并回收，模拟「飞机向前突进穿过森林」；
    ///   ④ 材质兜底：资源包自带的 Nature/Standard 着色器在 URP 下会花屏，运行时统一换成 URP Lit，
    ///      保留原贴图与主色，保证任意管线下都能正常显示。
    /// </summary>
    public class SpaceEnvironment3D
    {
        // 从资源包挑选的 prefab（key = Resources/Starfall3D 下的资源名）
        private static readonly string[] TreeKeys =
        {
            "Starfall3D/PP_Tree_02",
            "Starfall3D/PP_Tree_10",
            "Starfall3D/PP_Birch_Tree_05",
            "Starfall3D/SM_large_spruce",
            "Starfall3D/SM_pine",
            "Starfall3D/SM_small_spruce",
        };

        private static readonly string[] RockKeys =
        {
            "Starfall3D/PP_Rock_Moss_Grown_09",
            "Starfall3D/PP_Rock_Pile_Forest_Moss_05",
        };

        private const string MountainKey = "Starfall3D/PP_Forest_Mountain_Moss_01";
        private const string BonfireKey = "Starfall3D/Yellow-FireWood";
        private const string SkyboxKey = "Starfall3D/M_Sky_MoonFlowersSky";

        private Transform root;
        private readonly List<Scenery> scenery = new List<Scenery>();
        private Material urpLit;
        private Terrain groundTerrain;   // Phase 16：引用战场地形，用于把树/岩石/篝火精确「种」到地面上

        private class Scenery
        {
            public Transform t;
            public float parallax;   // 滚动速度系数（远处山更慢，近处树更快）
            public bool keepX;       // 回收时是否保持原 X（篝火这类走廊中央点缀）
            public float recycleZ = 2f;   // Phase 14：回收阈值（远景如山用更大值，避免滚进玩家飞行区 z 0~8）
        }

        /// <summary>在宿主（GameRoot）下搭建 3D 环境，默认隐藏（2D 态）。</summary>
        public void Build(Transform host)
        {
            var go = new GameObject("Space3D_Environment");
            go.transform.SetParent(host, false);
            root = go.transform;

            urpLit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (urpLit == null || urpLit.shader == null)
                urpLit = new Material(Shader.Find("Standard"));   // 极端兜底

            BuildLighting();
            BuildGround();
            ScatterCorridor();
            BuildMountains();
            BuildBonfire();
            BuildAirWalls();
            ApplySkybox();

            root.gameObject.SetActive(false);
            Debug.Log("[时空切换] 3D 环境已构建，走廊物件 " + scenery.Count + " 个");
        }

        public void SetVisible(bool v)
        {
            if (root != null) root.gameObject.SetActive(v);
        }

        /// <summary>3D 态每帧向前滚动（飞机向前突进），出界的物件回到远处。</summary>
        public void Scroll(float dt)
        {
            if (root == null || !root.gameObject.activeSelf) return;
            float speed = BalanceConfig.ShiftScrollSpeed;
            float depth = BalanceConfig.ShiftEnvDepth;
            for (int i = 0; i < scenery.Count; i++)
            {
                Scenery s = scenery[i];
                if (s.t == null) continue;
                Vector3 p = s.t.position;
                p.z -= speed * s.parallax * dt;
                // 回收阈值改为 2f：3D 物件滚到玩家平面（z=0）前方 2 单位就回收，
                // 绝不穿过玩家跑到相机之间——否则 Opaque 物件会写入深度缓冲，
                // 把玩家/敌人这些 Transparent 精灵挡住（深度测试失败而不渲染）。
                if (p.z < s.recycleZ)
                {
                    p.z = depth + Random.Range(0f, 8f);
                    if (!s.keepX)
                        p.x = p.x > 0f ? Random.Range(6.2f, 9.2f) : Random.Range(-9.2f, -6.2f);
                }
                s.t.position = p;
            }
        }

        // ---------- 搭建细节 ----------

        /// <summary>
        /// 3D 战场光照（Phase 11 修复）：之前场景里没有任何灯光，而树/岩石/山/篝火木头
        /// 用的都是 URP Lit 材质——没有光照它们就是全黑，在暗色夜空下「看不见」，
        /// 导致针叶林 / 篝火等扩展包元素看起来像没接入。这里补一盏暖色方向光 + 暗蓝环境光。
        /// 方向光挂在本环境根下，随 3D 态显隐；环境光是全局 Ambient，但 2D 精灵不受光照影响，无副作用。
        /// </summary>
        private void BuildLighting()
        {
            // 方向光：暖白，斜向下照亮纵深走廊（树/岩石/山/篝火的主光源）
            var dlGo = new GameObject("Env_DirectionalLight");
            dlGo.transform.SetParent(root, false);
            var dl = dlGo.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.color = new Color(1f, 0.92f, 0.78f);
            dl.intensity = 1.15f;
            dl.shadows = LightShadows.None;   // 无阴影省性能，弹幕游戏无需精确阴影
            dlGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            // 环境光：暗蓝，让背光面也有基础亮度，彻底消除「全黑剪影」
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.45f, 0.55f);
        }

        private void BuildGround()
        {
            // Phase 10：优先用 AirWall 资源包的真实地形（New Terrain.asset）作为 3D 战场地面，
            // 加载失败 / 数据缺失则回退程序化 Plane，保证场景永远有地面、游戏永不崩。
            if (TryBuildTerrainGround()) return;
            BuildPlaneGround();
        }

        /// <summary>加载 AirWall 包的 TerrainData，创建真实地形地面。成功返回 true，失败回退 false。</summary>
        private bool TryBuildTerrainGround()
        {
            TerrainData td = Resources.Load<TerrainData>("Starfall3D/NewTerrain");
            if (td == null) return false;

            try
            {
                // TerrainData 默认 1000×1000 过大，缩到战场尺度（宽 60 × 高 10 × 纵深 70）
                // Phase 14：高度 22→10，压低地形起伏，避免高耸山体堵满 3D 视野
                td.size = new Vector3(60f, 10f, 70f);

                // Phase 15 修复「地面棋盘格」：AirWall 包 NewTerrain 自带的 terrain layers 引用的贴图
                // 未随包导入（GUID 断裂 → 数组里是 null 项而非空数组），旧的「null/空才兜底」判断永远不命中，
                // 地面就用 null 贴图渲染成灰白棋盘格。现改为【无条件】覆盖成运行时生成的绿色地表层，
                // 保证地面永远是正常地表色，不再出现棋盘格。
                td.terrainLayers = new TerrainLayer[] { MakeGroundLayer() };

                GameObject terrGo = Terrain.CreateTerrainGameObject(td);
                if (terrGo == null) return false;
                terrGo.name = "Ground_Terrain(AirWall)";
                terrGo.transform.SetParent(root, false);
                // 定位：x 居中覆盖 [-30,30]，z 从玩家平面(0)向前延伸 70 单位。
                // Phase 14：y 从 -6 大幅下沉到 -14，让地形顶部（约 -14+10=-4）低于玩家飞行平面，
                // 只在画面底部露一条地平线，天空盒重新占据主背景，不再把 3D 战场堵成「橙色沙漠」。
                terrGo.transform.position = new Vector3(-30f, -14f, 0f);

                // 兜底材质模板：URP Terrain Lit，避免第三方地形 shader 在 URP 下花屏/粉色
                Terrain terr = terrGo.GetComponent<Terrain>();
                if (terr != null)
                {
                    groundTerrain = terr;
                    FlattenTerrain(terr);   // Phase 16：压平为整洁平地，消除随机山丘造成的「浮岛」观感
                    Shader ts = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                    if (ts != null) terr.materialTemplate = new Material(ts);
                    ResetSplatToSingleLayer(terr);   // 单层满权重覆盖，消除旧层零权重造成的黑斑
                }

                StripPhysics(terrGo);   // 移除 TerrainCollider，避免干扰 2D 弹幕碰撞
                Debug.Log("[时空切换] 已加载 AirWall 真实地形作为 3D 战场地面");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[时空切换] AirWall 地形加载失败，回退程序化地面：" + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 生成「低多边形森林地表」贴图：绿色基底 + 柏林噪声明暗 + 少量泥土斑块。
        /// 256×256 带 mipmap、Repeat 平铺，远看是柔和草地，避免纯色呆板。
        /// 运行时生成、不依赖任何外部资源，保证任何管线/打包下都不出现缺贴图棋盘格。
        /// </summary>
        private TerrainLayer MakeGroundLayer()
        {
            var layer = new TerrainLayer();
            int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Ground_Grass";
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n1 = Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                    float n2 = Mathf.PerlinNoise(x * 0.18f + 31f, y * 0.18f + 77f);
                    // Phase 17：草地颜色调柔和偏冷（降低 g 亮度、整体压暗），融入夜空氛围，避免过艳
                    float r = Mathf.Lerp(0.16f, 0.26f, n1);
                    float g = Mathf.Lerp(0.28f, 0.46f, n1);
                    float b = Mathf.Lerp(0.14f, 0.24f, n1);
                    if (n2 < 0.34f)   // 噪声低谷 → 掺入泥土色，让地面有层次
                    {
                        r = Mathf.Lerp(r, 0.36f, 0.55f);
                        g = Mathf.Lerp(g, 0.26f, 0.55f);
                        b = Mathf.Lerp(b, 0.15f, 0.55f);
                    }
                    tex.SetPixel(x, y, new Color(r, g, b, 1f));
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            layer.diffuseTexture = tex;
            layer.tileSize = new Vector2(10f, 10f);
            return layer;
        }

        /// <summary>
        /// 把地形 splatmap 重置为「第 0 层满权重」：旧地形可能有多层贴图，某些区域层 0 权重为 0，
        /// 换成单层绿草地后这些区域会变黑/透明。这里读取现有层数后全部刷成层 0=1，确保整块地面均匀覆盖。
        /// </summary>
        private void ResetSplatToSingleLayer(Terrain terr)
        {
            TerrainData td = terr.terrainData;
            int layers = td.alphamapLayers;
            if (layers <= 0) return;   // 无 splatmap，跳过（地形默认按层 0 满权重渲染）
            int res = td.alphamapResolution;
            float[,,] map = new float[res, res, layers];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                    map[y, x, 0] = 1f;
            td.SetAlphamaps(0, 0, map);
        }

        /// <summary>
        /// Phase 16：把地形高度图压平为统一高度（0.5），得到一块平整的草地。
        /// 原始 AirWall 地形自带随机山丘，会形成「浮岛式小丘」且让固定 y 摆放的树/岩石悬空，
        /// 压平后地面是一块干净的平原，树/岩石/篝火都能稳稳「长」在地面上。
        /// </summary>
        private void FlattenTerrain(Terrain terr)
        {
            TerrainData td = terr.terrainData;
            int res = td.heightmapResolution;
            if (res <= 0) return;
            float[,] h = new float[res, res];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                    h[y, x] = 0.5f;
            td.SetHeights(0, 0, h);
        }

        /// <summary>
        /// 取某 (x,z) 处的地面世界 Y（用于把树/岩石/篝火精确贴地）。
        /// 有地形就采样地形表面；地形缺失则退回一个固定地面高度。
        /// sink 用于把物体根部「埋」进地里一小段，避免浮空/穿插交界缝。
        /// </summary>
        private float GroundY(float x, float z, float sink = 0f)
        {
            float ground;
            if (groundTerrain != null)
            {
                // Phase 18 关键修复「物件悬浮」：Terrain.SampleHeight() 返回的是「相对地形底部」的高度
                // （0~size.y），不是世界 Y。地形底部在 y=-14、压平后高度图 0.5 → 地表世界 Y=-9，但
                // SampleHeight 却返回 0.5×10=5，被当成世界 Y 用后物件全被放到 y≈5，高出地面 14 单位、
                // 悬浮在画面中上部。这里改为【确定性计算】：地面世界 Y = 地形左下角 Y + 0.5 × 高度范围。
                ground = groundTerrain.transform.position.y + 0.5f * groundTerrain.terrainData.size.y;
            }
            else
            {
                ground = -4.5f;   // 地形缺失时的回退：对齐 BuildPlaneGround 的 Plane 高度 y=-4.5
            }
            return ground - sink;
        }

        private void BuildPlaneGround()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane);
            g.name = "Ground";
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3(0f, -4.5f, 22f);
            g.transform.localScale = new Vector3(3f, 1f, 6f);   // 10 单位平面 → 30×60 的地面
            StripPhysics(g);

            Material m = new Material(urpLit);
            m.color = new Color(0.18f, 0.26f, 0.20f, 1f);
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        private void ScatterCorridor()
        {
            // 两侧树墙：20 棵，左右交替，向远处延伸。
            // Phase 16：树不再用固定 y（原来 -1.6 悬空），改为 GroundY 采样地面高度，根部略埋进土里，稳稳长在地上。
            for (int i = 0; i < 20; i++)
            {
                bool left = (i % 2) == 0;
                float x = left ? Random.Range(-9.0f, -6.2f) : Random.Range(6.2f, 9.0f);
                float z = Random.Range(3f, BalanceConfig.ShiftEnvDepth);
                string key = TreeKeys[Random.Range(0, TreeKeys.Length)];
                float y = GroundY(x, z, 0.25f);
                Spawn(key, new Vector3(x, y, z), Random.Range(0.9f, 1.5f), 1f, RandomColor());
            }
            // 地面散布岩石 6 块，紧贴地面（原来 8 块偏多，缩到 6 并贴地更整洁）
            for (int i = 0; i < 6; i++)
            {
                bool left = Random.value < 0.5f;
                float x = left ? Random.Range(-9f, -6f) : Random.Range(6f, 9f);   // 岩石也放两侧，避免滚近时挡中心玩家
                float z = Random.Range(4f, BalanceConfig.ShiftEnvDepth);
                string key = RockKeys[Random.Range(0, RockKeys.Length)];
                float y = GroundY(x, z, 0.35f);
                Spawn(key, new Vector3(x, y, z), Random.Range(0.4f, 0.9f), 1f, RandomColor());
            }
        }

        private void BuildMountains()
        {
            // 远处山体：视差更小，滚动更慢，增强景深。
            // Phase 17 关键修复「地面更高/天空少」：山模型原始高约 20 单位，之前 scale 0.4~0.65 让山高
            // 8~13 单位、山顶冲到 y≈+3.5，**高于相机**（相机 y≈-1 水平向前看），山在画面上方露头，
            // 把视觉地平线抬到画面 40%，地面显得占 60%、天空被挤压。
            // 现改为：① scale 缩到 0.15~0.25（高 3~5 单位），山顶降到 y≈-4.5~-6.5，低于相机，退成低矮地平线轮廓；
            //         ② forceTint 强制纯蓝灰雾色剪影（不保留橙色贴图），融入远景、消除突兀；
            //         ③ 山固定两侧 x±(8~15)，recycleZ=15，不进玩家纵深。
            for (int i = 0; i < 4; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                float x = side * Random.Range(8f, 15f);
                float z = BalanceConfig.ShiftEnvDepth + Random.Range(15f, 30f);   // 45~60，落在地形后段
                Spawn(MountainKey, new Vector3(x, GroundY(x, z, 0.5f), z), Random.Range(0.15f, 0.25f), 0.35f,
                    new Color(0.32f, 0.42f, 0.58f), keepX: true, recycleZ: 15f, forceTint: true);
            }
        }

        private void BuildBonfire()
        {
            // Phase 12：篝火全部移到两侧（x ±5.2），远离中央战斗通道（玩家 x ±3.7 内），
            // 避免篝火的火焰粒子遮挡玩家/敌人视线造成「穿模」观感；z 取 8 / 20 前后错落。
            // keepX=true：篝火固定在走廊沿线，滚动回收时保持 x，只向远处重置 z。
            // Phase 16：篝火也改 GroundY 贴地，不再悬空。
            Spawn(BonfireKey, new Vector3(-5.2f, GroundY(-5.2f, 8f, 0.3f), 8f), 1.3f, 1f, Color.white, keepX: true).name = "Bonfire_Left_Near";
            Spawn(BonfireKey, new Vector3(5.2f, GroundY(5.2f, 8f, 0.3f), 8f), 1.3f, 1f, Color.white, keepX: true).name = "Bonfire_Right_Near";
            Spawn(BonfireKey, new Vector3(-5.2f, GroundY(-5.2f, 20f, 0.3f), 20f), 1.2f, 1f, Color.white, keepX: true).name = "Bonfire_Left_Far";
            Spawn(BonfireKey, new Vector3(5.2f, GroundY(5.2f, 20f, 0.3f), 20f), 1.2f, 1f, Color.white, keepX: true).name = "Bonfire_Right_Far";
        }

        /// <summary>空气墙：3D 走廊两侧与下方的隐形边界（用碰撞体实现，不引入 DLL 插件）。</summary>
        private void BuildAirWalls()
        {
            MakeWall(new Vector3(-10.2f, -2f, 16f), new Vector3(0.3f, 8f, 40f), "AirWall_Left");
            MakeWall(new Vector3(10.2f, -2f, 16f), new Vector3(0.3f, 8f, 40f), "AirWall_Right");
            MakeWall(new Vector3(0f, -8.4f, 16f), new Vector3(20f, 0.3f, 40f), "AirWall_Bottom");
        }

        private void MakeWall(Vector3 pos, Vector3 size, string name)
        {
            var w = new GameObject(name, typeof(BoxCollider));
            w.transform.SetParent(root, false);
            w.transform.position = pos;
            w.GetComponent<BoxCollider>().size = size;
            w.GetComponent<BoxCollider>().isTrigger = true;   // 只做概念边界，不参与物理碰撞
        }

        private void ApplySkybox()
        {
            // 始终用内置 Panoramic 天空盒 + 同一张全景贴图重建：
            // 资源包自带的天空盒材质用的是第三方 shader，在 URP 下可能失效，
            // 直接用标准 Skybox/Panoramic + 17MB 全景贴图，跨管线稳定可靠。
            Material sky = null;
            Shader skyShader = Shader.Find("Skybox/Panoramic");
            Texture2D tex = null;

            // 优先从原材质取贴图（材质靠 GUID 引用贴图，贴图即使不在 Resources 目录也会随材质自动打包）
            Material src = Resources.Load<Material>(SkyboxKey);
            if (src != null) tex = src.GetTexture("_MainTex") as Texture2D;
            // 兜底：直接从 Resources 目录读（若贴图曾被放进 Resources/Starfall3D）
            if (tex == null) tex = Resources.Load<Texture2D>("Starfall3D/Te_MoonFlowersSky");

            if (skyShader != null && tex != null)
            {
                sky = new Material(skyShader);
                sky.SetTexture("_MainTex", tex);
                Debug.Log("[时空切换] 已用 Panoramic 重建天空盒（贴图 " + tex.name + " " + tex.width + "x" + tex.height + "）");
            }

            if (sky != null) RenderSettings.skybox = sky;
            else
            {
                Material fallback = Resources.Load<Material>(SkyboxKey);
                if (fallback != null) RenderSettings.skybox = fallback;
            }

            // 降雾 + 提亮：原来 fogDensity 0.05 太浓，扩展包低多边形森林几乎糊成剪影，
            // 降到 0.014 让树/岩石/山/篝火在纵深里清晰可见，同时保留远端景深感。
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.16f, 0.20f, 0.30f, 1f);
            RenderSettings.fogDensity = 0.014f;
        }

        /// <summary>实例化一个环境物件并登记（用于滚动回收）。加载失败则退回程序化树干，保证场景永远有内容。</summary>
        private GameObject Spawn(string key, Vector3 pos, float scale, float parallax, Color tint, bool keepX = false, float recycleZ = 2f, bool forceTint = false)
        {
            GameObject prefab = Resources.Load<GameObject>(key);
            GameObject inst;
            if (prefab != null)
            {
                inst = Object.Instantiate(prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), root);
                inst.name = key;
            }
            else
            {
                inst = MakeFallbackTree();
                inst.transform.SetParent(root, false);
                inst.transform.position = pos;
            }
            inst.transform.localScale = Vector3.one * scale;
            StripPhysics(inst);
            FixMaterials(inst, tint, forceTint);

            Register(inst.transform, parallax, keepX, recycleZ);
            return inst;
        }

        private void Register(Transform t, float parallax, bool keepX = false, float recycleZ = 2f)
        {
            scenery.Add(new Scenery { t = t, parallax = parallax, keepX = keepX, recycleZ = recycleZ });
        }

        private void StripPhysics(GameObject go)
        {
            var cols = go.GetComponentsInChildren<Collider>();
            foreach (var c in cols) Object.Destroy(c);
            var rbs = go.GetComponentsInChildren<Rigidbody>();
            foreach (var r in rbs) Object.Destroy(r);
        }

        /// <summary>
        /// 材质兜底：非 URP 着色器（Standard / Nature / 缺失）统一换成 URP Lit，保留主贴图与主色。
        /// forceTint=true 时强制用纯 tint 色（不保留原贴图），用于远景山这类需要统一雾色剪影的物件。
        /// </summary>
        private void FixMaterials(GameObject go, Color tint, bool forceTint = false)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;

                    // Phase 18 修复「forceTint 不生效」：forceTint 不能包在 NeedsFix 里——资源包的
                    // PP_Standard_Material 本身就是 URP Lit，NeedsFix 恒返回 false，导致 forceTint
                    // 分支永远不执行、山/远景保持橙色贴图。这里独立判断：只要 forceTint 就无条件覆盖成纯色剪影。
                    if (forceTint)
                    {
                        Material nm = new Material(urpLit);
                        nm.color = tint;
                        if (nm.HasProperty("_BaseColor")) nm.SetColor("_BaseColor", tint);
                        mats[i] = nm;
                        changed = true;
                        continue;
                    }

                    if (NeedsFix(m.shader))
                    {
                        Material nm = new Material(urpLit);
                        Texture tex = m.mainTexture;
                        if (tex != null) nm.mainTexture = tex;
                        Color c = m.color;
                        if (tex == null && (c.r + c.g + c.b) > 2.7f) c = tint;   // 无贴图且近白 → 用自然色
                        nm.color = c;
                        mats[i] = nm;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private bool NeedsFix(Shader sh)
        {
            if (sh == null) return true;
            string n = sh.name;
            if (string.IsNullOrEmpty(n)) return true;
            if (n.StartsWith("Hidden")) return true;
            if (n.Contains("Standard") || n.Contains("Nature") || n.Contains("Legacy") || n.Contains("Tree")) return true;
            return false;
        }

        private static Color RandomColor()
        {
            float g = Random.Range(0.42f, 0.72f);
            return new Color(Random.Range(0.22f, 0.40f), g, Random.Range(0.16f, 0.34f));
        }

        private static GameObject MakeFallbackTree()
        {
            var g = new GameObject("FB_Tree");
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.transform.SetParent(g.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            trunk.transform.localScale = new Vector3(0.18f, 0.5f, 0.18f);
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            canopy.transform.SetParent(g.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            canopy.transform.localScale = new Vector3(1f, 1f, 1f);
            return g;
        }
    }
}
