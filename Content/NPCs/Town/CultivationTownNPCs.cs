using System.Collections.Generic;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.Items.BossSummons;
using XianXia.Content.Items.Consumables;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Items.Accessories;
using XianXia.Content.Items.Materials;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Stations;

namespace XianXia.Content.NPCs.Town;

public abstract class CultivationTownNPC : ModNPC
{
    public override List<string> SetNPCNameList()
    {
        string prefix = $"Mods.XianXia.TownGuidance.Names.{Name}.";
        return new List<string> { Language.GetTextValue(prefix + "First"), Language.GetTextValue(prefix + "Second"),
            Language.GetTextValue(prefix + "Third") };
    }

    private const string CommissionPrefix = "Mods.XianXia.NPCs.Commission.";
    private sealed record InitialCommission(string Id, string Boss, int Reputation, (int Type, int Stack)[] Rewards);
    private static readonly string[] CommissionOrder =
        [nameof(HerbSectApprentice), nameof(WanderingArtificer), nameof(TribulationObserver), nameof(ArchiveScrollSpirit), nameof(FallenHeavenMessenger)];

    private static InitialCommission GetInitialCommission(string npc) => npc switch
    {
        nameof(HerbSectApprentice) => new("herb_sect_apprentice_garden", "garden_warden", 8,
            [(ModContent.ItemType<GreenwoodRoot>(), 10), (ModContent.ItemType<SpringReturnPill>(), 3)]),
        nameof(WanderingArtificer) => new("wandering_artificer_furnace", "black_furnace_iron_golem", 8,
            [(ModContent.ItemType<FurnaceSlagIron>(), 10), (ModContent.ItemType<ArtifactBlankShard>(), 3)]),
        nameof(TribulationObserver) => new("tribulation_observer_thunder", "thunder_marsh_jiao", 12,
            [(ModContent.ItemType<TribulationCloudDew>(), 8), (ModContent.ItemType<TribulationResistingPill>(), 3)]),
        nameof(ArchiveScrollSpirit) => new("archive_scroll_spirit_trial", "formless_sword_soul", 16,
            [(ModContent.ItemType<SectTrialToken>(), 2), (ModContent.ItemType<OldHeavenDaoScroll>(), 1)]),
        nameof(FallenHeavenMessenger) => new("fallen_heaven_messenger_tablet", "heaven_tablet_guardian", 24,
            [(ModContent.ItemType<HeavenDaoFragment>(), 6), (ModContent.ItemType<BrokenHeavenDecree>(), 1)]),
        _ => null
    };

    protected NetworkText commissionResponse = NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Unavailable");

    protected string CommissionText(string key, params object[] args)
    {
        commissionResponse = NetworkText.FromKey(key, args);
        return commissionResponse.ToString();
    }

    public NetworkText ClaimCommissionOnServer(Player player)
    {
        if (!CanInteractForCommission(player))
            return NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Unavailable");
        TryClaimCommission(player, out _);
        return commissionResponse;
    }

    protected static string ServiceChat(string npc, string dialogue, params object[] args) =>
        WithServiceHints(npc, Language.GetTextValue($"Mods.XianXia.TownGuidance.Dialogue.{npc}.{dialogue}", args));

    protected static string WithServiceHints(string npc, string dialogue) =>
        dialogue + "\n\n" + Language.GetTextValue($"Mods.XianXia.TownGuidance.Services.{npc}")
        + (npc != nameof(FallenHeavenMessenger) ? ""
            : "\n" + (DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None
                ? Language.GetTextValue("Mods.XianXia.TownGuidance.RouteSelectionService")
                : Language.GetTextValue("Mods.XianXia.TownGuidance.RouteLockedService")))
        + ReputationShopHint(npc, Main.LocalPlayer)
        + InscriptionShopHint(npc, Main.LocalPlayer)
        + ArtificerShopHint(npc, Main.LocalPlayer)
        + AdditionalStockHint(npc)
        + CommissionHint(npc, Main.LocalPlayer);

