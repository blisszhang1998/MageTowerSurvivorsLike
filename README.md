# Mage Tower Survivors Like

基于 **Unity 2022.3 LTS** 的 2D 幸存者类（Survivors-like）玩法原型。法师角色会自动向面朝方向施放多种法术武器，敌人从视野外持续涌入并包围玩家，击杀敌人可累计分数。

项目目前是一个偏重 **大规模敌人下的性能与架构** 的沙盒原型：对象池、自定义更新调度、稠密空间网格软碰撞、低 GC 的伤害飘字与音效池，以及一个可在正式包中使用的实时性能 HUD。

> **当前状态**：核心战斗循环已可玩，但敌人尚不会对玩家造成伤害，也没有 Game Over / 胜负流程，详见[当前状态](#当前状态)。

---

## 目录

- [预览](#预览)
- [功能特性](#功能特性)
- [环境要求](#环境要求)
- [快速开始](#快速开始)
- [操作说明](#操作说明)
- [项目结构](#项目结构)
- [架构与系统](#架构与系统)
- [配置与扩展](#配置与扩展)
- [性能设计](#性能设计)
- [当前状态](#当前状态)
- [编码规范](#编码规范)

---

## 预览

**战斗画面**：自动施法、伤害飘字与密集敌潮。

![战斗画面：自动施法与伤害飘字](README_PIC/预览1.png)

**大规模敌潮**：上千敌人基于空间网格互相推挤，配合范围法术清场。

![大规模敌潮与范围法术](README_PIC/预览2.png)

**实时性能面板**：Frame / Render / Memory 三页指标。

![实时性能面板](README_PIC/预览3.png)

---

## 功能特性

| 模块 | 说明 |
| --- | --- |
| 自动战斗 | 6 种武器模式：单发、霰弹、落雷、辐射、魔法球、横扫；按冷却自动发射，可通过 UI 单独开关 |
| 数据驱动 | 单位、武器、动画全部使用 `ScriptableObject` 配置，可在 Inspector 中直接调整数值 |
| 敌潮系统 | 敌人从视野外环形刷新，超出范围会自动传送回视野边缘；默认上限 300，可在设置中调整 |
| 对象池 | 敌人与子弹均池化复用，避免战斗过程中频繁 Instantiate / Destroy |
| 软碰撞 | 稠密均匀网格（空间哈希）+ 链表桶，处理敌人互相推挤与玩家碰撞盒约束，同时供子弹做范围查询 |
| 暂停 / 重开 | 纯逻辑暂停，不修改 `Time.timeScale`；重开会完整清理所有管理器与对象池后重新开局 |
| 伤害飘字 | 单个动态 Mesh 批量绘制数字图集，最多同时 5120 条、每渲染帧最多生成 32 条 |
| 音效池 | 16 路 voice 池，支持同帧去重、最小间隔、同音效并发上限、音量/音高随机抖动 |
| 性能 HUD | 帧时间、最差帧、1% low、CPU/GPU 帧时间、渲染批次、内存、GC 压力，三页切换；自采指标正式构建可用，不可用的 Profiler 计数器显示 `N/A` |
| 扩展工具 | `CAnimationConfig` 自定义 Inspector，可在编辑器内预览序列帧动画 |

---

## 环境要求

- **Unity**：`2022.3.62f1`（见 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)）
- **渲染管线**：Built-in Render Pipeline
- **UI**：uGUI
- **平台**：Windows（键鼠输入；未适配移动端 / 手柄）
- **第三方依赖**：无。项目仅使用 Unity 官方包（2D Feature、uGUI、TextMeshPro、Timeline、Test Framework、Visual Scripting、IDE 集成等），清单见 [Packages/manifest.json](Packages/manifest.json)

> 使用其他 `2022.3.x` LTS 补丁版本打开时，Unity 可能提示升级项目版本，通常不影响运行。

---

## 快速开始

1. 使用 Unity Hub 安装 **Unity 2022.3.62f1**（或其他 2022.3 LTS 版本）。
2. 在 Unity Hub 中选择 **Add → Add project from disk**，选中本仓库根目录。
3. 打开场景 [Assets/Scenes/Game.unity](Assets/Scenes/Game.unity)。
4. 点击 **Play** 即可运行。首次导入资源可能需要等待一段时间。

构建：

- 场景已加入 Build Settings（[EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset)）。
- 菜单 **File → Build Settings** 选择目标平台，点击 **Build** 即可。

---

## 操作说明

| 操作 | 方式 |
| --- | --- |
| 移动 | `W` `A` `S` `D` 或方向键；斜向移动速度按 `0.7×` 处理 |
| 攻击 | 自动进行，每种武器按自身冷却发射 |
| 开关武器 | 点击 UI 中的武器图标（`[1]Weapon` ~ `[6]Weapon`），暂停该武器并显示暂停标记 |
| 开始 / 暂停 | 游戏内 `Play` / `Pause` 按钮 |
| 重开 | `Restart` 按钮（清理当前局，等待 1 秒后重新开始） |
| 设置 | `Setting` 按钮：镜头大小、敌人数量上限、音效音量、伤害飘字开关 |
| 性能面板 | `Monitor` 按钮：Frame Time / Render / Memory 三页指标 |

> 游戏进入 Play 模式后默认立即开始（`GameSetting.IsPause = false`）。暂停只冻结游戏逻辑，UI 动画与设置面板仍可操作。

---

## 项目结构

```text
Assets/
├─ Art/                     # 美术资源
│  ├─ Anim/                 # 动画帧
│  ├─ Enemy/                # 敌人精灵
│  ├─ Material/             # 材质（受击闪白、飘字字体）
│  ├─ Number/               # 数字图集（0-9）
│  ├─ Player/               # 玩家精灵
│  ├─ Shader/               # FlashImageAlpha 等
│  ├─ Sound/                # 武器音效 W1-W6
│  ├─ SpriteAtlas/
│  ├─ Tile/
│  ├─ UI/
│  └─ Weapon/               # 武器/子弹精灵
├─ Config/                  # ScriptableObject 配置
│  ├─ Anim/Dead.asset       # 死亡动画（0.8s，不循环）
│  ├─ Enemy/Enemy 0-10      # 11 种敌人配置
│  ├─ Player.asset          # 玩家配置（含 6 把武器）
│  └─ Weapon/Weapon 1-6     # 6 种武器配置
├─ Prefab/
│  ├─ Bullet.prefab         # 子弹模板（对象池）
│  └─ Enemy.prefab          # 敌人模板（对象池）
├─ Scenes/Game.unity        # 唯一游戏场景
├─ Scripts/
│  ├─ Base/                 # GameBaseComponent、UpdatableComponentManager
│  ├─ Common/               # CButton、CAnimationConfig、编辑器 Inspector
│  ├─ FloatNumber/          # 伤害飘字
│  ├─ Game/                 # GameMain、GameData、GameSetting、GameUI
│  ├─ Sound/                # SoundEffectManager
│  ├─ UI/                   # UIMonitor、UISetting、UIWeapon
│  ├─ Unit/                 # Unit、UnitComponent、UnitConfig、UnitDisplay
│  │  ├─ Enemy/             # 敌人刷新/移动/空间网格
│  │  └─ Player/            # 玩家、移动、显示
│  └─ Weapon/               # Weapon、Bullet、BulletFactory、WeaponConfig
└─ 命名规范.md              # 代码命名约定
```

场景层级（简化）：

```text
Game                          # GameMain + UpdatableComponentManager
├─ Scene Canvas
│  ├─ Player                  # Player + PlayerMovement + PlayerDisplay（Weapon 组件运行时自动添加）
│  ├─ Enemy Pool              # EnemySpawnManager + EnemySpaceManager
│  ├─ Bullet Pool             # BulletFactory
│  ├─ Float Number            # FloatNumberManager
│  └─ Sound Manager           # SoundEffectManager
└─ UI Canvas                  # GameUI
   ├─ Score / Weapons / Controll(Play, Pause, Restart, Setting)
   ├─ Setting Page            # UISetting
   └─ Monitor Page            # UIMonitor
Main Camera                   # 正交相机，跟随玩家
```

---

## 架构与系统

### 启动与生命周期

[GameMain.cs](Assets/Scripts/Game/GameMain.cs) 挂在 `Game` 根对象上：

1. `Start()` 调用 `StartNewGame()`。
2. 通过 `GetComponentsInChildren<GameBaseComponent>()` 收集所有管理器并逐个 `Init()`。
3. 重置玩家位置、重新激活玩家对象，`GameData.Score = 0`，绑定 `GameUI` 的按钮回调。
4. `PauseGame()` 只切换 `GameSetting.IsPause`；`RestartGame()` 会停止协程，依次 `UnInit()` 玩家与所有管理器，等待 1 秒后重新 `StartNewGame()`。

所有管理器继承 [GameBaseComponent](Assets/Scripts/Base/GameBaseComponent.cs)，统一提供 `Init()` / `UnInit()`。

### 更新调度

项目不使用 `MonoBehaviour.Update()` 驱动游戏逻辑，而是由 [UpdatableComponentManager](Assets/Scripts/Base/UpdatableComponentManager.cs) 统一调度实现了 `IUpdatableComponent` 的组件：

- 组件按 `ComponentUpdateOrder` 分组，每帧按枚举顺序执行 `OnUpdate`，每物理帧执行 `OnFixedUpdate`。
- 在管理器 `Init()` 之前注册的组件会进入延迟队列，初始化时统一补注册。
- `StopUpdateWhenPause` 默认为 `true`，暂停时跳过；`SoundEffectManager` 重写为 `false`，以便在暂停时也能处理音频状态。

| 顺序 | 枚举 | 用途 |
| --- | --- | --- |
| -5 | `EnemyCreate` | 刷怪与死亡回收 |
| -3 | `PlayerMove` | 玩家输入与移动 |
| -2 | `EnemyMove` | 敌人追踪玩家 |
| -1 | `BuildSpace` | 重建空间网格、敌人互推与玩家约束 |
| 0 | `Base` | 通用逻辑 |
| 1 | `BulletCheck` | 武器冷却、子弹移动与命中检测 |
| 2 | `FloatNumber` | 伤害飘字更新与 Mesh 重建 |
| 5 | `Display` | 单位帧动画与死亡动画 |
| 6 | `SoundEffect` | 音频时钟与暂停同步 |

固定顺序保证了「网格先于子弹查询」「移动先于碰撞修正」等依赖关系。

### 单位与武器

- [Unit](Assets/Scripts/Unit/Unit.cs)：持有 `UnitConfig`、当前/最大生命值、`Live / Dying / Dead` 状态。死亡时立即按 `Reward.Min` 加分；播放完死亡动画后状态变为 `Dead`，由刷怪管理器回收。
- [UnitComponent](Assets/Scripts/Unit/UnitComponent.cs)：挂在单位上的逻辑组件基类，`OnEnable/OnDisable` 时自动注册/注销到更新调度器。
- [Weapon](Assets/Scripts/Weapon/Weapon.cs)：每个武器拥有独立冷却计时，`Shot()` 按 `WeaponMode` 生成子弹；子弹由 `BulletFactory` 分配并在生命周期结束后回收。
- [Bullet](Assets/Scripts/Weapon/Bullet.cs)：负责移动轨迹、命中判定、穿透与生命周期；命中查询通过 `EnemySpaceManager` 的范围查询完成。

子弹规则：

- 伤害 = `round(持有者 Attack × DamageMultiplier)`。
- `HitInterval <= 0`：同一颗子弹对同一敌人最多造成一次伤害；`> 0`：按间隔重复伤害。
- `PierceCount = -1`：无限穿透；`>= 0`：命中 `PierceCount + 1` 个不同敌人后销毁。
- `ProjectileLifetime < 0`：永不过期；`LightningStrike` 落地后再额外存活 1.5 秒并开始判定。

### 敌潮

[EnemySpawnManager](Assets/Scripts/Unit/Enemy/EnemySpawnManager.cs)：

- 默认每 `0.5s` 尝试刷一波；单波数量为 `clamp(10% × MaxEnemyCount, 5, 100)`，总数不超过 `MaxEnemyCount`。
- 每波随机选择一种敌人配置，再拆成若干随机大小的批次生成。
- 死亡敌人从存活字典移除并回收到 `EnemyPool`；重开时销毁全部存活与池内敌人。

[EnemyMovement](Assets/Scripts/Unit/Enemy/EnemyMovement.cs)：

- 朝玩家方向 seek：距玩家 1.5 单位内停止，之后在 1.8 单位的距离区间内线性恢复满速，避免贴脸抖动。
- 距玩家超过「视野半长 + 5」时，传送回视野外环形上的随机点，形成包抄与持续压力。

### 空间网格与软碰撞

[EnemySpaceManager](Assets/Scripts/Unit/Enemy/EnemySpaceManager.cs) 以玩家为中心维护一张稠密网格：

- 格子边长默认 `1.35`，网格范围覆盖「视野半长 + 5 + 余量」，切换相机尺寸时会自动调整格子数。
- 使用 `cellHead[] + unitNext[]` 的数组链表存储每格敌人，避免每个格子分配 `List`。
- 每物理帧：收集存活敌人 → 重建网格 → 计算矩形重叠并沿中心连线方向累计推力 → 限幅后应用到位置 → 将敌人挡在玩家碰撞盒外。
- 只处理 `j > i` 的敌人对，每一对只计算一次；推力带最大修正速度与最小重叠容差，防止密集堆叠时爆炸位移。
- 敌人位置发生变化后会立即重建网格，保证后续 `BulletCheck` 查询到的是最新位置。

子弹通过 `GetCellSetByRidus()` 查询覆盖范围内的格子，再做精确距离判定。

### 伤害飘字

[FloatNumberManager](Assets/Scripts/FloatNumber/FloatNumberManager.cs) 不使用 `Text`，而是一次性绘制单个动态 Mesh：

- 预分配顶点 / UV / 顶点色 / 三角形数组，最多同时显示 5120 条飘字。
- 每个数字 = 2 个三角形，UV 按 0-9 数字图集横向切片。
- 每渲染帧最多新增 32 条，避免一次大范围命中造成卡顿。
- 飘字持续 1.5 秒，向上移动并在最后 1/3 时间淡出；索引格式使用 `UInt32`（顶点索引超过 65536）。

### 音效

[SoundEffectManager](Assets/Scripts/Sound/SoundEffectManager.cs) 维护固定 16 路 `AudioSource` 池：

- 同一音效同帧只播一次；两次播放间隔小于 `MinInterval`（默认 0.08s）时丢弃。
- 同音效并发数超过上限（默认 3）或没有空闲 voice 时直接丢弃，而不是替换正在播放的声音。
- 播放时对音量和音高做随机抖动，减少机械重复感。
- 暂停时冻结音频时钟并设置 `AudioListener.pause`，恢复后继续。
- 静态入口 `SoundEffectManager.Play(SoundEffectData)` 供武器发射、命中、首次命中复用。

### UI 与性能面板

- [GameUI](Assets/Scripts/Game/GameUI.cs)：绑定武器图标、Play / Pause / Restart / Setting / Monitor 按钮，每 0.5 秒刷新分数。
- [UISetting](Assets/Scripts/UI/UISetting.cs)：镜头大小 3–15（步长 0.5）、敌人数量上限（Mono 模式 10–2000）、音效音量、伤害飘字开关。
- [UIWeapon](Assets/Scripts/UI/UIWeapon.cs)：显示武器图标、冷却填充与暂停标记，点击切换武器启用状态。
- [UIMonitor](Assets/Scripts/UI/UIMonitor.cs)：三页实时性能 HUD。
  - 自采层：FPS、平均帧时间、最差帧、1% low、GC 次数、托管堆，任何构建都有数据。
  - 计数器层：通过 `ProfilerRecorder` 读取 CPU/GPU 帧时间、Batches、SetPass、Draw Calls、三角形/顶点数、内存细分等；不支持的指标显示 `N/A`。
  - 首次打开时逐个探测可用性并输出日志；每 0.5 秒快照一次，暂停帧与异常长帧不计入统计。

---

## 配置与扩展

### 配置资产

| 类型 | 创建菜单 | 关键字段 |
| --- | --- | --- |
| [UnitConfig](Assets/Scripts/Unit/UnitConfig.cs) | `Create → Config → UnitConfig` | 生命、攻击、移速、奖励、武器列表、动画帧、碰撞盒、死亡动画 |
| [WeaponConfig](Assets/Scripts/Weapon/WeaponConfig.cs) | `Create → Config → WeaponConfig` | 模式、弹速、存活时间、弹数、作用半径、伤害倍率、冷却、穿透、命中间隔、颜色、音效 |
| [CAnimationConfig](Assets/Scripts/Common/UI/Animation/CAnimationConfig.cs) | `Create → Common → Config → AnimConfig` | 序列帧、总时长、是否循环、颜色 |

### 武器模式

| 枚举 | 值 | 名称 | 行为 |
| --- | --- | --- | --- |
| `SingleShot` | 0 | 单发 | 沿面朝方向直线飞行，多发依次延迟 0.05s |
| `Shotgun` | 1 | 霰弹 | 以面朝方向为中心，每发间隔 10° 扇形散开 |
| `LightningStrike` | 2 | 落雷 | 从目标点上空落下，落地后开始判定，额外存活 1.5s |
| `Radiation` | 3 | 辐射 | 固定在施法者位置，持续对圆形范围判定 |
| `MagicBall` | 4 | 魔法球 | 直线飞行并旋转 |
| `Sweep` | 5 | 横扫 | 以 `EffectRadius` 为半径绕施法者旋转一周 |

关键字段说明：

- `EffectRadius`：命中判定半径，同时也是子弹图像的显示大小。
- `ProjectileCount`：一次施法生成的子弹数量。
- `Cooldown`：发射间隔；UI 冷却环按此比例显示。
- `HitInterval`：小于等于 0 表示同一敌人只命中一次。
- `PierceCount`：`-1` 表示无限穿透。

### 增加敌人

1. 新建 `UnitConfig`，配置精灵序列、生命、移速、碰撞盒与死亡动画。
2. 将配置加入 `Enemy Pool` 对象上 `EnemySpawnManager` 的 `_configs` 数组。
3. 敌人模板 `Assets/Prefab/Enemy.prefab` 与材质在场景中已引用，无需额外修改。

### 增加武器

1. 新建 `WeaponConfig`，选择 `WeaponMode` 并配置数值与音效。
2. 将配置加入 [Player.asset](Assets/Config/Player.asset) 的 `_weapons` 列表；运行时缺少 `Weapon` 组件时会自动添加。
3. 若新增模式，需要同步扩展 `WeaponMode` 枚举，并在 `Weapon.Shot()` 与 `Bullet.Spawn()/Move()` 中实现对应行为。
4. `GameUI` 的武器按钮数量需与武器数量匹配（场景中现有 6 个）。

### 玩家动画帧布局

`PlayerDisplay` 使用「4 个方向 × N 帧」的精灵数组，方向顺序为：

```text
0 = 下  1 = 左  2 = 右  3 = 上
```

帧索引 = `帧序号 + (精灵总数 / 4) × 方向`。静止时固定在当前方向的第一帧。

---

## 性能设计

- **对象池**：敌人与子弹复用实例；回收时移回默认位置而非销毁，重开时统一清理。
- **自定义更新调度**：避免为每个单位/武器挂独立 `Update`，减少引擎回调开销，并保证系统执行顺序可控。
- **空间网格**：网格以玩家为中心按视野大小自动扩展；数组链表存储避免 GC；敌人对只计算一次。
- **单 Mesh 飘字**：数字不产生任何 `Text` 对象或每帧字符串分配；顶点/索引数组预分配并复用。
- **音效池**：固定 voice 数量、超限丢弃策略，避免战斗中动态创建 `AudioSource`。
- **HUD 零分配设计**：每帧只做整数累加，0.5 秒快照一次，仅在内容变化时重建文本；避免 HUD 自身开销污染 1% low 统计。
- **UI 刷新节流**：分数 0.5 秒刷新一次；飘字每帧生成上限 32 条。

---

## 当前状态

已实现：

- 玩家移动、镜头跟随、敌人刷新与追踪、敌人互推与玩家碰撞、6 种武器、伤害与死亡动画、分数、暂停/重开、设置面板、性能 HUD、音效。

尚未实现 / 预留：

- 敌人不会对玩家造成伤害，玩家生命值与 Game Over 流程未接入；当前玩法是无限生存沙盒。
- 设置页的 `Mode Select`（Mono / DOT）已存在 UI，但尚未绑定逻辑；`GameMode` 目前只影响敌人数量上限滑块的上限（Mono 2000 / DOT 10000）。
- 没有存档、关卡、升级/掉落系统。

本地目录 `Library/`、`Temp/`、`Logs/`、`obj/`、`.vs/` 为 Unity / IDE 生成物，不属于运行资源，建议在版本管理中忽略。

---

## 编码规范

- 代码命名约定见 [Assets/命名规范.md](Assets/命名规范.md)。
- 根目录 [.editorconfig](.editorconfig) 要求 `.cs` 文件保存为 **UTF-8 with BOM**：在中文 Windows 上避免 Visual Studio 按 GBK 解读并回存，导致中文注释乱码。
- 逻辑脚本位于 `Assets/Scripts`，编辑器扩展位于 `Assets/Scripts/Common/Editor`。
