using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Buffs;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

// Opt-in round trip on the smoke runner's disposable local copies only.
public sealed partial class ClientSaveAuditSystem : ModSystem
{
    private static readonly CultivationSnapshot Sample = new(
        Energy: 83, Stage: 4, Discovered: true, Pressure: 23, Timer: 480, Intensity: 3,
        TrialStage: 4, Kind: 1, Attempts: 2, ClearedStages: 1 << 3, ArrayCooldown: 123,
        Weakness: 360, SkillCooldown: 240, WardTimer: 90);
    private CultivationSnapshot? restored;
    private int ticks;
    private int jumpFrame;
    private int petFrame;
    private (int Head, int Body, int Legs) originalAppearance;
    private int petSlot;
    private Item golem, tablet;
    private Item savedPetHotbarItem;
    private int savedPetSelectedSlot;
    private string savedPet;
    private int flightLimit;
    private int flightFrames;
    private bool flying;
    private float startingHeight;
    private int cloudStarts;
    private bool stacked;
    private float previousY;

    internal void SetProbeControls(Player player)
    {
        if (phase == "write" && savedPetHotbarItem != null && player == Main.LocalPlayer && ticks <= 4)
        {
            player.selectedItem = petSlot;
            player.controlUseItem = ticks == 3;
            return;
        }
        if (phase != "read" || (jumpFrame == 0 && !flying && petFrame == 0) || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer
            || player != Main.LocalPlayer || player.name != "Reader0" || Main.worldName != "SummonProbe"
            || Main.ActivePlayerFileData.IsCloudSave || Main.ActiveWorldFileData.IsCloudSave) return;
        if (petFrame > 0)
        {
            player.selectedItem = petSlot;
            player.controlUseItem = petFrame is 3 or 63 or 123;
            return;
        }
        player.controlJump = flying || jumpFrame is 1 or 7 or 13;
    }

    internal void CountCloudStart(Player player)
    {
        if (jumpFrame > 0 && player == Main.LocalPlayer) cloudStarts++;
    }
    private string phase;

    public override void OnWorldLoad()
    {
        decorationDrops.Clear();
        savedInventory = null;
        bagFrame = killFrame = wormFrame = retreatFrame = 0;
        restoredWyrm = false;
        petFrame = 0;
        savedPetHotbarItem = null;
        jumpFrame = cloudStarts = 0;
        stacked = false;
        flying = false;
        flightLimit = flightFrames = 0;
        restored = null;
        ticks = 0;
        phase = null;
        if (Main.dedServ || Main.netMode != NetmodeID.SinglePlayer) return;
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-xianxia-save-probe");
        if (index < 0 || index + 1 >= args.Length || args[index + 1] is not ("write" or "read")) return;
        string root = Path.TrimEndingDirectorySeparator(Main.SavePath);
        string marker = Path.Combine(root, "save-probe.enabled");
        if (!Path.GetFileName(root).StartsWith("client-", StringComparison.Ordinal) || !File.Exists(marker)) return;
        savedPet = File.ReadAllText(marker);
        if (savedPet == "") savedPet = "tablet";
        if (savedPet is not ("tablet" or "golem")) return;
        phase = args[index + 1];
    }

    public override void PreUpdatePlayers()
    {
        // Observe persisted timers before the first gameplay tick consumes them.
        if (phase == "read" && !Main.gameMenu && Main.LocalPlayer.active)
            restored ??= Main.LocalPlayer.GetModPlayer<XianXiaPlayer>().CaptureSnapshot();
    }

