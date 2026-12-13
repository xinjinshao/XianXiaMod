using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public class MoonboneCultivator : ModNPC

{
    private const int BaseDamage = 160;
    private const int AttackInterval = 70;
    private const int WarningDuration = 25;
    private const float AttackRange = 640f;
    private Player attackTarget;
    private int attackWarning;
    private Vector2 attackDirection;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.MoonboneCultivator.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 4200;

        NPC.damage = BaseDamage;

        NPC.defense = 72;

        NPC.value = 2100f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Fighter;

        AIType = NPCID.Zombie;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(MoonboneCultivator), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.MoonboneAbyssBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (!Main.dedServ) Lighting.AddLight(NPC.Center, 0.08f, 0.18f, 0.24f);
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            DrawAttackWarning();
            if (attackWarning > 0) attackWarning--;
            return;
        }
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target)
            || Vector2.DistanceSquared(NPC.Center, target.Center) > AttackRange * AttackRange
            || !Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height)
            || (attackTarget != null && !ReferenceEquals(attackTarget, target)))
        {
            NPC.localAI[0] = 0f;
            attackTarget = null;
            SetAttackWarning(0);
            return;
        }
        attackTarget = target;
        if (++NPC.localAI[0] < AttackInterval)
        {
            int remaining = AttackInterval - (int)NPC.localAI[0];
            if (remaining <= WarningDuration && attackWarning == 0)
                attackDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
            SetAttackWarning(remaining <= WarningDuration ? remaining : 0);
            DrawAttackWarning();
            return;
        }
        NPC.localAI[0] = 0f;
        Vector2 direction = attackDirection;
        bool warned = attackWarning > 0;
        SetAttackWarning(0);
        if (!warned) return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, direction * 9f,
            ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
            BaseDamage / 2, 1f);
        NPC.velocity = direction * 12f;
        NPC.netUpdate = true;
    }

    private void SetAttackWarning(int remaining)
    {
        if ((remaining > 0) != (attackWarning > 0)) NPC.netUpdate = true;
        attackWarning = remaining;
        if (remaining == 0) attackDirection = Vector2.Zero;
    }

    private void DrawAttackWarning()
    {
        if (!Main.dedServ && attackWarning > 0 && attackWarning % 5 == 0)
            Dust.NewDust(NPC.Center + attackDirection * 36f, 6, 6, DustID.Electric,
                attackDirection.X * 2f, attackDirection.Y * 2f);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)attackWarning);
        if (attackWarning == 0) return;
        writer.Write(attackDirection.X);
        writer.Write(attackDirection.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > WarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        attackWarning = remaining;
        attackDirection = remaining == 0 ? Vector2.Zero : direction;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.Moonbone>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.ColdMoonDust>(), 3, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
