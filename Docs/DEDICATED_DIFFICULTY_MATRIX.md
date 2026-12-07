# 专服难度与灾厄验收矩阵

第 1227–1228 轮使用同一个 XianXia 0.1.5 包（源码 `64e6e1e9`）及 Steam tModLoader 2026.10.3.1。每种难度以同一份小世界存档分别运行两次完整审计，种子为 `20261020`，启动时复制 `.wld` 和 `.twld`。加载灾厄的列使用 CalamityMod 2.2.4 及 CalamityModMusic。

| 实际难度 | 无灾厄 | 加载灾厄 |
| --- | ---: | ---: |
| 普通 | 115,237 项通过 | 115,254 项通过 |
| 专家 | 115,304 项通过 | 115,258 项通过 |
| 大师 | 115,304 项通过 | 115,258 项通过 |

报告记录加载后的世界难度和灾厄版本。断言条数可能随夹具运行次数变化。专家及大师的无灾厄场景中，入门史莱姆夹具各多击杀 14 次才满足退出条件，每次有四项断言。逐条比较时，普通敌怪掉落记录使用运行时物品编号，有无灾厄时会重新分配编号。条数差异无法用于推断实际掉率和平衡。

复测时从项目根目录运行，示例为专家世界的两个环境。变量应指向同一构建与同一份存档，`.twld` 放在 `.wld` 同目录。普通用 `--difficulty 0`，大师用 `--difficulty 2`。

```powershell
$audit = @('--dotnet', $dotnet, '--tml', $engine, '--package', $package,
    '--world', $world, '--difficulty', '1', '--scope', 'full', '--timeout', '240')
python Tools/verify_registered_summons.py @audit
python Tools/verify_registered_summons.py @audit --extra-mod "CalamityMod=$calamity" --extra-mod "CalamityModMusic=$music"
```

此矩阵覆盖英语专服上的脚本化审计。奖励袋的发放、解码、拾取和开袋用隔离玩家与模拟连接验证。完整通关、实机 Boss 战与奖励拾取、真实多客户端同步、主机模式和中英文图形界面仍待验收。旧原版旅途世界的载入已有独立验证记录。[项目待办与验收记录](PROJECT_REMAINING_TODO_2026-10-05.md)
