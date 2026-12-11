using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Content.Items.HandGenerated;

namespace XianXia.Common.Systems;

// Opt-in round trip on the smoke runner's disposable local copies only.
public sealed class ClientSaveAuditSystem : ModSystem
{
    private static readonly CultivationSnapshot Sample = new(
        Energy: 83, Stage: 4, Discovered: true, Pressure: 23, Timer: 480, Intensity: 3,
        TrialStage: 4, Kind: 1, Attempts: 2, ClearedStages: 1 << 3, ArrayCooldown: 123,
        Weakness: 360, SkillCooldown: 240, WardTimer: 90);
    private CultivationSnapshot? restored;
    private int ticks;
    private int jumpFrame;
    private int cloudStarts;
    private bool stacked;
    private float previousY;

    internal void SetProbeControls(Player player)
    {
        if (phase != "read" || jumpFrame == 0 || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer
            || player != Main.LocalPlayer || player.name != "Reader0" || Main.worldName != "SummonProbe"
            || Main.ActivePlayerFileData.IsCloudSave || Main.ActiveWorldFileData.IsCloudSave) return;
        player.controlJump = jumpFrame is 1 or 7 or 13;
    }

    internal void CountCloudStart(Player player)
    {
        if (jumpFrame > 0 && player == Main.LocalPlayer) cloudStarts++;
    }
    private string phase;

    public override void OnWorldLoad()
    {
        jumpFrame = cloudStarts = 0;
        stacked = false;
        restored = null;
        ticks = 0;
        phase = null;
        if (Main.dedServ || Main.netMode != NetmodeID.SinglePlayer) return;
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-xianxia-save-probe");
        if (index < 0 || index + 1 >= args.Length || args[index + 1] is not ("write" or "read")) return;
        string root = Path.TrimEndingDirectorySeparator(Main.SavePath);
        if (!Path.GetFileName(root).StartsWith("client-", StringComparison.Ordinal)
            || !File.Exists(Path.Combine(root, "save-probe.enabled"))) return;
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
        switch (ticks)
        {
            case 60: player.armor[4] = new Item(ItemID.CloudinaBottle); break;
            case 61: player.armor[3].TurnToAir(); break;
            case 62: player.armor[4].TurnToAir(); break;
            case 63:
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

    public override void PostUpdateEverything()
    {
        if (phase == null || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer
            || !Main.LocalPlayer.active || ++ticks < 60) return;
        bool write = phase == "write";
        if (Main.ActivePlayerFileData.IsCloudSave || Main.ActiveWorldFileData.IsCloudSave
            || Main.LocalPlayer.name != "Reader0" || Main.worldName != "SummonProbe") return;
        Player player = Main.LocalPlayer;
        if (!write)
        {
            if (ticks <= 63)
            {
                if (CheckCloudBottles(player))
                    player.armor[3] = new Item(ModContent.ItemType<TribulationCloudBottle>());
                return;
            }
            if (!CheckJump(player)) return;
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
            string actual = $"{reader.Selected},{DownedBossSystem.DownedSpiritVeinWyrm}";
            if (File.ReadAllText(result) == actual)
                Mod.Logger.Info("XianXia save probe restored " + actual);
            else
                Mod.Logger.Error("XianXia save probe mismatch: " + actual);
        }
    }
}

public sealed class ClientJumpAuditPlayer : ModPlayer
{
    public override void SetControls() =>
        ModContent.GetInstance<ClientSaveAuditSystem>().SetProbeControls(Player);

    public override void OnExtraJumpStarted(ExtraJump jump, ref bool playSound)
    {
        if (jump == ExtraJump.CloudInABottle)
            ModContent.GetInstance<ClientSaveAuditSystem>().CountCloudStart(Player);
    }
}
