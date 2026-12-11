using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Items;
using Terraria.Localization;
using XianXia.Content.Items.Weapons;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public sealed class LoopbackAmmoInput : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) =>
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-xianxia-loopback") >= 0
        && File.Exists(Path.Combine(Main.SavePath, "ammo.enabled"));

    public override bool PreItemCheck()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            ModContent.GetInstance<LocalMultiplayerAuditSystem>().ApplyAmmoInput(Player);
        return true;
    }
}

public sealed partial class LocalMultiplayerAuditSystem
{
    private int ammoStep;
    private bool ammoInput;
    private readonly int[] arrowIds = new int[2];

    internal void ApplyAmmoInput(Player actor)
    {
        if (role == null || phase != Phase.Ammo || Main.worldName != "SummonProbe" || actor.name != role) return;
        actor.controlUseTile = false;
        actor.controlUseItem = ammoInput;
        if (!ammoInput) return;
        ammoInput = false;
        actor.releaseUseItem = true;
        Main.mouseX = (int)(actor.Center.X - Main.screenPosition.X);
        Main.mouseY = (int)(actor.Center.Y - Main.screenPosition.Y) + 200;
        Report($"Loopback input {role} step={ammoStep} available={actor.HasAmmo(actor.HeldItem)} owner={actor.whoAmI}");
    }