    private static string AdditionalStockHint(string npc)
    {
        var cultivation = LocalCultivation;
        if (cultivation == null) return "";
        const string prefix = "Mods.XianXia.TownGuidance.ShopStock.";
        static string ItemName<T>() where T : ModItem => Lang.GetItemNameValue(ModContent.ItemType<T>());
        string Pair<TFirst, TSecond>() where TFirst : ModItem where TSecond : ModItem =>
            Language.GetTextValue(prefix + "ItemPair", ItemName<TFirst>(), ItemName<TSecond>());
        string RealmOffer(string stock, CultivationStage stage) => cultivation.cultivationStage >= stage
            ? Language.GetTextValue(prefix + "Available", stock)
            : Language.GetTextValue(prefix + "RealmRequirement", stock, CultivationStatusText.StageName(stage));
        string BossOffer(string stock, string boss) => Downed(boss)
            ? Language.GetTextValue(prefix + "Available", stock)
            : Language.GetTextValue(prefix + "BossRequirement", stock, Language.GetTextValue(CultivationBossNames.DisplayKey(boss)));
        string hints = npc switch
        {
            nameof(HerbSectApprentice) => RealmOffer(ItemName<FoundationPill>(), HerbSectApprentice.FoundationPillStage),
            nameof(TribulationObserver) => RealmOffer(Pair<ThunderTalismanArrayPlate, SummonThunderCallingJade>(),
                TribulationObserver.ThunderStockStage) + "\n"
                + BossOffer(ItemName<TribulationResistingPill>(), TribulationObserver.ResistingPillBoss),
            nameof(ArchiveScrollSpirit) => RealmOffer(ItemName<FormlessSwordWheel>(), ArchiveScrollSpirit.SwordWheelStage),
            nameof(FallenHeavenMessenger) => BossOffer(ItemName<EndgameRouteFrame>(), FallenHeavenMessenger.RouteFrameBoss)
                + "\n" + BossOffer(Pair<BrokenHeavenDecree, BrokenHeavenCrownSeal>(), FallenHeavenMessenger.DecreeStockBoss),
            _ => ""
        };
        return hints.Length == 0 ? "" : "\n\n" + hints;
    }

    private static string ArtificerShopHint(string npc, Player player)
    {
        if (npc != nameof(WanderingArtificer) || player is not { active: true, dead: false, ghost: false }
            || !player.TryGetModPlayer<XianXiaPlayer>(out var cultivation))
            return "";

        const string prefix = "Mods.XianXia.TownGuidance.ShopStock.";
        string pair = Language.GetTextValue(prefix + "ItemPair",
            Lang.GetItemNameValue(ModContent.ItemType<CloudpiercerFlyingSword>()),
            Lang.GetItemNameValue(ModContent.ItemType<GreenwoodArrayPlate>()));
        string equipment = DownedBossSystem.DownedSpiritVeinWyrm
            ? Language.GetTextValue(prefix + "Available", pair)
            : Language.GetTextValue(prefix + "BossRequirement", pair,
                Language.GetTextValue(CultivationBossNames.DisplayKey("spirit_vein_wyrm")));
        string ring = Lang.GetItemNameValue(ModContent.ItemType<FurnaceHeartRing>());
        string ringHint = cultivation.cultivationStage >= WanderingArtificer.RingStage
            ? Language.GetTextValue(prefix + "Available", ring)
            : Language.GetTextValue(prefix + "RealmRequirement", ring, CultivationStatusText.StageName(WanderingArtificer.RingStage));
        return "\n\n" + equipment + "\n" + ringHint;
    }

    private static string InscriptionShopHint(string npc, Player player)
    {
        (int item, string boss, CultivationStage stage) = npc switch
        {
            nameof(TribulationObserver) => (ModContent.ItemType<ThunderInscriptionNeedle>(),
                TribulationObserver.NeedleBoss, CultivationStage.None),
            nameof(ArchiveScrollSpirit) => (ModContent.ItemType<StarAbyssInscriptionNeedle>(),
                ArchiveScrollSpirit.NeedleBoss, CultivationStage.None),
            nameof(FallenHeavenMessenger) => (ModContent.ItemType<BrokenHeavenInscriptionNeedle>(),
                FallenHeavenMessenger.NeedleBoss, FallenHeavenMessenger.NeedleStage),
            _ => (0, null, CultivationStage.None)
        };
        if (item == 0 || player is not { active: true, dead: false, ghost: false } || !player.TryGetModPlayer<XianXiaPlayer>(out var cultivation))
            return "";

        const string prefix = "Mods.XianXia.TownGuidance.ShopStock.";
        string itemName = Lang.GetItemNameValue(item);
        bool bossDefeated = Downed(boss);
        bool realmMet = cultivation.cultivationStage >= stage;
        string bossName = Language.GetTextValue(CultivationBossNames.DisplayKey(boss));
        string hint = (bossDefeated, realmMet) switch
        {
            (true, true) => Language.GetTextValue(prefix + "Available", itemName),
            (true, false) => Language.GetTextValue(prefix + "RealmRequirement", itemName, CultivationStatusText.StageName(stage)),
            (false, true) => Language.GetTextValue(prefix + "BossRequirement", itemName, bossName),
            _ => Language.GetTextValue(prefix + "BossAndRealmRequirements", itemName, bossName, CultivationStatusText.StageName(stage))
        };
        return "\n\n" + hint;
    }

