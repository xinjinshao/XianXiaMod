# Boss 原生难度与人数数值记录

## 1／2／4 名在线玩家的完整生成矩阵

第 2386 轮在本机 tModLoader 的同一常规世界副本上使用 `--boss-scaling-players=1|2|4`。各人数分别连接实际客户端，专服切换普通、专家和大师模式，用原生入口生成 12 个首领。共 108 组出生生命、接触伤害和防御逐项匹配下方基线。日志按人数分别见 `.tml-test/dual-sz8l8t_y`、`.tml-test/dual-gff7x729`、`.tml-test/dual-z8064a48`。

测试在生成后立即撤除首领，记录范围为专服生成数值。完整战斗时长及实际受击仍待实测。

## 两名在线玩家的生成数值复验

第 2385 轮使用 tModLoader 2026.10.3.1，在同一常规世界的两份副本中从专服生成首领。两名真实客户端同时在线，专家和大师分别各执行 36 次生成与击杀。每个首领的三次生成数值一致，分别对应两人都参战、只有第一人参战及只有第二人参战。两档难度的 24 组生命、接触伤害与防御均匹配下方两人基线。日志见 `.tml-test/dual-yk3vzclz` 与 `.tml-test/dual-x6j2nryb`。

Zenith 大师夹具的 36 次生成同样匹配该世界设置下的两人参考。特殊世界标志由原生审计确认，该组独立于常规基线。以灵脉蠕虫为例，两人生命为 5,508、接触伤害为 117、防御为 6。日志见 `.tml-test/dual-ckyzicpb`，特殊世界报告见 `.tml-test/summons-2d6064a8a3f04d8c9ea9f9d20bdab7bc`。

## 实战计时记录

启动 tModLoader 单人客户端或专服之前，在启动进程的 PowerShell 中设置 `$env:XIANXIA_RECORD_BOSS_FIGHTS = '1'`。每次实际击败本模组 Boss 后，权威进程的日志会添加一行 `BossFightTiming` 和对应 JSON。其他客户端无需开启。

专服召唤审计和带 `-xianxia-loopback` 的双客户端自动化都会标为审计场次。脚本推进的击杀可用于回归，但不会进入实战数值基线。

记录包括难度、特殊种子、生成时在线及存活人数、击败时有原生参与记录的人数、生成生命、生成接触伤害，以及从生成到击败的世界更新帧数。日志还记录是否加载灾厄及其版本。生成到首次命中的等待也包含在帧数内。保留原始帧数可避免把暂停、掉帧或服务端变慢误读成战斗数值差异。

把待验收场次的日志交给 `python Tools/summarize_boss_fights.py 路径/client.log 路径/server.log`，可生成 108 格 Markdown 矩阵。默认仅纳入明确标记无灾厄的记录，使用 `--environment calamity` 汇总灾厄共存记录，使用 `--environment legacy` 单独汇总未标记环境的历史记录。每格显示样本数、时长帧数中位数、生成生命和接触伤害范围。脚本排除审计样本、零帧、FTW 或 Zenith，也排除日志中在线、存活和参战人数不一致的场次。其它种子情况由采集者按标准世界筛选。添加 `--require-complete` 可让存在缺项的汇总返回退出码 1。

日期：2026-10-16，第217轮。官方 tModLoader v2026.08.3.0，隔离普通小世界，无其它模组；实际注册 NPC.SetDefaults，NPCSpawnParams.playerCountForMultiplayerDifficultyOverride 指定人数，依次设置 Main.GameMode=0/1/2。每格生命按1/2/4人列出，伤害为接触基础伤害。