    // Allow a full native equipment update between changes. Never reset jump flags manually.
    private bool CheckCloudBottles(Player player)
    {
        bool jump = player.GetJumpState(ExtraJump.CloudInABottle).Enabled;
        bool immune = player.buffImmune[BuffID.Electrified];
        if (jump != (ticks < 63) || immune != (ticks < 62)
            || (ticks == 60 && player.armor[3].type != ModContent.ItemType<TribulationCloudBottle>()))
        {
            phase = null;
            Mod.Logger.Error($"XianXia cloud probe mismatch at {ticks}: jump={jump}, immune={immune}");
            return false;
        }
        bool hadDebuff = player.HasBuff(BuffID.Electrified);
        if (hadDebuff != (ticks == 63))
        {
            phase = null;
            Mod.Logger.Error($"XianXia cloud probe unexpected carried Electrified at {ticks}");
            return false;
        }
        if (hadDebuff) player.ClearBuff(BuffID.Electrified);
        player.AddBuff(BuffID.Electrified, 120);
        if (player.HasBuff(BuffID.Electrified) == immune)
        {
            phase = null;
            Mod.Logger.Error($"XianXia cloud probe Electrified application mismatch at {ticks}");
            return false;
        }
        switch (ticks)
        {
            case 60: player.armor[4] = new Item(ItemID.CloudinaBottle); break;
            case 61: player.armor[3].TurnToAir(); break;
            case 62: player.armor[4].TurnToAir(); break;
            case 63:
                player.ClearBuff(BuffID.Electrified);
                Mod.Logger.Info("XianXia cloud probe Electrified application passed");
                Mod.Logger.Info("XianXia cloud probe equipment cycle passed");
                return true;
        }
        return false;
    }

    // One-tick presses separated by releases. The third press must not renew upward speed.
    private bool CheckJump(Player player)
    {
        float y = player.velocity.Y;
        if (jumpFrame == 0)
        {
            if (y != 0 || !player.GetJumpState(ExtraJump.CloudInABottle).Available) return false;
            jumpFrame = 1;
            cloudStarts = 0;
            previousY = y;
            return false;
        }
        int frame = jumpFrame++;
        bool valid = cloudStarts == (frame < 7 ? 0 : 1) && float.IsFinite(y);
        if (frame is 1 or 7) valid &= y < 0 && y < previousY;
        if (frame == 13) valid &= previousY < 0 && y > previousY;
        if (!valid)
        {
            phase = null;
            jumpFrame = 0;
            Mod.Logger.Error($"Cloud jump failed: stacked={stacked}, frame={frame}, starts={cloudStarts}, velocity={previousY}->{y}");
            return false;
        }
        previousY = y;
        if (frame < 15) return false;
        jumpFrame = 0;
        if (!stacked)
        {
            stacked = true;
            player.armor[4] = new Item(ItemID.CloudinaBottle);
            return false;
        }
        Mod.Logger.Info("XianXia cloud jump passed solo and stacked");
        return true;
    }

    // Hold jump from the ground until the native flight budget is exhausted.
    // Keep the wings equipped until landing so the next cycle also tests recharge.
    private bool CheckFlight(Player player)
    {
        if (flightLimit == 0)
        {
            // The saved trial was captured on entry. Avoid hostile events during long flights.
            player.GetModPlayer<XianXiaPlayer>().ApplySnapshot(Sample with
                { Timer = 0, TrialStage = 0, Kind = 0, Intensity = 0, WardTimer = 0 });
            player.armor[4].TurnToAir();
            player.armor[3] = new Item(ModContent.ItemType<ThunderMarshJiaoWing>());
            flightLimit = 120;
            return false;
        }
        if (flightLimit == -1)
        {
            if (player.wingsLogic != 0 || player.wingTimeMax != 0)
                return FlightError(player, "unequip");
            Mod.Logger.Info("XianXia wing flights passed 120 and 180");
            return true;
        }
        if (player.dead || player.wingsLogic != player.armor[3].wingSlot || player.wingTimeMax != flightLimit)
            return FlightError(player, "equipment");
        if (!flying)
        {
            if (player.velocity.Y != 0 || player.wingTime != flightLimit) return false;
            if (flightFrames == 0)
            {
                startingHeight = player.position.Y;
                flying = true;
            }
            else if (flightLimit == 120)
            {
                player.armor[3] = new Item(ModContent.ItemType<MoonboneImmortalWingAccessory>());
                flightLimit = 180;
                flightFrames = 0;
            }
            else
            {
                // Unequipping swaps item objects, preserving the wings in the backpack.
                int slot = Array.FindIndex(player.inventory, 0, 50, item => item.IsAir);
                if (slot < 0) return FlightError(player, "inventory full");
                (player.inventory[slot], player.armor[3]) = (player.armor[3], player.inventory[slot]);
                flightLimit = -1;
            }
            return false;
        }
        if (flightFrames == 0 && player.wingTime == flightLimit) return false;
        if (player.wingTime != flightLimit - ++flightFrames)
            return FlightError(player, "drain");
        if (player.wingTime == 0)
        {
            if (!(startingHeight - player.position.Y > 100f)) return FlightError(player, "ascent");
            Mod.Logger.Info($"XianXia flight exhausted {flightFrames} ticks, ascent={startingHeight - player.position.Y}");
            flying = false;
        }
        return false;
    }

