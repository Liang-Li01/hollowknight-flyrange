# FlyRange — White Palace Fly Visualizer

**English** | [中文](#中文文档)

An in-game visualizer for the White Palace Flies in *Hollow Knight*. It draws each fly's roaming box, the outer edge its hitbox can reach, its collider, and its spawn point — plus a live HUD with room statistics.

---

## English

### What it does

For every White Palace Fly in the current room, FlyRange overlays:

```
┌──────────── Orange: hitbox edge range ────────────┐
│  ┌───────── Purple/blue: center roaming box ─────┐ │
│  │                                               │ │
│  │            ┌──┐  ← Red: hitbox                │ │
│  │            └──┘                               │ │
│  │               ●  ← Yellow: spawn point        │ │
│  └───────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────┘
```

| Element | Meaning | Size |
|---|---|---|
| Roaming box | How far the fly's **center** can travel | ±1.045 units from spawn |
| Edge range | How far its **hitbox perimeter** can reach | roaming box + half a hitbox |
| Hitbox | Live damage collider | read from `BoxCollider2D` |
| Spawn point | The fly's origin | FSM variable `Start Pos` |

**Why two boxes:** the purple box only tells you the fly can't leave that area. What actually hits you is the hitbox perimeter — the orange box is the real danger boundary. The difference between them is half a hitbox width.

Edge range is only drawn for flies that are actually moving.

### Controls

| Key | Toggles | Color |
|---|---|---|
| **F6** | HUD panel | — |
| **F7** | Hitbox + spawn point | red + yellow |
| **F8** | Center roaming box | purple (moving) / light blue (stationary) |
| **F9** | Edge range (hitbox perimeter) | orange |

All four are independent and can be combined freely.

### Coverage

All 31 flies across the White Palace:

| Scene | Count | Moving / Stationary |
|---|---|---|
| White_Palace_01 | 3 | 3 / 0 |
| White_Palace_06 | 5 | — |
| White_Palace_13 | 5 | — |
| White_Palace_18 (Path of Pain) | 12 | 8 / 4 |
| White_Palace_19 (Path of Pain) | 6 | 4 / 2 |

Scanning only happens inside White Palace scenes — zero overhead everywhere else.

### HUD

```
White Palace Flies
scene: White_Palace_18
total 12    moving 8    stationary 4
avg speed 0.16 units/s

range [on]   edge [on]   anchor [on]   hitbox [on]
F6 HUD    F7 hitbox    F8 range    F9 edge range
```

- **total** — number of fly objects in the room
- **moving / stationary** — classified by real-time speed (threshold 0.02 units/s)
- **avg speed** — average of moving flies, in world units per second

Hidden automatically in the main menu and cutscenes.

### Installation

Requires **Modding API 1.5** for Hollow Knight.

1. Make sure `hollow_knight_Data\Managed\Mods\` exists
2. Put `FlyRange.dll` into `Mods\FlyRange\FlyRange.dll`
3. Launch the game — `FlyRange` shows up in the mod list on the main menu

### Configuration

A settings file is generated on first run:

```
%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight\FlyRange.GlobalSettings.json
```

| Field | Default | Description |
|---|---|---|
| `BoxHalfSize` | 1.045 | Half side length of the roaming box |
| `LineWidth` | 0.07 | Outline thickness |
| `AnchorSize` | 0.18 | Spawn point marker size |
| `MoveThreshold` | 0.02 | Speed above which a fly counts as moving |
| `ToggleKeyHud` | F6 | HUD toggle key |
| `ToggleKeyHitboxAnchor` | F7 | Hitbox + spawn point key |
| `ToggleKeyRange` | F8 | Roaming box key |
| `ToggleKeyEdge` | F9 | Edge range key |

Colors are configurable too: `MovingR/G/B`, `StaticR/G/B`, `AnchorR/G/B`, `HitboxR/G/B`, `EdgeR/G/B`.

Changes apply after a restart. Deleting the file restores defaults.

Everything is also adjustable in-game through **ModMenu**.

### How the numbers were obtained

The range values are not estimates. They were reverse-engineered from each fly's PlayMaker `IdleBuzz` state parameters (`roamingRange = 1.0`, `speedMax = 100`, `accelerationMax = 20` in tile coordinates) and then verified against in-game position sampling — measured boundary is 1.045 units from spawn, with drift under 0.012.

- **Spawn point** is read from the fly's own FSM variable `Start Pos`, not its initial transform
- **Hitbox** reads `BoxCollider2D.size` / `.offset` multiplied by `lossyScale`, so scaled flies are still accurate
- **Speed** samples position every 0.35s and smooths with `max(previous × 0.9, delta / dt)` to avoid jitter

### Limitations

- Only active in White Palace scenes
- Stationary flies don't get an edge-range box
- The HUD uses a system font (Microsoft YaHei / SimHei); if unavailable it falls back to English labels and a default font


### Changelog

**v1.0.3**
- Moving/stationary classification now reads the FSM `Stationary` variable instead of estimating from speed
- Stationary flies were being misdetected because of physics jitter and death displacement

**v1.0.2**
- Dead flies are no longer counted: `HealthManager.isDead` / `hp` check added
- Prevents broken flies (knocked back, falling, death animation) from counting as "moving"

**v1.0.1**
- Fixed marker leftover on the main menu (cleanup moved from `HeroUpdateHook` to `MonoBehaviour.Update`)
- HUD language switch: Chinese / English (ModMenu → Language / 语言)
- README: bilingual, plus a "Building from source" section

**v1.0.0**
- First release: roaming box, edge range, hitbox, spawn point, HUD stats
- Covers all 31 flies across the White Palace

### License

MIT

### Building from source

Everything here is open source — you can verify the shipped DLL is really built from `FlyRange.cs` by compiling it yourself.

Requirements:

- Hollow Knight **1.5.78** (Steam, Unity 2020.2.2f1)
- Modding API installed (provides `Assembly-CSharp.dll` with the `Modding` namespace)

Compile with the .NET Framework C# compiler shipped with Windows:

```
csc /target:library /nologo /codepage:65001 /out:FlyRange.dll ^
  /r:"<game>\hollow_knight_Data\Managed\Assembly-CSharp.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\PlayMaker.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\UnityEngine.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\UnityEngine.CoreModule.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\UnityEngine.IMGUIModule.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\UnityEngine.TextRenderingModule.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\UnityEngine.InputLegacyModule.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\UnityEngine.Physics2DModule.dll" ^
  /r:"<game>\hollow_knight_Data\Managed\netstandard.dll" ^
  /r:System.dll /r:System.Core.dll FlyRange.cs
```

`csc.exe` lives at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.

Drop the resulting `FlyRange.dll` into `Mods\FlyRange\`.

The compiled DLL will not be byte-identical to the released one (paths and timestamps get embedded), but the source is the whole mod — there is nothing else.


---

## 中文文档

[English](#flyrange--white-palace-fly-visualizer) | **中文**

### 功能

在游戏里直接把 **White Palace Fly**（白宫傀儡）的位置、活动范围、碰撞箱画出来。

对每一只会动的傀儡，叠加显示：

| 框 | 含义 | 尺寸 |
|---|---|---|
| 中心活动范围 | 傀儡**中心点**能飞到的边界 | 出生点 ± 1.045 单位 |
| 边缘范围 | 傀儡**碰撞箱外缘**能碰到的边界 | 中心范围 + 半个碰撞箱 |
| 碰撞箱 | 实时的伤害判定框 | 读自 `BoxCollider2D` |
| 出生点 | 傀儡的初始位置 | FSM 变量 `Start Pos` |

**为什么需要两个范围框**：紫色框只说明"傀儡飞不出这个圈"，但真正会撞到你的地方是它的碰撞箱外缘——橙色框才是实际的危险边界。两者的差值就是半个碰撞箱的身位。

边缘范围只对**会移动**的傀儡绘制，静止的画出来没有意义。

### 热键

| 键 | 控制 | 颜色 |
|---|---|---|
| **F6** | HUD 面板 | — |
| **F7** | 碰撞箱 + 出生点 | 红 + 黄 |
| **F8** | 中心活动范围 | 紫（动）/ 浅蓝（停） |
| **F9** | 边缘范围（碰撞箱外缘） | 橙 |

四个键互相独立，可以任意组合。

### 覆盖范围

整个白宫的 31 只傀儡：

| 场景 | 数量 | 移动 / 静止 |
|---|---|---|
| White_Palace_01 | 3 | 3 / 0 |
| White_Palace_06 | 5 | — |
| White_Palace_13 | 5 | — |
| White_Palace_18（苦痛之路） | 12 | 8 / 4 |
| White_Palace_19（苦痛之路） | 6 | 4 / 2 |

只有进入白宫场景时才会扫描，其他场景完全不占开销。

### HUD 面板

```
白宫傀儡标记
场景：White_Palace_18
总数 12    移动 8    静止 4
平均速度 0.16 单位/秒

范围框 开   边缘 开   出生点 开   碰撞箱 开
F6 HUD    F7 碰撞箱    F8 范围框    F9 边缘范围
```

- **总数**：当前场景里的傀儡对象数
- **移动 / 静止**：按实时速度分类（阈值 0.02 单位/秒）
- **平均速度**：移动中的傀儡的平均值，游戏世界坐标每秒

主菜单和过场里不会显示。

### 安装

需要《空洞骑士》**Modding API**（1.5 版本）：

1. 确认游戏目录下有 `hollow_knight_Data\Managed\Mods\`
2. 把 `FlyRange.dll` 放进 `Mods\FlyRange\FlyRange.dll`
3. 启动游戏，主菜单的 Mods 列表里能看到 `FlyRange`

### 配置

首次运行后会生成：

```
%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight\FlyRange.GlobalSettings.json
```

| 字段 | 默认 | 说明 |
|---|---|---|
| `BoxHalfSize` | 1.045 | 中心范围框的半边长 |
| `LineWidth` | 0.07 | 描边粗细 |
| `AnchorSize` | 0.18 | 出生点标记大小 |
| `MoveThreshold` | 0.02 | 判定"移动"的速度阈值 |
| `ToggleKeyHud` | F6 | HUD 键 |
| `ToggleKeyHitboxAnchor` | F7 | 碰撞箱+出生点键 |
| `ToggleKeyRange` | F8 | 中心范围键 |
| `ToggleKeyEdge` | F9 | 边缘范围键 |

颜色也可以改：`MovingR/G/B`、`StaticR/G/B`、`AnchorR/G/B`、`HitboxR/G/B`、`EdgeR/G/B`。

改完重启生效，删掉文件恢复默认。也可以在游戏内的 **ModMenu** 里直接调。

### 数据来源

范围数值不是估算的，是从每只傀儡 PlayMaker `IdleBuzz` 状态参数反推（`roamingRange = 1.0`、`speedMax = 100`、`accelerationMax = 20`，瓦片坐标），再用实际采样验证——实测边界为出生点 ±1.045，偏差小于 0.012。

- **出生点**：读傀儡自身 FSM 的 `Start Pos` 变量，不是对象初始坐标
- **碰撞箱**：读 `BoxCollider2D` 的 `size` 和 `offset`，乘上 `lossyScale`，傀儡缩放后也准
- **速度**：每 0.35 秒采一次位置，用 `max(上次 × 0.9, 位移 / 时间差)` 平滑，避免抖动

### 已知限制

- 只在白宫场景工作
- 静止傀儡不画边缘范围
- HUD 中文用系统字体（微软雅黑 / 黑体），没有的话退回英文和默认字体


### 版本记录

**v1.0.3**
- 会动与静止的分类改为读取 FSM 的 `Stationary` 变量，不再靠速度推算
- 静止傀儡的物理抖动与死亡位移此前会造成误判

**v1.0.2**
- 已击破的傀儡不再参与统计（新增 `HealthManager.isDead` / `hp` 检查）
- 避免死亡时的击飞、下落、死亡动画被算成「移动」

**v1.0.1**
- 修复退回主菜单后标记残留（清理逻辑从 `HeroUpdateHook` 移到 `MonoBehaviour.Update`）
- HUD 支持中英文切换（ModMenu → Language / 语言）
- README 增加中英双语与「从源码构建」说明

**v1.0.0**
- 首个正式版：中心范围框、边缘范围框、碰撞箱、出生点、HUD 统计
- 覆盖白宫全部 31 只傀儡

### 许可证

MIT

### 从源码构建

这个 mod 完全开源。如果你不放心下载的 dll，可以自己编译一份做对比。

依赖：

- 空洞骑士 **1.5.78**（Steam 版，Unity 2020.2.2f1）
- 已安装 Modding API（提供带 `Modding` 命名空间的 `Assembly-CSharp.dll`）

用 Windows 自带的 .NET Framework 编译器：

```
csc /target:library /nologo /codepage:65001 /out:FlyRange.dll ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\Assembly-CSharp.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\PlayMaker.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\UnityEngine.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\UnityEngine.CoreModule.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\UnityEngine.IMGUIModule.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\UnityEngine.TextRenderingModule.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\UnityEngine.InputLegacyModule.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\UnityEngine.Physics2DModule.dll" ^
  /r:"<游戏目录>\hollow_knight_Data\Managed\netstandard.dll" ^
  /r:System.dll /r:System.Core.dll FlyRange.cs
```

`csc.exe` 在 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`。

编译产物放进 `Mods\FlyRange\` 即可。

编译结果不会和发布的 dll 字节完全一致（会嵌入路径和时间戳信息），但源码就是这个 mod 的全部内容，没有别的东西。

