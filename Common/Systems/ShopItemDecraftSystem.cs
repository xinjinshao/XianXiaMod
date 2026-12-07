using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.Weapons;

namespace XianXia.Common.Systems;

public class ShopItemDecraftSystem : ModSystem
{
    public override void PostAddRecipes()
    {
        // Shop-bought and crafted copies share an item type. Refunding any recipe
        // for these products would let the shop bypass the material sources.
        var protectedItems = new HashSet<int>
        {
            ModContent.ItemType<BrokenHeavenDecree>(),
            ModContent.ItemType<CloudpiercerFlyingSword>(),
            ModContent.ItemType<FormlessSwordWheel>(),
            ModContent.ItemType<GreenwoodArrayPlate>(),
            ModContent.ItemType<ThunderTalismanArrayPlate>(),
            ModContent.ItemType<BrokenHeavenCrownSeal>(),
            ModContent.ItemType<DaoSeveringRing>(),
            ModContent.ItemType<FurnaceHeartRing>(),
            ModContent.ItemType<LightningWardJade>(),
            ModContent.ItemType<NascentSoulJadeBox>(),
            ModContent.ItemType<QiGatheringPendant>(),
            ModContent.ItemType<SpiritwoodCharm>(),
            ModContent.ItemType<FoundationPill>(),
            ModContent.ItemType<QiCondensingPill>(),
            ModContent.ItemType<TribulationResistingPill>(),
        };

        for (int i = 0; i < Recipe.numRecipes; i++)
        {
            Recipe recipe = Main.recipe[i];
            if (protectedItems.Contains(recipe.createItem.type))
                recipe.DisableDecraft();
        }
    }
}