    private bool FlightError(Player player, string reason)
    {
        phase = null;
        flying = false;
        Mod.Logger.Error($"Wing probe {reason}: limit={flightLimit}, elapsed={flightFrames}, remaining={player.wingTime}/{player.wingTimeMax}, slot={player.wingsLogic}");
        return false;
    }

    private bool CheckPets(Player player)
    {
        if (petFrame == 0)
        {
            petSlot = Array.FindIndex(player.inventory, 0, 10, item => item.IsAir);
            if (petSlot < 0) return PetError("no free hotbar slot");
            golem = new Item(ModContent.ItemType<BlackFurnaceIronGolemPet>());
            tablet = new Item(ModContent.ItemType<SmallTabletPet>());
            player.inventory[petSlot] = golem;
            petFrame = 1;
            return false;
        }

        int frame = petFrame++;
        if (frame is 4 or 64 or 124)
        {
            if ((player.itemAnimation > 0) == (frame == 64) || player.HeldItem != (frame < 120 ? golem : tablet))
                return PetError($"use failed: slot={player.selectedItem}, animation={player.itemAnimation}, release={player.releaseUseItem}");
            Mod.Logger.Info($"XianXia pet use {frame}: animation={player.itemAnimation}");
        }
        int golems = 0, tablets = 0;
        foreach (Projectile pet in Main.ActiveProjectiles)
        {
            if (pet.owner != player.whoAmI || (pet.type != golem.shoot && pet.type != tablet.shoot)) continue;
            if (pet.type == golem.shoot) golems++;
            else tablets++;
            if (pet.damage != 0 || pet.hostile || pet.hide || !float.IsFinite(pet.Center.X + pet.Center.Y))
                return PetError("invalid pet");
        }
        bool hasGolem = player.HasBuff(golem.buffType), hasTablet = player.HasBuff(tablet.buffType);
        // Allow item animations to apply their buffs, then require stable single ownership.
        bool expectGolem = frame <= 120;
        bool expectTablet = frame > 120 && frame <= 180;
        bool settled = frame is >= 40 and <= 120 or >= 160 and <= 180 or >= 183;
        if (player.dead || golems + tablets > 1 || (hasGolem && hasTablet)
            || (settled && (hasGolem != expectGolem || hasTablet != expectTablet
                || golems != (expectGolem ? 1 : 0) || tablets != (expectTablet ? 1 : 0))))
            return PetError($"golem={hasGolem}/{golems}, tablet={hasTablet}/{tablets}");
        if (frame == 120) player.inventory[petSlot] = tablet;
        if (frame == 180) player.ClearBuff(tablet.buffType);
        if (frame < 200) return false;
        petFrame = 0;
        Mod.Logger.Info("XianXia pets passed use repeat switch cancel");
        return true;
    }

    private bool PetError(string reason)
    {
        phase = null;
        Mod.Logger.Error($"Pet probe frame {petFrame}: {reason}");
        return false;
    }

