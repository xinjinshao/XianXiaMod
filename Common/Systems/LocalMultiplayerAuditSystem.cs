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
    private enum Phase { First, Departing, Replacement, Vacating, Return }
    private Phase phase;

    public override void OnWorldLoad()
    {
        role = null;
        seeded = stable = 0;
        phase = Phase.First;
        string root = Path.TrimEndingDirectorySeparator(Main.SavePath);
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-xianxia-loopback") < 0
            || !File.Exists(Path.Combine(root, "loopback.enabled"))
            || Directory.GetParent(root)?.Name.StartsWith("dual-", StringComparison.Ordinal) != true) return;
        role = Path.GetFileName(root);
        if (role == "Reader2") phase = Phase.Replacement;
        if (role == "Reader1" && File.Exists(Path.Combine(root, "return.enabled"))) phase = Phase.Return;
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
        if (phase is Phase.Departing or Phase.Vacating)
        {
            Player old = Main.player[1];
            if (++stable % 300 == 0)
                Report($"Loopback waiting {role} active={old.active} state={old.GetModPlayer<XianXiaPlayer>().CaptureSnapshot()}");
            if (old.active) return;
            var previous = old.GetModPlayer<XianXiaPlayer>();
            if (server ? previous.NetworkInitialized : previous.CaptureSnapshot() != default) return;
            phase = phase == Phase.Departing ? Phase.Replacement : Phase.Return;
            stable = 0;
            Report($"Loopback released {role} slot=1 next={phase}");
        }
        int seen = 0;
        foreach (Player player in Main.ActivePlayers)
        {
            int index = player.name switch { "Reader0" => 0, "Reader1" => 1, "Reader2" => 2, _ => -1 };
            if (index < 0 || player.whoAmI != (index == 0 ? 0 : 1)) continue;
            var state = player.GetModPlayer<XianXiaPlayer>();
            byte stage = (byte)(4 + index);
            ushort mask = (ushort)((1 << stage) - 8);
            int bit = 1 << index;
            if (server && phase == Phase.Return && index == 1 && !state.NetworkInitialized) continue;
            if (server && phase != Phase.Return && (seeded & bit) == 0)
            {
                if (!state.NetworkInitialized) continue;
                var imported = state.CaptureSnapshot();
                if (index == 2)
                {
                    if (imported.Stage != 0 || imported.ClearedStages != 0 || imported.Timer != 0
                        || imported.WardTimer != 0 || imported.SkillCooldown != 0)
                    {
                        Report($"Loopback failure: stale replacement {imported}");
                        role = null;
                        return;
                    }
                    Report("Loopback clean import Reader2 slot=1");
                }
                state.ApplySnapshot(imported with
                {
                    Stage = stage, Discovered = true, Energy = 83 + index,
                    Timer = 0, Intensity = 0, TrialStage = 0, Kind = 0, ClearedStages = mask
                });
                state.SyncPlayer(-1, -1, false);
                seeded |= bit;
                Report($"Loopback seeded {player.name} slot={player.whoAmI}");
            }
            var actual = state.CaptureSnapshot();
            if (index == 2 && actual.Stage == 5 && actual.ClearedStages == 24)
            {
                Report($"Loopback failure: {role} saw Reader1 state on Reader2");
                role = null;
                return;
            }
            if (actual.Stage == stage && actual.ClearedStages == mask && actual.Discovered)
                seen |= bit;
        }
        stable = seen == (phase == Phase.Replacement ? 5 : 3) ? stable + 1 : 0;
        if (stable != 30) return;
        stable = 0;
        if (phase == Phase.First)
        {
            if (role == "Reader1")
            {
                var file = Main.ActivePlayerFileData;
                string expected = Path.Combine(Main.SavePath, "Players", "Reader1.plr");
                if (file.IsCloudSave || Path.GetFullPath(file.Path) != Path.GetFullPath(expected)
                    || file.Player != Main.LocalPlayer)
                {
                    Report("Loopback failure: unexpected character save path");
                    role = null;
                    return;
                }
                Player.SavePlayer(file);
                Report("Loopback saved Reader1");
            }
            Report($"Loopback verified {role} Reader0=4/8 Reader1=5/24");
            phase = Phase.Departing;
        }
        else if (phase == Phase.Replacement)
        {
            Report($"Loopback reused {role} Reader0=4/8 Reader2=6/56");
            phase = Phase.Vacating;
        }
        else
        {
            Report($"Loopback returned {role} Reader0=4/8 Reader1=5/24");
            role = null;
        }
    }
}
