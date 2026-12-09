# XianXiaMod

XianXiaMod 是一个 Terraria/tModLoader 仙侠主题内容 Mod。项目目标是在 Terraria 原版探索、采集、制作和战斗循环上，扩展“灵气、修行境界、丹药、法器、天劫、宗门遗迹与末法天道”的成长线。

## 当前状态

- tModLoader 项目骨架已建立，当前目标是持续推进到完整可玩版本。
- 已实现灵气玩家状态、灵气 UI、修行境界、境界属性加成、灵压、逐阶突破、保存与基础同步。
- `PermanentGrowthMultiplier` 会影响境界提供的长期伤害、防御、移动、暴击、减伤、回气和灵气消耗加成。
- 已实现浅层灵脉与 7 个生成生态的 worldgen 骨架。
- 已为生成生态 Tile 接入基础采集掉落，覆盖雷泽云层和万宗遗址等关键生态材料。
- 材料、丹药、饰品、法器、弹体、敌怪、Boss、地块与生态已有资源；独立美术、动画和实机显示仍在验收。
- 已实现丹药突破、回春/聚气/抗劫 buff、灵压紊乱 debuff、突破天劫事件和站点附近加成。
- 已为天劫开始与完成接入中英文反馈提示。
- 已为天劫落雷增加短暂预警线，落雷更可预期。
- 已新增观劫盘：可随身查看灵压、天劫倒计时和抗劫建议。
- 已保护突破消耗品：境界不匹配时不会消耗关键突破材料，并会给出提示。
- 已为突破与 Boss 召唤失败提示接入中英文进度本地化。
- 已实现炼丹炉与器胚炉，并迁移丹药、饰品和法器配方。
- 已实现 5 个友好 NPC：药宗学徒、游方炼器师、观劫客、经阁卷灵、坠天使者，以及按进度变化的商店和对话。
- 已为友好 NPC 接入 Bestiary 风味文本，方便在游戏内查看其世界观定位。
- 已为友好 NPC 接入原版幸福度生态偏好。
- 已为生成 Boss 接入召唤配方、最低修行境界门槛和通用阶段 AI。
- 已统一 Boss 召唤检查：Boss 已存在或境界不足时不消耗召唤物，并显示原因。
- 已为 Boss 召唤物 Tooltip 标注召唤目标和境界要求。
- 已为生成敌怪与 Boss 接入 Bestiary 文本，图鉴中可查看生态、掉落和试炼定位。
- 已为浅层灵脉的手写敌怪、灵脉蠕虫和幼节接入 Bestiary 文本。
- 已增强灵脉蠕虫 Boss 阶段：半血召唤幼节并发射灵气弹，低血量进入更快的暴走阶段。
- 已为 Boss 阶段提示接入中英文进度本地化。
- 已接入宗门声望：Boss 击败会提升声望，并影响部分高阶 NPC 商店。
- 已新增宗门玉简：玩家可使用它读取当前世界和自身修行对应的下一步目标。
- 宗门玉简会显示当前宗门声望，便于判断高阶商店门槛。
- 可选灾厄材料互通：困难模式下，三种灾厄精华可在炼丹炉各转换为8枚下品灵石；由软兼容配置控制，不强制依赖灾厄。[范围与验收记录](Docs/CALAMITY_SOFT_COMPATIBILITY_2026-10-17.md)
- 已接入调试掉落配置：开启 `DebugDrops` 时，XianXia 敌怪和 Boss 会额外掉落测试材料，方便本地验证。
- 已为服务器配置项补充中英文名称和说明。
- 已新增 tModLoader smoke test，用于确认 Mod 能被 tModLoader 实际加载。
- 已新增本地化 key 校验脚本，减少图鉴、进度提示与配置项缺失文本的回归。
- 已新增 PNG 素材校验脚本，检查素材文件签名和尺寸。
- 已新增生成内容新鲜度校验脚本，确认生成器输出与仓库文件同步。

## 安装与升级

当前开发包版本为0.1.5；联机双方需使用同一构建。[版本变更与验收证据](Docs/CHANGELOG.md)。包下载、默认配置、可选依赖、存档备份和验收限制见[安装与升级说明](Docs/INSTALL_AND_UPGRADE.md)。

蜂巢种子、旧世界和缺少天然生态的存档可按开局配方搭建第一处人工灵脉。[开局与人工生态指引](Wiki/Progression/Overview.md#蜂巢种子与没有天然生态的世界)

## 设计入口

- [Wiki 首页](Wiki/Home.md)
- [设计状态](Wiki/Design_Status.md)
- [内容进度](Wiki/Progression/Overview.md)
- [机制总览](Wiki/Systems/Overview.md)
- [素材总览](Wiki/Art_Gallery.md)
- [项目约束](Docs/PROJECT_CONSTRAINTS.md)
- [美术资源生成方案](Docs/ART_ASSET_GENERATION_PLAN.md)

## 开发目标

- 平台：tModLoader stable
- 语言：C#
- 内容参考：Terraria 原版节奏、Calamity Wiki 的大型内容组织方式，以及仙侠修行题材
- 兼容策略：不强依赖 Calamity，保留软兼容配置与扩展点
- 开发节奏：分批开发，每批通过 tModLoader smoke test 后提交并推送

## 验证

如果 tModLoader 或 .NET 安装位置与旧脚本默认值不同，可使用新的隔离验证脚本：

```powershell
powershell -ExecutionPolicy Bypass -File Tools\verify_build.ps1 -TModLoaderDir "你的tModLoader目录" -DotNetPath "你的dotnet.exe路径"
```

此脚本编译当前源码，将运行时内容暂存到内部名称正确的 `XianXia` 目录，打包后启动独立 dedicated server 检查加载。日志和包保存在 `.tml-test/run-*`，不修改已有游戏存档或已安装 Mod；`-SkipServerLoad` 可只编译打包。它不替代客户端和多人实机验收。

行为回归检查：

```powershell
dotnet run --project Tools\Tests\Networking\Networking.csproj
dotnet run --project Tools\Tests\Progression\Progression.csproj
dotnet run --project Tools\Tests\Biomes\Biomes.csproj
dotnet run --project Tools\Tests\Plants\Plants.csproj
dotnet run --project Tools\Tests\Gameplay\Gameplay.csproj -- bin\Debug\net8.0\XianXia.dll "你的tModLoader目录"
```

Gameplay 检查需先完成项目编译。完整开发待办与实施记录见 [项目审查清单](Docs/PROJECT_TODO_AUDIT_2026-10-05.md)，状态所有权与协议见 [多人网络说明](Docs/NETWORKING.md)。

当前统一源码检查入口：

```powershell
python Tools/run_source_checks.py
```

GitHub分别运行源码CI和固定官方引擎的原生CI（编译、打包、专服加载、编译产物/本地化路径/包内容及经济审计）。完整命令与证据边界见[检查说明](Tools/SOURCE_CHECKS.md)。旧smoke脚本会复制内容到本地ModSources；日常优先使用上述隔离verify_build脚本，避免覆盖本地开发目录。

涉及世界生成的批次还必须通过：

```powershell
powershell -ExecutionPolicy Bypass -File Tools\tmodloader_worldgen_smoke_test.ps1
```
