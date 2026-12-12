using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public sealed partial class LocalMultiplayerAuditSystem
{
    private int livePillStep;
    private const int ThunderPillSlot = 7, WindPillSlot = 8;

    private void CheckLivePills(bool server)
    {
        Player owner = Main.player[0], observer = Main.player[1];
        if (!owner.active || !observer.active || owner.dead || observer.dead) return;
        var cultivation = owner.GetModPlayer<XianXiaPlayer>();
        int thunderPill = ModContent.ItemType<ThunderBurstPill>(), windPill = ModContent.ItemType<WindStepPill>();
        int thunder = ModContent.BuffType<ThunderBurstBuff>(), wind = ModContent.BuffType<WindStepBuff>();
        int fatigue = ModContent.BuffType<QiRecoveryCooldownBuff>();
        bool ownerContext = server || Main.myPlayer == 0;
        if (livePillStep == 0)
        {
            if (server)
            {
                if (!cultivation.NetworkInitialized) return;
                if (!owner.inventory[ThunderPillSlot].IsAir || !owner.inventory[WindPillSlot].IsAir)
                {
                    FailWipe("combat pill fixture needs two empty hotbar slots");
                    return;
                }
                cultivation.ApplySnapshot(cultivation.CaptureSnapshot() with { Stage = (byte)CultivationStage.Foundation, Discovered = true });
                cultivation.SyncPlayer(-1, -1, false);
                owner.inventory[ThunderPillSlot] = new Item(thunderPill);
                owner.inventory[WindPillSlot] = new Item(windPill);
                AuthoritativeInventorySync.Send(owner, ThunderPillSlot);
                AuthoritativeInventorySync.Send(owner, WindPillSlot);
            }
            if (cultivation.cultivationStage != CultivationStage.Foundation
                || owner.inventory[ThunderPillSlot].type != thunderPill || owner.inventory[WindPillSlot].type != windPill) return;
            livePillStep = 1;
            Report($"Loopback combat pills ready {role}");
        }
        if (observer.HasBuff(thunder) || observer.HasBuff(wind) || observer.HasBuff(fatigue))
        {
            FailWipe("the observer received another player's pill buff");
            return;
        }
        if (livePillStep == 1 && File.Exists(Path.Combine(Main.SavePath, "consume-thunder.enabled")))
        {
            if (!server && ownerContext && !UseLivePill(owner, ThunderPillSlot)) return;
            livePillStep = 2;
        }
        if (livePillStep == 2)
        {
            if (ownerContext && (!owner.HasBuff(thunder) || !owner.inventory[ThunderPillSlot].IsAir || !owner.HasBuff(fatigue))) return;
            if (!server && ownerContext)
            {
                Item candidate = owner.inventory[WindPillSlot];
                var tips = new List<TooltipLine>();
                candidate.ModItem.ModifyTooltips(tips);
                int index = owner.FindBuffIndex(fatigue);
                int seconds = (owner.buffTime[index] + 59) / 60;
                string expected = Language.GetTextValue("Mods.XianXia.PillQuality.CombatBlockedFatigue", seconds);
                if (candidate.type != windPill || candidate.ModItem.CanUseItem(owner)
                    || tips.SingleOrDefault(tip => tip.Name == "CombatPillBlocker")?.Text != expected)
                {
                    FailWipe("synchronized fatigue did not block and explain the second pill");
                    return;
                }
            }
            Report($"Loopback combat pills fatigue {role}");
            livePillStep = 3;
        }
        if (livePillStep == 3)
        {
            if (server && cultivation.ProgressionItemCooldown > 0) return;
            Report($"Loopback combat pills retry ready {role}");
            livePillStep = 4;
        }
        if (livePillStep == 4)
        {
            if (!File.Exists(Path.Combine(Main.SavePath, "try-wind-during-fatigue.enabled"))) return;
            if (server && cultivation.ProgressionItemCooldown == 0) return;
            if (ownerContext && (!owner.HasBuff(fatigue) || owner.HasBuff(wind) || owner.inventory[WindPillSlot].type != windPill
                || owner.inventory[WindPillSlot].stack != 1))
            {
                FailWipe("early wind pill request changed the inventory or effects");
                return;
            }
            if (!server && ownerContext)
            {
                owner.selectedItem = WindPillSlot;
                NetMessage.SendData(MessageID.PlayerControls, number: owner.whoAmI);
                CultivationItemTransactions.RequestIfMultiplayer(owner, owner.HeldItem);
            }
            Report($"Loopback combat pills early retry {role}");
            livePillStep = 5;
        }
        if (livePillStep == 5)
        {
            if (ownerContext && (owner.HasBuff(fatigue) || owner.HasBuff(thunder))) return;
            Report($"Loopback combat pills expired {role}");
            livePillStep = 6;
        }
        if (livePillStep == 6 && File.Exists(Path.Combine(Main.SavePath, "consume-wind.enabled")))
        {
            if (!server && ownerContext && !UseLivePill(owner, WindPillSlot)) return;
            livePillStep = 7;
        }
        if (livePillStep == 7)
        {
            if (!ownerContext && !File.Exists(Path.Combine(Main.SavePath, "check-pill-observer.enabled"))) return;
            if (ownerContext && (!owner.HasBuff(wind) || !owner.HasBuff(fatigue) || !owner.inventory[WindPillSlot].IsAir)) return;
            Report($"Loopback combat pills complete {role}");
            role = null;
        }
    }

    private bool UseLivePill(Player player, int slot)
    {
        player.selectedItem = slot;
        NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
        var item = player.inventory[slot];
        if (!item.IsAir && item.ModItem.CanUseItem(player) && ItemLoader.UseItem(item, player) == true) return true;
        FailWipe("expected live combat pill could not be used");
        return false;
    }
}