    // Read the engine's resolved appearance after each full player update.
    private void CheckVanity(Player player)
    {
        var actual = (Head: player.head, Body: player.body, Legs: player.legs);
        if (ticks == 64)
        {
            if (!player.armor[10].IsAir || !player.armor[11].IsAir || !player.armor[12].IsAir)
            {
                phase = null;
                Mod.Logger.Error("Vanity probe requires empty social armor slots");
                return;
            }
            originalAppearance = actual;
            player.armor[10] = new Item(ModContent.ItemType<GardenWardenMask>());
            player.armor[11] = new Item(ModContent.ItemType<FormlessSwordSoulCostume>());
            return;
        }

        int garden = EquipLoader.GetEquipSlot(Mod, nameof(GardenWardenMask), EquipType.Head);
        int inspector = EquipLoader.GetEquipSlot(Mod, nameof(InspectorMask), EquipType.Head);
        int body = EquipLoader.GetEquipSlot(Mod, nameof(FormlessSwordSoulCostume), EquipType.Body);
        int hem = EquipLoader.GetEquipSlot(Mod, nameof(FormlessSwordSoulCostume), EquipType.Legs);
        var expected = ticks switch
        {
            65 => (garden, body, hem),
            66 => (inspector, body, hem),
            67 => (inspector, originalAppearance.Body, originalAppearance.Legs),
            _ => originalAppearance
        };
        if (garden == inspector || garden < ArmorIDs.Head.Count || inspector < ArmorIDs.Head.Count
            || body < ArmorIDs.Body.Count || hem < ArmorIDs.Legs.Count || actual != expected)
        {
            phase = null;
            Mod.Logger.Error($"Vanity probe frame {ticks}: expected={expected}, actual={actual}");
            return;
        }
        switch (ticks)
        {
            case 65: player.armor[10] = new Item(ModContent.ItemType<InspectorMask>()); break;
            case 66: player.armor[11] = new Item(); break;
            case 67: player.armor[10] = new Item(); break;
            case 68: Mod.Logger.Info("XianXia masks and robe appearance restored"); break;
        }
    }

    public override void PostUpdateEverything()
    {
        if (phase == null || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer
            || !Main.LocalPlayer.active) return;
        bool write = phase == "write";
        if (Main.ActivePlayerFileData.IsCloudSave || Main.ActiveWorldFileData.IsCloudSave
            || Main.LocalPlayer.name != "Reader0" || Main.worldName != "SummonProbe") return;
        Player player = Main.LocalPlayer;
        if (++ticks <= 60 && !CheckSavedPet(player, write))
        {
            Mod.Logger.Error($"XianXia pet save probe failed in {phase} at tick {ticks}");
            phase = null;
            return;
        }
        if (ticks < 60) return;
        if (ticks == 60 && !CheckDecorations(write))
        {
            phase = null;
            return;
        }
        if (!write)
        {
            if (ticks == 60) restoredWyrm = DownedBossSystem.DownedSpiritVeinWyrm;
            if (ticks <= 75 && !CheckDecorationPickup(player))
            {
                phase = null;
                return;
            }
            if (ticks <= 63)
            {
                if (CheckCloudBottles(player))
                    player.armor[3] = new Item(ModContent.ItemType<TribulationCloudBottle>());
                return;
            }
            if (ticks <= 68)
            {
                CheckVanity(player);
                return;
            }
            if (ticks <= 75) return;
            if (flightLimit == 0 && !CheckJump(player)) return;
            if (retreatFrame == 0)
            {
                if (petFrame == 0 && !CheckFlight(player)) return;
                if (!CheckPets(player)) return;
            }
            if (wormFrame == 0 && !CheckWormRetreat(player)) return;
            if (killFrame == 0 && !CheckWormDeaths(player)) return;
            if (bagFrame == 0 && !CheckBossKills(player)) return;
            if (!CheckBagRewards(player)) return;
        }
        phase = null;
        var reader = player.GetModPlayer<ClassPathReader>();
        string result = Path.Combine(Main.SavePath, "save-probe.txt");
        if (write)
        {
            if (!player.armor[3].IsAir || !player.armor[4].IsAir)
            {
                Mod.Logger.Error("XianXia cloud probe requires two empty accessory slots");
                return;
            }
            player.armor[3] = new Item(ModContent.ItemType<TribulationCloudBottle>());
            player.GetModPlayer<XianXiaPlayer>().ApplySnapshot(Sample);
            int selected = reader.Read(true);
            DownedBossSystem.DownedSpiritVeinWyrm = !DownedBossSystem.DownedSpiritVeinWyrm;
            string expected = $"{selected},{DownedBossSystem.DownedSpiritVeinWyrm}";
            WorldGen.SaveAndQuit(() => File.WriteAllText(result, expected));
        }
        else
        {
            if (restored != (Sample with { WardTimer = 0 }))
            {
                Mod.Logger.Error("XianXia cultivation probe mismatch: " + restored);
                return;
            }
            Mod.Logger.Info("XianXia cultivation probe restored " + restored);
            string actual = $"{reader.Selected},{restoredWyrm}";
            if (File.ReadAllText(result) == actual)
                Mod.Logger.Info("XianXia save probe restored " + actual);
            else
                Mod.Logger.Error("XianXia save probe mismatch: " + actual);
        }
    }

