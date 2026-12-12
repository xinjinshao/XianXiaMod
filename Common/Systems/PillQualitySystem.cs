using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Buffs;
using XianXia.Content.Items.Materials;

namespace XianXia.Common.Systems;

public class PillQualitySystem : GlobalItem
{
    public override bool InstancePerEntity => true;
    public PillQuality Quality { get; private set; } = PillQuality.Standard;
    public bool Crafted { get; private set; }

    public static bool IsPill(Item item) => item.ModItem?.Mod is global::XianXia.XianXia
        && item.ModItem.Name is "QiCondensingPill" or "FoundationPill"
            or "ThunderBurstPill" or "WindStepPill" or "FurnaceGuardPill" or "QiRecoveryPill" or "SpringReturnPill" or "TribulationResistingPill";

    public override bool AppliesToEntity(Item entity, bool lateInstantiation) => IsPill(entity);
    public static PillQuality GetQuality(Item item) => IsPill(item)
        ? item.GetGlobalItem<PillQualitySystem>().Quality : PillQuality.Standard;
    public static float BenefitMultiplier(Item item) => PillQualityRules.Multiplier(GetQuality(item));
    public static int Scale(Item item, int amount) => PillQualityRules.Scale(amount, GetQuality(item));

    private static bool CanExtendBuff(Player player, int buff, int ticks)
    {
        if (ticks <= 0 || player.buffImmune[buff]) return false;
        int index = player.FindBuffIndex(buff);
        return index < 0 || player.buffTime[index] < ticks;
    }
    public static bool CanBenefitFromBuffPill(Item item, Player player, int buff, int baseTicks, bool lowersPressure = true)
    {
        if (!InscriptionPlayer.CanTransact(player)) return false;
        var state = player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>();
        PillQuality quality = GetQuality(item);
        return CanExtendBuff(player, buff, Scale(item, baseTicks)) || lowersPressure && state.spiritPressure > 0
            || PillQualityRules.BonusEnergy(quality) > 0 && (!state.discoveredSpiritualEnergy || state.spiritualEnergy < state.maxSpiritualEnergy)
            || CanExtendBuff(player, BuffID.Regeneration, PillQualityRules.RegenerationTicks(quality));
    }

    internal static int SupportPillPressureRelief(Item item, Player player, int baseRelief, int insightRelief) =>
        Scale(item, player.HasBuff(ModContent.BuffType<AlchemyInsightBuff>()) ? insightRelief : baseRelief);

    internal static void AddSupportPillTooltips(Item item, List<TooltipLine> tooltips, int buff, int duration,
        int baseRelief, int insightRelief)
    {
        AddDurationTooltip(item, tooltips, duration);
        if (Main.dedServ || Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers) return;
        Player player = Main.LocalPlayer;
        if (!InscriptionPlayer.CanTransact(player)) return;
        int pressure = player.GetModPlayer<XianXiaPlayer>().spiritPressure;
        int after = System.Math.Clamp(pressure - SupportPillPressureRelief(item, player, baseRelief, insightRelief), 0, 100);
        tooltips.Add(new TooltipLine(item.ModItem.Mod, "PillPressurePreview",
            Language.GetTextValue("Mods.XianXia.PillQuality.PressurePreview", pressure, after)));
        if (!CanBenefitFromBuffPill(item, player, buff, duration))
            tooltips.Add(new TooltipLine(item.ModItem.Mod, "PillBenefitStatus",
                Language.GetTextValue("Mods.XianXia.PillQuality.CombatBlockedNoBenefit")));
    }

    private enum CombatPillBlocker { None, Unavailable, Realm, Fatigue, ActiveEffect, NoBenefit }

    private static CombatPillBlocker CombatPillUseBlocker(Item item, Player player, CultivationStage stage, int buff, int duration)
    {
        if (!InscriptionPlayer.CanTransact(player)) return CombatPillBlocker.Unavailable;
        if (player.GetModPlayer<XianXiaPlayer>().cultivationStage < stage) return CombatPillBlocker.Realm;
        if (player.HasBuff(ModContent.BuffType<QiRecoveryCooldownBuff>())) return CombatPillBlocker.Fatigue;
        if (ActiveCombatPill(player).ItemType != ItemID.None) return CombatPillBlocker.ActiveEffect;
        return CanBenefitFromBuffPill(item, player, buff, duration, lowersPressure: false)
            ? CombatPillBlocker.None : CombatPillBlocker.NoBenefit;
    }

