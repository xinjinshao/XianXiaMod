using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using XianXia.Content.NPCs.Bosses;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Enemies;
using XianXia.Content.Projectiles;
using XianXia.Content.Tiles.Stations;

namespace XianXia.Common.Systems;

public sealed class LoopbackCompanionInput : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "companions.enabled"));

    public override bool PreItemCheck()
    {
        var audit = ModContent.GetInstance<LocalMultiplayerAuditSystem>();
        audit.ApplyCompanionInput(Player);
        audit.SetCloudBottleJumpControls(Player);
        audit.SetRarePetInput(Player);
        audit.SetRareDecorationPlacementInput(Player);
        return true;
    }

    public override void PostItemCheck() =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().CheckCompanionInput(Player);

    public override void SetControls() =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().SetCloudBottleJumpControls(Player);

    public override void PreUpdate() =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().BeginCloudBottleJumpInput(Player);

    public override void PostUpdate() =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().EndCloudBottleJumpInput(Player);

    public override void OnExtraJumpStarted(ExtraJump jump, ref bool playSound)
    {
        if (jump == ExtraJump.CloudInABottle)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().CountCloudBottleJump(Player);
    }

    public override void ModifyMaxStats(out StatModifier health, out StatModifier mana)
    {
        health = StatModifier.Default;
        mana = StatModifier.Default;
        mana.Base = 40;
    }
}