    private static string ReputationShopHint(string npc, Player player)
    {
        int item;
        CultivationStage stage;
        int reputation;
        switch (npc)
        {
            case nameof(ArchiveScrollSpirit):
                item = ModContent.ItemType<NascentSoulJadeBox>();
                stage = ArchiveScrollSpirit.JadeBoxStage;
                reputation = ArchiveScrollSpirit.JadeBoxReputation;
                break;
            case nameof(FallenHeavenMessenger):
                item = ModContent.ItemType<DaoSeveringRing>();
                stage = FallenHeavenMessenger.RingStage;
                reputation = FallenHeavenMessenger.RingReputation;
                break;
            default:
                return "";
        }
        if (player is not { active: true, dead: false, ghost: false } || !player.TryGetModPlayer<XianXiaPlayer>(out var cultivation))
            return "";

        const string prefix = "Mods.XianXia.TownGuidance.ShopStock.";
        string itemName = Lang.GetItemNameValue(item);
        bool realmMet = cultivation.cultivationStage >= stage;
        bool reputationMet = DownedBossSystem.HasSectReputation(reputation);
        int currentReputation = DownedBossSystem.SectReputation;
        string hint = (realmMet, reputationMet) switch
        {
            (true, true) => Language.GetTextValue(prefix + "Available", itemName),
            (true, false) => Language.GetTextValue(prefix + "ReputationRequirement", itemName, currentReputation, reputation),
            (false, true) => Language.GetTextValue(prefix + "RealmRequirement", itemName, CultivationStatusText.StageName(stage)),
            _ => Language.GetTextValue(prefix + "Requirements", itemName, CultivationStatusText.StageName(stage), currentReputation, reputation)
        };
        return "\n\n" + hint;
    }

    private static string CommissionHint(string npc, Player player)
    {
        var initial = GetInitialCommission(npc);
        if (initial == null || player is not { active: true, dead: false, ghost: false }
            || !player.TryGetModPlayer<XianXiaPlayer>(out _))
            return "";
        if (DownedBossSystem.ClaimedCommissions.Contains(initial.Id))
            return FollowupCommissions.Hint(npc, player);
        return "\n\n" + (Downed(initial.Boss)
            ? Language.GetTextValue(CommissionPrefix + "ReadyForClaim") + "\n" + InitialRewardPreview(initial)
            : InitialBlocked(npc, initial).ToString());
    }

    // Stable wire IDs, independent of NPC slot, mod load order and display language.
    internal byte CommissionContact => Name switch
    {
        nameof(HerbSectApprentice) => 1,
        nameof(WanderingArtificer) => 2,
        nameof(TribulationObserver) => 3,
        nameof(ArchiveScrollSpirit) => 4,
        nameof(FallenHeavenMessenger) => 5,
        _ => 0
    };

    internal bool InitialClaimed => DownedBossSystem.ClaimedCommissions.Contains(GetInitialCommission(Name).Id);

    internal static bool InitialCommissionReady(string npc)
    {
        var initial = GetInitialCommission(npc);
        return Downed(initial.Boss) && !DownedBossSystem.ClaimedCommissions.Contains(initial.Id);
    }

    internal static string InitialCommissionLedgerGuidance(Player player) => InitialCommissionLedgerGuidance(player, out _);

    internal static string NextLockedInitialCommission(Player player, out string contact)
    {
        contact = null;
        if (player == null || !player.active || player.dead || player.ghost)
            return "";
        foreach (string npc in CommissionOrder)
        {
            var initial = GetInitialCommission(npc);
            if (DownedBossSystem.ClaimedCommissions.Contains(initial.Id) || Downed(initial.Boss)) continue;
            contact = npc;
            string name = Language.GetTextValue($"Mods.XianXia.NPCs.{npc}.DisplayName");
            string boss = Language.GetTextValue(CultivationBossNames.DisplayKey(initial.Boss));
            return Language.GetTextValue(CommissionPrefix + "LedgerInitialLocked", name, boss);
        }
        return "";
    }

