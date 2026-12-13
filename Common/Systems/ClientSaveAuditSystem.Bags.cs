using System.Linq;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Items;
using XianXia.Content.NPCs.Bosses;

namespace XianXia.Common.Systems;

public sealed partial class ClientSaveAuditSystem
{
    private int bagFrame;
    private int killFrame;
    private int wormFrame;
    private NPC wormHead;
    private int retreatFrame;

    private bool CheckWormRetreat(Player player)
    {
        int trial = retreatFrame / 48, frame = retreatFrame++ % 48;
        string name = trial == 0 ? "SpiritVeinWyrm" : "ThunderMarshJiao";
        string progress = trial == 0 ? "spirit_vein_wyrm" : "thunder_marsh_jiao";
        int head = Mod.Find<ModNPC>(name).Type;
        int body = Mod.Find<ModNPC>(name + "Body").Type;
        int tail = Mod.Find<ModNPC>(name + "Tail").Type;
        int bag = Mod.Find<ModItem>(name + "Bag").Type;
        string label = $"{name} retreat frame={frame}";
        if (frame == 0)
        {
            DownedBossSystem.DownedBosses.Remove(progress);
            if (trial == 0) DownedBossSystem.DownedSpiritVeinWyrm = false;
            int slot = NPC.NewNPC(player.GetSource_Misc("WormRetreatAudit"), (int)player.Center.X + 240,
                (int)player.Center.Y, head, Target: player.whoAmI);
            if (slot >= Main.maxNPCs) return BagFailure(label + " spawn");
            wormHead = Main.npc[slot];
            return false;
        }
        if (DownedBossSystem.DownedBosses.Contains(progress) || (trial == 0 && DownedBossSystem.DownedSpiritVeinWyrm)
            || Main.item.Any(item => item.active && item.type == bag) || player.HasItem(bag))
            return BagFailure(label + " unexpected kill credit or bag");

        var segments = Main.npc.Where(n => n.active && (n.type == body || n.type == tail)).ToArray();
        bool alive = wormHead.active && wormHead.type == head;
        if (frame <= 6 && (!alive || segments.Length != (trial == 0 ? 8 : 14)))
            return BagFailure(label + " chain lost before re-engagement");
        if (frame is 1 or 5 or 6)
        {
            if (!BossTargeting.HasLivingTarget(wormHead)
                || segments.Any(n => n.target != player.whoAmI || n.damage != wormHead.damage))
                return BagFailure(label + " target not restored");
        }
        else if (segments.Any(n => n.damage != 0 || n.target != Main.maxPlayers))
            return BagFailure(label + " unsafe segment");

        // Translate the whole chain together to preserve geometry and leave the player on safe ground.
        if (frame is 1 or 4 or 6)
        {
            float offset = (frame == 4 ? -1 : 1) * (BossTargeting.MaximumDistance + 600f);
            wormHead.position.X += offset;
            foreach (var segment in segments) segment.position.X += offset;
        }
        if (frame >= 40 && (alive || segments.Length != 0))
            return BagFailure($"{label} head={alive}, timeLeft={wormHead.timeLeft}, segments={segments.Length}");
        if (frame != 47 || trial == 0) return false;
        wormHead = null;
        Mod.Logger.Info("XianXia worm retreat and reacquisition passed both chains");
        return true;
    }