public sealed class LoopbackCompanionTarget : GlobalNPC
{
    internal const int Marker = 6040;
    internal const int MovingStep = 8;
    internal const int ReloadedMarker = 6090;
    internal const int CultivatorMarker = 6190;
    internal const int LarvaMarker = 6195;
    internal const int MoonboneMarker = 6196;
    internal const int ArchiveEchoMarker = 6197;
    internal const int ArchiveSoulMarker = 6198;
    internal const int CelestialPuppetMarker = 6199;
    internal const int CelestialPuppetContactMarker = 6200;
    internal const int IronShardMarker = 6201;
    internal const int IronShardNeighborMarker = 6202;
    internal const int IronShardContactMarker = 6203;
    internal const int JadeWormMarker = 6204;
    internal const int JadeWormContactMarker = 6205;
    internal const int TalismanBatMarker = 6206;
    internal const int GardenVineMarker = 6207;
    internal const int GardenVineParentMarker = 6208;
    internal const int CloudlingMarker = 6209;
    internal const int CloudlingParentMarker = 6210;
    internal const int SummonedSoulMarker = 6211;
    internal const int SummonedSoulParentMarker = 6212;
    internal const int SummonedPuppetParentMarker = 6213;
    internal const int SummonedShardParentMarker = 6214;
    internal const float PatrolSpeed = 2.5f;
    private const float PatrolHalfHeight = 100f;

    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "companions.enabled"));

    internal static bool IsTarget(NPC npc) => npc.type == NPCID.Paladin && (int)npc.ai[3] / 100 == Marker / 100;
    internal static bool IsReloadedTarget(NPC npc) => IsTarget(npc) && npc.ai[3] is >= ReloadedMarker and < ReloadedMarker + 5;
    internal static bool IsCultivator(NPC npc) =>
        npc.ModNPC is StarEclipsedCultivator && npc.ai[3] is >= CultivatorMarker and <= CultivatorMarker + 2;
    internal static bool IsLarva(NPC npc) => npc.ModNPC is StarAbyssLarva && npc.ai[3] == LarvaMarker;
    internal static bool IsMoonbone(NPC npc) => npc.ModNPC is MoonboneCultivator && npc.ai[3] == MoonboneMarker;
    internal static bool IsArchiveEcho(NPC npc) => npc.ModNPC is ScriptureArchiveEcho && npc.ai[3] == ArchiveEchoMarker;
    internal static bool IsArchiveSoul(NPC npc) => npc.ModNPC is ArchivedImmortalSoul && npc.ai[3] == ArchiveSoulMarker;
    internal static bool IsCelestialPuppet(NPC npc) => npc.ModNPC is CelestialPuppet
        && npc.ai[3] is CelestialPuppetMarker or CelestialPuppetContactMarker;
    internal static bool IsIronShard(NPC npc) => npc.ModNPC is IronShardSpirit
        && (npc.ai[3] is IronShardMarker or IronShardNeighborMarker or IronShardContactMarker
            || npc.ai[2] is IronShardMarker or IronShardContactMarker);
    internal static bool IsSummonedShardParent(NPC npc) =>
        npc.ModNPC is BlackFurnaceIronGolem && npc.ai[3] == SummonedShardParentMarker;
    internal static bool IsJadeWorm(NPC npc) => npc.ModNPC is ShatteredJadeWorm
        && npc.ai[3] is JadeWormMarker or JadeWormContactMarker;
    internal static bool IsTalismanBat(NPC npc) => npc.ModNPC is TalismanBat && npc.ai[3] == TalismanBatMarker;
    internal static bool IsGardenVine(NPC npc) => npc.ModNPC is HerbGardenVineSpirit && npc.ai[3] == GardenVineMarker;
    internal static bool IsGardenVineParent(NPC npc) =>
        npc.ModNPC is GreenwoodMedicineKingEcho && npc.ai[3] == GardenVineParentMarker;
    internal static bool IsCloudling(NPC npc) => npc.ModNPC is TribulationCloudling && npc.ai[3] == CloudlingMarker;
    internal static bool IsCloudlingParent(NPC npc) => npc.ModNPC is TribulationCloudAvatar && npc.ai[3] == CloudlingParentMarker;
    internal static bool IsSummonedSoul(NPC npc) => npc.ModNPC is ArchivedImmortalSoul && npc.ai[3] == SummonedSoulMarker;
    internal static bool IsSummonedSoulParent(NPC npc) => npc.ModNPC is MoonboneImmortal && npc.ai[3] == SummonedSoulParentMarker;
    internal static bool IsSummonedPuppetParent(NPC npc) =>
        npc.ModNPC is BrokenHeavenInspector && npc.ai[3] == SummonedPuppetParentMarker;

    public override bool? CanBeHitByProjectile(NPC npc, Projectile projectile) =>
        IsReloadedTarget(npc) && projectile.owner != 0 ? false : null;

    public override bool PreAI(NPC npc)
    {
        if (IsGardenVineParent(npc) || IsCloudlingParent(npc) || IsSummonedSoulParent(npc)
            || IsSummonedPuppetParent(npc) || IsSummonedShardParent(npc))
        {
            npc.velocity = Vector2.Zero;
            npc.damage = 0;
            npc.noGravity = true;
            return false;
        }
        if (IsCloudling(npc))
        {
            npc.velocity = Vector2.Zero;
            npc.damage = 0;
            return npc.ModNPC is TribulationCloudling { HasValidSummonTargetForShot: false };
        }
        if (IsTalismanBat(npc) || IsGardenVine(npc) || IsSummonedSoul(npc))
        {
            if (npc.ModNPC is HerbGardenVineSpirit { HasValidSummonTargetForShot: false }) return true;
            npc.Center = new Vector2(Main.spawnTileX * 16, (Main.spawnTileY - 70) * 16);
            npc.velocity = Vector2.Zero;
            return false;
        }
        if (IsJadeWorm(npc))
        {
            npc.noGravity = true;
            npc.damage = npc.ai[3] == JadeWormContactMarker ? npc.defDamage : 0;
            if (npc.velocity.LengthSquared() < 16f)
            {
                npc.Center = new Vector2(Main.spawnTileX * 16, (Main.spawnTileY - 70) * 16);
                npc.velocity = Vector2.Zero;
            }
            return true;
        }
        if (IsLarva(npc))
        {
            npc.noGravity = true;
            npc.damage = 0;
            if (npc.Center.X < Main.spawnTileX * 16 - 40f)
                npc.velocity = Vector2.Zero;
            return false;
        }
        if (IsMoonbone(npc) || IsArchiveEcho(npc) || IsArchiveSoul(npc) || IsCelestialPuppet(npc) || IsIronShard(npc))
        {
            if (IsIronShard(npc) && npc.ai[2] is IronShardMarker or IronShardContactMarker)
            {
                // Keep the summon lifecycle running when this fixture skips vanilla movement.
                if (!npc.ModNPC.PreAI()) return false;
            }
            npc.noGravity = true;
            bool contactTest = (IsCelestialPuppet(npc) && npc.ai[3] == CelestialPuppetContactMarker)
                || (IsIronShard(npc) && (npc.ai[3] == IronShardContactMarker || npc.ai[2] == IronShardContactMarker));
            npc.damage = contactTest ? npc.defDamage : 0;
            if (IsCelestialPuppet(npc) && npc.velocity.LengthSquared() < 90f
                && (npc.Center.X <= Main.spawnTileX * 16 - 40f || npc.Center.Y <= (Main.spawnTileY - 70) * 16 - 40f))
            {
                if (npc.Center.X <= Main.spawnTileX * 16 - 40f) npc.velocity.X = 0f;
                if (npc.Center.Y <= (Main.spawnTileY - 70) * 16 - 40f) npc.velocity.Y = 0f;
            }
            return false;
        }
        if (IsCultivator(npc))
        {
            npc.noGravity = true;
            npc.damage = 0;
            npc.dontTakeDamage = true;
            npc.velocity = Vector2.Zero;
            return false;
        }
        if (!IsTarget(npc)) return true;
        npc.noGravity = true;
        npc.damage = 0;
        npc.knockBackResist = 0;
        if (npc.ai[3] == Marker + MovingStep)
        {
            float direction = npc.velocity.Y < 0 ? -1f : 1f;
            float offset = npc.Center.Y - npc.ai[2];
            if (offset * direction >= PatrolHalfHeight)
            {
                direction = -direction;
                if (Main.netMode == NetmodeID.Server) npc.netUpdate = true;
            }
            npc.velocity = new Vector2(0, direction * PatrolSpeed);
        }
        else npc.velocity = Vector2.Zero;
        return false;
    }

    public override bool PreKill(NPC npc) => !IsTarget(npc);

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (IsTarget(npc) && damageDone > 0)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().RecordCompanionHit(npc, projectile);
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private int companionStep;
    private int companionArchivedIdentity = -1;
    private int companionObservations;
    private int companionStableFrames;
    private bool companionActionTaken;
    private bool companionAccessoryEquipped;
    private Item[] companionItems;
    private const int CompanionAccessorySlot = 3;
    private const int CompanionHotbarSlot = 7;
    private const int CompanionSavedItemSlot = 40;
    private bool companionInput, companionInputApplied, companionManaChecked, companionDeniedMana, companionExpectManaDenial;
    private int companionManaBefore, companionManaCost, companionPreviousSelection;
    private int companionPreviousMana;
    private Item companionPreviousItem;
    private Item companionCraftedItem;
    private int companionWorldProgress, companionWorldDeniedFrames;
    private bool companionExpectWorldDenial, companionWorldDenialVerified, companionWorldDenialReported;
    private bool companionExpectSlotDenial, companionSlotDenialVerified, companionMixedAccessory;
    private bool companionTargetSpawned, companionHitObserved, companionBurnObserved;
    private bool companionPatrolObserved;
    private bool companionWallConfirmed, companionWallRemoved;
    private int companionPositionFrames;
    private int companionPeerIdentity;
    private const int CompanionDesignatedTargetMarker = 6080;
    private const int CompanionDesignatedTargetStep = 38;
    private const int CompanionReloadedUseStep = 40;
    private const int CompanionCultivatorStep = 50;
    private const int CompanionLarvaStep = 56;
    private const int CompanionMoonboneStep = 58;
    private const int CompanionMoonboneHitStep = 60;
    private const int CompanionMoonboneWallStep = 62;
    private const int CompanionMoonboneRangeStep = 64;
    private const int CompanionArchiveEchoStep = 66;
    private const int CompanionArchiveEchoHitStep = 68;
    private const int CompanionArchiveSoulStep = 70;
    private const int CompanionArchiveSoulHitStep = 72;
    private const int CompanionArchiveSoulWallStep = 74;
    private const int CompanionCelestialPuppetStep = 76;
    private bool companionSummonedPuppet;
    private const int CompanionCelestialPuppetContactStep = 78;
    private const int CompanionCelestialPuppetWallStep = 80;
    private const int CompanionCelestialPuppetOpeningContactStep = 82;
    private const int CompanionCelestialPuppetShotHitStep = 84;
    private const int CompanionIronShardStep = 86;
    private bool companionSummonedShard;
    private const int CompanionIronShardReducedStep = 88;
    private const int CompanionIronShardContactStep = 90;
    private const int CompanionIronShardWallStep = 92;
    private const int CompanionJadeWormStep = 94;
    private const int CompanionJadeWormContactStep = 96;
    private const int CompanionJadeWormWallStep = 98;
    private bool companionJadeDashSeen;
    private bool companionJadeWallCancelled, companionJadeWallVerified, companionJadeRebuilding;
    private int companionJadeWarningFrames, companionJadeOverlapFrames;
    private bool companionIronNeighborsSpawned, companionIronSawBothNeighbors, companionIronDashSeen;
    private bool companionIronCancelled;
    private bool companionIronWallVerified, companionIronRebuilding;
    private int companionIronWarningFrames, companionIronOverlapFrames;
    private bool companionPuppetDash, companionPuppetJump, companionPuppetBolt;
    private bool companionPuppetOpeningWarning, companionPuppetJumpWarning;
    private Vector2 companionPuppetJumpAim;
    private bool companionPuppetChargeSeen;
    private bool companionPuppetCancelled, companionPuppetWallVerified, companionPuppetRebuilding;
    private int companionPuppetWarningFrames, companionPuppetOverlapFrames;
    private Vector2 companionPuppetAim, companionPuppetChargeOrigin;
    private int companionSoulMovementFrames, companionSoulWarningFrames;
    private Vector2 companionSoulAim;
    private bool companionSoulBolt, companionSoulCancelled;
    private bool companionSoulWallVerified, companionSoulRebuilding;
    private Vector2 companionEchoAim;
    private int companionEchoRays, companionEchoVolleys, companionEchoShieldFrames;
    private bool companionEchoPastLane;
    private int companionEchoWallFrames, companionEchoRebuildFrames;
    private bool companionEchoCancelled, companionEchoWallVerified, companionEchoRebuilding;
    private bool companionLockedAttackSpawned, companionLockedAttackWarned;
    private bool companionLarvaLeapt, companionLarvaSlowSeen;
    private bool companionMoonboneBolt, companionMoonboneDash, companionMoonbonePastLane, companionMoonboneClean;
    private bool companionAttackWallPlaced, companionMoonboneCancelled;
    private bool companionMoonboneBlockedVerified, companionMoonboneFreshWarning, companionMoonboneReturning;
    private int companionMoonboneWarningFrames, companionMoonboneRebuildFrames;
    private int companionLarvaPostLeapFrames;
    private const int CompanionCultivatorDodgeStep = 52;
    private const int CompanionCultivatorCoverStep = 54;
    private const int CompanionCultivatorLife = 400;
    private bool companionCultivatorReady, companionCultivatorWarned, companionCultivatorBolt;
    private bool companionCultivatorHurt, companionCultivatorDebuff;
    private bool companionCultivatorClean;
    private bool companionCultivatorWall, companionCultivatorNearWall;
    private const int CompanionWallOffset = 12;
    private const int CompanionWallRadius = 47;
    private const int CompanionWallWidth = 4;
    private Vector2? companionReturnPosition;

    internal void RecordCompanionHit(NPC target, Projectile projectile)
    {
        if (!IsCompanionInputPlayer(Main.LocalPlayer) || projectile.owner != Main.myPlayer) return;
        if (companionStep == CompanionDesignatedTargetStep && projectile.type == companionItems[0].shoot
            && target.ai[3] is CompanionDesignatedTargetMarker or CompanionDesignatedTargetMarker + 1)
        {
            // A newly synchronized NPC can be hit before this client has issued its test mark.
            if (!companionActionTaken) return;
            if (target.ai[3] != CompanionDesignatedTargetMarker + projectile.owner)
                FailWipe("an owner's spirit attacked the other player's marked target");
            else companionHitObserved = true;
            return;
        }
        bool reloaded = LoopbackCompanionTarget.IsReloadedTarget(target);
        int kind = reloaded ? 1 + (companionStep - CompanionReloadedUseStep) / 2 : companionStep / 4;
        int marker = reloaded ? LoopbackCompanionTarget.ReloadedMarker + kind - 1 : LoopbackCompanionTarget.Marker + companionStep;
        if (kind < 0 || kind >= companionItems.Length || target.ai[3] != marker) return;
        Item item = companionItems[kind];
        bool contact = item.ModItem is SmallArtifactPendant or FurnaceAshSpiritContract or CelestialPuppetToken;
        if (contact ? projectile.type != item.shoot : projectile.ModProjectile is not ContractSpiritBolt) return;
        if (companionStep == LoopbackCompanionTarget.MovingStep && System.Math.Abs(target.velocity.Y) < LoopbackCompanionTarget.PatrolSpeed)
            return;
        if (projectile.ModProjectile is CelestialPuppetSpirit && projectile.ai[1] <= 0)
        {
            FailWipe("the celestial puppet dealt contact damage outside its dash");
            return;
        }
        companionHitObserved = true;
    }

    private bool IsCompanionInputPlayer(Player player) => Main.netMode == NetmodeID.MultiplayerClient
        && player.whoAmI == Main.myPlayer && role == player.name && phase == Phase.Companions
        && Main.worldName == "SummonProbe";

    internal void ApplyCompanionInput(Player player)
    {
        if (!IsCompanionInputPlayer(player)) return;
        player.controlUseTile = false;
        player.controlUseItem = companionInput;
        if (!companionInput) return;
        companionInput = false;
        companionInputApplied = true;
        player.releaseUseItem = true;
        companionManaBefore = player.statMana;
        companionManaCost = player.GetManaCost(player.HeldItem);
    }

    internal void CheckCompanionInput(Player player)
    {
        if (!companionInputApplied || !IsCompanionInputPlayer(player)) return;
        companionInputApplied = false;
        int paid = companionManaBefore - player.statMana;
        if (companionExpectWorldDenial || companionExpectSlotDenial)
        {
            bool slotDenial = companionExpectSlotDenial;
            companionExpectSlotDenial = false;
            companionExpectWorldDenial = false;
            if (companionManaBefore != companionManaCost || paid != 0 || player.itemAnimation > 0
                || player.HasBuff(player.HeldItem.buffType))
            {
                FailWipe("a blocked spirit started using the item, paid mana, or applied its buff");
                return;
            }
            if (slotDenial) companionSlotDenialVerified = true;
            else companionWorldDenialVerified = true;
            return;
        }
        if (companionExpectManaDenial)
        {
            if (companionManaBefore != companionManaCost - 1 || paid != 0
                || player.itemAnimation > 0 || player.HasBuff(player.HeldItem.buffType))
            {
                FailWipe($"low-mana spirit attempt: mana={companionManaBefore}/{companionManaCost}, paid={paid}, animation={player.itemAnimation}, buff={player.HasBuff(player.HeldItem.buffType)}");
                return;
            }
            companionDeniedMana = true;
            Report($"Loopback companion mana denied {role} step={companionStep}");
            return;
        }
        if (companionManaBefore != companionManaCost || paid != companionManaCost || paid <= 0 || player.itemAnimation <= 0)
        {
            FailWipe($"the spirit item did not start one paid use (expected {companionManaCost}, paid {paid})");
            return;
        }
        companionManaChecked = true;
        Report($"Loopback companion mana paid {role} step={companionStep} mana={paid}");
    }

    private void CheckLiveCompanions(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, $"companion-{companionStep}.enabled"))) return;
        Player owner = Main.player[0], peer = Main.player[1];
        Player local = server ? null : Main.LocalPlayer;
        if (companionStep == HeavenCourtPopulationStep)
        {
            CheckHeavenCourtPopulation(server, owner, peer, local);
            return;
        }
        if (companionStep == TabletGuardSpawnStep)
        {
            CheckTabletGuardSpawn(server, owner, peer, local);
            return;
        }
        if (companionStep == TabletGuardPursuitStep)
        {
            CheckTabletGuardPursuit(server, owner, peer, local);
            return;
        }
        if (companionStep == TabletGuardPushStep)
        {
            CheckTabletGuardPush(server, owner, peer, local);
            return;
        }
        if (companionStep is >= RareLampVisualStart and <= RareLampVisualOn)
        {
            CheckRareLampVisual(server, owner, peer, local);
            return;
        }
        if (companionStep >= DecorationPlacementStart)
        {
            CheckRareDecorationPlacement(server, owner, peer, local);
            return;
        }
        if (companionStep >= SavedRarePetStep)
        {
            CheckSavedRarePetJoin(owner, peer, local);
            return;
        }
        if (companionStep is >= CompanionDecorationStep and <= DecorationPickupCleanup)
        {
            CheckRareDecorations(server, owner, peer);
            return;
        }
        if (companionStep >= CompanionRarePetStep)
        {
            CheckRarePets(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionRareVanityStep)
        {
            CheckCompanionRareVanity(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionCloudBottleJumpStep)
        {
            CheckCompanionAccessoryFlight(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionCloudBottleStep)
        {
            CheckCompanionCloudBottle(owner, peer, local);
            return;
        }
        if (companionStep is >= CompanionCloudlingStep and < CompanionSummonedSoulStep)
        {
            CheckCompanionCloudling(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionTalismanBatStep)
        {
            CheckCompanionSpiritBolt(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionLarvaStep)
        {
            CheckCompanionLockedAttack(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionCultivatorStep)
        {
            CheckCompanionCultivator(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionReloadedUseStep)
        {
            CheckReloadedCompanionUse(owner, peer, local);
            return;
        }
        if (companionStep >= CompanionDesignatedTargetStep)
        {
            CheckCompanionDesignatedTargets(owner, peer, local);
            return;
        }
        if (companionStep >= 31)
        {
            CheckCompanionOwnerLifecycle(owner, peer, local);
            return;
        }
        if (!owner.active || !peer.active || owner.dead || peer.dead) return;
        if (companionStep == companionItems.Length * 4)
        {
            CheckLiveCompanionBolts(local);
            return;
        }
        if (companionStep > companionItems.Length * 4)
        {
            CheckMixedCompanionSlots(owner, local);
            return;
        }
        int kind = companionStep / 4;
        Item item = companionItems[kind];
        int stage = companionStep % 4;
        bool worldLocked = kind >= 2 && stage == 0
            && !File.Exists(Path.Combine(Main.SavePath, $"companion-unlock-{companionStep}.enabled"));
        if (!SetCompanionWorldProgress(server, worldLocked ? kind - 1 : kind)) return;
        if (worldLocked)
        {
            CheckCompanionWorldDenial(owner, peer, local, item, kind);
            return;
        }
        int expectedOwnerCount = stage is 1 or 3 ? 0 : 1;
        int expectedPeerCount = stage == 3 ? 0 : 1;
        float slots = item.ModItem is ArchivedImmortalSoulContract ? 2f : 1f;
        bool combat = stage == 0;
        bool furnace = item.ModItem is FurnaceAshSpiritContract;
        NPC target = combat ? PrepareCompanionTarget(local) : null;
        if (combat && (target == null || !companionWallConfirmed && !CompanionPlayersInArena(owner, peer))) return;
        if (combat && local != null)
        {
            if (companionCraftedItem == null && !CraftCompanionItem(local, item)) return;
            item = companionCraftedItem;
        }
        bool movingTarget = companionStep == LoopbackCompanionTarget.MovingStep;
        if (movingTarget && target != null && System.Math.Abs(target.Center.Y - target.ai[2]) >= 80f)
            companionPatrolObserved = true;
        if (furnace && target != null && target.HasBuff(BuffID.OnFire3)) companionBurnObserved = true;
        if (server && stage == 1 && companionTargetSpawned)
        {
            UpdateCompanionCraftingStation(item, place: false);
            foreach (NPC fixture in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsTarget(fixture)) continue;
                fixture.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: fixture.whoAmI);
            }
            companionTargetSpawned = false;
        }
        if (local != null && slots == 2f && stage == 0 && !companionAccessoryEquipped)
        {
            if (local.maxMinions != 1 || !local.armor[CompanionAccessorySlot].IsAir)
            {
                FailWipe("the archived soul fixture needs one minion slot and a free accessory slot");
                return;
            }
            if (!CheckArchivedSoulCapacity(local, item)) return;
            local.armor[CompanionAccessorySlot] = new Item(ModContent.ItemType<NascentSoulCloneTalisman>());
            companionAccessoryEquipped = true;
            return;
        }
        int ownerCount = 0, peerCount = 0;
        bool allCanAct = true;
        Projectile attacker = null;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (combat && projectile.ModProjectile is ContractSpiritBolt && projectile.owner is 0 or 1)
                attacker = projectile;
            if (projectile.type != item.shoot) continue;
            if (projectile.owner == 0) ownerCount++;
            if (projectile.owner == 1) peerCount++;
            allCanAct &= projectile.ModProjectile is SmallArtifactSpirit { CanAct: true }
                && projectile.minion && projectile.minionSlots == slots;
            if (target != null && projectile.friendly && projectile.ModProjectile.CanHitNPC(target) != false)
                attacker = projectile;
        }

        if (++companionObservations % 180 == 1)
            Report($"Loopback companion state {role} step={companionStep} owner={ownerCount}/{owner.HasBuff(item.buffType)} peer={peerCount}/{peer.HasBuff(item.buffType)}");

        if (!companionActionTaken && local != null && (stage is 0 or 3 || local.whoAmI == 0))
        {
            int localCount = local.whoAmI == 0 ? ownerCount : peerCount;
            if (stage is 1 or 3)
            {
                local.ClearBuff(item.buffType);
                companionActionTaken = true;
            }
            else if (localCount == 0 && local.itemAnimation == 0 && item.ModItem.CanUseItem(local))
            {
                companionExpectManaDenial = stage == 0 && !companionDeniedMana;
                QueueCompanionInput(local, item, companionExpectManaDenial ? 1 : 0);
                if (companionExpectManaDenial) return;
                companionActionTaken = true;
                return;
            }
        }

        if (!allCanAct || ownerCount != expectedOwnerCount || peerCount != expectedPeerCount)
        {
            companionStableFrames = 0;
            return;
        }
        if (local != null)
        {
            bool shouldHaveCompanion = (local.whoAmI == 0 ? expectedOwnerCount : expectedPeerCount) == 1;
            if (local.HasBuff(item.buffType) != shouldHaveCompanion
                || item.ModItem.CanUseItem(local) == shouldHaveCompanion
                || (stage == 0 || stage == 2 && local.whoAmI == 0) && !companionManaChecked)
            {
                companionStableFrames = 0;
                return;
            }
        }
        if (combat && !CheckCompanionWall(server, target, attacker)) return;
        // Observe longer than the projectile's initial lifetime to prove buff upkeep.
        if (++companionStableFrames < 240) return;
        if (combat)
        {
            if (target == null || (server ? target.life >= target.lifeMax : !companionHitObserved)
                || furnace && !companionBurnObserved || movingTarget && !companionPatrolObserved) return;
            if (local != null)
            {
                if (!ReferenceEquals(local.inventory[CompanionHotbarSlot], companionCraftedItem))
                {
                    FailWipe("the crafted spirit item changed before it could be kept for the save");
                    return;
                }
                local.inventory[CompanionSavedItemSlot + kind] = companionCraftedItem;
                local.inventory[CompanionHotbarSlot] = new Item();
            }
            Report($"Loopback companion combat {role} step={companionStep} life={target.life} burn={companionBurnObserved} patrol={companionPatrolObserved}");
        }
        Report($"Loopback companions {role} step={companionStep} owner={ownerCount} peer={peerCount}");
        companionCraftedItem = null;
        companionStep++;
        companionStableFrames = 0;
        companionActionTaken = false;
        companionManaChecked = companionDeniedMana = false;
        companionHitObserved = companionBurnObserved = companionPatrolObserved = false;
        companionWallConfirmed = companionWallRemoved = false;
        companionWorldDenialVerified = companionWorldDenialReported = false;
        companionWorldDeniedFrames = 0;
        if (local != null && companionReturnPosition is { } returnPosition)
        {
            PinCompanionPlayer(local, returnPosition);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            companionReturnPosition = null;
        }
        if (companionStep != companionItems.Length * 4) return;
        if (local != null)
        {
            if (companionAccessoryEquipped) local.armor[CompanionAccessorySlot].TurnToAir();
        }
    }

    private bool SetCompanionWorldProgress(bool server, int level)
    {
        var expected = (level >= 2, level >= 3, level >= 4, level >= 5);
        if (server && companionWorldProgress != level)
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) = expected;
            companionWorldProgress = level;
            NetMessage.SendData(MessageID.WorldData);
        }
        return (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord) == expected;
    }

    private void CheckCompanionWorldDenial(Player owner, Player peer, Player local, Item item, int kind)
    {
        if (companionWorldDenialReported) return;
        string reason = kind switch
        {
            2 => "RequiresHardmode",
            3 => "RequiresPlantera",
            4 => "RequiresGolem",
            _ => "RequiresMoonLord"
        };
        if (owner.HasBuff(item.buffType) || peer.HasBuff(item.buffType)
            || SpiritSummonRequirements.HasOwnedSpirit(owner, item.shoot) || SpiritSummonRequirements.HasOwnedSpirit(peer, item.shoot))
        {
            FailWipe("a world-locked spirit was created before the progress update");
            return;
        }
        if (local != null && !companionWorldDenialVerified)
        {
            if (local.itemAnimation != 0 || companionExpectWorldDenial) return;
            if (item.ModItem is not SpiritContractItem contract || contract.CanUseItem(local)
                || contract.CurrentSummonBlocker(local) != Language.GetTextValue($"Mods.XianXia.SpiritSummon.{reason}"))
            {
                FailWipe($"the locked spirit did not show the expected gate {reason}");
                return;
            }
            companionExpectWorldDenial = true;
            QueueCompanionInput(local, item, 0);
            return;
        }
        if (++companionWorldDeniedFrames < 60) return;
        companionWorldDenialReported = true;
        Report($"Loopback companion world denied {role} step={companionStep} gate={reason}");
    }

    private void QueueCompanionInput(Player player, Item item, int missingMana)
    {
        RememberCompanionInput(player);
        if (!ReferenceEquals(player.inventory[CompanionHotbarSlot], item))
            player.inventory[CompanionHotbarSlot] = item.Clone();
        player.selectedItem = CompanionHotbarSlot;
        player.manaRegenDelay = 120;
        player.statMana = player.GetManaCost(player.HeldItem) - missingMana;
        companionInput = true;
    }

    private void RememberCompanionInput(Player player)
    {
        if (companionPreviousItem == null)
        {
            companionPreviousItem = player.inventory[CompanionHotbarSlot];
            companionPreviousSelection = player.selectedItem;
            companionPreviousMana = player.statMana;
        }
    }

    private static int CompanionCraftingStation(Item item) => item.ModItem switch
    {
        StarAbyssLarvaContract => ModContent.TileType<StarPatternCauldronTile>(),
        NascentSoulCloneTalisman => ModContent.TileType<SectTrialAltarTile>(),
        CelestialPuppetToken => ModContent.TileType<HeavenFireFurnaceTile>(),
        ArchivedImmortalSoulContract => ModContent.TileType<DaoSeveringAltarTile>(),
        _ => ModContent.TileType<ArtifactForgeTile>()
    };

    private bool CraftCompanionItem(Player player, Item item)
    {
        if (!player.inventory[CompanionSavedItemSlot + companionStep / 4].IsAir)
        {
            FailWipe("a reserved slot for the crafted spirit save is occupied");
            return false;
        }
        bool furnace = item.ModItem is FurnaceAshSpiritContract;
        player.AdjTiles();
        if (!player.adjTile[CompanionCraftingStation(item)] || furnace && !player.adjTile[TileID.WorkBenches])
            return false;
        const int stoneSlot = 8, materialSlot = 9, firstEmber = 10, secondEmber = 11;
        RememberCompanionInput(player);
        var previous = (player.inventory[stoneSlot], player.inventory[materialSlot], player.inventory[firstEmber], player.inventory[secondEmber]);
        player.inventory[CompanionHotbarSlot] = new Item();
        player.inventory[stoneSlot] = new Item(ModContent.ItemType<LowGradeSpiritStone>(), item.ModItem switch
        {
            FurnaceAshSpiritContract => 18,
            StarAbyssLarvaContract => 16,
            NascentSoulCloneTalisman => 20,
            CelestialPuppetToken => 24,
            ArchivedImmortalSoulContract => 36,
            _ => 8
        });
        player.inventory[materialSlot] = item.ModItem switch
        {
            FurnaceAshSpiritContract => new Item(ModContent.ItemType<FurnaceSlagIron>(), 16),
            StarAbyssLarvaContract => new Item(ModContent.ItemType<StarEclipseCrystal>(), 8),
            NascentSoulCloneTalisman => new Item(ModContent.ItemType<BrokenSwordIntent>(), 8),
            CelestialPuppetToken => new Item(ModContent.ItemType<HeavenTabletSeal>()),
            ArchivedImmortalSoulContract => new Item(ModContent.ItemType<Moonbone>(), 20),
            _ => new Item(ItemID.FallenStar, 3)
        };
        try
        {
            player.inventory[firstEmber] = item.ModItem switch
            {
                StarAbyssLarvaContract => new Item(ModContent.ItemType<StarAbyssMembrane>(), 8),
                NascentSoulCloneTalisman => new Item(ModContent.ItemType<TornScrollPage>(), 12),
                CelestialPuppetToken => new Item(ModContent.ItemType<HeavenDaoFragment>(), 12),
                ArchivedImmortalSoulContract => new Item(ModContent.ItemType<ArchiveRemnantLight>(), 8),
                _ => new Item()
            };
            if (furnace)
            {
                int ember = ModContent.ItemType<OldFurnaceEmber>();
                player.inventory[secondEmber] = new Item();
                if (!CraftStarterItem(player, ember, firstEmber) || !CraftStarterItem(player, ember, secondEmber)) return false;
                if (player.inventory[stoneSlot].stack != 12 || player.inventory[materialSlot].stack != 8)
                {
                    FailWipe("crafting both embers did not consume six spirit stones and eight slag");
                    return false;
                }
            }
            if (!CraftStarterItem(player, item.type, CompanionHotbarSlot)) return false;
            if (!player.inventory[stoneSlot].IsAir || !player.inventory[materialSlot].IsAir
                || !player.inventory[firstEmber].IsAir || furnace && !player.inventory[secondEmber].IsAir)
            {
                FailWipe("the companion recipe did not consume the supplied materials");
                return false;
            }
            companionCraftedItem = player.inventory[CompanionHotbarSlot];
            Report(item.ModItem switch
            {
                FurnaceAshSpiritContract => $"Loopback crafted furnace contract {role} stones=18 slag=16 embers=2",
                StarAbyssLarvaContract => $"Loopback crafted Star Abyss contract {role} crystals=8 membranes=8 stones=16",
                NascentSoulCloneTalisman => $"Loopback crafted Nascent Soul talisman {role} sword=8 pages=12 stones=20",
                CelestialPuppetToken => $"Loopback crafted Celestial Puppet token {role} seal=1 fragments=12 stones=24",
                ArchivedImmortalSoulContract => $"Loopback crafted Archived Soul contract {role} moonbone=20 remnant=8 stones=36",
                _ => $"Loopback crafted companion pendant {role} stones=8 stars=3"
            });
            return true;
        }
        finally
        {
            (player.inventory[stoneSlot], player.inventory[materialSlot], player.inventory[firstEmber], player.inventory[secondEmber]) = previous;
        }
    }

    private bool UpdateCompanionCraftingStation(Item item, bool place)
    {
        int station = CompanionCraftingStation(item);
        var data = TileObjectData.GetTileData(station, 0);
        bool bench = item.ModItem is FurnaceAshSpiritContract;
        int left = Main.spawnTileX - 2;
        int width = bench ? 6 : data.Width;
        int height = data.Height + 1;
        for (int x = left; x < left + width; x++)
        for (int y = CompanionWallY; y < CompanionWallY + height; y++)
        {
            if (!place) Main.tile[x, y].ClearEverything();
            else if (Main.tile[x, y].HasTile)
            {
                FailWipe("the companion crafting fixture needs empty space for its stations");
                return false;
            }
        }
        if (place)
        {
            int ground = CompanionWallY + height - 1;
            for (int x = left; x < left + width; x++)
                Main.tile[x, ground].ResetToType(TileID.Stone);
            if (!WorldGen.PlaceObject(left + data.Origin.X, CompanionWallY + data.Origin.Y, station)
                || bench && !WorldGen.PlaceObject(left + 4, ground - 1, TileID.WorkBenches))
            {
                FailWipe("the companion crafting fixture could not place its stations");
                return false;
            }
        }
        NetMessage.SendTileSquare(-1, left, CompanionWallY, width, height);
        return true;
    }

    private static int CompanionWallX => Main.spawnTileX + CompanionWallOffset;
    private static int CompanionWallY => Main.spawnTileY - 70;

    private static bool CompanionPlayersInArena(Player owner, Player peer)
    {
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        return Vector2.DistanceSquared(owner.Center, origin) < 64f * 64f
            && Vector2.DistanceSquared(peer.Center, origin) < 64f * 64f;
    }

    private bool CheckCompanionWall(bool server, NPC target, Projectile attacker)
    {
        if (!companionWallConfirmed)
        {
            Vector2 anchor = new(Main.spawnTileX * 16, CompanionWallY * 16);
            if (Collision.CanHitLine(anchor, 1, 1, target.position, target.width, target.height))
            {
                FailWipe("the companion wall did not obstruct the target");
                return false;
            }
            if (attacker != null || target.life != target.lifeMax)
            {
                FailWipe($"a spirit attacked through the companion wall: step={companionStep}, owner={attacker?.owner}, projectile={attacker?.Center}, target={target.Center}, life={target.life}/{target.lifeMax}");
                return false;
            }
            if (++companionStableFrames < 120) return false;
            companionWallConfirmed = true;
            companionStableFrames = 0;
            Report($"Loopback companion wall blocked {role} step={companionStep} life={target.life}");
        }
        if (server && !companionWallRemoved && File.Exists(Path.Combine(Main.SavePath, $"companion-open-{companionStep}.enabled")))
        {
            SetCompanionWall(false);
            companionWallRemoved = true;
        }
        return !Main.tile[CompanionWallX, CompanionWallY].HasTile;
    }

    private NPC PrepareCompanionTarget(Player local, int? reloadedMarker = null)
    {
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        if (local != null && (reloadedMarker == null || local.whoAmI == 0))
        {
            bool firstFrame = companionReturnPosition == null;
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, origin + new Vector2(local.whoAmI * 32, 0));
            if (firstFrame || ++companionPositionFrames % 10 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }

        int marker = reloadedMarker ?? LoopbackCompanionTarget.Marker + companionStep;
        if (local == null)
        {
            foreach (NPC other in Main.ActiveNPCs)
            {
                if (LoopbackCompanionTarget.IsTarget(other) || !other.CanBeChasedBy()
                    || Vector2.DistanceSquared(other.Center, origin) > 1200f * 1200f) continue;
                other.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: other.whoAmI);
            }
        }
        if (local == null && !companionTargetSpawned)
        {
            if (reloadedMarker == null)
            {
                if (!UpdateCompanionCraftingStation(companionItems[companionStep / 4], place: true)) return null;
                for (int x = CompanionWallX; x < CompanionWallX + CompanionWallWidth; x++)
                for (int offset = -CompanionWallRadius; offset <= CompanionWallRadius; offset++)
                {
                    if (!Main.tile[x, CompanionWallY + offset].HasTile) continue;
                    FailWipe("the companion wall fixture needs an empty tile area");
                    return null;
                }
            }
            Vector2 targetPosition = origin + new Vector2(reloadedMarker == null ? 420 : 340, 0);
            int index = NPC.NewNPC(Main.player[0].GetSource_FromThis(), (int)targetPosition.X, (int)targetPosition.Y,
                NPCID.Paladin, ai2: targetPosition.Y, ai3: marker);
            if (index >= Main.maxNPCs) return null;
            NPC target = Main.npc[index];
            target.Center = targetPosition;
            target.netUpdate = true;
            if (reloadedMarker == null) SetCompanionWall(true);
            companionTargetSpawned = true;
        }
        if (reloadedMarker == null && !companionWallConfirmed && !Main.tile[CompanionWallX, CompanionWallY].HasTile) return null;
        foreach (NPC npc in Main.ActiveNPCs)
            if (LoopbackCompanionTarget.IsTarget(npc) && npc.ai[3] == marker) return npc;
        return null;
    }

    private static void SetCompanionWall(bool active)
    {
        for (int x = CompanionWallX; x < CompanionWallX + CompanionWallWidth; x++)
        for (int y = CompanionWallY - CompanionWallRadius; y <= CompanionWallY + CompanionWallRadius; y++)
        {
            if (active) Main.tile[x, y].ResetToType(TileID.Stone);
            else Main.tile[x, y].ClearTile();
        }
        NetMessage.SendTileSquare(-1, CompanionWallX, CompanionWallY - CompanionWallRadius, CompanionWallWidth, CompanionWallRadius * 2 + 1);
    }

    private static void PinCompanionPlayer(Player player, Vector2 center)
    {
        player.Center = center;
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(player.position.Y / 16);
    }

    private void CheckLiveCompanionBolts(Player local)
    {
        int ranged = ModContent.ProjectileType<SpiritBoltProjectile>();
        int generic = ModContent.ProjectileType<SpiritBolt>();
        int contract = ModContent.ProjectileType<ContractSpiritBolt>();
        if (local != null && !companionActionTaken)
        {
            companionActionTaken = true;
            Vector2 position = new(local.Center.X, (Main.spawnTileY - 30) * 16);
            foreach (int type in new[] { ranged, generic, contract })
                Projectile.NewProjectile(local.GetSource_FromThis(), position, Vector2.UnitX, type, 10, 0f, local.whoAmI);
            return;
        }

        int ownerMask = 0, peerMask = 0;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            int bit = projectile.type == ranged ? 1 : projectile.type == generic ? 2 : projectile.type == contract ? 4 : 0;
            if (bit == 0 || projectile.timeLeft > 150 || !projectile.friendly
                || projectile.ModProjectile.CanDamage() == false) continue;
            if (projectile.DamageType != (bit == 4 ? DamageClass.Summon : DamageClass.Ranged))
            {
                FailWipe("a synchronized spirit bolt changed damage class");
                return;
            }
            if (projectile.owner == 0) ownerMask |= bit;
            if (projectile.owner == 1) peerMask |= bit;
        }
        if (ownerMask != 7 || peerMask != 7) return;
        Report($"Loopback spirit bolts {role} owner=3 peer=3");
        companionActionTaken = false;
        companionStep++;
    }

    private void CheckMixedCompanionSlots(Player owner, Player local)
    {
        int stage = companionStep - companionItems.Length * 4 - 1;
        Item pendant = companionItems[0], ash = companionItems[1], archived = companionItems[5];
        int expectedCount = stage switch { 0 or 3 => 1, 5 => 0, _ => 2 };
        float expectedSlots = stage switch { 0 or 3 => 2f, 5 => 0f, _ => 3f };
        int expectedTypeMask = stage switch { 0 or 3 => 1, 4 => 5, 5 => 0, _ => 3 };
        int count = 0, typeMask = 0;
        Projectile archivedSpirit = null;
        float slots = 0;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is not SmallArtifactSpirit spirit) continue;
            if (projectile.owner != owner.whoAmI)
            {
                FailWipe("the observing player received an unexpected spirit during the mixed slot audit");
                return;
            }
            if (!spirit.CanAct) return;
            count++;
            slots += projectile.minionSlots;
            if (projectile.type == archived.shoot) archivedSpirit = projectile;
            typeMask |= projectile.type == archived.shoot ? 1 : projectile.type == pendant.shoot ? 2 : projectile.type == ash.shoot ? 4 : 8;
        }

        bool localOwner = local == owner;
        if (localOwner && !companionMixedAccessory)
        {
            if (owner.maxMinions != 1 || !owner.armor[CompanionAccessorySlot].IsAir)
            {
                FailWipe("mixed slot audit needs a one-slot player and a free accessory slot");
                return;
            }
            EquipMixedAccessory(archived.Clone());
            companionMixedAccessory = true;
            return;
        }
        if (localOwner && !companionActionTaken)
        {
            if (stage == 4 && owner.armor[CompanionAccessorySlot].type == ItemID.PygmyNecklace)
            {
                EquipMixedAccessory(archived.Clone());
                return;
            }
            if (owner.maxMinions != 3 || owner.itemAnimation != 0) return;
            if (stage is 3 or 5)
            {
                if (stage == 3) owner.ClearBuff(pendant.buffType);
                else
                {
                    owner.ClearBuff(ash.buffType);
                    owner.ClearBuff(archived.buffType);
                }
            }
            else
            {
                Item candidate = stage == 0 ? archived : stage == 1 ? pendant : ash;
                if (stage == 2)
                {
                    string blocked = Language.GetTextValue("Mods.XianXia.SpiritSummon.SlotsFull", 1f, 0f);
                    if (owner.slotsMinions != 3f || ash.ModItem.CanUseItem(owner)
                        || ((SpiritContractItem)ash.ModItem).CurrentSummonBlocker(owner) != blocked)
                    {
                        FailWipe("the third spirit did not report a full mixed minion capacity");
                        return;
                    }
                    companionExpectSlotDenial = true;
                }
                else if (!candidate.ModItem.CanUseItem(owner)) return;
                companionExpectManaDenial = false;
                QueueCompanionInput(owner, candidate, 0);
            }
            companionActionTaken = true;
            return;
        }
        if (localOwner && stage == 3 && companionActionTaken && count == 1 && typeMask == 1
            && owner.armor[CompanionAccessorySlot].type == archived.type)
        {
            EquipMixedAccessory(new Item(ItemID.PygmyNecklace));
            return;
        }

        int expectedAccessory = stage == 3 ? ItemID.PygmyNecklace : archived.type;
        int expectedDamage = stage == 3 ? archived.damage : archived.damage * 118 / 100;
        int expectedCapacity = stage == 3 ? 2 : 3;
        if (count != expectedCount || slots != expectedSlots || typeMask != expectedTypeMask
            || stage != 5 && owner.armor[CompanionAccessorySlot].type != expectedAccessory
            || localOwner && (owner.maxMinions != expectedCapacity || owner.slotsMinions != slots
                || archivedSpirit != null && archivedSpirit.damage != expectedDamage || stage == 2 && !companionSlotDenialVerified
                || (stage is 0 or 1 or 4) && !companionManaChecked))
        {
            companionStableFrames = 0;
            return;
        }
        if (++companionStableFrames < 60) return;
        if (stage == 0) companionArchivedIdentity = archivedSpirit.identity;
        if (archivedSpirit != null && archivedSpirit.identity != companionArchivedIdentity)
        {
            FailWipe("equipment changes replaced the existing archived spirit");
            return;
        }
        if (stage is 3 or 4)
            Report($"Loopback spirit equipment {role} step={stage} same spirit; accessory={(stage == 3 ? "necklace" : "contract")}");
        Report($"Loopback mixed spirit slots {role} step={stage} count={count} slots={slots:0} types={typeMask}");
        companionStableFrames = 0;
        companionActionTaken = companionManaChecked = false;
        companionStep++;
        if (stage != 5) return;
        if (local != null)
        {
            if (companionMixedAccessory && localOwner) EquipMixedAccessory(new Item());
            local.inventory[CompanionHotbarSlot] = companionPreviousItem;
            local.selectedItem = companionPreviousSelection;
            local.statMana = companionPreviousMana;
            companionPreviousItem = null;
        }

        void EquipMixedAccessory(Item accessory)
        {
            owner.armor[CompanionAccessorySlot] = accessory;
            NetMessage.SendData(MessageID.SyncEquipment, number: owner.whoAmI,
                number2: PlayerItemSlotID.Armor0 + CompanionAccessorySlot);
        }
    }

    private void CheckCompanionOwnerLifecycle(Player owner, Player peer, Player local)
    {
        if (companionStep >= 33 && role == "Reader0" && Main.myPlayer != 0)
        {
            FailWipe("the reconnect did not reuse the departing player's server slot");
            return;
        }
        bool departing = companionStep == 32;
        bool ownerDead = companionStep == 35;
        bool bothSummoned = companionStep is 31 or 34 or 37;
        if (ownerDead && local == owner && !companionActionTaken)
        {
            companionActionTaken = true;
            owner.KillMe(PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral("Loopback spirit owner death")), 9999, 0);
        }
        if (!peer.active || peer.dead || (departing ? owner.active : !owner.active || owner.dead != ownerDead)) return;
        Item pendant = companionItems[0];
        int ownerCount = 0, peerCount = 0;
        int peerIdentity = -1;
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.type != pendant.shoot) continue;
            if (projectile.owner == 0) ownerCount++;
            else if (projectile.owner == 1)
            {
                peerCount++;
                peerIdentity = projectile.identity;
            }
            if (projectile.ModProjectile is not SmallArtifactSpirit { CanAct: true }) return;
        }

        if (local != null && bothSummoned && !companionActionTaken && (companionStep == 31 || Main.myPlayer == 0))
        {
            if (local.itemAnimation != 0 || !pendant.ModItem.CanUseItem(local)) return;
            if (companionStep == 34)
            {
                RememberCompanionInput(local);
                companionCraftedItem = local.inventory[CompanionSavedItemSlot];
                local.inventory[CompanionSavedItemSlot] = new Item();
                local.inventory[CompanionHotbarSlot] = companionCraftedItem;
            }
            if (companionStep is 34 or 37) pendant = companionCraftedItem;
            QueueCompanionInput(local, pendant, 0);
            companionActionTaken = true;
            return;
        }

        if (ownerCount != (bothSummoned ? 1 : 0) || peerCount != 1
            || local != null && (local.HasBuff(pendant.buffType) != (Main.myPlayer == 1 || bothSummoned)
                || (companionStep == 31 || bothSummoned && Main.myPlayer == 0) && !companionManaChecked
                || (companionStep is 33 or 36) && Main.myPlayer == 0 && local.slotsMinions != 0f))
        {
            companionStableFrames = 0;
            return;
        }
        if (companionPeerIdentity >= 0 && companionPeerIdentity != peerIdentity)
        {
            FailWipe("the observer's spirit was replaced during the owner lifecycle test");
            return;
        }
        if (++companionStableFrames < 60) return;

        if (local != null && companionStep is 31 or 33)
        {
            for (int i = 0; i < companionItems.Length; i++)
            {
                Item item = local.inventory[CompanionSavedItemSlot + i];
                if (item.type == companionItems[i].type && item.stack == 1) continue;
                FailWipe("the saved character does not carry all six crafted spirit items");
                return;
            }
            if (companionStep == 31)
            {
                var file = Main.ActivePlayerFileData;
                if (file.IsCloudSave || file.Player != local
                    || Path.GetFullPath(file.Path) != Path.GetFullPath(Path.Combine(Main.SavePath, "Players", $"{role}.plr")))
                {
                    FailWipe("the companion audit cannot save outside its isolated character path");
                    return;
                }
                var activeToken = local.inventory[CompanionHotbarSlot];
                try
                {
                    local.inventory[CompanionHotbarSlot] = companionPreviousItem;
                    Player.SavePlayer(file);
                }
                finally { local.inventory[CompanionHotbarSlot] = activeToken; }
                Report($"Loopback crafted spirits saved {role} count={companionItems.Length}");
            }
            else if (Main.myPlayer == 0)
                Report($"Loopback crafted spirits reloaded {role} count={companionItems.Length}");
        }

        companionPeerIdentity = peerIdentity;
        string scenario = companionStep <= 34 ? "reconnect" : "respawn";
        Report($"Loopback spirit {scenario} {role} step={companionStep} owner={ownerCount} peer={peerCount}");
        companionStableFrames = 0;
        companionActionTaken = companionManaChecked = false;
        companionStep++;
        if (companionStep != 38) return;
        if (local != null && companionPreviousItem != null)
        {
            if (companionCraftedItem != null)
                local.inventory[CompanionSavedItemSlot] = companionCraftedItem;
            local.inventory[CompanionHotbarSlot] = companionPreviousItem;
            local.selectedItem = companionPreviousSelection;
            local.statMana = companionPreviousMana;
        }
    }

    private void CheckCompanionDesignatedTargets(Player owner, Player peer, Player local)
    {
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        if (companionStep > CompanionDesignatedTargetStep)
        {
            if (local == null)
            {
                foreach (NPC target in Main.ActiveNPCs)
                {
                    if (!LoopbackCompanionTarget.IsTarget(target)) continue;
                    target.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: target.whoAmI);
                }
            }
            else if (companionReturnPosition is { } position)
            {
                local.MinionAttackTargetNPC = -1;
                NetMessage.SendData(MessageID.MinionAttackTargetUpdate, number: local.whoAmI);
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            if (local == owner) local.ClearBuff(companionItems[0].buffType);
            Report($"Loopback spirit marks cleanup {role}");
            companionActionTaken = companionManaChecked = false;
            companionTargetSpawned = companionHitObserved = false;
            companionStep++;
            return;
        }
        if (local == null && !companionTargetSpawned)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector2 center = origin + new Vector2(330, i == 0 ? 100 : -100);
                int slot = NPC.NewNPC(owner.GetSource_FromThis(), (int)center.X, (int)center.Y, NPCID.Paladin,
                    ai3: CompanionDesignatedTargetMarker + i);
                if (slot >= Main.maxNPCs)
                {
                    FailWipe("the marked target fixture could not allocate two NPC slots");
                    return;
                }
                Main.npc[slot].Center = center;
                Main.npc[slot].netUpdate = true;
            }
            companionTargetSpawned = true;
        }
        NPC first = null, second = null;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!LoopbackCompanionTarget.IsTarget(npc)) continue;
            if (npc.ai[3] == CompanionDesignatedTargetMarker) first = npc;
            else if (npc.ai[3] == CompanionDesignatedTargetMarker + 1) second = npc;
        }
        if (first == null || second == null) return;
        if (local != null)
        {
            NPC marked = Main.myPlayer == 0 ? first : second;
            NPC nearer = Main.myPlayer == 0 ? second : first;
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, origin + new Vector2(0, Main.myPlayer == 0 ? -100 : 100));
            if (!companionActionTaken)
            {
                var display = (Main.screenPosition, Main.mouseX, Main.mouseY);
                try
                {
                    Main.screenPosition = origin - new Vector2(200, 200);
                    Main.mouseX = (int)(marked.Center.X - Main.screenPosition.X);
                    Main.mouseY = (int)(marked.Center.Y - Main.screenPosition.Y);
                    local.MinionNPCTargetAim(doNotDisableIfTheTargetIsTheSame: true);
                }
                finally { (Main.screenPosition, Main.mouseX, Main.mouseY) = display; }
                if (local.MinionAttackTargetNPC != marked.whoAmI
                    || Vector2.DistanceSquared(local.Center, nearer.Center) >= Vector2.DistanceSquared(local.Center, marked.Center))
                {
                    FailWipe("native minion aiming did not select the farther target");
                    return;
                }
                companionActionTaken = true;
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            if (++companionPositionFrames % 10 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        if (owner.MinionAttackTargetNPC != first.whoAmI || peer.MinionAttackTargetNPC != second.whoAmI
            || (local == null ? first.life >= first.lifeMax || second.life >= second.lifeMax : !companionHitObserved)) return;
        Report($"Loopback spirit marks {role} first={first.whoAmI} second={second.whoAmI}");
        companionStep++;
    }

    private void CheckReloadedCompanionUse(Player owner, Player peer, Player local)
    {
        int offset = companionStep - CompanionReloadedUseStep;
        int kind = 1 + offset / 2;
        bool summon = offset % 2 == 0;
        Item expected = companionItems[kind];
        Item pendant = companionItems[0];
        int savedSlot = CompanionSavedItemSlot + kind;
        int slots = kind == 5 ? 2 : 1;
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        NPC target = summon ? PrepareCompanionTarget(local, LoopbackCompanionTarget.ReloadedMarker + kind - 1) : null;
        if (summon && target == null) return;
        if (summon && local == owner && owner.MinionAttackTargetNPC != target.whoAmI)
        {
            owner.MinionAttackTargetNPC = target.whoAmI;
            NetMessage.SendData(MessageID.MinionAttackTargetUpdate, number: owner.whoAmI);
        }

        int ownCount = 0, peerCount = 0;
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            if (shot.ModProjectile is not SmallArtifactSpirit spirit) continue;
            if (shot.owner == peer.whoAmI)
            {
                if (shot.type != pendant.shoot || shot.identity != companionPeerIdentity || !spirit.CanAct) return;
                peerCount++;
            }
            else if (shot.owner == owner.whoAmI)
            {
                if (shot.type != expected.shoot || shot.minionSlots != slots || !spirit.CanAct) return;
                ownCount++;
            }
        }

        bool localOwner = local == owner;
        if (localOwner && !companionActionTaken)
        {
            if (summon)
            {
                Item carried = local.inventory[savedSlot];
                if (carried.type != expected.type || carried.stack != 1)
                {
                    FailWipe("a reloaded spirit item is missing or changed");
                    return;
                }
                if (kind == 5 && !companionAccessoryEquipped)
                {
                    if (!local.armor[CompanionAccessorySlot].IsAir)
                    {
                        FailWipe("the reloaded archived spirit needs a free accessory slot");
                        return;
                    }
                    local.armor[CompanionAccessorySlot] = new Item(ItemID.PygmyNecklace);
                    NetMessage.SendData(MessageID.SyncEquipment, number: local.whoAmI,
                        number2: PlayerItemSlotID.Armor0 + CompanionAccessorySlot);
                    companionAccessoryEquipped = true;
                    return;
                }
                if (local.itemAnimation != 0 || !carried.ModItem.CanUseItem(local)) return;
                companionCraftedItem = carried;
                local.inventory[savedSlot] = new Item();
                local.inventory[CompanionHotbarSlot] = carried;
                QueueCompanionInput(local, carried, 0);
            }
            else
            {
                local.ClearBuff(expected.buffType);
                local.MinionAttackTargetNPC = -1;
                NetMessage.SendData(MessageID.MinionAttackTargetUpdate, number: local.whoAmI);
            }

            companionActionTaken = true;
            return;
        }
        if (ownCount != (summon ? 1 : 0) || peerCount != 1
            || summon && (target.life >= target.lifeMax || localOwner && !companionHitObserved)
            || localOwner && (local.HasBuff(expected.buffType) != summon
                || local.slotsMinions != (summon ? slots : 0) || summon && !companionManaChecked))
        {
            if (++companionObservations % 300 == 0)
                Report($"Loopback reloaded spirit waiting {role} step={companionStep} count={ownCount}/{peerCount} life={target?.life} hit={companionHitObserved} slots={owner.slotsMinions}/{owner.maxMinions}");
            companionStableFrames = 0;
            return;
        }
        if (++companionStableFrames < 60) return;

        if (summon)
            Report($"Loopback reloaded spirit hit {role} kind={kind} life={target.life}");
        if (!summon && local == null)
        {
            foreach (NPC fixture in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsReloadedTarget(fixture)) continue;
                fixture.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: fixture.whoAmI);
            }
        }
        if (localOwner && !summon)
        {
            if (!ReferenceEquals(local.inventory[CompanionHotbarSlot], companionCraftedItem))
            {
                FailWipe("the reloaded spirit changed during use");
                return;
            }
            local.inventory[savedSlot] = companionCraftedItem;
            local.inventory[CompanionHotbarSlot] = companionPreviousItem;
            local.selectedItem = companionPreviousSelection;
            local.statMana = companionPreviousMana;
            if (kind == 5)
            {
                local.armor[CompanionAccessorySlot].TurnToAir();
                NetMessage.SendData(MessageID.SyncEquipment, number: local.whoAmI,
                    number2: PlayerItemSlotID.Armor0 + CompanionAccessorySlot);
            }
        }
        Report($"Loopback reloaded spirit {role} kind={kind} owner={ownCount} peer={peerCount} slots={(summon ? slots : 0)}");
        companionStableFrames = 0;
        companionActionTaken = companionManaChecked = false;
        companionTargetSpawned = companionHitObserved = false;
        companionStep++;
        if (kind == 5 && !summon && local != null && companionReturnPosition is { } position)
        {
            PinCompanionPlayer(local, position);
            NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
    }

    private void CheckCompanionCultivator(Player owner, Player peer, Player local)
    {
        int disorder = ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>();
        int wallX = Main.spawnTileX - 5;
        int wallY = CompanionWallY - 2;
        if (companionStep % 2 != 0)
        {
            if (local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!LoopbackCompanionTarget.IsCultivator(npc)) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
                if (companionCultivatorWall)
                {
                    for (int y = wallY; y < wallY + 4; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, 4);
                }
            }
            else if (companionReturnPosition is { } position)
            {
                local.ClearBuff(disorder);
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report($"Loopback cultivator cleanup {role} step={companionStep}");
            companionCultivatorReady = companionCultivatorWarned = companionCultivatorBolt = false;
            companionCultivatorHurt = companionCultivatorDebuff = companionCultivatorClean = false;
            if (companionStep > CompanionCultivatorCoverStep) role = null;
            else companionStep++;
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        Vector2 inLane = origin - new Vector2(144f, 0f);
        Vector2 safe = inLane + new Vector2(0f, 112f);
        bool dodge = companionStep >= CompanionCultivatorDodgeStep;
        bool cover = companionStep == CompanionCultivatorCoverStep;
        Vector2 targetPosition = dodge && companionCultivatorWarned && (!cover || !companionCultivatorBolt)
            ? inLane - new Vector2(0f, 112f) : inLane;
        int marker = LoopbackCompanionTarget.CultivatorMarker + (companionStep - CompanionCultivatorStep) / 2;
        if (local != null)
        {
            PinCompanionPlayer(local, local == owner ? targetPosition : safe);
            if (!companionCultivatorReady)
            {
                local.ConsumedLifeCrystals = 15;
                local.statLife = local.statLifeMax2 = CompanionCultivatorLife;
                local.immune = false;
                local.immuneTime = 0;
                System.Array.Clear(local.hurtCooldowns);
                local.ClearBuff(disorder);
                NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
                NetMessage.SendData(MessageID.PlayerBuffs, number: local.whoAmI);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
                companionCultivatorReady = true;
            }
            if (++companionPositionFrames % 10 == 0)
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
        }
        if (local == null && !companionCultivatorReady)
        {
            if (owner.statLife != CompanionCultivatorLife || peer.statLife != CompanionCultivatorLife
                || owner.HasBuff(disorder) || peer.HasBuff(disorder)
                || Vector2.DistanceSquared(owner.Center, inLane) > 4f || Vector2.DistanceSquared(peer.Center, safe) > 4f) return;
            int index = NPC.NewNPC(owner.GetSource_FromThis(), (int)origin.X, (int)origin.Y,
                ModContent.NPCType<StarEclipsedCultivator>(), ai3: marker, Target: owner.whoAmI);
            if (index >= Main.maxNPCs)
            {
                FailWipe("the cultivator audit could not allocate its enemy");
                return;
            }
            NPC npc = Main.npc[index];
            npc.Center = origin;
            npc.netUpdate = true;
            companionCultivatorReady = true;
        }
        if (local == null)
        {
            PinCompanionPlayer(owner, targetPosition);
            PinCompanionPlayer(peer, safe);
            if (cover && companionCultivatorWarned && !companionCultivatorWall)
            {
                for (int y = wallY; y < wallY + 4; y++)
                {
                    if (!Main.tile[wallX, y].HasTile) continue;
                    FailWipe("the cultivator cover audit needs empty tiles before building the wall");
                    return;
                }
                for (int y = wallY; y < wallY + 4; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                NetMessage.SendTileSquare(-1, wallX, wallY, 1, 4);
                companionCultivatorWall = true;
            }
        }

        if (!companionCultivatorClean)
        {
            if (owner.statLife != CompanionCultivatorLife || peer.statLife != CompanionCultivatorLife
                || owner.HasBuff(disorder) || peer.HasBuff(disorder)) return;
            companionCultivatorClean = true;
        }
        if (!companionCultivatorWarned)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsCultivator(npc) || npc.ai[3] != marker) continue;
                using var preview = new MemoryStream();
                using (var writer = new BinaryWriter(preview, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                preview.Position = 0;
                using var reader = new BinaryReader(preview);
                if (reader.ReadByte() == 0) continue;
                Vector2 direction = new(reader.ReadSingle(), reader.ReadSingle());
                if (Vector2.DistanceSquared(direction, -Vector2.UnitX) > 0.0025f)
                {
                    FailWipe($"the cultivator warning did not point down the hit lane: {direction}, enemy={npc.Center}, target={owner.Center}");
                    return;
                }
                companionCultivatorWarned = true;
                Report($"Loopback cultivator warning {role} left step={companionStep}");
            }
        }
        if (!companionCultivatorWarned) return;
        bool flewPast = false;
        bool activeBolt = false;
        int wallEdge = (wallX + 1) * 16;
        foreach (Projectile bolt in Main.ActiveProjectiles)
        {
            if (bolt.ModProjectile is not BossSpiritBoltProjectile
                || Vector2.DistanceSquared(bolt.velocity, new Vector2(-7.5f, 0f)) > 0.15f
                || System.Math.Abs(bolt.Center.Y - origin.Y) > 10f || bolt.damage != 16) continue;
            companionCultivatorBolt = true;
            activeBolt = true;
            flewPast |= bolt.Center.X < inLane.X - 32f;
            if (cover)
            {
                if (bolt.Center.X < wallEdge)
                {
                    FailWipe("the cultivator bolt crossed the solid cover");
                    return;
                }
                companionCultivatorNearWall |= bolt.Center.X <= wallEdge + 24f;
            }
        }
        if (!companionCultivatorBolt) return;
        if (peer.statLife < CompanionCultivatorLife || peer.HasBuff(disorder))
        {
            FailWipe("the cultivator bolt affected the observer outside the lane");
            return;
        }
        companionCultivatorHurt |= owner.statLife < CompanionCultivatorLife;
        companionCultivatorDebuff |= owner.HasBuff(disorder);
        if (dodge)
        {
            if (companionCultivatorHurt || companionCultivatorDebuff)
            {
                FailWipe($"the cultivator bolt affected the player after the warned sidestep: life={owner.statLife} debuff={owner.HasBuff(disorder)}");
                return;
            }
            bool avoided = cover
                ? companionCultivatorNearWall && !activeBolt && WorldGen.SolidTile(wallX, CompanionWallY)
                : flewPast;
            if (!companionCultivatorWarned || !avoided || Vector2.DistanceSquared(owner.Center, targetPosition) > 16f * 16f) return;
            Report($"Loopback cultivator {(cover ? "cover" : "dodge")} {role} target={owner.statLife} debuff=False observer={peer.statLife}");
            companionStep++;
            return;
        }
        if (!companionCultivatorWarned || !companionCultivatorHurt || !companionCultivatorDebuff) return;
        Report($"Loopback cultivator hit {role} target={owner.statLife} debuff=True observer={peer.statLife}");
        companionStep++;
    }

    private void CheckCompanionLockedAttack(Player owner, Player peer, Player local)
    {
        bool jadeWorm = companionStep >= CompanionJadeWormStep;
        bool jadeContact = companionStep == CompanionJadeWormContactStep;
        bool jadeWall = companionStep == CompanionJadeWormWallStep;
        bool ironShard = companionStep >= CompanionIronShardStep && !jadeWorm;
        bool summonedShard = ironShard && companionSummonedShard;
        bool reducedIronSwarm = companionStep == CompanionIronShardReducedStep;
        bool ironContact = companionStep == CompanionIronShardContactStep;
        bool ironWall = companionStep == CompanionIronShardWallStep;
        bool puppet = companionStep >= CompanionCelestialPuppetStep && !ironShard && !jadeWorm;
        bool summonedPuppet = puppet && companionSummonedPuppet;
        bool puppetOpeningContact = companionStep == CompanionCelestialPuppetOpeningContactStep;
        bool puppetShotHit = companionStep == CompanionCelestialPuppetShotHitStep;
        bool puppetContact = companionStep == CompanionCelestialPuppetContactStep || puppetOpeningContact;
        bool puppetWall = companionStep == CompanionCelestialPuppetWallStep;
        bool archiveSoul = companionStep >= CompanionArchiveSoulStep && !puppet && !ironShard && !jadeWorm;
        bool archiveSoulHit = companionStep == CompanionArchiveSoulHitStep;
        bool archiveSoulWall = companionStep == CompanionArchiveSoulWallStep;
        bool archiveEcho = companionStep >= CompanionArchiveEchoStep && !archiveSoul && !puppet && !ironShard && !jadeWorm;
        bool archiveEchoHit = companionStep == CompanionArchiveEchoHitStep;
        bool moonbone = companionStep >= CompanionMoonboneStep && !archiveEcho && !archiveSoul && !puppet && !ironShard && !jadeWorm;
        bool resetHealth = moonbone || archiveEcho || archiveSoul || puppet || ironShard || jadeWorm;
        bool moonboneHit = companionStep == CompanionMoonboneHitStep;
        bool moonboneWall = companionStep == CompanionMoonboneWallStep;
        bool moonboneRange = companionStep == CompanionMoonboneRangeStep;
        bool interruptedCombo = moonboneWall || moonboneRange;
        string enemy = jadeWorm ? "jade worm" : ironShard ? "iron shard" : puppet ? "celestial puppet" : archiveSoul ? "archive soul"
            : archiveEcho ? "archive echo" : moonbone ? "moonbone" : "larva";
        bool IsAuditNpc(NPC npc) => jadeWorm ? LoopbackCompanionTarget.IsJadeWorm(npc)
            : ironShard ? LoopbackCompanionTarget.IsIronShard(npc)
            : puppet ? LoopbackCompanionTarget.IsCelestialPuppet(npc)
            : archiveSoul ? LoopbackCompanionTarget.IsArchiveSoul(npc)
            : archiveEcho ? LoopbackCompanionTarget.IsArchiveEcho(npc)
            : moonbone ? LoopbackCompanionTarget.IsMoonbone(npc) : LoopbackCompanionTarget.IsLarva(npc);
        int disorder = ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>();
        Vector2 origin = new(Main.spawnTileX * 16, CompanionWallY * 16);
        int wallX = Main.spawnTileX - (puppetWall ? 6 : 4), wallY = CompanionWallY - 2;
        int wallHeight = archiveSoul || puppetWall ? 6 : 4;
        bool IsMoonboneBolt(Projectile bolt) => bolt.ModProjectile is BossSpiritBoltProjectile && bolt.damage == 80
            && Vector2.DistanceSquared(bolt.velocity, new Vector2(-9f, 0f)) < 0.25f
            && System.Math.Abs(bolt.Center.Y - origin.Y) < 12f;
        if (companionStep % 2 != 0)
        {
            if (local == null)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    if (!IsAuditNpc(npc) && !(summonedPuppet && LoopbackCompanionTarget.IsSummonedPuppetParent(npc))
                        && !(summonedShard && LoopbackCompanionTarget.IsSummonedShardParent(npc))) continue;
                    npc.active = false;
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
                if (moonbone)
                    foreach (Projectile bolt in Main.ActiveProjectiles)
                        if (IsMoonboneBolt(bolt)) bolt.Kill();
                if (companionAttackWallPlaced)
                {
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                }
            }
            else if (companionReturnPosition is { } position)
            {
                PinCompanionPlayer(local, position);
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            }
            Report(resetHealth ? $"Loopback {enemy} cleanup {role} step={companionStep}" : $"Loopback larva cleanup {role}");
            if ((moonbone && companionStep < CompanionMoonboneRangeStep)
                || companionStep == CompanionArchiveEchoStep + 1 || (archiveSoul && companionStep < CompanionArchiveSoulWallStep)
                || (puppet && companionStep < CompanionCelestialPuppetShotHitStep)
                || (ironShard && companionStep < CompanionIronShardWallStep) || (jadeWorm && companionStep < CompanionJadeWormWallStep))
            {
                companionMoonboneBolt = companionMoonboneDash = companionMoonbonePastLane = companionMoonboneClean = false;
                companionMoonboneCancelled = companionMoonboneBlockedVerified = companionMoonboneFreshWarning = false;
                companionMoonboneWarningFrames = companionMoonboneRebuildFrames = 0;
                companionLockedAttackSpawned = companionLockedAttackWarned = false;
                companionEchoRays = companionEchoVolleys = companionEchoShieldFrames = 0;
                companionEchoPastLane = false;
                companionEchoWallFrames = companionEchoRebuildFrames = 0;
                companionEchoCancelled = companionEchoWallVerified = companionEchoRebuilding = false;
                companionSoulMovementFrames = companionSoulWarningFrames = 0;
                companionSoulBolt = companionSoulCancelled = false;
                companionPuppetDash = companionPuppetJump = companionPuppetBolt = companionPuppetChargeSeen = false;
                companionPuppetOpeningWarning = companionPuppetJumpWarning = false;
                companionPuppetWarningFrames = companionPuppetOverlapFrames = 0;
                companionIronNeighborsSpawned = companionIronSawBothNeighbors = companionIronDashSeen = false;
                companionIronCancelled = false;
                companionIronWarningFrames = companionIronOverlapFrames = 0;
                companionJadeWarningFrames = companionJadeOverlapFrames = 0;
                companionJadeDashSeen = false;
                companionPuppetCancelled = false;
                companionPuppetWallVerified = companionPuppetRebuilding = false;
                companionPositionFrames = 0;
                companionStep++;
            }
            else role = null;
            return;
        }
        if (!owner.active || owner.dead || !peer.active || peer.dead) return;
        Vector2 left = origin - new Vector2(112f, 0f), right = origin + new Vector2(112f, 0f);
        if (puppet) left = origin + new Vector2(-176f, companionPuppetJump && !puppetShotHit ? 72f : 0f);
        if (archiveSoul && !companionLockedAttackWarned)
        {
            float movement = System.Math.Min(companionSoulMovementFrames, 70) - 45f;
            left.Y += companionSoulRebuilding ? -movement : movement;
        }
        Vector2 observer = origin + new Vector2(ironShard ? 112f : 0f, 112f);
        Vector2 outside = origin - new Vector2(704f, 0f);
        bool beginReturn = moonboneRange && companionMoonboneBlockedVerified && !companionMoonboneReturning
            && File.Exists(Path.Combine(Main.SavePath, "moonbone-reenter-range.enabled"));
        if (beginReturn) companionMoonboneReturning = true;
        bool echoBehindWall = archiveEcho && companionEchoVolleys == 2 && !companionEchoRebuilding;
        Vector2 target = companionLockedAttackWarned && !moonboneHit && !interruptedCombo && !archiveEchoHit && !echoBehindWall
            ? right : left;
        if ((archiveSoulHit || archiveSoulWall) && companionLockedAttackWarned)
            target = origin + companionSoulAim * 120f;
        if (puppetContact && companionLockedAttackWarned)
            target = companionPuppetChargeOrigin + companionPuppetAim
                * (companionPuppetWarningFrames < 18 ? 0f : puppetOpeningContact ? 60f : 90f);
        if (puppetWall && !companionPuppetRebuilding) target = left;
        if (jadeContact && companionLockedAttackWarned)
            target = origin + (companionJadeWarningFrames < 15 ? Vector2.Zero : new Vector2(-90f, -20f));
        if (jadeWall) target = companionJadeRebuilding && !companionLockedAttackWarned ? right : left;
        if (ironContact && companionLockedAttackWarned)
            target = companionIronWarningFrames < 15 ? origin : left;
        if (ironWall) target = companionIronRebuilding ? right : left;
        if (moonboneRange && companionMoonboneWarningFrames >= 6 && !companionMoonboneReturning)
            target = outside;
        if (companionLarvaLeapt)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!LoopbackCompanionTarget.IsLarva(npc)) continue;
                target = npc.Center + new Vector2(20f, 0f);
                break;
            }
        }
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            PinCompanionPlayer(local, local == owner ? target : observer);
            if (resetHealth && companionPositionFrames == 0)
            {
                local.ConsumedLifeCrystals = 15;
                local.statLife = local.statLifeMax2 = CompanionCultivatorLife;
                local.immune = false;
                local.immuneTime = 0;
                System.Array.Clear(local.hurtCooldowns);
                local.ClearBuff(disorder);
                NetMessage.SendData(MessageID.PlayerLifeMana, number: local.whoAmI);
                NetMessage.SendData(MessageID.PlayerBuffs, number: local.whoAmI);
            }
            if (++companionPositionFrames % 5 == 0 || ((puppetContact || ironContact || jadeContact) && companionLockedAttackWarned))
                NetMessage.SendData(MessageID.PlayerControls, number: local.whoAmI);
            if (companionPositionFrames == 120)
                Report(resetHealth ? $"Loopback {enemy} ready {role} step={companionStep}" : $"Loopback larva ready {role}");
        }
        else
        {
            if (!companionLockedAttackSpawned && (Vector2.DistanceSquared(owner.Center, left) > 16f * 16f
                || Vector2.DistanceSquared(peer.Center, observer) > 16f * 16f)) return;
            PinCompanionPlayer(owner, target);
            PinCompanionPlayer(peer, observer);
            if (!companionLockedAttackSpawned)
            {
                var source = owner.GetSource_FromThis();
                if (summonedPuppet)
                {
                    int parent = NPC.NewNPC(source, (int)origin.X + 192, (int)origin.Y - 224,
                        ModContent.NPCType<BrokenHeavenInspector>(), ai3: LoopbackCompanionTarget.SummonedPuppetParentMarker,
                        Target: owner.whoAmI);
                    if (parent >= Main.maxNPCs)
                    {
                        FailWipe("Unable to spawn the celestial puppet's Inspector source");
                        return;
                    }
                    Main.npc[parent].netUpdate = true;
                    source = Main.npc[parent].GetSource_FromAI();
                }
                if (summonedShard)
                {
                    int parent = NPC.NewNPC(source, (int)origin.X + 192, (int)origin.Y - 224,
                        ModContent.NPCType<BlackFurnaceIronGolem>(), ai3: LoopbackCompanionTarget.SummonedShardParentMarker,
                        Target: owner.whoAmI);
                    if (parent >= Main.maxNPCs)
                    {
                        FailWipe("Unable to spawn the iron shard's Furnace source");
                        return;
                    }
                    Main.npc[parent].netUpdate = true;
                    source = Main.npc[parent].GetSource_FromAI();
                }
                int slot = NPC.NewNPC(source, (int)origin.X, (int)origin.Y,
                    jadeWorm ? ModContent.NPCType<ShatteredJadeWorm>()
                        : ironShard ? ModContent.NPCType<IronShardSpirit>() : puppet ? ModContent.NPCType<CelestialPuppet>()
                        : archiveSoul ? ModContent.NPCType<ArchivedImmortalSoul>() : archiveEcho ? ModContent.NPCType<ScriptureArchiveEcho>()
                        : moonbone ? ModContent.NPCType<MoonboneCultivator>() : ModContent.NPCType<StarAbyssLarva>(),
                    ai2: summonedShard ? (ironContact || ironWall ? LoopbackCompanionTarget.IronShardContactMarker
                        : LoopbackCompanionTarget.IronShardMarker) : 0,
                    ai3: summonedShard ? -IronShardSpirit.SummonWarningTicks
                        : jadeContact ? LoopbackCompanionTarget.JadeWormContactMarker
                        : jadeWorm ? LoopbackCompanionTarget.JadeWormMarker
                        : ironContact || ironWall ? LoopbackCompanionTarget.IronShardContactMarker
                        : ironShard ? LoopbackCompanionTarget.IronShardMarker
                        : puppetContact || puppetWall ? LoopbackCompanionTarget.CelestialPuppetContactMarker
                        : puppet ? LoopbackCompanionTarget.CelestialPuppetMarker
                        : archiveSoul ? LoopbackCompanionTarget.ArchiveSoulMarker : archiveEcho ? LoopbackCompanionTarget.ArchiveEchoMarker
                        : moonbone ? LoopbackCompanionTarget.MoonboneMarker : LoopbackCompanionTarget.LarvaMarker,
                    Target: owner.whoAmI);
                if (slot >= Main.maxNPCs)
                {
                    FailWipe($"the {enemy} audit could not allocate its enemy");
                    return;
                }
                Main.npc[slot].Center = origin;
                Main.npc[slot].netUpdate = true;
                companionLockedAttackSpawned = true;
                return;
            }
        }
        if (resetHealth && !companionMoonboneClean)
        {
            if (owner.statLife != CompanionCultivatorLife || peer.statLife != CompanionCultivatorLife
                || owner.HasBuff(disorder) || peer.HasBuff(disorder)) return;
            companionMoonboneClean = true;
        }
        if (companionLarvaLeapt)
        {
            companionLarvaPostLeapFrames++;
            if ((local == null || local == peer) && peer.HasBuff(BuffID.Slow))
            {
                FailWipe("the larva slowed its distant observer");
                return;
            }
            if (local == null || local == owner)
            {
                if (owner.HasBuff(BuffID.Slow) && !companionLarvaSlowSeen)
                {
                    companionLarvaSlowSeen = true;
                    Report($"Loopback larva slow {role} target only");
                }
                if (!companionLarvaSlowSeen || owner.HasBuff(BuffID.Slow)) return;
                if (companionLarvaPostLeapFrames >= 80)
                {
                    FailWipe("the larva refreshed slow late in recovery");
                    return;
                }
                Report($"Loopback larva recovery {role} slow expired");
            }
            else
            {
                if (companionLarvaPostLeapFrames < 65) return;
                Report($"Loopback larva recovery {role} observer unaffected");
            }
            companionStep++;
            return;
        }
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsAuditNpc(npc)) continue;
            if (jadeWall && companionJadeWallVerified && !companionJadeRebuilding)
            {
                if (WorldGen.SolidTile(wallX, CompanionWallY))
                {
                    if (local != null || !File.Exists(Path.Combine(Main.SavePath, "jade-worm-remove-wall.enabled"))) return;
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                    companionAttackWallPlaced = false;
                }
                companionJadeRebuilding = true;
                companionLockedAttackWarned = false;
                companionJadeWarningFrames = 0;
                return;
            }
            if (jadeWall && companionJadeRebuilding)
            {
                companionJadeWarningFrames++;
                if (local == null && companionJadeWarningFrames < 120 && npc.velocity.LengthSquared() >= 36f)
                {
                    FailWipe("the jade worm dashed before its rebuilt windup completed");
                    return;
                }
            }
            if (ironShard && npc.ai[3] == LoopbackCompanionTarget.IronShardNeighborMarker) continue;
            if (ironWall && companionIronWallVerified && !companionIronRebuilding)
            {
                if (WorldGen.SolidTile(wallX, CompanionWallY))
                {
                    if (local != null || !File.Exists(Path.Combine(Main.SavePath, "iron-shard-remove-wall.enabled"))) return;
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                    companionAttackWallPlaced = false;
                    foreach (NPC neighbor in Main.ActiveNPCs)
                    {
                        if (!LoopbackCompanionTarget.IsIronShard(neighbor) || neighbor.ai[3] != LoopbackCompanionTarget.IronShardNeighborMarker) continue;
                        neighbor.active = false;
                        NetMessage.SendData(MessageID.SyncNPC, number: neighbor.whoAmI);
                    }
                }
                companionIronRebuilding = true;
                companionLockedAttackWarned = false;
                companionIronWarningFrames = 0;
                return;
            }
            if (ironWall && companionIronRebuilding)
            {
                companionIronWarningFrames++;
                if (local == null && companionIronWarningFrames < 75 && npc.velocity != Vector2.Zero)
                {
                    FailWipe("the iron shard dashed before its rebuilt windup finished");
                    return;
                }
            }
            if (puppetWall && companionPuppetWallVerified && !companionPuppetRebuilding)
            {
                if (WorldGen.SolidTile(wallX, CompanionWallY))
                {
                    if (local != null || !File.Exists(Path.Combine(Main.SavePath, "celestial-puppet-remove-wall.enabled"))) return;
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                    companionAttackWallPlaced = false;
                }
                companionPuppetRebuilding = true;
                companionLockedAttackWarned = false;
                companionPuppetWarningFrames = 0;
                return;
            }
            if (puppetWall && companionPuppetRebuilding)
            {
                companionPuppetWarningFrames++;
                if (local == null && companionPuppetWarningFrames < 130 && (npc.velocity != Vector2.Zero || npc.localAI[1] != 2f))
                {
                    FailWipe("the celestial puppet moved or advanced its rotation before rebuilding the charge");
                    return;
                }
            }
            if (puppet && !companionLockedAttackWarned)
            {
                if (!companionPuppetDash && Vector2.DistanceSquared(npc.velocity, new Vector2(-7f, 0f)) < 0.1f
                    && npc.Center.X < origin.X - 8f)
                {
                    companionPuppetDash = true;
                    Report($"Loopback celestial puppet dash {role} left");
                }
                if (npc.velocity.Y <= -7.5f) companionPuppetJump = true;
                foreach (Projectile bolt in Main.ActiveProjectiles)
                {
                    if (bolt.ModProjectile is BossSpiritBoltProjectile && bolt.damage == 29 && bolt.velocity.X < -6f
                        && companionPuppetJumpWarning && Vector2.DistanceSquared(bolt.velocity, companionPuppetJumpAim * 7f) < 0.04f
                        && Vector2.DistanceSquared(bolt.Center, origin) < 200f * 200f)
                        companionPuppetBolt = true;
                }
                if (puppetShotHit)
                {
                    bool targetHurt = owner.statLife < CompanionCultivatorLife;
                    if (peer.statLife < CompanionCultivatorLife || peer.HasBuff(disorder)
                        || (targetHurt && !companionPuppetJumpWarning))
                    {
                        FailWipe("the celestial puppet jumping shot hit an unexpected player or hit before its warning");
                        return;
                    }
                    if (companionPuppetJump && companionPuppetBolt)
                    {
                        if (!targetHurt || !owner.HasBuff(disorder)) return;
                        Report($"Loopback celestial puppet jumping shot hit {role} target={owner.statLife} debuff=True observer={peer.statLife}");
                        companionStep++;
                        return;
                    }
                }
            }
            if (archiveSoulWall && companionSoulWallVerified && !companionSoulRebuilding)
            {
                if (WorldGen.SolidTile(wallX, CompanionWallY))
                {
                    if (local != null || !File.Exists(Path.Combine(Main.SavePath, "archive-soul-remove-wall.enabled"))) return;
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ClearEverything();
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                    companionAttackWallPlaced = false;
                }
                companionSoulRebuilding = true;
                companionLockedAttackWarned = false;
                companionSoulMovementFrames = companionSoulWarningFrames = 0;
                return;
            }
            if (archiveSoul && companionSoulRebuilding) companionSoulWarningFrames++;
            if (archiveSoul && !companionLockedAttackWarned) companionSoulMovementFrames++;
            if (archiveEcho)
            {
                if (npc.defense == 72)
                {
                    if (companionEchoVolleys < 2 || !companionLockedAttackWarned || !companionEchoRebuilding)
                    {
                        FailWipe("the archive echo shield appeared before the third volley");
                        return;
                    }
                    if (++companionEchoShieldFrames == 1)
                        Report($"Loopback archive echo shield {role} volley=3 defense=72");
                }
                else if (companionEchoVolleys == 3 && companionEchoShieldFrames > 0)
                {
                    if (npc.defense != 28 || (local == null && companionEchoShieldFrames != 30))
                    {
                        FailWipe($"unexpected archive echo shield expiry: defense={npc.defense}, frames={companionEchoShieldFrames}");
                        return;
                    }
                    Report($"Loopback archive echo shield expired {role} defense=28");
                    companionStep++;
                    return;
                }
            }
            if (echoBehindWall && companionEchoWallVerified)
            {
                if (WorldGen.SolidTile(wallX, CompanionWallY))
                {
                    if (local == null && File.Exists(Path.Combine(Main.SavePath, "archive-echo-remove-wall.enabled")))
                    {
                        for (int y = wallY; y < wallY + 4; y++) Main.tile[wallX, y].ClearEverything();
                        NetMessage.SendTileSquare(-1, wallX, wallY, 1, 4);
                    }
                    else return;
                }
                companionEchoRebuilding = true;
                companionLockedAttackWarned = false;
                return;
            }
            if (archiveEcho && companionEchoRebuilding) companionEchoRebuildFrames++;
            if (!companionLockedAttackWarned)
            {
                using var phase = new MemoryStream();
                using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                phase.Position = 0;
                using var reader = new BinaryReader(phase);
                if (archiveEcho || jadeWorm) reader.ReadByte(); // Skip the shield timer or dash event sequence.
                if (summonedPuppet || summonedShard)
                {
                    bool bound = reader.ReadBoolean();
                    int parentSlot = reader.ReadInt16();
                    long session = reader.ReadInt64();
                    NPC parent = parentSlot >= 0 && parentSlot < Main.maxNPCs ? Main.npc[parentSlot] : null;
                    long parentSession = parent?.ModNPC switch
                    {
                        BrokenHeavenInspector inspector when summonedPuppet && LoopbackCompanionTarget.IsSummonedPuppetParent(parent)
                            => inspector.SummonSession,
                        BlackFurnaceIronGolem furnace when summonedShard && LoopbackCompanionTarget.IsSummonedShardParent(parent)
                            => furnace.SummonSession,
                        _ => 0
                    };
                    if (!bound || parent?.active != true || session <= 0 || parentSession != session)
                    {
                        FailWipe($"Invalid {enemy} summon source on {role}");
                        return;
                    }
                }
                if (archiveSoul || puppet || ironShard) phase.Position = 13; // Skip the summon binding prefix.
                byte remaining = reader.ReadByte();
                if (remaining == 0) return;
                Vector2 direction = new(reader.ReadSingle(), reader.ReadSingle());
                if (puppet && !companionPuppetDash && !puppetOpeningContact)
                {
                    if (direction != -Vector2.UnitX)
                    {
                        FailWipe($"the celestial puppet opening dash warning was not leftward: {direction}");
                        return;
                    }
                    if (!companionPuppetOpeningWarning) Report($"Loopback celestial puppet opening warning {role} left");
                    companionPuppetOpeningWarning = true;
                    return;
                }
                if (puppet && !companionPuppetJump && !puppetOpeningContact)
                {
                    if (Vector2.DistanceSquared(direction, -Vector2.UnitX) > 0.0025f)
                    {
                        FailWipe($"the celestial puppet jumping shot warning was not leftward: {direction}");
                        return;
                    }
                    if (!companionPuppetJumpWarning)
                        Report($"Loopback celestial puppet jumping shot warning {role} left step={companionStep}");
                    companionPuppetJumpWarning = true;
                    companionPuppetJumpAim = direction;
                    return;
                }
                float verticalSign = companionSoulRebuilding ? -1f : 1f;
                bool expectedAim = archiveSoul ? direction.X < -0.8f && direction.Y * verticalSign > 0.2f
                    : puppet && !puppetOpeningContact ? direction.X < -0.6f && direction.Y > 0.35f
                    : Vector2.DistanceSquared(direction, companionIronRebuilding || companionJadeRebuilding ? Vector2.UnitX : -Vector2.UnitX) <= 0.0025f;
                if (jadeWorm && companionJadeRebuilding && local == null)
                    expectedAim &= companionJadeWarningFrames == 95 && remaining == 25;
                if (ironShard && companionIronRebuilding && local == null)
                    expectedAim &= companionIronWarningFrames == 50 && remaining == 25;
                if (puppet && !puppetOpeningContact)
                    expectedAim &= companionPuppetOpeningWarning && companionPuppetDash && companionPuppetJump && companionPuppetBolt;
                if (puppet && companionPuppetRebuilding && local == null)
                    expectedAim &= companionPuppetWarningFrames == 100 && remaining == 30;
                if (archiveSoul && local == null)
                    expectedAim &= (direction.Y - (owner.Center - npc.Center).SafeNormalize(Vector2.Zero).Y) * verticalSign > 0.06f;
                if (archiveSoul && companionSoulRebuilding && local == null)
                    expectedAim &= companionSoulMovementFrames == 70 && remaining == 25;
                if (!expectedAim)
                {
                    FailWipe($"the {enemy} warning pointed away from the original target: {direction}");
                    return;
                }
                if (archiveEcho && companionEchoRebuilding && local == null
                    && (companionEchoRebuildFrames != 75 || remaining != 30))
                {
                    FailWipe($"unexpected rebuilt archive echo warning: frame={companionEchoRebuildFrames}, remaining={remaining}");
                    return;
                }
                companionLockedAttackWarned = true;
                if (archiveEcho) companionEchoAim = direction;
                if (archiveSoul) companionSoulAim = direction;
                if (puppet)
                {
                    companionPuppetAim = direction;
                    companionPuppetChargeOrigin = npc.Center;
                    if (puppetOpeningContact)
                        Report($"Loopback celestial puppet opening contact warning {role}");
                    else if (companionPuppetRebuilding)
                        Report($"Loopback celestial puppet rebuilt warning {role}");
                    else
                        Report($"Loopback celestial puppet jump and bolt {role}");
                }
                Report(moonbone ? $"Loopback moonbone warning {role} left step={companionStep}"
                    : archiveEcho && companionEchoRebuilding ? $"Loopback archive echo rebuilt warning {role} left"
                    : archiveEcho ? $"Loopback archive echo warning {role} left volley={companionEchoVolleys + 1}"
                    : archiveSoul && companionSoulRebuilding ? $"Loopback archive soul rebuilt warning {role} up-left"
                    : archiveSoul ? $"Loopback archive soul warning {role} left step={companionStep}"
                    : ironShard && companionIronRebuilding ? $"Loopback iron shard rebuilt warning {role} right"
                    : ironShard ? $"Loopback iron shard warning {role} left step={companionStep}"
                    : jadeWorm && companionJadeRebuilding ? $"Loopback jade worm rebuilt warning {role} right"
                    : jadeWorm ? $"Loopback jade worm warning {role} left step={companionStep}"
                    : $"Loopback {enemy} warning {role} left");
            }
            if (jadeWorm)
            {
                Vector2 direction = npc.velocity.SafeNormalize(Vector2.Zero);
                Vector2 expected = new Vector2(companionJadeRebuilding ? 9f : -9f, -2f).SafeNormalize(Vector2.UnitX);
                bool dashing = npc.velocity.LengthSquared() >= 36f && Vector2.DistanceSquared(direction, expected) <= 0.005f;
                if (jadeContact)
                {
                    companionJadeWarningFrames++;
                    companionJadeDashSeen |= dashing;
                    if (!companionJadeDashSeen && npc.Hitbox.Intersects(owner.Hitbox) && ++companionJadeOverlapFrames == 4)
                        Report($"Loopback jade worm harmless overlap {role}");
                }
                bool hurt = owner.statLife < CompanionCultivatorLife;
                if (((!jadeContact || !companionJadeDashSeen) && hurt) || peer.statLife < CompanionCultivatorLife
                    || owner.HasBuff(disorder) || peer.HasBuff(disorder))
                {
                    FailWipe("the jade worm audit player took unexpected damage");
                    return;
                }
                if (jadeWall && !companionJadeRebuilding)
                {
                    if (++companionJadeWarningFrames == 7 && local == null)
                    {
                        for (int y = wallY; y < wallY + wallHeight; y++)
                        {
                            if (!Main.tile[wallX, y].HasTile) continue;
                            FailWipe("the jade worm wall audit needs empty tiles");
                            return;
                        }
                        for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                        NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                        companionAttackWallPlaced = true;
                    }
                    using var phase = new MemoryStream();
                    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && phase.GetBuffer()[1] == 0 && companionJadeWarningFrames <= 18)
                        companionJadeWallCancelled = true;
                    if (npc.velocity.LengthSquared() >= 36f || phase.GetBuffer()[0] != 0)
                    {
                        FailWipe("the jade worm released its interrupted dash");
                        return;
                    }
                    if (!wallPresent || !companionJadeWallCancelled || companionJadeWarningFrames < 40) return;
                    companionJadeWallVerified = true;
                    Report($"Loopback jade worm wall {role} target=400 observer=400");
                    return;
                }
                if (companionJadeRebuilding)
                {
                    if (!dashing || npc.Center.X < origin.X + 20f || Vector2.DistanceSquared(owner.Center, left) > 16f * 16f) return;
                    Report($"Loopback jade worm rebuilt dash {role} up-right");
                    companionStep++;
                    return;
                }
                if (jadeContact)
                {
                    if (!companionJadeDashSeen || !hurt || companionJadeOverlapFrames < 4) return;
                    Report($"Loopback jade worm contact hit {role} target={owner.statLife} observer={peer.statLife}");
                    companionStep++;
                    return;
                }
                if (Vector2.DistanceSquared(owner.Center, right) > 16f * 16f || npc.Center.X > origin.X - 20f) return;
                if (!dashing)
                {
                    FailWipe($"the jade worm did not dash in the warned direction: {npc.velocity}");
                    return;
                }
                Report($"Loopback jade worm dash {role} up-left after target switched right");
                companionStep++;
                return;
            }
            if (ironShard)
            {
                if (!companionIronRebuilding) companionIronWarningFrames++;
                if (local == null && !companionIronNeighborsSpawned)
                {
                    foreach (int offset in new[] { -80, 80 })
                    {
                        int slot = NPC.NewNPC(owner.GetSource_FromThis(), (int)origin.X, (int)origin.Y + offset,
                            ModContent.NPCType<IronShardSpirit>(), ai3: LoopbackCompanionTarget.IronShardNeighborMarker,
                            Target: owner.whoAmI);
                        if (slot >= Main.maxNPCs)
                        {
                            FailWipe("the iron shard audit could not allocate its nearby swarm");
                            return;
                        }
                        Main.npc[slot].Center = origin + new Vector2(0f, offset);
                        Main.npc[slot].netUpdate = true;
                    }
                    companionIronNeighborsSpawned = true;
                }
                if (reducedIronSwarm && local == null && companionIronWarningFrames == 8)
                {
                    foreach (NPC neighbor in Main.ActiveNPCs)
                    {
                        if (!LoopbackCompanionTarget.IsIronShard(neighbor)
                            || neighbor.ai[3] != LoopbackCompanionTarget.IronShardNeighborMarker
                            || neighbor.Center.Y < origin.Y) continue;
                        neighbor.active = false;
                        NetMessage.SendData(MessageID.SyncNPC, number: neighbor.whoAmI);
                        break;
                    }
                }
                if (ironWall && !companionIronRebuilding && local == null && companionIronWarningFrames == 7)
                {
                    for (int y = wallY; y < wallY + wallHeight; y++)
                    {
                        if (!Main.tile[wallX, y].HasTile) continue;
                        FailWipe("the iron shard wall audit needs empty tiles");
                        return;
                    }
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                    companionAttackWallPlaced = true;
                }
                int nearbyNeighbors = 0;
                foreach (NPC neighbor in Main.ActiveNPCs)
                {
                    if (LoopbackCompanionTarget.IsIronShard(neighbor) && neighbor.ai[3] == LoopbackCompanionTarget.IronShardNeighborMarker)
                        nearbyNeighbors++;
                }
                companionIronSawBothNeighbors |= nearbyNeighbors == 2;
                if (ironContact || companionIronRebuilding)
                {
                    Vector2 expectedVelocity = companionIronRebuilding ? new Vector2(11f, 0f) : new Vector2(-16.5f, 0f);
                    companionIronDashSeen |= Vector2.DistanceSquared(npc.velocity, expectedVelocity) <= 0.36f;
                    if (ironContact && !companionIronDashSeen && npc.Hitbox.Intersects(owner.Hitbox) && ++companionIronOverlapFrames == 4)
                        Report($"Loopback iron shard harmless overlap {role}");
                }
                bool hurt = owner.statLife < CompanionCultivatorLife;
                if (((!(ironContact || companionIronRebuilding) || !companionIronDashSeen) && hurt) || peer.statLife < CompanionCultivatorLife
                    || owner.HasBuff(disorder) || peer.HasBuff(disorder))
                {
                    FailWipe($"unexpected iron shard audit damage: target={owner.statLife}, observer={peer.statLife}");
                    return;
                }
                if (companionIronRebuilding)
                {
                    if (!companionIronDashSeen || !hurt || nearbyNeighbors != 0) return;
                    Report($"Loopback iron shard rebuilt hit {role} target={owner.statLife} observer={peer.statLife}");
                    companionStep++;
                    return;
                }
                if (ironWall)
                {
                    using var phase = new MemoryStream();
                    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && phase.GetBuffer()[13] == 0 && companionIronWarningFrames <= 18)
                        companionIronCancelled = true;
                    if (npc.velocity != Vector2.Zero || Vector2.DistanceSquared(npc.Center, origin) > 4f)
                    {
                        FailWipe("the iron shard moved after the swarm dash was interrupted");
                        return;
                    }
                    if (!wallPresent || !companionIronCancelled || nearbyNeighbors != 2 || companionIronWarningFrames < 40) return;
                    if (local == null && npc.localAI[0] != 0f)
                    {
                        FailWipe("the iron shard retained its buildup with sight blocked");
                        return;
                    }
                    Report($"Loopback iron shard wall {role} neighbors=2 target=400 observer=400");
                    companionIronWallVerified = true;
                    return;
                }
                if (ironContact)
                {
                    if (!companionIronDashSeen || !hurt || companionIronOverlapFrames < 4) return;
                    Report($"Loopback iron shard contact hit {role} target={owner.statLife} observer={peer.statLife}");
                    companionStep++;
                    return;
                }
                if (Vector2.DistanceSquared(owner.Center, right) > 16f * 16f || npc.Center.X > origin.X - 24f
                    || !companionIronSawBothNeighbors || nearbyNeighbors != (reducedIronSwarm ? 1 : 2)) return;
                float expectedSpeed = reducedIronSwarm ? 13.75f : 16.5f;
                if (Vector2.DistanceSquared(npc.velocity, new Vector2(-expectedSpeed, 0f)) > 0.36f)
                {
                    FailWipe($"the iron shard did not preserve its warned direction with the live swarm bonus: {npc.velocity}");
                    return;
                }
                Report($"Loopback iron shard swarm dash {role} step={companionStep} neighbors={nearbyNeighbors} after target switched right");
                companionStep++;
                return;
            }
            if (puppet)
            {
                if (puppetWall && !companionPuppetRebuilding)
                {
                    companionPuppetWarningFrames++;
                    if (local == null && companionPuppetWarningFrames == 7)
                    {
                        for (int y = wallY; y < wallY + wallHeight; y++)
                        {
                            if (!Main.tile[wallX, y].HasTile) continue;
                            FailWipe("the celestial puppet wall audit needs empty tiles");
                            return;
                        }
                        for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                        NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                        companionAttackWallPlaced = true;
                    }
                    using var phase = new MemoryStream();
                    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && phase.GetBuffer()[13] == 0 && companionPuppetWarningFrames <= 20)
                        companionPuppetCancelled = true;
                    if (npc.velocity != Vector2.Zero || (local == null && npc.localAI[1] != 2f)
                        || owner.statLife < CompanionCultivatorLife || peer.statLife < CompanionCultivatorLife
                        || owner.HasBuff(disorder) || peer.HasBuff(disorder))
                    {
                        FailWipe("the celestial puppet charged or harmed a player after its warning was interrupted");
                        return;
                    }
                    if (!companionPuppetCancelled || !wallPresent || companionPuppetWarningFrames < 45) return;
                    Report($"Loopback celestial puppet wall {role} target={owner.statLife} observer={peer.statLife}");
                    companionPuppetWallVerified = true;
                    return;
                }
                if (puppetContact)
                {
                    companionPuppetWarningFrames++;
                    float speed = puppetOpeningContact ? 7f : 10f;
                    companionPuppetChargeSeen |= Vector2.DistanceSquared(npc.velocity, companionPuppetAim * speed) <= 0.25f;
                    if (!companionPuppetChargeSeen && npc.Hitbox.Intersects(owner.Hitbox)
                        && ++companionPuppetOverlapFrames == 4)
                        Report(puppetOpeningContact ? $"Loopback celestial puppet opening harmless overlap {role}"
                            : $"Loopback celestial puppet harmless overlap {role}");
                }
                bool hurt = owner.statLife < CompanionCultivatorLife;
                if ((!puppetContact || !companionPuppetChargeSeen) && hurt || peer.statLife < CompanionCultivatorLife
                    || owner.HasBuff(disorder) || peer.HasBuff(disorder))
                {
                    FailWipe("the celestial puppet audit player took unexpected damage");
                    return;
                }
                if (puppetContact)
                {
                    if (!companionPuppetChargeSeen || !hurt || companionPuppetOverlapFrames < 4) return;
                    string outcome = puppetOpeningContact ? "opening contact hit" : "contact hit";
                    Report($"Loopback celestial puppet {outcome} {role} target={owner.statLife} observer={peer.statLife}");
                    companionStep++;
                    return;
                }
                if (Vector2.DistanceSquared(owner.Center, right) > 16f * 16f
                    || Vector2.DistanceSquared(npc.Center, companionPuppetChargeOrigin) < 24f * 24f) return;
                if (Vector2.DistanceSquared(npc.velocity, companionPuppetAim * 10f) > 0.25f)
                {
                    FailWipe($"the celestial puppet did not charge in the warned direction: {npc.velocity}");
                    return;
                }
                if (companionPuppetRebuilding && local == null && npc.localAI[1] != 0f)
                {
                    FailWipe("the rebuilt celestial puppet charge did not complete the third move");
                    return;
                }
                Report(companionPuppetRebuilding
                    ? $"Loopback celestial puppet rebuilt charge {role} left after target switched right"
                    : $"Loopback celestial puppet charge {role} left after target switched right");
                companionStep++;
                return;
            }
            if (archiveSoul)
            {
                bool blocking = archiveSoulWall && !companionSoulRebuilding;
                if (blocking && ++companionSoulWarningFrames == 7 && local == null)
                {
                    for (int y = wallY; y < wallY + wallHeight; y++)
                    {
                        if (!Main.tile[wallX, y].HasTile) continue;
                        FailWipe("the archive soul wall audit needs empty tiles");
                        return;
                    }
                    for (int y = wallY; y < wallY + wallHeight; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, wallHeight);
                    companionAttackWallPlaced = true;
                }
                bool expectHit = archiveSoulHit || companionSoulRebuilding;
                bool targetHurt = owner.statLife < CompanionCultivatorLife;
                bool targetDebuffed = owner.HasBuff(disorder);
                if (peer.statLife < CompanionCultivatorLife || peer.HasBuff(disorder)
                    || (!expectHit && (targetHurt || targetDebuffed)))
                {
                    FailWipe("the archive soul hit a player outside the warned lane");
                    return;
                }
                foreach (Projectile bolt in Main.ActiveProjectiles)
                {
                    if (bolt.ModProjectile is not BossSpiritBoltProjectile || bolt.damage != 50
                        || Vector2.DistanceSquared(bolt.Center, origin) > 240f * 240f) continue;
                    if (blocking || (local == null && companionSoulRebuilding && companionSoulWarningFrames < 95))
                    {
                        FailWipe("the archive soul released a bolt after its lane was blocked");
                        return;
                    }
                    if (Vector2.DistanceSquared(bolt.velocity, companionSoulAim * 7f) > 0.04f) continue;
                    if (expectHit || bolt.Center.X <= origin.X - 144f)
                        companionSoulBolt = true;
                }
                if (blocking)
                {
                    using var phase = new MemoryStream();
                    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && phase.GetBuffer()[13] == 0 && companionSoulWarningFrames <= 18)
                        companionSoulCancelled = true;
                    if (!companionSoulCancelled || !wallPresent || companionSoulWarningFrames < 40) return;
                    Report($"Loopback archive soul wall {role} target={owner.statLife} debuff=False observer={peer.statLife}");
                    companionSoulWallVerified = true;
                    return;
                }
                if (!companionSoulBolt || Vector2.DistanceSquared(owner.Center, target) > 16f * 16f
                    || (expectHit && (!targetHurt || !targetDebuffed))) return;
                string outcome = companionSoulRebuilding ? "rebuilt hit" : archiveSoulHit ? "hit" : "dodge";
                Report($"Loopback archive soul {outcome} {role} target={owner.statLife} debuff={targetDebuffed} observer={peer.statLife}");
                companionStep++;
                return;
            }
            if (archiveEcho)
            {
                if (echoBehindWall && ++companionEchoWallFrames == 7 && local == null)
                {
                    for (int y = wallY; y < wallY + 4; y++)
                    {
                        if (!Main.tile[wallX, y].HasTile) continue;
                        FailWipe("the archive echo wall audit needs empty tiles");
                        return;
                    }
                    for (int y = wallY; y < wallY + 4; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                    NetMessage.SendTileSquare(-1, wallX, wallY, 1, 4);
                }
                foreach (Projectile bolt in Main.ActiveProjectiles)
                {
                    if (bolt.ModProjectile is not BossSpiritBoltProjectile || bolt.damage != 16
                        || Vector2.DistanceSquared(bolt.Center, origin) > 240f * 240f) continue;
                    for (int ray = -1; ray <= 1; ray++)
                    {
                        Vector2 expected = companionEchoAim.RotatedBy(MathHelper.ToRadians(12f * ray)) * 6.5f;
                        if (Vector2.DistanceSquared(bolt.velocity, expected) > 0.04f) continue;
                        companionEchoRays |= 1 << (ray + 1);
                        if (ray == 0 && bolt.Center.X < left.X - 32f) companionEchoPastLane = true;
                    }
                }
                bool targetHurt = owner.statLife < CompanionCultivatorLife;
                bool targetDebuffed = owner.HasBuff(disorder);
                if (companionEchoRebuilding && local == null && companionEchoRebuildFrames < 105 && companionEchoRays != 0)
                {
                    FailWipe("the archive echo fired before its rebuilt windup finished");
                    return;
                }
                if (peer.statLife < CompanionCultivatorLife || peer.HasBuff(disorder)
                    || (!archiveEchoHit && (targetHurt || targetDebuffed)))
                {
                    FailWipe("the archive echo hit a player outside the warned fan");
                    return;
                }
                if (archiveEchoHit)
                {
                    if (companionEchoRays != 7 || !targetHurt || !targetDebuffed
                        || Vector2.DistanceSquared(owner.Center, left) > 16f * 16f) return;
                    Report($"Loopback archive echo hit {role} rays=3 target={owner.statLife} debuff=True observer={peer.statLife}");
                    companionStep++;
                    return;
                }
                if (echoBehindWall)
                {
                    using var phase = new MemoryStream();
                    using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                    bool wallPresent = WorldGen.SolidTile(wallX, CompanionWallY);
                    if (wallPresent && phase.GetBuffer()[1] == 0 && companionEchoWallFrames <= 20)
                        companionEchoCancelled = true;
                    if (companionEchoRays != 0 || npc.defense != 28)
                    {
                        FailWipe("the interrupted archive echo volley still fired or granted its shield");
                        return;
                    }
                    if (!wallPresent || !companionEchoCancelled || companionEchoWallFrames < 45) return;
                    companionEchoWallVerified = true;
                    Report($"Loopback archive echo wall {role} defense=28 target=400 observer=400");
                    return;
                }
                if (companionEchoVolleys == 3) return;
                if (companionEchoRays != 7 || !companionEchoPastLane
                    || Vector2.DistanceSquared(owner.Center, right) > 16f * 16f) return;
                companionEchoVolleys++;
                Report($"Loopback archive echo dodge {role} volley={companionEchoVolleys} rays=3 target={owner.statLife} observer={peer.statLife}");
                if (companionEchoVolleys < 3)
                {
                    companionLockedAttackWarned = false;
                    companionEchoRays = 0;
                    companionEchoPastLane = false;
                }
                return;
            }
            if (moonbone)
            {
                if (interruptedCombo && !companionMoonboneBlockedVerified)
                {
                    companionMoonboneWarningFrames++;
                    if (moonboneWall && local == null && companionMoonboneWarningFrames == 7)
                    {
                        for (int y = wallY; y < wallY + 4; y++)
                        {
                            if (!Main.tile[wallX, y].HasTile) continue;
                            FailWipe("the Moonbone wall audit needs empty tiles");
                            return;
                        }
                        for (int y = wallY; y < wallY + 4; y++) Main.tile[wallX, y].ResetToType(TileID.Stone);
                        NetMessage.SendTileSquare(-1, wallX, wallY, 1, 4);
                        companionAttackWallPlaced = true;
                    }
                    if (moonboneRange && local == null && companionMoonboneWarningFrames == 7
                        && !Collision.CanHitLine(npc.position, npc.width, npc.height, owner.position, owner.width, owner.height))
                    {
                        FailWipe("the Moonbone range audit requires an unobstructed line");
                        return;
                    }
                    using var warning = new MemoryStream();
                    using (var writer = new BinaryWriter(warning, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                    bool interrupted = moonboneWall ? WorldGen.SolidTile(wallX, CompanionWallY)
                        : Vector2.DistanceSquared(owner.Center, npc.Center) > 640f * 640f;
                    if (interrupted && warning.GetBuffer()[0] == 0 && companionMoonboneWarningFrames <= 18)
                        companionMoonboneCancelled = true;
                    foreach (Projectile bolt in Main.ActiveProjectiles)
                        companionMoonboneBolt |= IsMoonboneBolt(bolt);
                    if (npc.velocity != Vector2.Zero || companionMoonboneBolt
                        || owner.statLife < CompanionCultivatorLife || peer.statLife < CompanionCultivatorLife
                        || owner.HasBuff(disorder) || peer.HasBuff(disorder))
                    {
                        FailWipe("the Moonbone combo remained active after its warning was interrupted");
                        return;
                    }
                    if (!companionMoonboneCancelled || !interrupted || companionMoonboneWarningFrames < 40) return;
                    companionMoonboneBlockedVerified = true;
                    Report($"Loopback moonbone {(moonboneWall ? "wall" : "range")} {role} target={owner.statLife} debuff=False observer={peer.statLife}");
                    return;
                }
                if (interruptedCombo)
                {
                    if (moonboneRange && (!companionMoonboneReturning || beginReturn)) return;
                    if (moonboneWall && WorldGen.SolidTile(wallX, CompanionWallY))
                    {
                        if (local == null && File.Exists(Path.Combine(Main.SavePath, "moonbone-remove-wall.enabled")))
                        {
                            for (int y = wallY; y < wallY + 4; y++) Main.tile[wallX, y].ClearEverything();
                            NetMessage.SendTileSquare(-1, wallX, wallY, 1, 4);
                            companionAttackWallPlaced = false;
                        }
                        return;
                    }
                    companionMoonboneRebuildFrames++;
                    if (!companionMoonboneFreshWarning)
                    {
                        using var phase = new MemoryStream();
                        using (var writer = new BinaryWriter(phase, System.Text.Encoding.UTF8, true)) npc.ModNPC.SendExtraAI(writer);
                        phase.Position = 0;
                        using var reader = new BinaryReader(phase);
                        byte remaining = reader.ReadByte();
                        if (remaining > 0)
                        {
                            Vector2 direction = new(reader.ReadSingle(), reader.ReadSingle());
                            if (Vector2.DistanceSquared(direction, -Vector2.UnitX) > 0.0025f
                                || (local == null && (companionMoonboneRebuildFrames != 45 || remaining != 25)))
                            {
                                FailWipe($"unexpected rebuilt Moonbone warning: frame={companionMoonboneRebuildFrames}, remaining={remaining}, aim={direction}");
                                return;
                            }
                            companionMoonboneFreshWarning = true;
                            Report($"Loopback moonbone rebuilt warning {role} step={companionStep}");
                        }
                    }
                }
                companionMoonboneDash |= Vector2.DistanceSquared(npc.velocity, new Vector2(-12f, 0f)) < 0.36f;
                foreach (Projectile bolt in Main.ActiveProjectiles)
                {
                    if (IsMoonboneBolt(bolt))
                    {
                        companionMoonboneBolt = true;
                        companionMoonbonePastLane |= bolt.Center.X < left.X - 32f;
                    }
                }
                bool hurt = owner.statLife < CompanionCultivatorLife;
                bool debuffed = owner.HasBuff(disorder);
                bool expectHit = moonboneHit || interruptedCombo;
                if (interruptedCombo && (companionMoonboneDash || companionMoonboneBolt || hurt || debuffed)
                    && (!companionMoonboneFreshWarning || (local == null && companionMoonboneRebuildFrames < 70)))
                {
                    FailWipe("the Moonbone combo resumed before completing a new windup");
                    return;
                }
                if (peer.statLife < CompanionCultivatorLife || peer.HasBuff(disorder) || (!expectHit && (hurt || debuffed)))
                {
                    FailWipe($"unexpected Moonbone attack victim: target={owner.statLife}, observer={peer.statLife}");
                    return;
                }
                if (!companionMoonboneDash || !companionMoonboneBolt
                    || Vector2.DistanceSquared(owner.Center, target) > 16f * 16f
                    || !(expectHit ? hurt && debuffed : companionMoonbonePastLane)) return;
                string outcome = interruptedCombo ? "recovered hit" : moonboneHit ? "hit" : "dodge";
                Report($"Loopback moonbone {outcome} {role} step={companionStep} target={owner.statLife} debuff={debuffed} observer={peer.statLife}");
                companionStep++;
                return;
            }
            if (Vector2.DistanceSquared(owner.Center, right) > 16f * 16f || npc.velocity == Vector2.Zero) return;
            if (npc.velocity.X > -7f || npc.velocity.Y > -3f)
            {
                FailWipe($"the larva did not leap toward the warned side: {npc.velocity}");
                return;
            }
            Report($"Loopback larva leap {role} left after target switched right");
            companionLarvaLeapt = true;
            return;
        }
    }

    private bool CheckArchivedSoulCapacity(Player player, Item item)
    {
        if (SpiritSummonRequirements.GetFailure(player, item.shoot, 2f) == "SlotsFull"
            && !item.ModItem.CanUseItem(player)) return true;
        FailWipe("the archived soul must reject a one-slot player");
        return false;
    }
}