    internal static string InitialCommissionLedgerGuidance(Player player, out string contact)
    {
        contact = null;
        if (player == null || !player.active || player.dead || player.ghost)
            return "";
        foreach (string npc in CommissionOrder)
        {
            if (!InitialCommissionReady(npc)) continue;
            contact = npc;
            var initial = GetInitialCommission(npc);
            string name = Language.GetTextValue($"Mods.XianXia.NPCs.{npc}.DisplayName");
            return Language.GetTextValue(CommissionPrefix + "LedgerInitialReady", name, InitialRewardPreview(initial));
        }
        return "";
    }

    private static NetworkText InitialRewardPreview(InitialCommission initial) =>
        NetworkText.FromKey(CommissionPrefix + "InitialRewards", CommissionRewards.Describe(initial.Rewards), initial.Reputation);

    private static NetworkText InitialBlocked(string npc, InitialCommission initial) =>
        NetworkText.FromKey(CommissionPrefix + "InitialBlocked", NetworkText.FromKey(CommissionPrefix + npc + ".Locked",
            NetworkText.FromKey(CultivationBossNames.DisplayKey(initial.Boss))), InitialRewardPreview(initial));

    protected static bool TryRouteChat(string npc, out string chat)
    {
        if (!DownedBossSystem.OldHeavenDaoCoreDefeated)
        {
            chat = null;
            return false;
        }

        string dialogue = DownedBossSystem.ChosenRoute switch
        {
            DownedBossSystem.EndgameRoute.RebuildHeaven => "RebuildEnding",
            DownedBossSystem.EndgameRoute.SeverHeaven => "SeverEnding",
            DownedBossSystem.EndgameRoute.AcceptStarAbyss => "StarAbyssEnding",
            _ => null
        };
        chat = dialogue == null ? null : ServiceChat(npc, dialogue);
        return dialogue != null;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.TownFrameCount;
    }