    private bool CheckWormDeaths(Player player)
    {
        // Let normal NPC updates construct and retire the entire chain. Keep
        // these four drops separate from the subsequent direct-head cases.
        int trial = wormFrame / 8, frame = wormFrame++ % 8;
        string name = trial < 2 ? "SpiritVeinWyrm" : "ThunderMarshJiao";
        int bodies = trial < 2 ? 7 : 13;
        bool tailHit = trial % 2 == 1;
        int head = Mod.Find<ModNPC>(name).Type;
        int body = Mod.Find<ModNPC>(name + "Body").Type;
        int tail = Mod.Find<ModNPC>(name + "Tail").Type;
        int bag = Mod.Find<ModItem>(name + "Bag").Type;
        string label = $"{name} tail={tailHit} frame={frame}";
        if (frame == 0)
        {
            if (Main.npc.Any(n => n.active && (n.type == head || n.type == body || n.type == tail))
                || Main.item.Any(item => item.active && item.type == bag) || player.HasItem(bag))
                return BagFailure(label + " occupied fixture");
            int slot = NPC.NewNPC(player.GetSource_Misc("ClientWormAudit"), (int)player.Center.X + 240,
                (int)player.Center.Y, head, Target: player.whoAmI);
            if (slot >= Main.maxNPCs) return BagFailure(label + " spawn");
            wormHead = Main.npc[slot];
            return false;
        }
        var segments = Main.npc.Where(n => n.active && (n.type == body || n.type == tail))
            .OrderBy(n => n.ai[2]).ToArray();
        if (frame <= 2)
        {
            if (!wormHead.active || segments.Length != bodies + 1 || segments[^1].type != tail
                || segments.Take(bodies).Any(n => n.type != body)
                || segments.Where((n, i) => n.ai[2] != i + 1 || n.target != wormHead.target
                    || !SegmentedWormAI.HasValidLinks(n, out NPC owner)
                    || owner != wormHead).Any())
                return BagFailure(label + $" chain size={segments.Length}");
            if (frame == 1 && !CheckPiercingHit(player, segments, label)) return false;
            NPC target = tailHit ? segments[^1] : segments[bodies / 2];
            int life = wormHead.life;
            player.ApplyDamageToNPC(target, frame == 1 ? 100 : life + 1000, 0f, 1, false, DamageClass.Generic);
            if (frame == 1)
            {
                if (!wormHead.active || wormHead.life >= life || life - wormHead.life > 100)
                    return BagFailure(label + $" shared damage={life - wormHead.life}");
                return false;
            }
        }
        if (wormHead.active || (frame > 2 && segments.Length != 0))
            return BagFailure(label + $" remaining={segments.Length}");
        var drops = Main.item.Where(item => item.active && item.type == bag).ToArray();
        if (drops.Length != 1 || drops[0].stack != 1 || player.HasItem(bag))
            return BagFailure(label + $" drops={drops.Length}");
        if (frame != 7) return false;
        drops[0].TurnToAir();
        wormHead = null;
        if (trial != 3) return false;
        Mod.Logger.Info("XianXia worm body and tail kills passed four chains");
        return true;
    }
    private bool restoredWyrm;

    private bool CheckPiercingHit(Player player, NPC[] segments, string label)
    {
        int slot = Projectile.NewProjectile(player.GetSource_Misc("WormPiercingAudit"), wormHead.Center,
            Microsoft.Xna.Framework.Vector2.Zero, ProjectileID.WoodenArrowFriendly, 100, 0f, player.whoAmI);
        if (slot >= Main.maxProjectiles) return BagFailure(label + " projectile spawn");
        Projectile shot = Main.projectile[slot];
        try
        {
            shot.width = shot.height = 160;
            shot.Center = wormHead.Center;
            shot.tileCollide = false;
            shot.penetrate = shot.maxPenetrate = 20;
            shot.usesLocalNPCImmunity = true;
            shot.localNPCHitCooldown = 10;
            shot.CritChance = 0;
            int overlap = segments.Count(n => n.Hitbox.Intersects(shot.Hitbox));
            int before = wormHead.life;
            shot.Damage();
            int loss = before - wormHead.life;
            int hits = segments.Count(n => shot.localNPCImmunity[n.whoAmI] != 0)
                + (shot.localNPCImmunity[wormHead.whoAmI] != 0 ? 1 : 0);
            if (overlap < 2 || hits != 1 || loss is <= 0 or > 130)
                return BagFailure($"{label} overlap={overlap}, hits={hits}, loss={loss}");
            Mod.Logger.Info($"Worm piercing {label} overlap={overlap}, hits={hits}, loss={loss}");
            return true;
        }
        finally { shot.active = false; }
    }

