using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Items;

public abstract class EndgameRouteReward : ModItem
{
    protected abstract DownedBossSystem.EndgameRoute Route { get; }
    protected abstract int UniqueMaterial { get; }
    protected abstract int Material { get; }
    protected abstract int MaterialCount { get; }
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
    public override void SetDefaults()
    {
        Item.width = Item.height = 32; Item.maxStack = 1; Item.accessory = true;
        Item.rare = ItemRarityID.Purple; Item.value = Item.buyPrice(gold: 5);
    }
    internal static bool CoreDefeated => DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core");
    protected bool Active => CoreDefeated && DownedBossSystem.ChosenRoute == Route;

    internal string InactiveStatus()
    {
        const string key = "Mods.XianXia.Routes.";
        if (!CoreDefeated)
            return Language.GetTextValue(key + "RewardNeedsCore", Lang.GetNPCNameValue(ModContent.NPCType<OldHeavenDaoCore>()));
        if (Active)
            return null;
        string route = Language.GetTextValue(key + Route);
        return DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None
            ? Language.GetTextValue(key + "RewardNeedsRoute", route)
            : Language.GetTextValue(key + "RewardWrongRoute", route, Language.GetTextValue(key + DownedBossSystem.ChosenRoute));
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        const string key = "Mods.XianXia.Routes.";
        string status = InactiveStatus() ?? Language.GetTextValue(key + "RewardActive", Language.GetTextValue(key + Route));
        tooltips.Add(new TooltipLine(Mod, "RouteRewardStatus", status));
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<RouteMaterial>()
        .AddIngredient(UniqueMaterial).AddIngredient(Material,MaterialCount)
        .AddTile(ModContent.TileType<DaoSeveringAltarTile>())
        .AddCondition(new Condition(Language.GetText("Mods.XianXia.Routes." + Route + "Condition"),
            () => Active))
        .Register();
}
