# 0.1.5 开发包素材来源记录

以提交 `5ae89241` 跟踪的文件为样本。在 `Common`、`Content` 和 `Localization` 中找到 252 个运行时 PNG。按当前工作图、Git 历史工作图、处理后像素的顺序逐项匹配。当前字节匹配使用 SHA-256，历史字节匹配使用 Git blob，处理后匹配要求尺寸和所有 RGBA 像素一致。共找到 200 个对应文件，52 个仍待追溯。同一图像可能被多个资源复用，原创来源、生成批次及使用权仍需各自的证据。

| 运行目录 | PNG | 当前字节匹配 | 历史字节匹配 | 处理后像素匹配 | 待追溯 |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Common/UI` | 2 | 1 | 0 | 1 | 0 |
| `Content/Buffs` | 10 | 5 | 0 | 5 | 0 |
| `Content/Items` | 138 | 74 | 0 | 17 | 47 |
| `Content/NPCs` | 58 | 49 | 0 | 9 | 0 |
| `Content/Projectiles` | 18 | 9 | 0 | 5 | 4 |
| `Content/Tiles` | 26 | 16 | 9 | 0 | 1 |
| 合计 | 252 | 154 | 9 | 37 | 52 |

历史匹配覆盖黑炉墙、坠天玉、炉渣、青木土、宗门遗迹砖、灵苔、灵矿、星渊晶和雷云地块。例如，黑炉墙与雷云地块分别可在早期的 `v01` 和 `v05` 工作图中找到相同 blob。 [黑炉墙历史文件](https://github.com/xinjinshao/XianXiaMod/blob/c242a483/Assets/Final/black_furnace_wall/black_furnace_wall__wall__v01.png) · [雷云历史文件](https://github.com/xinjinshao/XianXiaMod/blob/eadb0211/Assets/Final/thunder_cloud_tile/thunder_cloud_tile__tile__v05.png)

像素匹配在临时副本上执行仓库现有 PNG 边缘硬化函数。例如，灵气条框、聚气 Buff 图标和游荡灵泥的动画表均可由对应工作图复现。数件材料与同一器胚碎片工作图匹配，记录为图像复用。 [PNG 边缘处理](../Tools/harden_runtime_png_edges.py)

- **生成图与地图物件。** 初批记录按精灵表名、格子坐标、资源 ID 和输出尺寸登记。后续炼丹炉、器胚炉等制作站有独立切图清单。`Assets/Generated`、`Assets/Cleaned` 与 `Assets/Final` 保存原图、中间图和整合候选，`build.txt` 将整个 `Assets` 目录排除在普通构建外。 [初批清单](../Assets/Specs/art_asset_manifest.csv) · [制作站切图清单](../Assets/Specs/QualityFixes/non_boss_redesign_station_tiles_v09_manifest.json)
- **模组小图标。** 根目录的 `icon_small.png` 单独打包，来源是项目的宗门玉简图，由 30×30 小图标提交注明。 [图标提交](https://github.com/xinjinshao/XianXiaMod/commit/929f6cf0)
- **声音。** 本次清点的 Git 跟踪文件未发现常见音频格式或 `.xnb`；物品使用音效及 NPC 受击音效可在源码追溯到 Terraria 的 `SoundID`。 [宗门玉简](../Content/Items/Guides/SectLedger.cs) · [城镇 NPC](../Content/NPCs/Town/CultivationTownNPCs.cs)

生成与参考约束、切图和动画验收步骤见现有美术文档。发布素材来源仍需逐项核查，尤其是经过重新导出后无法按哈希回连的文件。 [素材生成方案](ART_ASSET_GENERATION_PLAN.md) · [运行时素材处理规则](ART_RUNTIME_REFRESH_RULES.md)
