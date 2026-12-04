using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Items.Fishing;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditFishingCrates(Action<bool,string> check)
    {
        var specs=new[] { ("SpiritVeinFishingCrate",0,"SpiritGel"),("GreenwoodFishingCrate",0,"GreenwoodRoot"),("FurnaceFishingCrate",0,"FurnaceSlagIron"),("StarAbyssFishingCrate",1,"StarAbyssMembrane"),("ThunderFishingCrate",1,"ThunderPatternFeather"),("SectFishingCrate",2,"SectTrialToken"),("HeavenFishingCrate",3,"HeavenTabletRubbing"),("MoonboneFishingCrate",4,"ColdMoonDust") };
        var mod=ModContent.GetInstance<global::XianXia.XianXia>();
        Player previous=Main.player[0]; int mode=Main.netMode,local=Main.myPlayer;
        bool hard=Main.hardMode,plant=NPC.downedPlantBoss,golem=NPC.downedGolemBoss,moon=NPC.downedMoonlord; var random=Main.rand;
        var existing=Main.item.Where(i => i.active).ToHashSet();
        try {
            Main.netMode=NetmodeID.SinglePlayer;Main.myPlayer=0;Main.rand=new Terraria.Utilities.UnifiedRandom(314);
            var actor=new Player { whoAmI=0,active=true,statLife=100 };actor.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8,100);Main.player[0]=actor;
            int stone=mod.Find<ModItem>("LowGradeSpiritStone").Type;
            foreach(var spec in specs) {
                int type=mod.Find<ModItem>(spec.Item1).Type,material=mod.Find<ModItem>(spec.Item3).Type;var original=new Item(type);
                check(ItemID.Sets.IsFishingCrate[type] && ItemID.Sets.IsFishingCrateHardmode[type]==(spec.Item2>0) && original.consumable,"native registered fishing crate has actual crate tier and consumable flags: "+spec.Item1);
                var tooltips = new System.Collections.Generic.List<TooltipLine>();
                original.ModItem.ModifyTooltips(tooltips);
                check(tooltips.Any(line => line.Name == "CrateContents" && line.Text.Contains(Lang.GetItemNameValue(stone))
                    && line.Text.Contains(Lang.GetItemNameValue(material)) && !line.Text.Contains("{0}")),
                    "native registered crate tooltip resolves the actual reward item names: " + spec.Item1);
                Item[] variants={ original,original.Clone(),ItemIO.Load(ItemIO.Save(original)) };
                for(int flags=0;flags<16;flags++) {
                    Main.hardMode=(flags&1)!=0;NPC.downedPlantBoss=(flags&2)!=0;NPC.downedGolemBoss=(flags&4)!=0;NPC.downedMoonlord=(flags&8)!=0;
                    bool expected=(spec.Item2==0||Main.hardMode)&&(spec.Item2<2||NPC.downedPlantBoss)&&(spec.Item2<3||NPC.downedGolemBoss)&&(spec.Item2<4||NPC.downedMoonlord);
                    check(variants.All(i => ItemLoader.CanRightClick(i)==expected),"native right-click gate rechecks current world progression for original clone and saved crate: "+spec.Item1+"/"+flags);
                }
                Main.hardMode=NPC.downedPlantBoss=NPC.downedGolemBoss=NPC.downedMoonlord=true;
                for(int sample=0;sample<8;sample++) {
                    actor.OpenFishingCrate(type);Item[] drops=Main.item.Where(i => i.active&&!existing.Contains(i)).ToArray();
                    int Count(int id)=>drops.Where(i => i.type==id).Sum(i => i.stack);
                    check(Count(stone) is >=4 and <=8,"native actual fishing crate opening yields advertised spirit stone range: "+spec.Item1);
                    check(Count(material) is >=2 and <=4,"native actual fishing crate opening yields independent expected biome material range: "+spec.Item1);
                    check(drops.Length==2&&drops.All(i => i.type==stone||i.type==material),"native actual fishing crate opening emits exactly two intended rewards without extra rare progression loot: "+spec.Item1);
                    foreach(var drop in drops)drop.active=false;
                }
            }
            AuditProtectedFishingCatches(check, actor);
        } finally {
            foreach(var item in Main.item.Where(i => i.active&&!existing.Contains(i)))item.active=false;
            Main.player[0]=previous;Main.netMode=mode;Main.myPlayer=local;Main.rand=random;Main.hardMode=hard;NPC.downedPlantBoss=plant;NPC.downedGolemBoss=golem;NPC.downedMoonlord=moon;
        }
        check(ReferenceEquals(Main.player[0],previous)&&Main.item.Where(i => i.active).ToHashSet().SetEquals(existing)&&Main.hardMode==hard&&NPC.downedPlantBoss==plant&&NPC.downedGolemBoss==golem&&NPC.downedMoonlord==moon,"native fishing crate audit restores player rewards randomness and world progression");
    }

    private static void AuditProtectedFishingCatches(Action<bool, string> check, Player actor)
    {
        int x = Main.maxTilesX / 2, y = 12;
        var original = new AuditTileSnapshot[8, 5];
        for (int dx = 0; dx < 8; dx++)
            for (int dy = 0; dy < 5; dy++)
                original[dx, dy] = AuditTileSnapshot.Capture(Main.tile[x + dx, y + dy]);
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.hardMode = false;
            actor.Center = new Vector2(x * 16, y * 16);
            ushort brick = (ushort)ModContent.TileType<SpiritVeinConstructedTile>();
            for (int dx = 0; dx < 8; dx++)
                for (int dy = 0; dy < 5; dy++)
                {
                    Tile tile = Main.tile[x + dx, y + dy];
                    tile.ClearEverything();
                    tile.TileType = brick;
                    tile.HasTile = true;
                }
            LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
            check(actor.InModBiome<ShallowSpiritVeinsBiome>(), "native constructed spirit veins qualify the isolated fishing actor");

            var hook = actor.GetModPlayer<CultivationFishingPlayer>();
            var attempt = new FishingAttempt { crate = true, rare = true };
            int modCrate = ModContent.ItemType<SpiritVeinFishingCrate>();
            int seed = Enumerable.Range(0, 100).First(i => new Terraria.Utilities.UnifiedRandom(i).NextBool());
            Main.rand = new Terraria.Utilities.UnifiedRandom(seed);
            foreach (int item in new[] { ItemID.Bass, ItemID.GoldenCrate, ItemID.GoldenCrateHard, modCrate, int.MaxValue })
                check(Catch(item) == item, "native crate attempt flags cannot replace a non-crate, golden crate or modded catch");
            check(Catch(ItemID.WoodenCrate) == modCrate, "native eligible vanilla crate is replaced on the winning roll without prior excluded rolls consuming RNG");

            int Catch(int item)
            {
                int npc = 0;
                AdvancedPopupRequest sonar = default;
                Vector2 position = default;
                hook.CatchFish(attempt, ref item, ref npc, ref sonar, ref position);
                return item;
            }
        }
        finally
        {
            for (int dx = 0; dx < 8; dx++)
                for (int dy = 0; dy < 5; dy++)
                    original[dx, dy].Restore(Main.tile[x + dx, y + dy]);
        }
    }
}
