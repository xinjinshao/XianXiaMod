using System;
using System.IO;

using Microsoft.Xna.Framework;

using Terraria;

using Terraria.GameContent.Bestiary;

using Terraria.GameContent.ItemDropRules;

using Terraria.ID;

using Terraria.ModLoader;

namespace XianXia.Content.NPCs.Enemies;

public class ScriptureArchiveEcho : ModNPC

{
    private const int BaseDamage = 66;
    private const int VolleyInterval = 105;
    private const int WarningDuration = 30;
    private Player volleyTarget;
    private int volleyWarning;
    private Vector2 volleyDirection;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = global::XianXia.Common.Animation.NpcFrameAnimator.EnemyFrameCount;
    }


    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)

    {

        bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.XianXia.Bestiary.ScriptureArchiveEcho.Text"));

    }



    public override void SetDefaults()

    {

        NPC.width = 48;

        NPC.height = 48;

        NPC.lifeMax = 720;

        NPC.damage = BaseDamage;

        NPC.defense = 28;

        NPC.value = 360f;

        NPC.knockBackResist = 0.45f;

        NPC.HitSound = SoundID.NPCHit1;

        NPC.DeathSound = SoundID.NPCDeath1;

        NPC.aiStyle = NPCAIStyleID.Bat;

        AIType = NPCID.CaveBat;

        NPC.noGravity = true;



    }



    public override float SpawnChance(NPCSpawnInfo spawnInfo)

    {
        if (!global::XianXia.Common.Systems.EnemySpawnRules.Allows(nameof(ScriptureArchiveEcho), Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord)) return 0f;


        return spawnInfo.Player.InModBiome<global::XianXia.Content.Biomes.TenThousandSectsRuinsBiome>() ? 0.18f : 0f;

    }



    public override void PostAI()
    {
        if (NPC.localAI[2] > 0f) NPC.localAI[2]--;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            UpdateDefense();
            DrawVolleyWarning();
            if (volleyWarning > 0) volleyWarning--;
            return;
        }
        if (!global::XianXia.Common.Systems.EnemyTargeting.TryGetLivingTarget(NPC, out Player target))
        {
            NPC.localAI[0] = NPC.localAI[1] = NPC.localAI[2] = 0f;
            volleyTarget = null;
            SetVolleyWarning(0);
            UpdateDefense();
            return;
        }
        if (!ReferenceEquals(volleyTarget, target))
        {
            NPC.localAI[0] = 0f;
            volleyTarget = target;
            SetVolleyWarning(0);
        }
        UpdateDefense();
        if (!Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height))
        {
            NPC.localAI[0] = 0f;
            SetVolleyWarning(0);
            return;
        }
        if (++NPC.localAI[0] < VolleyInterval)
        {
            int remaining = VolleyInterval - (int)NPC.localAI[0];
            if (remaining <= WarningDuration && volleyWarning == 0)
                volleyDirection = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            SetVolleyWarning(remaining <= WarningDuration ? remaining : 0);
            DrawVolleyWarning();
            return;
        }
        NPC.localAI[0] = 0f;
        Vector2 direction = volleyDirection;
        bool warned = volleyWarning > 0;
        SetVolleyWarning(0);
        if (!warned) return;
        if (++NPC.localAI[1] >= 3f)
        {
            NPC.localAI[1] = 0f;
            NPC.localAI[2] = 30f;
            UpdateDefense();
            DrawShield();
        }
        for (int i = -1; i <= 1; i++)
        {
            Vector2 velocity = VolleyRay(direction, i) * 6.5f;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                ModContent.ProjectileType<global::XianXia.Content.Projectiles.BossSpiritBoltProjectile>(),
                BaseDamage / 4, 0.5f);
        }
    }

    private static Vector2 VolleyRay(Vector2 direction, int ray)
        => direction.RotatedBy(MathHelper.ToRadians(12f * ray));

    private void SetVolleyWarning(int remaining)
    {
        if ((remaining > 0) != (volleyWarning > 0)) NPC.netUpdate = true;
        volleyWarning = remaining;
        if (remaining == 0) volleyDirection = Vector2.Zero;
    }

    private void DrawVolleyWarning()
    {
        if (Main.dedServ || volleyWarning <= 0 || volleyWarning % 5 != 0) return;
        for (int ray = -1; ray <= 1; ray++)
        {
            Vector2 direction = VolleyRay(volleyDirection, ray);
            Dust.NewDust(NPC.Center + direction * 56f, 6, 6, DustID.Electric, direction.X * 2f, direction.Y * 2f);
        }
    }

    private void UpdateDefense()
    {
        int defense = NPC.localAI[2] > 0f ? 72 : NPC.life < NPC.lifeMax / 2 ? 36 : 28;
        if (NPC.defense != defense && Main.netMode != NetmodeID.MultiplayerClient) NPC.netUpdate = true;
        NPC.defense = defense;
    }

    private void DrawShield()
    {
        if (Main.dedServ) return;
        for (int j = 0; j < 12; j++)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GoldCoin, 0f, -2f, 100, default, 0.6f);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)Math.Clamp((int)NPC.localAI[2], 0, 30));
        writer.Write((byte)volleyWarning);
        if (volleyWarning == 0) return;
        writer.Write(volleyDirection.X);
        writer.Write(volleyDirection.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        bool wasShielded = NPC.localAI[2] > 0f;
        NPC.localAI[2] = Math.Min(30, (int)reader.ReadByte());
        byte remaining = reader.ReadByte();
        Vector2 direction = remaining == 0 ? Vector2.Zero : new Vector2(reader.ReadSingle(), reader.ReadSingle());
        float lengthSquared = direction.LengthSquared();
        if (remaining > WarningDuration || !float.IsFinite(lengthSquared) || lengthSquared < 0.99f || lengthSquared > 1.01f)
            remaining = 0;
        volleyWarning = remaining;
        volleyDirection = remaining == 0 ? Vector2.Zero : direction;
        UpdateDefense();
        if (!wasShielded && NPC.localAI[2] > 0f) DrawShield();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => global::XianXia.Common.Systems.EnemyContact.HasSight(NPC, target);

    public override void ModifyNPCLoot(NPCLoot npcLoot)

    {

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.HandGenerated.TornScrollPage>(), 2, 1, 2));

        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<global::XianXia.Content.Items.Materials.SectTrialToken>(), 4, 1, 2));

    }

    public override void FindFrame(int frameHeight)
    {
        global::XianXia.Common.Animation.NpcFrameAnimator.Animate(NPC, frameHeight, Main.npcFrameCount[Type], 7);
    }
}