    public override void SetDefaults()
    {
        NPC.townNPC = true;
        NPC.friendly = true;
        NPC.width = 18;
        NPC.height = 40;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 12;
        NPC.defense = 18;
        NPC.lifeMax = 250;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;
        AIType = NPCID.Guide;
    }


    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 10);
    }

    internal abstract (CultivationStage? Stage, int Item, string Boss) MoveInRequirements { get; }

    private static bool CanMoveInFromWorld(string boss) => boss == "spirit_vein_wyrm"
        ? DownedBossSystem.DownedSpiritVeinWyrm
        : boss != null && Downed(boss);

    private static bool MeetsPersonalMoveInRequirement(Player player, CultivationStage? stage, int item) =>
        player is { active: true, dead: false, ghost: false }
        && ((stage.HasValue && player.TryGetModPlayer<XianXiaPlayer>(out var cultivation)
                && cultivation.cultivationStage >= stage.Value)
            || (item != ItemID.None && player.HasItem(item)));

    internal bool CanMoveInFor(Player viewer)
    {
        var (stage, item, boss) = MoveInRequirements;
        return CanMoveInFromWorld(boss) || MeetsPersonalMoveInRequirement(viewer, stage, item);
    }

    public sealed override bool CanTownNPCSpawn(int numTownNPCs)
    {
        var (stage, item, boss) = MoveInRequirements;
        if (CanMoveInFromWorld(boss)) return true;
        foreach (Player player in Main.ActivePlayers)
            if (MeetsPersonalMoveInRequirement(player, stage, item)) return true;
        return false;
    }

    protected static XianXiaPlayer LocalCultivation =>
        Main.LocalPlayer is { active: true, dead: false, ghost: false } viewer
            && viewer.TryGetModPlayer<XianXiaPlayer>(out var cultivation) ? cultivation : null;


    protected static bool LocalAtStage(CultivationStage stage)
    {
        return LocalCultivation is { } cultivation && cultivation.cultivationStage >= stage;
    }

    protected static bool Downed(string bossId)
    {
        return DownedBossSystem.DownedBosses.Contains(bossId);
    }

    protected static void HideShopItem<T>(Item[] items) where T : ModItem
    {
        int type = ModContent.ItemType<T>();
        foreach (Item item in items)
        {
            if (item is not null && item.type == type)
            {
                item.TurnToAir();
            }
        }
    }

    protected static void AddTownBestiaryFlavor(BestiaryEntry bestiaryEntry, string key)
    {
        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement($"Mods.XianXia.Bestiary.{key}"));
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("LegacyInterface.28");
        button2 = Language.GetTextValue("Mods.XianXia.NPCs.Commission.Button");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton)
        {
            shopName = "Shop";
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Player player = Main.LocalPlayer;
            if (!CanReachCommission(player))
            {
                Main.npcChatText = Language.GetTextValue(CommissionPrefix + "Unavailable");
                return;
            }
            ModPacket packet = Mod.GetPacket();
            packet.Write(CommissionRequests.BoundClaim);
            short npc = (short)NPC.whoAmI;
            packet.Write(npc);
            packet.Write(CommissionRequests.Begin(player, npc));
            packet.Write(player.GetModPlayer<CommissionRewardPlayer>().WorldToken());
            packet.Write((byte)(CommissionContact | (InitialClaimed ? CommissionRequests.FollowupFlag : 0)));
            packet.Send();
            return;
        }

        Main.npcChatText = ClaimCommissionOnServer(Main.LocalPlayer).ToString();
    }

    protected virtual bool TryClaimCommission(Player player, out string text)
    {
        string npc = Name;
        var initial = GetInitialCommission(npc);
        if (initial == null)
        {
            text = CommissionText(CommissionPrefix + "Unavailable");
            return false;
        }
        if (DownedBossSystem.ClaimedCommissions.Contains(initial.Id))
            return ClaimFollowupCommission(player, out text);
        if (!Downed(initial.Boss))
        {
            commissionResponse = InitialBlocked(npc, initial);
            text = commissionResponse.ToString();
            return false;
        }
        bool claimed = ClaimCommission(player, initial.Id, initial.Reputation, CommissionPrefix + npc + ".Claimed", initial.Rewards);
        text = commissionResponse.ToString();
        return claimed;
    }

    protected bool ClaimFollowupCommission(Player player, out string text)
    {
        bool claimed = FollowupCommissions.TryClaim(player, NPC, Name, out commissionResponse);
        text = commissionResponse.ToString();
        return claimed;
    }

    internal bool CanInteractForCommission(Player player) =>
        Main.netMode != NetmodeID.MultiplayerClient && CanReachCommission(player);

    private bool CanReachCommission(Player player)
    {
        if (player == null || !player.active || player.dead || player.ghost
            || player.noItems || player.CCed || NPC == null || !NPC.active || player.talkNPC != NPC.whoAmI)
            return false;
        float distance = Microsoft.Xna.Framework.Vector2.DistanceSquared(player.Center, NPC.Center);
        return float.IsFinite(distance) && distance <= 600f * 600f;
    }

    protected bool ClaimCommission(Player player, string key, int reputation, string textKey, params (int Type, int Stack)[] rewards)
    {
        int missingSlots = CommissionRewards.MissingDeliverySlots(player, rewards.Length);
        if (missingSlots > 0)
        {
            CommissionText("Mods.XianXia.NPCs.Commission.RewardsBusy", missingSlots);
            return false;
        }
        if (!DownedBossSystem.TryClaimCommission(key, reputation))
        {
            CommissionText("Mods.XianXia.NPCs.Commission.AlreadyClaimed");
            return false;
        }

        NetworkText delivery = CommissionRewards.Deliver(player, NPC, rewards);
        CommissionText(textKey, reputation, DownedBossSystem.SectReputation, CommissionRewards.Describe(rewards), delivery);
        return true;
    }
}

