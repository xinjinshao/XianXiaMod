# 专服难度与灾厄验收矩阵

第 1227–1228 轮使用同一个 XianXia 0.1.5 包（源码 `64e6e1e9`）及 Steam tModLoader 2026.10.3.1。每种难度以同一份小世界存档分别运行两次完整审计，种子为 `20261020`，启动时复制 `.wld` 和 `.twld`。加载灾厄的列使用 CalamityMod 2.2.4 及 CalamityModMusic。

| 实际难度 | 无灾厄 | 加载灾厄 |
| --- | ---: | ---: |
| 普通 | 115,237 项通过 | 115,254 项通过 |
| 专家 | 115,304 项通过 | 115,258 项通过 |
| 大师 | 115,304 项通过 | 115,258 项通过 |

报告记录加载后的世界难度和灾厄版本。断言条数可能随夹具运行次数变化。专家及大师的无灾厄场景中，入门史莱姆夹具各多击杀 14 次才满足退出条件，每次有四项断言。条数差异无法用于推断实际掉率和平衡。

第 1230 轮将普通敌怪的掉落记录改用稳定物品名，重新在同一专家存档比较有无灾厄。两边的 5,049 条掉落数量记录和 99 条频率记录逐项一致（包含重复记录）。这次比较覆盖固定种子的掉落规则抽样；入门史莱姆的完整击杀与拾取夹具有独立随机路径。

复测时从项目根目录运行，示例为专家世界的两个环境。变量应指向同一构建与同一份存档，`.twld` 放在 `.wld` 同目录。普通用 `--difficulty 0`，大师用 `--difficulty 2`。

```powershell
$audit = @('--dotnet', $dotnet, '--tml', $engine, '--package', $package,
    '--world', $world, '--difficulty', '1', '--scope', 'full', '--timeout', '240')
python Tools/verify_registered_summons.py @audit
python Tools/verify_registered_summons.py @audit --extra-mod "CalamityMod=$calamity" --extra-mod "CalamityModMusic=$music"
```

此矩阵覆盖英语专服上的脚本化审计。奖励袋的发放、解码、拾取和开袋用隔离玩家与模拟连接验证。完整通关、实机 Boss 战与奖励拾取、真实多客户端同步、主机模式和中英文图形界面仍待验收。旧原版旅途世界的载入已有独立验证记录。[项目待办与验收记录](PROJECT_REMAINING_TODO_2026-10-05.md)

第 1253 轮使用同一普通存档及模组包，无灾厄时分别以 `--language en-US` 和 `--language zh-Hans` 运行完整审计。工具核对引擎实际语言，两组均通过 118,486 项断言。第 1254 轮在简中专家专服加载灾厄 2.2.4，完整审计通过 118,528 项，并将 CI 的独立 `.wld` 职业专项切换为简中。

第 1321 轮用 tModLoader 2026.10.3.1、同一份大师世界副本和同一个 XianXia 0.1.5 构建（`8855624f`）运行两次 `--difficulty 2 --language zh-Hans --scope full`。无灾厄通过 129,007 项（`summons-89e1fadbcf494f16af78845601c1e9e1`），加载灾厄 2.2.4 与音乐 2.0.5 时通过 128,986 项（`summons-f5a9eccc81874594863ff3152ae8d22a`）。验证器核对实际语言、难度和依赖状态。
