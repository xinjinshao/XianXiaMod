using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditSpiritSummonFeedback(Action<bool, string> check)
    {
        var previous = Main.player[0];
        var previousSecond = Main.player[1];
        var connection = Netplay.Connection;
        var output = new AuditOutputSocket(true);
        int mode = Main.netMode, local = Main.myPlayer;
        bool hard = Main.hardMode, plant = NPC.downedPlantBoss, golem = NPC.downedGolemBoss, moon = NPC.downedMoonlord;
        var shots = (Projectile[])Main.projectile.Clone();
        try {
            Netplay.Connection = new RemoteServer { Socket = output };
            string archivedTooltip = Terraria.Localization.Language.GetTextValue("Mods.XianXia.Items.ArchivedImmortalSoulContract.Tooltip");
            bool chinese = Terraria.Localization.Language.ActiveCulture.Name == "zh-Hans";
            check(chinese
                ? archivedTooltip.Contains("2 个空闲仆从位") && archivedTooltip.Contains("另一份仙魂契放入功能饰品栏")
                : archivedTooltip.Contains("2 free minion slots") && archivedTooltip.Contains("second copy in a functional accessory slot"),
                "native archived contract tooltip explains its two-slot prerequisite and equipment option");
            foreach (int type in new[] { ModContent.ItemType<SmallArtifactPendant>(), ModContent.ItemType<FurnaceAshSpiritContract>(),
                ModContent.ItemType<StarAbyssLarvaContract>(), ModContent.ItemType<NascentSoulCloneTalisman>(),
                ModContent.ItemType<CelestialPuppetToken>(), ModContent.ItemType<ArchivedImmortalSoulContract>() })
            foreach (int clientMode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient })
            foreach (int scenario in Enumerable.Range(0, 20)) {
                Main.netMode = clientMode; Main.myPlayer = 0;
                Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
                for (int i = 0; i < Main.maxProjectiles; i++) Main.projectile[i] = new Projectile { whoAmI = i };
                var actor = new Player { whoAmI = 0, active = true, maxMinions = 2, statMana = 100 }; Main.player[0] = actor;
                var item = new Item(type); string expected = "";
                switch (scenario) {
                    case 16: actor.ghost = true; expected = "Unavailable"; break;
                    case 1: actor.dead = true; expected = "Unavailable"; break;
                    case 2: actor.active = false; expected = "Unavailable"; break;
                    case 3: actor.noItems = true; expected = "Unavailable"; break;
                    case 4: actor.frozen = true; expected = "Unavailable"; break;
                    case 5: actor.slotsMinions = 2; expected = "SlotsFull"; break;
                    case 6: Main.projectile[0].active = true; Main.projectile[0].owner = 0; Main.projectile[0].type = item.shoot; expected = "AlreadySummoned"; break;
                    case 7: foreach (var shot in Main.projectile.Take(Main.maxProjectiles)) { shot.active = true; shot.owner = -1; shot.type = 0; } expected = "ProjectilesFull"; break;
                    case 8: Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
                        if (type != ModContent.ItemType<SmallArtifactPendant>() && type != ModContent.ItemType<FurnaceAshSpiritContract>()) expected = "RequiresHardmode";
                        break;
                    case 9: actor.statMana = actor.GetManaCost(item) - 1; break;
                    case 10: actor.manaCost = 0.5f; actor.statMana = actor.GetManaCost(item); break;
                    case 11:
                    case 12:
                        actor.slotsMinions = actor.maxMinions;
                        Main.projectile[0].active = true;
                        Main.projectile[0].owner = scenario == 11 ? actor.whoAmI : 1;
                        Main.projectile[0].type = item.shoot;
                        expected = scenario == 11 ? "AlreadySummoned" : "SlotsFull";
                        break;
                    case 13: actor.slotsMinions = 1.5f; expected = "SlotsFull"; break;
                    case 14: actor.slotsMinions = 3f; expected = "SlotsFull"; break;
                    case 18:
                        Main.projectile[0].active = Main.projectile[0].minion = true;
                        Main.projectile[0].owner = actor.whoAmI;
                        Main.projectile[0].minionSlots = 2f;
                        expected = "SlotsFull";
                        break;
                    case 19:
                        actor.maxMinions = 1;
                        if (item.ModItem is ArchivedImmortalSoulContract) expected = "SlotsFull";
                        break;
                    case 15:
                        NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = false;
                        expected = item.ModItem switch
                        {
                            NascentSoulCloneTalisman => "RequiresPlantera",
                            CelestialPuppetToken => "RequiresGolem",
                            ArchivedImmortalSoulContract => "RequiresMoonLord",
                            _ => ""
                        };
                        break;
                }
                int manaBefore = actor.statMana;
                var before = actor.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>().CaptureSnapshot();
                check(item.ModItem.CanUseItem(actor) == (expected.Length == 0),
                    "native six-spirit item eligibility follows shared actual requirements: " + item.ModItem.Name + "/" + clientMode + "/" + scenario);
                var tips = new System.Collections.Generic.List<TooltipLine>(); item.ModItem.ModifyTooltips(tips);
                string key = "Mods.XianXia.SpiritSummon." + (expected.Length == 0 ? (scenario == 9 ? "ManaShortage" : "Ready") : expected);
                float slots = type == ModContent.ItemType<ArchivedImmortalSoulContract>() ? 2f : 1f;
                int manaCost = actor.GetManaCost(item);
                string text = expected switch
                {
                    "SlotsFull" => Terraria.Localization.Language.GetTextValue(key, slots, scenario switch { 13 => 0.5f, 19 => 1f, _ => 0f }),
                    "" when scenario == 9 => Terraria.Localization.Language.GetTextValue(key, manaBefore, manaCost),
                    "" => Terraria.Localization.Language.GetTextValue(key, manaCost, slots),
                    _ => Terraria.Localization.Language.GetTextValue(key)
                };
                check(text != key && tips.Single(tip => tip.Name == "SpiritSummonRequirement").Text == text,
                    "native six-spirit tooltip resolves actual local eligibility reason");
                if (expected.Length == 0 && scenario == 10)
                    check(text != Terraria.Localization.Language.GetTextValue(key, item.mana, slots)
                        && text != Terraria.Localization.Language.GetTextValue(key, manaCost, slots + 1f),
                        "native ready tooltip shows effective mana cost and this spirit's actual slot requirement");
                check(actor.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>().CaptureSnapshot().Equals(before)
                    && actor.statMana == manaBefore && item.stack == 1, "native spirit eligibility preview does not spend mana, items or cultivation resources");
                if (scenario == 9)
                    check(!actor.CheckMana(item, pay: true, blockQuickMana: true) && actor.statMana == manaBefore
                        && !Main.projectile.Take(Main.maxProjectiles).Any(shot => shot.active),
                        "native engine mana check rejects a summon with insufficient mana without a partial charge");
                if (scenario == 17)
                {
                    actor.Center = new Vector2(Main.maxTilesX * 8, 480);
                    actor.inventory[0] = item;
                    var source = new EntitySource_ItemUse_WithAmmo(actor, item, 0);
                    item.ModItem.Shoot(actor, source, actor.Center, Vector2.Zero, item.shoot, item.damage, item.knockBack);
                    Projectile shot = Main.projectile.Take(Main.maxProjectiles).Single(p => p.active && p.owner == actor.whoAmI && p.type == item.shoot);
                    var companion = (SmallArtifactSpirit)shot.ModProjectile;
                    int index = actor.FindBuffIndex(item.buffType);
                    actor.ownedProjectileCounts[item.shoot] = 1;
                    check(index >= 0 && companion.CanAct, "native live companion precedes ghost transition");
                    actor.ghost = true;
                    check(!companion.CanAct && companion.CanHitNPC(new NPC()) == false,
                        "native ghost blocks companion activity before buff removal");
                    companion.AI();
                    check(!shot.friendly && !shot.active,
                        "native ghost companion is removed in single player and on the owning client");
                    BuffLoader.GetBuff(item.buffType).Update(actor, ref index);
                    check(!actor.HasBuff(item.buffType) && !item.ModItem.CanUseItem(actor),
                        "native ghost loses companion buff despite stale owned count and cannot resummon");
                }
                if (scenario == 10 && clientMode == NetmodeID.SinglePlayer)
                {
                    actor.Center = new Vector2(Main.maxTilesX * 8, 480);
                    actor.inventory[0] = item;
                    check(actor.CheckMana(item, pay: true, blockQuickMana: true) && actor.statMana == 0,
                        "native engine charges precisely the adjusted summon cost");
                    var source = new EntitySource_ItemUse_WithAmmo(actor, item, 0);
                    bool spawnDefault = item.ModItem.Shoot(actor, source, actor.Center, Vector2.Zero, item.shoot, item.damage, item.knockBack);
                    var spawned = Main.projectile.Take(Main.maxProjectiles).Where(shot => shot.active).ToArray();
                    check(!spawnDefault && spawned.Length == 1 && spawned[0].type == item.shoot
                        && spawned[0].owner == actor.whoAmI && actor.HasBuff(item.buffType) && item.stack == 1,
                        "native paid summon creates one owned spirit and its matching buff without consuming the contract");
                    actor.statMana = manaBefore;
                    check(!item.ModItem.CanUseItem(actor) && actor.statMana == manaBefore,
                        "native duplicate companion is rejected before another mana charge");

                    var second = new Player { whoAmI = 1, active = true, maxMinions = 2, Center = actor.Center + new Vector2(48, 0) };
                    var secondItem = new Item(type);
                    second.inventory[0] = secondItem;
                    second.statMana = second.GetManaCost(secondItem);
                    Main.player[1] = second;
                    Main.myPlayer = 1;
                    check(secondItem.ModItem.CanUseItem(second) && second.CheckMana(secondItem, pay: true, blockQuickMana: true),
                        "native same-type summon limit is independent for each owner");
                    var secondSource = new EntitySource_ItemUse_WithAmmo(second, secondItem, 0);
                    secondItem.ModItem.Shoot(second, secondSource, second.Center, Vector2.Zero, secondItem.shoot, secondItem.damage, secondItem.knockBack);
                    var secondShot = Main.projectile.Take(Main.maxProjectiles).Single(shot => shot.active && shot.owner == second.whoAmI);
                    var secondSpirit = (SmallArtifactSpirit)secondShot.ModProjectile;
                    check(secondShot.type == item.shoot && secondSpirit.CanAct && second.HasBuff(secondItem.buffType),
                        "native second owner has an independent companion and matching buff");
                    Main.myPlayer = 0;

                    var spirit = (SmallArtifactSpirit)spawned[0].ModProjectile;
                    check(spirit.CanAct, "native summoned companion can act while its matching buff is active");
                    ModBuff buff = BuffLoader.GetBuff(item.buffType);
                    int actorBuffIndex = actor.FindBuffIndex(item.buffType);
                    int secondBuffIndex = second.FindBuffIndex(secondItem.buffType);
                    actor.ownedProjectileCounts[item.shoot] = 1;
                    second.ownedProjectileCounts[secondItem.shoot] = 1;
                    buff.Update(actor, ref actorBuffIndex);
                    buff.Update(second, ref secondBuffIndex);
                    spirit.AI();
                    secondSpirit.AI();
                    check(actor.buffTime[actorBuffIndex] == 18000 && second.buffTime[secondBuffIndex] == 18000
                        && spawned[0].timeLeft == 2 && secondShot.timeLeft == 2,
                        "native summon buffs refresh dedicated owners and both projectiles renew their lifetime");

                    Projectile firstShot = spawned[0];
                    Vector2 firstHome = firstShot.Center;
                    Vector2 secondHome = secondShot.Center;
                    Vector2 exactBoundary = actor.Center + new Vector2(1600, 0);
                    firstShot.Center = exactBoundary;
                    spirit.AI();
                    check(firstShot.Center == exactBoundary && firstShot.active,
                        "native spirit remains in place at exactly the owner recall radius");

                    Vector2 outsideBoundary = exactBoundary + Vector2.UnitX;
                    firstShot.Center = outsideBoundary;
                    Main.myPlayer = second.whoAmI;
                    spirit.AI();
                    check(firstShot.Center == outsideBoundary && firstShot.active,
                        "native nonowner AI cannot teleport another player's spirit beyond recall range");

                    Main.myPlayer = actor.whoAmI;
                    firstShot.netUpdate = false;
                    spirit.AI();
                    Vector2 returnPoint = actor.Center + new Vector2(-40 * actor.direction, -48);
                    check(firstShot.Center == returnPoint && firstShot.netUpdate && spirit.CanAct
                        && secondShot.Center == secondHome && secondSpirit.CanAct,
                        "native owner recall one pixel beyond the boundary synchronizes only its own spirit");
                    firstShot.Center = firstHome;
                    actor.ClearBuff(item.buffType);
                    check(!spirit.CanAct, "native canceling the buff stops companion actions before the next AI update");
                    int lifetimeBeforeDismissal = spawned[0].timeLeft;
                    foreach (var (authority, viewer) in new[] { (NetmodeID.MultiplayerClient, 1), (NetmodeID.Server, Main.maxPlayers) })
                    {
                        Main.netMode = authority;
                        Main.myPlayer = viewer;
                        spirit.AI();
                        check(spawned[0].active && !spawned[0].friendly && !spirit.CanAct
                            && spawned[0].timeLeft == lifetimeBeforeDismissal
                            && secondShot.active && secondSpirit.CanAct,
                            "native observer and server keep the dismissed spirit harmless while awaiting engine removal");
                    }
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = 0;
                    output.Sent.Clear();
                    spirit.AI();
                    check(!spawned[0].active && !actor.HasBuff(item.buffType) && item.ModItem.CanUseItem(actor),
                        "native owner client removes the dismissed companion and allows summoning the same type again");
                    check(output.Sent.Count(bytes => bytes.Length > 2 && bytes[2] == MessageID.KillProjectile) == 1,
                        "native owner client sends one destroy packet when dismissing the companion");
                    check(secondShot.active && secondSpirit.CanAct && second.HasBuff(secondItem.buffType)
                        && second.statMana == 0 && !secondItem.ModItem.CanUseItem(second),
                        "native dismissal changes only the requesting owner and leaves the second owner's limit intact");

                    actor.ownedProjectileCounts[item.shoot] = 0;
                    actor.AddBuff(item.buffType, 2);
                    int staleBuffIndex = actor.FindBuffIndex(item.buffType);
                    int originalBuffIndex = staleBuffIndex;
                    buff.Update(actor, ref staleBuffIndex);
                    check(!actor.HasBuff(item.buffType) && staleBuffIndex == originalBuffIndex - 1
                        && second.HasBuff(secondItem.buffType) && secondShot.active,
                        "native orphaned spirit buff removes itself only for the owner without a projectile");

                    check(actor.CheckMana(item, pay: true, blockQuickMana: true) && actor.statMana == 0,
                        "native replacement summon pays the adjusted mana cost once");
                    item.ModItem.Shoot(actor, source, actor.Center, Vector2.Zero, item.shoot, item.damage, item.knockBack);
                    check(Main.projectile.Take(Main.maxProjectiles).Count(shot => shot.active && shot.owner == actor.whoAmI
                        && shot.type == item.shoot) == 1 && actor.HasBuff(item.buffType) && item.stack == 1
                        && secondShot.active && secondSpirit.CanAct && secondItem.stack == 1,
                        "native replacement restores one owned companion and its buff");

                    Projectile replacement = Main.projectile.Take(Main.maxProjectiles)
                        .Single(shot => shot.active && shot.owner == actor.whoAmI && shot.type == item.shoot);
                    Main.netMode = NetmodeID.MultiplayerClient;
                    output.Sent.Clear();
                    int identity = replacement.identity;
                    NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, replacement.whoAmI);
                    NetMessage.SendData(MessageID.PlayerBuffs, -1, -1, null, actor.whoAmI);
                    NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, identity, replacement.owner);
                    byte[] spawnPayload = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == MessageID.SyncProjectile)[2..];
                    byte[] buffPayload = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == MessageID.PlayerBuffs)[2..];
                    byte[] killPayload = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == MessageID.KillProjectile)[2..];
                    byte[] dashPayload = null;
                    byte[] recallPayload = null;
                    Vector2 recallCenter = actor.Center + new Vector2(-40 * actor.direction, -48);
                    if (replacement.ModProjectile is CelestialPuppetSpirit puppet)
                    {
                        replacement.Center = actor.Center + new Vector2(1601, 0);
                        replacement.ai[1] = 10;
                        output.Sent.Clear();
                        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, replacement.whoAmI);
                        dashPayload = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == MessageID.SyncProjectile)[2..];
                        replacement.netUpdate = false;
                        puppet.AI();
                        check(replacement.Center == recallCenter && replacement.netUpdate && replacement.ai[1] == 0,
                            "native owner recall requests synchronization with the dash cleared");
                        output.Sent.Clear();
                        NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, replacement.whoAmI);
                        recallPayload = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == MessageID.SyncProjectile)[2..];
                    }
                    Main.netMode = NetmodeID.SinglePlayer;
                    actor.ClearBuff(item.buffType);
                    Main.netMode = NetmodeID.MultiplayerClient;
                    output.Sent.Clear();
                    NetMessage.SendData(MessageID.PlayerBuffs, -1, -1, null, actor.whoAmI);
                    byte[] clearBuffPayload = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == MessageID.PlayerBuffs)[2..];
                    replacement.active = false;
                    Main.myPlayer = second.whoAmI;
                    int Decode(byte[] payload)
                    {
                        using var reader = new BinaryReader(new MemoryStream(payload));
                        var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
                        buffer.GetData(0, payload.Length, out int kind);
                        return kind;
                    }

                    for (int replay = 0; replay < 2; replay++)
                    {
                        check(Decode(spawnPayload) == MessageID.SyncProjectile, "native observer decodes the companion creation packet");
                        var received = Main.projectile.Take(Main.maxProjectiles)
                            .Where(shot => shot.active && shot.owner == actor.whoAmI && shot.type == item.shoot).ToArray();
                        check(received.Length == 1 && received[0].identity == identity && secondShot.active && secondSpirit.CanAct,
                            "native companion creation replay preserves one projectile identity without replacing the other owner");
                        replacement = received[0];
                    }
                    var receivedSpirit = (SmallArtifactSpirit)replacement.ModProjectile;
                    receivedSpirit.AI();
                    check(replacement.active && !receivedSpirit.CanAct && !replacement.friendly && !actor.HasBuff(item.buffType),
                        "native creation before buff sync leaves the observer companion harmless");
                    check(Decode(buffPayload) == MessageID.PlayerBuffs && actor.HasBuff(item.buffType)
                        && receivedSpirit.CanAct && second.HasBuff(secondItem.buffType),
                        "native delayed buff sync activates the existing companion without replacing it");
                    if (dashPayload != null)
                    {
                        check(Decode(dashPayload) == MessageID.SyncProjectile && replacement.ai[1] == 10
                            && receivedSpirit.CanDamage() == null,
                            "native observer accepts a dash update for the existing puppet");
                        check(Decode(recallPayload) == MessageID.SyncProjectile && replacement.Center == recallCenter
                            && replacement.identity == identity && replacement.ai[1] == 0
                            && receivedSpirit.CanDamage() is false && secondShot.active && secondSpirit.CanAct,
                            "native observer clears dash damage immediately on recall without affecting the other owner");
                    }
                    check(Decode(clearBuffPayload) == MessageID.PlayerBuffs && !actor.HasBuff(item.buffType)
                        && !receivedSpirit.CanAct && secondSpirit.CanAct,
                        "native buff removal sync suppresses only the correct owner's companion before destruction");
                    for (int replay = 0; replay < 2; replay++)
                    {
                        check(Decode(killPayload) == MessageID.KillProjectile && !replacement.active
                            && secondShot.active && secondSpirit.CanAct && second.HasBuff(secondItem.buffType),
                            "native observer decodes repeated destroy messages without removing the other owner's companion");
                    }

                    check(Decode(buffPayload) == MessageID.PlayerBuffs && actor.HasBuff(item.buffType)
                        && !Main.projectile.Take(Main.maxProjectiles).Any(shot => shot.active && shot.owner == actor.whoAmI),
                        "native early buff sync does not create a companion by itself");
                    check(Decode(spawnPayload) == MessageID.SyncProjectile, "native observer decodes creation after the buff");
                    replacement = Main.projectile.Take(Main.maxProjectiles).Single(shot => shot.active && shot.owner == actor.whoAmI);
                    check(replacement.identity == identity && replacement.type == item.shoot
                        && ((SmallArtifactSpirit)replacement.ModProjectile).CanAct,
                        "native companion can act immediately when its buff arrived first");
                    check(Decode(killPayload) == MessageID.KillProjectile && !replacement.active && actor.HasBuff(item.buffType),
                        "native early destruction removes the projectile while the buff removal is pending");
                    check(Decode(clearBuffPayload) == MessageID.PlayerBuffs && !actor.HasBuff(item.buffType) && !replacement.active
                        && secondShot.active && secondSpirit.CanAct && second.HasBuff(secondItem.buffType),
                        "native delayed buff removal leaves the destroyed companion absent and the other owner unaffected");
                }
            }
        } finally {
            Main.player[0] = previous; Main.player[1] = previousSecond; Main.netMode = mode; Main.myPlayer = local;
            Netplay.Connection = connection;
            Main.hardMode = hard; NPC.downedPlantBoss = plant; NPC.downedGolemBoss = golem; NPC.downedMoonlord = moon;
            shots.CopyTo(Main.projectile, 0);
        }
    }
}