    internal static bool CanUseCombatPill(Item item, Player player, CultivationStage stage, int buff, int duration) =>
        CombatPillUseBlocker(item, player, stage, buff, duration) == CombatPillBlocker.None;

    internal static void AddCombatPillTooltips(Item item, List<TooltipLine> tooltips, CultivationStage stage, int buff, int duration)
    {
        AddDurationTooltip(item, tooltips, duration, lowersPressure: false);
        if (Main.dedServ || Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers) return;
        var blocker = CombatPillUseBlocker(item, Main.LocalPlayer, stage, buff, duration);
        if (blocker is CombatPillBlocker.None or CombatPillBlocker.Unavailable) return;
        const string prefix = "Mods.XianXia.PillQuality.CombatBlocked";
        string text = blocker switch
        {
            CombatPillBlocker.Realm => Language.GetTextValue(prefix + blocker, CultivationStatusText.StageName(stage)),
            CombatPillBlocker.Fatigue => FatigueTooltip(Main.LocalPlayer),
            CombatPillBlocker.ActiveEffect => ActiveCombatPillTooltip(Main.LocalPlayer),
            _ => Language.GetTextValue(prefix + blocker)
        };
        tooltips.Add(new TooltipLine(item.ModItem.Mod, "CombatPillBlocker", text));
    }

    internal static string FatigueTooltip(Player player)
    {
        int index = player.FindBuffIndex(ModContent.BuffType<QiRecoveryCooldownBuff>());
        int ticks = index >= 0 ? player.buffTime[index] : 0;
        return Language.GetTextValue("Mods.XianXia.PillQuality.CombatBlockedFatigue", RemainingSeconds(ticks));
    }

    private static int RemainingSeconds(int ticks) => ticks > 0 ? 1 + (ticks - 1) / 60 : 0;

    private static (int ItemType, int Ticks) ActiveCombatPill(Player player)
    {
        int item = ItemID.None, ticks = -1;
        Consider<FurnaceGuardBuff, FurnaceGuardPill>();
        Consider<WindStepBuff, WindStepPill>();
        Consider<ThunderBurstBuff, ThunderBurstPill>();
        return (item, ticks);

        void Consider<TBuff, TPill>() where TBuff : ModBuff where TPill : ModItem
        {
            int index = player.FindBuffIndex(ModContent.BuffType<TBuff>());
            if (index < 0 || player.buffTime[index] <= ticks) return;
            item = ModContent.ItemType<TPill>();
            ticks = player.buffTime[index];
        }
    }

    private static string ActiveCombatPillTooltip(Player player)
    {
        var effect = ActiveCombatPill(player);
        return Language.GetTextValue("Mods.XianXia.PillQuality.CombatBlockedActiveEffect",
            Lang.GetItemNameValue(effect.ItemType), RemainingSeconds(effect.Ticks));
    }

    public override void OnCreated(Item item, ItemCreationContext context)
    {
        // tModLoader crafts on the owning client, like prefixes. The result's
        // item metadata is synced; consumption never rolls another quality.
        if (!IsPill(item) || context is not RecipeItemCreationContext || Crafted) return;
        Quality = PillQualityRules.Roll(Main.rand.NextFloat());
        Crafted = true;
    }

    public override bool CanStack(Item destination, Item source) => GetQuality(destination) == GetQuality(source);
    public override bool CanStackInWorld(Item destination, Item source) => CanStack(destination, source);
    public override void OnStack(Item destination, Item source, int numToTransfer)
    {
        Crafted |= source.GetGlobalItem<PillQualitySystem>().Crafted;
    }
    public override void SplitStack(Item destination, Item source, int numToTransfer)
    {
        var original = source.GetGlobalItem<PillQualitySystem>();
        Quality = original.Quality;
        Crafted = original.Crafted;
    }

    public override void SaveData(Item item, TagCompound tag)
    {
        if (Quality == PillQuality.Standard && !Crafted) return;
        tag["qualityVersion"] = 1;
        tag["quality"] = (int)Quality;
        tag["crafted"] = Crafted;
    }
    public override void LoadData(Item item, TagCompound tag)
    {
        Quality = PillQualityRules.Normalize(tag.ReadInteger("quality"));
        Crafted = tag.ReadFlag("crafted");
    }
    public override void NetSend(Item item, BinaryWriter writer)
    {
        writer.Write((byte)Quality);
        writer.Write(Crafted);
    }
    public override void NetReceive(Item item, BinaryReader reader)
    {
        int quality = reader.ReadByte();
        bool crafted = reader.ReadBoolean();
        Quality = PillQualityRules.Normalize(quality);
        Crafted = crafted;
    }

