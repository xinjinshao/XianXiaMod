using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed class LoopbackCompanionInput : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "companions.enabled"));

    public override bool PreItemCheck()
    {
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().ApplyCompanionInput(Player);
        return true;
    }

    public override void PostItemCheck() =>
        ModContent.GetInstance<LocalMultiplayerAuditSystem>().CheckCompanionInput(Player);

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
    internal const float PatrolSpeed = 2.5f;
    private const float PatrolHalfHeight = 100f;

    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "companions.enabled"));

    internal static bool IsTarget(NPC npc) => npc.type == NPCID.Paladin && (int)npc.ai[3] / 100 == Marker / 100;

    public override bool PreAI(NPC npc)
    {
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
    private int companionObservations;
    private int companionStableFrames;
    private bool companionActionTaken;
    private bool companionAccessoryEquipped;
    private Item[] companionItems;
    private const int CompanionAccessorySlot = 3;
    private const int CompanionHotbarSlot = 7;
    private bool companionInput, companionInputApplied, companionManaChecked, companionDeniedMana, companionExpectManaDenial;
    private int companionManaBefore, companionManaCost, companionPreviousSelection;
    private int companionPreviousMana;
    private Item companionPreviousItem;
    private bool companionWorldUnlocked;
    private bool companionTargetSpawned, companionHitObserved, companionBurnObserved;
    private bool companionPatrolObserved;
    private Vector2? companionReturnPosition;

    internal void RecordCompanionHit(NPC target, Projectile projectile)
    {
        if (!IsCompanionInputPlayer(Main.LocalPlayer) || projectile.owner != Main.myPlayer
            || target.ai[3] != LoopbackCompanionTarget.Marker + companionStep) return;
        Item item = companionItems[companionStep / 4];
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
        if (!owner.active || !peer.active || owner.dead || peer.dead) return;
        if (server && !companionWorldUnlocked)
        {
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            companionWorldUnlocked = true;
            NetMessage.SendData(MessageID.WorldData);
        }
        if (!Main.hardMode || !NPC.downedPlantBoss || !NPC.downedGolemBoss || !NPC.downedMoonlord) return;
        Player local = server ? null : Main.LocalPlayer;
        if (companionStep == companionItems.Length * 4)
        {
            CheckLiveCompanionBolts(local);
            return;
        }
        Item item = companionItems[companionStep / 4];
        int stage = companionStep % 4;
        int expectedOwnerCount = stage is 1 or 3 ? 0 : 1;
        int expectedPeerCount = stage == 3 ? 0 : 1;
        float slots = item.ModItem is ArchivedImmortalSoulContract ? 2f : 1f;
        bool combat = stage == 0;
        bool furnace = item.ModItem is FurnaceAshSpiritContract;
        NPC target = combat ? PrepareCompanionTarget(local) : null;
        bool movingTarget = companionStep == LoopbackCompanionTarget.MovingStep;
        if (movingTarget && target != null && System.Math.Abs(target.Center.Y - target.ai[2]) >= 80f)
            companionPatrolObserved = true;
        if (furnace && target != null && target.HasBuff(BuffID.OnFire3)) companionBurnObserved = true;
        if (server && stage == 1 && companionTargetSpawned)
        {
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
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.type != item.shoot) continue;
            if (projectile.owner == 0) ownerCount++;
            if (projectile.owner == 1) peerCount++;
            allCanAct &= projectile.ModProjectile is SmallArtifactSpirit { CanAct: true }
                && projectile.minion && projectile.minionSlots == slots;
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
                if (companionPreviousItem == null)
                {
                    companionPreviousItem = local.inventory[CompanionHotbarSlot];
                    companionPreviousSelection = local.selectedItem;
                    companionPreviousMana = local.statMana;
                }
                local.inventory[CompanionHotbarSlot] = item.Clone();
                local.selectedItem = CompanionHotbarSlot;
                local.manaRegenDelay = 120;
                companionExpectManaDenial = stage == 0 && !companionDeniedMana;
                local.statMana = local.GetManaCost(local.HeldItem) - (companionExpectManaDenial ? 1 : 0);
                companionInput = true;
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
        // Observe longer than the projectile's initial lifetime to prove buff upkeep.
        if (++companionStableFrames < 240) return;
        if (combat)
        {
            if (target == null || (server ? target.life >= target.lifeMax : !companionHitObserved)
                || furnace && !companionBurnObserved || movingTarget && !companionPatrolObserved) return;
            Report($"Loopback companion combat {role} step={companionStep} life={target.life} burn={companionBurnObserved} patrol={companionPatrolObserved}");
        }
        Report($"Loopback companions {role} step={companionStep} owner={ownerCount} peer={peerCount}");
        companionStep++;
        companionStableFrames = 0;
        companionActionTaken = false;
        companionManaChecked = companionDeniedMana = false;
        companionHitObserved = companionBurnObserved = companionPatrolObserved = false;
        if (local != null && companionReturnPosition is { } returnPosition)
        {
            local.Center = returnPosition;
            local.velocity = Vector2.Zero;
            local.fallStart = (int)(local.position.Y / 16);
            companionReturnPosition = null;
        }
        if (companionStep != companionItems.Length * 4) return;
        if (local != null)
        {
            if (companionAccessoryEquipped) local.armor[CompanionAccessorySlot].TurnToAir();
            local.inventory[CompanionHotbarSlot] = companionPreviousItem;
            local.selectedItem = companionPreviousSelection;
            local.statMana = companionPreviousMana;
        }
    }

    private NPC PrepareCompanionTarget(Player local)
    {
        Vector2 origin = new(Main.spawnTileX * 16, (Main.spawnTileY - 35) * 16);
        if (local != null)
        {
            companionReturnPosition ??= local.Center;
            local.Center = origin + new Vector2(local.whoAmI * 32, 0);
            local.velocity = Vector2.Zero;
            local.fallStart = (int)(local.position.Y / 16);
        }

        int marker = LoopbackCompanionTarget.Marker + companionStep;
        if (local == null && !companionTargetSpawned)
        {
            Vector2 targetPosition = origin + new Vector2(420, 0);
            int index = NPC.NewNPC(Main.player[0].GetSource_FromThis(), (int)targetPosition.X, (int)targetPosition.Y,
                NPCID.Paladin, ai2: targetPosition.Y, ai3: marker);
            if (index >= Main.maxNPCs) return null;
            NPC target = Main.npc[index];
            target.Center = targetPosition;
            target.netUpdate = true;
            companionTargetSpawned = true;
        }
        foreach (NPC npc in Main.ActiveNPCs)
            if (LoopbackCompanionTarget.IsTarget(npc) && npc.ai[3] == marker) return npc;
        return null;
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
        role = null;
    }

    private bool CheckArchivedSoulCapacity(Player player, Item item)
    {
        if (SpiritSummonRequirements.GetFailure(player, item.shoot, 2f) == "SlotsFull"
            && !item.ModItem.CanUseItem(player)) return true;
        FailWipe("the archived soul must reject a one-slot player");
        return false;
    }
}
