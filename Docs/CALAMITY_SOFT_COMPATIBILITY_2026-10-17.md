# 灾厄材料互通

日期：2026-10-17，第244轮。原有独立主线保持可用；灾厄为可选软引用，不引入灾厄程序集类型依赖。

启用服务端配置 `EnableSoftCompatibilityHooks` 且加载 `CalamityMod` 时，在炼丹炉注册以下三个独立配方，均要求当前世界处于困难模式：

| 灾厄材料内部名 | 消耗 | 下品灵石产出 |
| --- | --- | --- |
| EssenceofEleum | 1 | 8 |
| EssenceofHavoc | 1 | 8 |
| EssenceofSunlight | 1 | 8 |

第1234轮将三条配方设为单向交换，微光拆解不能通过这些配方把下品灵石变回灾厄精华。灾厄 2.2.4 的原生经济快照确认三条配方仍保留困难模式要求，普通价格、优惠心情和折扣卡三种场景均未发现金币正收益候选。真实商店交易及图形客户端微光交互仍待测试。[tModLoader 配方拆解规则](https://docs.tmodloader.net/docs/stable/class_recipe.html)

材料名从官方1.4.4分支核对：[EssenceofEleum](https://github.com/CalamityTeam/CalamityModPublic/blob/1.4.4/Items/Materials/EssenceofEleum.cs)、[EssenceofHavoc](https://github.com/CalamityTeam/CalamityModPublic/blob/1.4.4/Items/Materials/EssenceofHavoc.cs)、[EssenceofSunlight](https://github.com/CalamityTeam/CalamityModPublic/blob/1.4.4/Items/Materials/EssenceofSunlight.cs)。这不是对所有灾厄版本的支持承诺。

配置关闭或没有灾厄时不注册这些配方。材料逐个通过 `TryFind<ModItem>` 解析，缺少某种材料时只跳过对应配方并写日志；不存在有效材料则不注册。不会替换灾厄或原有配方，不绕过本模组突破/Boss门槛。配置变更需要重新加载模组。

第245轮补充游戏内来源：悬停下品灵石可查看实际成功注册的材料及8枚产出说明，材料名称由当前语言读取。关闭兼容、无依赖或无有效材料时不显示；缺项不会列入提示。注册时缓存物品类型，读取提示不重复查询依赖或注册配方，卸载清空缓存。

证据：直接链接生产代码的20项回归覆盖关闭开关、依赖缺失、三材料完整、逐个缺失、全部缺失、当前世界条件和卸载清理。完整源码入口现为37步、27个.NET项目，已通过。官方无灾厄构建/打包/专服加载run-62496f14212348bdb87818694bbafc42通过；无灾厄注册审计16942项，summons-14d1e226889548708dd1436591bbc416。

第244–245轮使用模拟模组检查配方注册边界。实际模组复测见下文。

第246轮：隔离注册审计工具支持重复传入 `--extra-mod "内部名称=完整tmod路径"`，例如 `--extra-mod "CalamityMod=C:\Mods\CalamityMod.tmod"`，其运行依赖也逐一显式传入。工具只将包复制到临时Mods目录并生成启用列表，检查原依赖文件哈希；不会搜索或修改玩家安装目录。此入口不意味着全部既有战斗审计已适配第三方模组的全局数值修改，真实灾厄环境和可能需要的专用审计范围仍待验证。

本轮全量检查另外暴露新护甲的继承式纹理路径无法被PNG检查器识别，已改为六件装备逐一显式声明相同原版纹理。没有关闭检查或添加假图片，1243张PNG检查通过，护甲属性不变。


### 独立配方验收范围（第247轮）

在 `Tools/verify_registered_summons.py` 的常规必填参数之外，指定 `--scope calamity-recipes --extra-mod CalamityMod=<实际灾厄包路径>`，并用额外的 `--extra-mod 内部名称=包路径` 提供其必需依赖。此范围检查最终注册配方，避免完整战斗审计中的原版数值假设影响配方验收。

未实际加载灾厄时明确失败；启用兼容却没有任何支持材料也失败。报告记录范围，调用工具拒绝范围不符的结果。此范围覆盖专服中的配方注册、制作和微光拆解判定。

### 与 Boss Checklist 同时加载（第1674轮）

在 tModLoader 2026.10.3.1 专服同时加载灾厄 2.2.4、灾厄音乐 2.0.5 和 Boss Checklist 2.2.4。复用同一专家蜂巢存档，开启软兼容通过 51 项，关闭通过 24 项。开启时实际注册三条灾厄交换配方与 12 项 Boss Checklist 记录，关闭时两类注册均为零。图形客户端、玩家联机与完整经济平衡仍待验收。

### 四职业对照审计（第1149轮）

在常规隔离审计参数上加 `--scope class-paths`，先运行无灾厄基线。为灾厄对照复用同一世界文件或世界种子，再加 `--extra-mod "CalamityMod=<实际灾厄包路径>"`，并显式提供所需的运行依赖。报告的 `calamityVersion` 为实际加载版本，无灾厄时为 JSON null。运行器检查加载状态符合请求。两次运行都采集四职业六阶段的注册属性、灵力消耗和固定靶、移动靶、防御移动靶与双靶伤害。脚本靶结果仍需配合实机战斗验收。

### 伤害浮动和幸运（第1800轮）

灾厄 2.2.4 在原生伤害浮动函数内将默认幅度从 ±15% 改为 ±5%，并将传入该函数的幸运值视为 0。显式指定的非默认浮动幅度仍生效。因此，两种环境的基础武器属性一致时，短时间内测得的总伤害也可能不同。[灾厄公开源码](https://github.com/CalamityTeam/CalamityModPublic/blob/1.4.4/ILEditing/BalancingILChanges.cs#L292-L301) · [灾厄 Wiki](https://calamitymod.wiki.gg/wiki/Vanilla_changes)

本机测试以 1000 点基础伤害分别抽样。默认幅度下，无灾厄为 850–1150，加载灾厄为 950–1050。显式指定 10% 时两边均为 900–1100。在灾厄环境中，幸运 −1、0、+1 对应同一随机序列的逐次结果完全相同。四职业的跨环境比较应同时记录浮动规则、样本长度和伤害统计。
