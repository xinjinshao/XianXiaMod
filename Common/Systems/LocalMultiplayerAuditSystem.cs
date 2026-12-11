using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;

namespace XianXia.Common.Systems;

// Only the loopback runner creates this layout and opts in on each process.
public sealed class LocalMultiplayerAuditSystem : ModSystem
{
    private string role;
    private int seeded;
    private int stable;

    public override void OnWorldLoad()
    {
        role = null;
        seeded = stable = 0;
        string root = Path.TrimEndingDirectorySeparator(Main.SavePath);
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-xianxia-loopback") < 0
            || !File.Exists(Path.Combine(root, "loopback.enabled"))
            || Directory.GetParent(root)?.Name.StartsWith("dual-", StringComparison.Ordinal) != true) return;
        role = Path.GetFileName(root);
    }

    private void Report(string message)
    {
        Mod.Logger.Info(message);
        if (Main.dedServ) Console.WriteLine(message);
    }

    public override void PostUpdateEverything()
    {
        if (role == null || Main.worldName != "SummonProbe" || Main.netMode == NetmodeID.SinglePlayer) return;
        bool server = Main.netMode == NetmodeID.Server;
        if (server ? role != "server" : Main.gameMenu || Main.LocalPlayer.name != role) return;
        int seen = 0;
        foreach (Player player in Main.ActivePlayers)
        {
            int index = player.name switch { "Reader0" => 0, "Reader1" => 1, _ => -1 };
            if (index < 0) continue;
            var state = player.GetModPlayer<XianXiaPlayer>();
            byte stage = (byte)(4 + index);
            ushort mask = (ushort)(index == 0 ? 8 : 24);
            int bit = 1 << index;
            if (server && (seeded & bit) == 0)
            {
                if (!state.NetworkInitialized) continue;
                state.ApplySnapshot(state.CaptureSnapshot() with
                {
                    Stage = stage, Discovered = true, Energy = 83 + index,
                    Timer = 0, Intensity = 0, TrialStage = 0, Kind = 0, ClearedStages = mask
                });
                state.SyncPlayer(-1, -1, false);
                seeded |= bit;
                Report($"Loopback seeded {player.name} slot={player.whoAmI}");
            }
            var actual = state.CaptureSnapshot();
            if (actual.Stage == stage && actual.ClearedStages == mask && actual.Discovered)
                seen |= bit;
        }
        stable = seen == 3 ? stable + 1 : 0;
        if (stable != 30) return;
        Report($"Loopback verified {role} Reader0=4/8 Reader1=5/24");
        role = null;
    }
}
