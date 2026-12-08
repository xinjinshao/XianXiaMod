# 0.1.5 开发包素材来源记录

以提交 `5ae89241` 跟踪的文件为样本。在 `Common`、`Content` 和 `Localization` 中找到 252 个运行时 PNG。按当前工作图、Git 历史工作图、处理后像素和生成清单的顺序逐项核对。当前字节匹配使用 SHA-256，历史字节匹配使用 Git blob，处理后匹配要求尺寸和所有 RGBA 像素一致。200 个文件具有字节或像素证据，另有 47 个文件的生成清单明确记录运行时路径和现存原始图集。这些清单记录仍需复现像素处理。5 个文件待定位来源，逐项使用权仍需核对。

| 运行目录 | PNG | 当前字节匹配 | 历史字节匹配 | 处理后像素匹配 | 清单记录 | 待定位 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `Common/UI` | 2 | 1 | 0 | 1 | 0 | 0 |
| `Content/Buffs` | 10 | 5 | 0 | 5 | 0 | 0 |
| `Content/Items` | 138 | 74 | 0 | 17 | 47 | 0 |
| `Content/NPCs` | 58 | 49 | 0 | 9 | 0 | 0 |
| `Content/Projectiles` | 18 | 9 | 0 | 5 | 0 | 4 |
| `Content/Tiles` | 26 | 16 | 9 | 0 | 0 | 1 |
| 合计 | 252 | 154 | 9 | 37 | 47 | 5 |