    private bool CheckSavedPet(Player player, bool write)
    {
        bool saveGolem = savedPet == "golem";
        int buff = saveGolem ? ModContent.BuffType<BlackFurnaceIronGolemPetBuff>() : ModContent.BuffType<SmallTabletPetBuff>();
        int projectile = saveGolem ? ModContent.ProjectileType<BlackFurnaceIronGolemPetProjectile>()
            : ModContent.ProjectileType<SmallTabletPetProjectile>();
        if (write && ticks == 1)
        {
            petSlot = Array.FindIndex(player.inventory, 0, 10, item => item.IsAir);
            if (petSlot < 0 || player.HasBuff(buff)) return false;
            savedPetSelectedSlot = player.selectedItem;
            savedPetHotbarItem = player.inventory[petSlot];
            player.inventory[petSlot] = new Item(saveGolem ? ModContent.ItemType<BlackFurnaceIronGolemPet>()
                : ModContent.ItemType<SmallTabletPet>());
        }
        if (write && ticks == 4 && player.itemAnimation <= 0) return false;
        if (ticks < 12 || !write && ticks is 56 or 57) return true;

        int active = 0;
        foreach (Projectile pet in Main.ActiveProjectiles)
        {
            if (pet.type != projectile) continue;
            if (pet.owner != player.whoAmI || pet.damage != 0 || pet.hostile || pet.minion || pet.hide) return false;
            active++;
        }
        bool expected = write || ticks <= 55;
        if (player.HasBuff(buff) != expected || active != (expected ? 1 : 0)) return false;
        if (write && ticks == 60)
        {
            player.inventory[petSlot] = savedPetHotbarItem;
            player.selectedItem = savedPetSelectedSlot;
        }
        if (!write && ticks == 55) player.ClearBuff(buff);
        if (!write && ticks == 60) Mod.Logger.Info($"XianXia saved pet restored and dismissed: {savedPet}");
        return true;
    }
}

public sealed class ClientJumpAuditPlayer : ModPlayer
{
    public override void SetControls() =>
        ModContent.GetInstance<ClientSaveAuditSystem>().SetProbeControls(Player);

    public override bool PreItemCheck()
    {
        if (Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.SinglePlayer)
            ModContent.GetInstance<ClientSaveAuditSystem>().SetProbeControls(Player);
        return true;
    }

    public override void OnExtraJumpStarted(ExtraJump jump, ref bool playSound)
    {
        if (jump == ExtraJump.CloudInABottle)
            ModContent.GetInstance<ClientSaveAuditSystem>().CountCloudStart(Player);
    }
}
