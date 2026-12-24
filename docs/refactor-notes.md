# 重构工程说明（《星渊战线》）

> 本文件是重构版的稳定约定，后续所有代码按此执行。

## 1. 目录约定
```
Assets/
├── Scripts/
│   ├── PlaneWar/       # 旧版代码（冻结，仅作迁移参考，逐步清空）
│   ├── Core/           # 状态机、事件总线、服务定位、MVC 骨架
│   ├── Game/           # 2D 射击玩法（重构后的 GameRoot/Enemy/Player/Bullet）
│   ├── SpaceShift/     # 2D↔3D 时空切换、相机过渡、时间缩放
│   ├── Skills/         # 技能系统（主动/被动，数据驱动）
│   ├── Progression/    # 局内升级三选一、经验
│   ├── Meta/           # 局外：货币、天赋树、存档、商店
│   └── UI/             # HUD、主菜单、天赋树、升级弹窗
├── Resources/
│   ├── Config/         # ScriptableObject 配置（关卡/敌人/天赋/掉落/技能）
│   ├── Data/           # JSON 数据表（天赋树、技能、敌人属性）
│   ├── Animation/      # Animator 控制器（原有）
│   └── Prefabs/        # 程序化预制体（原有）
├── External/           # 14 个资源包导入后的资产（按厂商分目录，不内部改动）
└── Scenes/             # 主场景 Main.unity 等
```

## 2. 命名规范
- 自写类命名空间统一 `Starfall.<模块>`（如 `Starfall.Game.GameRoot`）。
- 配置资产 `XxxConfig.asset`，数据表 `Xxx.json`。
- 资源包资产路径 `Assets/External/<厂商>/...`，与原包结构一致。
- 事件命名 `On<什么>Changed`（沿用现有 ScoreChanged 思路）。

## 3. 架构原则
- **玩法逻辑与表现分离**：同一个 Enemy 逻辑可挂 2D 精灵或 3D 模型。
- **全数据驱动**：改数值不改代码，调平衡只动 Config/Data。
- **事件解耦**：模块间通过事件总线通信，不直接互相引用。
- **旧代码冻结**：`Scripts/PlaneWar/` 只读，迁移一个模块删一个。

## 4. 渲染管线
- 目标：URP（2022.3 的 `com.unity.render-pipelines.universal`）。
- 2D 内容用 SpriteRenderer + UGUI，URP 完全兼容。
- 3D 段 / VFX（Vefects、Infinity ParticlePack）依赖 URP/VFX Graph。
