using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

// Opt-in round trip on the smoke runner's disposable local copies only.
public sealed class ClientSaveAuditSystem : ModSystem
{
    private int ticks;
    private string phase;

    public override void OnWorldLoad()
    {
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

    public override void PostUpdateEverything()
    {
        if (phase == null || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer
            || !Main.LocalPlayer.active || ++ticks < 60) return;
        bool write = phase == "write";
        phase = null;
        if (Main.ActivePlayerFileData.IsCloudSave || Main.ActiveWorldFileData.IsCloudSave
            || Main.LocalPlayer.name != "Reader0" || Main.worldName != "SummonProbe") return;
        var reader = Main.LocalPlayer.GetModPlayer<ClassPathReader>();
        string result = Path.Combine(Main.SavePath, "save-probe.txt");
        if (write)
        {
            int selected = reader.Read(true);
            DownedBossSystem.DownedSpiritVeinWyrm = !DownedBossSystem.DownedSpiritVeinWyrm;
            string expected = $"{selected},{DownedBossSystem.DownedSpiritVeinWyrm}";
            WorldGen.SaveAndQuit(() => File.WriteAllText(result, expected));
        }
        else
        {
            string actual = $"{reader.Selected},{DownedBossSystem.DownedSpiritVeinWyrm}";
            if (File.ReadAllText(result) == actual)
                Mod.Logger.Info("XianXia save probe restored " + actual);
            else
                Mod.Logger.Error("XianXia save probe mismatch: " + actual);
        }
    }
}