[AutoloadHead]
public class HerbSectApprentice : CultivationTownNPC
{
    internal const CultivationStage FoundationPillStage = CultivationStage.QiCondensation;
    internal static bool CanBuyFoundationPill => LocalAtStage(FoundationPillStage);
    public override void SetDefaults() { base.SetDefaults(); NPC.defense = 15; }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPC.Happiness.SetBiomeAffection<ForestBiome>(AffectionLevel.Like);
        NPC.Happiness.SetBiomeAffection<JungleBiome>(AffectionLevel.Love);
        NPC.Happiness.SetBiomeAffection<DesertBiome>(AffectionLevel.Dislike);
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        AddTownBestiaryFlavor(bestiaryEntry, nameof(HerbSectApprentice));
    }

    internal override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
        (CultivationStage.QiAwakening, ModContent.ItemType<GreenwoodRoot>(), null);

    public override string GetChat()
    {
        if (TryRouteChat(nameof(HerbSectApprentice), out string routeChat)) return routeChat;
        XianXiaPlayer cultivation = LocalCultivation;
        if (cultivation is { spiritPressure: >= 70 })
        {
            return ServiceChat(nameof(HerbSectApprentice), "Pressure");
        }

        if (cultivation == null || cultivation.cultivationStage < CultivationStage.QiCondensation)
        {
            return ServiceChat(nameof(HerbSectApprentice), "Early");
        }

        return ServiceChat(nameof(HerbSectApprentice), "Ready");
    }

    public override void AddShops()
    {
        NPCShop shop = new(Type);
        shop.Add<AlchemyCauldron>();
        shop.Add<SpringReturnPill>();
        shop.Add<QiCondensingPill>();
        shop.Add<FoundationPill>();
        shop.Add<GreenwoodRoot>();
        shop.Add<SpiritwoodCharm>();
        shop.Add<QiGatheringPendant>();
        shop.Add<LowGradeSpiritStone>();
        shop.Add<SpiritHerbSeeds>();
        shop.Add<BlankSectScroll>();
        shop.Add<LightningAvoidanceRune>();
        shop.Add<SectLedger>();
        shop.Add<ClassPathManual>();
        shop.Register();
    }

    public override void ModifyActiveShop(string shopName, Item[] items)
    {
        if (!CanBuyFoundationPill)
        {
            HideShopItem<FoundationPill>(items);
        }
    }

}

[AutoloadHead]
public class WanderingArtificer : CultivationTownNPC
{
    internal const CultivationStage RingStage = CultivationStage.Foundation;
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPC.Happiness.SetBiomeAffection<UndergroundBiome>(AffectionLevel.Love);
        NPC.Happiness.SetBiomeAffection<ForestBiome>(AffectionLevel.Like);
        NPC.Happiness.SetBiomeAffection<OceanBiome>(AffectionLevel.Dislike);
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        AddTownBestiaryFlavor(bestiaryEntry, nameof(WanderingArtificer));
    }

    internal override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
        (null, ModContent.ItemType<FurnaceSlagIron>(), "spirit_vein_wyrm");

    public override string GetChat()
    {
        if (TryRouteChat(nameof(WanderingArtificer), out string routeChat)) return routeChat;
        if (!DownedBossSystem.DownedSpiritVeinWyrm)
        {
            return ServiceChat(nameof(WanderingArtificer), "Early");
        }

        if (!LocalAtStage(RingStage))
        {
            return ServiceChat(nameof(WanderingArtificer), "Foundation");
        }

        return ServiceChat(nameof(WanderingArtificer), "Ready");
    }

    public override void AddShops()
    {
        NPCShop shop = new(Type);
        shop.Add<ArtifactForge>();
        shop.Add<WoodgrainFlyingSword>();
        shop.Add<SpiritwoodCrossbow>();
        shop.Add<CloudpiercerFlyingSword>();
        shop.Add<GreenwoodArrayPlate>();
        shop.Add<FurnaceHeartRing>();
        shop.Add<ArtifactBlankShard>();
        shop.Add<FurnaceSlagIron>();
        shop.Add<LowGradeSpiritStone>();
        shop.Add<GreenwoodInscriptionNeedle>();
        shop.Add<FurnaceInscriptionNeedle>();
        shop.Add<InscriptionRemovalStone>();
        shop.Register();
    }

    public override void ModifyActiveShop(string shopName, Item[] items)
    {
        if (!DownedBossSystem.DownedSpiritVeinWyrm)
        {
            HideShopItem<CloudpiercerFlyingSword>(items);
            HideShopItem<GreenwoodArrayPlate>(items);
        }
        if (!LocalAtStage(RingStage))
        {
            HideShopItem<FurnaceHeartRing>(items);
        }
    }

}