    public static void AddDurationTooltip(Item item, List<TooltipLine> tooltips, int baseTicks, bool lowersPressure = true)
    {
        tooltips.Add(new TooltipLine(item.ModItem.Mod, "PillEffectDuration",
            Language.GetTextValue("Mods.XianXia.PillQuality.EffectDuration", Scale(item, baseTicks) / 60f)));
        tooltips.Add(new TooltipLine(item.ModItem.Mod, "PillUsefulness", Language.GetTextValue(lowersPressure ? "Mods.XianXia.PillQuality.Usefulness" : "Mods.XianXia.PillQuality.CombatUsefulness")));
    }

    public static void AddBreakthroughRequirement(Item item, Player player, List<TooltipLine> tooltips)
    {
        if (item.ModItem?.Name is not ("QiCondensingPill" or "FoundationPill")) return;
        var target = item.ModItem.Name == "QiCondensingPill"
            ? global::XianXia.Common.Players.CultivationStage.QiCondensation : global::XianXia.Common.Players.CultivationStage.Foundation;
        string failure = player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>().GetBreakthroughFailure(target);
        string reason = failure.Length == 0 ? Language.GetTextValue("Mods.XianXia.PillQuality.BreakthroughReady")
            : global::XianXia.Common.Players.BreakthroughFailureText.Format(target, failure);
        global::XianXia.Common.Items.BreakthroughTooltip.AddSource(item.ModItem.Mod, tooltips, "PillBreakthroughRequirement", reason);
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (!IsPill(item)) return;
        if (Main.myPlayer >= 0 && Main.myPlayer < Main.maxPlayers && Main.LocalPlayer.active)
            AddBreakthroughRequirement(item, Main.LocalPlayer, tooltips);
        string nameKey = Quality switch
        {
            PillQuality.Coarse => "Mods.XianXia.PillQuality.Coarse",
            PillQuality.Fine => "Mods.XianXia.PillQuality.Fine",
            PillQuality.Spirit => "Mods.XianXia.PillQuality.Spirit",
            _ => "Mods.XianXia.PillQuality.Standard"
        };
        Color color = Quality switch
        { PillQuality.Coarse => Color.Gray, PillQuality.Fine => Color.CornflowerBlue, PillQuality.Spirit => Color.Gold, _ => Color.LimeGreen };
        tooltips.Add(new TooltipLine(Mod, "PillQuality", Language.GetTextValue("Mods.XianXia.PillQuality.Tooltip",
            Language.GetTextValue(nameKey), (int)(BenefitMultiplier(item) * 100))) { OverrideColor = color });
        int bonus = PillQualityRules.BonusEnergy(Quality);
        if (bonus > 0)
            tooltips.Add(new TooltipLine(Mod, "PillQualityBonus", Language.GetTextValue("Mods.XianXia.PillQuality.Bonus",
                bonus, PillQualityRules.RegenerationTicks(Quality) / 60)));
        if (item.ModItem.Name is "QiCondensingPill" or "FoundationPill")
            tooltips.Add(new TooltipLine(Mod, "PillQualityBreakthrough", Language.GetTextValue("Mods.XianXia.PillQuality.Breakthrough")));
    }

    public static void ApplySinglePlayerBonus(Item item, Player player)
    {
        if (Main.netMode == NetmodeID.SinglePlayer) ApplyUseBonus(item, player);
    }
    public static void ApplyUseBonus(Item item, Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsPill(item)) return;
        PillQuality quality = GetQuality(item);
        int bonus = PillQualityRules.BonusEnergy(quality);
        if (bonus == 0) return;
        player.GetModPlayer<global::XianXia.Common.Players.XianXiaPlayer>().RestoreSpiritualEnergy(bonus);
        player.AddBuff(BuffID.Regeneration, PillQualityRules.RegenerationTicks(quality));
        string key = quality == PillQuality.Spirit ? "Mods.XianXia.Progression.PillQualitySpirit" : "Mods.XianXia.Progression.PillQualityFine";
        if (Main.netMode == NetmodeID.Server)
        {
            var packet = item.ModItem.Mod.GetPacket();
            packet.Write((byte)7);
            NetworkText.FromKey(key).Serialize(packet);
            packet.Send(player.whoAmI);
        }
        else Main.NewText(Language.GetTextValue(key), 255, 220, 120);
    }
}