    private bool CheckBossKills(Player player)
    {
        var sources = SummonAuditSystem.BagSources;
        if (killFrame++ == 0)
        {
            if (!Main.expertMode || player.dead || sources.Length != 12)
                return BagFailure("expected a live expert world fixture");
            savedInventory = player.inventory.Take(50).ToArray();
            for (int i = 0; i < 50; i++) player.inventory[i] = new Item();
            foreach (var source in sources)
            {
                int bag = Mod.Find<ModItem>(source.Boss + "Bag").Type;
                int material = Mod.Find<ModItem>(source.Material).Type;
                var existing = Main.item.Where(item => item.active).ToHashSet();
                int slot = NPC.NewNPC(player.GetSource_Misc("ClientBagAudit"), (int)player.Center.X,
                    (int)player.Center.Y, Mod.Find<ModNPC>(source.Boss).Type);
                if (slot >= Main.maxNPCs) return BagFailure(source.Boss + " spawn");
                NPC npc = Main.npc[slot];
                npc.target = player.whoAmI;
                DownedBossSystem.DownedBosses.Remove(source.Progress);
                if (source.Boss == "SpiritVeinWyrm") DownedBossSystem.DownedSpiritVeinWyrm = false;
                int life = npc.life;
                player.ApplyDamageToNPC(npc, 100, 0f, 1, false, DamageClass.Generic);
                if (!npc.active || npc.life >= life || !npc.playerInteraction[player.whoAmI])
                    return BagFailure(source.Boss + " participation");
                npc.StrikeNPC(new NPC.HitInfo { Damage = npc.life + 100, HitDirection = 1 }, noPlayerInteraction: true);
                var drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                if (npc.active || !DownedBossSystem.DownedBosses.Contains(source.Progress)
                    || drops.Where(item => item.type == bag).Sum(item => item.stack) != 1
                    || drops.Any(item => item.type == material))
                    return BagFailure($"{source.Boss} death or drops: {string.Join(",", drops.Select(item => item.type))}");
            }
            return false;
        }

        foreach (var source in sources)
        {
            int bag = Mod.Find<ModItem>(source.Boss + "Bag").Type;
            int held = player.inventory.Take(50).Where(item => item.type == bag).Sum(item => item.stack);
            int ground = Main.item.Where(item => item.active && item.type == bag).Sum(item => item.stack);
            if (held + ground != 1 || killFrame > 180)
                return BagFailure($"{source.Boss} bag held={held}, ground={ground}");
            if (held == 0)
            {
                if (killFrame % 20 == 0) player.Center = Main.item.First(item => item.active && item.type == bag).Center;
                return false;
            }
        }
        Mod.Logger.Info("XianXia 12 expert boss kills and bag pickups passed");
        return true;
    }