历史匹配覆盖黑炉墙、坠天玉、炉渣、青木土、宗门遗迹砖、灵苔、灵矿、星渊晶和雷云地块。例如，黑炉墙与雷云地块分别可在早期的 `v01` 和 `v05` 工作图中找到相同 blob。 [黑炉墙历史文件](https://github.com/xinjinshao/XianXiaMod/blob/c242a483/Assets/Final/black_furnace_wall/black_furnace_wall__wall__v01.png) · [雷云历史文件](https://github.com/xinjinshao/XianXiaMod/blob/eadb0211/Assets/Final/thunder_cloud_tile/thunder_cloud_tile__tile__v05.png)

像素匹配在临时副本上执行仓库现有 PNG 边缘硬化函数。例如，灵气条框、聚气 Buff 图标和游荡灵泥的动画表均可由对应工作图复现。数件材料与同一器胚碎片工作图匹配，记录为图像复用。 [PNG 边缘处理](../Tools/harden_runtime_png_edges.py)

生成清单覆盖其余 47 张物品图，包括四个召唤物、宗门玉简、观劫盘及 41 张 `HandGenerated` 物品图。清单用 `source_atlas` 指定对应图集，`outputs` 列出完整运行时路径。 [生成清单目录](../Assets/Specs/GeneratedIcons) · [宗门玉简清单](../Assets/Specs/GeneratedIcons/sect_ledger.yaml) · [渊尘清单](../Assets/Specs/GeneratedIcons/abyss_dust.yaml)

目前待定位的文件是 `BossArrayFieldProjectile.png`、`BossSpiritBoltProjectile.png`、`SpiritBoltProjectile.png`、`TribulationLightningProjectile.png` 和 `SpiritHerbTile.png`。前三种及灵草地块的历史记录可从贴图清理与生成器回退进入，天劫落雷贴图最后一次更新在非 Boss 素材批次。 [贴图清理](https://github.com/xinjinshao/XianXiaMod/commit/5d4add04) · [生成器回退](https://github.com/xinjinshao/XianXiaMod/commit/9745c398) · [非 Boss 素材批次](https://github.com/xinjinshao/XianXiaMod/commit/a60539a2)

- **生成图与地图物件。** 初批记录按精灵表名、格子坐标、资源 ID 和输出尺寸登记。后续炼丹炉、器胚炉等制作站有独立切图清单。`Assets/Generated`、`Assets/Cleaned` 与 `Assets/Final` 保存原图、中间图和整合候选，`build.txt` 将整个 `Assets` 目录排除在普通构建外。 [初批清单](../Assets/Specs/art_asset_manifest.csv) · [制作站切图清单](../Assets/Specs/QualityFixes/non_boss_redesign_station_tiles_v09_manifest.json)
- **模组小图标。** 根目录的 `icon_small.png` 单独打包，来源是项目的宗门玉简图，由 30×30 小图标提交注明。 [图标提交](https://github.com/xinjinshao/XianXiaMod/commit/929f6cf0)
- **声音。** 本次清点的 Git 跟踪文件未发现常见音频格式或 `.xnb`；物品使用音效及 NPC 受击音效可在源码追溯到 Terraria 的 `SoundID`。 [宗门玉简](../Content/Items/Guides/SectLedger.cs) · [城镇 NPC](../Content/NPCs/Town/CultivationTownNPCs.cs)

## 后续新增素材

- 第 1386 轮使用内置 ImageGen 为三条终局路线奖励生成透明像素图。裁切主体后以最近邻缩放至 32×32。 [重天道心](../Content/Items/HandGenerated/RebuiltHeavenHeart.png) · [断天锋](../Content/Items/HandGenerated/SeveredHeavenEdge.png) · [星渊契](../Content/Items/HandGenerated/StarAbyssPact.png)

透明原图 SHA-256 按上方顺序为 `a86f2fb0b862c9a8acb0c9b4364b1d6c4a72f634ce8923a4326cf76b665d965a`、`29cb90aabe9f7eb24b2dce56630a77dae85af07b7d801e97248c0ee4feee4c79` 和 `b60afcb5a42b2f103f3e65b01661c4e733d7d00a2872fb70e294a6674403443a`。

> Create an original pixel-art 2D inventory sprite for XianXia Mod's Rebuilt Heaven Heart, a healing and defensive endgame accessory. One compact symmetrical heart-shaped chunk of pale sky-blue jade held together by a wide warm gold repair seam running through its center, with two broad ivory facets and a dark blue outline. Readable as a heart-shaped stone at 32 by 32 game pixels. Bold solid color clusters, no external frame, no glow outside the object, no sparks, no shadow, no letters or background. Center one isolated item on a genuinely transparent canvas with margin.

> Create an original pixel-art 2D inventory sprite for XianXia Mod's Severed Heaven Edge, an offensive endgame accessory. One short red-orange broken blade shard angled diagonally from lower left to upper right, with a pale ivory cutting edge, dark oxblood fractured back and a black-red contour. The silhouette is a compact jagged wedge, no handle. Readable as a sharp shard at 32 by 32 game pixels. Bold solid color clusters, no external frame, glow, shadow, sparks, writing or background. Center one isolated item on a genuinely transparent canvas with margin.

> Create an original pixel-art 2D inventory sprite for XianXia Mod's Star Abyss Pact, a mysterious endgame accessory. One compact indigo-violet crescent clasp wrapped around a small pale lilac four-point star, with a pointed hook and a dark imperial violet contour. Clear crescent-and-star silhouette, few bold color clusters, readable at 32 by 32 game pixels. No text, no background, no hanging chain, no shadows, no decoration outside the item. Center one isolated item on a genuinely transparent canvas with margin.

- 第 1385 轮为法器觉醒印和道化印分别使用内置 ImageGen 生成透明原图，按主体裁切并用最近邻导出 32×32 运行图。 [觉醒印](../Content/Items/HandGenerated/ArtifactAwakeningSeal.png) · [道化印](../Content/Items/HandGenerated/DaoTransformationSeal.png)

觉醒印与道化印的透明原图 SHA-256 依次为 `ac8718f14ec9e53228ece7ac38740c9702c18284ffb7173792caa86d65ea49e1` 和 `36d12e0920052abfc75046f02592ef8a4208d3f32e6925ca5eba34e589151af9`。

> Generate one original 2D pixel-art inventory icon for XianXia Mod, an Artifact Awakening Seal. A compact rectangular jade-green carved stamp, standing upright with gently beveled corners, thick deep pine-green outline, prominent pale gold central seal impression in the shape of a simple sprouting flame and restrained amber studs at the corners. Unequivocally a rectangular stamp, designed to read as bold color clusters at 32 by 32 game pixels. One isolated object centered on a genuinely transparent canvas with ample margin, no text, background, glow, cast shadow, frame, or particles. Original art.

> Generate one original 2D pixel-art inventory icon for XianXia Mod, a Dao Transformation Seal. A broad octagonal disc made of deep aubergine and indigo stone, dark contour, a thin old-gold octagonal inlay around one bold central ivory-violet three-branched mark, chunky color clusters, a strong silhouette, centered and isolated. It must read clearly as an octagonal seal at 32 by 32 game pixels. Genuinely transparent canvas with margin, no text or real characters, background, shine outside the silhouette, shadows or particles. Original art.

- 第 1383 轮为灵潮残珠新增独立图标。使用内置 ImageGen 生成透明原图，按不透明主体裁切，以最近邻缩放并保留透明边缘，导出 24×24 像素运行图。 [灵潮残珠](../Content/Items/Accessories/SpiritTidePearl.png)

透明原图 SHA-256 为 `c3eb38caa1651e7b015610562a310cca0703e60722c74e4811960eb91623c96b`。

> Generate one original 2D pixel-art inventory sprite for the XianXia Mod item Spirit Tide Pearl. A compact round sea-green pearl with a single pale jade crescent wave curling inside, deep blue-green one-virtual-pixel dark outline, distinct warm ivory glint in the upper-left, a narrow teal rim. Compact circular silhouette, no pedestal, text, symbols, particles, lens flare, drop shadow, UI frame, or backdrop. Exactly one centered item with clear margin on a genuinely transparent canvas. Use bold clusters of solid colors and very few tones so the item reads at 24 by 24 game pixels. Original sprite, do not copy any existing game art.

- 第 1384 轮用内置 ImageGen 为法器淬炼晶新增独立图标。裁切后按最近邻缩放，导出 32×32 像素透明图。 [法器淬炼晶](../Content/Items/HandGenerated/ArtifactQuenchingCrystal.png)

透明原图 SHA-256 为 `1b5997c301ce529370328fc534413ccb4298e5f8935ce2056af962372a507258`。

> Generate a single original 2D pixel-art inventory icon for the XianXia Mod item Artifact Quenching Crystal. The item is a short, thick, faceted carnelian crystal with a pointed top, deep cooled slate-blue base, and an internal amber-hot seam shaped like a simple zigzag. It should look like a forge reagent going from glowing orange at the crown to cool steel at the base. Crisp dark pixel contour, readable silhouette, large color clusters, clear facets, restrained palette, front three-quarter view. One centered icon on a genuinely transparent background with ample margin, no pedestal, sparks, shadows, text or UI frame. Design for a 32-by-32-pixel game inventory and create original art.

生成与参考约束、切图和动画验收步骤见现有美术文档。发布素材来源仍需逐项核查，尤其是经过重新导出后无法按哈希回连的文件。 [素材生成方案](ART_ASSET_GENERATION_PLAN.md) · [运行时素材处理规则](ART_RUNTIME_REFRESH_RULES.md)
