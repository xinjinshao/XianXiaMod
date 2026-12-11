using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    public override void Load()
    {
        if (Main.dedServ && Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SCOPE") == "tide-world")
            On_WorldFile.SetOngoingToTemps += AuditAfterWorldClockLoad;
    }

    public override void Unload()
    {
        if (Main.dedServ && Environment.GetEnvironmentVariable("XIANXIA_AUDIT_SCOPE") == "tide-world")
            On_WorldFile.SetOngoingToTemps -= AuditAfterWorldClockLoad;
    }

    private void AuditAfterWorldClockLoad(On_WorldFile.orig_SetOngoingToTemps original)
    {
        original();
        RunOnce();
    }

    private static void AuditSpiritTidePackets(Action<bool,string> check)
    {
        int slot = Enumerable.Range(0,Main.maxNPCs).First(i => !Main.npc[i].active);
        NPC original = Main.npc[slot]; int mode = Main.netMode, local = Main.myPlayer; bool day = Main.dayTime;
        var bosses = Main.npc.Where(npc => npc.active && npc.boss).ToArray();
        var clients = (RemoteClient[])Netplay.Clients.Clone(); var connection = Netplay.Connection;
        bool[] broadcast = NetMessage.buffer.Take(2).Select(buffer => buffer.broadcast).ToArray();
        var history = (long[])NpcEncounterIdentitySystem.ClientLastSeen.Clone();
        var eventFields = typeof(SpiritTideSystem).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(f => !f.IsLiteral && !f.IsInitOnly).Select(f => (Field:f,Value:f.GetValue(null))).ToArray();
        var system = ModContent.GetInstance<SpiritTideSystem>(); var output = new AuditOutputSocket(true);
        try {
            Main.dayTime = false;
            foreach (var boss in bosses) boss.active = false;
            AuditSpiritTideClock(system, check);
            int shard = ModContent.NPCType<IronShardSpirit>();
            int moth = ModContent.NPCType<MiasmaFlowerMoth>();
            int hawk = ModContent.NPCType<ThunderPatternHawk>();
            for (int wave = 1; wave <= 3; wave++) foreach (int type in new[] { ModContent.NPCType<WanderingSpiritSlime>(),ModContent.NPCType<ShatteredJadeWorm>(),ModContent.NPCType<TalismanBat>(),shard,moth,hawk }) {
                if (wave < SpiritTideEnemies.FirstReinforcementWave(type)) continue;
                Main.netMode = NetmodeID.Server; Main.myPlayer = Main.maxPlayers;
                for (int i = 0; i < Netplay.Clients.Length; i++) Netplay.Clients[i] = new RemoteClient { Id=i,Socket=i == 0 ? output : new AuditOutputSocket(),State=i == 0 ? 10 : 0,IsActive=i == 0 };
                system.LoadWorldData(new TagCompound { ["spiritTideActive"]=true,["spiritTideWave"]=wave,["spiritTideKills"]=0 });
                Main.npc[slot] = new NPC { whoAmI=slot }; NPC authority = Main.npc[slot]; authority.SetDefaults(type); authority.active=true; authority.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8,100);
                check(authority.TypeName == Lang.GetNPCNameValue(type), "native ordinary NPC retains its name before tide tagging");
                int baseDefense = authority.defense;
                int baseline = authority.lifeMax; authority.GetGlobalNPC<SpiritTideEnemies>().OnSpawn(authority,new EntitySource_SpawnNPC());
                if (type == moth) authority.localAI[0] = 30;
                check(authority.lifeMax == baseline * (wave + 1),"native tide fixture boosts actual registered enemy by wave");
                check(authority.defDefense == baseDefense + 3 * wave && authority.defense == authority.defDefense,
                    "tide wave sets current and default defense on the server");
                foreach (bool wounded in new[] { false,true }) {
                    authority.defense = wounded ? -5 : authority.defDefense;
                    Main.netMode=NetmodeID.Server; Main.myPlayer=Main.maxPlayers; Main.npc[slot]=authority;
                    authority.life = wounded ? Math.Max(1,authority.lifeMax / 3) : authority.lifeMax; output.Sent.Clear();
                    NetMessage.SendData(MessageID.SyncNPC,0,-1,null,slot);
                    byte[] packet=output.Sent.Last(p => p.Length > 2 && p[2] == MessageID.SyncNPC), payload=packet[2..];
                    Main.netMode=NetmodeID.MultiplayerClient; Main.myPlayer=0; Netplay.Connection=new RemoteServer(); Array.Clear(NpcEncounterIdentitySystem.ClientLastSeen);
                    Main.npc[slot]=new NPC { whoAmI=slot };
                    var buffer=new MessageBuffer { whoAmI=256,readBuffer=payload,reader=new BinaryReader(new MemoryStream(payload)) };
                    try { buffer.GetData(0,payload.Length,out int kind); check(kind == MessageID.SyncNPC,"official client decoder accepts captured native tide NPC packet"); } finally { buffer.reader.Dispose(); }
                    NPC receiver=Main.npc[slot];
                    check(receiver.active && receiver.type == type && receiver.lifeMax == authority.lifeMax && receiver.damage == authority.damage && receiver.defense == authority.defDefense && receiver.defDefense == authority.defDefense,"official tide NPC decoding preserves boosted type and combat stats");
                    check(receiver.life == authority.life,"official tide NPC decoding preserves current life for full and wounded enemies: " + type + "/" + wave + "/" + wounded + $" actual={receiver.life} expected={authority.life}");
                    if (type == hawk)
                    {
                        bool priorMoon = Main.bloodMoon;
                        try
                        {
                            using var delayed = new MemoryStream();
                            using var writer = new BinaryWriter(delayed);
                            writer.Write((byte)(wounded ? 0 : 30));
                            writer.Write((byte)(wounded ? 30 : 0));
                            writer.Write(1f);
                            writer.Write(0f);
                            delayed.Position = 0;
                            using var reader = new BinaryReader(delayed);
                            receiver.ModNPC.ReceiveExtraAI(reader);
                            receiver.velocity = new Microsoft.Xna.Framework.Vector2(wounded ? 15 : 2, 0);
                            Main.bloodMoon = true;
                            receiver.ModNPC.PostAI();
                            Main.bloodMoon = false;
                            receiver.ModNPC.PostAI();
                            using var idle = new MemoryStream();
                            using var outputWriter = new BinaryWriter(idle);
                            receiver.ModNPC.SendExtraAI(outputWriter);
                            check(idle.ToArray().SequenceEqual(new byte[] { 0, 0 })
                                && receiver.velocity.X == (wounded ? 4.5f : 2f),
                                "native tide hawk clears delayed warning or dive across blood moon pause and resume");
                        }
                        finally { Main.bloodMoon = priorMoon; }
                    }
                    var previousCulture = Language.ActiveCulture;
                    try
                    {
                        foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                        {
                            LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                            string ordinaryName = Lang.GetNPCNameValue(type);
                            string expected = Language.GetTextValue("Mods.XianXia.SpiritTide.EnemyName", ordinaryName);
                            check(expected != ordinaryName && !expected.StartsWith("Mods.", StringComparison.Ordinal)
                                && authority.TypeName == expected && receiver.TypeName == expected,
                                "native authority and fresh client replica resolve the localized event enemy name");
                        }
                    }
                    finally
                    {
                        LanguageManager.Instance.SetLanguage(previousCulture);
                    }
                    if (type == moth)
                        check(receiver.localAI[0] == 30, "official tide NPC decoding carries the moth's poison warning frame to a fresh replica");
                }
            }
            AuditSpiritTideRetirementPackets(system, slot, check);
        } finally {
            foreach (var boss in bosses) boss.active = true;
            Main.npc[slot]=original; clients.CopyTo(Netplay.Clients,0); Netplay.Connection=connection; Main.netMode=mode;Main.myPlayer=local;Main.dayTime=day;
            for (int peer = 0; peer < broadcast.Length; peer++)
                NetMessage.buffer[peer].broadcast = broadcast[peer];
            history.CopyTo(NpcEncounterIdentitySystem.ClientLastSeen,0); foreach (var field in eventFields) field.Field.SetValue(null,field.Value);
        }
        check(ReferenceEquals(Main.npc[slot],original) && SpiritTideSystem.Active == (bool)eventFields.First(f => f.Field.Name.Contains("<Active>")).Value,"native tide packet audit restores event NPC and networking context");
    }

    private static void AuditSpiritTideRetirementPackets(SpiritTideSystem system, int slot, Action<bool, string> check)
    {
        AuditOutputSocket[] outputs = [new(true), new(true)];
        for (int peer = 0; peer < outputs.Length; peer++)
        {
            Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = outputs[peer], State = 10, IsActive = true };
            NetMessage.buffer[peer].broadcast = true;
        }

        void Decode(byte[] packet, int peer, NPC target)
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = peer;
            Netplay.Connection = new RemoteServer { State = 10 };
            Main.npc[slot] = target;
            byte[] payload = packet[2..];
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            check(kind == MessageID.SyncNPC, $"native tide retirement audit decodes SyncNPC for receiver {peer}");
        }

        foreach (bool dawn in new[] { true, false })
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Main.dayTime = false;
            system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 3 });
            var authority = new NPC { whoAmI = slot };
            Main.npc[slot] = authority;
            authority.SetDefaults(ModContent.NPCType<WanderingSpiritSlime>());
            authority.active = true;
            authority.Center = new Microsoft.Xna.Framework.Vector2(Main.maxTilesX * 8, 100);
            var state = authority.GetGlobalNPC<SpiritTideEnemies>();
            state.OnSpawn(authority, new EntitySource_SpawnNPC());
            var appeared = new byte[outputs.Length][];
            for (int peer = 0; peer < outputs.Length; peer++)
            {
                outputs[peer].Sent.Clear();
                NetMessage.SendData(MessageID.SyncNPC, peer, number: slot);
                appeared[peer] = outputs[peer].Sent.Single(packet => packet.Length > 2 && packet[2] == MessageID.SyncNPC);
                outputs[peer].Sent.Clear();
            }

            Main.dayTime = dawn;
            if (!dawn)
                system.LoadWorldData(new TagCompound());
            check(!state.PreAI(authority) && !authority.active && !state.PreAI(authority)
                && outputs.All(socket => socket.Sent.Count(packet => packet.Length > 2 && packet[2] == MessageID.SyncNPC) == 1),
                $"native tide retirement broadcasts just one removal to each receiver: dawn={dawn}");

            for (int peer = 0; peer < outputs.Length; peer++)
            {
                Array.Clear(NpcEncounterIdentitySystem.ClientLastSeen);
                Decode(appeared[peer], peer, new NPC { whoAmI = slot });
                NPC replica = Main.npc[slot];
                check(replica.active && replica.lifeMax == authority.lifeMax, $"native receiver {peer} starts with a live boosted tide enemy");
                Decode(outputs[peer].Sent.Single(packet => packet.Length > 2 && packet[2] == MessageID.SyncNPC), peer, replica);
                check(!Main.npc[slot].active, $"native receiver {peer} removes the tide enemy from the same slot: dawn={dawn}");
            }
        }
    }

    private static void AuditSpiritTideClock(SpiritTideSystem system, Action<bool, string> check)
    {
        const string key = "Mods.XianXia.SpiritTide.TimeUntilDawn";
        double timeBefore = Main.time;
        bool dayBefore = Main.dayTime;
        bool rainBefore = Main.slimeRain;
        var cultureBefore = Language.ActiveCulture;
        try
        {
            system.LoadWorldData(new TagCompound { ["spiritTideActive"] = true, ["spiritTideWave"] = 2, ["spiritTideKills"] = 5 });
            foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                Main.dayTime = false;
                foreach (var (clock, hours, minutes) in new[] { (0d, 9, 0), (Main.nightLength / 2, 4, 30), (Main.nightLength - 1, 0, 1) })
                {
                    Main.time = clock;
                    string expected = Language.GetTextValue(key, hours, minutes);
                    check(SpiritTideSystem.GetGuidance().Contains(expected, StringComparison.Ordinal)
                        && system.HudText() == SpiritTideSystem.ProgressText() + "\n" + expected
                        && !expected.Contains(key, StringComparison.Ordinal) && SpiritTideSystem.Wave == 2 && SpiritTideSystem.Kills == 5,
                        $"native {culture} spirit tide HUD and ledger display {hours}:{minutes:00} until dawn without changing progress");
                }
                var viewer = new Player { active = true, statLife = 100, townNPCs = 1, ZoneOverworldHeight = false };
                string surface = Language.GetTextValue("Mods.XianXia.SpiritTide.MoveToSurface");
                string town = Language.GetTextValue("Mods.XianXia.SpiritTide.LeaveTown");
                check(system.HudText(viewer) == system.HudText() + "\n" + surface && !surface.Contains("Mods.XianXia."),
                    $"native {culture} tide HUD advises an underground viewer to move to the surface");
                viewer.ZoneOverworldHeight = true;
                check(system.HudText(viewer) == system.HudText() + "\n" + town && !town.Contains("Mods.XianXia."),
                    $"native {culture} tide HUD advises a surface viewer to leave town");
                Main.slimeRain = true;
                check(system.HudText(viewer) == system.HudText() && SpiritTideSystem.Kills == 5,
                    $"native {culture} global tide pause suppresses personal location guidance without changing kills");
                Main.slimeRain = rainBefore;
                Main.dayTime = true;
                check(!SpiritTideSystem.GetGuidance().Contains(Language.GetTextValue(key, 0, 1), StringComparison.Ordinal)
                    && system.HudText() == null
                    && !SpiritTideSystem.GetGuidance().Contains(SpiritTideSystem.ProgressText(), StringComparison.Ordinal)
                    && SpiritTideSystem.Active && SpiritTideSystem.Kills == 5,
                    $"native {culture} spirit tide HUD and ledger hide stale progress at dawn");
            }
        }
        finally
        {
            Main.time = timeBefore;
            Main.dayTime = dayBefore;
            Main.slimeRain = rainBefore;
            LanguageManager.Instance.SetLanguage(cultureBefore);
        }
    }

    private static void AuditSpiritTideWorldClockPackets(Action<bool, string> check)
    {
        const string clockKey = "Mods.XianXia.SpiritTide.TimeUntilDawn";
        var system = ModContent.GetInstance<SpiritTideSystem>();
        var savedFields = typeof(SpiritTideSystem)
            .GetFields(BindingFlags.DeclaredOnly | BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => !field.IsLiteral && !field.IsInitOnly)
            .Select(field => (Field: field, Target: field.IsStatic ? null : system, Value: field.GetValue(field.IsStatic ? null : system)))
            .ToArray();
        var clients = Netplay.Clients.Take(2).ToArray();
        var connection = Netplay.Connection;
        var cultureBefore = Language.ActiveCulture;
        int mode = Main.netMode, local = Main.myPlayer;
        double timeBefore = Main.time;
        bool dayBefore = Main.dayTime;
        var outputs = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
        byte[] baseline = null;

        byte[] Capture(int client)
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            outputs[client].Sent.Clear();
            NetMessage.SendData(MessageID.WorldData, client);
            return outputs[client].Sent.Single(packet => packet.Length > 2 && packet[2] == MessageID.WorldData)[2..];
        }

        void Receive(byte[] payload, int peer)
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = peer;
            Netplay.Connection = new RemoteServer { State = 10 };
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            check(kind == MessageID.WorldData, "native client decoder receives the captured world clock packet");
        }

        try
        {
            for (int peer = 0; peer < outputs.Length; peer++)
                Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = outputs[peer], State = 10, IsActive = true };
            baseline = Capture(0);
            foreach (var (day, clock, wave, kills, hours, minutes) in new[]
            {
                (false, Main.nightLength / 2, 2, 5, 4, 30),
                (false, Main.nightLength - 1, 3, 23, 0, 1),
                (true, 0d, 0, 0, 0, 0),
            })
            {
                Main.dayTime = day;
                Main.time = clock;
                system.LoadWorldData(new TagCompound { ["spiritTideActive"] = !day, ["spiritTideWave"] = wave, ["spiritTideKills"] = kills });
                if (wave == 2 && Environment.GetEnvironmentVariable("XIANXIA_AUDIT_TIDE_ARCHIVE") == "1")
                    SaveAuditWorldArchive(check, Path.Combine(Main.SavePath, "XianXia", "TideWorld"), "MidnightTide");
                byte[][] packets = [Capture(0), Capture(1)];
                for (int peer = 0; peer < packets.Length; peer++)
                {
                    Main.dayTime = !day;
                    Main.time = 500;
                    system.LoadWorldData(new TagCompound());
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(peer == 0
                        ? GameCulture.CultureName.English : GameCulture.CultureName.Chinese));
                    Receive(packets[peer], peer);
                    check(Main.dayTime == day && Main.time == clock && SpiritTideSystem.Active == !day
                        && SpiritTideSystem.Wave == wave && SpiritTideSystem.Kills == kills,
                        $"native world packet synchronizes the clock and Spirit Tide progress together for receiver {peer}, wave {wave}");
                    string countdown = Language.GetTextValue(clockKey, hours, minutes);
                    check(day ? system.HudText() == null && !SpiritTideSystem.GetGuidance().Contains(countdown, StringComparison.Ordinal)
                        : system.HudText() == SpiritTideSystem.ProgressText() + "\n" + countdown
                            && SpiritTideSystem.GetGuidance().Contains(countdown, StringComparison.Ordinal),
                        $"native receiver {peer} displays or clears the Spirit Tide countdown from the synchronized clock, wave {wave}");
                    var viewer = new Player { active = true, statLife = 100, ZoneOverworldHeight = peer == 1, townNPCs = 1 };
                    string hint = Language.GetTextValue(peer == 0 ? "Mods.XianXia.SpiritTide.MoveToSurface" : "Mods.XianXia.SpiritTide.LeaveTown");
                    string expectedHud = SpiritTideSystem.CanProgress ? system.HudText() + "\n" + hint : system.HudText();
                    check(system.HudText(viewer) == expectedHud,
                        $"native receiver {peer} derives personal location guidance from its own viewer after the world packet, wave {wave}");
                }
            }
        }
        finally
        {
            try
            {
                if (baseline != null)
                    Receive(baseline, 0);
            }
            finally
            {
                foreach (var (field, target, value) in savedFields)
                    field.SetValue(target, value);
                clients.CopyTo(Netplay.Clients, 0);
                Netplay.Connection = connection;
                Main.netMode = mode;
                Main.myPlayer = local;
                Main.dayTime = dayBefore;
                Main.time = timeBefore;
                LanguageManager.Instance.SetLanguage(cultureBefore);
            }
        }
    }

    private static void AuditReloadedSpiritTideWorld(Action<bool, string> check)
    {
        var system = ModContent.GetInstance<SpiritTideSystem>();
        if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_TIDE_PENDING") == "1")
        {
            AuditReloadedSpiritTideReward(system, check);
            return;
        }
        if (Environment.GetEnvironmentVariable("XIANXIA_AUDIT_EXPECT_TIDE_SETTLED") == "1")
        {
            AuditReloadedSettledSpiritTideReward(system, check);
            return;
        }
        check(!Main.dayTime && Main.time == Main.nightLength / 2,
            $"fresh server restores the Spirit Tide world clock at midpoint, day={Main.dayTime}, time={Main.time}");
        check(SpiritTideSystem.Active && SpiritTideSystem.Wave == 2 && SpiritTideSystem.Kills == 5,
            "fresh server restores the active second wave and its five kills");
        string clock = Language.GetTextValue("Mods.XianXia.SpiritTide.TimeUntilDawn", 4, 30);
        check(system.HudText() == SpiritTideSystem.ProgressText() + "\n" + clock
            && SpiritTideSystem.GetGuidance().Contains(clock, StringComparison.Ordinal),
            "fresh server HUD and ledger derive remaining time from the restored clock");
        Main.dayTime = true;
        Main.time = 0;
        system.PostUpdateWorld();
        check(!SpiritTideSystem.Active && SpiritTideSystem.Wave == 0 && SpiritTideSystem.Kills == 0 && system.HudText() == null,
            "first dawn update after reload clears the unfinished event and countdown");
    }

    private static void AuditReloadedSpiritTideReward(SpiritTideSystem system, Action<bool, string> check)
    {
        var saved = new TagCompound();
        system.SaveWorldData(saved);
        int x = saved.GetInt("spiritTideRewardX"), y = saved.GetInt("spiritTideRewardY");
        string pending = Language.GetTextValue("Mods.XianXia.SpiritTide.RewardPendingHud");
        check(Main.dayTime && !SpiritTideSystem.Active && saved.GetBool("spiritTideRewardPending")
            && x > 0 && y >= 0 && system.HudText() == pending,
            "fresh server restores the unpaid Spirit Tide reward and pending HUD in daytime");

        var existing = Main.item.Where(item => item.active).ToHashSet();
        system.PostUpdateWorld();
        check(system.HudText() == pending && Main.item.Where(item => item.active).ToHashSet().SetEquals(existing),
            "reloaded Spirit Tide reward waits while no living player is present");

        Main.player[0] = new Player { whoAmI = 0, active = true, statLife = 100 };
        system.PostUpdateWorld();
        Item[] drops = Main.item.Where(item => item.active && !existing.Contains(item)).ToArray();
        var expected = new[]
        {
            (ModContent.ItemType<Content.Items.Accessories.SpiritTidePearl>(), 1),
            (ModContent.ItemType<Content.Items.Materials.LowGradeSpiritStone>(), 20),
            (ModContent.ItemType<Content.Items.HandGenerated.SpiritHerbSeeds>(), 5),
            (ModContent.ItemType<Content.Items.Materials.QiRecoveryPill>(), 2),
        };
        check(drops.Length == expected.Length && expected.All(reward => drops.Any(item => item.type == reward.Item1 && item.stack == reward.Item2))
            && drops.All(item => Math.Abs(item.position.X - x) <= 32 && Math.Abs(item.position.Y - y) <= 32),
            "reloaded Spirit Tide pays all four reward stacks near the saved position");
        var delivered = new TagCompound();
        system.SaveWorldData(delivered);
        system.PostUpdateWorld();
        check(!delivered.GetBool("spiritTideRewardPending") && system.HudText() == null
            && Main.item.Where(item => item.active && !existing.Contains(item)).SequenceEqual(drops),
            "reloaded payout clears its persisted marker and cannot be repeated on the next update");

        Player collector = Main.player[0];
        int mode = Main.netMode, local = Main.myPlayer;
        bool previousItemText = Main.showItemText;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.showItemText = false;
            collector.position = drops[0].position;
            int[] slots = drops.Select(drop => Array.IndexOf(Main.item, drop)).ToArray();
            foreach (int slot in slots)
            {
                Item drop = Main.item[slot];
                drop.position = collector.position;
                drop.velocity = Microsoft.Xna.Framework.Vector2.Zero;
                drop.noGrabDelay = 0;
                drop.FindOwner(slot);
            }
            var grabItems = typeof(Player).GetMethod("GrabItems", BindingFlags.Instance | BindingFlags.NonPublic)!;
            grabItems.Invoke(collector, new object[] { 0 });
            check(slots.All(slot => !Main.item[slot].active) && HasRewards(collector),
                "native pickup collects the four reloaded Spirit Tide rewards from the ground");

            var reloaded = ReloadEarnedCultivationFiles(check, collector.GetModPlayer<Common.Players.XianXiaPlayer>(), "TideCollector");
            check(HasRewards(reloaded), "native collector character files retain all four reloaded Spirit Tide rewards");
        }
        finally
        {
            Main.netMode = mode;
            Main.myPlayer = local;
            Main.showItemText = previousItemText;
        }
        SaveAuditWorldArchive(check, Path.Combine(Main.SavePath, "XianXia", "TideWorld"), "SettledTide");

        bool HasRewards(Player player) => expected.All(reward =>
            player.inventory.Where(item => item.type == reward.Item1).Sum(item => item.stack) == reward.Item2);
    }

    private static void AuditReloadedSettledSpiritTideReward(SpiritTideSystem system, Action<bool, string> check)
    {
        var state = new TagCompound();
        system.SaveWorldData(state);
        check(Main.dayTime && !SpiritTideSystem.Active && !state.GetBool("spiritTideRewardPending") && system.HudText() == null,
            "second server restart restores the settled world with no pending reward");
        Main.player[0] = new Player { whoAmI = 0, active = true, statLife = 100 };
        var existing = Main.item.Where(item => item.active).ToHashSet();
        for (int tick = 0; tick <= SpiritTideSystem.RewardRetryTicks; tick++)
            system.PostUpdateWorld();
        check(Main.item.Where(item => item.active).ToHashSet().SetEquals(existing),
            "settled Spirit Tide archive does not issue another payout when a living player returns");
    }
}
