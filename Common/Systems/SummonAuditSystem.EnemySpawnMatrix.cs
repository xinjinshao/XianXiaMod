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
        int secondX = x + Main.buffScanAreaWidth * 2;
        var cells = new[] { x, secondX }.Select(origin =>
            Enumerable.Range(0, biomes.Max(biome => biome.Item3)).Select(index => {
                int tileX = origin + index % 20, tileY = y + index / 20;
                Tile tile = Main.tile[tileX, tileY];
                return (X: tileX, Y: tileY, tile.HasTile, tile.TileType);
            }).ToArray()).ToArray();
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord);
        var previousPlayers = (Main.player[0], Main.player[1]);
        int mode = Main.netMode, local = Main.myPlayer;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            var spawns = new NPCSpawnInfo[2];
            for (int slot = 0; slot < spawns.Length; slot++)
            {
                var actor = new Player { whoAmI = slot, active = true };
                actor.Center = new Vector2((cells[slot][0].X + 10) * 16, (y + 5) * 16);
                Main.player[slot] = actor;
                spawns[slot] = new NPCSpawnInfo { Player = actor };
            }

            for (int pair = 0; pair < biomes.Length; pair++)
            {
                for (int slot = 0; slot < spawns.Length; slot++)
                {
                    var (_, tileType, threshold) = biomes[(pair + slot) % biomes.Length];
                    var patch = cells[slot];
                    for (int index = 0; index < patch.Length; index++)
                    {
                        Tile tile = Main.tile[patch[index].X, patch[index].Y];
                        tile.HasTile = index < threshold;
                        tile.TileType = (ushort)tileType;
                    }
                    Player actor = spawns[slot].Player;
                    actor.GetModPlayer<ServerBiomePlayer>().ResetScan();
                    LoaderManager.Get<BiomeLoader>().UpdateBiomes(actor);
                }

                for (int flags = 0; flags < 16; flags++)
                {
                    Main.hardMode = (flags & 1) != 0;
                    NPC.downedPlantBoss = (flags & 2) != 0;
                    NPC.downedGolemBoss = (flags & 4) != 0;
                    NPC.downedMoonlord = (flags & 8) != 0;
                    foreach (var enemy in enemies)
                    {
                        int gateMask = (1 << EnemySpawnRules.RequiredTier(enemy.Name)) - 1;
                        for (int slot = 0; slot < spawns.Length; slot++)
                        {
                            string name = biomes[(pair + slot) % biomes.Length].Item1;
                            bool expected = EnemySpawnRules.BiomeName(enemy.Name) == name && (flags & gateMask) == gateMask;
                            float weight = enemy.SpawnChance(spawns[slot]);
                            check(expected ? float.IsFinite(weight) && weight > 0f : weight == 0f,
                                $"native ordinary spawn weight for player {slot}: {name}/{enemy.Name}/{flags}");
                        }
                    }
                }
            }
        }
        finally
        {
            foreach (var cell in cells.SelectMany(patch => patch))
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.HasTile = cell.HasTile;
                tile.TileType = cell.TileType;
            }
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = progress;
            (Main.player[0], Main.player[1]) = previousPlayers;
            Main.netMode = mode;
            Main.myPlayer = local;
        }
    }
}
