using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using XianXia.Content.Items.Weapons;

namespace XianXia.Common.Systems;

public class ShopEquipmentDecraftSystem : ModSystem
{
    public override void PostAddRecipes()
    {
        // Shop-bought and crafted copies share an item type. Refunding any recipe
        // for these weapons would let the shop bypass the material sources.
        var protectedWeapons = new HashSet<int>
        {
            ModContent.ItemType<BrokenHeavenDecree>(),
            ModContent.ItemType<CloudpiercerFlyingSword>(),
            ModContent.ItemType<FormlessSwordWheel>(),
            ModContent.ItemType<GreenwoodArrayPlate>(),
            ModContent.ItemType<ThunderTalismanArrayPlate>(),
        };

        for (int i = 0; i < Recipe.numRecipes; i++)
        {
            Recipe recipe = Main.recipe[i];
            if (protectedWeapons.Contains(recipe.createItem.type))
                recipe.DisableDecraft();
        }
    }
}