[AutoloadHead]
public class TribulationObserver : CultivationTownNPC
{
    internal const CultivationStage ThunderStockStage = CultivationStage.Foundation;
    internal const string ResistingPillBoss = "tribulation_cloud_avatar";
    internal const string NeedleBoss = "thunder_marsh_jiao";
    public override void SetDefaults() { base.SetDefaults(); NPC.defense = 16; }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPC.Happiness.SetBiomeAffection<HallowBiome>(AffectionLevel.Like);
        NPC.Happiness.SetBiomeAffection<UndergroundBiome>(AffectionLevel.Dislike);
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        AddTownBestiaryFlavor(bestiaryEntry, nameof(TribulationObserver));
    }

    internal override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
        (CultivationStage.Foundation, ModContent.ItemType<TribulationCloudDew>(), null);

    public override string GetChat()
    {
        if (LocalCultivation is { } cultivation)
        {
            if (cultivation.tribulationTimer > 0)
                return ServiceChat(nameof(TribulationObserver), "Active");

            if (cultivation.CanRetryTribulation())
                return WithServiceHints(nameof(TribulationObserver), SectLedger.RetryTokenGuidance(cultivation.Player, includeRecipe: false));
        }

        if (TryRouteChat(nameof(TribulationObserver), out string routeChat)) return routeChat;

        if (!LocalAtStage(CultivationStage.Foundation))
        {
            return ServiceChat(nameof(TribulationObserver), "Early");
        }

        return ServiceChat(nameof(TribulationObserver), "Ready");
    }

    public override void AddShops()
    {
        NPCShop shop = new(Type);
        shop.Add<TribulationGauge>();
        shop.Add<TribulationResistingPill>();
        shop.Add<LightningWardJade>();
        shop.Add<ThunderTalismanArrayPlate>();
        shop.Add<SummonThunderCallingJade>();
        shop.Add<TribulationCloudDew>();
        shop.Add<LowGradeSpiritStone>();
        shop.Add<LightningAvoidanceRune>();
        shop.Add<TribulationTrainingToken>();
        shop.Add<ThunderInscriptionNeedle>();
        shop.Register();
    }

    public override void ModifyActiveShop(string shopName, Item[] items)
    {
        if (!LocalAtStage(ThunderStockStage))
        {
            HideShopItem<ThunderTalismanArrayPlate>(items);
            HideShopItem<SummonThunderCallingJade>(items);
        }
        if (!Downed(NeedleBoss))
        {
            HideShopItem<ThunderInscriptionNeedle>(items);
        }
        if (!Downed(ResistingPillBoss))
        {
            HideShopItem<TribulationResistingPill>(items);
        }
    }

}

[AutoloadHead]
public class ArchiveScrollSpirit : CultivationTownNPC
{
    internal const CultivationStage SwordWheelStage = CultivationStage.GoldenCore;
    internal const string NeedleBoss = "abyssal_star_womb";
    internal const CultivationStage JadeBoxStage = CultivationStage.GoldenCore;
    internal const int JadeBoxReputation = 80;
    public override void SetDefaults() { base.SetDefaults(); NPC.defense = 12; NPC.knockBackResist = 0.75f; NPC.lifeMax = 200; }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPC.Happiness.SetBiomeAffection<ForestBiome>(AffectionLevel.Like);
        NPC.Happiness.SetBiomeAffection<UndergroundBiome>(AffectionLevel.Dislike);
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        AddTownBestiaryFlavor(bestiaryEntry, nameof(ArchiveScrollSpirit));
    }

    internal override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
        (CultivationStage.GoldenCore, ModContent.ItemType<SectTrialToken>(), null);

    public override string GetChat()
    {
        if (TryRouteChat(nameof(ArchiveScrollSpirit), out string routeChat)) return routeChat;
        if (!LocalAtStage(CultivationStage.GoldenCore))
        {
            return ServiceChat(nameof(ArchiveScrollSpirit), "Early");
        }

        if (!Downed("formless_sword_soul"))
        {
            return ServiceChat(nameof(ArchiveScrollSpirit), "SwordSoul");
        }

        if (!DownedBossSystem.HasSectReputation(JadeBoxReputation))
        {
            return ServiceChat(nameof(ArchiveScrollSpirit), "Reputation");
        }

        return ServiceChat(nameof(ArchiveScrollSpirit), "Ready");
    }

    public override void AddShops()
    {
        NPCShop shop = new(Type);
        shop.Add<SectLedger>();
        shop.Add<ClassPathManual>();
        shop.Add<SectTrialToken>();
        shop.Add<OldHeavenDaoScroll>();
        shop.Add<FormlessSwordWheel>();
        shop.Add<NascentSoulJadeBox>();
        shop.Add<ArtifactBlankShard>();
        shop.Add<LowGradeSpiritStone>();
        shop.Add<BlankSectScroll>();
        shop.Add<StarAbyssInscriptionNeedle>();
        shop.Register();
    }

    public override void ModifyActiveShop(string shopName, Item[] items)
    {
        if (!LocalAtStage(SwordWheelStage))
            HideShopItem<FormlessSwordWheel>(items);
        if (!Downed(NeedleBoss))
        {
            HideShopItem<StarAbyssInscriptionNeedle>(items);
        }
        if (!LocalAtStage(JadeBoxStage) || !DownedBossSystem.HasSectReputation(JadeBoxReputation))
        {
            HideShopItem<NascentSoulJadeBox>(items);
        }
    }

}

