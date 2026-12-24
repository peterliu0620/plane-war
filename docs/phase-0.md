# Phase 0 执行记录（立项与环境验证）

> 开始：2026-12-05 00:13　|　结束：2026-12-05 00:28　|　结果：**通过（M0 达成）**

## 结论
重构版工程底座已就绪：团结 1.6.12 + **URP** + 12 个资源包已入库，`VerifyBuild` 每次均返回
`PLANEWAR_COMPILE_OK scenes=1 waves=6 evidence=10 prefabs=3 controllers=2`。

## 任务状态
- [x] 0.1 复制工程到 `飞机大战_重构版/Unity工程`（冻结提交版，未碰原目录）
- [x] 0.2 复制 14 个资源包到 `Unity工程/资源包_未导入/`
- [x] 0.3 建立目录骨架（Scripts 七模块 + Resources/Config、Data）+ 命名规范
- [x] 0.4 全新副本在团结 1.6.12 下编译验证通过
- [x] 0.5 切 URP（14.1.0），2D 玩法 + UGUI 验证通过
- [x] 0.6 BxB 框架 → **降级方案**（见下，不导入）
- [x] 0.7 12 个资源包已导入 Assets（另 2 个：BxB 降级、Infinity 延后提取）
- [x] 0.8 使用清单（见下）

## 关键技术决策与踩坑
1. **代理环境变量冲突**：`HTTP_PROXY` 与 `http_proxy` 同时存在会让 Unity 构建系统(Bee)崩溃
   （"Item has already been added. Key: 'HTTP_PROXY'/'http_proxy'"）。运行 Tuanjie 前需
   `env -u http_proxy -u https_proxy` 去掉小写重复项。
2. **URP 版本**：manifest 写 14.0.11，注册表实际解析为 **14.1.0**（2022.3 兼容）。
3. **URP 启用脚本**：`Assets/Editor/StarfallUrpSetup.cs` 幂等创建 `Assets/Settings/StarfallPipeline.asset`
   + `StarfallRenderer.asset` 并赋给 Graphics/Quality。注意 2022.3 无
   `QualitySettings.SetRenderPipelineAssetAt`，只能用 `QualitySettings.renderPipeline`。
4. **`AssetDatabase.ImportPackage` 在 batchmode 下是空操作**：只认命令行 `-importPackage`，
   且**每次只能导一个**（多参数只处理第一个）。
5. **WarFX 缺粒子模块**：`CFX_AutoDestructShuriken.cs` 用 `UnityEngine.ParticleSystem`，
   但 manifest 缺 `com.unity.modules.particlesystem` → 补上后编译通过。

## BxB 框架评估（0.6 结论：不导入，走降级）
`dev.bxbstudio.mvc.community` 是 UPM 包生态，依赖：
`com.unity.entities 1.4.3`、`com.unity.ai.navigation 1.1.7`、`com.unity.inputsystem 1.7.0`、
`com.unity.visualscripting 1.5.2` 等一整套 ECS/输入/AI。直接 .unitypackage 导入必然 asmdef 断链报错，
为一个 2D 射击游戏拖入 ECS+AI 不划算。**采用预案：自写轻量 MVC 骨架（Core 模块），仅参考 BxB 的
MVC 分层与事件思路**。它自带的 393MB 演示子包与 485MB 体量同样不适合进工程。

## 资源包入库清单
| # | 资源包 | 状态 | 落盘目录（Assets/…） |
|---|---|---|---|
| 1 | BxBStudio MVC 框架 | ⛔ 不导入（降级） | — |
| 2 | 团结引擎 VFX粒子(Infinity) | ⏳ 延后 | 仅提取 ParticlePack/EffectExamples，Phase 2 |
| 3 | 小逸Eiyue 民乐 | ✅ | Xiaoyi_Traditional_Music_Pack |
| 4 | DonatBaracsi 管弦乐 | ✅ | Free Fantasy Music Pack |
| 5 | hsdsz 野猪 | ✅ | Creature |
| 6 | PurePoly 3D 自然 | ✅ | Pure Poly |
| 7 | 冰橙 天空 | ✅ | M_MoonFlowersSky |
| 8 | 斯奎德 针叶林 | ✅ | coniferous_forest |
| 9 | Rainy1024 WarFX | ✅ | WarFX Assets |
| 10 | Vefects Fire VFX(URP) | ✅ | Vefects |
| 11 | BluBluGames 骷髅 | ✅ | BluBlu Games |
| 12 | LAYERLAB 图标 | ✅ | Layer Lab |
| 13 | ZHIZ AirWall | ✅ | AirWall |
| 14 | GameSeedAssets 篝火 | ✅ | Low Poly Fire Particles |

## 后续（Phase 1 入口）
从 Core/Game 模块开始，把 `Scripts/PlaneWar/` 的 GameRoot/Enemy/Player/Bullet 迁移重构为
MVC + 数据驱动。旧代码只读，迁移一个删一个。
