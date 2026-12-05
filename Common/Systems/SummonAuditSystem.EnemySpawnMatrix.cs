using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Biomes;
using XianXia.Content.Tiles.Construction;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditEnemySpawnMatrix(Action<bool, string> check)
    {
        var biomes = new[] {
            (nameof(ShallowSpiritVeinsBiome), ModContent.TileType<SpiritVeinConstructedTile>(), ShallowSpiritVeinsBiome.RequiredTiles),
            (nameof(GreenwoodHerbGardenBiome), ModContent.TileType<GreenwoodConstructedTile>(), GreenwoodHerbGardenBiome.RequiredTiles),
            (nameof(SunkenFurnaceVeinBiome), ModContent.TileType<FurnaceConstructedTile>(), SunkenFurnaceVeinBiome.RequiredTiles),
            (nameof(ThunderMarshCloudsBiome), ModContent.TileType<ThunderConstructedTile>(), ThunderMarshCloudsBiome.RequiredTiles),
            (nameof(StarAbyssRiftBiome), ModContent.TileType<StarAbyssConstructedTile>(), StarAbyssRiftBiome.RequiredTiles),
            (nameof(TenThousandSectsRuinsBiome), ModContent.TileType<SectRuinConstructedTile>(), TenThousandSectsRuinsBiome.RequiredTiles),
            (nameof(FallenHeavenPalaceBiome), ModContent.TileType<FallenHeavenConstructedTile>(), FallenHeavenPalaceBiome.RequiredTiles),
            (nameof(MoonboneAbyssBiome), ModContent.TileType<MoonboneConstructedTile>(), MoonboneAbyssBiome.RequiredTiles),
        };
        var mod = ModLoader.GetMod("XianXia");
        var enemies = mod.GetContent<ModNPC>().Where(enemy => EnemySpawnRules.RequiredTier(enemy.Name) >= 0).ToArray();
        check(enemies.Length == 17, "native spawn matrix covers all seventeen ordinary enemies");
        int x = Main.maxTilesX / 2 - 10, y = 20;
        var cells = Enumerable.Range(0, biomes.Max(biome => biome.Item3)).Select(index => {
            int tileX = x + index % 20, tileY = y + index / 20;
            Tile tile = Main.tile[tileX, tileY];
            return (X: tileX, Y: tileY, tile.HasTile, tile.TileType);
        }).ToArray();
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var previousPlayer = Main.player[0];
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var actor = new Player { whoAmI = 0, active = true };
            actor.Center = new Vector2((x + 10) * 16, (y + 5) * 16);
            Main.player[0] = actor;
            var spawn = new NPCSpawnInfo { Player = actor };
            foreach (var (name, tileType, threshold) in biomes)
            {
                for (int index = 0; index < cells.Length; index++)
                {
                    Tile tile = Main.tile[cells[index].X, cells[index].Y];
                    tile.HasTile = index < threshold;
                    tile.TileType = (ushort)tileType;
                }
                actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                for (int flags = 0; flags < 16; flags++)
                {
                    Main.hardMode = (flags & 1) != 0;
                    NPC.downedPlantBoss = (flags & 2) != 0;
                    NPC.downedGolemBoss = (flags & 4) != 0;
                    NPC.downedMoonlord = (flags & 8) != 0;
                    foreach (var enemy in enemies)
                    {
                        int gateMask = (1 << EnemySpawnRules.RequiredTier(enemy.Name)) - 1;
                        bool expected = EnemySpawnRules.BiomeName(enemy.Name) == name && (flags & gateMask) == gateMask;
                        float weight = enemy.SpawnChance(spawn);
                        check(expected ? float.IsFinite(weight) && weight > 0f : weight == 0f,
                            $"native biome and world flags gate ordinary spawn weight: {name}/{enemy.Name}/{flags}");
                    }
                }
            }
        }
        finally
        {
            foreach (var cell in cells)
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.HasTile = cell.HasTile;
                tile.TileType = cell.TileType;
            }
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
            Main.player[0] = previousPlayer;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
}
