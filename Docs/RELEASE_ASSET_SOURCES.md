# 0.1.5 开发包素材来源记录

以提交 `5ae89241` 跟踪的文件为样本。在 `Common`、`Content` 和 `Localization` 中找到 252 个运行时 PNG。逐文件用 SHA-256 与 `Assets/Final` 的 PNG 对照，154 个有字节相同的工作图，98 个仍需沿处理脚本或提交历史核对。哈希对照只证明文件内容相同；原创来源、生成批次、使用权和修改记录仍需各自的证据。

| 运行目录 | PNG | 在 `Assets/Final` 有相同内容 | 待追溯 |
| --- | ---: | ---: | ---: |
| `Common/UI` | 2 | 1 | 1 |
| `Content/Buffs` | 10 | 5 | 5 |
| `Content/Items` | 138 | 74 | 64 |
| `Content/NPCs` | 58 | 49 | 9 |
| `Content/Projectiles` | 18 | 9 | 9 |
| `Content/Tiles` | 26 | 16 | 10 |
| 合计 | 252 | 154 | 98 |

- **生成图与地图物件。** 初批记录按精灵表名、格子坐标、资源 ID 和输出尺寸登记。后续炼丹炉、器胚炉等制作站有独立切图清单。`Assets/Generated`、`Assets/Cleaned` 与 `Assets/Final` 保存原图、中间图和整合候选，`build.txt` 将整个 `Assets` 目录排除在普通构建外。 [初批清单](../Assets/Specs/art_asset_manifest.csv) · [制作站切图清单](../Assets/Specs/QualityFixes/non_boss_redesign_station_tiles_v09_manifest.json)
- **模组小图标。** 根目录的 `icon_small.png` 单独打包，来源是项目的宗门玉简图，由 30×30 小图标提交注明。 [图标提交](https://github.com/xinjinshao/XianXiaMod/commit/929f6cf0)
- **声音。** 本次清点的 Git 跟踪文件未发现常见音频格式或 `.xnb`；物品使用音效及 NPC 受击音效可在源码追溯到 Terraria 的 `SoundID`。 [宗门玉简](../Content/Items/Guides/SectLedger.cs) · [城镇 NPC](../Content/NPCs/Town/CultivationTownNPCs.cs)

生成与参考约束、切图和动画验收步骤见现有美术文档。发布素材来源仍需逐项核查，尤其是经过重新导出后无法按哈希回连的文件。 [素材生成方案](ART_ASSET_GENERATION_PLAN.md) · [运行时素材处理规则](ART_RUNTIME_REFRESH_RULES.md)