[AutoloadHead]
public class FallenHeavenMessenger : CultivationTownNPC
{
    internal const string RouteFrameBoss = "moonbone_immortal";
    internal const string DecreeStockBoss = "heaven_tablet_guardian";
    internal const string NeedleBoss = "heaven_tablet_guardian";
    internal const CultivationStage NeedleStage = CultivationStage.SpiritSevering;
    internal const CultivationStage RingStage = CultivationStage.Tribulation;
    internal const int RingReputation = 160;
    public override void SetDefaults() { base.SetDefaults(); NPC.defense = 24; NPC.lifeMax = 300; NPC.knockBackResist = 0.6f; }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPC.Happiness.SetBiomeAffection<HallowBiome>(AffectionLevel.Love);
        NPC.Happiness.SetBiomeAffection<ForestBiome>(AffectionLevel.Dislike);
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        AddTownBestiaryFlavor(bestiaryEntry, nameof(FallenHeavenMessenger));
    }

    internal override (CultivationStage? Stage, int Item, string Boss) MoveInRequirements =>
        (CultivationStage.NascentSoul, ItemID.None, "heaven_tablet_guardian");

    public override string GetChat()
    {
        var viewer = Main.LocalPlayer;
        bool canReadProgress = LocalCultivation != null;
        if (TryRouteChat(nameof(FallenHeavenMessenger), out string routeChat))
            return canReadProgress ? routeChat + SectLedger.RouteRewardGuidance(DownedBossSystem.ChosenRoute, viewer) : routeChat;
        if (DownedBossSystem.ChosenRoute != DownedBossSystem.EndgameRoute.None)
            return ServiceChat(nameof(FallenHeavenMessenger), "RouteNeedsCore",
                Language.GetTextValue(EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute)));
        if (DownedBossSystem.OldHeavenDaoCoreDefeated)
        {
            string chat = ServiceChat(nameof(FallenHeavenMessenger), "CoreDefeated");
            return canReadProgress
                ? chat + SectLedger.RouteMaterialSourceHint(viewer) + SectLedger.RouteReadiness(viewer) : chat;
        }
        if (!LocalAtStage(CultivationStage.NascentSoul))
        {
            return ServiceChat(nameof(FallenHeavenMessenger), "Early");
        }

        if (!Downed("heaven_tablet_guardian"))
        {
            return ServiceChat(nameof(FallenHeavenMessenger), "Guardian");
        }

        if (!DownedBossSystem.HasSectReputation(RingReputation))
        {
            return ServiceChat(nameof(FallenHeavenMessenger), "Reputation");
        }

        return ServiceChat(nameof(FallenHeavenMessenger), "Ready");
    }

    public override void AddShops()
    {
        NPCShop shop = new(Type);
        shop.Add<HeavenDaoFragment>();
        shop.Add<BrokenHeavenDecree>();
        shop.Add<BrokenHeavenCrownSeal>();
        shop.Add<DaoSeveringRing>();
        shop.Add<LowGradeSpiritStone>();
        shop.Add<BrokenHeavenInscriptionNeedle>();
        shop.Add<HeavenDaoRouteHint>();
        shop.Add<EndgameRouteFrame>();
        shop.Register();
    }

    public override void ModifyActiveShop(string shopName, Item[] items)
    {
        if (!Downed(DecreeStockBoss))
        {
            HideShopItem<BrokenHeavenDecree>(items);
            HideShopItem<BrokenHeavenCrownSeal>(items);
        }
        if (!Downed(NeedleBoss) || !LocalAtStage(NeedleStage))
        {
            HideShopItem<BrokenHeavenInscriptionNeedle>(items);
        }
        if (!LocalAtStage(RingStage) || !DownedBossSystem.HasSectReputation(RingReputation))
        {
            HideShopItem<DaoSeveringRing>(items);
        }
        if (!Downed(RouteFrameBoss))
        {
            HideShopItem<EndgameRouteFrame>(items);
        }
    }

}