    private bool CheckBagRewards(Player player)
    {
        var specs = SummonAuditSystem.BagExpectations;
        int Find(string name) => Mod.Find<ModItem>(name).Type;
        if (bagFrame++ == 0)
        {
            if (Mod.GetContent<CultivationBossBag>().Count() != specs.Length || specs.Length != 12)
                return BagFailure("registration count");
            // Retain each earned bag and add one copy to test same-frame repeat clicks.
            var earned = specs.Select(spec => player.inventory.Take(50).Single(item =>
                item.type == Find(spec.Boss + "Bag") && item.stack == 1)).ToArray();
            var textures = new HashSet<Texture2D>();
            var iconPixels = new Color[32 * 32];
            foreach (Item bag in earned)
                if (!CheckRewardIcon(bag, "TreasureBags", textures, iconPixels))
                    return BagFailure(bag.ModItem.Name + " icon");
            for (int i = 0; i < 50; i++)
                player.inventory[i] = new Item(ItemID.StoneBlock, Item.CommonMaxStack);
            bool right = Main.mouseRight, release = Main.mouseRightRelease;
            int split = Main.stackSplit;
            Item cursor = Main.mouseItem;
            try
            {
                Main.mouseItem = new Item();
                for (int i = 0; i < specs.Length; i++)
                {
                    var spec = specs[i];
                    int bag = Find(spec.Boss + "Bag");
                    player.inventory[i] = earned[i];
                    player.inventory[i].stack++;
                    var existing = Main.item.Where(item => item.active).ToHashSet();
                    Main.mouseRight = Main.mouseRightRelease = true;
                    Main.stackSplit = 0;
                    ItemSlot.RightClick(player.inventory, ItemSlot.Context.InventoryItem, i);
                    ItemSlot.RightClick(player.inventory, ItemSlot.Context.InventoryItem, i);
                    var drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
                    int Count(string name) => drops.Where(item => item.type == Find(name)).Sum(item => item.stack);
                    if (player.inventory[i].type != bag || player.inventory[i].stack != 1
                        || Count(spec.Expert) != 1 || Count(spec.Primary) < spec.Min || Count(spec.Primary) > spec.Max
                        || Count(spec.Secondary) < spec.SecondMin || Count(spec.Secondary) > spec.SecondMax
                        || (spec.Boss == "SpiritVeinWyrm" && (Count("LowGradeSpiritCore") != 1 || Count("SpiritVeinScale") is < 12 or > 18))
                        || (spec.Boss == "OldHeavenDaoCore" && (Count("RouteMaterial") != 1 || Count("SilentTabletDecoration") != 1)))
                        return BagFailure(spec.Boss + " consumption or loot");
                    int expertType = Find(spec.Expert);
                    Item expert = drops.Single(drop => drop.type == expertType);
                    if (!CheckRewardIcon(expert, "ExpertRewards", textures, iconPixels))
                        return BagFailure(spec.Expert + " icon");
                }
            }
            finally
            {
                Main.mouseRight = right;
                Main.mouseRightRelease = release;
                Main.stackSplit = split;
                Main.mouseItem = cursor;
            }
            return false;
        }

        int collected = 0;
        foreach (var spec in specs)
        {
            int expert = Find(spec.Expert);
            int held = player.inventory.Take(50).Where(item => item.type == expert).Sum(item => item.stack);
            int ground = Main.item.Where(item => item.active && item.type == expert).Sum(item => item.stack);
            if (held + ground != 1 || (bagFrame <= 6 && held != 0))
                return BagFailure($"{spec.Boss} held={held}, ground={ground}");
            collected += held;
        }
        if (bagFrame == 6)
        {
            // Clear all test slots including unopened bags. Random bonus drops
            // can otherwise consume the last space before all accessories arrive.
            for (int i = 0; i < 50; i++) player.inventory[i] = new Item();
        }
        if (bagFrame >= 30 && bagFrame % 15 == 0 && collected < specs.Length)
        {
            var experts = specs.Select(spec => Find(spec.Expert)).ToHashSet();
            Item pending = Main.item.First(item => item.active && experts.Contains(item.type));
            int free = player.inventory.Take(50).Count(item => item.IsAir);
            Mod.Logger.Info($"Bag pickup pending {pending.type}, distance={player.Distance(pending.Center)}, free={free}");
            if (free == 0)
            {
                for (int i = 0; i < 50; i++)
                    if (!experts.Contains(player.inventory[i].type)) player.inventory[i] = new Item();
            }
            // Follow scattered drops without changing their position or pickup timers.
            player.Center = pending.Center;
        }
        if (bagFrame < 60 || (collected < specs.Length && bagFrame < 240)) return false;
        if (collected != specs.Length) return BagFailure($"collected {collected}");
        savedInventory.CopyTo(player.inventory, 0);
        savedInventory = null;
        Mod.Logger.Info("XianXia 12 bag rewards passed full inventory and pickup");
        return true;
    }

    private static bool CheckRewardIcon(Item item, string folder, HashSet<Texture2D> textures, Color[] pixels)
    {
        Main.instance.LoadItem(item.type);
        Texture2D icon = TextureAssets.Item[item.type].Value;
        string path = $"XianXia/Content/Items/{folder}/{item.ModItem.Name}";
        if (icon.Width != 32 || icon.Height != 32 || !textures.Add(icon)
            || !ReferenceEquals(icon, ModContent.Request<Texture2D>(path).Value)) return false;
        icon.GetData(pixels);
        return pixels.Any(pixel => pixel.A > 0) && pixels.Any(pixel => pixel.A == 0);
    }

    private bool BagFailure(string detail)
    {
        phase = null;
        Mod.Logger.Error($"Bag probe frame {bagFrame}: {detail}");
        return false;
    }
}