    private void CheckAmmo(bool server)
    {
        if (!server)
        {
            var actor = Main.LocalPlayer;
            actor.Center = new Vector2((Main.spawnTileX + 5 * Main.myPlayer) * 16, (Main.spawnTileY - 24) * 16);
            actor.velocity = Vector2.Zero;
            actor.fallStart = Main.spawnTileY - 24;
            actor.immune = true;
            actor.immuneTime = 2;
        }
        if (Main.player.Take(2).Any(p => !p.active || p.dead || server && !p.GetModPlayer<XianXiaPlayer>().NetworkInitialized)) return;
        if (ammoStep == 4)
        {
            CheckSkillDenials(server);
            return;
        }
        int bow = ModContent.ItemType<TalismanCrossbow>(), arrow = ModContent.ItemType<CinnabarTalismanArrow>();
        int special = ModContent.ProjectileType<CinnabarArrowProjectile>();
        if (++wormTicks == 1 && !server)
        {
            var actor = Main.LocalPlayer;
            var file = Main.ActivePlayerFileData;
            if (file.IsCloudSave || file.Player != actor || Path.GetFullPath(file.Path) !=
                Path.GetFullPath(Path.Combine(Main.SavePath, "Players", role + ".plr")))
            { FailWipe("unexpected ammo character"); return; }
            actor.selectedItem = 0;
            for (int i = 0; i < 58; ++i)
            {
                int type = i switch { 0 => bow, 1 => actor.whoAmI == 0 ? ItemID.WoodenArrow : arrow, 54 => actor.whoAmI == 0 ? arrow : ItemID.WoodenArrow, _ => 0 };
                if (type == 0 && actor.inventory[i].ammo != AmmoID.Arrow) continue;
                actor.inventory[i] = type == 0 ? new Item() : new Item(type, actor.whoAmI == 1 && type == arrow ? 2 : 1);
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, i);
            }
            NetMessage.SendData(MessageID.PlayerControls, number: actor.whoAmI);
        }
        bool Inventory(Player p, int step) => p.HeldItem.type == bow &&
            RewardCount(p.whoAmI, arrow) == (p.whoAmI == 0 ? (step == 0 ? 1 : 0) : System.Math.Clamp(3 - step, 0, 2)) &&
            RewardCount(p.whoAmI, ItemID.WoodenArrow) == (step < 2 - p.whoAmI ? 1 : 0) &&
            p.GetModPlayer<XianXiaPlayer>().ResourceRevision == 0;
        if (!matched)
        {
            if (wormTicks < 180 || !Main.player.Take(2).All(p => Inventory(p, ammoStep))) return;
            arrowIds[0] = arrowIds[1] = -1;
            matched = true;
            Report($"Loopback ammo ready {role} step={ammoStep} ok");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, $"arrow-{ammoStep}.enabled"))) return;
        if (++stable == 1 && !server) ammoInput = true;
        bool active = false;
        foreach (var shot in Main.ActiveProjectiles)
        {
            if (shot.owner is not (0 or 1) || shot.type != special && shot.type != ProjectileID.WoodenArrowFriendly) continue;
            bool expectsSpecial = shot.owner == 0 ? ammoStep == 0 : ammoStep > 0;
            if (ammoStep >= 2 + shot.owner || shot.type != (expectsSpecial ? special : ProjectileID.WoodenArrowFriendly) ||
                arrowIds[shot.owner] >= 0 && arrowIds[shot.owner] != shot.identity)
            { FailWipe($"unexpected arrow step={ammoStep} type={shot.type} owner={shot.owner}"); return; }
            arrowIds[shot.owner] = shot.identity;
            active = true;
        }
        if (stable > 360)
        {
            string counts = string.Join("/", Main.player.Take(2).Select(p => $"{RewardCount(p.whoAmI, arrow)},{RewardCount(p.whoAmI, ItemID.WoodenArrow)}"));
            FailWipe($"ammo timeout step={ammoStep} ids={arrowIds[0]},{arrowIds[1]} counts={counts}");
            return;
        }
        if (stable < 90 || active || ammoInput || arrowIds.Where((id, owner) => ammoStep < 2 + owner && id < 0).Any() ||
            !Main.player.Take(2).All(p => Inventory(p, ammoStep + 1))) return;
        Report($"Loopback ammo result {role} step={ammoStep} ids={arrowIds[0]},{arrowIds[1]} wood={RewardCount(0, ItemID.WoodenArrow)},{RewardCount(1, ItemID.WoodenArrow)}");
        matched = false;
        stable = 0;
        if (++ammoStep == 4) wormTicks = 0;
    }

    private int denialCount, worldGate;
    private static string DenialKey(string reason) =>
        (reason.StartsWith("BreakthroughRequires", System.StringComparison.Ordinal)
            ? "Mods.XianXia.Progression." : "Mods.XianXia.Skills.") + reason;

    private static string ExpectedDenial(int owner, int index) => (owner, index) switch
    {
        (0, 0) => "NeedArtifact",
        (1, 0) => "NeedWard",
        (0, 1) => "NeedSpiritSevering",
        (1, 1) => "NeedTribulation",
        (_, 2) => "BreakthroughRequiresHardmode",
        (_, 3) => "BreakthroughRequiresPlantera",
        (_, 4) => "BreakthroughRequiresGolem",
        (1, 5) => "BreakthroughRequiresMoonLord",
        (0, 5) or (_, 6) => "NeedEnergy",
        (_, 7) => "Success",
        (_, 8) => "CoolingDown",
        _ => null
    };

    private void ObserveSkillDenial(string text)
    {
        int owner = Main.myPlayer;
        string expected = ExpectedDenial(owner, denialCount);
        if (expected == null) { FailWipe("extra skill feedback"); return; }
        string key = DenialKey(expected);
        if (!Language.Exists(key) || text != Language.GetTextValue(key) || text.Contains("{$"))
        { FailWipe($"unexpected skill feedback {text}"); return; }
        if (denialCount == 7)
        {
            var state = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>();
            int cost = state.GetSpiritualEnergyCost(owner == 0 ? 48 : 60);
            if (state.ResourceRevision != 1 || state.spiritualEnergy != 530 - cost || state.activeSkillCooldown != 1200)
            { FailWipe($"skill payment {state.ResourceRevision}/{state.spiritualEnergy}/{state.activeSkillCooldown}"); return; }
            Report($"Loopback payment {role} owner={owner} energy={state.spiritualEnergy} cooldown={state.activeSkillCooldown}");
        }
        Report($"Loopback denial {role} owner={owner} index={denialCount} reason={expected}");
        denialCount++;
    }

    private void CheckSkillDenials(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, "denials.enabled"))) return;
        int TypeFor(int owner) => owner == 0 ? ModContent.ItemType<HeavenLawArbalest>() : ModContent.ItemType<ArchiveStarCodex>();
        if (++stable == 1 && !server)
        {
            var actor = Main.LocalPlayer;
            var item = new Item(TypeFor(actor.whoAmI));
            var growth = item.GetGlobalItem<RefinedArtifact>();
            growth.SetLevel(3);
            growth.TryAwaken();
            actor.inventory[0] = item;
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, actor.whoAmI, 0);
        }
        if (stable > 1200) { FailWipe($"skill denial timeout gate={worldGate} count={denialCount}"); return; }
        if (!matched)
        {
            if (!Main.player.Take(2).All(p => p.HeldItem.type == TypeFor(p.whoAmI) && RefinedArtifact.IsAwakened(p.HeldItem))) return;
            matched = true;
            Report($"Loopback denial ready {role}");
        }
        if (!File.Exists(Path.Combine(Main.SavePath, "request-skills.enabled"))) return;
        if (worldGate == 7)
        {
            CheckPaidSkills(server);
            return;
        }
        if (worldGate >= 2)
        {
            CheckWorldGate(server);
            return;
        }
        if (++wormTicks == 1 || wormTicks == 61)
        {
            if (!server)
            {
                int owner = Main.myPlayer, index = wormTicks == 1 ? 0 : 1;
                var skill = index == 0 ? (owner == 0 ? ArtifactSkill.SwordBurst : ArtifactSkill.WardGuard)
                    : (owner == 0 ? ArtifactSkill.HeavenLawVolley : ArtifactSkill.CodexConstellation);
                if (ArtifactSkillTransactions.UnavailableReason(Main.LocalPlayer, skill) != "Mods.XianXia.Skills." + ExpectedDenial(owner, index))
                { FailWipe("skill preview mismatch"); return; }
                ArtifactSkillTransactions.Request(Main.LocalPlayer, skill);
            }
        }
        if (Main.player.Take(2).Any(p => p.GetModPlayer<XianXiaPlayer>().ResourceRevision != 0 ||
            p.GetModPlayer<XianXiaPlayer>().activeSkillCooldown != 0))
        { FailWipe("denied skill changed resources or cooldown"); return; }
        if (wormTicks < 150 || !server && denialCount != 2) return;
        Report($"Loopback gate checked {role} index=1");
        worldGate = 2;
        wormTicks = 0;
    }

    private void CheckWorldGate(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, $"world-gate-{worldGate}.enabled"))) return;
        if (++wormTicks == 1 && server)
        {
            Main.hardMode = worldGate >= 3;
            NPC.downedPlantBoss = worldGate >= 4;
            NPC.downedGolemBoss = worldGate >= 5;
            NPC.downedMoonlord = worldGate >= 6;
            NetMessage.SendData(MessageID.WorldData);
            SetCommissionStage((int)CultivationStage.Tribulation);
        }
        if (Main.player.Take(2).Any(p => p.GetModPlayer<XianXiaPlayer>().ResourceRevision != 0 ||
            p.GetModPlayer<XianXiaPlayer>().activeSkillCooldown != 0))
        { FailWipe("world gate changed resources or cooldown"); return; }
        if (wormTicks == 30 && !server)
        {
            int owner = Main.myPlayer;
            var skill = owner == 0 ? ArtifactSkill.HeavenLawVolley : ArtifactSkill.CodexConstellation;
            string reason = ArtifactSkillTransactions.UnavailableReason(Main.LocalPlayer, skill);
            if (reason != DenialKey(ExpectedDenial(owner, worldGate)))
            { FailWipe($"gate {worldGate} preview mismatch: {reason}"); return; }
            ArtifactSkillTransactions.Request(Main.LocalPlayer, skill);
        }
        if (wormTicks < 90 || !server && denialCount != worldGate + 1) return;
        Report($"Loopback gate checked {role} index={worldGate}");
        wormTicks = 0;
        worldGate++;
    }

    private readonly System.Collections.Generic.HashSet<(int Owner, int Id)> paidShots = new();

    private void CheckPaidSkills(bool server)
    {
        if (!File.Exists(Path.Combine(Main.SavePath, "paid-skills.enabled"))) return;
        if (++wormTicks == 1 && server)
        {
            foreach (var actor in Main.player.Take(2))
            {
                var state = actor.GetModPlayer<XianXiaPlayer>();
                state.ApplySnapshot(state.CaptureSnapshot() with { Stage = 8, ClearedStages = 504, Energy = 530 });
                state.SyncPlayer(-1, -1, false);
            }
        }
        if (!server && wormTicks is 45 or 105)
        {
            var skill = Main.myPlayer == 0 ? ArtifactSkill.HeavenLawVolley : ArtifactSkill.CodexConstellation;
            var actor = Main.LocalPlayer;
            string expected = wormTicks == 45 ? null : "Mods.XianXia.Skills.CoolingDown";
            if (ArtifactSkillTransactions.UnavailableReason(actor, skill) != expected)
            { FailWipe("paid skill preview mismatch"); return; }
            Main.mouseX = (int)(actor.Center.X - Main.screenPosition.X);
            Main.mouseY = (int)(actor.Center.Y - Main.screenPosition.Y) + 200;
            ArtifactSkillTransactions.Request(actor, skill);
            if (wormTicks == 45) ArtifactSkillTransactions.Request(actor, skill);
        }
        int bolt = ModContent.ProjectileType<HeavenLawBolt>(), orb = ModContent.ProjectileType<ArchiveStarOrb>();
        foreach (var shot in Main.ActiveProjectiles)
        {
            if (shot.type != bolt && shot.type != orb) continue;
            if (shot.owner != (shot.type == bolt ? 0 : 1) || shot.identity < 0)
            { FailWipe("paid projectile ownership"); return; }
            paidShots.Add((shot.owner, shot.identity));
        }
        if (wormTicks < 180) return;
        foreach (var actor in Main.player.Take(2))
        {
            var state = actor.GetModPlayer<XianXiaPlayer>();
            int shots = paidShots.Count(s => s.Owner == actor.whoAmI);
            if (state.ResourceRevision != 1 || state.activeSkillCooldown is < 1000 or > 1150 || shots != 3)
            { FailWipe($"paid settlement {actor.whoAmI} {state.ResourceRevision}/{state.activeSkillCooldown}/{shots}"); return; }
        }
        if (!server && denialCount != 9) { FailWipe("missing paid skill feedback"); return; }
        string ids = string.Join(",", paidShots.OrderBy(s => s.Owner).ThenBy(s => s.Id).Select(s => s.Id));
        Report($"Loopback paid {role} ids={ids}");
        Report($"Loopback denial complete {role} count={denialCount}");
        role = null;
    }
}