| Boss | 模式 | 生命（1 / 2 / 4人） | 接触伤害 | 防御 |
| --- | --- | --- | --- | --- |
| AbyssalStarWomb | 普通 | 21000 / 21000 / 21000 | 54 | 30 |
| AbyssalStarWomb | 专家 | 42000 / 56700 / 110366 | 108 | 30 |
| AbyssalStarWomb | 大师 | 53550 / 72292 / 140717 | 162 | 30 |
| BlackFurnaceIronGolem | 普通 | 3200 / 3200 / 3200 | 34 | 18 |
| BlackFurnaceIronGolem | 专家 | 6400 / 8640 / 16817 | 68 | 18 |
| BlackFurnaceIronGolem | 大师 | 8160 / 11016 / 21442 | 102 | 18 |
| BrokenHeavenInspector | 普通 | 96000 / 96000 / 96000 | 92 | 42 |
| BrokenHeavenInspector | 专家 | 192000 / 259200 / 504533 | 184 | 42 |
| BrokenHeavenInspector | 大师 | 244800 / 330480 / 643280 | 276 | 42 |
| FormlessSwordSoul | 普通 | 48000 / 48000 / 48000 | 72 | 38 |
| FormlessSwordSoul | 专家 | 96000 / 129600 / 252266 | 144 | 38 |
| FormlessSwordSoul | 大师 | 122400 / 165240 / 321640 | 216 | 38 |
| GardenWarden | 普通 | 2800 / 2800 / 2800 | 28 | 10 |
| GardenWarden | 专家 | 5600 / 7560 / 14715 | 56 | 10 |
| GardenWarden | 大师 | 7140 / 9639 / 18762 | 84 | 10 |
| GreenwoodMedicineKingEcho | 普通 | 52000 / 52000 / 52000 | 66 | 34 |
| GreenwoodMedicineKingEcho | 专家 | 104000 / 140400 / 273288 | 132 | 34 |
| GreenwoodMedicineKingEcho | 大师 | 132600 / 179010 / 348443 | 198 | 34 |
| HeavenTabletGuardian | 普通 | 86000 / 86000 / 86000 | 82 | 48 |
| HeavenTabletGuardian | 专家 | 172000 / 232200 / 451977 | 164 | 48 |
| HeavenTabletGuardian | 大师 | 219300 / 296055 / 576271 | 246 | 48 |
| MoonboneImmortal | 普通 | 420000 / 420000 / 420000 | 180 | 80 |
| MoonboneImmortal | 专家 | 840000 / 1134000 / 2207333 | 360 | 80 |
| MoonboneImmortal | 大师 | 1071000 / 1445850 / 2814350 | 540 | 80 |
| OldHeavenDaoCore | 普通 | 650000 / 650000 / 650000 | 220 | 100 |
| OldHeavenDaoCore | 专家 | 1300000 / 1755000 / 3416111 | 440 | 100 |
| OldHeavenDaoCore | 大师 | 1657500 / 2237625 / 4355541 | 660 | 100 |
| SpiritVeinWyrm | 普通 | 1200 / 1200 / 1200 | 22 | 6 |
| SpiritVeinWyrm | 专家 | 2400 / 3240 / 6306 | 44 | 6 |
| SpiritVeinWyrm | 大师 | 3060 / 4131 / 8041 | 66 | 6 |
| ThunderMarshJiao | 普通 | 18000 / 18000 / 18000 | 58 | 26 |
| ThunderMarshJiao | 专家 | 36000 / 48600 / 94600 | 116 | 26 |
| ThunderMarshJiao | 大师 | 45900 / 61965 / 120615 | 174 | 26 |
| TribulationCloudAvatar | 普通 | 4200 / 4200 / 4200 | 30 | 12 |
| TribulationCloudAvatar | 专家 | 8400 / 11340 / 22073 | 60 | 12 |
| TribulationCloudAvatar | 大师 | 10710 / 14458 / 28143 | 90 | 12 |

108组均通过：普通生命对应统一基础值且不随人数改变；专家/大师生命逐人数增加；单人生命随难度增加；伤害仅受一次1/2/3难度倍率，不随人数改变。没有为了得到整数倍率而覆盖引擎的生命计算。

构建/打包/专服加载：run-2161832157d84a3486755c13b0c0aef5。注册审计15901项（本轮新增433），报告summons-243a65d74c454e10802295e4a4675417/save/XianXia/summon-audit.json，同目录boss-scaling-audit.json为原始机器记录。134项缩放规则与12Boss钩子契约通过。

证据边界：人数通过原生参数覆盖，不是真实多客户端进入；不包含完整玩家/世界更新、战斗时长、弹幕实际命中伤害、特殊种子、其它模组的GlobalNPC或平衡评价。R03仍需1/2/4人战斗时长与实战记录，保持未完成。
