using System.Text;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.NPCs.Town;
using Game = Terraria.Main;

int assertions = 0;
void Check(bool condition, string description)
{
    assertions++;
    if (!condition) throw new Exception(description);
}

var world = new DownedBossSystem();
Game.netMode = NetmodeID.Server;
world.ClearWorld();
DownedBossSystem.MarkDowned("spirit_vein_wyrm");
DownedBossSystem.MarkDowned("spirit_vein_wyrm");
Check(DownedBossSystem.SectReputation == 5 && Terraria.NetMessage.Broadcasts == 1,
    "Repeated kills must not grant reputation or broadcast unchanged state.");
Check(!DownedBossSystem.TryClaimCommission("herb_sect_apprentice_garden", 999), "Reject mismatched reward value.");
Check(!DownedBossSystem.TryClaimCommission("unknown", 8), "Reject unknown commission.");
Check(DownedBossSystem.TryClaimCommission("herb_sect_apprentice_garden", 8), "Allow first authoritative claim.");
Check(!DownedBossSystem.TryClaimCommission("herb_sect_apprentice_garden", 8), "Reject repeated claim.");
Check(DownedBossSystem.SectReputation == 13 && Terraria.NetMessage.Broadcasts == 2, "Claim updates reputation and broadcasts once.");
Game.netMode = NetmodeID.MultiplayerClient;
DownedBossSystem.MarkDowned("garden_warden");
Check(!DownedBossSystem.TryClaimCommission("wandering_artificer_furnace", 8), "Client cannot claim authoritative rewards.");
Check(DownedBossSystem.SectReputation == 13, "Client cannot mutate world progress.");

// Wire-format coverage: every boss subset and every commission subset, with all routes.
int[] bossReputation = {18,10,36,24,10,24,36,60,80,5,18,12}; // Ordinal wire order.
int[] commissionReputation = {16,24,8,12,8,12,16,18,24,30};
int Expected(ushort mask, int[] values) => values.Select((value, bit) => (mask & (1 << bit)) != 0 ? value : 0).Sum();
byte[] Snapshot(ushort bosses, ushort commissions, byte route)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(bosses); writer.Write(commissions); writer.Write(route);
    return stream.ToArray();
}
void RoundTrip(ushort bosses, ushort commissions, byte route)
{
    byte[] bytes = Snapshot(bosses, commissions, route);
    using var reader = new BinaryReader(new MemoryStream(bytes));
    world.NetReceive(reader);
    Check(DownedBossSystem.CommissionProgress == (System.Numerics.BitOperations.PopCount((uint)commissions), commissionReputation.Length),
        "Commission progress counts the registered claims in the synchronized world.");
    Check(DownedBossSystem.SectReputation == Expected(bosses, bossReputation) + Expected(commissions, commissionReputation), "Reputation must derive from received flags.");
    Check(DownedBossSystem.DownedSpiritVeinWyrm == ((bosses & (1 << 9)) != 0), "Legacy wyrm flag must follow snapshot.");
    using var output = new MemoryStream();
    using var writer = new BinaryWriter(output);
    world.NetSend(writer);
    Check(output.ToArray().SequenceEqual(bytes), "Snapshot must round-trip exactly, replacing stale flags.");
}
for (ushort mask = 0; mask < 4096; mask++) RoundTrip(mask, 0, (byte)(mask % 4));
for (ushort mask = 0; mask < 1024; mask++) RoundTrip(4095, mask, (byte)(mask % 4));
using (var reader = new BinaryReader(new MemoryStream(Snapshot(0, 0, 255)))) world.NetReceive(reader);
Check(DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None, "Invalid route must be sanitized.");

// Validate every legal realm/completed-mask combination and exact wire roundtrip.
for (byte stage = 0; stage <= 8; stage++)
{
    int validMask = stage < 3 ? 0 : ((1 << (stage + 1)) - 1) & ~7;
    for (ushort mask = 0; mask < 512; mask++)
    {
        var value = new CultivationSnapshot(0, stage, stage != 0, 0, 0, 0, 0, 0, 0, mask, 0, 0);
        Check(value.IsValid() == ((mask & ~validMask) == 0), "Completed mask must contain only reached trial stages.");
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        value.Write(writer); bytes.Position = 0;
        using var reader = new BinaryReader(bytes);
        Check(CultivationSnapshot.Read(reader) == value, "Full cultivation wire state must roundtrip exactly.");
    }
    if (stage >= 3)
    {
        var active = new CultivationSnapshot(0, stage, true, 100, 100, (byte)(stage - 1), stage,
            CultivationSnapshot.KindFor(stage), 10, 0, 480, 10800);
        Check(active.IsValid(), "Every realm has a valid active trial snapshot.");
        Check(!(active with { ClearedStages = (ushort)(1 << stage) }).IsValid(), "Completed trial cannot remain active.");
        Check(!(active with { Kind = 0 }).IsValid(), "Active trial cannot omit its kind.");
        Check(!(active with { Intensity = 0 }).IsValid(), "Active trial strength must match realm.");
        Check(!(active with { TrialStage = 0 }).IsValid(), "Active trial must match current realm.");
        Check(!(active with { Energy = 1000 }).IsValid(), "Energy cap derives from actual realm and completed trials.");
    }
}
var mod = new XianXia.XianXia();
void Packet(int sender, Action<BinaryWriter> write)
{
    using var stream = new MemoryStream();
    using (var writer = new BinaryWriter(stream, Encoding.UTF8, true)) write(writer);
    stream.Position = 0;
    using var reader = new BinaryReader(stream);
    mod.HandlePacket(reader, sender);
}
void State(int sender, byte player, int energy, int stage) => Packet(sender, writer =>
{ writer.Write((byte)0); writer.Write(player); writer.Write(energy); writer.Write(stage); writer.Write((ushort)0); writer.Write((uint)0); });
Game.netMode = NetmodeID.Server;
State(0, 1, 40, 1);
Check(Game.player[1].State.spiritualEnergy == 0 && ModPacket.Sent.Count == 0, "Spoofed player index must not mutate or relay.");
State(0, 0, -1, 1); State(0, 0, 1001, 1); State(0, 0, 40, 9);
Check(Game.player[0].State.spiritualEnergy == 0 && ModPacket.Sent.Count == 0, "Reject invalid ranges before mutation.");
for (int length = 0; length < 16; length++) Packet(0, writer => writer.Write(new byte[length]));
Check(Game.player[0].State.spiritualEnergy == 0 && ModPacket.Sent.Count == 0, "Truncated packets must be harmless.");
CultivationSnapshot initial = new(40, 1, true, 0, 0, 0, 0, 0, 0, 0, 0, 0);
void FullState(int sender, byte message, byte index, CultivationSnapshot state, long order = 1) => Packet(sender, writer =>
{ writer.Write(message); writer.Write(index); state.Write(writer); if (message == 4) writer.Write(order); });
State(0, 0, 40, 1);
Check(Game.player[0].State.spiritualEnergy == 0, "Runtime reports cannot initialize a realm.");
FullState(0, 3, 1, initial);
Check(!Game.player[1].State.NetworkInitialized, "Joining snapshot cannot target another player.");
FullState(0, 3, 0, initial with { Stage = 9 });
Check(!Game.player[0].State.NetworkInitialized, "Invalid initial realm is rejected.");
byte[] initialBytes;
using (var stream = new MemoryStream())
{
    using var writer = new BinaryWriter(stream);
    writer.Write((byte)3); writer.Write((byte)0); initial.Write(writer);
    initialBytes = stream.ToArray();
}
for (int length = 0; length < initialBytes.Length; length++)
{
    Packet(0, writer => writer.Write(initialBytes.AsSpan(0, length)));
    Check(!Game.player[0].State.NetworkInitialized, "Partial snapshot must not initialize or partially apply state.");
}
FullState(0, 3, 0, initial);
Check(Game.player[0].State.spiritualEnergy == 40 && ModPacket.Sent.Count == 1, "Initial snapshot is accepted and echoed to owner.");
FullState(0, 3, 0, initial with { Stage = 8 });
FullState(0, 4, 0, initial with { Stage = 8 });
State(0, 0, 40, 8);
Check(Game.player[0].State.cultivationStage == CultivationStage.QiAwakening, "Runtime reports, repeated imports and forged server snapshots cannot advance realm.");
State(0, 0, 41, 1);
Check(Game.player[0].State.spiritualEnergy == 40, "Energy is limited to actual realm maximum.");
State(0, 0, 20, 1);
Check(Game.player[0].State.spiritualEnergy == 40 && ModPacket.Sent.Count == 1, "Even legal-range owner balance reports are retired and cannot mutate resource state.");
Game.netMode = NetmodeID.MultiplayerClient;
FullState(256, 4, 0, initial with { Stage = 3, Timer = 100, TrialStage = 3, Intensity = 2, Kind = 1 });
Check(Game.player[0].State.Snapshot.Timer == 100, "Client receives complete canonical trial state.");
FullState(256, 4, 0, initial with { Energy = 31 }, 3);
foreach (long order in new long[] { 2, 3, 0, -1 })
{
    FullState(256, 4, 0, initial with { Energy = 1 }, order);
    Check(Game.player[0].State.spiritualEnergy == 31, "Stale, duplicate and invalid snapshots cannot roll back a newer state");
}
FullState(256, 4, 0, initial with { Energy = 999 }, 6);
Packet(256, w => { w.Write((byte)4); w.Write((byte)0); initial.Write(w); w.Write(4); });
Check(Game.player[0].State.spiritualEnergy == 31, "Truncated order and invalid state leave the recipient unchanged");
FullState(256, 4, 0, initial with { Energy = 32 }, 4);
FullState(256, 4, 1, initial with { Energy = 24 }, 1);
Check(Game.player[0].State.spiritualEnergy == 32 && Game.player[1].State.spiritualEnergy == 24,
    "Invalid messages do not advance order and each player receives an independent sequence");
Game.netMode = NetmodeID.Server;

// Actual inventory transaction code; only the Terraria item effect is stubbed.
var held = new Terraria.Item { type = 123, stack = 2, consumable = true,
    ModItem = new ModItem { Mod = mod, Name = "FoundationPill" } };
held.ModItem.Item = held;
Game.player[0].inventory[0] = held;
held.ModItem.Effect = p => p.State.spiritualEnergy--;
void Use(byte slot = 0, int type = 123) => Packet(0, w => { w.Write((byte)5); w.Write(slot); w.Write(type); });
Use(59); Use(0, 999);
Check(held.stack == 2 && held.ModItem.Uses == 0, "Wrong slot/type cannot execute or consume items.");
Game.player[0].ghost = true;
Use();
Check(held.stack == 2 && held.ModItem.Uses == 0 && Game.player[0].State.ProgressionItemCooldown == 0,
    "Ghost progression request neither executes nor consumes an item or cooldown");
Game.player[0].ghost = false;
held.ModItem.Allowed = false;
Use();
Check(held.stack == 2 && held.ModItem.Uses == 0, "Failed server eligibility never consumes item.");
Game.player[0].State.ProgressionItemCooldown = 0;
held.ModItem.Allowed = true;
Use(); Use();
Check(held.stack == 1 && held.ModItem.Uses == 1, "Accepted request executes/consumes once; immediate replay is rate limited.");
Game.player[0].State.ProgressionItemCooldown = 0;
int awardedEnergy = Game.player[0].State.spiritualEnergy;
State(0, 0, 1, 3);
Check(Game.player[0].State.spiritualEnergy == awardedEnergy, "Old energy reports cannot undo authoritative item rewards.");
held.ModItem.Effect = _ => { };
Use();
Check(held.stack == 1, "No-op item effect cannot consume progression materials.");
Game.player[0].State.ProgressionItemCooldown = 0;
held.ModItem.Name = "OtherItem";
Use();
Check(held.ModItem.Uses == 2, "Unregistered item cannot use progression transaction.");
// New recovery pill runs through the same production inventory transaction.
held.ModItem.Name = "QiRecoveryPill"; held.stack = 3; held.ModItem.Allowed = true;
Check(CultivationItemTransactions.IsProgressionItem(held) && PillQualitySystem.IsPill(held), "Recovery pill registered in authority and stored-quality paths");
Game.player[0].State.spiritualEnergy = 0; Game.player[0].State.ProgressionItemCooldown = 0;
held.ModItem.Effect = p => { p.State.RestoreSpiritualEnergy(40); p.AddBuff(2,1800); };
Use(); Check(held.stack == 2 && Game.player[0].State.spiritualEnergy == Math.Min(40, Game.player[0].State.maxSpiritualEnergy) && Game.player[0].buffTime[2] == 1800,"Recovery transaction applies effect and consumes one");
int recoveryUses=held.ModItem.Uses;Use();Check(held.stack==2&&held.ModItem.Uses==recoveryUses,"Immediate recovery replay does not consume twice");
Game.player[0].State.ProgressionItemCooldown=0;held.ModItem.Allowed=false;Use();Check(held.stack==2&&held.ModItem.Uses==recoveryUses,"Cooldown/full-energy eligibility rejection preserves inventory");
held.ModItem.Name="FoundationPill";held.ModItem.Allowed=true;held.ModItem.Effect=_=>{};Game.player[0].buffTime[2]=0;Game.player[0].State.ProgressionItemCooldown=0;
var consumption = new CultivationItemTransactions();
Game.netMode = NetmodeID.MultiplayerClient;
held.ModItem.Name = "FoundationPill";
Check(!consumption.ConsumeItem(held, Game.player[0]), "Client must not independently consume transaction materials.");
Game.netMode = NetmodeID.SinglePlayer;
Check(consumption.ConsumeItem(held, Game.player[0]), "Single player retains normal engine consumption.");
Game.netMode = NetmodeID.Server;

var town = new CultivationTownNPC();
Game.npc[0].ModNPC = town;
void Claim(short index, uint request = 1) => Packet(0, writer => { writer.Write((byte)1); writer.Write(index); writer.Write(request); });
Claim(-1); Claim(4); Claim(0);
Check(town.Claims == 0, "Reject invalid index or absent conversation.");
Game.player[0].talkNPC = 0;
Game.player[0].Center = new() { X = 601 };
Claim(0);
Game.player[0].Center = new(); Game.player[0].dead = true;
Claim(0);
Check(town.Claims == 0, "Reject distant or dead players.");
Game.player[0].dead = false;
Game.player[0].ghost = true;
int beforeGhostClaim = ModPacket.Sent.Count;
Claim(0);
Check(town.Claims == 0 && ModPacket.Sent.Count == beforeGhostClaim, "Ghost claims cannot consume the sequence or send rewards");
Game.player[0].ghost = false;
Claim(0);
Check(town.Claims == 1 && ModPacket.Sent.Last().Recipient == 0, "Valid commission runs on server and responds only to requester.");
int commissionReplies = ModPacket.Sent.Count;
Claim(0); Claim(0, 0);
Check(town.Claims == 1 && ModPacket.Sent.Count == commissionReplies,
    "The server ignores a duplicate or zero-ID commission request without issuing a second reply.");
Claim(0, 2); Claim(0);
Check(town.Claims == 2 && ModPacket.Sent.Count == commissionReplies + 1,
    "A new commission click proceeds and an older request stays consumed.");
foreach (int size in Enumerable.Range(0, 33))
{
    byte[] credential = new byte[size];
    if (size is > 0 and < 32) credential[0] = 1;
    Packet(0, writer => { writer.Write((byte)18); writer.Write((short)0); writer.Write(3u); writer.Write(credential); });
    Check(town.Claims == 2 && ModPacket.Sent.Count == commissionReplies + 1,
        "Incomplete or zero recovery credential cannot claim rewards or consume a request ID.");
}
foreach (int target in new[] { -1, 0, 2, 129, 255 })
{
    Packet(0, writer => {
        writer.Write(CommissionRequests.BoundClaim); writer.Write((short)0); writer.Write(3u);
        writer.Write(Enumerable.Repeat((byte)1, 32).ToArray());
        if (target >= 0) writer.Write((byte)target);
    });
    Check(town.Claims == 2 && ModPacket.Sent.Count == commissionReplies + 1,
        "Missing, mismatched or premature commission target cannot claim or consume the sequence.");
}
foreach (int target in new[] { -1, 0, 2, 129, 255 })
{
    Packet(0, writer => {
        writer.Write(CommissionRequests.BoundPreview); writer.Write((short)0); writer.Write(3u);
        writer.Write(Enumerable.Repeat((byte)1, 32).ToArray());
        if (target >= 0) writer.Write((byte)target);
    });
    Check(town.Claims == 2 && ModPacket.Sent.Count == commissionReplies + 1,
        "Truncated, foreign or stage-tagged previews cannot execute a claim or issue a receipt.");
}
Check(CommissionRequests.TryAcceptOnServer(Game.player[0], 3), "Malformed recovery requests leave their sequence available.");
var wraparound = new Terraria.Player();
Check(CommissionRequests.TryAcceptOnServer(wraparound, uint.MaxValue)
    && CommissionRequests.TryAcceptOnServer(wraparound, 1)
    && !CommissionRequests.TryAcceptOnServer(wraparound, uint.MaxValue),
    "Commission IDs remain ordered around wraparound and independent between players.");
Game.netMode = NetmodeID.MultiplayerClient;
Claim(0);
Check(town.Claims == 2, "Client cannot execute server request locally.");
Game.netMode = NetmodeID.Server;
var sessions = new CultivationNetworkingSystem();
Game.player[0].active = false;
Game.player[0].State.NetworkWasActive = false;
sessions.PostUpdatePlayers();
Check(Game.player[0].State.NetworkInitialized, "Pre-active joining handshake must not discard its imported snapshot.");
Game.player[0].active = true;
sessions.PostUpdatePlayers();
Game.player[0].active = false;
sessions.PostUpdatePlayers();
Check(!Game.player[0].State.NetworkInitialized, "Disconnect releases the one-time import guard for the next character in that slot.");
var releasePacket = ModPacket.Sent.Last();
Check(releasePacket.Recipient == -1 && releasePacket.Excluded == 0 && releasePacket.Data[0] == 4,
    "Disconnect broadcasts a snapshot barrier only to remaining peers");
using (var releaseReader = new BinaryReader(new MemoryStream(releasePacket.Data)))
{
    releaseReader.ReadByte();
    Check(releaseReader.ReadByte() == 0 && CultivationSnapshot.Read(releaseReader) == default
        && releaseReader.ReadInt64() > 0, "Released slot has an empty snapshot and a fresh order");
}
int releaseCount = ModPacket.Sent.Count;
sessions.PostUpdatePlayers();
Check(ModPacket.Sent.Count == releaseCount, "Inactive slots do not rebroadcast snapshot barriers");
Game.player[0].active = true;
FullState(0, 3, 0, initial);
Check(Game.player[0].State.NetworkInitialized && Game.player[0].State.cultivationStage == CultivationStage.QiAwakening,
    "A reconnect can import its saved character after the previous active session ended.");
Claim(0);
Check(town.Claims == 3, "The same player object can use a restarted commission sequence after disconnect.");
// Actual boss transaction + base item code, with Terraria NPC creation stubbed.
foreach (var npc in Game.npc) npc.active = false;
var boss = new TestBossSummon { Mod = mod, Name = "TestSummon" };
var summonItem = new Terraria.Item { ModItem = boss, type = 456, stack = 3, consumable = true, useTime = 45 };
boss.Item = summonItem;
Game.player[0].inventory[0] = summonItem;
Game.player[0].State.BossSummonCooldown = 0;
Game.player[1].State.NetworkInitialized = true;
var otherBoss = new TestBossSummon { Mod = mod, Name = "TestSummon" };
var otherItem = new Terraria.Item { ModItem = otherBoss, type = 456, stack = 3, consumable = true };
otherBoss.Item = otherItem;
Game.player[1].inventory[0] = otherItem;
void Summon(int sender = 0, byte slot = 0, int type = 456) => Packet(sender, w =>
{ w.Write((byte)6); w.Write(slot); w.Write(type); });
byte[] requestBytes;
using (var bytes = new MemoryStream())
{
    using var writer = new BinaryWriter(bytes);
    writer.Write((byte)6); writer.Write((byte)0); writer.Write(456);
    requestBytes = bytes.ToArray();
}
for (int length = 0; length < requestBytes.Length; length++)
{
    Packet(0, writer => writer.Write(requestBytes.AsSpan(0, length)));
    Check(Terraria.NPC.SpawnCalls == 0 && summonItem.stack == 3, "Truncated summon requests never spawn or consume.");
}
Packet(0, writer => { writer.Write((byte)7); writer.Write("forged feedback"); });
Check(Game.Chat.Count == 0, "Server ignores client-forged feedback packets.");
Summon(0, 59); Summon(0, 0, 999); Summon(-1); Summon(4);
Check(Terraria.NPC.SpawnCalls == 0 && summonItem.stack == 3, "Invalid summon ownership, slot and item type cannot generate bosses or consume material.");
Game.player[0].dead = true; Summon(); Game.player[0].dead = false;
Game.player[0].ghost = true;
Summon();
Check(!BossSummonTransactions.TrySummon(Game.player[0], boss) && Terraria.NPC.SpawnCalls == 0
    && summonItem.stack == 3 && Game.player[0].State.BossSummonCooldown == 0, "Delayed ghost request cannot spawn, charge or throttle");
Game.player[0].ghost = false;
Game.player[0].active = false; Summon(); Game.player[0].active = true;
Check(Terraria.NPC.SpawnCalls == 0, "Dead or inactive summoners are rejected.");
boss.Allowed = false; Summon();
Check(summonItem.stack == 3 && Terraria.NPC.SpawnCalls == 0 && ModPacket.Sent.Last().Data[0] == 7,
    "Server eligibility failure preserves inventory and sends localized feedback.");
Game.player[0].State.BossSummonCooldown = 0;
boss.Allowed = true;
Summon(); Summon(); Summon(1);
Check(Terraria.NPC.SpawnCalls == 1 && Game.npc.Count(n => n.active && n.type == 100) == 1,
    "Repeated requests and two competing players produce only one boss.");
Check(summonItem.stack == 2 && otherItem.stack == 3, "Only the successful summoner spends one material.");
Check(BossSummonTransactions.PreviewEligibilityFailure(Game.player[0], boss)?.ToString()
    == "Mods.XianXia.Progression.BossAlreadyPresent", "The summon preview identifies the active encounter.");
int calls = Terraria.NPC.SpawnCalls;
boss.UseItem(Game.player[0]);
Check(Terraria.NPC.SpawnCalls == calls, "Replicated server item-use hook cannot bypass the transaction.");
Check(!boss.ConsumeItem(Game.player[0]), "Server replicated hook never consumes a second material.");
foreach (var npc in Game.npc) npc.active = true;
Game.npc[0].type = 0;
Check(BossSummonTransactions.PreviewEligibilityFailure(Game.player[0], boss)?.ToString()
    == "Mods.XianXia.Progression.BossSummonCapacity", "The summon preview identifies exhausted NPC capacity.");
Game.player[0].State.BossSummonCooldown = 0;
Summon();
Check(summonItem.stack == 2 && !Terraria.NPC.AnyNPCs(100) && Terraria.NPC.SpawnCalls == calls,
    "NPC capacity exhaustion does not consume material or invoke spawning.");
using (var reader = new BinaryReader(new MemoryStream(ModPacket.Sent.Last().Data)))
{
    Check(reader.ReadByte() == 7 && Terraria.Localization.NetworkText.Deserialize(reader).ToString()
        == "Mods.XianXia.Progression.BossSummonCapacity", "NPC capacity exhaustion returns the specific reason.");
}
foreach (var npc in Game.npc) npc.active = false;
Check(BossSummonTransactions.PreviewEligibilityFailure(Game.player[0], boss) == null,
    "The active encounter warning clears after the boss is gone.");
Game.player[0].State.BossSummonCooldown = 0;
summonItem.stack = 0; Summon();
Check(Terraria.NPC.SpawnCalls == calls, "Empty summon stack is rejected without invoking spawning.");
summonItem.stack = 1;
// Standard cursor inventory slot is supported when it is the actual selected slot.
Game.player[0].selectedItem = 58; Game.player[0].inventory[58] = summonItem;
Summon(0, 58);
Check(summonItem.stack == 0 && summonItem.type == 0 && Terraria.NPC.AnyNPCs(100),
    "Successful cursor-slot transaction consumes the last item and turns it to air.");
Game.player[0].selectedItem = 0;
summonItem.type = 456; summonItem.stack = 1;
Game.netMode = NetmodeID.MultiplayerClient;
foreach (var npc in Game.npc) npc.active = false;
calls = Terraria.NPC.SpawnCalls;
int beforeRemote = ModPacket.Sent.Count;
Game.player[0].ghost = true;
Check(boss.UseItem(Game.player[0]) == false && !boss.ConsumeItem(Game.player[0]) && ModPacket.Sent.Count == beforeRemote,
    "Ghost animation emits no summon request");
Game.player[0].ghost = false;
boss.UseItem(Game.player[1]);
Check(ModPacket.Sent.Count == beforeRemote, "Remote clients cannot emit a summon request for another player's animation.");
boss.UseItem(Game.player[0]);
Check(Terraria.NPC.SpawnCalls == calls && ModPacket.Sent.Last().Data[0] == 6 && !boss.ConsumeItem(Game.player[0]),
    "Client requests summoning and never independently generates or consumes.");
Game.netMode = NetmodeID.SinglePlayer;
Game.myPlayer = 0;
int beforeLocalSummonChat = Game.Chat.Count;
Check(boss.UseItem(Game.player[0]) == true && boss.ConsumeItem(Game.player[0]) && !boss.ConsumeItem(Game.player[0]),
    "Single-player success generates once and permits exactly one engine consumption.");
Check(Game.Chat.Count == beforeLocalSummonChat, "Successful single-player summoning does not show a refusal.");
Check(boss.UseItem(Game.player[0]) == false && !boss.ConsumeItem(Game.player[0]),
    "Single-player existing boss failure does not permit consumption.");
Check(Game.Chat.Count == beforeLocalSummonChat + 1 && Game.Chat.Last() == "Mods.XianXia.Progression.BossAlreadyPresent",
    "Single-player duplicate rejection explains that the boss is already present.");
foreach (var npc in Game.npc) npc.active = true;
Game.npc[0].type = 0;
int beforeLocalCapacityPackets = ModPacket.Sent.Count;
Check(boss.UseItem(Game.player[0]) == false && !boss.ConsumeItem(Game.player[0]),
    "Single-player capacity failure does not permit consumption.");
Check(Game.Chat.Count == beforeLocalSummonChat + 2
    && Game.Chat.Last() == "Mods.XianXia.Progression.BossSummonCapacity"
    && ModPacket.Sent.Count == beforeLocalCapacityPackets,
    "Single-player full capacity produces one local hint without sending a packet.");
foreach (var npc in Game.npc) npc.active = false;
Terraria.NPC.AllowSpawn = false;
Check(boss.UseItem(Game.player[0]) == false && !boss.ConsumeItem(Game.player[0])
    && Game.Chat.Count == beforeLocalSummonChat + 3
    && Game.Chat.Last() == "Mods.XianXia.Progression.BossSummonSpawnFailed"
    && ModPacket.Sent.Count == beforeLocalCapacityPackets,
    "An engine spawn failure with free slots preserves the item and gives a distinct local hint.");
Game.netMode = NetmodeID.Server;
Game.player[0].State.BossSummonCooldown = 0;
Summon();
using (var reader = new BinaryReader(new MemoryStream(ModPacket.Sent.Last().Data)))
{
    Check(summonItem.stack == 1 && reader.ReadByte() == 7
        && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == "Mods.XianXia.Progression.BossSummonSpawnFailed",
        "Server engine spawn failure preserves the item and returns the same distinct reason.");
}
Terraria.NPC.AllowSpawn = true;

// Actual shared world/site/night rules, using the engine boundary's biome flags.
Game.netMode = NetmodeID.Server;
Game.myPlayer = 255;
boss.RulesBossId = "old_heaven_dao_core";
void CheckCoreRejection(string reason)
{
    Game.player[0].State.BossSummonCooldown = 0;
    int before = Terraria.NPC.SpawnCalls;
    int beforePackets = ModPacket.Sent.Count;
    Summon();
    var replies = ModPacket.Sent.Skip(beforePackets).Where(packet => packet.Data[0] == 7).ToArray();
    Check(replies.Length == 1 && replies[0].Recipient == 0, "The server sends one summon refusal only to its requester.");
    byte[] payload = replies.Single().Data;
    string expected = "Mods.XianXia.Progression." + reason;
    using var reader = new BinaryReader(new MemoryStream(payload));
    Check(reader.ReadByte() == 7 && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == expected
        && Terraria.NPC.SpawnCalls == before && summonItem.stack == 1 && Game.player[0].State.SummonFailureSink == null,
        "The authoritative request reports " + reason + " without spawning, spending or retaining the feedback callback.");
    int beforeChat = Game.Chat.Count;
    try
    {
        Game.netMode = NetmodeID.MultiplayerClient;
        int localPlayer = Game.myPlayer;
        Game.myPlayer = 0;
        try
        {
            int packetCount = ModPacket.Sent.Count;
            var preview = new List<TooltipLine>();
            boss.ModifyTooltips(preview);
            Check(preview.Count == 1 && preview[0].Text == expected && Game.Chat.Count == beforeChat
                && ModPacket.Sent.Count == packetCount && Terraria.NPC.SpawnCalls == before
                && summonItem.stack == 1 && Game.player[0].State.SummonFailureSink == null,
                "Hover previews the same failure without chat, network messages, a spawn or consumption.");
        }
        finally
        {
            Game.myPlayer = localPlayer;
        }
        Packet(1, writer => writer.Write(payload));
        Check(Game.Chat.Count == beforeChat, "The client ignores a summon refusal from a non-server sender.");
        Packet(256, writer => writer.Write(payload));
        Check(Game.Chat.Count == beforeChat + 1 && Game.Chat.Last() == expected && summonItem.stack == 1,
            "The requester displays the authoritative summon refusal without changing inventory.");
    }
    finally
    {
        Game.netMode = NetmodeID.Server;
        Game.Chat.RemoveRange(beforeChat, Game.Chat.Count - beforeChat);
    }
}
Game.hardMode = false;
Check(!BossSummonRules.CanUseGeneratedBossSummon(Game.player[0], "old_heaven_dao_core"), "Core summoning requires hardmode.");
CheckCoreRejection("BreakthroughRequiresHardmode");
Game.hardMode = true;
Terraria.NPC.downedPlantBoss = Terraria.NPC.downedGolemBoss = true;
Check(!BossSummonRules.CanUseGeneratedBossSummon(Game.player[0], "old_heaven_dao_core"), "Core summoning requires Moon Lord.");
Terraria.NPC.downedMoonlord = true;
Check(!BossSummonRules.CanUseGeneratedBossSummon(Game.player[0], "old_heaven_dao_core"), "Core summoning requires its actual server biome.");
CheckCoreRejection("BossSummonSiteRequired");
Game.player[0].Biomes.Add(typeof(XianXia.Content.Biomes.MoonboneAbyssBiome));
Game.dayTime = true;
Check(!BossSummonRules.CanUseGeneratedBossSummon(Game.player[0], "old_heaven_dao_core"), "Core summoning requires night.");
CheckCoreRejection("BossSummonNightRequired");
Game.dayTime = false;
Check(BossSummonRules.CanUseGeneratedBossSummon(Game.player[0], "old_heaven_dao_core"), "Correct server world/site/night conditions allow core summoning.");
var siteActor = Game.player[0];
int previousScans = siteActor.SummonBiomeScan.InvalidationCount;
siteActor.ScannedBiomeActive = false;
Check(!BossSummonRules.CanUseGeneratedBossSummon(siteActor, "old_heaven_dao_core"), "Server rejects a removed summon site despite cached active biome flags.");
siteActor.Biomes.Clear();
siteActor.ScannedBiomeActive = true;
Check(BossSummonRules.CanUseGeneratedBossSummon(siteActor, "old_heaven_dao_core")
    && siteActor.SummonBiomeScan.InvalidationCount == previousScans + 2, "Server refreshes and accepts a rebuilt site despite stale inactive biome flags.");
siteActor.ScannedBiomeActive = null;
siteActor.Biomes.Add(typeof(XianXia.Content.Biomes.MoonboneAbyssBiome));
Game.netMode = NetmodeID.MultiplayerClient;
Game.myPlayer = 0;
siteActor.ScannedBiomeActive = false;
Check(!BossSummonRules.CanUseGeneratedBossSummon(siteActor, "old_heaven_dao_core"),
    "The local summon gate rejects a removed biome despite cached active flags.");
siteActor.Biomes.Clear();
siteActor.ScannedBiomeActive = true;
Check(BossSummonRules.CanUseGeneratedBossSummon(siteActor, "old_heaven_dao_core"),
    "The local summon gate accepts the current scene count before cached biome flags update.");
Game.myPlayer = 1;
Check(!BossSummonRules.CanUseGeneratedBossSummon(siteActor, "old_heaven_dao_core"),
    "A remote player does not inherit the local scene count.");
Game.myPlayer = 0;
siteActor.ScannedBiomeActive = null;
siteActor.Biomes.Add(typeof(XianXia.Content.Biomes.MoonboneAbyssBiome));
var readySummonPreview = new List<TooltipLine>();
boss.ModifyTooltips(readySummonPreview);
Check(readySummonPreview.Count == 0, "An eligible summon has no rejection tooltip.");
boss.RulesBossId = null;
// Actual weapon transaction and base shoot path; only engine hooks/spawning are stubbed.
Game.myPlayer = 0;
Game.netMode = NetmodeID.Server;
Game.player[0].State.WeaponShotCooldown = 0;
Game.player[0].State.spiritualEnergy = 20;
Game.player[0].State.arrayDeploymentCooldown = 0;
foreach (var proj in Game.projectile) proj.active = false;
Array.Clear(Game.player[0].ownedProjectileCounts);
var weapon = new TestWeapon { Mod = mod, Name = "TestWeapon" };
var weaponItem = new Terraria.Item { ModItem = weapon, type = 789, stack = 1, shoot = 2, damage = 20 };
weapon.Item = weaponItem;
Game.player[0].inventory[0] = weaponItem;
void Shot(byte slot = 0, int itemType = 789, float x = 100, float y = 0) => Packet(0, w =>
{ w.Write((byte)8); w.Write(slot); w.Write(itemType); w.Write(x); w.Write(y); });
Game.player[0].ghost = true;
int ghostCastPackets = ModPacket.Sent.Count;
Game.netMode = NetmodeID.MultiplayerClient;
weapon.Shoot(Game.player[0], null, new(), new(), 2, 20, 2);
ArtifactSkillTransactions.Request(Game.player[0], ArtifactSkill.SwordBurst);
Check(ModPacket.Sent.Count == ghostCastPackets, "Ghost cannot request ordinary or active casts");
Game.netMode = NetmodeID.Server;
Shot();
Check(Game.player[0].State.WeaponShotCooldown == 0 && Game.player[0].State.spiritualEnergy == 20
    && !Game.projectile.Any(p => p.active), "Delayed ghost cast cannot spend, spawn or start cooldown");
Game.netMode = NetmodeID.SinglePlayer;
Check(!WeaponShotTransactions.FirePrepared(Game.player[0], weapon, null, new(), new(), 2, 20, 2, false)
    && Game.player[0].State.spiritualEnergy == 20, "Prepared ghost cast is rejected before payment");
Game.player[0].ghost = false;
Game.netMode = NetmodeID.Server;
Shot(59); Shot(0, 999); Shot(0, 789, float.NaN); Shot(0, 789, float.PositiveInfinity);
Check(Game.projectile.All(p => !p.active) && Game.player[0].State.spiritualEnergy == 20,
    "Wrong slot/type and nonfinite aim cannot spend energy or spawn projectiles.");
Game.player[0].CCed = true; Shot(); Game.player[0].CCed = false;
Game.player[0].noItems = true; Shot(); Game.player[0].noItems = false;
Check(Game.projectile.All(p => !p.active) && Game.player[0].State.spiritualEnergy == 20,
    "Crowd-controlled or item-disabled players cannot submit firing requests.");
Shot(); Shot();
Check(Game.projectile.Count(p => p.active) == 1 && Game.player[0].State.spiritualEnergy == 16,
    "Accepted attack spends once; replay is rate limited across held weapons.");
Check(Game.projectile.Single(p => p.active).damage == 25 && Game.projectile.Single(p => p.active).type == 2,
    "Shot uses canonical weapon damage and projectile type, never client-supplied values.");
Check(!Game.player[0].State.ApplyingWeaponShot, "Server shoot-hook authorization is cleared after use.");
Game.player[0].State.WeaponShotCooldown = 0;
Game.player[0].State.spiritualEnergy = 3; Shot();
Check(Game.player[0].State.spiritualEnergy == 3 && Game.projectile.Count(p => p.active) == 1,
    "Insufficient energy cannot produce a projectile or partial spend.");
Game.player[0].State.WeaponShotCooldown = 0;
Game.player[0].State.spiritualEnergy = 20;
CombinedHooks.SuppressDefault = true; Shot();
Check(Game.player[0].State.spiritualEnergy == 20 && Game.projectile.Count(p => p.active) == 1,
    "A suppressed shot with no generated projectile refunds the resource transaction.");
CombinedHooks.SuppressDefault = false;
Game.player[0].State.WeaponShotCooldown = 0;
Terraria.Projectile.AllowSpawn = false; Shot();
Check(Game.player[0].State.spiritualEnergy == 20, "Spawn failure restores the pre-shot snapshot.");
Terraria.Projectile.AllowSpawn = true;
foreach (var proj in Game.projectile) proj.active = true;
Game.player[0].State.WeaponShotCooldown = 0; Shot();
Check(Game.player[0].State.spiritualEnergy == 20, "Full projectile capacity does not spend energy.");
foreach (var proj in Game.projectile) proj.active = false;
Array.Clear(Game.player[0].ownedProjectileCounts);
Game.player[0].State.WeaponShotCooldown = 0;
void ArrayShot(uint? revision) => Packet(0, w =>
{
    w.Write((byte)24); w.Write((byte)0); w.Write(789); w.Write(100f); w.Write(0f);
    if (revision.HasValue) w.Write(revision.Value);
});
uint beforeArray = Game.player[0].State.ResourceRevision;
ArrayShot(beforeArray);
weapon.Array = true;
Shot(); ArrayShot(null); ArrayShot(beforeArray + 1);
Check(Game.player[0].State.WeaponShotCooldown == 0 && Game.player[0].State.spiritualEnergy == 20
    && !Game.projectile.Any(p => p.active), "Wrong request kind, truncated and future array revisions have no effect");
ArrayShot(beforeArray);
Check(Game.player[0].State.arrayDeploymentCooldown == 480 && Game.player[0].State.spiritualEnergy == 16,
    "Array deployment is charged and shares a server cooldown.");
Game.player[0].State.WeaponShotCooldown = 0; ArrayShot(Game.player[0].State.ResourceRevision);
Check(Game.projectile.Count(p => p.active) == 1 && Game.player[0].State.spiritualEnergy == 16,
    "Server array cooldown blocks a repeated deployment.");
Game.player[0].State.arrayDeploymentCooldown = 0;
Game.player[0].State.WeaponShotCooldown = 0; ArrayShot(Game.player[0].State.ResourceRevision);
Check(Game.projectile.Count(p => p.active) == 1 && Game.player[0].State.spiritualEnergy == 16,
    "Existing same-type array blocks a new deployment independently of cooldown.");
Game.netMode = NetmodeID.MultiplayerClient;
int packets = ModPacket.Sent.Count;
weapon.Shoot(Game.player[0], null, new(), new(), 999, 9999, 999);
Check(ModPacket.Sent.Count == packets + 1 && ModPacket.Sent.Last().Data[0] == 24
    && BitConverter.ToUInt32(ModPacket.Sent.Last().Data, 14) == beforeArray + 1 && Game.player[0].State.spiritualEnergy == 16,
    "Client shoot hook only sends an aim request; it neither spends nor creates projectiles.");
Game.netMode = NetmodeID.Server;
Check(!weapon.Shoot(Game.player[0], null, new(), new(), 2, 20, 2), "Replicated server Shoot cannot authorize a default projectile.");
foreach (var proj in Game.projectile) proj.active = false;
Array.Clear(Game.player[0].ownedProjectileCounts);
Game.player[0].State.WeaponShotCooldown = 0;
ArrayShot(beforeArray); Shot();
Check(Game.player[0].State.WeaponShotCooldown == 0 && Game.player[0].State.arrayDeploymentCooldown == 0
    && Game.player[0].State.ResourceRevision == beforeArray + 1 && Game.player[0].State.spiritualEnergy == 16
    && !Game.projectile.Any(p => p.active), "Expired field cannot be redeployed by a stale or legacy packet after cooldown");
ArrayShot(beforeArray + 1);
Check(Game.player[0].State.ResourceRevision == beforeArray + 2 && Game.player[0].State.spiritualEnergy == 12
    && Game.projectile.Count(p => p.active) == 1, "Fresh deployment remains available after rejected replays");
// Buff-only potion transactions and the actual authority-side legacy pill bonus.
Game.netMode = NetmodeID.Server;
Game.rand.Roll = 0.1f;
var recovery = new Terraria.Item { type = 321, stack = 2, consumable = true,
    ModItem = new ModItem { Mod = mod, Name = "SpringReturnPill" } };
recovery.ModItem.Item = recovery;
Game.player[0].inventory[0] = recovery;
recovery.GetGlobalItem<PillQualitySystem>().OnCreated(recovery, new Terraria.DataStructures.RecipeItemCreationContext());
Game.player[0].State.ProgressionItemCooldown = 0;
Game.player[0].State.spiritualEnergy = 10;
Array.Clear(Game.player[0].buffTime);
recovery.ModItem.Effect = p => p.buffTime[2] = 600;
Packet(0, w => { w.Write((byte)5); w.Write((byte)0); w.Write(321); });
Check(recovery.stack == 1 && Game.player[0].buffTime[2] == 600,
    "A buff-only recovery potion consumes exactly once, even when the pre-bonus resource snapshot is unchanged.");
Check(Game.player[0].State.spiritualEnergy == 24 && Game.player[0].buffTime[1] == 900,
    "Stored fine pill bonus is applied once on the server and included in canonical state.");
int bonusEnergy = Game.player[0].State.spiritualEnergy;
Game.netMode = NetmodeID.MultiplayerClient;
PillQualitySystem.ApplyUseBonus(recovery, Game.player[0]);
Check(Game.player[0].State.spiritualEnergy == bonusEnergy, "Client cannot independently roll and apply a quality resource bonus.");
Game.netMode = NetmodeID.Server;
recovery.ModItem.Name = "StarAbyssForbiddenTalisman";
PillQualitySystem.ApplyUseBonus(recovery, Game.player[0]);
Check(Game.player[0].State.spiritualEnergy == bonusEnergy, "Non-pill talismans do not receive a pill bonus.");
// Actual quality hooks: per-batch creation, save/network validation and stacking.
var pill = new Terraria.Item { type = 321, stack = 3, ModItem = new ModItem { Mod = mod, Name = "SpringReturnPill" } };
var quality = pill.GetGlobalItem<PillQualitySystem>();
Game.rand.Roll = 0.01f;
quality.OnCreated(pill, new Terraria.DataStructures.ItemCreationContext());
Check(quality.Quality == PillQuality.Standard && !quality.Crafted, "Non-recipe sources default to a standard pill without a random roll.");
quality.OnCreated(pill, new Terraria.DataStructures.RecipeItemCreationContext());
Check(quality.Quality == PillQuality.Spirit && quality.Crafted, "Recipe output rolls and stores one batch quality.");
Game.rand.Roll = 0.99f;
quality.OnCreated(pill, new Terraria.DataStructures.RecipeItemCreationContext());
Check(quality.Quality == PillQuality.Spirit, "Repeated creation notification cannot reroll an existing crafted batch.");
var savedQuality = new Terraria.ModLoader.IO.TagCompound();
quality.SaveData(pill, savedQuality);
var split = new Terraria.Item { type = 321, ModItem = new ModItem { Mod = mod, Name = "SpringReturnPill" } };
var splitQuality = split.GetGlobalItem<PillQualitySystem>();
splitQuality.SplitStack(split, pill, 1);
Check(splitQuality.Quality == PillQuality.Spirit && splitQuality.Crafted, "Splitting preserves quality and creation provenance.");
Check(quality.CanStack(pill, split) && quality.CanStackInWorld(pill, split), "Same-quality batches may merge in inventory and world.");
var standard = new Terraria.Item { type = 321, ModItem = new ModItem { Mod = mod, Name = "SpringReturnPill" } };
Check(!quality.CanStack(pill, standard) && !quality.CanStackInWorld(pill, standard), "Different quality batches cannot silently merge or overwrite quality.");
var loaded = new PillQualitySystem();
loaded.LoadData(pill, savedQuality);
Check(loaded.Quality == PillQuality.Spirit && loaded.Crafted, "Quality and batch provenance survive save/load.");
loaded.LoadData(pill, new Terraria.ModLoader.IO.TagCompound());
Check(loaded.Quality == PillQuality.Standard && !loaded.Crafted, "Legacy saves safely migrate to standard pills.");
loaded.LoadData(pill, new Terraria.ModLoader.IO.TagCompound { ["quality"] = 999 });
Check(loaded.Quality == PillQuality.Standard, "Invalid save quality never grants the highest grade.");
using (var stream = new MemoryStream())
{
    using var writer = new BinaryWriter(stream);
    quality.NetSend(pill, writer);
    stream.Position = 0;
    using var reader = new BinaryReader(stream);
    loaded.NetReceive(pill, reader);
    Check(loaded.Quality == PillQuality.Spirit && loaded.Crafted, "Item network state preserves quality and provenance.");
}
try { loaded.NetReceive(pill, new BinaryReader(new MemoryStream(new byte[] { 1 }))); }
catch (EndOfStreamException) { }
Check(loaded.Quality == PillQuality.Spirit && loaded.Crafted, "Truncated quality state cannot partially overwrite an item.");
loaded.NetReceive(pill, new BinaryReader(new MemoryStream(new byte[] { 255, 0 })));
Check(loaded.Quality == PillQuality.Standard && !loaded.Crafted, "Invalid network grade is normalized safely.");
Check(PillQualityRules.Scale(60, PillQuality.Coarse) == 45 && PillQualityRules.Scale(60, PillQuality.Fine) == 75
    && PillQualityRules.Scale(60, PillQuality.Spirit) == 90, "All grades have distinct, deterministic benefit strengths.");
Check(PillQualityRules.Roll(0.05f) == PillQuality.Fine && PillQualityRules.Roll(0.2f) == PillQuality.Standard
    && PillQualityRules.Roll(0.5f) == PillQuality.Coarse && PillQualityRules.Roll(float.NaN) == PillQuality.Standard,
    "Creation probability boundaries and invalid random values are well defined.");
var oldStandard = new Terraria.Item { ModItem = new ModItem { Mod = mod, Name = "SpringReturnPill" } };
var newStandard = new Terraria.Item { ModItem = new ModItem { Mod = mod, Name = "SpringReturnPill" } };
Game.rand.Roll = 0.3f;
newStandard.GetGlobalItem<PillQualitySystem>().OnCreated(newStandard, new Terraria.DataStructures.RecipeItemCreationContext());
oldStandard.GetGlobalItem<PillQualitySystem>().OnStack(oldStandard, newStandard, 1);
Check(oldStandard.GetGlobalItem<PillQualitySystem>().Crafted, "Merging standard-grade crafted and legacy stacks retains creation provenance.");
var tips = new List<TooltipLine>();
quality.ModifyTooltips(pill, tips);
Check(tips.Count == 2 && tips[0].OverrideColor.HasValue, "Tooltip exposes colored grade and fixed additive bonus.");
Game.netMode = NetmodeID.Server;
Game.player[0].State.spiritualEnergy = 0;
Game.rand.Roll = 0.99f;
PillQualitySystem.ApplyUseBonus(pill, Game.player[0]);
Check(Game.player[0].State.spiritualEnergy == 16 && quality.Quality == PillQuality.Spirit,
    "Using the pill applies its stored grade even when the current random result would be coarse.");
// The real inscription request parser, inventory transaction, metadata and effects.
foreach ((TestInscriptionTool tool, string help, string cost) in new[]
{
    (new TestInscriptionTool { Next = InscriptionKind.Greenwood }, "Inscriptions.ToolHelp", "Inscriptions.NeedleCost"),
    (new TestInscriptionTool(), "Inscriptions.ToolHelp", "Inscriptions.RemovalCost"),
    (new TestInscriptionTool { Refining = true }, "Inscriptions.ToolHelp", "Refinement.ToolCost"),
    (new TestInscriptionTool { Awakening = true }, "Inscriptions.ToolHelp", "Refinement.AwakeningCost"),
    (new TestInscriptionTool { Transforming = true }, "DaoArtifacts.ToolHelp", "DaoArtifacts.Cost")
})
{
    var stationTips = new List<TooltipLine>();
    tool.ModifyTooltips(stationTips);
    Check(stationTips.Count == 2 && stationTips[0].Text == "Mods.XianXia." + help
        && stationTips[1].Text == "Mods.XianXia." + cost, "Artificing tools display the applicable station and cost guidance");
}
Check(InscriptionRules.ConfirmLabel(false, "") == "ConfirmChooseTarget"
    && InscriptionRules.ConfirmLabel(false, "Mods.XianXia.Inscriptions.ChangedInventory") == "ConfirmChooseTarget"
    && InscriptionRules.ConfirmLabel(true, "") == "Confirm"
    && InscriptionRules.ConfirmLabel(true, "Mods.XianXia.Inscriptions.TransactionCoolingDown") == "ConfirmUnavailable",
    "Equipment confirmation labels separate missing or invalid targets, ready previews and blocked previews.");
void SetupInscription(InscriptionKind next = InscriptionKind.Greenwood, InscriptionKind current = InscriptionKind.None, int stones = 3)
{
    Game.netMode = NetmodeID.Server;
    Game.player[0] = new Terraria.Player { whoAmI = 0, Center = new Microsoft.Xna.Framework.Vector2(16,16) };
    Game.player[0].State.NetworkInitialized = true;
    var material = new TestInscriptionTool { Mod=mod, Next=next };
    var needle = new Terraria.Item { type=600,stack=2,damage=0,maxStack=99,ModItem=material };
    material.Item=needle; Game.player[0].inventory[0]=needle;
    var equipment = new Terraria.Item { type=601,stack=1,damage=20,prefix=300,ModItem=new ModItem {Mod=mod} };
    equipment.GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(current);
    Game.player[0].inventory[1]=equipment;
    Game.player[0].inventory[2]=new Terraria.Item {type=200,stack=stones};
    for(int x=0;x<Game.maxTilesX;x++) for(int y=0;y<Game.maxTilesY;y++) Game.tile[x,y].HasTile=false;
    Game.tile[0,0].HasTile=true;Game.tile[0,0].TileType=1;
}
InscriptionKind CurrentInscription() => XianXia.Common.Items.InscribedEquipment.GetKind(Game.player[0].inventory[1]);
byte[] InscriptionBytes(byte targetSlot=1,int targetType=601,int prefix=300,byte previous=0,byte toolSlot=0,int toolType=600)
{
    using var bytes=new MemoryStream();using var writer=new BinaryWriter(bytes);
    writer.Write((byte)9);writer.Write(toolSlot);writer.Write(toolType);writer.Write(targetSlot);
    writer.Write(targetType);writer.Write(prefix);writer.Write(previous);writer.Write((byte)0);writer.Write(false);return bytes.ToArray();
}
void Inscribe(byte previous=0,int sender=0,byte targetSlot=1,int targetType=601,int prefix=300,byte toolSlot=0,int toolType=600)
    => Packet(sender,w=>w.Write(InscriptionBytes(targetSlot,targetType,prefix,previous,toolSlot,toolType)));
SetupInscription();
byte[] inscriptionBytes=InscriptionBytes();
for(int size=0;size<inscriptionBytes.Length;size++) {
    Packet(0,w=>w.Write(inscriptionBytes.AsSpan(0,size)));
    Check(CurrentInscription()==InscriptionKind.None && Game.player[0].inventory[0].stack==2 && Game.player[0].inventory[2].stack==3,
        "Every truncated inscription request leaves metadata and both material stacks unchanged.");
}
Inscribe();
Check(CurrentInscription()==InscriptionKind.Greenwood && Game.player[0].inventory[0].stack==1 && Game.player[0].inventory[2].IsAir,
    "Successful inscription consumes exactly one needle and three stones.");
Check(Game.player[0].inventory[1].prefix==300 && Game.player[0].inventory[1].type==601,"Inscription preserves equipment and even a prefix above byte range.");
Inscribe();
Check(Game.player[0].inventory[0].stack==1,"Duplicate requests cannot consume materials during the shared cooldown.");
foreach(var kind in Enum.GetValues<InscriptionKind>().Where(k=>k!=InscriptionKind.None)) {
    SetupInscription(kind, InscriptionKind.None);Inscribe();
    Check(CurrentInscription()==kind,"Each of the five actual inscriptions can be applied.");
    SetupInscription(kind,kind);Inscribe((byte)kind);
    Check(Game.player[0].inventory[0].stack==2 && Game.player[0].inventory[2].stack==3,"Applying the same inscription does not spend materials.");
}
SetupInscription(InscriptionKind.Thunder,InscriptionKind.Greenwood);Inscribe(1);
Check(CurrentInscription()==InscriptionKind.Thunder,"Replacement overwrites the previous inscription.");
SetupInscription(InscriptionKind.None,InscriptionKind.Thunder,0);Inscribe(3);
Check(CurrentInscription()==InscriptionKind.None && Game.player[0].inventory[0].stack==1,"Removal costs one stone tool and no spirit stones.");
SetupInscription(InscriptionKind.None);Inscribe();
Check(Game.player[0].inventory[0].stack==2,"Clearing an uninscribed item costs nothing.");
SetupInscription(stones:2);Inscribe();
Check(CurrentInscription()==InscriptionKind.None && Game.player[0].inventory[0].stack==2,"Insufficient stones leave all materials and metadata unchanged.");
SetupInscription();Game.player[0].inventory[2].stack=1;Game.player[0].inventory[3]=new Terraria.Item {type=200,stack=2};Inscribe();
Check(CurrentInscription()==InscriptionKind.Greenwood && Game.player[0].inventory[2].IsAir && Game.player[0].inventory[3].IsAir,"Material consumption works across split stacks.");
SetupInscription();Game.tile[0,0].HasTile=false;Inscribe();
Check(CurrentInscription()==InscriptionKind.None && Game.player[0].inventory[0].stack==2,"Removing the nearby forge before confirmation aborts without consumption.");
foreach(Action invalidate in new Action[] {
    ()=>Game.player[0].dead=true, ()=>Game.player[0].active=false, ()=>Game.player[0].noItems=true,
    ()=>Game.player[0].CCed=true, ()=>Game.player[0].State.NetworkInitialized=false,
    ()=>Game.player[0].selectedItem=1, ()=>Game.player[0].inventory[1].consumable=true,
    ()=>Game.player[0].inventory[1].vanity=true, ()=>Game.player[0].inventory[1].ModItem.Mod=new Mod(),
    ()=>Game.player[0].inventory[1].maxStack=2, ()=>Game.player[0].inventory[1].stack=2
}) {
    SetupInscription();invalidate();Inscribe();
    Check(Game.player[0].inventory[0].stack==2 && Game.player[0].inventory[2].stack==3,"Invalid owner, state, or equipment never consumes materials.");
}
foreach(Action request in new Action[] {
    ()=>Inscribe(previous:1),()=>Inscribe(previous:255),()=>Inscribe(targetSlot:58),()=>Inscribe(targetSlot:0),
    ()=>Inscribe(targetType:999),()=>Inscribe(prefix:301),()=>Inscribe(toolSlot:1),()=>Inscribe(toolType:999),
    ()=>Inscribe(sender:1),()=>Inscribe(sender:-1)
}) {
    SetupInscription();request();
    Check(CurrentInscription()==InscriptionKind.None && Game.player[0].inventory[0].stack==2,"Stale, foreign, or invalid inscription requests cannot modify the target.");
}
SetupInscription();Game.netMode=NetmodeID.MultiplayerClient;Inscribe();
Check(CurrentInscription()==InscriptionKind.None && Game.player[0].inventory[0].stack==2,"A client cannot process its own authoritative inscription transaction.");
SetupInscription();Game.netMode=NetmodeID.SinglePlayer;
InscriptionTransactions.Request(Game.player[0],0,600,1,601,300,0);
Check(CurrentInscription()==InscriptionKind.Greenwood,"Single player uses the same checked transaction.");

var engraved=Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>();
var inscriptionSave=new Terraria.ModLoader.IO.TagCompound();engraved.SaveData(null,inscriptionSave);
var engravedCopy=new XianXia.Common.Items.InscribedEquipment();engravedCopy.LoadData(null,inscriptionSave);
Check(engravedCopy.Kind==InscriptionKind.Greenwood,"Equipment inscription saves and loads.");
using(var data=new MemoryStream()) {
 using(var writer=new BinaryWriter(data,Encoding.UTF8,true)) engraved.NetSend(null,writer);
 data.Position=0;using var reader=new BinaryReader(data);engravedCopy.NetReceive(null,reader);
 Check(engravedCopy.Kind==InscriptionKind.Greenwood,"Equipment inscription metadata round trips over item networking.");
}
engravedCopy.LoadData(null,new Terraria.ModLoader.IO.TagCompound { ["inscription"]=999 });
Check(engravedCopy.Kind==InscriptionKind.None,"Invalid saved inscription safely becomes uninscribed.");
engravedCopy.LoadData(null,new Terraria.ModLoader.IO.TagCompound());
Check(engravedCopy.Kind==InscriptionKind.None,"Legacy equipment safely remains uninscribed.");

SetupInscription(InscriptionKind.StarAbyss);Inscribe();
var passive=Game.player[0].GetModPlayer<InscriptionPlayer>();
Game.player[0].selectedItem=1;
passive.ResetEffects();passive.RegisterAccessory(InscriptionKind.Greenwood);passive.RegisterAccessory(InscriptionKind.Greenwood);
passive.RegisterAccessory(InscriptionKind.Furnace);passive.RegisterAccessory(InscriptionKind.Thunder);
passive.RegisterAccessory(InscriptionKind.BrokenHeaven);passive.PostUpdateEquips();passive.UpdateLifeRegen();
Check(Game.player[0].State.spiritualEnergyRegenBonus==1 && Game.player[0].lifeRegen==2,"Repeated identical accessory passives apply recovery once.");
Check(Game.player[0].armorPenetration==6 && Game.player[0].statDefense==3,"Furnace gives actual armor penetration and accessory defense.");
Check(Math.Abs(Game.player[0].moveSpeed-0.08f)<0.001f && Math.Abs(Game.player[0].attackSpeed-0.08f)<0.001f,"Thunder gives actual movement and attack speed.");
Check(Game.player[0].critChance==4 && Math.Abs(Game.player[0].State.spiritualEnergyCostMultiplier-1.15f)<0.001f,"Broken Heaven accessory gives crit and costs actual spiritual energy.");
Game.netMode=NetmodeID.MultiplayerClient;
for(int tick=0;tick<240;tick++) passive.PostUpdate();
Check(Game.player[0].State.spiritPressure==0,"Client cannot generate Star Abyss pollution.");
Game.netMode=NetmodeID.Server;
for(int tick=0;tick<60;tick++) passive.PostUpdate();
Game.player[0].selectedItem=0;passive.ResetEffects();passive.PostUpdateEquips();
for(int tick=0;tick<200;tick++) passive.PostUpdate();
Game.player[0].selectedItem=1;passive.ResetEffects();passive.PostUpdateEquips();
for(int tick=0;tick<60;tick++) passive.PostUpdate();
Check(Game.player[0].State.spiritPressure==4,"Cumulative Star Abyss use pays pressure even after switching equipment.");
Game.player[0].State.spiritPressure=99;
for(int tick=0;tick<120;tick++) passive.PostUpdate();
Check(Game.player[0].State.spiritPressure==100,"Star Abyss pollution respects the canonical pressure maximum.");
var modifier=new StatModifier();float weaponCrit=0;var kb=new StatModifier();
var effects=Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>();
effects.SetKind(InscriptionKind.Furnace);effects.ModifyWeaponDamage(Game.player[0].inventory[1],Game.player[0],ref modifier);effects.ModifyWeaponKnockback(Game.player[0].inventory[1],Game.player[0],ref kb);
Check(Math.Abs(modifier.Bonus-0.08f)<0.001f && Math.Abs(kb.Bonus-0.2f)<0.001f,"Furnace weapon modifies actual damage and knockback hooks.");
effects.SetKind(InscriptionKind.StarAbyss);modifier=new();effects.ModifyWeaponDamage(Game.player[0].inventory[1],Game.player[0],ref modifier);
Check(Math.Abs(modifier.Bonus-0.15f)<0.001f,"Star Abyss weapon modifies actual damage hook.");
effects.SetKind(InscriptionKind.BrokenHeaven);kb=new();effects.ModifyWeaponCrit(Game.player[0].inventory[1],Game.player[0],ref weaponCrit);effects.ModifyWeaponKnockback(Game.player[0].inventory[1],Game.player[0],ref kb);
Check(weaponCrit==8 && Math.Abs(kb.Bonus-0.3f)<0.001f,"Broken Heaven weapon modifies actual crit and knockback hooks.");
Check(InscriptionRules.Normalize(-1)==InscriptionKind.None && !InscriptionRules.CanChange(InscriptionKind.Greenwood,(InscriptionKind)255),"Invalid inscription choices cannot pass the policy.");
// Refinement reuses the same atomic material/target transaction.
void SetupRefinement(int level=0, int stones=6, string name="CloudpiercerFlyingSword")
{
 SetupInscription(InscriptionKind.None,InscriptionKind.Greenwood,stones);
 ((TestInscriptionTool)Game.player[0].inventory[0].ModItem).Refining=true;
 Game.player[0].inventory[1].ModItem.Name=name;
 if(XianXia.Common.Items.RefinedArtifact.SupportsRefinement(Game.player[0].inventory[1]))
  Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(level);
 Game.player[0].State.cultivationStage=CultivationStage.NascentSoul;
 DownedBossSystem.DownedBosses.Clear();
 DownedBossSystem.DownedBosses.UnionWith(new[]{"black_furnace_iron_golem","thunder_marsh_jiao","formless_sword_soul"});
}
void Refine(byte oldLevel=0) => InscriptionTransactions.HandleRequest(Game.player[0],0,600,1,601,300,1,oldLevel);
foreach(string sample in new[]{"CloudpiercerFlyingSword","GreenwoodArrayPlate"}) for(byte level=0;level<3;level++) {
 SetupRefinement(level,RefinementRules.StoneCost(level),sample);Refine(level);
 Check(XianXia.Common.Items.RefinedArtifact.GetLevel(Game.player[0].inventory[1])==level+1,"Both vertical samples advance exactly one refinement level.");
 Check(CurrentInscription()==InscriptionKind.Greenwood && Game.player[0].inventory[1].prefix==300,"Refinement retains inscription and prefix.");
 Check(Game.player[0].inventory[0].stack==1 && Game.player[0].inventory[2].IsAir,"Refinement consumes one crystal and the exact level-dependent stones.");
}
foreach(Action invalidate in new Action[] {
 ()=>Game.player[0].State.cultivationStage=CultivationStage.QiAwakening,
 ()=>DownedBossSystem.DownedBosses.Clear(),
 ()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None),
 ()=>Game.player[0].inventory[2].stack=5,
 ()=>Game.tile[0,0].HasTile=false
}) {
 SetupRefinement();invalidate();Refine();
 Check(XianXia.Common.Items.RefinedArtifact.GetLevel(Game.player[0].inventory[1])==0 && Game.player[0].inventory[0].stack==2,"Unmet stage, boss, inscription, stones or forge never consumes a crystal or advances refinement.");
}
SetupRefinement(3);Refine(3);
Check(Game.player[0].inventory[0].stack==2 && XianXia.Common.Items.RefinedArtifact.GetLevel(Game.player[0].inventory[1])==3,"Maximum refinement cannot spend materials or exceed level three.");
SetupRefinement(1,12);Refine(0);
Check(Game.player[0].inventory[0].stack==2,"Stale refinement selection is rejected before any material mutation.");
SetupRefinement(name:"OtherWeapon");Refine();
Check(Game.player[0].inventory[0].stack==1 && XianXia.Common.Items.RefinedArtifact.GetLevel(Game.player[0].inventory[1])==1,"Eligible non-sample weapons now support refinement.");
SetupRefinement(2,18);Game.player[0].State.cultivationStage=CultivationStage.GoldenCore;Refine(2);
Check(Game.player[0].inventory[0].stack==2,"Level three requires Nascent Soul despite earlier-level qualification.");
SetupRefinement(2,18);DownedBossSystem.DownedBosses.Remove("formless_sword_soul");Refine(2);
Check(Game.player[0].inventory[0].stack==2,"Level three requires its own boss, not merely earlier defeated bosses.");
SetupRefinement(2,3);((TestInscriptionTool)Game.player[0].inventory[0].ModItem).Refining=false;
InscriptionTransactions.HandleRequest(Game.player[0],0,600,1,601,300,1,2);
Check(CurrentInscription()==InscriptionKind.None && XianXia.Common.Items.RefinedArtifact.GetLevel(Game.player[0].inventory[1])==2,"Removing an inscription retains the equipment's existing refinement level.");
var refinedData=new XianXia.Common.Items.RefinedArtifact();refinedData.SetLevel(3);
var refinedSave=new Terraria.ModLoader.IO.TagCompound();refinedData.SaveData(Game.player[0].inventory[1],refinedSave);
var refinedCopy=new XianXia.Common.Items.RefinedArtifact();refinedCopy.LoadData(Game.player[0].inventory[1],refinedSave);
Check(refinedCopy.Level==3,"Refinement level persists independently of inscriptions.");
refinedCopy.LoadData(Game.player[0].inventory[1],new Terraria.ModLoader.IO.TagCompound { ["refinement"]=999 });
Check(refinedCopy.Level==0,"Invalid saved refinement safely resets to unrefined.");
var refinedDamage=new StatModifier();refinedData.ModifyWeaponDamage(null,null,ref refinedDamage);
Check(Math.Abs(refinedDamage.Bonus-0.12f)<0.001f,"Maximum refinement adds the actual 12% weapon damage modifier.");
Check(!RefinementRules.CanAdvance(-1,true,CultivationStage.DaoSevering,true) && !RefinementRules.CanAdvance(3,true,CultivationStage.DaoSevering,true),"Refinement bounds prohibit invalid or maximum-level transitions.");
void SetupAwakening(string name="CloudpiercerFlyingSword") {
 SetupRefinement(3,24,name);
 var material=(TestInscriptionTool)Game.player[0].inventory[0].ModItem;
 material.Refining=false;material.Awakening=true;
 DownedBossSystem.DownedBosses.Add("greenwood_medicine_king_echo");
}
void Awaken(bool oldAwake=false)=>InscriptionTransactions.HandleRequest(Game.player[0],0,600,1,601,300,1,3,oldAwake);
foreach(string name in new[]{"CloudpiercerFlyingSword","GreenwoodArrayPlate"}) {
 SetupAwakening(name);Awaken();
 Check(XianXia.Common.Items.RefinedArtifact.IsAwakened(Game.player[0].inventory[1]),"Both samples awaken only through the confirmed server transaction.");
 Check(Game.player[0].inventory[0].stack==1 && Game.player[0].inventory[2].IsAir,"Awakening consumes exactly one seal and 24 stones.");
 Check(CurrentInscription()==InscriptionKind.Greenwood && XianXia.Common.Items.RefinedArtifact.GetLevel(Game.player[0].inventory[1])==3 && Game.player[0].inventory[1].prefix==300,"Awakening retains refinement, inscription and prefix.");
}
foreach(Action invalidate in new Action[] {
 ()=>Game.player[0].State.cultivationStage=CultivationStage.GoldenCore,
 ()=>DownedBossSystem.DownedBosses.Remove("greenwood_medicine_king_echo"),
 ()=>Game.player[0].inventory[2].stack=23,
 ()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2),
 ()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None),
 ()=>Game.tile[0,0].HasTile=false,
 ()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().TryAwaken()
}) {
 SetupAwakening();invalidate();Awaken();
 Check(Game.player[0].inventory[0].stack==2,"Unmet awakening requirements and stale state never consume a seal.");
}
SetupAwakening();Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().TryAwaken();Awaken(true);
Check(Game.player[0].inventory[0].stack==2,"Already awakened equipment cannot spend another seal.");
var awakeMeta=new XianXia.Common.Items.RefinedArtifact();
Check(!awakeMeta.TryAwaken(),"An unrefined artifact cannot directly gain crafted awakening.");
awakeMeta.SetLevel(3);Check(awakeMeta.TryAwaken() && !awakeMeta.TryAwaken(),"Awakening is a one-way transition at maximum refinement.");
var awakeSave=new Terraria.ModLoader.IO.TagCompound();awakeMeta.SaveData(Game.player[0].inventory[1],awakeSave);
var awakeCopy=new XianXia.Common.Items.RefinedArtifact();awakeCopy.LoadData(Game.player[0].inventory[1],awakeSave);
Check(awakeCopy.Awakened && awakeCopy.Level==3,"Item save retains the permanent crafted awakening.");
using(var bytes=new MemoryStream()) {
 using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true)) awakeMeta.NetSend(Game.player[0].inventory[1],writer);
 bytes.Position=0;using var reader=new BinaryReader(bytes);awakeCopy.NetReceive(Game.player[0].inventory[1],reader);
 Check(awakeCopy.Awakened && bytes.Length==3,"Item networking retains level, awakening and route together.");
}
try { using var reader=new BinaryReader(new MemoryStream(new byte[]{0}));awakeCopy.NetReceive(Game.player[0].inventory[1],reader);throw new Exception("Expected short metadata"); }
catch(EndOfStreamException) {Check(awakeCopy.Level==3 && awakeCopy.Awakened,"Short metadata cannot partially clear existing advancement.");}
awakeCopy.LoadData(Game.player[0].inventory[1],new Terraria.ModLoader.IO.TagCompound { ["refinement"]=1,["awakened"]=true });
Check(!awakeCopy.Awakened,"Malformed low-level save cannot grant awakening.");
awakeCopy.LoadData(Game.player[0].inventory[1],new Terraria.ModLoader.IO.TagCompound { ["refinement"]=3 });
Check(!awakeCopy.Awakened,"Legacy level-three equipment still needs the explicit awakening process.");
Terraria.Projectile CreatePulseField(Terraria.Player owner) {
 var field=new XianXia.Content.Projectiles.GreenwoodArrayField{Mod=mod};field.SetDefaults();field.Projectile.active=true;field.Projectile.owner=owner.whoAmI;field.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));field.Projectile.type=3;field.Projectile.Center=owner.Center;return field.Projectile;
}
Terraria.Projectile CreateBloomField(Terraria.Player owner) {
 var field=new XianXia.Content.Projectiles.MedicineCauldronField{Mod=mod};field.SetDefaults();field.Projectile.active=true;field.Projectile.owner=owner.whoAmI;field.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));field.Projectile.type=ModContent.ProjectileType<XianXia.Content.Projectiles.MedicineCauldronField>();field.Projectile.Center=owner.Center;return field.Projectile;
}
Terraria.Projectile CreateDischargeField(Terraria.Player owner) {
 var field=new XianXia.Content.Projectiles.ThunderTalismanArray{Mod=mod};field.SetDefaults();field.Projectile.active=true;field.Projectile.owner=owner.whoAmI;field.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));field.Projectile.type=ModContent.ProjectileType<XianXia.Content.Projectiles.ThunderTalismanArray>();field.Projectile.Center=owner.Center;return field.Projectile;
}
void SetupSkill(string name="CloudpiercerFlyingSword") {
 SetupAwakening(name);Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().TryAwaken();
 Game.player[0].selectedItem=1;Game.player[0].State.spiritualEnergy=100;
 if(name=="TalismanCrossbow"){Game.player[0].HeldItem.useAmmo=Terraria.ID.AmmoID.Arrow;Game.player[0].inventory[54]=new Terraria.Item{type=810,stack=5,ammo=Terraria.ID.AmmoID.Arrow,shoot=2,shootSpeed=0,damage=0,consumable=true};}
 foreach(var projectile in Game.projectile) projectile.active=false;
 Terraria.Projectile.AllowSpawn=true;Terraria.Projectile.SpawnBudget=-1;
}
void Skill(ArtifactSkill skill=ArtifactSkill.SwordBurst,int sender=0,int type=601,float x=100,float y=100,byte slot=1) { Game.player[0].State.skillRequestCooldown=0; Packet(sender,w=>{
 w.Write((byte)10);w.Write((byte)skill);w.Write(slot);w.Write(type);w.Write(x);w.Write(y);
}); }
SetupSkill();Skill();
Check(Game.projectile.Count(p=>p.active && p.owner==0)==3 && Game.projectile.Where(p=>p.active).All(p=>p.damage==50),"Sword burst creates three authoritative projectiles with server-computed double weapon damage.");
Check(Game.player[0].State.spiritualEnergy==76 && Game.player[0].State.activeSkillCooldown==900,"Burst spends its actual energy cost and starts the per-player cooldown.");
Skill();Check(Game.player[0].State.spiritualEnergy==76,"Repeated burst is blocked by shared cooldown.");
SetupSkill();Game.player[0].State.spiritualEnergy=23;Skill();
Check(!Game.projectile.Any(p=>p.active) && Game.player[0].State.activeSkillCooldown==0,"Insufficient energy cannot create a burst or cooldown.");
SetupSkill();Terraria.Projectile.AllowSpawn=false;Skill();
Check(Game.player[0].State.spiritualEnergy==100 && Game.player[0].State.activeSkillCooldown==0,"Projectile creation failure rolls back spent energy.");
foreach(Action bad in new Action[]{()=>Skill(x:float.NaN),()=>Skill(y:float.PositiveInfinity),()=>Skill(sender:1),()=>Skill(sender:-1),()=>Skill(type:999),()=>Skill(slot:0),()=>Skill((ArtifactSkill)255)}) {
 SetupSkill();bad();Check(Game.player[0].State.spiritualEnergy==100 && !Game.projectile.Any(p=>p.active),"Invalid aim, owner, item or skill cannot spend or spawn.");
}
SetupSkill();Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);Skill();
Check(Game.player[0].State.spiritualEnergy==100,"Unawakened equipment cannot cast its active skill.");
SetupSkill();Game.player[0].armor[13]=new Terraria.Item {type=200,stack=1};Skill(ArtifactSkill.WardGuard);
Check(Game.player[0].State.wardGuardTimer==0,"Vanity accessories cannot grant the protective active.");
SetupSkill();Game.player[0].armor[8]=new Terraria.Item {type=200,stack=1};Skill(ArtifactSkill.WardGuard);
Check(Game.player[0].State.wardGuardTimer==0,"A locked functional slot cannot grant the protective active.");
SetupSkill();Game.player[0].armor[3]=new Terraria.Item {type=200,stack=1};Skill(ArtifactSkill.WardGuard);
Check(Game.player[0].State.wardGuardTimer==180 && Game.player[0].State.activeSkillCooldown==1200 && Game.player[0].State.spiritualEnergy==82,"Equipped ward grants a bounded shield and spends its actual cost.");
Game.player[0].armor[3].TurnToAir();Skill();
Check(Game.player[0].State.spiritualEnergy==82,"Switching gear cannot bypass the shared skill cooldown.");
SetupSkill("GreenwoodArrayPlate");Skill(ArtifactSkill.ArrayPulse);
Check(Game.player[0].State.spiritualEnergy==100,"Pulse without a real owned array does not spend energy.");
Game.projectile[0]=CreatePulseField(Game.player[0]);
Skill(ArtifactSkill.ArrayPulse);Check(Game.player[0].State.activeSkillCooldown==0,"Pulse with no missing health has no cost or cooldown.");
Game.player[0].statLife=60;Skill(ArtifactSkill.ArrayPulse);
Check(Game.player[0].statLife==80 && Game.player[0].State.spiritualEnergy==82 && Game.player[0].State.activeSkillCooldown==1200,"Owned array pulse actually heals and starts the shared cooldown.");
Check(!(initial with {SkillCooldown=0,WardTimer=1}).IsValid() && !(initial with {SkillCooldown=1201}).IsValid(),"Snapshot rejects illegal skill timer relationships and excessive cooldown.");
SetupSkill("GreenwoodArrayPlate");
ArtifactSkillTransactions.HandleRequest(Game.player[0],ArtifactSkill.ArrayPulse,1,601,new Microsoft.Xna.Framework.Vector2(100,100));
int replies=ModPacket.Sent.Count;
ArtifactSkillTransactions.HandleRequest(Game.player[0],ArtifactSkill.ArrayPulse,1,601,new Microsoft.Xna.Framework.Vector2(100,100));
Check(ModPacket.Sent.Count==replies,"Failed requests share a short server rate gate instead of emitting repeated replies.");
void SetupRoute() {
 SetupInscription();world.ClearWorld();DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
 Game.player[0].inventory[0]=new Terraria.Item { type=200,stack=1 };
 Game.player[0].State.cultivationStage=CultivationStage.Tribulation;
 Game.tile[0,0].TileType=4;
}
void ChooseRoute(byte route=1,int sender=0,byte slot=0,int type=200) => Packet(sender,w=>{
 w.Write((byte)11);w.Write(slot);w.Write(type);w.Write(route);
});
SetupRoute();
var routeActor = Game.player[0];
var routeTransactions = routeActor.GetModPlayer<InscriptionPlayer>();
Check(routeTransactions.BeginTransaction(), "The route cooldown fixture starts a shared transaction.");
Game.netMode = NetmodeID.SinglePlayer;
Check(EndgameRouteTransactions.PreviewRequirementFailure(routeActor) == "Mods.XianXia.Routes.TransactionCoolingDown",
    "A single-player route preview reports the shared transaction cooldown.");
Game.netMode = NetmodeID.MultiplayerClient;
Check(EndgameRouteTransactions.PreviewRequirementFailure(routeActor).Length == 0,
    "A multiplayer route preview does not infer the server cooldown from local state.");
Game.netMode = NetmodeID.SinglePlayer;
for (int tick = 0; tick < 59; tick++) routeTransactions.UpdateDead();
Check(EndgameRouteTransactions.PreviewRequirementFailure(routeActor) == "Mods.XianXia.Routes.TransactionCoolingDown",
    "The route remains blocked through the last cooldown tick.");
routeTransactions.UpdateDead();
Check(EndgameRouteTransactions.PreviewRequirementFailure(routeActor).Length == 0,
    "The route becomes available again when the shared cooldown expires.");
void ConfirmRoute(uint id) => Packet(0, writer =>
{
    writer.Write((byte)16); writer.Write((byte)0); writer.Write(200); writer.Write((byte)1); writer.Write(id);
});
foreach (Action incapacitate in new Action[]
{
    () => Game.player[0].dead = true,
    () => Game.player[0].noItems = true,
    () => Game.player[0].CCed = true
})
{
    SetupRoute();
    incapacitate();
    Check(EndgameRouteTransactions.PreviewRequirementFailure(Game.player[0]) == "Mods.XianXia.Routes.PlayerUnavailable",
        "An eligible route preview reports when the player is unable to act.");
    var actor = Game.player[0];
    var transactions = actor.GetModPlayer<InscriptionPlayer>();
    int before = ModPacket.Sent.Count;
    ChooseRoute();
    Check(ModPacket.Sent.Count == before, "Legacy unavailable confirmation remains silent.");
    ConfirmRoute(54);
    for (int tick = 0; tick < 59; tick++) transactions.UpdateDead();
    ConfirmRoute(55);
    var refusal = ModPacket.Sent.Skip(before).Single();
    using (var reader = new BinaryReader(new MemoryStream(refusal.Data)))
        Check(refusal.Recipient == 0 && reader.ReadByte() == 15 && reader.ReadUInt32() == 54
            && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == "Mods.XianXia.Routes.PlayerUnavailable"
            && transactions.TransactionCooldown == 0 && actor.inventory[0].stack == 1
            && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
            "Unavailable authority replies once without changing equipment cooldown, inventory or route.");
    transactions.UpdateDead();
    ConfirmRoute(56);
    Check(ModPacket.Sent.Count == before + 2, "Unavailable feedback opens again on the sixtieth tick.");
    actor.dead = actor.noItems = actor.CCed = false;
    ConfirmRoute(57);
    Check(actor.inventory[0].IsAir && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven,
        "Valid confirmation can immediately follow recovery.");
}
SetupRoute();
var coolingActor = Game.player[0];
var coolingRoute = coolingActor.GetModPlayer<InscriptionPlayer>();
Check(coolingRoute.BeginTransaction(), "Authority begins a shared transaction before the route request arrives.");
int beforeCooldownReply = ModPacket.Sent.Count;
ConfirmRoute(51);
ConfirmRoute(52);
var cooldownReply = ModPacket.Sent.Skip(beforeCooldownReply).Single();
using (var reader = new BinaryReader(new MemoryStream(cooldownReply.Data)))
    Check(cooldownReply.Recipient == 0 && reader.ReadByte() == 15 && reader.ReadUInt32() == 51
        && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == "Mods.XianXia.Routes.TransactionCoolingDown"
        && coolingActor.inventory[0].stack == 1 && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
        "Authority returns one correlated cooldown refusal and keeps the item and route unchanged.");
for (int tick = 0; tick < 60; tick++) coolingRoute.UpdateDead();
ConfirmRoute(53);
Check(DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven && coolingActor.inventory[0].IsAir,
    "A fresh confirmation succeeds after the shared server cooldown expires.");
SetupRoute();
DownedBossSystem.DownedBosses.Clear();
Packet(0, writer => { writer.Write((byte)16); writer.Write((byte)0); writer.Write(200); writer.Write((byte)1); writer.Write(42u); });
var routeRejection = ModPacket.Sent.Last();
using (var reader = new BinaryReader(new MemoryStream(routeRejection.Data)))
    Check(routeRejection.Recipient == 0 && reader.ReadByte() == 15 && reader.ReadUInt32() == 42
        && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == "Mods.XianXia.Routes.NeedCore"
        && Game.player[0].inventory[0].stack == 1,
        "The server echoes the route request ID and rejection only to its requester without consuming material.");
Game.netMode = NetmodeID.MultiplayerClient;
int routeChatBefore = Game.Chat.Count;
Packet(1, writer => writer.Write(routeRejection.Data));
Check(Game.Chat.Count == routeChatBefore, "A peer cannot deliver an authoritative route rejection.");
Packet(256, writer => writer.Write(routeRejection.Data));
Check(Game.Chat.Count == routeChatBefore + 1 && Game.Chat.Last() == "Mods.XianXia.Routes.NeedCore",
    "An authoritative rejection still reaches chat if there is no matching route panel.");
Game.Chat.RemoveAt(routeChatBefore);
foreach (bool changedSlot in new[] { false, true })
{
    SetupRoute();
    if (changedSlot) Game.player[0].selectedItem = 1;
    else Game.player[0].inventory[0].type = 201;
    var material = Game.player[0].inventory[0];
    int before = ModPacket.Sent.Count;
    Packet(0, writer => { writer.Write((byte)16); writer.Write((byte)0); writer.Write(200); writer.Write((byte)1); writer.Write(43u); });
    var changedMaterialReply = ModPacket.Sent.Skip(before).Single();
    using var reader = new BinaryReader(new MemoryStream(changedMaterialReply.Data));
    Check(changedMaterialReply.Recipient == 0 && reader.ReadByte() == 15 && reader.ReadUInt32() == 43
        && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == "Mods.XianXia.Routes.MaterialChanged"
        && ReferenceEquals(Game.player[0].inventory[0], material) && material.stack == 1
        && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
        "A changed route material or selected slot returns a correlated refusal without consuming anything.");
}
foreach(byte route in new byte[]{1,2,3}) {
 SetupRoute();int syncs=Terraria.NetMessage.WorldSends;ChooseRoute(route);
 Check((byte)DownedBossSystem.ChosenRoute==route && Game.player[0].inventory[0].IsAir,"Every valid route can be selected and spends exactly one real material.");
 Check(Terraria.NetMessage.WorldSends==syncs+1,"A successful route broadcasts authoritative world progress.");
 var routeSave=new Terraria.ModLoader.IO.TagCompound();world.SaveWorldData(routeSave);world.ClearWorld();world.LoadWorldData(routeSave);
 Check((byte)DownedBossSystem.ChosenRoute==route,"The chosen world route survives saving and loading.");
 using(var bytes=new MemoryStream()) {
  using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true))world.NetSend(writer);
  world.ClearWorld();bytes.Position=0;using var reader=new BinaryReader(bytes);world.NetReceive(reader);
  Check((byte)DownedBossSystem.ChosenRoute==route,"Joining clients receive the selected world route.");
 }
 Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();
 Game.player[0].inventory[0]=new Terraria.Item {type=200,stack=1};ChooseRoute((byte)(route%3+1));
 Check((byte)DownedBossSystem.ChosenRoute==route && Game.player[0].inventory[0].stack==1,"Conflicting subsequent selections neither overwrite the world nor consume another material.");
}
foreach(Action invalid in new Action[]{()=>ChooseRoute(0),()=>ChooseRoute(4),()=>ChooseRoute(255),()=>ChooseRoute(sender:1),()=>ChooseRoute(sender:-1),()=>ChooseRoute(slot:1),()=>ChooseRoute(type:201),()=>{Game.player[0].dead=true;ChooseRoute();},()=>{Game.player[0].ghost=true;ChooseRoute();},()=>{Game.player[0].CCed=true;ChooseRoute();},()=>{Game.player[0].State.NetworkInitialized=false;ChooseRoute();},()=>{Game.player[0].State.cultivationStage=CultivationStage.NascentSoul;ChooseRoute();},()=>{DownedBossSystem.DownedBosses.Clear();ChooseRoute();},()=>{Game.tile[0,0].TileType=1;ChooseRoute();},()=>{Game.player[0].inventory[0].type=201;ChooseRoute();}}) {
 SetupRoute();invalid();Check(DownedBossSystem.ChosenRoute==DownedBossSystem.EndgameRoute.None && Game.player[0].inventory[0].stack==1,"Invalid route requests and unmet gates cannot change the world or spend material.");
}
using(var bytes=new MemoryStream()) {
 using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true)){writer.Write((byte)11);writer.Write((byte)0);writer.Write(200);writer.Write((byte)1);}
 for(int length=0;length<bytes.Length;length++) {
  SetupRoute();using var reader=new BinaryReader(new MemoryStream(bytes.ToArray()[..length]));mod.HandlePacket(reader,0);
  Check(DownedBossSystem.ChosenRoute==DownedBossSystem.EndgameRoute.None && Game.player[0].inventory[0].stack==1,"Truncated route packets cannot partially commit a world choice.");
 }
}
SetupRoute();Game.netMode=NetmodeID.MultiplayerClient;ChooseRoute();
Check(DownedBossSystem.ChosenRoute==DownedBossSystem.EndgameRoute.None && !DownedBossSystem.TryChooseRoute(DownedBossSystem.EndgameRoute.RebuildHeaven),"Clients cannot directly select or import a world route through requests.");
SetupRoute();ChooseRoute(1);
Game.player[1]=new Terraria.Player {whoAmI=1,active=true,selectedItem=0};
Game.player[1].State.NetworkInitialized=true;Game.player[1].State.cultivationStage=CultivationStage.Tribulation;
Game.player[1].inventory[0]=new Terraria.Item {type=200,stack=1};ChooseRoute(2,sender:1);
Check(DownedBossSystem.ChosenRoute==DownedBossSystem.EndgameRoute.RebuildHeaven && Game.player[1].inventory[0].stack==1,"Two players racing to choose different routes resolve to the first server commit without consuming the loser's item.");
var competitor = Game.player[1];
var competitorTransactions = competitor.GetModPlayer<InscriptionPlayer>();
Check(competitorTransactions.TransactionCooldown == 0 && competitorTransactions.BeginTransaction(),
    "Losing a route choice leaves the shared cooldown available for an independent equipment transaction.");
void ConflictingRoute(uint id) => Packet(1, writer =>
{
    writer.Write((byte)16); writer.Write((byte)0); writer.Write(200); writer.Write((byte)2); writer.Write(id);
});
int beforeConflict = ModPacket.Sent.Count;
ConflictingRoute(58);
competitor.dead = true;
for (int tick = 0; tick < 59; tick++) competitorTransactions.UpdateDead();
ConflictingRoute(59);
var conflictReply = ModPacket.Sent.Skip(beforeConflict).Single();
using (var reader = new BinaryReader(new MemoryStream(conflictReply.Data)))
    Check(conflictReply.Recipient == 1 && reader.ReadByte() == 15 && reader.ReadUInt32() == 58
        && Terraria.Localization.NetworkText.Deserialize(reader).ToString() == "Mods.XianXia.Routes.AlreadyChosen"
        && competitor.inventory[0].stack == 1 && competitorTransactions.TransactionCooldown == 1,
        "A competing panel gets permanent world-lock feedback during the shared cooldown.");
competitorTransactions.UpdateDead();
ConflictingRoute(60);
Check(ModPacket.Sent.Count == beforeConflict + 2 && competitorTransactions.TransactionCooldown == 0
    && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven,
    "World-lock feedback can reopen after sixty ticks even during death without starting a transaction.");
SetupRoute();Game.player[0].State.cultivationStage=(CultivationStage)9;ChooseRoute();
Check(DownedBossSystem.ChosenRoute==DownedBossSystem.EndgameRoute.None,"Out-of-range realm cannot choose an ending.");
void SetupDao(byte route=1,string name="CloudpiercerFlyingSword") {
 SetupSkill(name);world.ClearWorld();DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
 DownedBossSystem.TryChooseRoute((DownedBossSystem.EndgameRoute)route);
 var material=(TestInscriptionTool)Game.player[0].inventory[0].ModItem;material.Awakening=false;material.Transforming=true;
 Game.player[0].selectedItem=0;Game.player[0].State.cultivationStage=CultivationStage.DaoSevering;
 Game.player[0].inventory[2]=new Terraria.Item {type=200,stack=36};Game.tile[0,0].TileType=4;
}
void Dao(byte route=1,byte previous=0,int sender=0,int prefix=300,byte kind=1,byte level=3,bool awakened=true) => Packet(sender,w=>{
 w.Write((byte)12);w.Write((byte)0);w.Write(600);w.Write((byte)1);w.Write(601);w.Write(prefix);w.Write(kind);w.Write(level);w.Write(awakened);w.Write(previous);w.Write(route);
});
foreach (int operation in Enumerable.Range(0,4))
{
    switch (operation) {
        case 0: SetupInscription(); break;
        case 1: SetupRefinement(); break;
        case 2: SetupAwakening(); break;
        default: SetupDao(); break;
    }
    var actor = Game.player[0];
    var tool = (TestInscriptionTool)actor.inventory[0].ModItem;
    var target = actor.inventory[1];
    var meta = target.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();
    var before = (actor.inventory[0].stack, actor.inventory[2].stack, CurrentInscription(), meta.Level, meta.Awakened, meta.DaoRoute);
    actor.ghost = true;
    Check(InscriptionTransactions.PreviewRequirementFailure(actor,tool,target) == "Mods.XianXia.Inscriptions.PlayerUnavailable",
        "Ghost equipment preview blocks confirmation");
    Game.netMode = NetmodeID.MultiplayerClient;
    int sent = ModPacket.Sent.Count;
    if (operation == 3) DaoArtifactTransactions.Request(actor,0,600,1,601,300,1,3,true,0,1);
    else InscriptionTransactions.Request(actor,0,600,1,601,300,(byte)CurrentInscription(),meta.Level);
    Check(ModPacket.Sent.Count == sent, "Ghost cannot emit equipment requests");
    Game.netMode = NetmodeID.Server;
    switch (operation) {
        case 0: Inscribe(); break;
        case 1: Refine(); break;
        case 2: Awaken(); break;
        default: Dao(); break;
    }
    Check(actor.GetModPlayer<InscriptionPlayer>().TransactionCooldown == 0 && actor.inventory[1] == target
        && before == (actor.inventory[0].stack, actor.inventory[2].stack, CurrentInscription(), meta.Level, meta.Awakened, meta.DaoRoute),
        "Delayed equipment requests preserve tools, stones, item metadata and cooldown for ghosts");
}
foreach (int localMode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient })
{
    SetupInscription();
    var actor = Game.player[0];
    var tool = (TestInscriptionTool)actor.inventory[0].ModItem;
    var inscription = actor.GetModPlayer<InscriptionPlayer>();
    Game.netMode = localMode;
    Game.myPlayer = actor.whoAmI;
    Game.tile[0,0].HasTile = false;
    var savedTick = Game.GameUpdateCount;
    Game.GameUpdateCount = uint.MaxValue - 29;
    int messages = Game.Chat.Count;
    Check(tool.UseItem(actor) == false && Game.Chat.Count == messages + 1, "The first missing forge attempt reports immediately");
    Check(tool.UseItem(actor) == false && Game.Chat.Count == messages + 1, "Repeating the attempt in the same tick is silent");
    tool.Transforming = true;
    Check(tool.UseItem(actor) == false && Game.Chat.Count == messages + 2 && Game.Chat.Last() == "Mods.XianXia.DaoArtifacts.NeedAltar",
        "A distinct missing altar message is independent of the forge message");
    tool.Transforming = false;
    Game.GameUpdateCount = 29;
    Check(tool.UseItem(actor) == false && Game.Chat.Count == messages + 2, "The 59th tick remains suppressed across tick wraparound");
    Game.GameUpdateCount++;
    Check(tool.UseItem(actor) == false && Game.Chat.Count == messages + 3, "The message returns at the 60th tick");
    inscription.ResetSession();
    Check(tool.UseItem(actor) == false && Game.Chat.Count == messages + 4, "A new session starts with feedback available");
    Check(actor.inventory[0].stack == 2 && actor.inventory[2].stack == 3 && inscription.TransactionCooldown == 0,
        "Feedback throttling does not interact with material costs or the transaction cooldown");
    Game.GameUpdateCount = savedTick;
}
foreach (bool transforming in new[] { false, true })
{
    if (transforming) SetupDao();
    else SetupInscription();
    var actor = Game.player[0];
    var tool = (TestInscriptionTool)actor.inventory[0].ModItem;
    var target = actor.inventory[1];
    var cooldown = actor.GetModPlayer<InscriptionPlayer>();
    string PreviewFailure() => InscriptionTransactions.PreviewRequirementFailure(actor, tool, target);
    Game.netMode = NetmodeID.SinglePlayer;
    Game.myPlayer = actor.whoAmI;
    int feedbackCount = Game.Chat.Count;
    ushort requiredTile = Game.tile[0,0].TileType;
    Game.tile[0,0].TileType = 1; // Artifact Forge, never a Dao Severing Altar.
    Check(tool.CanUseItem(actor), "The local tool attempt can report station requirements");
    Check(tool.UseItem(actor) == !transforming, "An Artifact Forge opens ordinary artificing only");
    Check(Game.Chat.Count == feedbackCount + (transforming ? 1 : 0)
        && (!transforming || Game.Chat.Last() == "Mods.XianXia.DaoArtifacts.NeedAltar"),
        "A local Dao seal reports the altar when attempted at an ordinary forge");
    Game.tile[0,0].HasTile = false;
    Check(tool.UseItem(actor) == false && Game.Chat.Last() == (transforming
        ? "Mods.XianXia.DaoArtifacts.NeedAltar" : "Mods.XianXia.Inscriptions.NeedForge"),
        "A missing station produces actionable local feedback");
    feedbackCount = Game.Chat.Count;
    Game.netMode = NetmodeID.Server;
    Check(!tool.CanUseItem(actor) && tool.UseItem(actor) == false && Game.Chat.Count == feedbackCount,
        "A dedicated server rejects a missing station without sending client-only chat");
    Game.netMode = NetmodeID.SinglePlayer;
    Game.tile[0,0].HasTile = true;
    Game.tile[0,0].TileType = requiredTile;
    Check(tool.UseItem(actor) == true && Game.Chat.Count == feedbackCount, "A valid station opens the preview silently");
    Check(actor.inventory[0].stack == 2 && actor.inventory[2].stack == (transforming ? 36 : 3),
        "Tool attempts preserve materials before confirmation");
    Check(PreviewFailure().Length == 0 && cooldown.BeginTransaction(), "A ready equipment preview can enter the shared cooldown.");
    const string coolingDown = "Mods.XianXia.Inscriptions.TransactionCoolingDown";
    Check(PreviewFailure() == coolingDown, "Single-player inscription and Dao previews report the shared cooldown.");
    Game.tile[0,0].HasTile = false;
    Check(PreviewFailure() == (transforming ? "Mods.XianXia.DaoArtifacts.NeedAltar" : "Mods.XianXia.Inscriptions.NeedForge"),
        "A missing station takes priority over the equipment cooldown.");
    Game.tile[0,0].HasTile = true;
    Game.netMode = NetmodeID.MultiplayerClient;
    Check(PreviewFailure().Length == 0, "The multiplayer equipment preview leaves cooldown authority to the server.");
    Game.netMode = NetmodeID.SinglePlayer;
    for (int tick = 0; tick < 59; tick++) cooldown.UpdateDead();
    Check(PreviewFailure() == coolingDown, "The equipment preview respects the last cooldown tick.");
    cooldown.UpdateDead();
    Check(PreviewFailure().Length == 0 && actor.inventory[0].stack == 2
        && actor.inventory[2].stack == (transforming ? 36 : 3)
        && XianXia.Common.Items.RefinedArtifact.GetDaoRoute(target) == DownedBossSystem.EndgameRoute.None,
        "Expiry restores equipment readiness without altering materials or the target.");
    Game.netMode = NetmodeID.Server;
}
foreach(byte route in new byte[]{1,2,3}) foreach(string name in new[]{"CloudpiercerFlyingSword","GreenwoodArrayPlate"}) {
 SetupDao(route,name);var original=Game.player[0].inventory[1];Dao(route);
 Check((byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(original)==route && Game.player[0].inventory[0].stack==1 && Game.player[0].inventory[2].IsAir,"Both sample artifacts transform into every world route for exactly one seal and 36 stones.");
 Check(ReferenceEquals(original,Game.player[0].inventory[1]) && original.prefix==300 && XianXia.Common.Items.RefinedArtifact.GetLevel(original)==3 && XianXia.Common.Items.RefinedArtifact.IsAwakened(original) && CurrentInscription()==InscriptionKind.Greenwood,"Dao transformation preserves the actual item, prefix, inscription, refinement and awakening.");
 Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();Dao(route,previous:route);
 Check(Game.player[0].inventory[0].stack==1,"A completed transformation cannot consume another seal.");
 var daoMeta=original.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();var daoSave=new Terraria.ModLoader.IO.TagCompound();daoMeta.SaveData(original,daoSave);
 var daoLoaded=new XianXia.Common.Items.RefinedArtifact();daoLoaded.LoadData(original,daoSave);
 Check((byte)daoLoaded.DaoRoute==route,"Dao route persists in item saves.");
 using(var bytes=new MemoryStream()) {
  using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true))daoMeta.NetSend(original,writer);
  bytes.Position=0;using var reader=new BinaryReader(bytes);daoLoaded.NetReceive(original,reader);
  Check((byte)daoLoaded.DaoRoute==route && bytes.Length==3,"Dao route travels with complete item metadata.");
 }
 var damage=new StatModifier();daoMeta.ModifyWeaponDamage(original,Game.player[0],ref damage);
 Check(Math.Abs(damage.Base-original.damage*(DaoArtifactRules.DamageScale(name)-1))<0.01f,"Matching-world transformation grows weapon base damage through the native modifier.");
 Game.player[0].selectedItem=1;
 if(name=="CloudpiercerFlyingSword") {
  Skill();Check(Game.player[0].State.spiritualEnergy==100-DaoArtifactRules.SkillCost(ArtifactSkill.SwordBurst,(DownedBossSystem.EndgameRoute)route) && Game.projectile.Where(p=>p.active).All(p=>p.damage==25*DaoArtifactRules.BurstMultiplier((DownedBossSystem.EndgameRoute)route)),"Dao sword burst uses authoritative route-specific cost and damage.");
 } else {
  Game.projectile[0]=CreatePulseField(Game.player[0]);Game.player[0].statLife=50;
  Skill(ArtifactSkill.ArrayPulse);Check(Game.player[0].statLife==50+DaoArtifactRules.PulseHeal((DownedBossSystem.EndgameRoute)route),"Rebuild Dao pulse has its actual healing upgrade.");
 }
 if(route==3) Check(Game.player[0].State.spiritPressure==8,"Star Abyss active skills apply the real pressure cost.");
 world.ClearWorld();Check(XianXia.Common.Items.RefinedArtifact.ActiveDaoRoute(original)==DownedBossSystem.EndgameRoute.None && (byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(original)==route,"Moving to another world disables bonuses without destroying the item's route metadata.");
}
foreach(Action invalid in new Action[]{()=>Dao(sender:-1),()=>Dao(sender:1),()=>Dao(route:2),()=>Dao(prefix:0),()=>Dao(kind:2),()=>Dao(level:2),()=>Dao(awakened:false),()=>{Game.player[0].State.cultivationStage=CultivationStage.Tribulation;Dao();},()=>{Game.tile[0,0].TileType=1;Dao();},()=>{DownedBossSystem.DownedBosses.Clear();Dao();},()=>{Game.player[0].inventory[2].stack=35;Dao();},()=>{Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);Dao();},()=>{((TestInscriptionTool)Game.player[0].inventory[0].ModItem).Transforming=false;Dao();}}) {
 SetupDao();invalid();Check(XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==DownedBossSystem.EndgameRoute.None && Game.player[0].inventory[0].stack==2,"Illegal or stale transformation requests cannot upgrade or consume a seal.");
}
SetupDao();InscriptionTransactions.HandleRequest(Game.player[0],0,600,1,601,300,1,3,true);
Check(CurrentInscription()==InscriptionKind.Greenwood && Game.player[0].inventory[0].stack==2,"A Dao seal cannot be abused as a removal stone through the old packet.");
using(var bytes=new MemoryStream()) {
 using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true)){writer.Write((byte)12);writer.Write((byte)0);writer.Write(600);writer.Write((byte)1);writer.Write(601);writer.Write(300);writer.Write((byte)1);writer.Write((byte)3);writer.Write(true);writer.Write((byte)0);writer.Write((byte)1);}
 for(int length=0;length<bytes.Length;length++) {
  SetupDao();using var reader=new BinaryReader(new MemoryStream(bytes.ToArray()[..length]));mod.HandlePacket(reader,0);
  Check(XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==DownedBossSystem.EndgameRoute.None && Game.player[0].inventory[0].stack==2,"Truncated Dao packets cannot partially change equipment or consume materials.");
 }
}
SetupDao();Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None);Dao(kind:0);
Check(Game.player[0].inventory[0].stack==2,"An accurately described but uninscribed sample still cannot transform.");
SetupDao();Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().LoadData(null,new Terraria.ModLoader.IO.TagCompound { ["refinement"]=3 });Dao(awakened:false);
Check(Game.player[0].inventory[0].stack==2,"An accurately described but unawakened sample still cannot transform.");
SetupDao();Dao();Game.player[0].selectedItem=1;Game.player[0].statLife=85;Skill();
Check(Game.player[0].statLife==100,"Rebuild sword burst actually heals the owner without exceeding maximum health.");
SetupDao();Dao();Game.player[0].selectedItem=1;Game.player[0].statLife=50;Terraria.Projectile.AllowSpawn=false;Skill();
Check(Game.player[0].statLife==50 && Game.player[0].State.spiritualEnergy==100,"A failed Rebuild burst neither grants free healing nor spends energy.");
// Exercise the new actual weapon through the existing server packet path.
var codex=new XianXia.Content.Items.Weapons.ArchiveStarCodex {Mod=mod,Name="ArchiveStarCodex"};codex.SetDefaults();
var caster=Game.player[0];caster.active=true;caster.dead=caster.noItems=caster.CCed=false;caster.selectedItem=0;caster.altFunctionUse=0;
codex.Item.type=900;codex.Item.stack=1;codex.Item.ModItem=codex;caster.inventory[0]=codex.Item;
caster.State.NetworkInitialized=true;caster.State.spiritualEnergy=100;
for(int stage=0;stage<=8;stage++)for(int flags=0;flags<16;flags++){
 caster.State.cultivationStage=(CultivationStage)stage;
 Game.hardMode=(flags&1)!=0;Terraria.NPC.downedPlantBoss=(flags&2)!=0;Terraria.NPC.downedGolemBoss=(flags&4)!=0;Terraria.NPC.downedMoonlord=(flags&8)!=0;
 Check(codex.CanUseItem(caster)==(stage>=7&&flags==15),"Codex requires final realm and all native world stage gates");
}
Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true;
caster.State.cultivationStage=CultivationStage.Tribulation;caster.State.spiritualEnergy=35;Check(!codex.CanUseItem(caster),"Codex refuses insufficient energy before firing");
void CodexShot(float x=100)=>Packet(0,w=>{w.Write((byte)8);w.Write((byte)0);w.Write(900);w.Write(x);w.Write(0f);});
Game.netMode=NetmodeID.Server;caster.State.spiritualEnergy=100;caster.State.WeaponShotCooldown=0;
foreach(var shot in Game.projectile)shot.active=false;Array.Clear(caster.ownedProjectileCounts);Terraria.Projectile.AllowSpawn=true;Terraria.ModLoader.CombinedHooks.SuppressDefault=false;Terraria.ModLoader.CombinedHooks.AllowShoot=true;
CodexShot();CodexShot();Check(Game.projectile.Count(p=>p.active)==1&&caster.State.spiritualEnergy==64,"Actual codex packet spends 36 energy once and throttles duplicate requests");
Check(Game.projectile.Single(p=>p.active).damage==caster.GetWeaponDamage(codex.Item),"Actual codex server packet uses canonical weapon damage");
foreach(var shot in Game.projectile)shot.active=false;caster.State.WeaponShotCooldown=0;caster.State.spiritualEnergy=100;Terraria.Projectile.AllowSpawn=false;CodexShot();Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Actual codex spawn failure restores energy");
Terraria.Projectile.AllowSpawn=true;caster.State.WeaponShotCooldown=0;CodexShot(float.NaN);Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Actual codex rejects nonfinite aim");
Game.netMode=NetmodeID.MultiplayerClient;codex.Shoot(caster,null,default,default,2,999,99);Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Actual codex client cannot spend energy or create its own cast");
var orb=new XianXia.Content.Projectiles.ArchiveStarOrb();orb.SetDefaults();orb.Projectile.owner=0;orb.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(caster));Check(orb.Projectile.DamageType==Terraria.ModLoader.DamageClass.Magic&&orb.Projectile.friendly&&!orb.Projectile.hostile,"Codex orb belongs to magic and damages enemies");
Check(orb.Projectile.tileCollide&&orb.Projectile.penetrate==4&&orb.Projectile.localNPCHitCooldown==20,"Codex orb preserves bounded penetration and terrain collision");
Game.dedServ=true;int lightBefore=Terraria.Lighting.Calls;Check(orb.CanDamage()==false,"Codex orb is harmless at cast start");
for(int i=0;i<17;i++)orb.AI();Check(orb.CanDamage()==false,"Codex orb cannot damage during its 18-tick charge");
orb.AI();Check(orb.CanDamage()==null,"Codex orb activates native damage after charging");
for(int i=0;i<10000;i++)orb.AI();Check(orb.Projectile.ai[0]==18&&Terraria.Lighting.Calls==lightBefore,"Codex age counter is bounded and server renders no lighting");
Game.dedServ=false;orb.AI();Check(Terraria.Lighting.Calls==lightBefore+1,"Codex client retains lighting");

// Real ranged implementations exercise the shared authority transaction.
var rangedWeapons=new XianXia.Common.Items.CultivationWeaponItem[]{new XianXia.Content.Items.Weapons.SectMechanismCrossbow(),new XianXia.Content.Items.Weapons.HeavenLawArbalest(),new XianXia.Content.Items.Weapons.StarCalamityMechanismCase()};
for(int n=0;n<rangedWeapons.Length;n++){
 var rangedWeapon=rangedWeapons[n];rangedWeapon.Mod=mod;rangedWeapon.SetDefaults();rangedWeapon.Item.type=901+n;rangedWeapon.Item.stack=1;rangedWeapon.Item.ModItem=rangedWeapon;caster.inventory[0]=rangedWeapon.Item;
 int cost=rangedWeapon.GetSpiritCost(caster),required=5+n,mask=n==0?3:n==1?7:15;
 caster.State.spiritualEnergy=100;
 for(int stage=0;stage<=8;stage++)for(int flags=0;flags<16;flags++){
  caster.State.cultivationStage=(CultivationStage)stage;Game.hardMode=(flags&1)!=0;Terraria.NPC.downedPlantBoss=(flags&2)!=0;Terraria.NPC.downedGolemBoss=(flags&4)!=0;Terraria.NPC.downedMoonlord=(flags&8)!=0;
  Check(rangedWeapon.CanUseItem(caster)==(stage>=required&&(flags&mask)==mask),"Ranged realm and world gates");
 }
 Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true;caster.State.cultivationStage=(CultivationStage)required;
 caster.State.spiritualEnergy=cost-1;Check(!rangedWeapon.CanUseItem(caster),"Ranged energy gate");
 void RangedShot()=>Packet(0,w=>{w.Write((byte)8);w.Write((byte)0);w.Write(rangedWeapon.Item.type);w.Write(100f);w.Write(0f);});
 Game.netMode=NetmodeID.Server;caster.State.spiritualEnergy=100;caster.State.WeaponShotCooldown=0;foreach(var shot in Game.projectile)shot.active=false;
 RangedShot();RangedShot();Check(Game.projectile.Count(p=>p.active)==1&&caster.State.spiritualEnergy==100-cost,"Ranged server spends once and throttles duplicates");
 Check(Game.projectile.Single(p=>p.active).damage==caster.GetWeaponDamage(rangedWeapon.Item),"Ranged canonical damage");
 foreach(var shot in Game.projectile)shot.active=false;caster.State.WeaponShotCooldown=0;caster.State.spiritualEnergy=100;Terraria.Projectile.AllowSpawn=false;RangedShot();Check(caster.State.spiritualEnergy==100,"Ranged failed spawn rollback");Terraria.Projectile.AllowSpawn=true;
 Game.netMode=NetmodeID.MultiplayerClient;rangedWeapon.Shoot(caster,null,default,default,2,999,99);Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Ranged client only requests shot");
}
foreach(var bolt in new XianXia.Content.Projectiles.MechanismBolt[]{new XianXia.Content.Projectiles.SectMechanismBolt(),new XianXia.Content.Projectiles.HeavenLawBolt(),new XianXia.Content.Projectiles.StarCalamityMechanismBolt()}){
 bolt.SetDefaults();Check(bolt.Projectile.DamageType==Terraria.ModLoader.DamageClass.Ranged&&bolt.Projectile.friendly&&!bolt.Projectile.hostile&&bolt.Projectile.tileCollide&&bolt.Projectile.timeLeft==150&&bolt.Projectile.localNPCHitCooldown==20,"Mechanism projectile native collision and ranged defaults");
 Game.dedServ=true;int lights=Terraria.Lighting.Calls;bolt.AI();Check(Terraria.Lighting.Calls==lights,"Mechanism server skips lighting");
}
var lawBolt=new XianXia.Content.Projectiles.HeavenLawBolt();lawBolt.SetDefaults();lawBolt.Projectile.owner=0;lawBolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));var victim=new Terraria.NPC();lawBolt.OnHitNPC(victim,default,10);Check(victim.LastBuff==Terraria.ID.BuffID.Ichor&&victim.BuffDuration==120,"Heaven law applies bounded native Ichor");
var bouncing=new XianXia.Content.Projectiles.StarCalamityMechanismBolt();bouncing.SetDefaults();bouncing.Projectile.owner=0;bouncing.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));
bouncing.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(0,3);Check(!bouncing.OnTileCollide(new Microsoft.Xna.Framework.Vector2(4,3))&&bouncing.Projectile.velocity.X==-4&&bouncing.Projectile.velocity.Y==3&&bouncing.Projectile.netUpdate,"First wall bounce reflects only blocked axis and syncs");
bouncing.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(-4,0);Check(!bouncing.OnTileCollide(new Microsoft.Xna.Framework.Vector2(-4,3))&&bouncing.Projectile.velocity.Y==-3,"Second floor bounce");
Check(bouncing.OnTileCollide(new Microsoft.Xna.Framework.Vector2(-4,-3))&&bouncing.Projectile.ai[0]==2,"Third collision destroys through native hook without increasing bounce counter");
bouncing.Projectile.ai[0]=0;bouncing.Projectile.velocity=default;Check(!bouncing.OnTileCollide(new Microsoft.Xna.Framework.Vector2(4,3))&&bouncing.Projectile.velocity.X==-4&&bouncing.Projectile.velocity.Y==-3,"Corner reflects both axes");

var cauldron=new XianXia.Content.Items.Weapons.GreenwoodMedicineCauldron {Mod=mod,Name="GreenwoodMedicineCauldron"};cauldron.SetDefaults();cauldron.Item.type=910;cauldron.Item.stack=1;cauldron.Item.ModItem=cauldron;caster.inventory[0]=cauldron.Item;
caster.State.spiritualEnergy=100;caster.State.arrayDeploymentCooldown=0;Array.Clear(caster.ownedProjectileCounts);
for(int stage=0;stage<=8;stage++)for(int flags=0;flags<16;flags++){
 caster.State.cultivationStage=(CultivationStage)stage;Game.hardMode=(flags&1)!=0;Terraria.NPC.downedPlantBoss=(flags&2)!=0;Terraria.NPC.downedGolemBoss=(flags&4)!=0;Terraria.NPC.downedMoonlord=(flags&8)!=0;
 Check(cauldron.CanUseItem(caster)==(stage>=5&&(flags&3)==3),"Medicine cauldron realm and native world gates");
}
Game.hardMode=Terraria.NPC.downedPlantBoss=true;caster.State.cultivationStage=CultivationStage.NascentSoul;
caster.State.spiritualEnergy=31;Check(!cauldron.CanUseItem(caster),"Cauldron insufficient energy");caster.State.spiritualEnergy=100;
caster.State.arrayDeploymentCooldown=1;Check(!cauldron.CanUseItem(caster),"Cauldron obeys shared deployment cooldown");caster.State.arrayDeploymentCooldown=0;
caster.ownedProjectileCounts[cauldron.Item.shoot]=1;Check(!cauldron.CanUseItem(caster),"Cauldron cannot duplicate existing array");Array.Clear(caster.ownedProjectileCounts);
void CauldronShot()=>Packet(0,w=>{w.Write((byte)24);w.Write((byte)0);w.Write(910);w.Write(100f);w.Write(0f);w.Write(caster.State.ResourceRevision);});
Game.netMode=NetmodeID.Server;caster.State.WeaponShotCooldown=0;foreach(var shot in Game.projectile)shot.active=false;
CauldronShot();CauldronShot();Check(Game.projectile.Count(p=>p.active)==1&&caster.State.spiritualEnergy==68&&caster.State.arrayDeploymentCooldown==480,"Cauldron server charges once and starts shared cooldown");
Check(Game.projectile.Single(p=>p.active).damage==caster.GetWeaponDamage(cauldron.Item)&&Game.projectile.Single(p=>p.active).velocity.LengthSquared()==0,"Cauldron server uses canonical damage and stationary deployment");
foreach(var shot in Game.projectile)shot.active=false;Array.Clear(caster.ownedProjectileCounts);caster.State.WeaponShotCooldown=0;caster.State.arrayDeploymentCooldown=0;caster.State.spiritualEnergy=100;Terraria.Projectile.AllowSpawn=false;CauldronShot();Check(caster.State.spiritualEnergy==100&&caster.State.arrayDeploymentCooldown==0,"Cauldron failed spawn rolls back energy and array cooldown");Terraria.Projectile.AllowSpawn=true;
Game.netMode=NetmodeID.MultiplayerClient;cauldron.Shoot(caster,null,default,default,4,999,99);Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Cauldron client only requests deployment");
var medicineField=new XianXia.Content.Projectiles.MedicineCauldronField();medicineField.SetDefaults();medicineField.Projectile.owner=0;medicineField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));medicineField.Projectile.active=true;medicineField.Projectile.damage=87;medicineField.Projectile.knockBack=3;
Check(medicineField.CanDamage()==false&&medicineField.Projectile.timeLeft==300&&!medicineField.Projectile.tileCollide&&medicineField.Projectile.DamageType==Terraria.ModLoader.DamageClass.Magic,"Cauldron field is bounded magic deployment without contact damage");
foreach(var enemy in Game.npc)enemy.active=false;Game.npc[0].active=true;Game.npc[0].Center=new Microsoft.Xna.Framework.Vector2(100,0);caster.Center=medicineField.Projectile.Center=default;
Game.dedServ=true;int medicineLights=Terraria.Lighting.Calls;medicineField.Projectile.ai[0]=59;medicineField.AI();Check(!Game.projectile.Any(p=>p.active)&&medicineField.Projectile.ai[0]==59,"Remote client cannot advance wave clock or spawn spirits");
Game.netMode=NetmodeID.Server;medicineField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));medicineField.AI();Check(Game.projectile.Count(p=>p.active)==2&&Game.projectile.All(p=>!p.active||p.owner==0&&p.damage==87&&p.type==5),"Server wave emits exactly two canonical magic spirits");
Check(Terraria.Lighting.Calls==medicineLights&&medicineField.Projectile.ai[0]==0,"Server wave resets clock without graphical work");
foreach(var shot in Game.projectile)shot.active=false;medicineField.Projectile.ai[0]=0;for(int i=0;i<59;i++)medicineField.AI();Check(!Game.projectile.Any(p=>p.active),"No wave before 60 ticks");medicineField.AI();Check(Game.projectile.Count(p=>p.active)==2,"Wave at 60 ticks");
foreach(var shot in Game.projectile)shot.active=false;Terraria.Collision.Visible=false;medicineField.Projectile.ai[0]=59;medicineField.AI();Check(!Game.projectile.Any(p=>p.active)&&medicineField.Projectile.ai[0]==0,"Blocked line of sight discards wave");Terraria.Collision.Visible=true;
Game.npc[0].Center=new Microsoft.Xna.Framework.Vector2(601,0);medicineField.Projectile.ai[0]=59;medicineField.AI();Check(!Game.projectile.Any(p=>p.active),"Out-of-range target is ignored");
Game.npc[0].Center=new Microsoft.Xna.Framework.Vector2(100,0);Game.npc[0].friendly=true;medicineField.Projectile.ai[0]=59;medicineField.AI();Check(!Game.projectile.Any(p=>p.active),"Friendly NPC cannot be targeted");Game.npc[0].friendly=false;
Game.npc[0].dontTakeDamage=true;medicineField.Projectile.ai[0]=59;medicineField.AI();Check(!Game.projectile.Any(p=>p.active),"Invulnerable NPC cannot be targeted");Game.npc[0].dontTakeDamage=false;
foreach(var enemy in Game.npc)enemy.active=false;medicineField.Projectile.ai[0]=59;medicineField.AI();Game.npc[0].active=true;medicineField.AI();Check(!Game.projectile.Any(p=>p.active)&&medicineField.Projectile.ai[0]==1,"Empty wave cannot stockpile attacks for acquired target");
medicineField.Projectile.owner=-1;medicineField.Projectile.active=true;medicineField.AI();Check(!medicineField.Projectile.active,"Invalid cauldron owner cleanup");medicineField.Projectile.owner=Game.maxPlayers;medicineField.Projectile.active=true;medicineField.AI();Check(!medicineField.Projectile.active,"Upper invalid owner cleanup");
medicineField.Projectile.owner=0;medicineField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));medicineField.Projectile.active=true;caster.dead=true;medicineField.AI();Check(!medicineField.Projectile.active,"Dead owner ends cauldron");caster.dead=false;
medicineField.Projectile.active=true;caster.active=false;medicineField.AI();Check(!medicineField.Projectile.active,"Disconnected owner ends cauldron");caster.active=true;
medicineField.Projectile.active=true;caster.Center=new Microsoft.Xna.Framework.Vector2(1601,0);medicineField.AI();Check(!medicineField.Projectile.active,"Distant owner ends cauldron");caster.Center=default;
medicineField=new XianXia.Content.Projectiles.MedicineCauldronField();medicineField.SetDefaults();medicineField.Projectile.owner=0;medicineField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));medicineField.Projectile.damage=87;medicineField.Projectile.active=true;medicineField.Projectile.ai[0]=59;Game.npc[1].active=true;Game.npc[1].Center=new Microsoft.Xna.Framework.Vector2(-50,0);medicineField.AI();Check(Game.projectile.Count(p=>p.active)==2&&Game.projectile.Where(p=>p.active).All(p=>p.velocity.X<0),"Cauldron prefers nearest visible enemy");
foreach(var shot in Game.projectile)shot.active=false;Game.netMode=NetmodeID.SinglePlayer;medicineField.Projectile.ai[0]=59;medicineField.AI();Check(Game.projectile.Count(p=>p.active)==2,"Single-player authority emits one wave");
foreach(var shot in Game.projectile)shot.active=false;Game.netMode=NetmodeID.Server;Terraria.Projectile.AllowSpawn=false;medicineField.Projectile.ai[0]=59;medicineField.AI();Terraria.Projectile.AllowSpawn=true;medicineField.AI();Check(!Game.projectile.Any(p=>p.active)&&medicineField.Projectile.ai[0]==1,"Failed wave is discarded without immediate catch-up spawn");
var medicineBolt=new XianXia.Content.Projectiles.MedicineSpiritBolt();medicineBolt.SetDefaults();medicineBolt.Projectile.owner=0;medicineBolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));Check(medicineBolt.Projectile.DamageType==Terraria.ModLoader.DamageClass.Magic&&medicineBolt.Projectile.tileCollide&&medicineBolt.Projectile.penetrate==1&&medicineBolt.Projectile.timeLeft==90,"Medicine spirit remains magic with bounded lifetime and terrain collision");medicineBolt.AI();Check(Terraria.Lighting.Calls==medicineLights,"Medicine spirit server skips lighting");Game.dedServ=false;medicineBolt.AI();Check(Terraria.Lighting.Calls==medicineLights+1,"Medicine spirit client retains lighting");

var hammer=new XianXia.Content.Items.Weapons.BlackFurnaceWarhammer {Mod=mod,Name="BlackFurnaceWarhammer"};hammer.SetDefaults();hammer.Item.type=920;hammer.Item.stack=1;hammer.Item.ModItem=hammer;caster.inventory[0]=hammer.Item;caster.State.spiritualEnergy=100;
for(int stage=0;stage<=8;stage++){caster.State.cultivationStage=(CultivationStage)stage;Check(hammer.CanUseItem(caster)==(stage>=2),"Hammer requires Qi Condensation without Hardmode restriction");}
caster.State.cultivationStage=CultivationStage.QiCondensation;caster.State.spiritualEnergy=11;Check(!hammer.CanUseItem(caster),"Hammer rejects insufficient energy");caster.State.spiritualEnergy=100;
void HammerShot()=>Packet(0,w=>{w.Write((byte)8);w.Write((byte)0);w.Write(920);w.Write(100f);w.Write(0f);});
Game.netMode=NetmodeID.Server;caster.State.WeaponShotCooldown=0;caster.State.arrayDeploymentCooldown=0;foreach(var shot in Game.projectile)shot.active=false;Array.Clear(caster.ownedProjectileCounts);
HammerShot();HammerShot();Check(Game.projectile.Count(p=>p.active)==1&&caster.State.spiritualEnergy==88,"Hammer request spends once and throttles repeats");Check(Game.projectile.Single(p=>p.active).damage==caster.GetWeaponDamage(hammer.Item)&&Game.projectile.Single(p=>p.active).type==6,"Hammer uses canonical melee damage and actual projectile type");
foreach(var shot in Game.projectile)shot.active=false;caster.State.spiritualEnergy=100;caster.State.WeaponShotCooldown=0;Terraria.Projectile.AllowSpawn=false;HammerShot();Check(caster.State.spiritualEnergy==100,"Hammer failed creation refunds resource");Terraria.Projectile.AllowSpawn=true;
Game.netMode=NetmodeID.MultiplayerClient;hammer.Shoot(caster,null,default,default,6,999,99);Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Hammer client cannot fire or spend independently");
var thrownHammer=new XianXia.Content.Projectiles.FurnaceHammerProjectile();thrownHammer.SetDefaults();thrownHammer.Projectile.owner=0;thrownHammer.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));thrownHammer.Projectile.damage=59;thrownHammer.Projectile.knockBack=9;
Check(thrownHammer.Projectile.DamageType==Terraria.ModLoader.DamageClass.Melee&&thrownHammer.Projectile.penetrate==1&&thrownHammer.Projectile.tileCollide&&thrownHammer.Projectile.timeLeft==90,"Hammer native melee collision and bounded lifetime");
Game.dedServ=true;int hammerLights=Terraria.Lighting.Calls;thrownHammer.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(9,0);thrownHammer.AI();Check(thrownHammer.Projectile.velocity.Y==0.25f&&thrownHammer.Projectile.rotation>0,"Hammer has gravity and spins along travel direction");for(int i=0;i<1000;i++)thrownHammer.AI();Check(thrownHammer.Projectile.velocity.Y==12&&Terraria.Lighting.Calls==hammerLights,"Hammer gravity caps and dedicated server renders no lighting");
thrownHammer.Projectile.rotation=0;thrownHammer.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(-9,0);thrownHammer.AI();Check(thrownHammer.Projectile.rotation<0,"Hammer reverse-direction spin");
thrownHammer.OnKill(10);Check(!Game.projectile.Any(p=>p.active),"Client destruction cannot duplicate impact");Game.netMode=NetmodeID.Server;thrownHammer.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));thrownHammer.OnKill(10);Check(Game.projectile.Count(p=>p.active)==1&&Game.projectile.Single(p=>p.active).type==7&&Game.projectile.Single(p=>p.active).damage==29&&Game.projectile.Single(p=>p.active).owner==0,"Server creates one impact with half canonical parent damage");
foreach(var shot in Game.projectile)shot.active=false;Game.netMode=NetmodeID.SinglePlayer;var singleThrownHammer=new XianXia.Content.Projectiles.FurnaceHammerProjectile();singleThrownHammer.SetDefaults();singleThrownHammer.Projectile.owner=0;singleThrownHammer.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));singleThrownHammer.Projectile.damage=59;singleThrownHammer.OnKill(0);Check(Game.projectile.Count(p=>p.active)==1,"Single-player destruction creates one impact");foreach(var shot in Game.projectile)shot.active=false;Game.netMode=NetmodeID.Server;
thrownHammer.Projectile.owner=-1;thrownHammer.OnKill(0);thrownHammer.Projectile.owner=Game.maxPlayers;thrownHammer.OnKill(0);Check(!Game.projectile.Any(p=>p.active),"Impact rejects invalid owner bounds");thrownHammer.Projectile.owner=0;thrownHammer.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));caster.dead=true;thrownHammer.OnKill(0);caster.dead=false;caster.active=false;thrownHammer.OnKill(0);caster.active=true;Check(!Game.projectile.Any(p=>p.active),"No free impact after owner death or disconnect");
Terraria.Projectile.AllowSpawn=false;thrownHammer.OnKill(0);Terraria.Projectile.AllowSpawn=true;Check(!Game.projectile.Any(p=>p.active),"Impact spawn failure does not create fallback duplicates");
var impact=new XianXia.Content.Projectiles.FurnaceImpactBurst();impact.SetDefaults();impact.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));Game.npc[0]=new Terraria.NPC{active=true,life=100};Check(impact.Projectile.DamageType==Terraria.ModLoader.DamageClass.Melee&&impact.Projectile.width==96&&impact.Projectile.height==96&&impact.Projectile.usesLocalNPCImmunity&&impact.Projectile.localNPCHitCooldown==-1,"Melee impact uses bounded area and per-projectile single-hit immunity");
Check(impact.CanDamage()==null,"Impact starts damaging");impact.Projectile.timeLeft=9;Check(impact.CanDamage()==null,"Impact second tick remains damaging");impact.Projectile.timeLeft=8;Check(impact.CanDamage()==false,"Impact later visual frames cannot damage");
Terraria.Collision.Visible=false;Check(impact.CanHitNPC(Game.npc[0])==false,"Impact rejects wall-separated targets");Terraria.Collision.Visible=true;Check(impact.CanHitNPC(Game.npc[0])==null,"Impact leaves visible targets to native hitbox checks");impact.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(3,3);impact.AI();Check(impact.Projectile.velocity.LengthSquared()==0&&Terraria.Lighting.Calls==hammerLights,"Impact stays stationary and server skips lighting");Game.dedServ=false;impact.AI();Check(Terraria.Lighting.Calls==hammerLights+1,"Impact retains client lighting");

var talismanBow=new XianXia.Content.Items.Weapons.TalismanCrossbow {Mod=mod,Name="TalismanCrossbow"};talismanBow.SetDefaults();talismanBow.Item.type=930;talismanBow.Item.stack=1;talismanBow.Item.ModItem=talismanBow;
var talismanArrow=new XianXia.Content.Items.Weapons.CinnabarTalismanArrow();talismanArrow.SetDefaults();
Check(talismanBow.Item.useAmmo==Terraria.ID.AmmoID.Arrow&&talismanBow.Item.DamageType==Terraria.ModLoader.DamageClass.Ranged&&talismanBow.Item.shoot==Terraria.ID.ProjectileID.WoodenArrowFriendly,"Talisman crossbow delegates native arrow selection and damage");
Check(talismanArrow.Item.ammo==talismanBow.Item.useAmmo&&talismanArrow.Item.consumable&&talismanArrow.Item.maxStack==9999&&talismanArrow.Item.DamageType==Terraria.ModLoader.DamageClass.Ranged,"Cinnabar ammunition matches native bow ammo category");
caster.inventory[0]=talismanBow.Item;caster.State.spiritualEnergy=100;caster.State.WeaponShotCooldown=0;Game.netMode=NetmodeID.Server;foreach(var shot in Game.projectile)shot.active=false;
Packet(0,w=>{w.Write((byte)8);w.Write((byte)0);w.Write(930);w.Write(100f);w.Write(0f);});Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active)&&caster.State.WeaponShotCooldown==0,"Native ammo bow cannot bypass arrow consumption using spirit shot packet");
var cinnabarArrow=new XianXia.Content.Projectiles.CinnabarArrowProjectile();cinnabarArrow.SetDefaults();cinnabarArrow.Projectile.owner=0;cinnabarArrow.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));
Check(cinnabarArrow.Projectile.arrow&&cinnabarArrow.Projectile.DamageType==Terraria.ModLoader.DamageClass.Ranged&&cinnabarArrow.Projectile.penetrate==2&&cinnabarArrow.Projectile.tileCollide&&cinnabarArrow.Projectile.timeLeft==180,"Cinnabar shot has arrow compatibility and bounded penetration/lifetime");
Check(cinnabarArrow.Projectile.usesLocalNPCImmunity&&cinnabarArrow.Projectile.localNPCHitCooldown==-1,"Cinnabar arrow cannot repeatedly hit one NPC");
Game.dedServ=true;int arrowLights=Terraria.Lighting.Calls;cinnabarArrow.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(10,0);for(int i=0;i<19;i++)cinnabarArrow.AI();Check(cinnabarArrow.Projectile.velocity.Y==0&&cinnabarArrow.Projectile.ai[0]==19,"Arrow initial straight flight before gravity");cinnabarArrow.AI();Check(cinnabarArrow.Projectile.velocity.Y==0.1f&&cinnabarArrow.Projectile.ai[0]==20,"Arrow gravity starts at twenty ticks");
for(int i=0;i<10000;i++)cinnabarArrow.AI();Check(cinnabarArrow.Projectile.ai[0]==20&&cinnabarArrow.Projectile.velocity.Y==12&&Terraria.Lighting.Calls==arrowLights,"Arrow age/gravity bounded and server avoids lighting");
var burningTarget=new Terraria.NPC();cinnabarArrow.OnHitNPC(burningTarget,default,40);Check(burningTarget.LastBuff==Terraria.ID.BuffID.OnFire3&&burningTarget.BuffDuration==120,"Cinnabar arrow applies two-second native burning");Game.dedServ=false;cinnabarArrow.AI();Check(Terraria.Lighting.Calls==arrowLights+1,"Arrow client retains lighting");

var wardSeal=new XianXia.Content.Items.Weapons.HeavenTabletWardSeal {Mod=mod,Name="HeavenTabletWardSeal"};wardSeal.SetDefaults();wardSeal.Item.type=940;wardSeal.Item.stack=1;wardSeal.Item.ModItem=wardSeal;caster.inventory[0]=wardSeal.Item;caster.State.spiritualEnergy=100;
for(int stage=0;stage<=8;stage++)for(int flags=0;flags<16;flags++){
 caster.State.cultivationStage=(CultivationStage)stage;Game.hardMode=(flags&1)!=0;Terraria.NPC.downedPlantBoss=(flags&2)!=0;Terraria.NPC.downedGolemBoss=(flags&4)!=0;Terraria.NPC.downedMoonlord=(flags&8)!=0;
 Check(wardSeal.CanUseItem(caster)==(stage>=6&&(flags&7)==7),"Ward seal requires realm and Golem world progression");
}
Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=true;caster.State.cultivationStage=CultivationStage.SpiritSevering;caster.State.spiritualEnergy=27;Check(!wardSeal.CanUseItem(caster),"Ward seal energy gate");
void WardShot()=>Packet(0,w=>{w.Write((byte)8);w.Write((byte)0);w.Write(940);w.Write(100f);w.Write(0f);});
Game.netMode=NetmodeID.Server;caster.State.spiritualEnergy=100;caster.State.WeaponShotCooldown=0;foreach(var shot in Game.projectile)shot.active=false;Array.Clear(caster.ownedProjectileCounts);
WardShot();WardShot();Check(Game.projectile.Count(p=>p.active)==1&&caster.State.spiritualEnergy==72,"Ward seal charges once and throttles duplicates");Check(Game.projectile.Single(p=>p.active).damage==caster.GetWeaponDamage(wardSeal.Item)&&Game.projectile.Single(p=>p.active).type==8,"Ward seal uses canonical melee damage");
foreach(var shot in Game.projectile)shot.active=false;caster.State.spiritualEnergy=100;caster.State.WeaponShotCooldown=0;Terraria.Projectile.AllowSpawn=false;WardShot();Check(caster.State.spiritualEnergy==100,"Ward seal failed spawn rollback");Terraria.Projectile.AllowSpawn=true;Game.netMode=NetmodeID.MultiplayerClient;wardSeal.Shoot(caster,null,default,default,8,999,99);Check(caster.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Ward client only requests casting");
var flyingWard=new XianXia.Content.Projectiles.HeavenTabletWardProjectile {Mod=mod};flyingWard.SetDefaults();flyingWard.Projectile.owner=0;flyingWard.Projectile.active=true;flyingWard.Projectile.Center=new Microsoft.Xna.Framework.Vector2(100,0);flyingWard.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(7,0);caster.Center=default;Game.netMode=NetmodeID.Server;Game.dedServ=true;flyingWard.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(caster));int wardLights=Terraria.Lighting.Calls;
Check(flyingWard.Projectile.DamageType==Terraria.ModLoader.DamageClass.Melee&&flyingWard.Projectile.penetrate==3&&flyingWard.Projectile.timeLeft==120&&flyingWard.Projectile.localNPCHitCooldown==20,"Ward bounded native melee defaults");
for(int i=0;i<29;i++)flyingWard.AI();Check(flyingWard.Projectile.tileCollide&&flyingWard.Projectile.velocity.X==7&&flyingWard.Projectile.ai[0]==29,"Ward outgoing phase lasts twenty-nine ticks");flyingWard.AI();Check(!flyingWard.Projectile.tileCollide&&flyingWard.Projectile.velocity.X==-12&&flyingWard.Projectile.ai[0]==30,"Ward returns at thirty ticks with bounded speed");
for(int i=0;i<10000;i++)flyingWard.AI();Check(flyingWard.Projectile.ai[0]==30&&Terraria.Lighting.Calls==wardLights,"Ward phase counter is bounded and server skips lighting");
flyingWard.Projectile.ai[0]=0;flyingWard.Projectile.tileCollide=true;Check(!flyingWard.OnTileCollide(new Microsoft.Xna.Framework.Vector2(7,0))&&flyingWard.Projectile.ai[0]==30&&!flyingWard.Projectile.tileCollide&&flyingWard.Projectile.netUpdate,"Terrain collision starts synchronized return");
Terraria.Collision.Visible=false;Check(flyingWard.CanHitNPC(Game.npc[0])==false,"Ward rejects wall-separated hits");Terraria.Collision.Visible=true;Check(flyingWard.CanHitNPC(Game.npc[0])==null,"Ward visible hit defers to native collision");
flyingWard.Projectile.Center=default;Game.netMode=NetmodeID.MultiplayerClient;flyingWard.AI();Check(flyingWard.Projectile.active,"Client waits for authoritative return cleanup");Game.netMode=NetmodeID.Server;Game.myPlayer=255;int wardKills=Terraria.NetMessage.Broadcasts;flyingWard.AI();Check(!flyingWard.Projectile.active,"Server ends ward when it reaches owner");Check(Terraria.NetMessage.Broadcasts==wardKills+1,"Server explicitly broadcasts native player-owned ward destruction");
flyingWard.Projectile.Center=new Microsoft.Xna.Framework.Vector2(100,0);
foreach(int invalidOwner in new[]{-1,Game.maxPlayers}){flyingWard.Projectile.owner=invalidOwner;flyingWard.Projectile.active=true;flyingWard.AI();Check(!flyingWard.Projectile.active&&flyingWard.CanHitNPC(Game.npc[0])==false,"Ward invalid owner cleanup and hit guard");}
flyingWard.Projectile.owner=0;flyingWard.Projectile.active=true;caster.dead=true;flyingWard.AI();Check(!flyingWard.Projectile.active,"Dead owner ends ward");caster.dead=false;caster.active=false;flyingWard.Projectile.active=true;flyingWard.AI();Check(!flyingWard.Projectile.active,"Disconnected owner ends ward");caster.active=true;caster.Center=new Microsoft.Xna.Framework.Vector2(1800,0);flyingWard.Projectile.active=true;flyingWard.AI();Check(!flyingWard.Projectile.active,"Distant owner ends ward");caster.Center=default;
var wardPlayer=new XianXia.Common.Players.HeavenTabletWardPlayer {Player=caster};caster.ownedProjectileCounts[8]=2;
void CreateGuardFixture(int slot,float distance){var logic=new XianXia.Content.Projectiles.HeavenTabletWardProjectile();logic.SetDefaults();var p=logic.Projectile;p.active=true;p.type=8;p.owner=0;p.Center=new Microsoft.Xna.Framework.Vector2(distance,0);p.ModProjectile=logic;Game.projectile[slot]=p;logic.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(caster));}
CreateGuardFixture(0,160);CreateGuardFixture(1,20);
for(int mode=0;mode<=2;mode++){Game.netMode=mode;caster.statDefense=10;wardPlayer.PostUpdateEquips();Check(caster.statDefense==16,"Ward equipment bonus recomputes without stacking on every peer");}
Game.projectile[1].active=false;Game.projectile[0].Center=new Microsoft.Xna.Framework.Vector2(161,0);caster.statDefense=10;wardPlayer.PostUpdateEquips();Check(caster.statDefense==10,"Ward defense ends beyond guard radius");Game.projectile[0].Center=new Microsoft.Xna.Framework.Vector2(160,0);
Terraria.Collision.Visible=false;wardPlayer.PostUpdateEquips();Check(caster.statDefense==10,"Wall-separated ward cannot guard owner");Terraria.Collision.Visible=true;
Game.projectile[0].owner=1;wardPlayer.PostUpdateEquips();Check(caster.statDefense==10,"Other player's ward cannot grant defense");Game.projectile[0].owner=0;
caster.inventory[0]=talismanBow.Item;wardPlayer.PostUpdateEquips();Check(caster.statDefense==10,"Switching held weapon removes ward benefit");caster.inventory[0]=wardSeal.Item;
caster.dead=true;wardPlayer.PostUpdateEquips();caster.dead=false;Check(caster.statDefense==10,"Dead player gains no ward defense");caster.active=false;wardPlayer.PostUpdateEquips();caster.active=true;Check(caster.statDefense==10,"Inactive player gains no ward defense");
Game.projectile[0].active=false;wardPlayer.PostUpdateEquips();Check(caster.statDefense==10,"Expired ward gains no defense");

// Exercise native hook boundaries with the actual server sentinel and real mod type.
var relay=new XianXia.Common.Systems.ServerPlayerProjectileSync();Game.netMode=NetmodeID.Server;Game.myPlayer=255;
var relayProjectile=new Terraria.Projectile {active=true,owner=0,identity=321,whoAmI=3,ModProjectile=new XianXia.Content.Projectiles.MedicineCauldronField {Mod=mod},netUpdate=true};
{
    var saved = Game.projectile[3];
    var original = relayProjectile.ModProjectile;
    Game.projectile[3] = relayProjectile;
    var guard = new CultivationNetworkingSystem();
    bool BlockRemoval(int sender, byte[] data, byte kind = Terraria.ID.MessageID.KillProjectile)
    {
        using var stream = new MemoryStream(data);
        stream.Position = 1;
        BinaryReader input = new(stream);
        bool blocked = guard.HijackGetData(ref kind, ref input, sender);
        Check(stream.Position == 1, "Native reader offset preserved across removal inspection");
        return blocked;
    }
    byte[] removal = { 29, 65, 1, 0 };
    foreach (var field in new ModProjectile[] { original, new XianXia.Content.Projectiles.GreenwoodArrayField(),
        new XianXia.Content.Projectiles.ThunderTalismanArray() })
    {
        relayProjectile.ModProjectile = field;
        Check(BlockRemoval(0, removal) && BlockRemoval(0, new byte[] { 29, 65, 1, 1 }) && relayProjectile.active,
            "Field expiry belongs to the server even when the payload claims another owner");
        Check(!BlockRemoval(1, removal) && !BlockRemoval(-1, removal) && !BlockRemoval(Game.maxPlayers, removal)
            && !BlockRemoval(0, new byte[] { 29, 3, 0, 0 }) && !BlockRemoval(0, removal[..3])
            && !BlockRemoval(0, removal, Terraria.ID.MessageID.SyncProjectile), "Unrelated packets retain native handling");
        Game.netMode = NetmodeID.MultiplayerClient;
        Check(!BlockRemoval(0, removal), "Client accepts authoritative field removal");
        Game.netMode = NetmodeID.Server;
        relayProjectile.active = false;
        Check(!BlockRemoval(0, removal), "Inactive slot cannot intercept removal after reuse");
        relayProjectile.active = true;
    }
    relayProjectile.ModProjectile = new XianXia.Content.Projectiles.MinorThunderboltProjectile();
    Check(!BlockRemoval(0, removal), "Child lightning retains native removal");
    relayProjectile.ModProjectile = null;
    Check(!BlockRemoval(0, removal), "Vanilla projectile retains native removal");
    relayProjectile.ModProjectile = original;
    Game.projectile[3] = saved;
}
int relayMessages=Terraria.NetMessage.Sent.Count;relay.OnSpawn(relayProjectile,null);Check(Terraria.NetMessage.Sent.Count==relayMessages+1&&Terraria.NetMessage.Sent.Last()==(Terraria.ID.MessageID.SyncProjectile,3,0f)&&!relayProjectile.netUpdate,"Server-created player-owned mod projectile broadcasts exact native slot once");
relay.PostAI(relayProjectile);Check(Terraria.NetMessage.Sent.Count==relayMessages+1,"Unchanged projectile is not broadcast every tick");relayProjectile.netUpdate=true;relay.PostAI(relayProjectile);Check(Terraria.NetMessage.Sent.Count==relayMessages+2&&!relayProjectile.netUpdate,"Server sends dirty state even though projectile belongs to a player");
relay.OnKill(relayProjectile,100);Check(Terraria.NetMessage.Sent.Last()==(Terraria.ID.MessageID.KillProjectile,321,0f),"Relay destruction uses identity plus owner rather than native array slot");
for(int mode=0;mode<=1;mode++){Game.netMode=mode;relayProjectile.netUpdate=true;int count=Terraria.NetMessage.Sent.Count;relay.OnSpawn(relayProjectile,null);relay.PostAI(relayProjectile);relay.OnKill(relayProjectile,100);Check(Terraria.NetMessage.Sent.Count==count&&relayProjectile.netUpdate,"Single-player and clients retain their native owner sync path");}
Game.netMode=NetmodeID.Server;
foreach(int excludedOwner in new[]{-1,Game.maxPlayers,255}){relayProjectile.owner=excludedOwner;relayProjectile.netUpdate=true;int count=Terraria.NetMessage.Sent.Count;relay.OnSpawn(relayProjectile,null);relay.PostAI(relayProjectile);relay.OnKill(relayProjectile,100);Check(Terraria.NetMessage.Sent.Count==count&&relayProjectile.netUpdate,"Invalid and server-owned projectiles keep native behavior");}
relayProjectile.owner=0;relayProjectile.ModProjectile=null;int excludedMessages=Terraria.NetMessage.Sent.Count;relay.OnSpawn(relayProjectile,null);relay.PostAI(relayProjectile);relay.OnKill(relayProjectile,100);Check(Terraria.NetMessage.Sent.Count==excludedMessages,"Vanilla projectile traffic is not intercepted");
relayProjectile.ModProjectile=new XianXia.Content.Projectiles.MedicineCauldronField {Mod=new Terraria.ModLoader.Mod()};relay.OnSpawn(relayProjectile,null);relay.PostAI(relayProjectile);relay.OnKill(relayProjectile,100);Check(Terraria.NetMessage.Sent.Count==excludedMessages,"Other mods keep their own networking behavior");
relayProjectile.ModProjectile=new XianXia.Content.Projectiles.MedicineCauldronField {Mod=mod};relayProjectile.active=false;relay.OnSpawn(relayProjectile,null);relay.PostAI(relayProjectile);Check(Terraria.NetMessage.Sent.Count==excludedMessages,"Inactive projectiles cannot send creation or dirty-state packets");
relayProjectile.active=true;relayProjectile.Kill();Check(!relayProjectile.active&&Terraria.NetMessage.Sent.Count==excludedMessages+1,"Native destruction hook broadcasts once");relayProjectile.Kill();Check(Terraria.NetMessage.Sent.Count==excludedMessages+1,"Repeated cleanup of inactive projectile sends no second death packet");
medicineField.Mod=mod;medicineField.Projectile.active=true;medicineField.Projectile.identity=555;medicineField.Projectile.owner=0;medicineField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));caster.dead=true;medicineField.AI();caster.dead=false;Check(!medicineField.Projectile.active&&Terraria.NetMessage.Sent.Last()==(Terraria.ID.MessageID.KillProjectile,555,0f),"Medicine field owner-death cleanup broadcasts through global native hook");
var joinField=new XianXia.Content.Projectiles.MedicineCauldronField();joinField.SetDefaults();Check(joinField.Projectile.netImportant,"Medicine field is included in native late-join projectile sync");Game.myPlayer=0;

Game.myPlayer=255;Game.netMode=NetmodeID.Server;Game.dedServ=true;caster.Center=default;caster.active=true;caster.dead=false;
foreach(var legacyArray in new Terraria.ModLoader.ModProjectile[]{new XianXia.Content.Projectiles.GreenwoodArrayField {Mod=mod},new XianXia.Content.Projectiles.ThunderTalismanArray {Mod=mod}}){
 legacyArray.SetDefaults();legacyArray.Projectile.owner=0;legacyArray.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));legacyArray.Projectile.Center=default;legacyArray.Projectile.active=true;
 Check(legacyArray.CanDamage()==null&&legacyArray.Projectile.netImportant&&legacyArray.Projectile.DamageType==Terraria.ModLoader.DamageClass.Magic,"Living legacy array retains native magic damage and late-join defaults");
 foreach(int badOwner in new[]{-1,Game.maxPlayers}){legacyArray.Projectile.owner=badOwner;legacyArray.Projectile.active=true;legacyArray.AI();Check(!legacyArray.Projectile.active&&legacyArray.CanDamage()==false,"Legacy array rejects invalid owner bounds without indexing player");}
 legacyArray.Projectile.owner=0;legacyArray.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));legacyArray.Projectile.active=true;caster.dead=true;int killedBefore=Terraria.NetMessage.Sent.Count;legacyArray.AI();Check(!legacyArray.Projectile.active&&legacyArray.CanDamage()==false&&Terraria.NetMessage.Sent.Count==killedBefore+1,"Server kills and broadcasts dead-owner legacy array");caster.dead=false;
 legacyArray.Projectile.active=true;caster.active=false;legacyArray.AI();Check(!legacyArray.Projectile.active,"Disconnected owner ends legacy array");caster.active=true;
 legacyArray.Projectile.active=true;legacyArray.Projectile.Center=new Microsoft.Xna.Framework.Vector2(1601,0);legacyArray.AI();Check(!legacyArray.Projectile.active&&legacyArray.CanDamage()==false,"Legacy array ends beyond owner leash");
 legacyArray.Projectile.active=true;legacyArray.Projectile.Center=new Microsoft.Xna.Framework.Vector2(1600,0);var boundaryArray=(Terraria.ModLoader.ModProjectile)Activator.CreateInstance(legacyArray.GetType());boundaryArray.SetDefaults();boundaryArray.Projectile.owner=0;boundaryArray.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));boundaryArray.Projectile.Center=new(1600,0);Check(boundaryArray.CanDamage()==null,"Legacy array leash includes exact boundary");
 Game.netMode=NetmodeID.MultiplayerClient;caster.dead=true;legacyArray.AI();Check(legacyArray.Projectile.active&&legacyArray.CanDamage()==false,"Client disables orphan damage and awaits native server death message");caster.dead=false;Game.netMode=NetmodeID.Server;
}
var recoveryField=new XianXia.Content.Projectiles.GreenwoodArrayField {Mod=mod};recoveryField.SetDefaults();recoveryField.Projectile.owner=0;recoveryField.Projectile.active=true;recoveryField.Projectile.Center=default;
caster.State=new XianXia.Common.Players.XianXiaPlayer {spiritualEnergy=10,maxSpiritualEnergy=40};caster.statLife=50;caster.statLifeMax2=100;Game.player[1].statLife=50;recoveryField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));
int recoveryLights=Terraria.Lighting.Calls;Game.GameUpdateCount=59;recoveryField.AI();Check(caster.statLife==50&&caster.State.spiritualEnergy==10,"Greenwood recovery waits for sixty-tick boundary");Game.GameUpdateCount=60;recoveryField.AI();Check(caster.statLife==51&&caster.State.spiritualEnergy==11&&Game.player[1].statLife==50,"Server recovery restores one life and energy only to intersecting owner");
var overlapField=new XianXia.Content.Projectiles.GreenwoodArrayField {Mod=mod};overlapField.SetDefaults();overlapField.Projectile.owner=0;overlapField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));overlapField.AI();Check(caster.statLife==51&&caster.State.spiritualEnergy==11,"Overlapping greenwood fields share per-player recovery limit");
Game.GameUpdateCount=120;caster.Center=new Microsoft.Xna.Framework.Vector2(200,0);recoveryField.AI();Check(caster.statLife==51&&caster.State.spiritualEnergy==11,"Outside field cannot recover resources");caster.Center=default;
Game.netMode=NetmodeID.MultiplayerClient;recoveryField.AI();Check(caster.statLife==51&&caster.State.spiritualEnergy==11,"Client cannot grant independent recovery");Game.netMode=NetmodeID.SinglePlayer;recoveryField.AI();Check(caster.statLife==52&&caster.State.spiritualEnergy==12,"Single-player recovery retains native heal behavior");
Game.GameUpdateCount=180;caster.statLife=100;caster.State.spiritualEnergy=40;recoveryField.AI();Check(caster.statLife==100&&caster.State.spiritualEnergy==40,"Recovery cannot overflow life or energy limits");Check(Terraria.Lighting.Calls==recoveryLights,"Dedicated server greenwood field never renders lighting");
Game.netMode=NetmodeID.Server;foreach(var shot in Game.projectile)shot.active=false;Array.Clear(caster.ownedProjectileCounts);
var lightningField=new XianXia.Content.Projectiles.ThunderTalismanArray {Mod=mod};lightningField.SetDefaults();lightningField.Projectile.owner=0;lightningField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));lightningField.Projectile.active=true;lightningField.Projectile.damage=101;int lightningLights=Terraria.Lighting.Calls;
for(int life=240;life>0;life--){lightningField.Projectile.timeLeft=life;lightningField.AI();}
Check(Game.projectile.Count(p=>p.active)==5&&Game.projectile.Where(p=>p.active).All(p=>p.owner==0&&p.damage==50&&p.type==10&&p.velocity.Y==13),"Thunder field retains five authoritative half-damage lightning waves over its lifetime");
Check(Terraria.Lighting.Calls==lightningLights,"Dedicated thunder field renders no lighting");foreach(var shot in Game.projectile)shot.active=false;Game.netMode=NetmodeID.MultiplayerClient;lightningField.Projectile.timeLeft=225;lightningField.AI();Check(!Game.projectile.Any(p=>p.active),"Client cannot duplicate lightning waves");
Game.netMode=NetmodeID.Server;caster.dead=true;lightningField.Projectile.active=true;lightningField.AI();Check(!Game.projectile.Any(p=>p.active)&&!lightningField.Projectile.active,"Dead owner cannot release a final free lightning wave");caster.dead=false;
var inheritedBolt=new XianXia.Content.Projectiles.MinorThunderboltProjectile();inheritedBolt.SetDefaults();inheritedBolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile {DamageType=Terraria.ModLoader.DamageClass.Melee}));Check(inheritedBolt.Projectile.DamageType==Terraria.ModLoader.DamageClass.Melee,"Shared bolt inherits melee from sword case");
inheritedBolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(lightningField.Projectile));Check(inheritedBolt.Projectile.DamageType==Terraria.ModLoader.DamageClass.Magic,"Shared bolt inherits magic from thunder field");inheritedBolt.AI();Check(Terraria.Lighting.Calls==lightningLights,"Shared bolt avoids dedicated-server lighting");Game.dedServ=false;inheritedBolt.AI();Check(Terraria.Lighting.Calls==lightningLights+1,"Shared bolt retains client lighting");Game.myPlayer=0;

Console.WriteLine($"Networking/artificing/skills/routes/Dao regression passed: {assertions} assertions. Engine boundaries are stubbed; live multiplayer remains required.");

// Actual recovery ModItem hooks plus production server inventory transaction.
Game.netMode=NetmodeID.Server;Game.myPlayer=255;
var recoveryPlayer=Game.player[0];recoveryPlayer.active=true;recoveryPlayer.dead=false;recoveryPlayer.noItems=recoveryPlayer.CCed=false;recoveryPlayer.selectedItem=0;
recoveryPlayer.State.NetworkInitialized=true;recoveryPlayer.State.discoveredSpiritualEnergy=true;recoveryPlayer.State.maxSpiritualEnergy=200;
var realPill=new XianXia.Content.Items.Materials.QiRecoveryPill{Mod=mod,Name="QiRecoveryPill"};realPill.SetDefaults();realPill.Item.type=951;realPill.Item.stack=10;realPill.Item.ModItem=realPill;recoveryPlayer.inventory[0]=realPill.Item;
foreach(var recoveryQuality in new[]{PillQuality.Coarse,PillQuality.Standard,PillQuality.Fine,PillQuality.Spirit}){
 recoveryPlayer.buffTime= new int[22];recoveryPlayer.State.spiritualEnergy=0;recoveryPlayer.State.spiritPressure=95;recoveryPlayer.State.ProgressionItemCooldown=0;
 realPill.Item.GetGlobalItem<PillQualitySystem>().LoadData(realPill.Item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)recoveryQuality},{"crafted",true}});
 int stack=realPill.Item.stack;
 Check(realPill.CanUseItem(recoveryPlayer),"Actual pill usable with missing energy");
 CultivationItemTransactions.HandleRequest(recoveryPlayer,0,951);
 Check(realPill.Item.stack==stack-1&&recoveryPlayer.State.spiritualEnergy==PillQualityRules.Scale(40,recoveryQuality)+PillQualityRules.BonusEnergy(recoveryQuality),"Actual graded recovery and quality bonus execute once");
 Check(recoveryPlayer.State.spiritPressure==100&&recoveryPlayer.buffTime[2]==1800,"Actual fixed pressure clamp and cooldown across qualities");
 recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,951);
 Check(realPill.Item.stack==stack-1,"Actual cooldown rejects without consuming");
}
recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.spiritualEnergy=198;recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,951);
Check(recoveryPlayer.State.spiritualEnergy==200,"Actual recovery and extra bonus clamp to energy maximum");
recoveryPlayer.buffTime=new int[22];Check(!realPill.CanUseItem(recoveryPlayer),"Actual full-energy rejection");
recoveryPlayer.State.spiritualEnergy=0;recoveryPlayer.State.discoveredSpiritualEnergy=false;Check(!realPill.CanUseItem(recoveryPlayer),"Actual unawakened rejection");recoveryPlayer.State.discoveredSpiritualEnergy=true;
int noEffectEnergy=recoveryPlayer.State.spiritualEnergy;realPill.UseItem(recoveryPlayer);Check(recoveryPlayer.State.spiritualEnergy==noEffectEnergy,"Replicated server use hook does not bypass transaction");
Game.netMode=NetmodeID.MultiplayerClient;Game.myPlayer=0;int oldStack=realPill.Item.stack;int beforeRecoveryPackets=ModPacket.Sent.Count;realPill.UseItem(recoveryPlayer);
Check(recoveryPlayer.State.spiritualEnergy==noEffectEnergy&&realPill.Item.stack==oldStack&&!new CultivationItemTransactions().ConsumeItem(realPill.Item,recoveryPlayer),"Client requests without restoring or consuming");
Check(ModPacket.Sent.Count==beforeRecoveryPackets+1&&ModPacket.Sent.Last().Data[0]==5,"Actual client pill sends canonical inventory request");
recoveryPlayer.dead=true;Check(!realPill.CanUseItem(recoveryPlayer),"Dead owner cannot use recovery pill");recoveryPlayer.dead=false;recoveryPlayer.active=false;Check(!realPill.CanUseItem(recoveryPlayer),"Inactive owner cannot use recovery pill");recoveryPlayer.active=true;
Game.netMode=NetmodeID.SinglePlayer;recoveryPlayer.State.spiritPressure=0;recoveryPlayer.buffTime=new int[22];realPill.UseItem(recoveryPlayer);
Check(recoveryPlayer.State.spiritualEnergy==76&&recoveryPlayer.State.spiritPressure==10&&recoveryPlayer.buffTime[2]==1800&&recoveryPlayer.buffTime[1]==1200,"Actual singleplayer ModItem applies stored spirit primary and one quality bonus after effects, pressure and cooldown");
// Actual defensive pill and effect hooks, sharing the recovery fatigue.
var guardPill=new XianXia.Content.Items.Materials.FurnaceGuardPill{Mod=mod,Name="FurnaceGuardPill"};guardPill.SetDefaults();guardPill.Item.type=952;guardPill.Item.stack=10;guardPill.Item.ModItem=guardPill;recoveryPlayer.inventory[0]=guardPill.Item;
Game.netMode=NetmodeID.Server;Game.myPlayer=255;recoveryPlayer.buffTime=new int[22];
Check(CultivationItemTransactions.IsProgressionItem(guardPill.Item)&&PillQualitySystem.IsPill(guardPill.Item),"Guard pill joins transaction and stored-quality paths");
recoveryPlayer.State.cultivationStage=CultivationStage.QiAwakening;Check(!guardPill.CanUseItem(recoveryPlayer),"Guard pill requires Qi Condensation");recoveryPlayer.State.cultivationStage=CultivationStage.QiCondensation;
foreach(var guardQuality in new[]{PillQuality.Coarse,PillQuality.Standard,PillQuality.Fine,PillQuality.Spirit}){
 recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.ProgressionItemCooldown=0;
 guardPill.Item.GetGlobalItem<PillQualitySystem>().LoadData(guardPill.Item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)guardQuality},{"crafted",true}});
 int stack=guardPill.Item.stack;Check(guardPill.CanUseItem(recoveryPlayer),"Guard pill eligible before dosing");CultivationItemTransactions.HandleRequest(recoveryPlayer,0,952);
 Check(guardPill.Item.stack==stack-1&&recoveryPlayer.buffTime[3]==PillQualityRules.Scale(3600,guardQuality)&&recoveryPlayer.buffTime[2]==1800,"Guard duration is graded, fatigue fixed and one consumed");
 recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,952);Check(guardPill.Item.stack==stack-1,"Active guard pill cannot be refreshed or double consumed");
 recoveryPlayer.buffTime[3]=0;Check(!guardPill.CanUseItem(recoveryPlayer),"Removing guard does not clear shared fatigue");
 recoveryPlayer.State.spiritualEnergy=0;Check(!realPill.CanUseItem(recoveryPlayer),"Guard fatigue blocks recovery pill");
}
recoveryPlayer.buffTime=new int[22];realPill.Item.GetGlobalItem<PillQualitySystem>().LoadData(realPill.Item,new Terraria.ModLoader.IO.TagCompound{{"quality",2},{"crafted",true}});recoveryPlayer.inventory[0]=realPill.Item;recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,951);
Check(!guardPill.CanUseItem(recoveryPlayer),"Recovery fatigue blocks guard pill");
var guardEffect=new XianXia.Content.Buffs.FurnaceGuardBuff();guardEffect.SetStaticDefaults();int guardIndex=3;
Check(!Game.buffNoSave[3],"Guard effect participates in native buff saving");
recoveryPlayer.statDefense=20;recoveryPlayer.moveSpeed=1;guardEffect.Update(recoveryPlayer,ref guardIndex);Check(recoveryPlayer.statDefense==28&&Math.Abs(recoveryPlayer.moveSpeed-.9f)<.001f,"Actual guard buff adds defense and movement tradeoff");
recoveryPlayer.statDefense=20;recoveryPlayer.moveSpeed=1;guardEffect.Update(recoveryPlayer,ref guardIndex);Check(recoveryPlayer.statDefense==28&&Math.Abs(recoveryPlayer.moveSpeed-.9f)<.001f,"Effect reapplies from reset player stats without permanent accumulation");
// Actual mobility pill shares fatigue and cannot cancel the defensive tradeoff.
var windPill=new XianXia.Content.Items.Materials.WindStepPill{Mod=mod,Name="WindStepPill"};windPill.SetDefaults();windPill.Item.type=953;windPill.Item.stack=10;windPill.Item.ModItem=windPill;
Check(CultivationItemTransactions.IsProgressionItem(windPill.Item)&&PillQualitySystem.IsPill(windPill.Item),"Mobility pill participates in authority and stored quality");
recoveryPlayer.inventory[0]=windPill.Item;recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.cultivationStage=CultivationStage.QiAwakening;
Check(!windPill.CanUseItem(recoveryPlayer),"Mobility pill requires Qi Condensation");recoveryPlayer.State.cultivationStage=CultivationStage.QiCondensation;
foreach(var windQuality in new[]{PillQuality.Coarse,PillQuality.Standard,PillQuality.Fine,PillQuality.Spirit}){
 recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.ProgressionItemCooldown=0;
 windPill.Item.GetGlobalItem<PillQualitySystem>().LoadData(windPill.Item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)windQuality},{"crafted",true}});
 int stack=windPill.Item.stack;Check(windPill.CanUseItem(recoveryPlayer),"Mobility pill eligible before dosing");CultivationItemTransactions.HandleRequest(recoveryPlayer,0,953);
 Check(windPill.Item.stack==stack-1&&recoveryPlayer.buffTime[4]==PillQualityRules.Scale(2700,windQuality)&&recoveryPlayer.buffTime[2]==1800,"Mobility graded duration and fixed fatigue consume one");
 recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,953);Check(windPill.Item.stack==stack-1,"Active mobility cannot refresh or consume another pill");
 recoveryPlayer.buffTime[2]=0;Check(!guardPill.CanUseItem(recoveryPlayer),"Guard cannot negate active mobility tradeoff after fatigue ends");
 recoveryPlayer.buffTime[4]=0;recoveryPlayer.buffTime[3]=100;Check(!windPill.CanUseItem(recoveryPlayer),"Mobility cannot negate active guard tradeoff");
}
recoveryPlayer.buffTime=new int[22];recoveryPlayer.buffTime[2]=1800;Check(!windPill.CanUseItem(recoveryPlayer),"Other pills' shared fatigue blocks mobility");
recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,953);recoveryPlayer.State.spiritualEnergy=0;
Check(!realPill.CanUseItem(recoveryPlayer)&&!guardPill.CanUseItem(recoveryPlayer),"Mobility fatigue blocks both other pills");
var windEffect=new XianXia.Content.Buffs.WindStepBuff();recoveryPlayer.statDefense=20;recoveryPlayer.moveSpeed=1;int windIndex=4;windEffect.Update(recoveryPlayer,ref windIndex);
Check(recoveryPlayer.statDefense==16&&Math.Abs(recoveryPlayer.moveSpeed-1.15f)<.001f,"Actual movement buff applies defense tradeoff");
// Actual short burst item and generic stat tradeoffs.
var burstPill=new XianXia.Content.Items.Materials.ThunderBurstPill{Mod=mod,Name="ThunderBurstPill"};burstPill.SetDefaults();burstPill.Item.type=954;burstPill.Item.stack=10;burstPill.Item.ModItem=burstPill;recoveryPlayer.inventory[0]=burstPill.Item;recoveryPlayer.buffTime=new int[22];
Check(CultivationItemTransactions.IsProgressionItem(burstPill.Item)&&PillQualitySystem.IsPill(burstPill.Item),"Burst joins authority and stored-quality paths");
recoveryPlayer.State.cultivationStage=CultivationStage.QiCondensation;Check(!burstPill.CanUseItem(recoveryPlayer),"Burst requires Foundation");recoveryPlayer.State.cultivationStage=CultivationStage.Foundation;
foreach(var burstQuality in new[]{PillQuality.Coarse,PillQuality.Standard,PillQuality.Fine,PillQuality.Spirit}){
 recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.ProgressionItemCooldown=0;
 burstPill.Item.GetGlobalItem<PillQualitySystem>().LoadData(burstPill.Item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)burstQuality},{"crafted",true}});
 int stack=burstPill.Item.stack;Check(burstPill.CanUseItem(recoveryPlayer),"Burst eligible before dosing");CultivationItemTransactions.HandleRequest(recoveryPlayer,0,954);
 Check(burstPill.Item.stack==stack-1&&recoveryPlayer.buffTime[5]==PillQualityRules.Scale(1200,burstQuality)&&recoveryPlayer.buffTime[2]==1800,"Burst duration graded, fatigue fixed, consumed once");
 recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,954);Check(burstPill.Item.stack==stack-1,"Cannot refresh active burst");
 recoveryPlayer.buffTime[2]=0;Check(!guardPill.CanUseItem(recoveryPlayer)&&!windPill.CanUseItem(recoveryPlayer),"Both other stances reject active burst even without fatigue");
}
foreach(int otherBuff in new[]{3,4}){
 recoveryPlayer.buffTime=new int[22];recoveryPlayer.buffTime[otherBuff]=100;Check(!burstPill.CanUseItem(recoveryPlayer),"Burst cannot combine with existing stance");
}
recoveryPlayer.buffTime=new int[22];recoveryPlayer.buffTime[2]=100;Check(!burstPill.CanUseItem(recoveryPlayer),"Shared fatigue rejects burst");
recoveryPlayer.buffTime=new int[22];recoveryPlayer.State.ProgressionItemCooldown=0;CultivationItemTransactions.HandleRequest(recoveryPlayer,0,954);recoveryPlayer.State.spiritualEnergy=0;
Check(!realPill.CanUseItem(recoveryPlayer),"Burst fatigue also rejects recovery");
var burstEffect=new XianXia.Content.Buffs.ThunderBurstBuff();recoveryPlayer.statDefense=20;recoveryPlayer.damageModifier=new Terraria.ModLoader.StatModifier();recoveryPlayer.State.spiritualEnergyCostMultiplier=1.12f;int burstIndex=5;burstEffect.Update(recoveryPlayer,ref burstIndex);
Check(recoveryPlayer.statDefense==14&&Math.Abs(recoveryPlayer.damageModifier.Bonus-.12f)<.001f,"Burst actual generic damage and defense tradeoff");
Check(Math.Abs(recoveryPlayer.State.spiritualEnergyCostMultiplier-1.344f)<.001f,"Burst energy penalty composes with existing cost modifiers");
// Expanded refinement uses the actual common transaction and per-item source hooks.
foreach(string expandedName in new[]{"WoodgrainFlyingSword","SpiritwoodCrossbow","TalismanCrossbow","StarEclipseArbalest","SectMechanismCrossbow","HeavenLawArbalest","StarCalamityMechanismCase","CinnabarTalismanFlameItem","BlackFurnaceWarhammer","ThunderPatternSwordCase","ThunderTalismanArrayPlate","FormlessSwordWheel","GreenwoodMedicineCauldron","MoonboneDharmaSword","BrokenHeavenDecree","ArchiveStarCodex"}) {
 for(byte current=0;current<3;current++){
  SetupRefinement(current,RefinementRules.StoneCost(current),expandedName);var expandedItem=Game.player[0].inventory[1];Refine(current);
  Check(XianXia.Common.Items.RefinedArtifact.GetLevel(expandedItem)==current+1&&Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"Expanded weapon tier uses exact shared transaction cost");
  Check(expandedItem.prefix==300&&CurrentInscription()==InscriptionKind.Greenwood,"Expanded weapon retains prefix and inscription");
  var expandedDamage=new StatModifier();expandedItem.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().ModifyWeaponDamage(expandedItem,Game.player[0],ref expandedDamage);
  Check(Math.Abs(expandedDamage.Bonus-(current+1)*.04f)<.001f&&expandedDamage.Base==0,"Expanded hook applies bounded damage without sample Dao scaling");
 }
 bool craftedAllowed = expandedName is "TalismanCrossbow" or "WoodgrainFlyingSword" or "SpiritwoodCrossbow" or "ArchiveStarCodex" or "StarCalamityMechanismCase" or "HeavenLawArbalest" or "SectMechanismCrossbow" or "GreenwoodMedicineCauldron" or "BrokenHeavenDecree" or "ThunderTalismanArrayPlate" or "StarEclipseArbalest" or "CinnabarTalismanFlameItem" or "FormlessSwordWheel" or "BlackFurnaceWarhammer" or "ThunderPatternSwordCase";
 bool supportsAwake = expandedName is "TalismanCrossbow" or "WoodgrainFlyingSword" or "SpiritwoodCrossbow" or "ArchiveStarCodex" or "StarCalamityMechanismCase" or "HeavenLawArbalest" or "SectMechanismCrossbow" or "GreenwoodMedicineCauldron" or "BrokenHeavenDecree" or "ThunderTalismanArrayPlate" or "StarEclipseArbalest" or "CinnabarTalismanFlameItem" or "MoonboneDharmaSword" or "FormlessSwordWheel" or "BlackFurnaceWarhammer" or "ThunderPatternSwordCase";
 bool supportsDao = expandedName is "TalismanCrossbow" or "GreenwoodMedicineCauldron" or "ThunderTalismanArrayPlate" or "HeavenLawArbalest" or "SectMechanismCrossbow" or "StarCalamityMechanismCase" or "ArchiveStarCodex" or "BrokenHeavenDecree" or "StarEclipseArbalest" or "SpiritwoodCrossbow" or "WoodgrainFlyingSword" or "CinnabarTalismanFlameItem" or "MoonboneDharmaSword" or "FormlessSwordWheel" or "BlackFurnaceWarhammer" or "ThunderPatternSwordCase";
 SetupAwakening(expandedName);Awaken();Check(craftedAllowed ? Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir&&XianXia.Common.Items.RefinedArtifact.IsAwakened(Game.player[0].inventory[1]) : Game.player[0].inventory[0].stack==2&&!XianXia.Common.Items.RefinedArtifact.IsAwakened(Game.player[0].inventory[1]),"Expanded weapons spend awakening seals only on defined advanced paths and realm gates");
 var plain=Game.player[0].inventory[1];var meta=plain.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();
 var forged=new Terraria.ModLoader.IO.TagCompound{{"refinement",3},{"awakened",true},{"daoRoute",1}};meta.LoadData(plain,forged);
 Check(meta.Level==3&&meta.Awakened==supportsAwake&&meta.DaoRoute==(supportsDao?DownedBossSystem.EndgameRoute.RebuildHeaven:DownedBossSystem.EndgameRoute.None),"Expanded save retains only supported awakening/Dao flags");
 using(var bytes=new MemoryStream(new byte[]{3,1,1}))meta.NetReceive(plain,new BinaryReader(bytes));
 Check(meta.Level==3&&meta.Awakened==supportsAwake&&meta.DaoRoute==(supportsDao?DownedBossSystem.EndgameRoute.RebuildHeaven:DownedBossSystem.EndgameRoute.None),"Expanded network metadata retains only supported advanced state");
 var persisted=new Terraria.ModLoader.IO.TagCompound();meta.SaveData(plain,persisted);var expandedLoaded=new XianXia.Common.Items.RefinedArtifact();expandedLoaded.LoadData(plain,persisted);
 Check(expandedLoaded.Level==3&&expandedLoaded.Awakened==supportsAwake,"Expanded refinement persists independently of advanced flags");
 string stateKey=expandedName switch{"TalismanCrossbow"=>"TalismanCrossbowAwakened","WoodgrainFlyingSword"=>"WoodgrainAwakened","SpiritwoodCrossbow"=>"SpiritwoodAwakened","ArchiveStarCodex"=>"CodexAwakened","StarCalamityMechanismCase"=>"CalamityCaseAwakened","HeavenLawArbalest"=>"HeavenLawAwakened","SectMechanismCrossbow"=>"SectCrossbowAwakened","GreenwoodMedicineCauldron"=>"MedicineCauldronAwakened","BrokenHeavenDecree"=>"DecreeAwakened","ThunderTalismanArrayPlate"=>"ThunderArrayAwakened","StarEclipseArbalest"=>"ArbalestAwakened","CinnabarTalismanFlameItem"=>"FlameAwakened","MoonboneDharmaSword"=>"MoonAwakened","FormlessSwordWheel"=>"WheelAwakened","BlackFurnaceWarhammer"=>"HammerAwakened","ThunderPatternSwordCase"=>"ThunderCaseAwakened",_=>"BasicArtifact"};
 var expandedTips=new List<TooltipLine>();meta.ModifyTooltips(plain,expandedTips);Check(expandedTips.Count==(supportsDao?3:2)&&expandedTips[1].Text.Contains("Refinement."+stateKey),"Expanded tooltip explains its defined growth scope");
}
foreach(Action reject in new Action[]{()=>Game.player[0].inventory[1].accessory=true,()=>Game.player[0].inventory[1].consumable=true,()=>Game.player[0].inventory[1].ammo=1,()=>Game.player[0].inventory[1].maxStack=2,()=>Game.player[0].inventory[1].vanity=true,()=>Game.player[0].inventory[1].damage=0,()=>Game.player[0].inventory[1].ModItem.Mod=new Mod()}){
 SetupRefinement(name:"SpiritwoodCrossbow");reject();Refine();Check(Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack==6&&!XianXia.Common.Items.RefinedArtifact.SupportsRefinement(Game.player[0].inventory[1]),"Ineligible categories/origins cannot spend refinement materials");
}
foreach(byte route in new byte[]{1,2,3}){SetupDao(route,"HeavenTabletWardSeal");Dao(route);Check(Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir&&(byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==route,"Ward explicit Dao transaction consumes exact materials and binds route");}
// Thunder case uses shared crafted awakening; Dao remains an explicit later transaction.
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}) {
 SetupAwakening("ThunderPatternSwordCase");Game.netMode=mode;var target=Game.player[0].inventory[1];Awaken();
 Check(XianXia.Common.Items.RefinedArtifact.IsAwakened(target)&&Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir&&target.prefix==300&&CurrentInscription()==InscriptionKind.Greenwood,"Thunder case shared authority transaction preserves equipment and exact material cost");
 Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();Awaken(true);
 Check(Game.player[0].inventory[0].stack==1,"Repeated thunder case awakening cannot consume another seal");
}
foreach(Action reject in new Action[]{()=>Game.player[0].State.cultivationStage=CultivationStage.GoldenCore,()=>DownedBossSystem.DownedBosses.Remove("greenwood_medicine_king_echo"),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None),()=>Game.player[0].inventory[2].stack=23}) {
 SetupAwakening("ThunderPatternSwordCase");reject();int stones=Game.player[0].inventory[2].stack;Awaken();
 Check(!XianXia.Common.Items.RefinedArtifact.IsAwakened(Game.player[0].inventory[1])&&Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack==stones,"Thunder case failed gates do not consume materials");
}
foreach(byte route in new byte[]{1,2,3}){SetupDao(route,"ThunderPatternSwordCase");Dao(route);Check(Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir&&(byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==route,"Thunder case explicit Dao transaction spends exact materials and binds selected route");}
// Third crafted artifact: ward awakening is independent of sample-only Dao transformation.
SetupAwakening("HeavenTabletWardSeal");Awaken();var grownWard=Game.player[0].inventory[1];
Check(XianXia.Common.Items.RefinedArtifact.IsAwakened(grownWard)&&Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"Ward awakening spends one seal and exactly 24 stones");
Check(grownWard.prefix==300&&CurrentInscription()==InscriptionKind.Greenwood&&XianXia.Common.Items.RefinedArtifact.GetLevel(grownWard)==3,"Ward awakening retains all item state");
Awaken(true);Check(Game.player[0].inventory[0].stack==1,"Already awakened ward cannot consume again");
var wardMeta=grownWard.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();
wardMeta.LoadData(grownWard,new Terraria.ModLoader.IO.TagCompound{{"refinement",3},{"awakened",true},{"daoRoute",1}});
Check(wardMeta.Awakened&&wardMeta.DaoRoute==DownedBossSystem.EndgameRoute.RebuildHeaven,"Ward saves retain supported Dao and awakening");
using(var bytes=new MemoryStream(new byte[]{3,1,3}))wardMeta.NetReceive(grownWard,new BinaryReader(bytes));
Check(wardMeta.Awakened&&wardMeta.DaoRoute==DownedBossSystem.EndgameRoute.AcceptStarAbyss,"Ward network retains supported Dao");
using(var bytes=new MemoryStream()){using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true))wardMeta.NetSend(grownWard,writer);Check(bytes.ToArray().SequenceEqual(new byte[]{3,1,3}),"Ward network preserves existing three-byte layout");}
var wardTips=new List<TooltipLine>();wardMeta.ModifyTooltips(grownWard,wardTips);Check(wardTips.Count==3&&wardTips[1].Text.Contains("WardAwakened"),"Ward describes its own awakening effects");
foreach(Action invalid in new Action[]{()=>Game.player[0].State.cultivationStage=CultivationStage.GoldenCore,()=>DownedBossSystem.DownedBosses.Remove("greenwood_medicine_king_echo"),()=>Game.player[0].inventory[2].stack=23,()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None)}){
 SetupAwakening("HeavenTabletWardSeal");invalid();Awaken();Check(Game.player[0].inventory[0].stack==2,"Ward unmet requirements never consume seal");
}
void SetupWardSkill(){SetupSkill("HeavenTabletWardSeal");Game.player[0].State.cultivationStage=CultivationStage.SpiritSevering;Game.hardMode=true;Terraria.NPC.downedPlantBoss=true;Terraria.NPC.downedGolemBoss=true;}
SetupWardSkill();Check(ArtifactSkillTransactions.HeldSkill(Game.player[0].HeldItem)==ArtifactSkill.WardGuard&&ArtifactSkillTransactions.HasAwakenedWardSeal(Game.player[0]),"Awakened ward resolves to protective skill");
Skill(ArtifactSkill.WardGuard);Check(Game.player[0].State.wardGuardTimer==180&&Game.player[0].State.spiritualEnergy==82&&Game.player[0].State.activeSkillCooldown==1200,"Awakened ward grants existing three-second shield with shared cost/cooldown without jade");
Skill();Check(Game.player[0].State.spiritualEnergy==82&&!Game.projectile.Any(p=>p.active),"Ward cannot substitute sword burst or bypass shared cooldown");
foreach(Action invalid in new Action[]{()=>Game.player[0].State.cultivationStage=CultivationStage.NascentSoul,()=>Game.hardMode=false,()=>Terraria.NPC.downedPlantBoss=false,()=>Terraria.NPC.downedGolemBoss=false,()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2),()=>Game.player[0].State.spiritualEnergy=17,()=>Game.player[0].dead=true,()=>Game.player[0].noItems=true,()=>Game.player[0].CCed=true}){
 SetupWardSkill();invalid();int energy=Game.player[0].State.spiritualEnergy;Skill(ArtifactSkill.WardGuard);Check(Game.player[0].State.wardGuardTimer==0&&Game.player[0].State.spiritualEnergy==energy&&Game.player[0].State.activeSkillCooldown==0,"Ward server rejects progression, resources and invalid player state without cost");
}
var actualGrowthWard=new XianXia.Content.Items.Weapons.HeavenTabletWardSeal{Mod=mod,Name="HeavenTabletWardSeal"};actualGrowthWard.SetDefaults();actualGrowthWard.Item.type=940;actualGrowthWard.Item.stack=1;actualGrowthWard.Item.ModItem=actualGrowthWard;
Check(actualGrowthWard.GetSpiritCost(Game.player[0])==28,"Dormant ward retains original cost");
actualGrowthWard.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(3);actualGrowthWard.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().TryAwaken();
var wardDamage=new StatModifier();actualGrowthWard.ModifyWeaponDamage(Game.player[0],ref wardDamage);
Check(actualGrowthWard.GetSpiritCost(Game.player[0])==24&&Math.Abs(wardDamage.Bonus-.1f)<.001f,"Actual ward awakening lowers cost and adds ten percent damage");
SetupWardSkill();Game.player[0].inventory[1]=actualGrowthWard.Item;Game.player[0].altFunctionUse=2;
Check(actualGrowthWard.AltFunctionUse(Game.player[0])&&actualGrowthWard.CanUseItem(Game.player[0]),"Actual ward enables alternate protective cast");
Game.player[0].State.activeSkillCooldown=1;Check(!actualGrowthWard.CanUseItem(Game.player[0]),"Actual alternate respects shared cooldown");
Game.player[0].State.activeSkillCooldown=0;Terraria.NPC.downedGolemBoss=false;Check(!actualGrowthWard.CanUseItem(Game.player[0]),"Actual alternate cannot bypass world gate");
SetupAwakening("MoonboneDharmaSword");Awaken();Check(Game.player[0].inventory[0].stack==2,"moon awakening rejects low stage without consumption");SetupAwakening("MoonboneDharmaSword");Game.player[0].State.cultivationStage=CultivationStage.Tribulation;Awaken();Check(Game.player[0].inventory[0].stack==2,"moon awakening rejects missing boss without consumption");SetupAwakening("MoonboneDharmaSword");Game.player[0].State.cultivationStage=CultivationStage.Tribulation;DownedBossSystem.DownedBosses.Add("moonbone_immortal");Awaken();var moonGrowth=Game.player[0].inventory[1];Check(XianXia.Common.Items.RefinedArtifact.IsAwakened(moonGrowth)&&Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"moon awakening spends shared seal and stone transaction");var moonMeta=moonGrowth.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();var moonSave=new Terraria.ModLoader.IO.TagCompound();moonMeta.SaveData(moonGrowth,moonSave);var moonRestored=new XianXia.Common.Items.RefinedArtifact();moonRestored.LoadData(moonGrowth,moonSave);Check(moonRestored.Awakened&&moonRestored.Level==3&&moonRestored.DaoRoute==DownedBossSystem.EndgameRoute.None,"moon awakening persists without sample Dao route");using(var bytes=new MemoryStream()){using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))moonMeta.NetSend(moonGrowth,writer);bytes.Position=0;moonRestored.NetReceive(moonGrowth,new BinaryReader(bytes));Check(moonRestored.Awakened&&bytes.Length==3,"moon awakening preserves shared network metadata");}var moonTips=new List<TooltipLine>();moonMeta.ModifyTooltips(moonGrowth,moonTips);Check(moonTips[1].Text.Contains("MoonAwakened"),"moon tooltip describes its own awakening path");

var actualMoonSword=new XianXia.Content.Items.Weapons.MoonboneDharmaSword{Mod=mod,Name="MoonboneDharmaSword"};actualMoonSword.SetDefaults();actualMoonSword.Item.type=941;actualMoonSword.Item.stack=1;actualMoonSword.Item.ModItem=actualMoonSword;Game.player[0].State.cultivationStage=CultivationStage.Tribulation;typeof(DownedBossSystem).GetProperty("SectReputation").SetValue(null,96);Check(actualMoonSword.GetSpiritCost(Game.player[0])==17,"moon heritage cost remains before crafted awakening");var actualMoonMeta=actualMoonSword.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();actualMoonMeta.SetLevel(3);actualMoonMeta.TryAwaken();Check(actualMoonSword.GetSpiritCost(Game.player[0])==14,"actual awakened moon sword cost fourteen");var moonBonus=new StatModifier();actualMoonSword.ModifyWeaponDamage(Game.player[0],ref moonBonus);Check(Math.Abs(moonBonus.Bonus-.28f)<.001f,"moon crafted bonus composes with existing heritage");Game.player[0].State.spiritualEnergy=13;Check(!actualMoonSword.CanUseItem(Game.player[0]),"moon use gate respects awakened cost");Game.player[0].State.spiritualEnergy=14;Check(actualMoonSword.CanUseItem(Game.player[0]),"moon exact awakened energy accepted");
SetupSkill("MoonboneDharmaSword");Skill(ArtifactSkill.MoonCrescent);Check(Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.MoonboneShardProjectile>()&&p.damage==37&&p.netUpdate),"moon skill emits three canonical 150 percent shards");Check(Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200,"moon skill spends thirty and shares twenty second cooldown");Skill(ArtifactSkill.MoonCrescent);Check(Game.player[0].State.spiritualEnergy==70,"moon skill duplicate blocked");SetupSkill("MoonboneDharmaSword");Terraria.Projectile.AllowSpawn=false;Skill(ArtifactSkill.MoonCrescent);Check(Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"moon skill failed creation rolls back resources");SetupSkill("MoonboneDharmaSword");Game.player[0].State.spiritualEnergy=29;Skill(ArtifactSkill.MoonCrescent);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.activeSkillCooldown==0,"moon skill insufficient energy harmless");SetupSkill();Skill(ArtifactSkill.MoonCrescent);Check(Game.player[0].State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"moon skill rejects different held weapon");
foreach(int partialCount in new[]{1,2}){SetupSkill("MoonboneDharmaSword");Terraria.Projectile.SpawnBudget=partialCount;Skill(ArtifactSkill.MoonCrescent);Check(Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0&&!Game.projectile.Any(p=>p.active),"moon partial burst cleans created shards and restores resource");}Terraria.Projectile.SpawnBudget=-1;
SetupSkill("MoonboneDharmaSword");for(int index=0;index<Game.maxProjectiles-2;index++)Game.projectile[index].active=true;Skill(ArtifactSkill.MoonCrescent);Check(Game.player[0].State.spiritualEnergy==100&&Game.projectile.Count(p=>p.active)==Game.maxProjectiles-2,"moon capacity shortage rejects before cost or partial creation");SetupSkill("MoonboneDharmaSword");Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);Skill(ArtifactSkill.MoonCrescent);Check(Game.player[0].State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"moon dormant skill rejected");
Game.player[0].inventory[1]=actualMoonSword.Item;Game.player[0].selectedItem=1;Game.player[0].altFunctionUse=2;Game.player[0].State.activeSkillCooldown=0;Game.player[0].State.spiritualEnergy=29;Check(!actualMoonSword.CanUseItem(Game.player[0]),"actual moon alternative requires skill cost rather than normal cost");Game.player[0].State.spiritualEnergy=30;Check(actualMoonSword.CanUseItem(Game.player[0]),"actual moon alternative accepts exact thirty energy");Game.player[0].altFunctionUse=0;
// Ordinary shot transactions must never execute the alternative skill branch.
foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server }) {
 SetupSkill("MoonboneDharmaSword");Game.netMode=mode;
 var actor=Game.player[0];actor.inventory[1]=actualMoonSword.Item;actor.altFunctionUse=2;
 actor.State.WeaponShotCooldown=0;actor.State.activeSkillCooldown=0;
 WeaponShotTransactions.HandleRequest(actor,1,941,new Microsoft.Xna.Framework.Vector2(100,100));
 Check(actor.State.spiritualEnergy==100&&actor.State.WeaponShotCooldown==0&&!Game.projectile.Any(p=>p.active),"Alternative input cannot enter ordinary shot request or consume its cooldown");
 foreach(bool hooks in new[]{false,true}) {
  bool fired=WeaponShotTransactions.FirePrepared(actor,actualMoonSword,null,default,new Microsoft.Xna.Framework.Vector2(1,0),8,25,0,hooks);
  Check(!fired&&actor.State.spiritualEnergy==100&&actor.State.activeSkillCooldown==0&&!actor.State.ApplyingWeaponShot&&!Game.projectile.Any(p=>p.active),"Prepared ordinary shot rejects alternative input before resources and hooks");
 }
 actor.altFunctionUse=0;
 Check(WeaponShotTransactions.FirePrepared(actor,actualMoonSword,null,default,new Microsoft.Xna.Framework.Vector2(1,0),8,25,0,mode==NetmodeID.Server)&&actor.State.spiritualEnergy==86&&Game.projectile.Count(p=>p.active)==1,"Ordinary awakened moon attack retains fourteen energy cost");
}
SetupSkill("MoonboneDharmaSword");Game.netMode=NetmodeID.Server;Game.player[0].inventory[1]=actualMoonSword.Item;Game.player[0].altFunctionUse=2;
Game.player[0].State.ApplyingWeaponShot=true;
Check(!actualMoonSword.Shoot(Game.player[0],null,default,default,8,25,0),"Server shoot hook cannot authorize an alternative default shot");Game.player[0].State.ApplyingWeaponShot=false;
Skill(ArtifactSkill.MoonCrescent,type:941);
Check(Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200&&Game.projectile.Count(p=>p.active)==3,"Dedicated moon skill request remains valid with alternative input");
Game.player[0].altFunctionUse=0;
// Moonbone now has its own full route growth, outside the original sample category.
void MoonDao(int mode,byte route,byte previous=0) {
 if(mode==NetmodeID.SinglePlayer) DaoArtifactTransactions.Handle(Game.player[0],0,600,1,601,300,1,3,true,previous,route);
 else Dao(route,previous:previous);
}
void MoonCast(int mode,int type=601) {
 if(mode==NetmodeID.SinglePlayer) {Game.player[0].State.skillRequestCooldown=0;ArtifactSkillTransactions.HandleRequest(Game.player[0],ArtifactSkill.MoonCrescent,1,type,new Microsoft.Xna.Framework.Vector2(100,100));}
 else Skill(ArtifactSkill.MoonCrescent,type:type);
}
foreach (int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}) foreach(byte route in new byte[]{1,2,3}) {
 SetupDao(route,"MoonboneDharmaSword");Game.netMode=mode;MoonDao(mode,route);
 var actor=Game.player[0];var item=actor.inventory[1];var metadata=item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();
 Check(XianXia.Common.Items.RefinedArtifact.SupportsDaoTransformation(item)&&!XianXia.Common.Items.RefinedArtifact.IsSample(item)&&(byte)metadata.DaoRoute==route,"Moon route is explicitly supported without becoming an old sample");
 Check(actor.inventory[0].stack==1&&actor.inventory[2].IsAir&&item.prefix==300&&CurrentInscription()==InscriptionKind.Greenwood,"Moon route transaction consumes exact materials and preserves item state");
 actor.GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();MoonDao(mode,route,route);
 Check(actor.inventory[0].stack==1,"Moon route cannot be changed or purchased twice");
 var saved=new Terraria.ModLoader.IO.TagCompound();metadata.SaveData(item,saved);var restored=new XianXia.Common.Items.RefinedArtifact();restored.LoadData(item,saved);
 Check((byte)restored.DaoRoute==route&&restored.Awakened,"Moon route survives save roundtrip");
 using(var bytes=new MemoryStream()){using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true))metadata.NetSend(item,writer);bytes.Position=0;restored.NetReceive(item,new BinaryReader(bytes));Check(bytes.Length==3&&(byte)restored.DaoRoute==route,"Moon route uses existing complete three-byte wire metadata");}
 actor.selectedItem=1;actor.statLife=50;actor.statLifeMax2=100;actor.State.spiritualEnergy=100;actor.State.spiritPressure=0;
 MoonCast(mode);
 Check(Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.damage==(route==2?62:50)),"Moon route releases three canonical route-specific damage shards");
 Check(actor.State.spiritualEnergy==100-(route==1?36:route==2?48:30)&&actor.State.activeSkillCooldown==1200,"Moon route pays specified energy and shared cooldown");
 Check(actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Moon healing and pressure are applied only to their successful route");
 var moonDaoTips=new List<TooltipLine>();metadata.ModifyTooltips(item,moonDaoTips);Check(moonDaoTips.Count==3&&moonDaoTips[2].Text.Contains("MoonTooltip"),"Moon route describes its own effects instead of sword and array sample numbers");
 actor.inventory[1]=actualMoonSword.Item;actualMoonMeta.LoadData(actualMoonSword.Item,saved);
 Check(actualMoonSword.GetSpiritCost(actor)==(route==3?14:18),"Actual Dao moon normal use chooses route energy");
 actor.State.activeSkillCooldown=0;actor.altFunctionUse=2;actor.State.spiritualEnergy=(route==1?36:route==2?48:30)-1;
 Check(!actualMoonSword.CanUseItem(actor),"Actual Dao moon alternative gate enforces route skill cost");actor.State.spiritualEnergy++;
 Check(actualMoonSword.CanUseItem(actor),"Actual Dao moon alternative accepts exact route skill cost");actor.altFunctionUse=0;
 actor.State.spiritPressure=0;actor.statLife=50;foreach(var projectile in Game.projectile)projectile.active=false;MoonCast(mode,941);
 Check(actor.State.spiritualEnergy==0&&Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.damage==(route==2?562:450)),"Actual Moon item skill uses authoritative weapon damage and exact Dao energy");
 Check(actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Actual Moon item retains route healing and pressure semantics");
 var moonDaoModifier=new StatModifier();actualMoonMeta.ModifyWeaponDamage(actualMoonSword.Item,actor,ref moonDaoModifier);
 Check(Math.Abs(moonDaoModifier.Base-60)<.001f&&Math.Abs(moonDaoModifier.Bonus-(route==2?.27f:.12f))<.001f,"Actual Dao moon adds sixty base damage and keeps refinement and Sever modifiers");
 world.ClearWorld();DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");DownedBossSystem.TryChooseRoute((DownedBossSystem.EndgameRoute)(route==1?2:1));
 Check(actualMoonSword.GetSpiritCost(actor)==14&&XianXia.Common.Items.RefinedArtifact.ActiveDaoRoute(actualMoonSword.Item)==DownedBossSystem.EndgameRoute.None&&(byte)actualMoonMeta.DaoRoute==route,"Moon foreign world disables route costs and bonuses while retaining metadata");
 var foreignMoonDamage=new StatModifier();actualMoonMeta.ModifyWeaponDamage(actualMoonSword.Item,actor,ref foreignMoonDamage);
 Check(foreignMoonDamage.Base==0&&Math.Abs(foreignMoonDamage.Bonus-.12f)<.001f,"Wrong world route disables moon base and Sever damage even with core defeated");
 actor.State.spiritualEnergy=100;actor.State.spiritPressure=0;actor.State.activeSkillCooldown=0;actor.statLife=50;foreach(var projectile in Game.projectile)projectile.active=false;
 MoonCast(mode,941);
 Check(actor.State.spiritualEnergy==70&&actor.statLife==50&&actor.State.spiritPressure==0&&Game.projectile.Where(p=>p.active).All(p=>p.damage==337),"Moon foreign world restores awakened burst without Dao healing or pressure");
 world.ClearWorld();DownedBossSystem.TryChooseRoute((DownedBossSystem.EndgameRoute)route);
 Check(actualMoonSword.GetSpiritCost(actor)==14&&XianXia.Common.Items.RefinedArtifact.ActiveDaoRoute(actualMoonSword.Item)==DownedBossSystem.EndgameRoute.None,"Matching moon route without defeated core also remains dormant");
}
foreach(byte route in new byte[]{1,2,3})foreach(int budget in new[]{0,1,2}) {
 SetupDao(route,"MoonboneDharmaSword");Dao(route);var actor=Game.player[0];actor.selectedItem=1;actor.statLife=50;actor.statLifeMax2=100;actor.State.spiritualEnergy=100;actor.State.spiritPressure=0;
 Terraria.Projectile.SpawnBudget=budget;Skill(ArtifactSkill.MoonCrescent);
 Check(actor.State.spiritualEnergy==100&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0&&!Game.projectile.Any(p=>p.active),"Failed Dao moon burst cleans partial creation and grants no heal or pressure");
}
Terraria.Projectile.SpawnBudget=-1;
foreach(byte route in new byte[]{1,2,3}) {
 SetupDao(route,"MoonboneDharmaSword");Dao(route);var actor=Game.player[0];actor.selectedItem=1;actor.statLife=50;actor.State.spiritPressure=0;actor.State.spiritualEnergy=(route==1?36:route==2?48:30)-1;
 Skill(ArtifactSkill.MoonCrescent);Check(!Game.projectile.Any(p=>p.active)&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0&&actor.State.spiritualEnergy==(route==1?35:route==2?47:29),"Dao moon skill rejects insufficient route energy without side effects");
}
foreach(Action invalid in new Action[]{()=>Dao(route:2),()=>Dao(prefix:0),()=>Dao(kind:2),()=>Dao(level:2),()=>Dao(awakened:false),()=>{Game.player[0].State.cultivationStage=CultivationStage.Tribulation;Dao();},()=>{Game.tile[0,0].TileType=1;Dao();},()=>{DownedBossSystem.DownedBosses.Clear();Dao();},()=>{Game.player[0].inventory[2].stack=35;Dao();}}) {
 SetupDao(name:"MoonboneDharmaSword");invalid();Check(Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack>0&&XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==DownedBossSystem.EndgameRoute.None,"Unmet or stale Moon Dao requests preserve seal stones and item state");
}
// Positive healing goes through the same authority and broadcast boundary for skills and fields.
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient,NetmodeID.Server}) foreach(int missing in new[]{0,5,20}) {
 Game.netMode=mode;var patient=new Terraria.Player{whoAmI=0,active=true,statLife=100-missing,statLifeMax2=100};Game.player[0]=patient;
 int beforeMessages=Terraria.NetMessage.Routed.Count;int healed=AuthoritativeHealing.Apply(patient,20);int expected=mode==NetmodeID.MultiplayerClient?0:missing;
 Check(healed==expected&&patient.statLife==100-missing+expected,"Authoritative healing respects client refusal and exact life cap");
 Check(Terraria.NetMessage.Routed.Count==beforeMessages+(mode==NetmodeID.Server&&expected>0?1:0),"A successful server heal sends one packet and other cases send none");
 if(mode==NetmodeID.Server&&expected>0) Check(Terraria.NetMessage.Routed.Last()==(Terraria.ID.MessageID.SpiritHeal,-1,-1,0,(float)expected),"Healing broadcasts exact increment to owner and observers without excluded clients");
}
foreach(Action<Terraria.Player> invalid in new Action<Terraria.Player>[] {p=>p.active=false,p=>p.dead=true,p=>p.ghost=true,p=>p.statLife=0,p=>p.statLifeMax2=-1,p=>p.statLifeMax2=int.MinValue,p=>p.statLife=105,p=>p.whoAmI=-1,p=>p.whoAmI=Game.maxPlayers,p=>Game.player[0]=new Terraria.Player()}) {
 Game.netMode=NetmodeID.Server;var patient=new Terraria.Player{whoAmI=0,active=true,statLife=50,statLifeMax2=100};Game.player[0]=patient;invalid(patient);int oldLife=patient.statLife;int messages=Terraria.NetMessage.Routed.Count;
 Check(AuthoritativeHealing.Apply(patient,20)==0&&patient.statLife==oldLife&&Terraria.NetMessage.Routed.Count==messages,"Dead inactive invalid-slot or replaced-player healing is refused without packet");
}
Game.netMode=NetmodeID.Server;var largePatient=new Terraria.Player{whoAmI=0,active=true,statLife=1,statLifeMax2=int.MaxValue};Game.player[0]=largePatient;
Check(AuthoritativeHealing.Apply(largePatient,int.MaxValue)==short.MaxValue&&largePatient.statLife==32768&&Terraria.NetMessage.Routed.Last()==(Terraria.ID.MessageID.SpiritHeal,-1,-1,0,32767f),"Heal amount cannot overflow the native signed-short packet");
foreach(int invalidAmount in new[]{0,-1,int.MinValue}) {int oldLife=largePatient.statLife;int messages=Terraria.NetMessage.Routed.Count;Check(AuthoritativeHealing.Apply(largePatient,invalidAmount)==0&&largePatient.statLife==oldLife&&Terraria.NetMessage.Routed.Count==messages,"Nonpositive heal leaves player and transport unchanged");}
Check(AuthoritativeHealing.Apply(null,20)==0,"Null healing target rejected");
var fullHealingTable = Game.player;
try {
    var patient = new Terraria.Player { whoAmI = 1, active = true, statLife = 50, statLifeMax2 = 100 };
    foreach (var partialTable in new Terraria.Player[][] { null, Array.Empty<Terraria.Player>(), [new()] }) {
        Game.player = partialTable;
        foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.Server, NetmodeID.MultiplayerClient }) {
            Game.netMode = mode;
            int messages = Terraria.NetMessage.Routed.Count;
            Check(!AuthoritativeHealing.CanReceive(patient) && AuthoritativeHealing.Apply(patient, 20) == 0
                && patient.statLife == 50 && Terraria.NetMessage.Routed.Count == messages,
                "A missing player slot rejects healing safely in preview and execution.");
        }
    }
    Game.netMode = NetmodeID.Server;
    Game.player = [new(), patient];
    Check(AuthoritativeHealing.Apply(patient, 20) == 20 && patient.statLife == 70,
        "A present, matching slot still receives healing in a shortened player table.");
} finally {
    Game.player = fullHealingTable;
    Game.netMode = NetmodeID.Server;
}
foreach(string name in new[]{"CloudpiercerFlyingSword","MoonboneDharmaSword","GreenwoodArrayPlate"}) {
 SetupDao(name:name);Dao();var actor=Game.player[0];actor.selectedItem=1;actor.statLife=95;actor.statLifeMax2=100;
 if(name=="GreenwoodArrayPlate")Game.projectile[0]=CreatePulseField(actor);
 int beforeMessages=Terraria.NetMessage.Routed.Count;
 Skill(name=="CloudpiercerFlyingSword"?ArtifactSkill.SwordBurst:name=="MoonboneDharmaSword"?ArtifactSkill.MoonCrescent:ArtifactSkill.ArrayPulse);
 var healingPackets=Terraria.NetMessage.Routed.Skip(beforeMessages).Where(p=>p.Message==Terraria.ID.MessageID.SpiritHeal&&p.Number==actor.whoAmI).ToArray();
 Check(actor.statLife==100&&healingPackets.Length==1&&healingPackets[0]==(Terraria.ID.MessageID.SpiritHeal,-1,-1,0,5f),"Every Rebuild skill broadcasts only the actual capped heal once");
 Skill(name=="CloudpiercerFlyingSword"?ArtifactSkill.SwordBurst:name=="MoonboneDharmaSword"?ArtifactSkill.MoonCrescent:ArtifactSkill.ArrayPulse);
 Check(Terraria.NetMessage.Routed.Skip(beforeMessages).Count(p=>p.Message==Terraria.ID.MessageID.SpiritHeal&&p.Number==actor.whoAmI)==1,"Rejected duplicate skill cannot send another heal");
}
Game.netMode=NetmodeID.Server;Game.dedServ=true;var fieldPatient=new Terraria.Player{whoAmI=0,active=true,statLife=99,statLifeMax2=100};Game.player[0]=fieldPatient;fieldPatient.State.spiritualEnergy=10;fieldPatient.State.maxSpiritualEnergy=100;
var broadcastField=new XianXia.Content.Projectiles.GreenwoodArrayField{Mod=mod};broadcastField.SetDefaults();broadcastField.Projectile.owner=0;broadcastField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));broadcastField.Projectile.active=true;broadcastField.Projectile.Center=default;Game.GameUpdateCount=120;
int fieldMessages=Terraria.NetMessage.Routed.Count;broadcastField.AI();
Check(fieldPatient.statLife==100&&Terraria.NetMessage.Routed.Skip(fieldMessages).Count(p=>p.Message==Terraria.ID.MessageID.SpiritHeal)==1&&Terraria.NetMessage.Routed.Last(p=>p.Message==Terraria.ID.MessageID.SpiritHeal)==(Terraria.ID.MessageID.SpiritHeal,-1,-1,0,1f),"Greenwood field broadcasts its single periodic heal");
broadcastField.AI();Check(Terraria.NetMessage.Routed.Skip(fieldMessages).Count(p=>p.Message==Terraria.ID.MessageID.SpiritHeal)==1,"Repeated same-tick field AI does not repeat healing");
Game.GameUpdateCount=180;broadcastField.AI();Check(Terraria.NetMessage.Routed.Skip(fieldMessages).Count(p=>p.Message==Terraria.ID.MessageID.SpiritHeal)==1&&fieldPatient.State.spiritualEnergy==12,"Full-life field still restores energy without a heal packet");
foreach(int mode in new[]{0,1,2})foreach(int family in new[]{0,1,2})foreach(int failure in Enumerable.Range(0,8)) {
 Game.netMode=mode;Game.dedServ=true;var fieldOwner=new Terraria.Player{whoAmI=0,active=true};Game.player[0]=fieldOwner;
 Terraria.ModLoader.ModProjectile testedField=family==0?new XianXia.Content.Projectiles.GreenwoodArrayField():family==1?new XianXia.Content.Projectiles.ThunderTalismanArray():new XianXia.Content.Projectiles.MedicineCauldronField();testedField.Mod=mod;testedField.SetDefaults();testedField.Projectile.active=true;testedField.Projectile.owner=0;testedField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));
 switch(failure){case 0:Game.player[0]=null;break;case 1:fieldOwner.Center=new(float.NaN,0);break;case 2:fieldOwner.Center=new(float.PositiveInfinity,0);break;case 3:testedField.Projectile.Center=new(float.NaN,0);break;case 4:testedField.Projectile.velocity=new(float.NaN,0);break;case 5:testedField.Projectile.timeLeft=0;break;case 6:testedField.Projectile.timeLeft++;break;case 7:fieldOwner.Center=new(float.MaxValue,0);break;}
 int spawned=Game.projectile.Count(p=>p.active);Check(testedField.CanDamage()==false,"Invalid friendly field state cannot damage before AI");testedField.AI();
 Check(testedField.Projectile.active==(mode==1)&&Game.projectile.Count(p=>p.active)==spawned,"Invalid friendly field is authority-cleaned or client-waits without firing");
 if(failure>=3&&failure<=6){testedField.Projectile.Center=default;testedField.Projectile.velocity=default;testedField.Projectile.timeLeft=family==1?240:300;testedField.Projectile.ai[0]=59;Check(testedField.CanDamage()==false,"Repaired field geometry cannot restore latched damage");testedField.AI();Check(testedField.Projectile.active==(mode==1)&&Game.projectile.Count(p=>p.active)==spawned,"Repaired invalid field remains cancelled without recovery or wave");}
}
foreach(int mode in new[]{0,1,2})foreach(float invalidClock in new[]{float.NaN,float.PositiveInfinity,-1f,0.5f,60f}) {
 Game.netMode=mode;Game.player[0]=new Terraria.Player{whoAmI=0,active=true};var badClockField=new XianXia.Content.Projectiles.MedicineCauldronField{Mod=mod};badClockField.SetDefaults();badClockField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));badClockField.Projectile.active=true;badClockField.Projectile.ai[0]=invalidClock;int spawned=Game.projectile.Count(p=>p.active);badClockField.AI();
 Check(badClockField.Projectile.active==(mode==1)&&Game.projectile.Count(p=>p.active)==spawned,"Invalid medicine clock cannot release a premature wave");
 badClockField.Projectile.ai[0]=59;badClockField.AI();Check(badClockField.Projectile.active==(mode==1)&&Game.projectile.Count(p=>p.active)==spawned,"Corrected medicine clock cannot undo invalid-state cancellation");
}
Game.netMode=2;Game.player[0]=new Terraria.Player{whoAmI=0,active=true};foreach(var shot in Game.projectile)shot.active=false;foreach(var enemy in Game.npc)enemy.active=false;
Game.npc[0].active=true;Game.npc[0].Center=new(float.NaN,0);Game.npc[1].active=true;Game.npc[1].Center=new(100,0);
var finiteTargetField=new XianXia.Content.Projectiles.MedicineCauldronField{Mod=mod};finiteTargetField.SetDefaults();finiteTargetField.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));finiteTargetField.Projectile.ai[0]=59;finiteTargetField.AI();
Check(Game.projectile.Count(p=>p.active)==2&&Game.projectile.Where(p=>p.active).All(p=>float.IsFinite(p.velocity.X)&&float.IsFinite(p.velocity.Y)),"Medicine wave skips invalid target and uses valid finite neighbor");
foreach(var shot in Game.projectile)shot.active=false;Game.npc[0]=null;finiteTargetField.Projectile.ai[0]=59;finiteTargetField.AI();Check(Game.projectile.Count(p=>p.active)==2,"Medicine wave skips null NPC slot and retains eligible neighbor");
foreach(int mode in new[]{0,1,2})
foreach(var field in new Terraria.ModLoader.ModProjectile[]{new XianXia.Content.Projectiles.GreenwoodArrayField(),
 new XianXia.Content.Projectiles.ThunderTalismanArray(),new XianXia.Content.Projectiles.MedicineCauldronField()}) {
 SetupSkill("GreenwoodArrayPlate"); Game.netMode=mode;
 var source=Game.player[0]; field.Mod=mod; field.SetDefaults(); field.Projectile.active=true;
 field.Projectile.owner=0; field.Projectile.Center=source.Center;
 field.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(source));
 source.ghost=true;
 Check(field.CanDamage()==false,"Ghost field cannot damage before AI");
 if(field is XianXia.Content.Projectiles.MedicineCauldronField pot) Check(!pot.CanBloom(source),"Ghost cannot trigger bloom");
 field.AI();
 Check(field.Projectile.active==(mode==NetmodeID.MultiplayerClient),"Ghost field awaits server cleanup only on client");
 source.ghost=false;
}
SetupSkill("GreenwoodArrayPlate");
Game.projectile[0]=CreatePulseField(Game.player[0]);
Game.player[0].ghost=true;
Check(ArtifactSkillTransactions.UnavailableReason(Game.player[0],ArtifactSkill.ArrayPulse)=="Mods.XianXia.Skills.Unavailable","Ghost cannot preview a ready pulse");
Skill(ArtifactSkill.ArrayPulse);
Check(Game.player[0].State.spiritualEnergy==100 && Game.player[0].State.skillRequestCooldown==0
 && Game.player[0].State.activeSkillCooldown==0,"Ghost request spends neither energy nor cooldown");
Game.player[0].ghost=false;
foreach(int invalidPulse in Enumerable.Range(0,8)) {
 SetupSkill("GreenwoodArrayPlate");var casterPulse=Game.player[0];casterPulse.statLife=50;var pulseField=CreatePulseField(casterPulse);Game.projectile[0]=pulseField;
 switch(invalidPulse){case 0:pulseField.timeLeft=0;break;case 1:pulseField.timeLeft=301;break;case 2:pulseField.velocity=new(float.NaN,0);break;case 3:pulseField.Center=new(float.NaN,0);break;case 4:pulseField.ModProjectile=null;break;case 5:pulseField.active=false;break;case 6:pulseField.Center=casterPulse.Center+new Microsoft.Xna.Framework.Vector2(161,0);break;case 7:Game.netMode=1;pulseField.velocity=new(float.NaN,0);pulseField.ModProjectile.AI();pulseField.velocity=default;Game.netMode=2;break;}
 Skill(ArtifactSkill.ArrayPulse);
 Check(casterPulse.State.spiritualEnergy==100&&casterPulse.State.activeSkillCooldown==0&&casterPulse.statLife==50,"Pulse refuses expired damaged distant or cancelled field before cost and healing");
}
foreach(int invalidPatient in new[]{0,1,2,3,4,5}) {
 SetupSkill("GreenwoodArrayPlate");var casterPulse=Game.player[0];casterPulse.statLife=100;Game.projectile[0]=CreatePulseField(casterPulse);
 foreach(var person in Game.player)if(person!=null)person.statLife=person.statLifeMax2;
 var patientPulse=new Terraria.Player{whoAmI=1,active=true,statLife=50,statLifeMax2=100};Game.player[1]=patientPulse;
 switch (invalidPatient) {
  case 5: patientPulse.ghost=true; break;
  case 0: patientPulse.statLife=0; break;
  case 1: patientPulse.Center=new(float.NaN,0); break;
  case 2: patientPulse.Center=new(float.PositiveInfinity,0); break;
  case 3: patientPulse.whoAmI=0; break;
  case 4: casterPulse.hostile=patientPulse.hostile=true; casterPulse.team=1; patientPulse.team=2; break;
 }
 Check(ArtifactSkillTransactions.UnavailableReason(casterPulse,ArtifactSkill.ArrayPulse)=="Mods.XianXia.Skills.NoHealing",
  "Pulse readiness and payment both reject invalid or hostile patients");
 Skill(ArtifactSkill.ArrayPulse);Check(casterPulse.State.spiritualEnergy==100&&casterPulse.State.activeSkillCooldown==0,"Only invalid healing candidates cannot cause a paid pulse");
 if(invalidPatient==4) {
  casterPulse.State.skillRequestCooldown=0;
  patientPulse.team=casterPulse.team;
  Skill(ArtifactSkill.ArrayPulse);
  Check(patientPulse.statLife==70&&casterPulse.State.spiritualEnergy==82&&casterPulse.State.activeSkillCooldown>0,
   "An injured ally on the caster's PvP team receives the pulse and incurs the normal cost");
 }
}
SetupSkill("GreenwoodArrayPlate");Game.player[0].statLife=50;Game.projectile[0]=CreatePulseField(Game.player[0]);Game.projectile[0].Center=Game.player[0].Center+new Microsoft.Xna.Framework.Vector2(160,0);Skill(ArtifactSkill.ArrayPulse);Check(Game.player[0].statLife==70&&Game.player[0].State.spiritualEnergy==82,"Actual healthy field allows pulse at exact 160 pixel boundary");
foreach(int thunderMode in new[]{0,1,2}) {
 Game.netMode=thunderMode;Game.dedServ=true;Game.player[0]=new Terraria.Player{whoAmI=0,active=true};foreach(var shot in Game.projectile)shot.active=false;
 var quotaThunder=new XianXia.Content.Projectiles.ThunderTalismanArray{Mod=mod};quotaThunder.SetDefaults();quotaThunder.Projectile.active=true;quotaThunder.Projectile.owner=0;quotaThunder.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));quotaThunder.Projectile.damage=51;
 foreach(int boundary in new[]{225,180,135,90,45}) {
  quotaThunder.Projectile.timeLeft=boundary;int beforeShots=Game.projectile.Count(p=>p.active);
  for(int repeat=0;repeat<4;repeat++){Game.GameUpdateCount++;quotaThunder.AI();}
  Check(Game.projectile.Count(p=>p.active)==beforeShots+(thunderMode==1?0:1),"Each thunder lifetime boundary permits exactly one authority attempt across repeated ticks");
 }
 Check(Game.projectile.Count(p=>p.active)==(thunderMode==1?0:5)&&Game.projectile.Where(p=>p.active).All(p=>p.owner==0&&p.damage==25),"Full thunder field lifetime preserves five canonical half-damage bolts");
 foreach(int rewind in new[]{45,90,135,180,225,224,240}){quotaThunder.Projectile.timeLeft=rewind;quotaThunder.AI();}
 Check(Game.projectile.Count(p=>p.active)==(thunderMode==1?0:5),"Rewinding a valid lifetime cannot repeat thunder waves or create off-boundary attacks");
}
foreach(int thunderMode in new[]{0,2}) {
 Game.netMode=thunderMode;Game.player[0]=new Terraria.Player{whoAmI=0,active=true};foreach(var shot in Game.projectile)shot.active=false;
 var failedThunder=new XianXia.Content.Projectiles.ThunderTalismanArray{Mod=mod};failedThunder.SetDefaults();failedThunder.Projectile.active=true;failedThunder.Projectile.owner=0;failedThunder.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));failedThunder.Projectile.timeLeft=225;
 Terraria.Projectile.AllowSpawn=false;failedThunder.AI();Terraria.Projectile.AllowSpawn=true;failedThunder.AI();Check(!Game.projectile.Any(p=>p.active),"Failed thunder creation cannot retry an already attempted wave");
 failedThunder.Projectile.timeLeft=180;failedThunder.AI();Check(Game.projectile.Count(p=>p.active)==1,"Failed wave does not prevent later ordinary thunder boundary");
 var freshThunder=new XianXia.Content.Projectiles.ThunderTalismanArray{Mod=mod};freshThunder.SetDefaults();freshThunder.Projectile.active=true;freshThunder.Projectile.owner=0;freshThunder.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));freshThunder.Projectile.timeLeft=225;freshThunder.AI();Check(Game.projectile.Count(p=>p.active)==2,"A fresh thunder field has its own independent wave budget");
}
// Wheel awakening is per-item; the old realm/reputation heritage remains independent.
foreach(int wheelMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(bool wheelAwake in new[]{false,true})foreach(bool wheelStage in new[]{false,true})foreach(int wheelReputation in new[]{55,56}){
 SetupAwakening("FormlessSwordWheel");Game.netMode=wheelMode;
 var wheel=new XianXia.Content.Items.Weapons.FormlessSwordWheel{Mod=mod,Name="FormlessSwordWheel"};wheel.SetDefaults();wheel.Item.type=942;wheel.Item.stack=1;wheel.Item.ModItem=wheel;
 Game.player[0].inventory[1]=wheel.Item;Game.player[0].selectedItem=1;Game.player[0].State.cultivationStage=wheelStage?CultivationStage.NascentSoul:CultivationStage.GoldenCore;
 typeof(DownedBossSystem).GetProperty("SectReputation").SetValue(null,wheelReputation);
 var wheelMeta=wheel.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();wheelMeta.SetLevel(3);if(wheelAwake)wheelMeta.TryAwaken();bool heritage=wheelStage&&wheelReputation>=56;
 int cost=wheelAwake?9:heritage?11:14;Check(wheel.GetSpiritCost(Game.player[0])==cost,"Wheel crafted cost is independent of heritage and network mode");
 var wheelDamage=new StatModifier();wheel.ModifyWeaponDamage(Game.player[0],ref wheelDamage);Check(Math.Abs(wheelDamage.Bonus-((wheelAwake?.1f:0)+(heritage?.14f:0)))<.001f,"Wheel awakening composes with independent heritage");
 Game.player[0].State.spiritualEnergy=cost-1;Check(!wheel.CanUseItem(Game.player[0]),"Wheel rejects one below current spirit cost");Game.player[0].State.spiritualEnergy=cost;Check(wheel.CanUseItem(Game.player[0]),"Wheel permits exact current spirit cost");
 Check(wheel.AltFunctionUse(Game.player[0])==wheelAwake&&ArtifactSkillTransactions.HeldSkill(wheel.Item)==ArtifactSkill.WheelFormation&&XianXia.Common.Items.RefinedArtifact.SupportsDaoTransformation(wheel.Item),"Wheel right-click follows awakening and resolves its dedicated skill with Dao support");
}
foreach(Action wheelReject in new Action[]{()=>Game.player[0].State.cultivationStage=CultivationStage.GoldenCore,()=>DownedBossSystem.DownedBosses.Remove("greenwood_medicine_king_echo"),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None),()=>Game.player[0].inventory[2].stack=23}){
 SetupAwakening("FormlessSwordWheel");wheelReject();int wheelStones=Game.player[0].inventory[2].stack;Awaken();Check(Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack==wheelStones&&!XianXia.Common.Items.RefinedArtifact.IsAwakened(Game.player[0].inventory[1]),"Wheel unmet requirements preserve all materials and state");
}
foreach(int wheelMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}){
 SetupAwakening("FormlessSwordWheel");Game.netMode=wheelMode;var originalWheel=Game.player[0].inventory[1];Awaken();
 Check(ReferenceEquals(originalWheel,Game.player[0].inventory[1])&&originalWheel.prefix==300&&CurrentInscription()==InscriptionKind.Greenwood&&XianXia.Common.Items.RefinedArtifact.IsAwakened(originalWheel),"Wheel awakening preserves item identity prefix and inscription");
 Check(Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"Wheel awakening consumes exactly one seal and twenty-four stones");Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();Awaken(true);Check(Game.player[0].inventory[0].stack==1,"Wheel duplicate awakening does not consume another seal");
}
void WheelCast(int mode){if(mode==NetmodeID.SinglePlayer)ArtifactSkillTransactions.HandleRequest(Game.player[0],ArtifactSkill.WheelFormation,1,601,new Microsoft.Xna.Framework.Vector2(100,100));else Skill(ArtifactSkill.WheelFormation);}
foreach(int wheelMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}){
 SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;WheelCast(wheelMode);
 var wheels=Game.projectile.Where(p=>p.active).ToArray();Check(wheels.Length==5&&wheels.All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.FormlessSwordWheelProjectile>()&&p.damage==37&&p.owner==0&&p.netUpdate),"Wheel skill emits five owned 150-percent wheels");
 for(int i=0;i<5;i++){var expected=(new Microsoft.Xna.Framework.Vector2(100,100)-Game.player[0].MountedCenter).SafeNormalize(Microsoft.Xna.Framework.Vector2.UnitX)*14f;expected=expected.RotatedBy((i-2)*.3);Check(Microsoft.Xna.Framework.Vector2.DistanceSquared(wheels[i].velocity,expected)<.001f,"Wheel fan exact velocities and angles");}
 Check(Game.player[0].State.spiritualEnergy==64&&Game.player[0].State.activeSkillCooldown==1200,"Wheel skill spends thirty-six and shares twenty-second cooldown");Game.player[0].State.skillRequestCooldown=0;WheelCast(wheelMode);Check(Game.projectile.Count(p=>p.active)==5&&Game.player[0].State.spiritualEnergy==64,"Wheel replay during cooldown creates nothing and spends nothing");
 foreach(int budget in new[]{0,1,2,3,4}){SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;Terraria.Projectile.SpawnBudget=budget;WheelCast(wheelMode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Wheel partial creation cleans every wheel and rolls back resources");}
 SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;for(int i=0;i<Game.maxProjectiles-4;i++)Game.projectile[i].active=true;WheelCast(wheelMode);Check(Game.projectile.Count(p=>p.active)==Game.maxProjectiles-4&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Wheel requires all five free slots before consuming");
 SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;Game.player[0].State.spiritualEnergy=35;WheelCast(wheelMode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==35,"Wheel rejects insufficient skill energy");
 SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);WheelCast(wheelMode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Dormant wheel cannot cast dedicated skill");
 SetupSkill();Game.netMode=wheelMode;WheelCast(wheelMode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Wheel request rejects another held artifact");
}
foreach(int wheelMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}){
 SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;var actor=Game.player[0];var wheel=new XianXia.Content.Items.Weapons.FormlessSwordWheel{Mod=mod,Name="FormlessSwordWheel"};wheel.SetDefaults();wheel.Item.type=601;wheel.Item.stack=1;wheel.Item.ModItem=wheel;var meta=wheel.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();meta.SetLevel(3);meta.TryAwaken();actor.inventory[1]=wheel.Item;actor.altFunctionUse=2;
 Check(wheel.CanUseItem(actor)&&wheel.AltFunctionUse(actor),"Actual awakened wheel opens alternative skill input");WeaponShotTransactions.HandleRequest(actor,1,601,new Microsoft.Xna.Framework.Vector2(100,100));Check(actor.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Wheel right-click cannot spend ordinary shot resources");
 foreach(bool hooks in new[]{false,true})Check(!WeaponShotTransactions.FirePrepared(actor,wheel,null,default,new Microsoft.Xna.Framework.Vector2(1,0),8,25,0,hooks)&&actor.State.spiritualEnergy==100,"Prepared wheel ordinary shot rejects alternative input");
 WheelCast(wheelMode);Check(actor.State.spiritualEnergy==64&&Game.projectile.Count(p=>p.active)==5,"Alternative input still permits dedicated wheel skill transaction");
 actor.altFunctionUse=0;foreach(var p in Game.projectile)p.active=false;actor.State.WeaponShotCooldown=0;Check(WeaponShotTransactions.FirePrepared(actor,wheel,null,default,new Microsoft.Xna.Framework.Vector2(1,0),8,25,0,wheelMode==NetmodeID.Server)&&actor.State.spiritualEnergy==55&&Game.projectile.Count(p=>p.active)==1,"Ordinary wheel attack remains available during shared skill cooldown at nine energy");
}
foreach(int wheelMode in new[]{NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient,NetmodeID.Server})foreach(int invalidWheel in Enumerable.Range(0,14)){
 SetupSkill("FormlessSwordWheel");Game.netMode=wheelMode;Game.dedServ=true;var owner=Game.player[0];var wheel=new XianXia.Content.Projectiles.FormlessSwordWheelProjectile();wheel.SetDefaults();wheel.Projectile.active=true;wheel.Projectile.owner=0;wheel.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));wheel.Projectile.Center=owner.Center;wheel.Projectile.velocity=new(8,0);
 switch(invalidWheel){case 0:wheel.Projectile.owner=-1;break;case 1:wheel.Projectile.owner=Game.maxPlayers;break;case 2:wheel.Projectile.owner=int.MaxValue;break;case 3:Game.player[0]=null;break;case 4:owner.active=false;break;case 5:owner.dead=true;break;case 6:owner.Center=new(float.NaN,0);break;case 7:owner.velocity=new(float.PositiveInfinity,0);break;case 8:wheel.Projectile.Center=new(float.NaN,0);break;case 9:wheel.Projectile.velocity=new(float.PositiveInfinity,0);break;case 10:wheel.Projectile.timeLeft=0;break;case 11:wheel.Projectile.timeLeft=151;break;case 12:wheel.Projectile.rotation=float.NaN;break;case 13:wheel.Projectile.width=81;break;}
 Check(wheel.CanDamage()==false,"Wheel invalid owner or state harmless before AI");Terraria.Lighting.Calls=0;wheel.AI();Check(Terraria.Lighting.Calls==0,"Invalid wheel does not illuminate dedicated server");
 using var stateBytes=new MemoryStream();using(var writer=new BinaryWriter(stateBytes,System.Text.Encoding.UTF8,true))wheel.SendExtraAI(writer);bool shouldCancel=wheelMode!=NetmodeID.MultiplayerClient||invalidWheel>=8;Check(stateBytes.ToArray().SequenceEqual(new byte[]{(byte)(shouldCancel?1:0)}),"Wheel one-byte cancellation distinguishes owner waiting from unsafe state");
 Game.player[0]=owner;owner.active=true;owner.dead=false;owner.Center=new(0,0);owner.velocity=new(0,0);wheel.Projectile.owner=0;wheel.Projectile.Center=new(0,0);wheel.Projectile.velocity=new(8,0);wheel.Projectile.width=80;wheel.Projectile.timeLeft=150;wheel.Projectile.rotation=0;wheel.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));
 Check((wheel.CanDamage()==false)==shouldCancel,"Old active packet cannot undo cancellation; client owner wait may recover");
 if(shouldCancel){wheel.Projectile.netUpdate=false;wheel.AI();Check(!wheel.Projectile.friendly&&wheel.Projectile.timeLeft<=6&&wheel.Projectile.velocity.LengthSquared()==0&&!wheel.Projectile.netUpdate,"Cancelled wheel remains inert with bounded fade and no repeated dirtying");}
 try{wheel.ReceiveExtraAI(new BinaryReader(new MemoryStream()));Check(false,"Empty wheel cancellation packet must throw");}catch(EndOfStreamException){Check((wheel.CanDamage()==false)==shouldCancel,"Truncated wheel cancellation does not change state");}
}
foreach(bool dedicated in new[]{false,true}){
 SetupSkill("FormlessSwordWheel");Game.dedServ=dedicated;Game.netMode=0;Game.player[0].Center=new(0,0);Game.player[0].velocity=new(3,0);var wheel=new XianXia.Content.Projectiles.FormlessSwordWheelProjectile();wheel.SetDefaults();wheel.Projectile.active=true;wheel.Projectile.owner=0;wheel.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));wheel.Projectile.Center=new(2000,0);wheel.Projectile.velocity=new(8,0);Terraria.Lighting.Calls=0;
 Check(wheel.CanDamage()==null,"Healthy moving wheel keeps original travel range beyond field leash");wheel.AI();Check(Math.Abs(wheel.Projectile.velocity.X-8.12f)<.001f&&Math.Abs(wheel.Projectile.rotation-.28f)<.001f,"Healthy wheel retains drift and rotation");Check(Terraria.Lighting.Calls==(dedicated?0:1),"Wheel lighting only runs on graphical clients");
}
Game.dedServ=false;
void WheelDao(int mode,byte route,byte previous=0){if(mode==NetmodeID.SinglePlayer)DaoArtifactTransactions.Handle(Game.player[0],0,600,1,601,300,1,3,true,previous,route);else Dao(route,previous:previous);}
foreach(int wheelMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(byte route in new byte[]{1,2,3}){
 SetupDao(route,"FormlessSwordWheel");Game.netMode=wheelMode;var wheelOriginal=Game.player[0].inventory[1];WheelDao(wheelMode,route);var wheelMeta=wheelOriginal.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();
 Check((byte)wheelMeta.DaoRoute==route&&Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"Wheel Dao transaction spends exactly one seal and thirty-six stones");Check(ReferenceEquals(wheelOriginal,Game.player[0].inventory[1])&&wheelOriginal.prefix==300&&wheelMeta.Level==3&&wheelMeta.Awakened&&CurrentInscription()==InscriptionKind.Greenwood,"Wheel Dao preserves actual equipment and growth");
 var save=new Terraria.ModLoader.IO.TagCompound();wheelMeta.SaveData(wheelOriginal,save);var restored=new XianXia.Common.Items.RefinedArtifact();restored.LoadData(wheelOriginal,save);Check((byte)restored.DaoRoute==route&&restored.Awakened,"Wheel Dao save retains each route");using(var bytes=new MemoryStream()){using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))wheelMeta.NetSend(wheelOriginal,writer);bytes.Position=0;restored.NetReceive(wheelOriginal,new BinaryReader(bytes));Check(bytes.Length==3&&(byte)restored.DaoRoute==route,"Wheel Dao retains three-byte wire format");}
 Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();WheelDao(wheelMode,route,route);Check(Game.player[0].inventory[0].stack==1&&(byte)wheelMeta.DaoRoute==route,"Wheel Dao replay cannot spend or change route");
 var actor=Game.player[0];actor.selectedItem=1;actor.statLife=50;actor.statLifeMax2=100;actor.State.spiritualEnergy=100;actor.State.spiritPressure=0;WheelCast(wheelMode);int cost=route==1?48:route==2?60:40;
 Check(Game.projectile.Count(p=>p.active)==5&&Game.projectile.Where(p=>p.active).All(p=>p.damage==(route==2?62:50)&&p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.FormlessSwordWheelProjectile>()),"Wheel Dao five-wheel burst uses route multiplier");Check(actor.State.spiritualEnergy==100-cost&&actor.State.activeSkillCooldown==1200,"Wheel Dao skill applies route cost and shared cooldown");Check(actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Wheel Dao success applies only matching route benefit or pressure");
 foreach(bool missingCore in new[]{false,true}){SetupDao(route,"FormlessSwordWheel");Game.netMode=wheelMode;WheelDao(wheelMode,route);actor=Game.player[0];actor.selectedItem=1;actor.State.spiritualEnergy=100;actor.statLife=50;actor.State.spiritPressure=0;if(missingCore)DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");else typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,(DownedBossSystem.EndgameRoute)(route==1?2:1));WheelCast(wheelMode);Check(actor.State.spiritualEnergy==64&&Game.projectile.Count(p=>p.active)==5&&Game.projectile.Where(p=>p.active).All(p=>p.damage==37)&&actor.statLife==50&&actor.State.spiritPressure==0,"Wheel cross-world mismatch falls back to awakened skill without losing stored route");Check((byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(actor.HeldItem)==route,"Inactive wheel route stays stored for return to matching world");}
 foreach(int spawnBudget in new[]{0,1,2,3,4}){SetupDao(route,"FormlessSwordWheel");Game.netMode=wheelMode;WheelDao(wheelMode,route);actor=Game.player[0];actor.selectedItem=1;actor.statLife=50;actor.State.spiritPressure=0;Terraria.Projectile.SpawnBudget=spawnBudget;WheelCast(wheelMode);Check(!Game.projectile.Any(p=>p.active)&&actor.State.spiritualEnergy==100&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0,"Failed wheel Dao burst rolls back energy and applies no healing or pressure");}
 SetupDao(route,"FormlessSwordWheel");Game.netMode=wheelMode;WheelDao(wheelMode,route);actor=Game.player[0];actor.selectedItem=1;actor.State.spiritualEnergy=cost-1;WheelCast(wheelMode);Check(!Game.projectile.Any(p=>p.active)&&actor.State.spiritualEnergy==cost-1&&actor.State.activeSkillCooldown==0,"Wheel Dao insufficient route energy has no effect");
 SetupDao(route,"FormlessSwordWheel");Game.netMode=wheelMode;WheelDao(wheelMode,route);actor=Game.player[0];var actualWheel=new XianXia.Content.Items.Weapons.FormlessSwordWheel{Mod=mod,Name="FormlessSwordWheel"};actualWheel.SetDefaults();actualWheel.Item.type=601;actualWheel.Item.stack=1;actualWheel.Item.ModItem=actualWheel;var actualMeta=actualWheel.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();actualMeta.SetLevel(3);actualMeta.TryAwaken();actualMeta.TryTransform((DownedBossSystem.EndgameRoute)route);actor.inventory[1]=actualWheel.Item;actor.selectedItem=1;typeof(DownedBossSystem).GetProperty("SectReputation").SetValue(null,56);
 Check(actualWheel.GetSpiritCost(actor)==(route==3?11:14),"Actual wheel ordinary attack uses route spirit cost");var damage=new StatModifier();actualWheel.ModifyWeaponDamage(actor,ref damage);actualMeta.ModifyWeaponDamage(actualWheel.Item,actor,ref damage);Check(Math.Abs(damage.Base-38)<.001f&&Math.Abs(damage.Bonus-(route==2?.51f:.36f))<.001f,"Actual wheel Dao grows base to 130 and retains refinement awakening heritage and route bonuses");
 foreach(bool missingCore in new[]{false,true}){var oldChosen=DownedBossSystem.ChosenRoute;if(missingCore)DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");else typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,(DownedBossSystem.EndgameRoute)(route==1?2:1));Check(actualWheel.GetSpiritCost(actor)==9,"Actual inactive wheel Dao falls back to nine-energy awakening");var inactiveDamage=new StatModifier();actualMeta.ModifyWeaponDamage(actualWheel.Item,actor,ref inactiveDamage);Check(inactiveDamage.Base==0&&Math.Abs(inactiveDamage.Bonus-.12f)<.001f,"Inactive wheel Dao has no base growth or route bonus");DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,oldChosen);}
}
foreach(Action reject in new Action[]{()=>Dao(route:2),()=>Dao(prefix:0),()=>Dao(kind:2),()=>Dao(level:2),()=>Dao(awakened:false),()=>{Game.player[0].State.cultivationStage=CultivationStage.Tribulation;Dao();},()=>{Game.tile[0,0].TileType=1;Dao();},()=>{DownedBossSystem.DownedBosses.Clear();Dao();},()=>{Game.player[0].inventory[2].stack=35;Dao();}}){SetupDao(name:"FormlessSwordWheel");reject();Check(Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack>0&&XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==DownedBossSystem.EndgameRoute.None,"Wheel Dao invalid or stale request preserves materials and route");}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(bool awake in new[]{false,true})foreach(CultivationStage stage in new[]{CultivationStage.QiCondensation,CultivationStage.NascentSoul}){
 SetupAwakening("BlackFurnaceWarhammer");Game.netMode=mode;var actor=Game.player[0];var grownHammer=new XianXia.Content.Items.Weapons.BlackFurnaceWarhammer{Mod=mod,Name="BlackFurnaceWarhammer"};grownHammer.SetDefaults();grownHammer.Item.type=920;grownHammer.Item.stack=1;grownHammer.Item.ModItem=grownHammer;actor.inventory[1]=grownHammer.Item;actor.selectedItem=1;actor.State.cultivationStage=stage;var meta=grownHammer.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();meta.SetLevel(3);if(awake)meta.TryAwaken();int cost=awake?10:12;
 Check(grownHammer.GetSpiritCost(actor)==cost,"Actual hammer awakening cost independent of realm and net mode");var bonus=new StatModifier();grownHammer.ModifyWeaponDamage(actor,ref bonus);meta.ModifyWeaponDamage(grownHammer.Item,actor,ref bonus);Check(Math.Abs(bonus.Bonus-(awake?.22f:.12f))<.001f&&bonus.Base==0,"Hammer awakening adds ten percent on top of three-tier refinement");actor.State.spiritualEnergy=cost-1;Check(!grownHammer.CanUseItem(actor),"Hammer rejects one below current spirit cost");actor.State.spiritualEnergy=cost;Check(grownHammer.CanUseItem(actor),"Hammer accepts exact current spirit cost");Check(grownHammer.AltFunctionUse(actor)==awake&&ArtifactSkillTransactions.HeldSkill(grownHammer.Item)==ArtifactSkill.HammerVolley&&XianXia.Common.Items.RefinedArtifact.SupportsDaoTransformation(grownHammer.Item),"Hammer exposes its own active skill and Dao route support");actor.State.cultivationStage=CultivationStage.QiAwakening;Check(!grownHammer.CanUseItem(actor),"Awakening does not bypass hammer Qi Condensation use gate");
}
foreach(Action reject in new Action[]{()=>Game.player[0].State.cultivationStage=CultivationStage.GoldenCore,()=>DownedBossSystem.DownedBosses.Remove("greenwood_medicine_king_echo"),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2),()=>Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.InscribedEquipment>().SetKind(InscriptionKind.None),()=>Game.player[0].inventory[2].stack=23}){SetupAwakening("BlackFurnaceWarhammer");reject();int stones=Game.player[0].inventory[2].stack;Awaken();Check(Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack==stones&&!XianXia.Common.Items.RefinedArtifact.IsAwakened(Game.player[0].inventory[1]),"Hammer unmet awakening requirements preserve materials and state");}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}){SetupAwakening("BlackFurnaceWarhammer");Game.netMode=mode;var originalHammer=Game.player[0].inventory[1];Awaken();Check(ReferenceEquals(originalHammer,Game.player[0].inventory[1])&&originalHammer.prefix==300&&CurrentInscription()==InscriptionKind.Greenwood&&XianXia.Common.Items.RefinedArtifact.IsAwakened(originalHammer),"Hammer awakening preserves equipment prefix inscription and growth");Check(Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"Hammer awakening consumes exactly one seal and twenty-four stones");Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();Awaken(true);Check(Game.player[0].inventory[0].stack==1,"Duplicate hammer awakening spends nothing");}
foreach(byte route in new byte[]{1,2,3}){SetupDao(route,"BlackFurnaceWarhammer");Dao(route);Check(Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir&&(byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==route,"Hammer supports all three Dao routes for shared material cost");}
void HammerCast(int mode,int type=601){if(mode==NetmodeID.SinglePlayer)ArtifactSkillTransactions.HandleRequest(Game.player[0],ArtifactSkill.HammerVolley,1,type,new Microsoft.Xna.Framework.Vector2(100,100));else Skill(ArtifactSkill.HammerVolley,type:type);}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}){
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;HammerCast(mode);var volleys=Game.projectile.Where(p=>p.active).ToArray();Check(volleys.Length==3&&volleys.All(p=>p.type==6&&p.damage==43&&p.owner==0&&p.netUpdate),"Hammer skill creates three owned 175-percent dirty hammers");for(int i=0;i<3;i++){var expected=(new Microsoft.Xna.Framework.Vector2(100,100)-Game.player[0].MountedCenter).SafeNormalize(Microsoft.Xna.Framework.Vector2.UnitX)*9;expected=expected.RotatedBy((i-1)*.24);Check(Microsoft.Xna.Framework.Vector2.DistanceSquared(volleys[i].velocity,expected)<.001f,"Hammer volley exact nine-speed fan");}Check(Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200,"Hammer skill spends thirty and shares twenty seconds");Game.player[0].State.skillRequestCooldown=0;HammerCast(mode);Check(Game.projectile.Count(p=>p.active)==3&&Game.player[0].State.spiritualEnergy==70,"Hammer duplicate skill cannot spend or create");
 for(int i=0;i<3;i++){var child=new XianXia.Content.Projectiles.FurnaceHammerProjectile();child.SetDefaults();child.Projectile.owner=0;child.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));child.Projectile.damage=volleys[i].damage;child.Projectile.knockBack=volleys[i].knockBack;child.OnKill(0);child.OnKill(0);Check(Game.projectile.Count(p=>p.active&&p.type==7)==i+1&&Game.projectile.Where(p=>p.active&&p.type==7).All(p=>p.damage==21&&p.owner==0),"Each skill hammer attempts only one half-damage impact despite duplicate callback");}
 foreach(int budget in new[]{0,1,2}){SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;Terraria.Projectile.SpawnBudget=budget;HammerCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial hammer volley removes parents without spawning impacts and restores energy");}
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;for(int i=0;i<Game.maxProjectiles-2;i++)Game.projectile[i].active=true;HammerCast(mode);Check(Game.projectile.Count(p=>p.active)==Game.maxProjectiles-2&&Game.player[0].State.spiritualEnergy==100,"Hammer volley requires three slots before consumption");
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;Game.player[0].State.spiritualEnergy=29;HammerCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==29,"Hammer volley rejects insufficient energy");SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);HammerCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Hammer volley rejects dormant equipment");SetupSkill();Game.netMode=mode;HammerCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Hammer volley rejects different held artifact");
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;var actor=Game.player[0];var awakenedHammer=new XianXia.Content.Items.Weapons.BlackFurnaceWarhammer{Mod=mod,Name="BlackFurnaceWarhammer"};awakenedHammer.SetDefaults();awakenedHammer.Item.type=920;awakenedHammer.Item.stack=1;awakenedHammer.Item.ModItem=awakenedHammer;var meta=awakenedHammer.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();meta.SetLevel(3);meta.TryAwaken();actor.inventory[1]=awakenedHammer.Item;actor.altFunctionUse=2;actor.State.spiritualEnergy=29;Check(!awakenedHammer.CanUseItem(actor),"Hammer alternative use rejects below active cost");actor.State.spiritualEnergy=30;Check(awakenedHammer.CanUseItem(actor)&&awakenedHammer.AltFunctionUse(actor),"Hammer alternative use accepts exact active cost");actor.State.spiritualEnergy=100;WeaponShotTransactions.HandleRequest(actor,1,920,new Microsoft.Xna.Framework.Vector2(100,100));Check(actor.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Hammer right-click cannot consume ordinary shot resources");foreach(bool hooks in new[]{false,true})Check(!WeaponShotTransactions.FirePrepared(actor,awakenedHammer,null,default,new Microsoft.Xna.Framework.Vector2(1,0),6,25,0,hooks)&&actor.State.spiritualEnergy==100,"Prepared hammer shot rejects alternative input");HammerCast(mode,920);Check(actor.State.spiritualEnergy==70&&Game.projectile.Count(p=>p.active)==3,"Dedicated hammer request succeeds during alternative input");actor.altFunctionUse=0;foreach(var p in Game.projectile)p.active=false;actor.State.WeaponShotCooldown=0;Check(WeaponShotTransactions.FirePrepared(actor,awakenedHammer,null,default,new Microsoft.Xna.Framework.Vector2(1,0),6,25,0,mode==NetmodeID.Server)&&actor.State.spiritualEnergy==60&&Game.projectile.Count(p=>p.active)==1,"Ordinary awakened hammer remains available at ten energy during shared skill cooldown");
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;var failedImpact=new XianXia.Content.Projectiles.FurnaceHammerProjectile();failedImpact.SetDefaults();failedImpact.Projectile.owner=0;failedImpact.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));Terraria.Projectile.SpawnBudget=0;failedImpact.OnKill(0);Terraria.Projectile.SpawnBudget=-1;failedImpact.OnKill(0);Check(!Game.projectile.Any(p=>p.active),"Failed impact creation is not retried by repeated callback");
}
foreach(int invalidOwner in Enumerable.Range(0,5)){SetupSkill("BlackFurnaceWarhammer");Game.netMode=NetmodeID.Server;var safeHammer=new XianXia.Content.Projectiles.FurnaceHammerProjectile();safeHammer.SetDefaults();safeHammer.Projectile.owner=0;safeHammer.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));var saved=Game.player[0];switch(invalidOwner){case 0:safeHammer.Projectile.owner=-1;break;case 1:safeHammer.Projectile.owner=Game.maxPlayers;break;case 2:Game.player[0]=null;break;case 3:saved.active=false;break;case 4:saved.dead=true;break;}safeHammer.OnKill(0);Game.player[0]=saved;saved.active=true;saved.dead=false;safeHammer.Projectile.owner=0;safeHammer.OnKill(0);Check(!Game.projectile.Any(p=>p.active),"Invalid owner impact attempt cannot be revived by corrected owner or repeat callback");}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(CultivationStage invalidStage in new[]{CultivationStage.None,CultivationStage.QiAwakening,(CultivationStage)9,(CultivationStage)255}){SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;Game.player[0].State.cultivationStage=invalidStage;Check(!ArtifactSkillTransactions.CanUseAlternative(Game.player[0],Game.player[0].HeldItem),"Hammer alternative gate rejects below-Qi-Condensation and malformed realms");HammerCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Hammer dedicated request cannot bypass server realm gate");}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient,NetmodeID.Server})foreach(bool parentHammer in new[]{true,false})foreach(int invalidState in Enumerable.Range(0,15)){
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;Game.dedServ=true;var owner=Game.player[0];Terraria.ModLoader.ModProjectile shot=parentHammer?new XianXia.Content.Projectiles.FurnaceHammerProjectile():new XianXia.Content.Projectiles.FurnaceImpactBurst();shot.SetDefaults();var body=shot.Projectile;body.active=true;body.owner=0;shot.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));body.Center=owner.Center;body.velocity=new(9,0);int lifetime=parentHammer?90:10,size=parentHammer?32:96;
 switch(invalidState){case 0:body.owner=-1;break;case 1:body.owner=Game.maxPlayers;break;case 2:body.owner=int.MaxValue;break;case 3:Game.player[0]=null;break;case 4:owner.active=false;break;case 5:owner.dead=true;break;case 6:owner.Center=new(float.NaN,0);break;case 7:owner.velocity=new(float.PositiveInfinity,0);break;case 8:body.Center=new(float.NaN,0);break;case 9:body.velocity=new(float.PositiveInfinity,0);break;case 10:body.timeLeft=0;break;case 11:body.timeLeft=lifetime+1;break;case 12:body.rotation=float.NaN;break;case 13:body.width=size+1;break;case 14:body.Center=new(float.MaxValue,0);break;}
 Check(shot.CanDamage()==false&&shot.CanHitNPC(new Terraria.NPC{active=true,life=100})==false,"Furnace parent/impact invalid state harmless before AI");Terraria.Lighting.Calls=0;shot.AI();Check(Terraria.Lighting.Calls==0,"Invalid furnace projectile performs no lighting");bool cancel=mode!=NetmodeID.MultiplayerClient||invalidState>=8;using var packet=new MemoryStream();using(var writer=new BinaryWriter(packet,System.Text.Encoding.UTF8,true))shot.SendExtraAI(writer);Check(packet.ToArray().SequenceEqual(new byte[]{(byte)(cancel?(parentHammer?3:1):0)}),"Furnace one-byte states distinguish cancellation and client owner waiting");
 Game.player[0]=owner;owner.active=true;owner.dead=false;owner.Center=new(0,0);owner.velocity=new(0,0);body.owner=0;body.Center=new(0,0);body.velocity=new(9,0);body.timeLeft=lifetime;body.width=body.height=size;body.rotation=0;shot.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));Check((shot.CanDamage()==false)==cancel,"Furnace old active packet cannot revive cancellation; client owner wait may recover");
 if(cancel){body.netUpdate=false;shot.AI();Check(!body.friendly&&body.hide&&body.timeLeft<=6&&body.velocity.LengthSquared()==0&&!body.netUpdate,"Cancelled furnace projectile stays inert without repeated dirtying");if(parentHammer){shot.OnKill(0);Check(!Game.projectile.Any(p=>p.active),"Cancelled hammer expiry cannot generate free impact after owner recovery");}}
 try{shot.ReceiveExtraAI(new BinaryReader(new MemoryStream()));Check(false,"Truncated furnace state must throw");}catch(EndOfStreamException){Check((shot.CanDamage()==false)==cancel,"Truncated furnace state preserves prior cancellation");}
}
foreach(bool parentHammer in new[]{true,false}){
 SetupSkill("BlackFurnaceWarhammer");Game.netMode=0;Game.dedServ=true;Terraria.ModLoader.ModProjectile shot=parentHammer?new XianXia.Content.Projectiles.FurnaceHammerProjectile():new XianXia.Content.Projectiles.FurnaceImpactBurst();shot.SetDefaults();shot.Projectile.owner=0;shot.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));shot.Projectile.Center=new(3000,0);Check(shot.CanDamage()==null,"Healthy furnace projectile retains unbounded original travel range");Check(shot.CanHitNPC(null)==false,"Furnace contact rejects null target");foreach(int invalidTarget in Enumerable.Range(0,4)){var target=new Terraria.NPC{active=true,life=100};switch(invalidTarget){case 0:target.active=false;break;case 1:target.life=0;break;case 2:target.Center=new(float.NaN,0);break;case 3:target.velocity=new(float.PositiveInfinity,0);break;}Check(shot.CanHitNPC(target)==false,"Furnace contact rejects inactive dead or malformed target");}
}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}){SetupSkill("BlackFurnaceWarhammer");Game.netMode=mode;var expiredHammer=new XianXia.Content.Projectiles.FurnaceHammerProjectile();expiredHammer.SetDefaults();expiredHammer.Projectile.owner=0;expiredHammer.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));expiredHammer.Projectile.damage=59;expiredHammer.Projectile.timeLeft=0;expiredHammer.OnKill(0);expiredHammer.OnKill(0);Check(Game.projectile.Count(p=>p.active&&p.type==7)==1&&Game.projectile.Single(p=>p.active).damage==29,"Ordinary native zero-lifetime hammer expiry still releases one half-damage impact");using var packet=new MemoryStream();expiredHammer.SendExtraAI(new BinaryWriter(packet));Check(packet.ToArray().SequenceEqual(new byte[]{2}),"Ordinary released hammer synchronizes released state separately from cancellation");expiredHammer.Projectile.timeLeft=90;expiredHammer.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));Check(expiredHammer.CanDamage()==false,"Old active packet cannot revive a hammer after normal impact release");}
SetupSkill("BlackFurnaceWarhammer");var malformedFlagsHammer=new XianXia.Content.Projectiles.FurnaceHammerProjectile();malformedFlagsHammer.SetDefaults();malformedFlagsHammer.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{255})));Check(malformedFlagsHammer.CanDamage()==false,"Malformed parent flags cancel safely");
Game.dedServ=false;
void HammerDao(int mode,byte route,byte previous=0){if(mode==NetmodeID.SinglePlayer)DaoArtifactTransactions.Handle(Game.player[0],0,600,1,601,300,1,3,true,previous,route);else Dao(route,previous:previous);}
foreach(int hammerMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(byte route in new byte[]{1,2,3}){
 SetupDao(route,"BlackFurnaceWarhammer");Game.netMode=hammerMode;var hammerOriginal=Game.player[0].inventory[1];HammerDao(hammerMode,route);var hammerMeta=hammerOriginal.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();
 Check((byte)hammerMeta.DaoRoute==route&&Game.player[0].inventory[0].stack==1&&Game.player[0].inventory[2].IsAir,"Hammer Dao transaction spends exactly one seal and thirty-six stones");Check(ReferenceEquals(hammerOriginal,Game.player[0].inventory[1])&&hammerOriginal.prefix==300&&hammerMeta.Level==3&&hammerMeta.Awakened&&CurrentInscription()==InscriptionKind.Greenwood,"Hammer Dao preserves actual equipment and growth");
 var save=new Terraria.ModLoader.IO.TagCompound();hammerMeta.SaveData(hammerOriginal,save);var restored=new XianXia.Common.Items.RefinedArtifact();restored.LoadData(hammerOriginal,save);Check((byte)restored.DaoRoute==route&&restored.Awakened,"Hammer Dao save retains each route");using(var bytes=new MemoryStream()){using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true))hammerMeta.NetSend(hammerOriginal,writer);bytes.Position=0;restored.NetReceive(hammerOriginal,new BinaryReader(bytes));Check(bytes.Length==3&&(byte)restored.DaoRoute==route,"Hammer Dao retains three-byte wire format");}
 Game.player[0].GetModPlayer<XianXia.Common.Players.InscriptionPlayer>().Initialize();HammerDao(hammerMode,route,route);Check(Game.player[0].inventory[0].stack==1&&(byte)hammerMeta.DaoRoute==route,"Hammer Dao replay cannot spend or change route");
 var actor=Game.player[0];actor.selectedItem=1;actor.statLife=50;actor.statLifeMax2=100;actor.State.spiritualEnergy=100;actor.State.spiritPressure=0;HammerCast(hammerMode);int cost=route==1?40:route==2?54:34;
 Check(Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.damage==(route==2?68:56)&&p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.FurnaceHammerProjectile>()),"Hammer Dao three-hammer burst uses route multiplier");Check(actor.State.spiritualEnergy==100-cost&&actor.State.activeSkillCooldown==1200,"Hammer Dao skill applies route cost and shared cooldown");Check(actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Hammer Dao success applies only matching route benefit or pressure");
 foreach(bool missingCore in new[]{false,true}){SetupDao(route,"BlackFurnaceWarhammer");Game.netMode=hammerMode;HammerDao(hammerMode,route);actor=Game.player[0];actor.selectedItem=1;actor.State.spiritualEnergy=100;actor.statLife=50;actor.State.spiritPressure=0;if(missingCore)DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");else typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,(DownedBossSystem.EndgameRoute)(route==1?2:1));HammerCast(hammerMode);Check(actor.State.spiritualEnergy==70&&Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.damage==43)&&actor.statLife==50&&actor.State.spiritPressure==0,"Hammer cross-world mismatch falls back to awakened skill without losing stored route");Check((byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(actor.HeldItem)==route,"Inactive hammer route stays stored for return to matching world");}
 foreach(int spawnBudget in new[]{0,1,2}){SetupDao(route,"BlackFurnaceWarhammer");Game.netMode=hammerMode;HammerDao(hammerMode,route);actor=Game.player[0];actor.selectedItem=1;actor.statLife=50;actor.State.spiritPressure=0;Terraria.Projectile.SpawnBudget=spawnBudget;HammerCast(hammerMode);Check(!Game.projectile.Any(p=>p.active)&&actor.State.spiritualEnergy==100&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0,"Failed hammer Dao burst rolls back energy and applies no healing or pressure");}
 SetupDao(route,"BlackFurnaceWarhammer");Game.netMode=hammerMode;HammerDao(hammerMode,route);actor=Game.player[0];actor.selectedItem=1;actor.State.spiritualEnergy=cost-1;HammerCast(hammerMode);Check(!Game.projectile.Any(p=>p.active)&&actor.State.spiritualEnergy==cost-1&&actor.State.activeSkillCooldown==0,"Hammer Dao insufficient route energy has no effect");
 SetupDao(route,"BlackFurnaceWarhammer");Game.netMode=hammerMode;HammerDao(hammerMode,route);actor=Game.player[0];var actualHammer=new XianXia.Content.Items.Weapons.BlackFurnaceWarhammer{Mod=mod,Name="BlackFurnaceWarhammer"};actualHammer.SetDefaults();actualHammer.Item.type=601;actualHammer.Item.stack=1;actualHammer.Item.ModItem=actualHammer;var actualMeta=actualHammer.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>();actualMeta.SetLevel(3);actualMeta.TryAwaken();actualMeta.TryTransform((DownedBossSystem.EndgameRoute)route);actor.inventory[1]=actualHammer.Item;actor.selectedItem=1;typeof(DownedBossSystem).GetProperty("SectReputation").SetValue(null,0);
 Check(actualHammer.GetSpiritCost(actor)==(route==3?12:16),"Actual hammer ordinary attack uses route spirit cost");var damage=new StatModifier();actualHammer.ModifyWeaponDamage(actor,ref damage);actualMeta.ModifyWeaponDamage(actualHammer.Item,actor,ref damage);Check(Math.Abs(damage.Base-30)<.001f&&Math.Abs(damage.Bonus-(route==2?.37f:.22f))<.001f,"Actual hammer Dao grows base to 84 and retains refinement awakening and route bonuses without reputation");
 foreach(bool missingCore in new[]{false,true}){var oldChosen=DownedBossSystem.ChosenRoute;if(missingCore)DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");else typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,(DownedBossSystem.EndgameRoute)(route==1?2:1));Check(actualHammer.GetSpiritCost(actor)==10,"Actual inactive hammer Dao falls back to ten-energy awakening");var inactiveDamage=new StatModifier();actualMeta.ModifyWeaponDamage(actualHammer.Item,actor,ref inactiveDamage);Check(inactiveDamage.Base==0&&Math.Abs(inactiveDamage.Bonus-.12f)<.001f,"Inactive hammer Dao has no base growth or route bonus");DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,oldChosen);}
}
foreach(Action reject in new Action[]{()=>Dao(route:2),()=>Dao(prefix:0),()=>Dao(kind:2),()=>Dao(level:2),()=>Dao(awakened:false),()=>{Game.player[0].State.cultivationStage=CultivationStage.Tribulation;Dao();},()=>{Game.tile[0,0].TileType=1;Dao();},()=>{DownedBossSystem.DownedBosses.Clear();Dao();},()=>{Game.player[0].inventory[2].stack=35;Dao();}}){SetupDao(name:"BlackFurnaceWarhammer");reject();Check(Game.player[0].inventory[0].stack==2&&Game.player[0].inventory[2].stack>0&&XianXia.Common.Items.RefinedArtifact.GetDaoRoute(Game.player[0].inventory[1])==DownedBossSystem.EndgameRoute.None,"Hammer Dao invalid or stale request preserves materials and route");}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(byte route in new byte[]{1,2,3}){SetupDao(route,"BlackFurnaceWarhammer");Game.netMode=mode;HammerDao(mode,route);Game.player[0].selectedItem=1;HammerCast(mode);var daoParents=Game.projectile.Where(p=>p.active&&p.type==6).ToArray();foreach(var parent in daoParents){var child=new XianXia.Content.Projectiles.FurnaceHammerProjectile();child.SetDefaults();child.Projectile.owner=0;child.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));child.Projectile.damage=parent.damage;child.OnKill(0);child.OnKill(0);}Check(daoParents.Length==3&&Game.projectile.Count(p=>p.active&&p.type==7)==3&&Game.projectile.Where(p=>p.active&&p.type==7).All(p=>p.damage==(route==2?34:28)),"Dao hammer parent multipliers retain three one-shot half-damage impacts");}
// Canonical owner inventory packets: trust direction, atomic decode and per-slot ordering.
byte[] InventoryPacket(byte owner, byte slot, ulong revision) {
    using var output = new MemoryStream(); using var writer = new BinaryWriter(output);
    writer.Write((byte)13); writer.Write(owner); writer.Write(slot); writer.Write(revision);
    Terraria.ModLoader.IO.ItemIO.Send(new Terraria.Item {type=123,stack=7,prefix=4,damage=55},writer,true,false);
    return output.ToArray();
}
void DeliverInventory(byte[] bytes,int sender=256) {
    using var reader = new BinaryReader(new MemoryStream(bytes)); mod.HandlePacket(reader,sender);
}
var inventoryOwner = new Terraria.Player {whoAmI=0,active=true}; Game.player[0]=inventoryOwner;
Game.netMode=NetmodeID.MultiplayerClient; Game.myPlayer=0;
var untouched=inventoryOwner.inventory[0];
foreach(int sender in new[]{-1,0,1,255}) DeliverInventory(InventoryPacket(0,0,1),sender);
foreach(byte owner in new byte[]{1,255}) DeliverInventory(InventoryPacket(owner,0,1));
foreach(byte slot in new byte[]{58,255}) DeliverInventory(InventoryPacket(0,slot,1));
DeliverInventory(InventoryPacket(0,0,0));
Check(ReferenceEquals(untouched,inventoryOwner.inventory[0]),"Invalid inventory authority headers cannot mutate owner slots");
byte[] completeInventoryPacket=InventoryPacket(0,0,10);
for(int length=1;length<completeInventoryPacket.Length;length++) {
    DeliverInventory(completeInventoryPacket.Take(length).ToArray());
    Check(ReferenceEquals(untouched,inventoryOwner.inventory[0]),"Every truncated inventory packet is atomic");
}
DeliverInventory(completeInventoryPacket);
var canonicalItem=inventoryOwner.inventory[0];
Check(canonicalItem.type==123&&canonicalItem.stack==7&&canonicalItem.prefix==4&&canonicalItem.damage==55,"Owner receives complete serialized item");
DeliverInventory(InventoryPacket(0,0,10)); DeliverInventory(InventoryPacket(0,0,9));
Check(ReferenceEquals(canonicalItem,inventoryOwner.inventory[0]),"Replay and stale revisions preserve canonical item identity");
DeliverInventory(InventoryPacket(0,1,1));
Check(inventoryOwner.inventory[1].type==123,"Revisions are independent for each inventory slot");
DeliverInventory(InventoryPacket(0,0,11));
Check(!ReferenceEquals(canonicalItem,inventoryOwner.inventory[0]),"Newer owner correction applies");
inventoryOwner.GetModPlayer<InventoryAuthorityPlayer>().OnEnterWorld();
DeliverInventory(InventoryPacket(0,0,1));
Check(inventoryOwner.inventory[0].type==123,"Entering a world resets received inventory revision");
var beforeServerPacket=inventoryOwner.inventory[0]; Game.netMode=NetmodeID.Server;
DeliverInventory(InventoryPacket(0,0,100));
Check(ReferenceEquals(beforeServerPacket,inventoryOwner.inventory[0]),"Server cannot accept an inventory correction from a client");
Game.netMode=NetmodeID.SinglePlayer;
int beforeOwnerSend=ModPacket.Sent.Count; AuthoritativeInventorySync.Send(inventoryOwner,0);
Check(ModPacket.Sent.Count==beforeOwnerSend,"Local inventory changes do not send owner packets");
Game.netMode=NetmodeID.Server; AuthoritativeInventorySync.Send(inventoryOwner,0);
Check(ModPacket.Sent.Count==beforeOwnerSend+1&&ModPacket.Sent.Last().Data[0]==13,"Server emits canonical owner correction");

// Favorite is local UI state, absent from canonical ItemIO payloads.
Game.netMode=NetmodeID.MultiplayerClient;
inventoryOwner.inventory[0]=new Terraria.Item {type=123,stack=2,favorited=true};
DeliverInventory(InventoryPacket(0,0,101));
Check(inventoryOwner.inventory[0].favorited&&inventoryOwner.inventory[0].stack==7,"Authority correction preserves favorite on the same item type");
inventoryOwner.inventory[0].favorited=false; DeliverInventory(InventoryPacket(0,0,102));
Check(!inventoryOwner.inventory[0].favorited,"Local unfavorite remains unfavorited after correction");
inventoryOwner.inventory[0]=new Terraria.Item {type=999,stack=1,favorited=true};
DeliverInventory(InventoryPacket(0,0,103));
Check(!inventoryOwner.inventory[0].favorited,"Different item cannot inherit the old slot favorite");
var favoriteState=inventoryOwner.GetModPlayer<InventoryAuthorityPlayer>();
inventoryOwner.inventory[0].favorited=true;
favoriteState.Apply(0,104,new Terraria.Item());
Check(inventoryOwner.inventory[0].IsAir&&!inventoryOwner.inventory[0].favorited,"Consumed slot cannot retain favorite on air");

// Buff deltas are keyed by type so slot compaction does not create false updates.
Game.netMode=NetmodeID.Server; var buffSyncOwner=new Terraria.Player {whoAmI=0,active=true};Game.player[0]=buffSyncOwner;
buffSyncOwner.buffType[0]=4;buffSyncOwner.buffTime[0]=2700;
var beforeBuffSync=AuthoritativeBuffSync.Capture(buffSyncOwner);int beforeBuffPackets=Terraria.NetMessage.BuffPackets.Count;
buffSyncOwner.buffType[0]=0;buffSyncOwner.buffTime[0]=0;buffSyncOwner.buffType[1]=4;buffSyncOwner.buffTime[1]=2700;
AuthoritativeBuffSync.SendChanges(buffSyncOwner,beforeBuffSync);
Check(Terraria.NetMessage.BuffPackets.Count==beforeBuffPackets,"Compacting unchanged buff slots does not send a false update");
buffSyncOwner.buffTime[1]=3000;buffSyncOwner.buffType[2]=2;buffSyncOwner.buffTime[2]=1800;
AuthoritativeBuffSync.SendChanges(buffSyncOwner,beforeBuffSync);
Check(Terraria.NetMessage.BuffPackets.Count==beforeBuffPackets+2,"Changed duration and new fatigue each emit one owner packet");
Check(Terraria.NetMessage.BuffPackets.TakeLast(2).All(packet=>packet.Message==55&&packet.Target==0&&packet.Owner==0),"Buff changes route only to the owning client");
int guardedBuffPackets=Terraria.NetMessage.BuffPackets.Count;buffSyncOwner.dead=true;AuthoritativeBuffSync.Send(buffSyncOwner,4,10);buffSyncOwner.dead=false;
Game.player[0]=new Terraria.Player();AuthoritativeBuffSync.Send(buffSyncOwner,4,10);
Game.netMode=NetmodeID.MultiplayerClient;AuthoritativeBuffSync.Send(buffSyncOwner,4,10);
Check(Terraria.NetMessage.BuffPackets.Count==guardedBuffPackets,"Dead replaced and client-side actors cannot send authority buffs");

// Packet dispatch tolerates unavailable slots before entering any transaction handler.
foreach(int shape in Enumerable.Range(0,5)) {
 Game.netMode=NetmodeID.Server;
 Game.player=shape==0?null:shape==1?Array.Empty<Terraria.Player>():new Terraria.Player[]{shape==2?null:new(){ModPlayersReady=shape!=3,active=true}};
 int sender=shape==4?1:0;int outputCount=ModPacket.Sent.Count;
 foreach(byte opcode in new byte[]{0,1,3,5,6,8,9,10,11,12,13}) Packet(sender,w=>{w.Write(opcode);w.Write(new byte[64]);});
 Check(ModPacket.Sent.Count==outputCount,"Unavailable packet sender slots cannot enter handlers or produce output");
}
Game.netMode=NetmodeID.MultiplayerClient;Game.myPlayer=0;
Game.player=new Terraria.Player[]{new(){active=true,whoAmI=0}};
foreach(int sender in new[]{-1,0,1,255}) {
 FullState(sender,4,0,initial);
 Check(Game.player[0].State.spiritualEnergy==0,"Only server-origin client snapshots can replace state");
}
FullState(256,4,0,initial);
Check(Game.player[0].State.spiritualEnergy==0,"Replacing the player object does not erase the slot replay guard");
new CultivationNetworkingSystem().ClearWorld();
FullState(256,4,0,initial);
Check(Game.player[0].State.spiritualEnergy==40,"Canonical server snapshot still applies on ready owner");
Game.player[0] = null;
FullState(256, 4, 0, default, 6);
Game.player[0] = new Terraria.Player { active=true, whoAmI=0 };
FullState(256, 4, 0, initial, 5);
Check(Game.player[0].State.spiritualEnergy == 0, "Release received while slot is absent still rejects unseen earlier frames");
FullState(256, 4, 0, initial, 7);
FullState(256, 4, 0, default, 6);
Check(Game.player[0].State.spiritualEnergy == 40, "A late duplicate release leaves the fresh occupant intact");
Game.player[0].ModPlayersReady = false;
FullState(256, 4, 0, initial with { Energy = 11 }, 8);
FullState(256, 4, 0, initial with { Energy = 12 }, 9);
FullState(256, 4, 0, initial with { Energy = 13 }, 8);
sessions.PostUpdatePlayers();
Check(Game.player[0].State.spiritualEnergy == 40, "Uninstalled components remain untouched");
Game.player[0].ModPlayersReady = true;
sessions.PostUpdatePlayers();
Check(Game.player[0].State.spiritualEnergy == 12, "Only the newest deferred snapshot reaches the ready player");
Game.player[0].State.spiritualEnergy = 17;
sessions.PostUpdatePlayers();
Check(Game.player[0].State.spiritualEnergy == 17, "A deferred snapshot applies exactly once");
Game.player[0] = null;
FullState(256, 4, 0, initial, 10);
FullState(256, 4, 0, default, 11);
Game.player[0] = new Terraria.Player { active=true, whoAmI=0 };
Game.player[0].State.spiritualEnergy = 19;
sessions.PostUpdatePlayers();
Check(Game.player[0].State.spiritualEnergy == 19, "A release cancels pending data without clearing the new occupant");
Game.player[0].ModPlayersReady = false;
FullState(256, 4, 0, initial, 12);
Game.player[0].ModPlayersReady = true;
FullState(256, 4, 0, initial with { Energy = 21 }, 13);
sessions.PostUpdatePlayers();
Check(Game.player[0].State.spiritualEnergy == 21, "Immediate delivery supersedes deferred state");
Game.player[0].ModPlayersReady = false;
FullState(256, 4, 0, initial, 14);
sessions.OnWorldUnload();
Game.player[0].ModPlayersReady = true;
sessions.PostUpdatePlayers();
Check(Game.player[0].State.spiritualEnergy == 21, "World unload drops pending snapshots");
foreach(int shape in Enumerable.Range(0,4)) {
 Game.player=shape==0?null:shape==1?Array.Empty<Terraria.Player>():new Terraria.Player[]{shape==2?null:new(){ModPlayersReady=false}};
 FullState(256,4,0,initial);DeliverInventory(InventoryPacket(0,0,1));
 Check(true,"Server snapshots and inventory corrections safely skip unavailable recipient components");
}
Game.player=new Terraria.Player[]{new(){active=true,whoAmI=0}};Game.netMode=NetmodeID.Server;
foreach(var unavailableNpcTable in new Terraria.NPC[][]{null,Array.Empty<Terraria.NPC>(),new Terraria.NPC[]{null}}) {
 Game.npc=unavailableNpcTable;Claim(0);
 Check(true,"Commission packets safely skip absent NPC table and entries");
}
Game.netMode = NetmodeID.MultiplayerClient;
var commissionReader = new Terraria.Player { active = true, whoAmI = 0, talkNPC = 0 };
Game.player[0] = commissionReader;
var commissionNpc = new Terraria.NPC { ModNPC = new XianXia.Content.NPCs.Town.CultivationTownNPC() };
Game.npc = [commissionNpc];
string ReadCommissionReply(short slot, uint? id = null)
{
    Game.npcChatText = "previous";
    uint request = id ?? CommissionRequests.Begin(commissionReader, slot);
    Packet(256, writer => { writer.Write((byte)2); writer.Write(slot); writer.Write(request); writer.Write("commission response"); });
    return Game.npcChatText;
}
commissionReader.Center = new(600, 0);
Check(ReadCommissionReply(0) == "commission response", "Commission reply applies at the exact interaction boundary.");
void DeliverRecoveryHint(uint id) => Packet(256, writer =>
{
    writer.Write((byte)20);
    writer.Write((short)0);
    writer.Write(id);
    writer.Write("outstanding rewards");
});
Game.npcChatText = "resident dialogue";
uint previewId = CommissionRequests.Begin(commissionReader, 0, preview: true);
Check(ReadCommissionReply(0, previewId) == "previous", "A claim receipt cannot consume the pending preview ID.");
Game.npcChatText = "resident dialogue";
DeliverRecoveryHint(previewId);
DeliverRecoveryHint(previewId);
Check(Game.npcChatText == "outstanding rewards\n\nresident dialogue", "Recovery preview preserves dialogue and is displayed once.");
uint delayedPreview = CommissionRequests.Begin(commissionReader, 0, preview: true);
uint activeClaim = CommissionRequests.Begin(commissionReader, 0);
Game.npcChatText = "waiting";
DeliverRecoveryHint(activeClaim);
Check(Game.npcChatText == "waiting", "A preview cannot use the ID of a pending claim.");
DeliverRecoveryHint(delayedPreview);
Check(Game.npcChatText == "waiting" && ReadCommissionReply(0, activeClaim) == "commission response",
    "A delayed preview cannot replace the conversation or consume a newer claim.");
DeliverRecoveryHint(delayedPreview);
Check(Game.npcChatText == "commission response", "A late hint cannot cover a delivered claim receipt.");
uint superseded = CommissionRequests.Begin(commissionReader, 0);
uint latest = CommissionRequests.Begin(commissionReader, 0);
Check(ReadCommissionReply(0, superseded) == "previous", "A superseded reply cannot update the same NPC conversation.");
Check(ReadCommissionReply(0, latest) == "commission response" && ReadCommissionReply(0, latest) == "previous",
    "Only the latest matching reply is applied, once.");
uint otherNpc = CommissionRequests.Begin(commissionReader, 1);
Check(ReadCommissionReply(0, otherNpc) == "previous", "A reply identifier cannot match a different NPC slot.");
uint previousConversation = CommissionRequests.Begin(commissionReader, 0);
CommissionRequests.Cancel(commissionReader);
Check(ReadCommissionReply(0, previousConversation) == "previous", "Closing a conversation discards its pending commission reply.");
Check(ReadCommissionReply(0) == "commission response", "A fresh request can complete after the old conversation closes.");
uint replacedResident = CommissionRequests.Begin(commissionReader, 0);
Game.npc[0] = new Terraria.NPC { ModNPC = new XianXia.Content.NPCs.Town.CultivationTownNPC() };
Check(ReadCommissionReply(0, replacedResident) == "previous", "An old receipt cannot address a different resident in the same slot.");
Game.npc[0] = commissionNpc;
Check(ReadCommissionReply(0, replacedResident) == "previous", "Restoring the old reference cannot revive a discarded receipt.");
uint replacedService = CommissionRequests.Begin(commissionReader, 0);
commissionNpc.ModNPC = new XianXia.Content.NPCs.Town.CultivationTownNPC();
Check(ReadCommissionReply(0, replacedService) == "previous", "A recycled NPC object with a new service instance cannot consume the old receipt.");
Check(ReadCommissionReply(0) == "commission response", "The replacement resident can still receive a receipt for a fresh request.");
commissionReader.Center = new(601, 0);
Check(ReadCommissionReply(0) == "previous", "A commission reply no longer applies outside conversation range.");
commissionReader.Center = new(float.NaN, 0);
Check(ReadCommissionReply(0) == "previous", "A commission reply ignores nonfinite conversation positions.");
commissionReader.Center = new(0, 0);
commissionReader.dead = true;
Check(ReadCommissionReply(0) == "previous", "A commission reply cannot update dialogue after the local player dies.");
commissionReader.dead = false;
commissionNpc.active = false;
Check(ReadCommissionReply(0) == "previous", "A commission reply cannot update dialogue after the NPC leaves.");
commissionNpc.active = true;
commissionNpc.ModNPC = null;
Check(ReadCommissionReply(0) == "previous", "A commission reply cannot update dialogue when the slot is reused by a non-service NPC.");
commissionReader.talkNPC = -1;
Check(ReadCommissionReply(-1) == "previous", "An invalid NPC slot cannot match the absence of a conversation.");

// Normal server ticks must tolerate the same slot states as packet dispatch.
foreach(int mode in new[]{0,1,2})foreach(int shape in Enumerable.Range(0,5)) {
 Game.netMode=mode;Game.player=shape==0?null:shape==1?Array.Empty<Terraria.Player>():new Terraria.Player[]{shape==2?null:new(){ModPlayersReady=shape!=3,active=true}};
 sessions.PostUpdatePlayers();
 Check(shape!=4||Game.player[0].State.NetworkWasActive==(mode==2),"Only server tracks active installed components, safely skipping unavailable slots");
}
Game.netMode=NetmodeID.Server;var joiningTickPlayer=new Terraria.Player{active=false,whoAmI=0};Game.player=new Terraria.Player[]{joiningTickPlayer};
joiningTickPlayer.State.TryInitializeNetwork(initial);sessions.PostUpdatePlayers();
Check(joiningTickPlayer.State.NetworkInitialized&&!joiningTickPlayer.State.NetworkWasActive,"Short-table joining import survives pre-active server tick");
var slotTransactions = joiningTickPlayer.GetModPlayer<InscriptionPlayer>();
slotTransactions.LastAcceptedRouteRequest = 71;
Check(slotTransactions.BeginTransaction() && slotTransactions.TryReportRouteCooldown()
    && slotTransactions.TryReportRouteUnavailable() && slotTransactions.TryReportRouteLocked()
    && slotTransactions.TryReportRouteMaterialChanged() && slotTransactions.TryReportRouteRequirement(),
    "Prime every transaction and route reply throttle before slot reuse");
sessions.PostUpdatePlayers();
joiningTickPlayer.active=true;sessions.PostUpdatePlayers();
Check(slotTransactions.LastAcceptedRouteRequest == 71 && !slotTransactions.BeginTransaction()
    && !slotTransactions.TryReportRouteLocked(), "Joining and active ticks preserve route throttles");
var departingSnapshot = initial with { Energy = 38, Pressure = 70, ArrayCooldown = 210, Weakness = 450,
    Revision = 23, SkillCooldown = 700, WardTimer = 60 };
joiningTickPlayer.State.ApplySnapshot(departingSnapshot);
sessions.PostUpdatePlayers();
Check(joiningTickPlayer.State.CaptureSnapshot() == departingSnapshot, "Active tick keeps the departing character intact");
joiningTickPlayer.active=false;sessions.PostUpdatePlayers();
Check(joiningTickPlayer.State.CaptureSnapshot() == default, "Server slot drops all old progress and timers before a replacement imports");
Check(slotTransactions.LastAcceptedRouteRequest == 0 && slotTransactions.BeginTransaction()
    && slotTransactions.TryReportRouteCooldown() && slotTransactions.TryReportRouteUnavailable()
    && slotTransactions.TryReportRouteLocked() && slotTransactions.TryReportRouteMaterialChanged()
    && slotTransactions.TryReportRouteRequirement(), "Disconnected slot releases transaction and reply throttles");
sessions.PostUpdatePlayers();
Check(!slotTransactions.BeginTransaction(), "A second inactive tick does not reset a new session again");
Check(!joiningTickPlayer.State.NetworkInitialized&&!joiningTickPlayer.State.NetworkWasActive,"Short-table disconnect still clears a previously active session");
Check(joiningTickPlayer.State.ActiveSessionRetirements == 1, "The networking update retires the initialized trial before resetting a disconnected slot");

joiningTickPlayer.active=true;
sessions.PostUpdatePlayers();
Check(joiningTickPlayer.State.CaptureSnapshot() == default && !joiningTickPlayer.State.NetworkInitialized,
    "Reactivated slot stays empty while awaiting a character");
Check(!joiningTickPlayer.State.TryInitializeNetwork(initial with { Stage = 255 })
    && joiningTickPlayer.State.CaptureSnapshot() == default, "Rejected import cannot reveal the departed character");
var replacementSave = initial with { SkillCooldown = 321, ArrayCooldown = 120 };
Check(joiningTickPlayer.State.TryInitializeNetwork(replacementSave) && joiningTickPlayer.State.CaptureSnapshot() == replacementSave,
    "Same object retains only the new character's own cooldowns");

// Thunderfall actual shared transaction: three target-relative strikes, capacity and refund boundaries.
void ThunderSkillFixture(int mode) {SetupSkill("ThunderPatternSwordCase");Game.netMode=mode;Terraria.Collision.Visible=true;Terraria.Collision.Solid=false;}
void ThunderCast(int mode,float x=200,float y=320){if(mode==NetmodeID.SinglePlayer)ArtifactSkillTransactions.HandleRequest(Game.player[0],ArtifactSkill.ThunderVolley,1,601,new Microsoft.Xna.Framework.Vector2(x,y));else Skill(ArtifactSkill.ThunderVolley,x:x,y:y);}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server}) {
 ThunderSkillFixture(mode);ThunderCast(mode);var strikes=Game.projectile.Where(p=>p.active).OrderBy(p=>p.Center.X).ToArray();
 Check(strikes.Length==3&&strikes.All(p=>p.type==11&&p.damage==37&&p.owner==0&&p.velocity.X==0&&p.velocity.Y==12),"Thunderfall actual transaction creates three owned 150-percent downward strikes");
 Check(strikes.Select((p,i)=>Math.Abs(p.Center.X-(104+i*96))<.001f&&Math.Abs(p.Center.Y-80)<.001f).All(ok=>ok),"Thunderfall target-relative spacing and drop height");
 Check(Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200,"Thunderfall exact thirty-energy and shared twenty-second cooldown");
 Game.player[0].State.skillRequestCooldown=0;ThunderCast(mode);Check(Game.projectile.Count(p=>p.active)==3&&Game.player[0].State.spiritualEnergy==70,"Thunderfall duplicate request during shared cooldown does nothing");
 foreach(int budget in new[]{0,1,2}){ThunderSkillFixture(mode);Terraria.Projectile.SpawnBudget=budget;ThunderCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Thunderfall partial creation cancels all strikes and restores energy without shared cooldown");}
 ThunderSkillFixture(mode);for(int j=0;j<Game.maxProjectiles-2;j++)Game.projectile[j].active=true;ThunderCast(mode);Check(Game.projectile.Count(p=>p.active)==Game.maxProjectiles-2&&Game.player[0].State.spiritualEnergy==100,"Thunderfall preflights three available slots");
 ThunderSkillFixture(mode);Game.player[0].State.spiritualEnergy=29;ThunderCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==29,"Thunderfall refuses below actual energy cost");
 ThunderSkillFixture(mode);Terraria.Collision.Visible=false;ThunderCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Thunderfall blocked aim or fall path refunds resources");Terraria.Collision.Visible=true;
 ThunderSkillFixture(mode);Terraria.Collision.Solid=true;ThunderCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Thunderfall refuses occupied spawn volumes");Terraria.Collision.Solid=false;
 ThunderSkillFixture(mode);Game.player[0].inventory[1].GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);ThunderCast(mode);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Thunderfall requires actually awakened held equipment");
 ThunderSkillFixture(mode);ThunderCast(mode,1e20f,1e20f);Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100,"Thunderfall rejects non-finite squared aim geometry");
}
foreach(var route in Enum.GetValues<DownedBossSystem.EndgameRoute>())Check(DaoArtifactRules.SkillCost(ArtifactSkill.ThunderVolley,route)==(route==DownedBossSystem.EndgameRoute.RebuildHeaven?36:route==DownedBossSystem.EndgameRoute.SeverHeaven?48:30),"Thunderfall uses explicit route fees");
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server,NetmodeID.MultiplayerClient}) {
 ThunderSkillFixture(mode);var owner=Game.player[0];var strike=new XianXia.Content.Projectiles.ThunderCaseStrikeProjectile{Mod=mod};strike.SetDefaults();strike.Projectile.owner=0;strike.Projectile.active=true;strike.Projectile.Center=owner.Center;strike.Projectile.velocity=new(0,12);strike.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));
 Check(strike.Projectile.DamageType==DamageClass.Melee&&strike.Projectile.netImportant&&strike.CanDamage()==null,"Thunderfall registered-source defaults keep fixed melee class and important sync");
 owner.dead=true;Check(strike.CanDamage()==false,"Invalid owner suppresses strike damage immediately");strike.AI();
 if(mode!=NetmodeID.MultiplayerClient){owner.dead=false;strike.AI();Check(strike.CanDamage()==false&&strike.Projectile.timeLeft<=6&&!strike.Projectile.friendly,"Authority cancellation is sticky after owner revival");using var bytes=new MemoryStream();strike.SendExtraAI(new BinaryWriter(bytes));Check(bytes.ToArray().SequenceEqual(new byte[]{1,1}),"Strike cancellation uses fixed melee plus cancellation state");}
}
// Thunderfall malformed geometry must leave finite, hidden, bounded cleanup on every peer.
foreach(int mode in new[]{0,1,2}) foreach(int invalid in Enumerable.Range(0,10)) {
 ThunderSkillFixture(mode);var owner=Game.player[0];var strike=new XianXia.Content.Projectiles.ThunderCaseStrikeProjectile{Mod=mod};strike.SetDefaults();var p=strike.Projectile;p.owner=0;p.active=true;p.Center=owner.Center;p.velocity=new(0,12);strike.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));
 switch(invalid){case 0:p.Center=new(float.NaN,0);break;case 1:p.Center=new(1e30f,0);break;case 2:p.velocity=new(float.PositiveInfinity,0);break;case 3:p.velocity=new(1e30f,0);break;case 4:p.rotation=float.NaN;break;case 5:p.width=25;break;case 6:p.height=81;break;case 7:p.timeLeft=181;break;case 8:p.timeLeft=0;break;case 9:p.timeLeft=-1;break;}
 Check(strike.CanDamage()==false,"Malformed Thunderfall geometry cannot deal damage before AI");Terraria.Lighting.Calls=0;strike.AI();
 Check(p.hide&&!p.friendly&&p.width==24&&p.height==80&&p.timeLeft>=0&&p.timeLeft<=6&&p.velocity.LengthSquared()==0&&float.IsFinite(p.Center.LengthSquared())&&float.IsFinite(p.rotation)&&Terraria.Lighting.Calls==0,"Malformed Thunderfall safely sanitizes geometry and skips lighting");
 Check(p.netUpdate==(mode!=1),"Only authority requests synchronization of malformed Thunderfall cancellation");p.Center=owner.Center;p.velocity=new(0,12);p.rotation=0;p.timeLeft=180;strike.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1,0})));strike.AI();Check(strike.CanDamage()==false&&p.timeLeft<=6&&p.velocity.LengthSquared()==0,"Corrected geometry and old packets cannot revive a cancelled Thunderfall");
}
foreach(int mode in new[]{0,1,2}) {
 ThunderSkillFixture(mode);var owner=Game.player[0];var strike=new XianXia.Content.Projectiles.ThunderCaseStrikeProjectile{Mod=mod};strike.SetDefaults();strike.Projectile.owner=0;strike.Projectile.Center=owner.Center;strike.Projectile.velocity=new(0,12);strike.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));owner.velocity=new(float.NaN,0);Terraria.Lighting.Calls=0;Check(strike.CanDamage()==false,"Thunderfall invalid owner velocity suppresses damage");strike.AI();Check(Terraria.Lighting.Calls==0,"Thunderfall invalid owner suppresses presentation on every peer");owner.velocity=default;Check((strike.CanDamage()==false)==(mode!=1),"Client waits for authority owner cancellation while authority remains sticky");
}
// Thunder case Dao authority effects and failure atomicity, using actual shared transactions.
foreach(int mode in new[]{0,2}) foreach(byte route in new byte[]{1,2,3}) {
 void ReadyThunderDao() {SetupDao(route,"ThunderPatternSwordCase");Game.netMode=mode;Terraria.Collision.Visible=true;Terraria.Collision.Solid=false;HammerDao(mode,route);Game.player[0].selectedItem=1;Game.player[0].statLife=50;Game.player[0].State.spiritPressure=0;}
 ReadyThunderDao();var actor=Game.player[0];ThunderCast(mode);int cost=route==1?36:route==2?48:30;
 Check(Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.type==11&&p.damage==(route==2?62:50)),"Thunder Dao skill uses actual route multiplier and three strikes");
 Check(actor.State.spiritualEnergy==100-cost&&actor.State.activeSkillCooldown==1200&&actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Thunder Dao exact cost cooldown and success-only route effects");
 foreach(int budget in new[]{0,1,2}){ReadyThunderDao();actor=Game.player[0];Terraria.Projectile.SpawnBudget=budget;ThunderCast(mode);Check(!Game.projectile.Any(p=>p.active)&&actor.State.spiritualEnergy==100&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0,"Thunder Dao partial failure restores cost without healing or pressure");}
 foreach(bool missingCore in new[]{false,true}){ReadyThunderDao();actor=Game.player[0];if(missingCore)DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");else typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,(DownedBossSystem.EndgameRoute)(route==1?2:1));ThunderCast(mode);Check(actor.State.spiritualEnergy==70&&Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.damage==37)&&actor.statLife==50&&actor.State.spiritPressure==0&&(byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(actor.HeldItem)==route,"Thunder Dao inactive world restores awakened burst and preserves stored route");}
 ReadyThunderDao();actor=Game.player[0];Terraria.Collision.Solid=true;ThunderCast(mode);Check(actor.State.spiritualEnergy==100&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0&&!Game.projectile.Any(p=>p.active),"Thunder Dao blocked geometry never grants route effects");Terraria.Collision.Solid=false;
}
// Ward Dao routes are tied to the actual eligible ward, never to another held artifact.
foreach(int mode in new[]{0,2}) foreach(byte route in new byte[]{1,2,3}) {
 void ReadyWardDao(string name="HeavenTabletWardSeal") {SetupDao(route,name);Game.netMode=mode;HammerDao(mode,route);Game.player[0].selectedItem=1;Game.hardMode=true;Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=true;Game.player[0].statLife=50;Game.player[0].State.spiritPressure=0;}
 void CastWard(){var a=Game.player[0];if(mode==0)ArtifactSkillTransactions.HandleRequest(a,ArtifactSkill.WardGuard,1,601,new(100,100));else Skill(ArtifactSkill.WardGuard);}
 ReadyWardDao();var actor=Game.player[0];CastWard();int cost=route==1?24:route==2?30:20;
 Check(actor.State.spiritualEnergy==100-cost&&actor.State.wardGuardTimer==180&&actor.State.activeSkillCooldown==1200&&actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Ward Dao exact route cost protection timer and success effects");
 actor.State.skillRequestCooldown=0;CastWard();Check(actor.State.spiritualEnergy==100-cost&&actor.statLife==(route==1?70:50)&&actor.State.spiritPressure==(route==3?8:0),"Ward Dao duplicate cannot repeat healing pressure or cost");
 ReadyWardDao();actor=Game.player[0];actor.State.spiritualEnergy=cost-1;CastWard();Check(actor.State.spiritualEnergy==cost-1&&actor.State.wardGuardTimer==0&&actor.State.activeSkillCooldown==0&&actor.statLife==50&&actor.State.spiritPressure==0,"Ward Dao insufficient energy changes no resources or effects");
 foreach(bool missingCore in new[]{false,true}){ReadyWardDao();actor=Game.player[0];if(missingCore)DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");else typeof(DownedBossSystem).GetProperty("ChosenRoute").SetValue(null,(DownedBossSystem.EndgameRoute)(route==1?2:1));CastWard();Check(actor.State.spiritualEnergy==82&&actor.State.wardGuardTimer==180&&actor.statLife==50&&actor.State.spiritPressure==0&&(byte)XianXia.Common.Items.RefinedArtifact.GetDaoRoute(actor.HeldItem)==route,"Ward Dao world mismatch restores eighteen-energy original protection without route effects");}
 ReadyWardDao("ThunderPatternSwordCase");actor=Game.player[0];actor.armor[3]=new Terraria.Item{type=200,stack=1};CastWard();Check(actor.State.spiritualEnergy==82&&actor.State.wardGuardTimer==180&&actor.statLife==50&&actor.State.spiritPressure==0,"Jade ward never borrows held thunder Dao route fees healing or pressure");
}
// Read-only panel readiness uses the same evaluator as authority casting in every network mode.
foreach(int mode in new[]{0,1,2}) foreach(ArtifactSkill skill in Enum.GetValues<ArtifactSkill>()) {
 string name=skill switch{ArtifactSkill.SwordBurst=>"CloudpiercerFlyingSword",ArtifactSkill.ArrayPulse=>"GreenwoodArrayPlate",ArtifactSkill.WardGuard=>"HeavenTabletWardSeal",ArtifactSkill.MoonCrescent=>"MoonboneDharmaSword",ArtifactSkill.WheelFormation=>"FormlessSwordWheel",ArtifactSkill.HammerVolley=>"BlackFurnaceWarhammer",ArtifactSkill.WoodgrainRecall=>"WoodgrainFlyingSword",ArtifactSkill.FlameFan=>"CinnabarTalismanFlameItem",ArtifactSkill.SpiritwoodVolley=>"SpiritwoodCrossbow",ArtifactSkill.StarSplitVolley=>"StarEclipseArbalest",ArtifactSkill.SectVolley=>"SectMechanismCrossbow",ArtifactSkill.HeavenLawVolley=>"HeavenLawArbalest",ArtifactSkill.CalamityVolley=>"StarCalamityMechanismCase",ArtifactSkill.CodexConstellation=>"ArchiveStarCodex",ArtifactSkill.DecreeTriad=>"BrokenHeavenDecree",ArtifactSkill.CauldronBloom=>"GreenwoodMedicineCauldron",ArtifactSkill.ArrayDischarge=>"ThunderTalismanArrayPlate",ArtifactSkill.TalismanShot=>"TalismanCrossbow",_=>"ThunderPatternSwordCase"};
 SetupSkill(name);Game.netMode=mode;var actor=Game.player[0];actor.State.cultivationStage=CultivationStage.DaoSevering;Game.hardMode=true;Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true;actor.statLife=50;
 if(skill==ArtifactSkill.ArrayPulse)Game.projectile[0]=CreatePulseField(actor);
 if(skill==ArtifactSkill.CauldronBloom)Game.projectile[0]=CreateBloomField(actor);
 if(skill==ArtifactSkill.ArrayDischarge)Game.projectile[0]=CreateDischargeField(actor);
 var snapshot=actor.State.CaptureSnapshot();int requestTimer=actor.State.skillRequestCooldown,life=actor.statLife,active=Game.projectile.Count(p=>p.active),panelPackets=ModPacket.Sent.Count;var item=actor.HeldItem;
 for(int repeat=0;repeat<3;repeat++)Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)==null,"All nine skill prerequisites permit read-only requests in SP client and server modes");
 Check(actor.State.CaptureSnapshot()==snapshot&&actor.State.skillRequestCooldown==requestTimer&&actor.statLife==life&&actor.HeldItem==item&&Game.projectile.Count(p=>p.active)==active&&ModPacket.Sent.Count==panelPackets,"Repeated panel preview does not consume resources heal alter inventory throttle or transmit");
 var gate = skill switch {
  ArtifactSkill.HammerVolley => CultivationStage.QiCondensation,
  ArtifactSkill.CauldronBloom or ArtifactSkill.SectVolley => CultivationStage.NascentSoul,
  ArtifactSkill.WardGuard or ArtifactSkill.HeavenLawVolley => CultivationStage.SpiritSevering,
  ArtifactSkill.CodexConstellation or ArtifactSkill.CalamityVolley => CultivationStage.Tribulation,
  _ => CultivationStage.None
 };
 if(gate != CultivationStage.None) {
  actor.State.cultivationStage = (CultivationStage)((int)gate - 1);
  Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Skills.Need"+gate
   && !ArtifactSkillTransactions.CanUseAlternative(actor,item),"Panel identifies the next required realm and rejects early alternate input");
  actor.State.cultivationStage=gate;
  Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)==null,"Exact required realm is accepted");
  if(gate>=CultivationStage.NascentSoul) {
   Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=false;
   void MissingBoss(string boss) => Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Progression.BreakthroughRequires"+boss
    && !ArtifactSkillTransactions.CanUseAlternative(actor,item),"First missing world prerequisite: "+boss);
   MissingBoss("Hardmode");
   if(skill==ArtifactSkill.WardGuard) {
    actor.armor[3]=new Terraria.Item{type=200,stack=1};
    Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)==null && !ArtifactSkillTransactions.HasAwakenedWardSeal(actor),
     "Jade permits independent guard without granting seal progression");
    actor.armor[3]=new Terraria.Item();
   }
   Game.hardMode=true;
   MissingBoss("Plantera");
   Terraria.NPC.downedPlantBoss=true;
   if(gate>=CultivationStage.SpiritSevering) MissingBoss("Golem");
   Terraria.NPC.downedGolemBoss=true;
   if(gate>=CultivationStage.Tribulation) MissingBoss("MoonLord");
   Terraria.NPC.downedMoonlord=true;
  }
  actor.State.cultivationStage=CultivationStage.DaoSevering;
 }
 actor.State.activeSkillCooldown=1;Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Skills.CoolingDown","Panel readiness reports actual shared cooldown");actor.State.activeSkillCooldown=0;
 actor.State.spiritualEnergy=0;Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Skills.NeedEnergy","Panel readiness checks actual spirit cost");actor.State.spiritualEnergy=100;
 actor.dead=true;Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Skills.Unavailable","Dead player cannot request via readiness preview");actor.dead=false;
 if(skill is ArtifactSkill.ArrayPulse or ArtifactSkill.CauldronBloom){Game.projectile[0].active=false;Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)==(skill==ArtifactSkill.ArrayPulse?"Mods.XianXia.Skills.NeedArray":"Mods.XianXia.Skills.NeedCauldron"),"Panel identifies missing usable array");Game.projectile[0].active=true;actor.statLife=actor.statLifeMax2;Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Skills.NoHealing","Panel identifies no actual injured friendly target");actor.statLife=50;}
 else if(skill!=ArtifactSkill.WardGuard){int required=skill==ArtifactSkill.TalismanShot?1:skill is ArtifactSkill.WheelFormation or ArtifactSkill.SectVolley or ArtifactSkill.CalamityVolley?5:3;for(int i=0;i<Game.maxProjectiles-required+1;i++)Game.projectile[i].active=true;Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)=="Mods.XianXia.Skills.Capacity","Panel identifies insufficient whole-burst capacity");foreach(var p in Game.projectile)p.active=false;}
 item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>().SetLevel(2);Check(ArtifactSkillTransactions.UnavailableReason(actor,skill)==(skill==ArtifactSkill.WardGuard?"Mods.XianXia.Skills.NeedWard":"Mods.XianXia.Skills.NeedArtifact"),"Panel distinguishes dormant artifact and jade alternative");
}
Check(ArtifactSkillTransactions.UnavailableReason(null,ArtifactSkill.WardGuard)=="Mods.XianXia.Skills.Unavailable","Readiness rejects absent player without side effects");
// Execute the actual responsive button against deterministic measurement, preserving requested font scale.
foreach(float scale in new[]{.75f,.8f,.85f}) {
 const string full="Long artifact route confirmation label";
 var button=new XianXia.Common.UI.ResponsiveTextButton(full,scale);button.Width.Set(70,0);button.Recalculate();
 Check(button.Text!=full&&button.Text.EndsWith("…")&&Math.Abs(button.EffectiveTextScale-scale)<.001f,"Responsive button truncation preserves requested scale instead of SetText default one");
 Check(Terraria.GameContent.FontAssets.MouseText.Value.MeasureString(button.Text).X*scale<=button.GetInnerDimensions().Width,"Responsive button suffix fits its measured available width");
 button.Width.Set(600,0);button.Recalculate();Check(button.Text==full&&Math.Abs(button.EffectiveTextScale-scale)<.001f,"Growing responsive button restores original full label and scale");
 button.SetFullText("Changed confirmation route");Check(button.Text=="Changed confirmation route"&&Math.Abs(button.EffectiveTextScale-scale)<.001f,"Dynamic confirmation labels preserve font scale");
 button.Width.Set(24,0);button.Recalculate();Check(button.Text=="","No available text width does not force an overflowing ellipsis");
 button.IsMouseHovering=true;button.DrawMeasurementOnly();Check(Game.hoverItemName=="Changed confirmation route","Truncated button retains full hover label");
}
var deferredSkillLabel = new XianXia.Common.UI.ResponsiveTextButton("", .75f);
foreach (string element in new[] { "e\u0301", "\U00010437", "\U0001F469\u200d\U0001F4BB" })
{
    string label = "甲" + element + "路线";
    var button = new XianXia.Common.UI.ResponsiveTextButton(label, 1f);
    button.Width.Set(24 + (element.Length + 1) * 7, 0);
    button.Recalculate();
    Check(button.Text == "甲…", "Narrow buttons omit a whole text element instead of displaying a broken prefix");
    button.Width.Set(24 + (element.Length + 2) * 7, 0);
    button.Recalculate();
    Check(button.Text == "甲" + element + "…", "Buttons retain the complete text element when it fits with the ellipsis");
    button.Width.Set(24 + label.Length * 7, 0);
    button.Recalculate();
    Check(button.Text == label, "The full label is displayed at its exact width");
}
deferredSkillLabel.Width.Set(300, 0);
deferredSkillLabel.Recalculate();
Check(deferredSkillLabel.Text == "", "Skill button may initialize before localization is available");
deferredSkillLabel.SetFullText("符弩贯射");
Check(deferredSkillLabel.Text == "符弩贯射", "First resolved skill label replaces the empty startup label");
deferredSkillLabel.SetFullText("Rune Shot");
deferredSkillLabel.IsMouseHovering = true;
deferredSkillLabel.DrawMeasurementOnly();
Check(deferredSkillLabel.Text == "Rune Shot" && Game.hoverItemName == "Rune Shot"
    && Math.Abs(deferredSkillLabel.EffectiveTextScale - .75f) < .001f,
    "Changing skill label language updates both the visible and hover labels at the original scale");
foreach(int pixels in new[]{320,480,720,1080,1920})foreach(float scale in new[]{.75f,1f,1.5f,2f})foreach(int maximum in new[]{410,680}) {
 float extent=CultivationPanelLayoutRules.FitExtent(pixels,scale,maximum);Check(extent>0&&extent<=maximum&&extent<=pixels/scale-20+.001f,"World route shell fits scaled viewport without a forced overflowing minimum");
}
foreach (float invalidScale in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
{
    Check(CultivationPanelLayoutRules.SafeScale(invalidScale) == 1f
        && CultivationPanelLayoutRules.FitExtent(320, invalidScale, 680) == 300f,
        "Invalid UI scaling uses the same unscaled geometry and mouse input origin");
}
foreach (float scale in new[] { .75f, 1f, 2f })
{
    float viewport = 320f / scale;
    Check(CultivationPanelLayoutRules.SafeScale(scale) == scale
        && CultivationPanelLayoutRules.ClampHudCoordinate(4000f, viewport, 120) == viewport - 120,
        "A valid high or low scale clamps the HUD to the visible right edge");
    foreach (float invalidPosition in new[] { -20f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        Check(CultivationPanelLayoutRules.ClampHudCoordinate(invalidPosition, viewport, 120) == 0,
            "Negative or invalid HUD positions resolve to the visible origin");
}
Check(CultivationPanelLayoutRules.ClampHudCoordinate(28, 80, 120) == 0,
    "A viewport narrower than the HUD anchors the bar at its leading edge");
foreach (var (width, height, expected) in new[] { (320f, 200f, 1f), (60f, 200f, .5f),
    (320f, 10f, .25f), (60f, 10f, .25f), (0f, 10f, 0f) })
{
    float drawScale = CultivationPanelLayoutRules.FitHudScale(width, height, 120, 40);
    float x = CultivationPanelLayoutRules.ClampHudCoordinate(4000, width, 120 * drawScale);
    float y = CultivationPanelLayoutRules.ClampHudCoordinate(4000, height, 40 * drawScale);
    Check(drawScale == expected && x + 120 * drawScale <= width && y + 40 * drawScale <= height,
        "The energy bar scales proportionally in narrow and short viewports before placement");
}
foreach (var (width, height, zoom) in new[] { (1920, 1080, 1f), (320, 200, 2f), (640, 240, 1.75f), (320, 200, float.NaN) })
{
    float safeZoom = float.IsFinite(zoom) ? zoom : 1f;
    var panel = CultivationPanelLayoutRules.SkillPanelBounds(width, height, zoom, 1500, 1500);
    Check(panel.Width > 0 && panel.Height > 0 && panel.Width <= 300 && panel.Height <= 300
        && panel.X + panel.Width <= width / safeZoom + .001f
        && panel.Y + panel.Height <= height / safeZoom + .001f,
        "Skill panel fits the scaled screen even when its saved position is outside the viewport.");
    float visible = panel.Height - 16 - 28;
    float lastSkill = CultivationPanelLayoutRules.RevealRow(0, visible, 246, 216, 30);
    Check(lastSkill + visible >= 246 && lastSkill <= 216,
        "Keyboard selection can reveal the last skill inside the resized viewport.");
}
foreach (var (width, height, zoom) in new[] { (1920, 1080, 1f), (320, 200, 2f), (640, 240, 1.75f), (320, 200, float.NaN) })
foreach (int labelHeight in new[] { 28, 56 })
{
    float safeZoom = float.IsFinite(zoom) ? zoom : 1f;
    var hud = CultivationPanelLayoutRules.SpiritTideHud(width, height, zoom, 620, labelHeight, 9, 18);
    Check(hud.Width > 0 && hud.Width <= 300 && hud.TextScale > 0 && hud.TextScale <= .8f
        && hud.X >= 10 && hud.X + hud.Width <= width / safeZoom - 10
        && hud.Y >= 10 && hud.Y + hud.BarOffset + 8 <= height / safeZoom - 10
        && hud.TextScale * 620 <= hud.Width + .001f && hud.BarOffset >= hud.TextScale * labelHeight + 6
        && hud.Fill == hud.Width / 2,
        "The Spirit Tide HUD fits long localized labels, the progress bar, and its margins at every supported test size");
}
foreach (float badMeasurement in new[] { -1f, 0f, float.NaN, float.PositiveInfinity })
{
    Check(CultivationPanelLayoutRules.SpiritTideHud(1280, 720, 1, badMeasurement, 20, 1, 12).Width == 0
        && CultivationPanelLayoutRules.SpiritTideHud(1280, 720, 1, 100, badMeasurement, 1, 12).Width == 0,
        "Tide HUD suppresses invalid font measurements.");
}
foreach (float measuredHeight in new[] { 72.3f, 177.1f, 233.7f, 1050.9f })
{
    var constrained = CultivationPanelLayoutRules.SpiritTideHud(640, 80, 1, 100, measuredHeight, 1, 12);
    Check(constrained.Width > 0 && constrained.Y >= 10 && constrained.Y + constrained.BarOffset + 8 <= 70
        && constrained.TextScale * measuredHeight <= 46.001f,
        "Fractional font measurements preserve the bottom margin in height-limited viewports.");
}
var ordinaryTideHud = CultivationPanelLayoutRules.SpiritTideHud(1280, 720, 1, 100, 20, 50, 24);
Check(ordinaryTideHud.Width == 300 && ordinaryTideHud.Y == 240 && ordinaryTideHud.Fill == ordinaryTideHud.Width,
    "Normal-sized Spirit Tide HUD stays at its existing height and caps over-complete progress");
Check(CultivationPanelLayoutRules.SpiritTideHud(40, 40, 2, 100, 20, 8, 12).Width == 0
    && CultivationPanelLayoutRules.SpiritTideHud(640, 480, 1, 100, 20, -1, 12).Fill == 0
    && CultivationPanelLayoutRules.SpiritTideHud(640, 480, 1, 100, 20, 4, 0).Fill == 0,
    "Unusable Spirit Tide viewports are suppressed and malformed progress never draws a negative or infinite width");
foreach (var (width, height, zoom) in new[] { (1920, 1080, 1f), (320, 200, 2f), (240, 80, 2f) })
{
    var pending = CultivationPanelLayoutRules.SpiritTideHud(width, height, zoom, 620, 48, 0, 0);
    Check(pending.Width > 0 && pending.BarOffset == 0 && pending.Fill == 0 && pending.TextScale > 0
        && pending.X >= 10 && pending.X + pending.Width <= width / zoom - 10
        && pending.Y >= 10 && pending.Y + MathF.Ceiling(48 * pending.TextScale) <= height / zoom - 10
        && 620 * pending.TextScale <= pending.Width + .001f,
        "Pending Spirit Tide text fits without reserving space for a progress bar.");
}
Check(CultivationPanelLayoutRules.SpiritTideHud(240, 80, 2, 620, 48, 1, 12).Width == 0
    && CultivationPanelLayoutRules.SpiritTideHud(240, 66, 2, 620, 48, 0, 0).Width == 0,
    "An active bar requires additional vertical space and even pending text is suppressed below its minimum.");
foreach (var (scroll, viewport, content, top, row, expected) in new[]
{
    (140f, 120f, 500f, 180f, 30f, 140f),
    (0f, 120f, 500f, 200f, 30f, 110f),
    (260f, 120f, 500f, 100f, 30f, 100f),
    (380f, 120f, 500f, 490f, 30f, 380f),
    (20f, 18f, 500f, 100f, 30f, 100f),
    (50f, 500f, 400f, 300f, 30f, 0f),
    (100f, 0f, 400f, 300f, 30f, 0f)
})
    Check(CultivationPanelLayoutRules.RevealRow(scroll, viewport, content, top, row) == expected,
        "Forging target navigation reveals the row without unnecessarily moving a visible selection");
// Route browsing is a reversible preview operation, independent of authority world mutation.
foreach(var route in new[]{DownedBossSystem.EndgameRoute.RebuildHeaven,DownedBossSystem.EndgameRoute.SeverHeaven,DownedBossSystem.EndgameRoute.AcceptStarAbyss})foreach(bool previous in new[]{false,true}){
 var chosen=DownedBossSystem.ChosenRoute;int sent=ModPacket.Sent.Count;var next=EndgameRouteTransactions.AdjacentPreview(route,previous);
 Check(next!=route&&DaoArtifactRules.Normalize((int)next)==next&&EndgameRouteTransactions.AdjacentPreview(next,!previous)==route,"Route browsing reaches a different valid preview and reverses without loss");
 Check(DownedBossSystem.ChosenRoute==chosen&&ModPacket.Sent.Count==sent,"Route browsing never commits world state or sends packets");
}
foreach(byte invalid in new byte[]{0,4,255})foreach(bool previous in new[]{false,true})Check((int)EndgameRouteTransactions.AdjacentPreview((DownedBossSystem.EndgameRoute)invalid,previous)==(previous?3:1),"Route browsing starts at first or last valid preview");
Check(CultivationPanelFocus.BindingArguments("键盘", "未绑定", null, Array.Empty<string>())
    .SequenceEqual(new object[] { "键盘", "未绑定", "未绑定" }),
    "Panel binding hints display the localized device and fallback for missing and empty assignments.");
foreach (var route in Enum.GetValues<DownedBossSystem.EndgameRoute>().Append((DownedBossSystem.EndgameRoute)255))
{
    bool validRoute = route is DownedBossSystem.EndgameRoute.RebuildHeaven
        or DownedBossSystem.EndgameRoute.SeverHeaven or DownedBossSystem.EndgameRoute.AcceptStarAbyss;
    Check(EndgameRouteTransactions.CanConfirmPreview(route, "") == validRoute
        && !EndgameRouteTransactions.CanConfirmPreview(route, "Mods.XianXia.Routes.NeedAltar"),
        "Route confirmation requires a valid selected route and no current blocker.");
}
Check(CultivationPanelFocus.BindingArguments("Gamepad", "Unbound", new[] { "DPadLeft", "LeftShoulder" },
    new[] { "DPadRight" }, null, new[] { "DPadDown" }, new[] { "A" }, new[] { "B" })
    .SequenceEqual(new object[] { "Gamepad", "DPadLeft, LeftShoulder", "DPadRight", "Unbound", "DPadDown", "A", "B" }),
    "Panel hints preserve six control positions and multiple assignments in configuration order.");
foreach (var (next, previous, up, down, confirm, expected) in new[] {
    (true, true, false, false, true, CultivationPanelFocus.NavigationAction.Ignore),
    (true, true, true, false, true, CultivationPanelFocus.NavigationAction.Ignore),
    (false, false, true, true, true, CultivationPanelFocus.NavigationAction.Ignore),
    (true, false, false, false, true, CultivationPanelFocus.NavigationAction.Next),
    (false, true, true, true, true, CultivationPanelFocus.NavigationAction.Previous),
    (false, true, false, false, false, CultivationPanelFocus.NavigationAction.Previous),
    (false, false, true, false, true, CultivationPanelFocus.NavigationAction.ScrollUp),
    (false, false, false, true, false, CultivationPanelFocus.NavigationAction.ScrollDown),
    (false, false, false, false, true, CultivationPanelFocus.NavigationAction.Confirm),
    (false, false, false, false, false, CultivationPanelFocus.NavigationAction.None)
})
    Check(CultivationPanelFocus.ResolveNavigation(next, previous, up, down, confirm) == expected,
        "Forge and route controls ignore conflicting directions and prioritize navigation over confirmation.");
// Responsive forge shell stays within the scaled viewport while preserving its design maximum.
foreach(int pixels in new[]{320,480,600,720,800,1080,1280,1920,3840})foreach(float scale in new[]{.75f,1f,1.25f,1.5f,2f,3f})foreach(int maximum in new[]{500,540}){
 float extent=InscriptionRules.PanelExtent(pixels,scale,maximum),available=pixels/scale;
 Check(float.IsFinite(extent)&&extent>0&&extent<=maximum&&extent<=available-20+.001f,"Forge shell fits scaled viewport with margin and never grows beyond its intended size");
}
foreach(float invalid in new[]{0f,-1f,float.NaN,float.PositiveInfinity})Check(InscriptionRules.PanelExtent(480,invalid,500)==InscriptionRules.PanelExtent(480,1,500),"Invalid forge UI scale falls back to finite one-scale layout");
Check(InscriptionRules.PanelExtent(1280,2,540)==540&&InscriptionRules.PanelExtent(720,2,500)==340,"720p double-scale forge keeps width and scrolls vertical content within 340 UI pixels");
// Actual target navigation rules preserve inventory-slot identity across six-row page boundaries.
foreach(int length in new[]{0,1,6,7,12,57}) {
 var slots=Enumerable.Range(0,length).Select(i=>i+1).ToArray();var unchanged=slots.ToArray();
 foreach(bool previous in new[]{false,true}) {
  Check(InscriptionRules.AdjacentTarget(slots,-1,previous)==(length==0?-1:previous?slots.Last():slots.First()),"Unselected forging target starts at first or last eligible slot");
  foreach(int index in Enumerable.Range(0,length)){int expected=slots[(index+(previous?length-1:1))%length];int chosen=InscriptionRules.AdjacentTarget(slots,slots[index],previous);Check(chosen==expected&&InscriptionRules.AdjacentTarget(slots,chosen,!previous)==slots[index],"Forging target selection wraps reversibly across pages and skipped tool slots");}
 }
 Check(slots.SequenceEqual(unchanged),"Forging target navigation does not mutate eligible inventory list");
}
Check(InscriptionRules.AdjacentTarget(null,0,false)==-1,"Absent forging target list has no selection");
foreach ((int count, int pages) in new[] { (0, 1), (1, 1), (6, 1), (7, 2), (12, 2), (13, 3), (57, 10) })
{
    Check(InscriptionRules.TargetPageCount(count) == pages, "Forge paging counts empty, full and partial target pages");
    Check(InscriptionRules.ClampTargetPage(-1, count) == 0, "Previous on the first page leaves the page unchanged");
    Check(InscriptionRules.ClampTargetPage(pages, count) == pages - 1, "Next on the last page leaves the page unchanged");
}
int forgePage = InscriptionRules.ClampTargetPage(1, 7);
float forgeScroll = CultivationPanelLayoutRules.RevealRow(360, 100, 550, 160, 30);
Check(forgePage == 1 && forgeScroll <= 160 && forgeScroll + 100 >= 190,
    "After clicking next near the bottom of a narrow forge viewport, the new page's first row fits");
Check(InscriptionRules.ClampTargetPage(forgePage, 6) == 0,
    "When a live inventory update removes the last page, paging returns to the last available page");
var shownForgeTarget = new InscriptionRules.TargetState(101, 3, InscriptionKind.Furnace, 2, true, 1, 1);
Check(shownForgeTarget == new InscriptionRules.TargetState(101, 3, InscriptionKind.Furnace, 2, true, 1, 1),
    "An unchanged forge preview retains the target");
foreach (var changedForgeTarget in new[]
{
    shownForgeTarget with { Type = 0 },
    shownForgeTarget with { Prefix = 4 },
    shownForgeTarget with { Kind = InscriptionKind.Thunder },
    shownForgeTarget with { Level = 3 },
    shownForgeTarget with { Awakened = false },
    shownForgeTarget with { DaoRoute = 2 },
    shownForgeTarget with { WorldRoute = 2 }
})
    Check(shownForgeTarget != changedForgeTarget, "Changes to any displayed forge target field invalidate the old snapshot");
// Shared lightning inherits parent class, reads both flags atomically and cannot revive cancelled state.
XianXia.Content.Projectiles.MinorThunderboltProjectile SharedBoltFixture(int mode,bool melee){SetupSkill();Game.netMode=mode;Game.dedServ=true;Terraria.Collision.Visible=true;var bolt=new XianXia.Content.Projectiles.MinorThunderboltProjectile();bolt.SetDefaults();bolt.Projectile.owner=0;bolt.Projectile.active=true;bolt.Projectile.Center=Game.player[0].Center;bolt.Projectile.velocity=new(0,12);bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile{DamageType=melee?DamageClass.Melee:DamageClass.Magic,active=false}));return bolt;}
foreach(int mode in new[]{0,1,2})foreach(bool melee in new[]{false,true}){
 var bolt=SharedBoltFixture(mode,melee);object expected=melee?DamageClass.Melee:DamageClass.Magic;Check(bolt.CanDamage()==null&&bolt.Projectile.DamageType==expected,"Shared lightning remains valid after parent removal and inherits intended weapon class");
 using(var bytes=new MemoryStream()){bolt.SendExtraAI(new BinaryWriter(bytes));Check(bytes.ToArray().SequenceEqual(new byte[]{(byte)(melee?1:0),0}),"Shared lightning appends cancellation after existing class flag");}
 bool truncated=false;try{bolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{(byte)(melee?0:1)})));}catch(EndOfStreamException){truncated=true;}Check(truncated&&bolt.CanDamage()==null&&bolt.Projectile.DamageType==expected,"Truncated shared lightning metadata cannot partially change class or damage state");
 bolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{(byte)(melee?1:0),1})));Check(bolt.CanDamage()==false,"Shared lightning received cancellation suppresses damage immediately");bolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{(byte)(melee?1:0),0})));bolt.AI();Check(bolt.CanDamage()==false&&!bolt.Projectile.friendly&&bolt.Projectile.timeLeft<=6&&bolt.Projectile.DamageType==expected,"Old shared lightning packet cannot restore damage and preserves class");
}
foreach(int mode in new[]{0,2})foreach(bool melee in new[]{false,true}){
 var bolt=SharedBoltFixture(mode,melee);Game.player[0].State.ResetNetworkSession();Check(bolt.CanDamage()==false,"Released shared lightning rejects reused owner session before AI");bolt.AI();Check(!bolt.Projectile.friendly&&bolt.Projectile.timeLeft<=6,"Old shared lightning enters bounded owner-session cleanup");
}
{var bolt=SharedBoltFixture(0,false);var target=new Terraria.NPC{active=true,life=100};Check(bolt.CanHitNPC(target)==null,"Healthy shared lightning permits native contact");Terraria.Collision.Visible=false;Check(bolt.CanHitNPC(target)==false,"Shared lightning contact refuses blocked wall path");Terraria.Collision.Visible=true;Check(bolt.CanHitNPC(null)==false,"Shared lightning contact refuses absent NPC");}
// Medicine spirits have an independent flight lifetime, owner lease and sticky one-byte cancellation.
XianXia.Content.Projectiles.MedicineSpiritBolt MedicineBoltFixture(int mode){SetupSkill();Game.netMode=mode;Game.dedServ=true;Terraria.Collision.Visible=true;var bolt=new XianXia.Content.Projectiles.MedicineSpiritBolt();bolt.SetDefaults();bolt.Projectile.owner=0;bolt.Projectile.active=true;bolt.Projectile.Center=Game.player[0].Center;bolt.Projectile.velocity=new(10,0);bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(Game.player[0]));return bolt;}
foreach(int mode in new[]{0,1,2})foreach(int failure in Enumerable.Range(0,14)){
 var bolt=MedicineBoltFixture(mode);var owner=Game.player[0];var players=Game.player;var p=bolt.Projectile;
 Check(bolt.CanDamage()==null,"Fresh medicine spirit retains active damage");
 switch(failure){case 0:owner.dead=true;break;case 1:owner.active=false;break;case 2:p.owner=-1;break;case 3:Game.player=null;break;case 4:p.Center=new(float.NaN,0);break;case 5:p.velocity=new(float.PositiveInfinity,0);break;case 6:p.Center=new(1e30f,0);break;case 7:p.velocity=new(1e30f,0);break;case 8:p.rotation=float.NaN;break;case 9:p.timeLeft=0;break;case 10:p.timeLeft=91;break;case 11:p.width=17;break;case 12:p.height=17;break;case 13:owner.ghost=true;break;}
 Check(bolt.CanDamage()==false,"Bad medicine spirit owner geometry or lifetime is harmless before AI");Terraria.Lighting.Calls=0;bolt.AI();bool cancelled=mode!=1||failure is >=4 and <13;
 using(var bytes=new MemoryStream()){bolt.SendExtraAI(new BinaryWriter(bytes));Check(bytes.ToArray().SequenceEqual(new byte[]{(byte)(cancelled?1:0)}),"Medicine cancellation uses one byte and preserves client owner waiting");}
 Check(Terraria.Lighting.Calls==0&&(!cancelled||!p.friendly&&p.timeLeft<=6&&p.velocity.LengthSquared()==0&&float.IsFinite(p.Center.LengthSquared())&&float.IsFinite(p.rotation)),"Bad medicine spirits do no lighting and authority cleanup has finite bounded geometry");
 Game.player=players;owner.ghost=false;owner.dead=false;owner.active=true;p.owner=0;p.Center=owner.Center;p.velocity=new(10,0);p.width=p.height=16;p.timeLeft=90;p.rotation=0;bolt.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));
 Check((bolt.CanDamage()==false)==cancelled,"Old flags and restored owner cannot revive cancelled medicine spirit");
}
foreach(int mode in new[]{0,2}){
 var bolt=MedicineBoltFixture(mode);var owner=Game.player[0];owner.Center=new(3000,0);Check(bolt.CanDamage()==null,"Medicine flight retains original travel range without parent leash");owner.State.ResetNetworkSession();Check(bolt.CanDamage()==false,"Same-object reconnect invalidates an already released medicine spirit");bolt.AI();Check(!bolt.Projectile.friendly&&bolt.Projectile.timeLeft<=6,"Stale medicine spirit session cancels with bounded exit");
}
{var bolt=MedicineBoltFixture(0);var target=new Terraria.NPC{active=true,life=100};Check(bolt.CanHitNPC(target)==null,"Healthy medicine contact permits normal native hit");Terraria.Collision.Visible=false;Check(bolt.CanHitNPC(target)==false,"Medicine contact respects actual wall predicate");Terraria.Collision.Visible=true;Check(bolt.CanHitNPC(null)==false,"Medicine contact rejects absent target");target.life=0;Check(bolt.CanHitNPC(target)==false,"Medicine contact rejects dead target");}
{var replica=MedicineBoltFixture(1);bool truncated=false;try{replica.ReceiveExtraAI(new BinaryReader(new MemoryStream()));}catch(EndOfStreamException){truncated=true;}Check(truncated&&replica.CanDamage()==null,"Truncated medicine cancellation leaves healthy client replica unchanged");
 replica.Projectile.DamageType=DamageClass.Melee;replica.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));Check(replica.CanDamage()==false&&replica.Projectile.DamageType==DamageClass.Magic,"Healthy client medicine replica immediately applies cancel and fixed magic class");
 replica.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));replica.AI();Check(replica.CanDamage()==false&&!replica.Projectile.friendly&&replica.Projectile.timeLeft<=6&&!replica.Projectile.netUpdate,"Old client medicine flags cannot revive cancelled replica or dirty authority state");}
// Stale field sessions cannot heal, restore energy, pulse or release another wave.
foreach(int mode in new[]{0,2})foreach(int family in new[]{0,1,2}){
 SetupSkill("GreenwoodArrayPlate");Game.netMode=mode;var owner=Game.player[0];owner.statLife=50;owner.State.spiritualEnergy=0;Game.GameUpdateCount=600;
 Terraria.ModLoader.ModProjectile field=family==0?new XianXia.Content.Projectiles.GreenwoodArrayField():family==1?new XianXia.Content.Projectiles.ThunderTalismanArray():new XianXia.Content.Projectiles.MedicineCauldronField();field.SetDefaults();field.Projectile.owner=0;field.Projectile.active=true;field.Projectile.Center=owner.Center;field.Projectile.timeLeft=family==1?225:300;field.Projectile.ai[0]=59;field.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));
 owner.State.ResetNetworkSession();Check(field.CanDamage()==false,"Stale field session disables contact before AI");
 if(family==0)Check(!((XianXia.Content.Projectiles.GreenwoodArrayField)field).CanPulse(owner),"Stale field cannot serve as a Greenwood pulse source");
 field.AI();Check(!field.Projectile.active&&owner.statLife==50&&owner.State.spiritualEnergy==0&&!Game.projectile.Any(p=>p.active),"Stale field is authority-removed without heal energy or new projectiles");
 field.Projectile.active=true;field.AI();Check(!field.Projectile.active&&owner.statLife==50&&owner.State.spiritualEnergy==0&&!Game.projectile.Any(p=>p.active),"Forced reactivation cannot resume a latched invalid field");
}
// All three older melee artifact bodies bind their original owner slot, instance and authority session.
foreach(int mode in new[]{0,2})foreach(int family in new[]{0,1,2})foreach(int failure in Enumerable.Range(0,6)) {
 SetupSkill();Game.netMode=mode;var owner=Game.player[0];var originalPlayers=Game.player;var players=originalPlayers.Length>1?originalPlayers:new Terraria.Player[]{owner,new(){whoAmI=1}};Game.player=players;var second=players[1];
 Terraria.ModLoader.ModProjectile shot=family==0?new XianXia.Content.Projectiles.FormlessSwordWheelProjectile():family==1?new XianXia.Content.Projectiles.FurnaceHammerProjectile():new XianXia.Content.Projectiles.FurnaceImpactBurst();
 shot.SetDefaults();shot.Projectile.owner=0;shot.Projectile.active=true;shot.Projectile.Center=owner.Center;shot.Projectile.velocity=new(8,0);shot.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));
 Check(shot.CanDamage()==null,"Fresh wheel hammer and impact bind a valid authority session");
 switch(failure){case 0:owner.State.ResetNetworkSession();break;case 1:players[0]=new Terraria.Player{active=true,whoAmI=0};break;case 2:players[1]=owner;shot.Projectile.owner=1;break;case 3:owner.ModPlayersReady=false;break;case 4:Game.player=null;break;case 5:Game.player=Array.Empty<Terraria.Player>();break;}
 Check(shot.CanDamage()==false,"Reused session owner instance slot or unavailable components cannot inherit artifact damage");
 if(family==1){shot.OnKill(0);Check(!Game.projectile.Any(p=>p.active),"Stale hammer destruction never creates a fresh-session impact");}
 shot.AI();Game.player=players;players[0]=owner;players[1]=second;owner.ModPlayersReady=true;shot.Projectile.owner=0;
 Check(shot.CanDamage()==false&&!shot.Projectile.friendly&&shot.Projectile.timeLeft<=6,"Restoring owner tables cannot revive cancelled artifact body");Game.player=originalPlayers;
}
// Same Player object reconnect cannot revive a strike bound to its earlier authority session.
foreach(int mode in new[]{0,2}){
 ThunderSkillFixture(mode);var owner=Game.player[0];var strike=new XianXia.Content.Projectiles.ThunderCaseStrikeProjectile();strike.SetDefaults();strike.Projectile.owner=0;strike.Projectile.Center=owner.Center;strike.Projectile.velocity=new(0,12);strike.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));
 long oldIdentity=owner.State.ArtifactOwnerSession;var saved=owner.State.CaptureSnapshot() with { Discovered=true };
 Check(!owner.State.TryInitializeNetwork(saved)&&owner.State.ArtifactOwnerSession==oldIdentity&&strike.CanDamage()==null,"Rejected duplicate import does not invalidate a live strike session");
 owner.State.ResetNetworkSession();Check(owner.State.ArtifactOwnerSession!=oldIdentity&&strike.CanDamage()==false,"Same-owner network reset immediately invalidates old strike before AI");
 Check(owner.State.TryInitializeNetwork(saved)&&strike.CanDamage()==false,"Accepted same-object rejoin cannot restore old strike damage");strike.AI();
 Check(!strike.Projectile.friendly&&strike.Projectile.timeLeft<=6&&strike.CanDamage()==false,"Rejoined owner strike locks cancellation and bounded cleanup");
}
foreach(int mode in new[]{0,2})foreach(bool missingAtSpawn in new[]{false,true}){
 ThunderSkillFixture(mode);var owner=Game.player[0];var strike=new XianXia.Content.Projectiles.ThunderCaseStrikeProjectile();strike.SetDefaults();strike.Projectile.owner=0;strike.Projectile.Center=owner.Center;strike.Projectile.velocity=new(0,12);owner.ModPlayersReady=!missingAtSpawn;strike.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(owner));owner.ModPlayersReady=false;
 Check(strike.CanDamage()==false,"Unavailable owner components cannot damage or throw during session validation");strike.AI();owner.ModPlayersReady=true;Check(strike.CanDamage()==false&&strike.Projectile.timeLeft<=6,"Restored owner components cannot revive an unbound or cancelled strike");
}
// Actual input hook: bindable panel selection is local and only explicit confirmation may request a cast.
Game.dedServ=false;var panelBindings=new ArtifactKeybindSystem();panelBindings.Load();
foreach(int mode in new[]{0,1}) {
 SetupSkill();Game.netMode=mode;Game.myPlayer=0;Game.MouseWorld=new(100,100);Game.gameMenu=Game.blockInput=Game.drawingPlayerChat=Game.playerInventory=false;var actor=Game.player[0];var input=new XianXia.Common.Players.ArtifactInputPlayer{Player=actor};input.Initialize();
 void PressPanel(params string[] names){foreach(var key in KeybindLoader.Keys.Values)key.JustPressed=false;foreach(string name in names)KeybindLoader.Keys[name].JustPressed=true;input.ProcessTriggers(new Terraria.GameInput.TriggersSet());}
 int count=ModPacket.Sent.Count;var snapshot=actor.State.CaptureSnapshot();PressPanel("SkillPanelNext");Check(input.SelectedPanelSkill==ArtifactSkill.SwordBurst,"Panel navigation begins at held artifact");
 var visited=new HashSet<ArtifactSkill>();for(int i=0;i<19;i++){visited.Add(input.SelectedPanelSkill.Value);PressPanel("SkillPanelNext");}
 Check(visited.Count==19&&input.SelectedPanelSkill==ArtifactSkill.SwordBurst,"Panel navigation reaches all nineteen skills and wraps");PressPanel("SkillPanelPrevious");Check(input.SelectedPanelSkill==ArtifactSkill.TalismanShot,"Previous wraps across first skill");PressPanel("SkillPanelNext");
 Check(actor.State.CaptureSnapshot()==snapshot&&ModPacket.Sent.Count==count&&!Game.projectile.Any(p=>p.active),"Navigation never spends casts or transmits");
 PressPanel("SkillPanelCancel","SkillPanelCast");Check(input.SelectedPanelSkill==null&&ModPacket.Sent.Count==count&&actor.State.CaptureSnapshot()==snapshot,"Cancel takes priority over confirmation");
 PressPanel("SkillPanelNext","SkillPanelCast");Check(input.SelectedPanelSkill==ArtifactSkill.SwordBurst&&ModPacket.Sent.Count==count&&actor.State.CaptureSnapshot()==snapshot,"Selection change cannot also cast in same input frame");
 actor.State.spiritualEnergy=0;PressPanel("SkillPanelCast");Check(ModPacket.Sent.Count==count&&!Game.projectile.Any(p=>p.active),"Unavailable selected skill never sends or creates");actor.State.spiritualEnergy=100;
 PressPanel("SkillPanelCast");Check(mode==0?Game.projectile.Count(p=>p.active)==3&&actor.State.spiritualEnergy==76:ModPacket.Sent.Count==count+1&&ModPacket.Sent.Last().Data[0]==10&&ModPacket.Sent.Last().Data[1]==1&&actor.State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Explicit confirmation uses normal local authority or one client request without local creation");
 foreach(int guard in Enumerable.Range(0,9)){PressPanel("SkillPanelCancel");PressPanel("SkillPanelNext");switch(guard){case 0:Game.gameMenu=true;break;case 1:Game.blockInput=true;break;case 2:Game.drawingPlayerChat=true;break;case 3:Game.playerInventory=true;break;case 4:actor.dead=true;break;case 5:actor.noItems=true;break;case 6:actor.CCed=true;break;case 7:actor.State.discoveredSpiritualEnergy=false;break;case 8:actor.active=false;break;}int sent=ModPacket.Sent.Count;PressPanel("SkillPanelCast");Check(input.SelectedPanelSkill==null&&ModPacket.Sent.Count==sent,"Unavailable UI/input context clears selection and cannot confirm a stale skill");Game.gameMenu=Game.blockInput=Game.drawingPlayerChat=Game.playerInventory=false;actor.dead=actor.noItems=actor.CCed=false;actor.active=true;actor.State.discoveredSpiritualEnergy=true;}
 PressPanel("SkillPanelNext");input.UpdateDead();Check(input.SelectedPanelSkill==null,"Death hook clears selection");PressPanel("SkillPanelNext");input.OnEnterWorld();Check(input.SelectedPanelSkill==null,"World entry clears prior selection");
}
Check(ArtifactKeybindSystem.ForgeNextKey!=null&&ArtifactKeybindSystem.ForgePreviousKey!=null&&ArtifactKeybindSystem.ForgeConfirmKey!=null&&ArtifactKeybindSystem.ForgeCancelKey!=null,"All four forging navigation bindings register independently of skill controls");
foreach (bool openingRoutePanel in new[] { false, true })
foreach (bool otherWasOpen in new[] { false, true })
{
    InscriptionUISystem.OpenState = !openingRoutePanel || otherWasOpen;
    EndgameRouteUISystem.OpenState = openingRoutePanel || otherWasOpen;
    CultivationPanelFocus.CloseOtherMaterialPanel(openingRoutePanel);
    Check(InscriptionUISystem.OpenState == !openingRoutePanel && EndgameRouteUISystem.OpenState == openingRoutePanel
        && CultivationPanelFocus.MaterialPanelOpen, "Taking focus closes only the other material panel and keeps combat shortcuts suppressed.");
}
InscriptionUISystem.OpenState = EndgameRouteUISystem.OpenState = false;
Check(ArtifactKeybindSystem.ForgeScrollUpKey!=null&&ArtifactKeybindSystem.ForgeScrollDownKey!=null,"Forging page has independently bindable text scrolling");
foreach (var owner in new[] { CultivationPanelFocus.HudDragTarget.SkillPanel, CultivationPanelFocus.HudDragTarget.EnergyBar })
{
    var other = owner == CultivationPanelFocus.HudDragTarget.SkillPanel
        ? CultivationPanelFocus.HudDragTarget.EnergyBar : CultivationPanelFocus.HudDragTarget.SkillPanel;
    Check(CultivationPanelFocus.TryBeginHudDrag(owner) && !CultivationPanelFocus.TryBeginHudDrag(other),
        "An overlapping HUD cannot start a second drag in the same input frame.");
    CultivationPanelFocus.EndHudDrag(other);
    Check(CultivationPanelFocus.HudDragActive && !CultivationPanelFocus.TryBeginHudDrag(other),
        "Cancelling the non-owner leaves the first HUD drag in control.");
    CultivationPanelFocus.EndHudDrag(owner);
    Check(!CultivationPanelFocus.HudDragActive && CultivationPanelFocus.TryBeginHudDrag(other),
        "Releasing a HUD drag allows the other to acquire the next drag.");
    CultivationPanelFocus.EndHudDrag(other);
}
foreach (int mode in new[] { NetmodeID.SinglePlayer, NetmodeID.MultiplayerClient })
{
    SetupSkill();
    Game.netMode = mode;
    Game.myPlayer = 0;
    var actor = Game.player[0];
    int sent = ModPacket.Sent.Count;
    var before = actor.State.CaptureSnapshot();
    foreach (var (inventory, cursor, chat, materialPanel) in new[]
    {
        (true, false, false, false), (false, true, false, false),
        (false, false, true, false), (false, false, false, true)
    })
    {
        Game.playerInventory = inventory;
        Game.mouseItem = cursor ? new Terraria.Item { type = 200, stack = 1 } : new Terraria.Item();
        Game.drawingPlayerChat = chat;
        EndgameRouteUISystem.OpenState = materialPanel;
        Check(XianXia.Common.Players.ArtifactInputPlayer.PanelUnavailableReason(actor, ArtifactSkill.SwordBurst)
            == "Mods.XianXia.Skills.PanelInputBlocked", "Blocked skill panel shows an input reason instead of advertising a cast.");
        XianXia.Common.Players.ArtifactInputPlayer.RequestPanelSkill(actor, ArtifactSkill.SwordBurst);
        Check(ModPacket.Sent.Count == sent && actor.State.CaptureSnapshot() == before && !Game.projectile.Any(p => p.active),
            "Skill panel clicks cannot cast through inventory, occupied cursor, chat, or a material panel.");
    }
    EndgameRouteUISystem.OpenState = false;
    actor.State.spiritualEnergy = 0;
    Check(XianXia.Common.Players.ArtifactInputPlayer.PanelUnavailableReason(actor, ArtifactSkill.SwordBurst)
        == "Mods.XianXia.Skills.NeedEnergy", "Once input is available the original skill requirement is reported.");
    actor.State.spiritualEnergy = 100;
    Check(XianXia.Common.Players.ArtifactInputPlayer.PanelUnavailableReason(actor, ArtifactSkill.SwordBurst) == null,
        "A ready skill has no panel or combat blocker.");
    XianXia.Common.Players.ArtifactInputPlayer.RequestPanelSkill(actor, ArtifactSkill.SwordBurst);
    Check(mode == NetmodeID.SinglePlayer
            ? actor.State.spiritualEnergy == 76 && Game.projectile.Count(p => p.active) == 3
            : ModPacket.Sent.Count == sent + 1 && actor.State.CaptureSnapshot() == before,
        "An unobstructed skill panel click uses the usual local or network path.");
}
foreach(int mode in new[]{0,1})foreach(int focus in new[]{1,2,3,4,8}) {
 SetupSkill();Game.netMode=mode;Game.myPlayer=0;Game.playerInventory=false;InscriptionUISystem.OpenState=EndgameRouteUISystem.OpenState=false;
 var actor=Game.player[0];actor.armor[3]=new Terraria.Item{type=200,stack=1};var input=new XianXia.Common.Players.ArtifactInputPlayer{Player=actor};input.Initialize();
 foreach(var key in KeybindLoader.Keys.Values)key.JustPressed=false;ArtifactKeybindSystem.PanelNextKey.JustPressed=true;input.ProcessTriggers(new Terraria.GameInput.TriggersSet());
 Check(input.SelectedPanelSkill==ArtifactSkill.SwordBurst,"Combat selection exists before a material panel or HUD drag takes focus");
 InscriptionUISystem.OpenState=(focus&1)!=0;EndgameRouteUISystem.OpenState=(focus&2)!=0;
 Game.playerInventory=CultivationPanelFocus.MaterialPanelOpen;
    Check(CultivationPanelFocus.CanInteractWithEnergyBar(actor) == !Game.playerInventory,
        "Energy bar hover and drag yield while either material panel is open");
 var draggedHud = focus == 4 ? CultivationPanelFocus.HudDragTarget.SkillPanel
     : focus == 8 ? CultivationPanelFocus.HudDragTarget.EnergyBar : CultivationPanelFocus.HudDragTarget.None;
 if (draggedHud != CultivationPanelFocus.HudDragTarget.None)
 {
     Check(CultivationPanelFocus.TryBeginHudDrag(draggedHud), "The tested HUD acquires drag focus");
     Check(CultivationPanelFocus.CanInteractWithEnergyBar(actor) == (draggedHud == CultivationPanelFocus.HudDragTarget.EnergyBar),
         "Energy bar keeps its own drag but yields interaction to an overlapping skill panel drag");
 }
 var snapshot=actor.State.CaptureSnapshot();int before=ModPacket.Sent.Count;
 ArtifactKeybindSystem.WardSkillKey.JustPressed=ArtifactKeybindSystem.ArtifactSkillKey.JustPressed=ArtifactKeybindSystem.PanelCastKey.JustPressed=true;
 input.ProcessTriggers(new Terraria.GameInput.TriggersSet());
 XianXia.Common.Players.ArtifactInputPlayer.RequestPanelSkill(actor, ArtifactSkill.SwordBurst);
 Check((CultivationPanelFocus.MaterialPanelOpen||CultivationPanelFocus.HudDragActive)&&input.SelectedPanelSkill==null&&actor.State.CaptureSnapshot()==snapshot&&ModPacket.Sent.Count==before&&!Game.projectile.Any(p=>p.active),"Material panel or HUD drag focus suppresses all combat input without casting spending or transmitting");
 CultivationPanelFocus.EndHudDrag(draggedHud);
 InscriptionUISystem.OpenState=EndgameRouteUISystem.OpenState=false;Game.playerInventory=false;foreach(var key in KeybindLoader.Keys.Values)key.JustPressed=false;ArtifactKeybindSystem.WardSkillKey.JustPressed=true;input.ProcessTriggers(new Terraria.GameInput.TriggersSet());
 Check(CultivationPanelFocus.CanInteractWithEnergyBar(actor), "Closing the material panel restores energy bar interaction");
 Check(!CultivationPanelFocus.MaterialPanelOpen&&!CultivationPanelFocus.HudDragActive&&(mode==0?actor.State.spiritualEnergy==82&&actor.State.wardGuardTimer==180:actor.State.CaptureSnapshot()==snapshot&&ModPacket.Sent.Count==before+1&&ModPacket.Sent.Last().Data[1]==3),"Releasing UI focus restores normal direct ward authority or client request path");
}
Check(ArtifactKeybindSystem.RouteNextKey!=null&&ArtifactKeybindSystem.RoutePreviousKey!=null&&ArtifactKeybindSystem.RouteConfirmKey!=null&&ArtifactKeybindSystem.RouteCancelKey!=null&&ArtifactKeybindSystem.RouteScrollUpKey!=null&&ArtifactKeybindSystem.RouteScrollDownKey!=null,"All six route browsing and text reading bindings register independently");
panelBindings.Unload();Check(ArtifactKeybindSystem.PanelNextKey==null&&ArtifactKeybindSystem.PanelPreviousKey==null&&ArtifactKeybindSystem.PanelCastKey==null&&ArtifactKeybindSystem.PanelCancelKey==null&&ArtifactKeybindSystem.ForgeNextKey==null&&ArtifactKeybindSystem.ForgePreviousKey==null&&ArtifactKeybindSystem.ForgeConfirmKey==null&&ArtifactKeybindSystem.ForgeCancelKey==null,"Unload releases panel and forging bindings");
Check(ArtifactKeybindSystem.RouteNextKey==null&&ArtifactKeybindSystem.RoutePreviousKey==null&&ArtifactKeybindSystem.RouteConfirmKey==null&&ArtifactKeybindSystem.RouteCancelKey==null&&ArtifactKeybindSystem.RouteScrollUpKey==null&&ArtifactKeybindSystem.RouteScrollDownKey==null,"Unload releases route and text scrolling bindings");
Check(ArtifactKeybindSystem.ForgeScrollUpKey==null&&ArtifactKeybindSystem.ForgeScrollDownKey==null,"Unload releases forging scrolling bindings");
// Actual Thunder Sword hit hook: owner authority, lifecycle, minimum half damage and no observer/server RNG.
XianXia.Content.Projectiles.ThunderSwordProjectile ThunderProcFixture(int mode,int local=0,int damage=201) {
 Game.myPlayer=0;SetupSkill("ThunderPatternSwordCase");Game.netMode=mode;Game.myPlayer=local;Game.rand=new Terraria.RandomStub{Roll=0};
 var sword=new XianXia.Content.Projectiles.ThunderSwordProjectile{Mod=mod};sword.SetDefaults();sword.Projectile.owner=0;sword.Projectile.damage=damage;
 sword.Projectile.Center=new Microsoft.Xna.Framework.Vector2(100,300);sword.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(13,0);sword.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));return sword;
}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient}) foreach(int damage in new[]{1,2,201}) {
 var sword=ThunderProcFixture(mode,0,damage);var target=new Terraria.NPC{Center=new Microsoft.Xna.Framework.Vector2(200,300)};
 int before=Terraria.Projectile.SpawnCalls;var resources=Game.player[0].State.CaptureSnapshot();sword.OnHitNPC(target,default,1);var call=Terraria.Projectile.LastSpawn;
 Check(Terraria.Projectile.SpawnCalls==before+1&&Game.projectile.Count(p=>p.active)==1&&Game.rand.BoolCalls==1,"Actual owner hit produces one proc from one successful probability roll in singleplayer and client mode");
 Check(call.Damage==Math.Max(1,damage/2)&&call.Owner==0&&call.Type==ModContent.ProjectileType<XianXia.Content.Projectiles.MinorThunderboltProjectile>()&&Math.Abs(call.Knockback-.5f)<.001f,"Actual thunder proc keeps half/minimum damage owner type and knockback");
 Check(call.Position.X>=168&&call.Position.X<232&&call.Position.Y==60&&call.Velocity.X==0&&call.Velocity.Y==12
  &&call.Source is Terraria.DataStructures.EntitySource_Parent parent&&ReferenceEquals(parent.Entity,sword.Projectile),"Actual proc preserves target-relative fall geometry and parent source");
 Check(Game.player[0].State.CaptureSnapshot()==resources,"Hit proc does not spend spiritual resources or alter skill cooldown");
}
foreach(int local in new[]{1,255}) {var sword=ThunderProcFixture(local==255?NetmodeID.Server:NetmodeID.MultiplayerClient,local);int before=Terraria.Projectile.SpawnCalls;sword.OnHitNPC(new Terraria.NPC(),default,1);Check(Terraria.Projectile.SpawnCalls==before&&Game.rand.BoolCalls==0,"Observer and dedicated server neither roll nor duplicate owner hit proc");}
foreach(int invalid in Enumerable.Range(0,8)) {
 var sword=ThunderProcFixture(NetmodeID.MultiplayerClient,0);var target=new Terraria.NPC{Center=new Microsoft.Xna.Framework.Vector2(200,300)};
 if(invalid==0)sword.Projectile.owner=-1;if(invalid==1)sword.Projectile.owner=Game.maxPlayers;if(invalid==2)Game.player[0].active=false;if(invalid==3)Game.player[0].dead=true;
 if(invalid==4)Game.player[0]=null;if(invalid==5)target.Center=new Microsoft.Xna.Framework.Vector2(float.NaN,300);if(invalid==6)sword.Projectile.Center=new Microsoft.Xna.Framework.Vector2(float.PositiveInfinity,300);if(invalid==7)sword.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(1e30f,0);
 int before=Terraria.Projectile.SpawnCalls;sword.OnHitNPC(target,default,1);Check(Terraria.Projectile.SpawnCalls==before&&Game.rand.BoolCalls==0,"Invalid owner lifecycle or geometry cannot roll or create proc");
}
{var sword=ThunderProcFixture(NetmodeID.MultiplayerClient,0);Game.rand.Roll=.9f;int before=Terraria.Projectile.SpawnCalls;sword.OnHitNPC(new Terraria.NPC(),default,1);Check(Terraria.Projectile.SpawnCalls==before&&Game.rand.BoolCalls==1,"Failed one-in-three roll creates no bolt");}
{var sword=ThunderProcFixture(NetmodeID.MultiplayerClient,0);foreach(var projectile in Game.projectile)projectile.active=true;int before=Terraria.Projectile.SpawnCalls;sword.OnHitNPC(new Terraria.NPC(),default,1);Check(Terraria.Projectile.SpawnCalls==before&&Game.rand.BoolCalls==0,"Full projectile pool suppresses optional proc without replacing another projectile");}
{var sword=ThunderProcFixture(NetmodeID.MultiplayerClient,0);int before=Terraria.Projectile.SpawnCalls;sword.OnHitNPC(new Terraria.NPC{active=false,life=0},default,1);Check(Terraria.Projectile.SpawnCalls==before+1,"A legitimate killing hit still gets its authority proc");}
{var sword=ThunderProcFixture(NetmodeID.Server,255);Game.dedServ=true;int light=Terraria.Lighting.Calls;sword.AI();Check(Terraria.Lighting.Calls==light,"Dedicated thunder sword AI avoids graphical lighting dependency");Game.dedServ=false;sword.AI();Check(Terraria.Lighting.Calls==light+1,"Client/singleplayer thunder sword light remains");}
foreach(int mode in new[]{NetmodeID.SinglePlayer,NetmodeID.MultiplayerClient}) {
 var sword=ThunderProcFixture(mode);int count=Terraria.Projectile.SpawnCalls;
 try{sword.ReceiveExtraAI(new BinaryReader(new MemoryStream()));Check(false,"Empty thunder sword metadata must fail");}catch(EndOfStreamException){Check(sword.CanDamage()==null,"Empty thunder sword packet preserves healthy state");}
 sword.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));sword.OnHitNPC(new Terraria.NPC(),default,1);
 Check(Terraria.Projectile.SpawnCalls==count&&Game.rand.BoolCalls==0,"Received sword cancellation prevents owner-client lightning proc without rolling");
 sword.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));sword.AI();sword.OnHitNPC(new Terraria.NPC(),default,1);
 Check(!sword.Projectile.friendly&&sword.Projectile.hide&&sword.Projectile.timeLeft<=6&&Terraria.Projectile.SpawnCalls==count&&Game.rand.BoolCalls==0,"Stale sword active packet never restores hit proc");
}
{var sword=ThunderProcFixture(NetmodeID.SinglePlayer);Game.player[0].State.ResetNetworkSession();int count=Terraria.Projectile.SpawnCalls;sword.OnHitNPC(new Terraria.NPC(),default,1);Check(sword.CanDamage()==false&&Terraria.Projectile.SpawnCalls==count&&Game.rand.BoolCalls==0,"Same-player authority session reset blocks thunder sword proc before AI");}
foreach(int mode in new[]{0,1,2}) foreach(float counter in new[]{-1f,.5f,3f,float.NaN,float.PositiveInfinity}) {
 SetupSkill();Game.netMode=mode;var bolt=new XianXia.Content.Projectiles.StarCalamityMechanismBolt();bolt.SetDefaults();bolt.Projectile.owner=0;bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));bolt.Projectile.ai[0]=counter;
 Check(bolt.CanDamage()==false,"Invalid mechanism bounce counter is harmless before update");bolt.AI();Check(!bolt.Projectile.friendly&&bolt.Projectile.hide&&bolt.Projectile.timeLeft<=6,"Invalid mechanism bounce counter cancels in all modes");
}
foreach(int mode in new[]{0,1,2}) {
 SetupSkill();Game.netMode=mode;var bolt=new XianXia.Content.Projectiles.StarCalamityMechanismBolt();bolt.SetDefaults();bolt.Projectile.owner=0;bolt.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));
 Check(!bolt.OnTileCollide(new Microsoft.Xna.Framework.Vector2(float.NaN,0))&&!bolt.Projectile.friendly&&bolt.Projectile.timeLeft<=6,"Nonfinite old collision velocity cannot inject a reflected invalid vector");
 var law=new XianXia.Content.Projectiles.HeavenLawBolt();law.SetDefaults();law.Projectile.owner=0;law.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));var cancelledLawTarget=new Terraria.NPC();law.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));law.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));law.OnHitNPC(cancelledLawTarget,default,1);Check(cancelledLawTarget.BuffDuration==0&&law.CanDamage()==false,"Cancelled law bolt never reapplies Ichor after stale active packet");
}
foreach(int mode in new[]{0,1,2}) foreach(float age in new[]{-1f,.5f,21f,float.NaN,float.PositiveInfinity,float.NegativeInfinity}) {
 SetupSkill();Game.netMode=mode;var invalidArrow=new XianXia.Content.Projectiles.CinnabarArrowProjectile();invalidArrow.SetDefaults();invalidArrow.Projectile.owner=0;invalidArrow.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));invalidArrow.Projectile.ai[0]=age;
 Check(invalidArrow.CanDamage()==false,"Invalid cinnabar arrow age blocks damage before AI");invalidArrow.AI();Check(!invalidArrow.Projectile.friendly&&invalidArrow.Projectile.hide&&invalidArrow.Projectile.ai[0]==0&&invalidArrow.Projectile.timeLeft<=6,"Invalid arrow age normalizes without restarting flight");
 invalidArrow.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));var arrowVictim=new Terraria.NPC();invalidArrow.OnHitNPC(arrowVictim,default,1);Check(arrowVictim.BuffDuration==0&&invalidArrow.CanDamage()==false,"Stale arrow active packet cannot revive burn callback");
}
foreach(int mode in new[]{0,1,2}) {
 SetupSkill();Game.netMode=mode;var guardActor=Game.player[0];guardActor.inventory[0]=wardSeal.Item;guardActor.selectedItem=0;Terraria.Collision.Visible=true;guardActor.ownedProjectileCounts[8]=1;
 var sessionWard=new XianXia.Content.Projectiles.HeavenTabletWardProjectile();sessionWard.SetDefaults();sessionWard.Projectile.active=true;sessionWard.Projectile.owner=0;sessionWard.Projectile.type=8;sessionWard.Projectile.Center=guardActor.Center+new Microsoft.Xna.Framework.Vector2(100,0);sessionWard.Projectile.ModProjectile=sessionWard;Game.projectile[0]=sessionWard.Projectile;sessionWard.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(guardActor));
 var guardHook=new XianXia.Common.Players.HeavenTabletWardPlayer{Player=guardActor};guardActor.statDefense=10;guardHook.PostUpdateEquips();Check(guardActor.statDefense==16,"Valid session ward provides its defense through equipment hook");
 if(mode!=1){guardActor.State.ResetNetworkSession();guardActor.statDefense=10;guardHook.PostUpdateEquips();Check(guardActor.statDefense==10&&sessionWard.CanDamage()==false,"Same Player session reset removes defense before ward AI");}
 sessionWard.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));sessionWard.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));guardActor.statDefense=10;guardHook.PostUpdateEquips();Check(guardActor.statDefense==10&&sessionWard.CanDamage()==false,"Received cancellation and stale packet cannot restore ward defense");
}
foreach(int mode in new[]{0,1,2}) {
 SetupSkill();Game.netMode=mode;var delayedBeam=new XianXia.Content.Projectiles.DecreeJudgementBeam();delayedBeam.SetDefaults();delayedBeam.Projectile.owner=0;delayedBeam.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));
 for(int remaining=36;remaining>=1;remaining--){delayedBeam.Projectile.timeLeft=remaining;Check(delayedBeam.CanDamage()==(remaining<18),"Decree beam preserves exact last-seventeen-frame damage window");}
 delayedBeam.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));delayedBeam.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));delayedBeam.AI();Check(delayedBeam.CanDamage()==false&&!delayedBeam.Projectile.friendly&&delayedBeam.Projectile.hide,"Cancelled decree beam cannot regain late damage window");
 delayedBeam.Projectile.timeLeft=0;Check(delayedBeam.CanDamage()==false,"Expired decree beam is harmless despite low lifetime");
}
foreach(int mode in new[]{0,1,2})foreach(float age in new[]{-1f,.5f,19f,float.NaN,float.PositiveInfinity}) {
 SetupSkill();Game.netMode=mode;var badOrb=new XianXia.Content.Projectiles.ArchiveStarOrb();badOrb.SetDefaults();badOrb.Projectile.owner=0;badOrb.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));badOrb.Projectile.ai[0]=age;Check(badOrb.CanDamage()==false,"Malformed charge cannot activate archive orb");badOrb.AI();Check(!badOrb.Projectile.friendly&&badOrb.Projectile.hide&&badOrb.Projectile.ai[0]==0&&badOrb.Projectile.timeLeft<=6,"Malformed charge normalizes and latches cancellation");badOrb.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));Check(badOrb.CanDamage()==false,"Old archive active flag cannot restore invalid charge");
}
{var sizedDecree=new XianXia.Content.Projectiles.DecreeJudgementBeam();sizedDecree.SetDefaults();Check(sizedDecree.Projectile.width==40&&sizedDecree.Projectile.height==160,"Decree beam preserves original narrow forty by one-sixty hitbox");}
foreach(int mode in new[]{0,1,2})foreach(int corruption in new[]{0,1,2,3}) {
 SetupSkill();Game.netMode=mode;var guardedOwner=Game.player[0];var lifecycleGuard=new XianXia.Common.Systems.ServerPlayerProjectileSync();
 var guardedShot=new Terraria.Projectile{active=true,friendly=true,owner=0,damage=60,timeLeft=1,tileCollide=true,ModProjectile=new XianXia.Content.Projectiles.MinorThunderboltProjectile{Mod=mod}};lifecycleGuard.OnSpawn(guardedShot,null);
 if(corruption==0)guardedShot.owner=-1;else if(corruption==1)guardedShot.owner=999;else if(corruption==2)guardedShot.owner=Game.maxPlayers;else Game.player[0]=null!;int brokenOwner=guardedShot.owner;int messages=Terraria.NetMessage.Sent.Count;
 Check(!lifecycleGuard.ValidateOwnerBeforeUpdate(guardedShot)&&!guardedShot.active&&!guardedShot.friendly&&!guardedShot.hostile&&guardedShot.hide&&guardedShot.damage==0&&!guardedShot.tileCollide,"Malformed owner retires before native projectile update and clears collision/damage");Check(guardedShot.owner==brokenOwner&&Terraria.NetMessage.Sent.Count==messages,"Corrupt owner cleanup preserves identity owner and sends no malformed packet");
 Game.player[0]=guardedOwner;guardedShot.owner=0;guardedShot.active=true;guardedShot.friendly=true;Check(!lifecycleGuard.PreAI(guardedShot)&&!guardedShot.active&&lifecycleGuard.CanDamage(guardedShot)==false,"Repair and forced activation cannot revive the same retired projectile");
}
foreach(int excluded in new[]{0,1,2}) {
 SetupSkill();var lifecycleGuard=new XianXia.Common.Systems.ServerPlayerProjectileSync();var excludedShot=new Terraria.Projectile{active=true,owner=999,damage=60,friendly=excluded!=1,hostile=excluded==1};if(excluded!=0)excludedShot.ModProjectile=new XianXia.Content.Projectiles.MinorThunderboltProjectile{Mod=excluded==1?mod:new Terraria.ModLoader.Mod()};lifecycleGuard.OnSpawn(excludedShot,null);Check(lifecycleGuard.ValidateOwnerBeforeUpdate(excludedShot)&&excludedShot.active&&excludedShot.damage==60,"Vanilla, hostile and other-mod projectiles retain their own lifecycle");
}
// Woodgrain return must never dereference a departed owner or revive after cancellation.
XianXia.Content.Projectiles.WoodgrainSwordProjectile WoodgrainFixture(int mode) {
 SetupSkill();Game.netMode=mode;Game.dedServ=true;Terraria.Collision.Visible=true;
 var sword=new XianXia.Content.Projectiles.WoodgrainSwordProjectile();sword.SetDefaults();sword.Projectile.owner=0;sword.Projectile.active=true;sword.Projectile.Center=Game.player[0].Center+new Microsoft.Xna.Framework.Vector2(100,0);sword.Projectile.velocity=new Microsoft.Xna.Framework.Vector2(4,0);sword.OnSpawn(new Terraria.DataStructures.EntitySource_Parent(new Terraria.Projectile()));return sword;
}
foreach(int mode in new[]{0,1,2})foreach(int bad in Enumerable.Range(0,13)) {
 var sword=WoodgrainFixture(mode);var p=sword.Projectile;
 switch(bad){case 0:p.owner=-1;break;case 1:p.owner=Game.maxPlayers;break;case 2:Game.player[0]=null!;break;case 3:Game.player[0].active=false;break;case 4:Game.player[0].dead=true;break;case 5:p.Center=new Microsoft.Xna.Framework.Vector2(float.NaN,0);break;case 6:p.velocity=new Microsoft.Xna.Framework.Vector2(float.MaxValue,0);break;case 7:p.rotation=float.NaN;break;case 8:p.width=41;break;case 9:p.timeLeft=91;break;case 10:p.timeLeft=0;break;case 11:Game.player[0].Center=new Microsoft.Xna.Framework.Vector2(float.NaN,0);break;case 12:Game.player[0].velocity=new Microsoft.Xna.Framework.Vector2(float.PositiveInfinity,0);break;}
 Check(sword.CanDamage()==false,"Bad woodgrain owner or geometry suppresses damage before AI");int light=Terraria.Lighting.Calls;sword.AI();Check(Terraria.Lighting.Calls==light,"Invalid woodgrain never lights or dereferences missing owner");
 if(mode!=1||bad>=5&&bad<=10){Check(!p.friendly&&p.hide&&p.timeLeft<=6,"Invalid woodgrain locks safe bounded cleanup");sword.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));Check(sword.CanDamage()==false,"Stale woodgrain active flag cannot restore damage");}
}
foreach(int mode in new[]{0,1,2}) {
 var sword=WoodgrainFixture(mode);var p=sword.Projectile;p.timeLeft=44;sword.AI();Check(p.velocity.X<4&&sword.CanDamage()==null,"Healthy woodgrain retains return steering");
 p.timeLeft=90;Check(!sword.OnTileCollide(p.velocity)&&p.timeLeft==35&&!p.tileCollide,"Woodgrain wall transition preserves 35 frame return");
 sword.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{1})));Check(sword.CanDamage()==false,"Remote cancellation immediately stops woodgrain damage");
 sword.ReceiveExtraAI(new BinaryReader(new MemoryStream(new byte[]{0})));sword.AI();Check(!p.friendly&&p.hide&&p.timeLeft<=6,"Woodgrain cancellation remains sticky on each mode");
}
foreach(int mode in new[]{0,2}) {var sword=WoodgrainFixture(mode);Game.player[0].State.ResetNetworkSession();Check(sword.CanDamage()==false,"Same-object woodgrain owner session reset immediately blocks damage");sword.AI();Check(!sword.Projectile.friendly,"Old woodgrain cannot home toward new session");}
Console.WriteLine($"Networking including actual recovery pill hooks: {assertions} assertions; buff/inventory engine boundaries mocked.");


Game.netMode=NetmodeID.MultiplayerClient;Array.Clear(TribulationEpochSystem.ClientLastSeen);
Game.player[0]=new Terraria.Player {active=true,whoAmI=0};var epochOwner=Game.player[0].State;
var activeEpochState=new CultivationSnapshot(20,3,true,5,120,2,3,1,0,0,0,0);epochOwner.ApplySnapshot(activeEpochState);
void EpochPacket(int sender,long epoch)=>Packet(sender,w=>{w.Write((byte)14);w.Write((byte)0);w.Write(epoch);});
Check(epochOwner.TribulationSession==0,"Active timer alone cannot invent a client trial identity");
EpochPacket(0,101);Check(epochOwner.TribulationSession==0,"Client-origin trial metadata rejected");
EpochPacket(256,101);Check(epochOwner.TribulationSession==101&&epochOwner.CaptureSnapshot()==activeEpochState,"Authority trial metadata changes no resource snapshot fields");
for(int length=0;length<10;length++){using var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true)){writer.Write((byte)14);writer.Write((byte)0);writer.Write(-102L);}Packet(256,w=>w.Write(bytes.ToArray()[..length]));Check(epochOwner.TribulationSession==101,"Every truncated epoch packet leaves current source unchanged");}
EpochPacket(256,-102);Check(epochOwner.TribulationSession==0&&epochOwner.CaptureSnapshot()==activeEpochState,"Retirement blocks hazards despite an older active resource snapshot");
EpochPacket(256,101);Check(epochOwner.TribulationSession==0,"Old active epoch cannot revive retired trial");
EpochPacket(256,103);Check(epochOwner.TribulationSession==103,"New trial epoch accepted");
foreach(long bad in new[]{0L,long.MinValue,-102,101}){EpochPacket(256,bad);Check(epochOwner.TribulationSession==103,"Invalid and stale epoch packets ignored");}
Game.player[0]=new Terraria.Player {active=true,whoAmI=0};Game.player[0].State.ApplySnapshot(activeEpochState);EpochPacket(256,103);Check(Game.player[0].State.TribulationSession==0,"Replaced player waits rather than accepting previous occupant epoch");
EpochPacket(256,104);Check(Game.player[0].State.TribulationSession==104,"Replaced player accepts its newer epoch");
Game.netMode=NetmodeID.Server;EpochPacket(0,long.MaxValue);Check(Game.player[0].State.TribulationSession==104,"Server never imports client trial identity");
Game.netMode=NetmodeID.MultiplayerClient;Game.myPlayer=1;
var epochSystem=new TribulationEpochSystem();
Game.player[0]=null;
EpochPacket(256,106);EpochPacket(256,105);EpochPacket(256,long.MinValue);
Game.player[0]=new Terraria.Player {active=true,whoAmI=0,ModPlayersReady=false};
Game.player[0].State.ApplySnapshot(activeEpochState);
epochSystem.PostUpdatePlayers();
Game.player[0].ModPlayersReady=true;
epochSystem.PostUpdatePlayers();
Check(Game.player[0].State.TribulationSession==106,"Early epoch survives absent slot and uninstalled mod components");
Game.player[0].ModPlayersReady=false;
EpochPacket(256,107);EpochPacket(256,-108);EpochPacket(256,107);
Game.player[0].ModPlayersReady=true;epochSystem.PostUpdatePlayers();
Check(Game.player[0].State.TribulationSession==0 && TribulationEpochSystem.ClientLastSeen[0]==108,"Deferred retirement beats delayed activity");
Game.player[0]=null;EpochPacket(256,109);
sessions.ClearWorld();
FullState(256,4,0,activeEpochState,21);
byte activityKind=MessageID.PlayerActive;
using(var activityReader=new BinaryReader(new MemoryStream(new byte[]{0,0}))) {
 var packetReader = activityReader;
 Check(!sessions.HijackGetData(ref activityKind,ref packetReader,Game.maxPlayers+1) && activityReader.BaseStream.Position==0,
    "Deactivation preserves the vanilla packet even when the slot is absent");
}
Game.player[0]=new Terraria.Player {active=true,whoAmI=0};
sessions.PostUpdatePlayers();
FullState(256,4,0,activeEpochState,21);
Check(Game.player[0].State.spiritualEnergy==0 && CultivationNetworkingSystem.ClientSnapshots[0]==21,
    "Vanilla deactivation discards a queued cultivation snapshot while retaining replay protection");
FullState(256,4,0,activeEpochState,22);
Check(Game.player[0].State.Snapshot==activeEpochState,"A fresh snapshot still reaches the reused slot");
using (var departedReader = new BinaryReader(new MemoryStream(new byte[]{0,0}))) {
 var data = departedReader;
 sessions.HijackGetData(ref activityKind, ref data, Game.maxPlayers+1);
 Check(Game.player[0].State.Snapshot == default && CultivationNetworkingSystem.ClientSnapshots[0] == 22,
    "An installed remote snapshot clears immediately when its occupant disconnects");
}
FullState(256,4,0,activeEpochState,22);
Check(Game.player[0].State.Snapshot == default,"Replaying the departed snapshot cannot restore the stale stage");
FullState(256,4,0,activeEpochState,23);
Check(Game.player[0].State.Snapshot == activeEpochState,"A new occupant accepts a newer snapshot after release");
epochSystem.PostUpdatePlayers();EpochPacket(256,109);
Check(Game.player[0].State.TribulationSession==0,"Deactivation cancels pending epoch and blocks its replay");
Game.player[0].ModPlayersReady=false;EpochPacket(256,110);epochSystem.OnWorldUnload();
Game.player[0].ModPlayersReady=true;epochSystem.PostUpdatePlayers();EpochPacket(256,1);
Check(Game.player[0].State.TribulationSession==1,"World unload clears queued epoch and previous ordering");
foreach(var (sender,slot,active) in new[]{(0,0,0),(256,1,0),(256,0,1)}) {
 sessions.ClearWorld();
 Game.player[0]=null;
 FullState(256,4,0,initial,1);
 using var input=new BinaryReader(new MemoryStream(new byte[]{(byte)slot,(byte)active}));
 var dataReader=input;
 sessions.HijackGetData(ref activityKind,ref dataReader,sender);
 Game.player[0]=new Terraria.Player{active=true,whoAmI=0};
 sessions.PostUpdatePlayers();
 Check(Game.player[0].State.spiritualEnergy==40,"Foreign sender, unrelated slot and activation cannot discard pending data");
}
Game.netMode=NetmodeID.Server;
Console.WriteLine($"Including trial metadata dispatch/replay: {assertions} assertions; runtime player transport mocked.");

// Real rune hooks share the existing authority transaction, without pill quality effects.
foreach(int existing in new[]{0,1799,1800,5400})foreach(bool immune in new[]{false,true}) {
 Game.netMode=NetmodeID.Server;Game.myPlayer=255;var actor=new Terraria.Player{whoAmI=0,selectedItem=0};Game.player[0]=actor;actor.State.NetworkInitialized=true;
 var rune=new XianXia.Content.Items.HandGenerated.LightningAvoidanceRune{Mod=mod,Name="LightningAvoidanceRune"};rune.SetDefaults();rune.Item.type=952;rune.Item.stack=2;rune.Item.ModItem=rune;actor.inventory[0]=rune.Item;
 int buff=ModContent.BuffType<XianXia.Content.Buffs.TribulationResistanceBuff>();if(existing>0)actor.AddBuff(buff,existing);actor.buffImmune[buff]=immune;
 bool ready=existing<1800&&!immune;
 Check(CultivationItemTransactions.IsProgressionItem(rune.Item)&&!PillQualitySystem.IsPill(rune.Item),"Rune uses authority inventory path without receiving pill quality bonuses");
 Check(rune.CanUseItem(actor)==ready,"Rune avoids wasting material on long existing resistance or immunity");
 CultivationItemTransactions.HandleRequest(actor,0,952);
 Check(rune.Item.stack==(ready?1:2)&&actor.buffTime[buff]==(ready?1800:existing),"Actual rune server use consumes once only for a new or extended effect");
 int stack=rune.Item.stack;CultivationItemTransactions.HandleRequest(actor,0,952);Check(rune.Item.stack==stack,"Rune replay does not consume another item");
}
{
 Game.netMode=NetmodeID.MultiplayerClient;Game.myPlayer=0;var actor=new Terraria.Player{whoAmI=0,selectedItem=0};Game.player[0]=actor;
 var rune=new XianXia.Content.Items.HandGenerated.LightningAvoidanceRune{Mod=mod,Name="LightningAvoidanceRune"};rune.SetDefaults();rune.Item.type=952;rune.Item.stack=2;rune.Item.ModItem=rune;actor.inventory[0]=rune.Item;
 int sent=ModPacket.Sent.Count;rune.UseItem(actor);
 Check(!actor.HasBuff(ModContent.BuffType<XianXia.Content.Buffs.TribulationResistanceBuff>())&&rune.Item.stack==2&&!new CultivationItemTransactions().ConsumeItem(rune.Item,actor),"Actual client rune waits without local effect or item consumption");
 Check(ModPacket.Sent.Count==sent+1&&ModPacket.Sent.Last().Data.SequenceEqual(new byte[]{5,0,184,3,0,0}),"Actual client rune sends held slot and item type in existing request");
}
Console.WriteLine($"Including authoritative lightning rune hooks: {assertions} assertions; engine boundaries mocked.");

foreach(int energy in new[]{-1,0,40,119,120,121})foreach(int pressure in new[]{0,54,55,100}) {
 Game.netMode=NetmodeID.Server;Game.myPlayer=255;var actor=new Terraria.Player{whoAmI=0,selectedItem=0};Game.player[0]=actor;actor.State.NetworkInitialized=true;actor.State.maxSpiritualEnergy=120;actor.State.spiritualEnergy=energy;actor.State.spiritPressure=pressure;
 var talisman=new XianXia.Content.Items.Materials.StarAbyssForbiddenTalisman{Mod=mod,Name="StarAbyssForbiddenTalisman"};talisman.SetDefaults();talisman.Item.type=953;talisman.Item.stack=2;talisman.Item.ModItem=talisman;actor.inventory[0]=talisman.Item;
 bool ready=energy>=0&&energy<120;Check(talisman.CanUseItem(actor)==ready,"Forbidden talisman requires a valid energy deficit");
 CultivationItemTransactions.HandleRequest(actor,0,953);
 Check(talisman.Item.stack==(ready?1:2)&&actor.State.spiritualEnergy==(ready?Math.Min(120,energy+80):energy)&&actor.State.spiritPressure==(ready?Math.Min(100,pressure+25):pressure),"Forbidden talisman grants capped recovery and charges pressure only on useful use");
 Check(actor.HasBuff(ModContent.BuffType<XianXia.Content.Buffs.SpiritualPressureDisorderBuff>())==(ready&&pressure+25>=80),"Forbidden talisman preserves exact disorder threshold");
 int stack=talisman.Item.stack;CultivationItemTransactions.HandleRequest(actor,0,953);Check(talisman.Item.stack==stack,"Forbidden talisman repeat request does not consume twice");
}
Console.WriteLine($"Including useful forbidden talisman hooks: {assertions} assertions; engine boundaries mocked.");

foreach(PillQuality grade in Enum.GetValues<PillQuality>())foreach(int scenario in Enumerable.Range(0,6)) {
 Game.netMode=NetmodeID.Server;Game.myPlayer=255;var actor=new Terraria.Player{whoAmI=0,selectedItem=0};Game.player[0]=actor;actor.State.NetworkInitialized=true;actor.State.maxSpiritualEnergy=120;actor.State.spiritualEnergy=120;
 var item=new Terraria.Item{type=954,stack=2,consumable=true,ModItem=new ModItem{Mod=mod,Name="SpringReturnPill"}};item.ModItem.Item=item;actor.inventory[0]=item;item.GetGlobalItem<PillQualitySystem>().LoadData(item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)grade},{"crafted",true}});
 int ticks=PillQualityRules.Scale(3600,grade);if(scenario!=0)actor.AddBuff(6,ticks+600);actor.AddBuff(Terraria.ID.BuffID.Regeneration,2000);
 if(scenario==2)actor.buffImmune[6]=true;if(scenario==3)actor.State.spiritPressure=10;if(scenario==4)actor.State.spiritualEnergy=100;if(scenario==5)actor.buffTime[Terraria.ID.BuffID.Regeneration]=0;
 bool high=grade is PillQuality.Fine or PillQuality.Spirit,ready=scenario==0||scenario==3||high&&(scenario==4||scenario==5);
 int energy=actor.State.spiritualEnergy,pressure=actor.State.spiritPressure,stack=item.stack;int[] times=(int[])actor.buffTime.Clone();
 Check(PillQualitySystem.CanBenefitFromBuffPill(item,actor,6,3600)==ready,"Buff pill predicate preserves main pressure and quality-only benefits");
 Check(actor.State.spiritualEnergy==energy&&actor.State.spiritPressure==pressure&&item.stack==stack&&actor.buffTime.SequenceEqual(times),"Pill benefit preview is read-only");
}
{
 Game.netMode=NetmodeID.Server;Game.myPlayer=255;var actor=new Terraria.Player{whoAmI=0,selectedItem=0};Game.player[0]=actor;actor.State.NetworkInitialized=true;actor.State.maxSpiritualEnergy=120;actor.State.spiritualEnergy=100;
 var item=new Terraria.Item{type=955,stack=2,consumable=true,ModItem=new ModItem{Mod=mod,Name="SpringReturnPill"}};item.ModItem.Item=item;actor.inventory[0]=item;item.GetGlobalItem<PillQualitySystem>().LoadData(item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)PillQuality.Fine},{"crafted",true}});
 CultivationItemTransactions.HandleRequest(actor,0,955);
 Check(item.stack==1&&actor.State.spiritualEnergy==114&&actor.buffTime[Terraria.ID.BuffID.Regeneration]==900,"Actual authority pipeline accounts for quality bonus before deciding whether use changed state");
}
Console.WriteLine($"Including multi-benefit buff pills: {assertions} assertions; engine boundaries mocked.");

foreach(string name in new[]{"FurnaceGuardPill","WindStepPill","ThunderBurstPill"})foreach(PillQuality grade in Enum.GetValues<PillQuality>())foreach(bool immune in new[]{false,true}) {
 Game.netMode=NetmodeID.Server;Game.myPlayer=255;var actor=new Terraria.Player{whoAmI=0,selectedItem=0};Game.player[0]=actor;actor.State.NetworkInitialized=true;actor.State.cultivationStage=CultivationStage.Foundation;actor.State.maxSpiritualEnergy=120;actor.State.spiritualEnergy=120;actor.State.spiritPressure=50;actor.buffImmune[Terraria.ID.BuffID.Regeneration]=true;
 ModItem combatPill=name switch{"FurnaceGuardPill"=>new XianXia.Content.Items.Materials.FurnaceGuardPill(),"WindStepPill"=>new XianXia.Content.Items.Materials.WindStepPill(),_=>new XianXia.Content.Items.Materials.ThunderBurstPill()};combatPill.Mod=mod;combatPill.Name=name;combatPill.SetDefaults();combatPill.Item.type=956;combatPill.Item.stack=2;combatPill.Item.ModItem=combatPill;actor.inventory[0]=combatPill.Item;combatPill.Item.GetGlobalItem<PillQualitySystem>().LoadData(combatPill.Item,new Terraria.ModLoader.IO.TagCompound{{"quality",(int)grade},{"crafted",true}});
 int main=name=="FurnaceGuardPill"?3:name=="WindStepPill"?4:5;actor.buffImmune[main]=immune;
 Check(combatPill.CanUseItem(actor)==!immune,"Combat pills cannot count pressure as a benefit when primary and quality benefits are unavailable");
 CultivationItemTransactions.HandleRequest(actor,0,956);
 Check(combatPill.Item.stack==(immune?2:1)&&actor.HasBuff(2)==!immune&&actor.HasBuff(main)==!immune&&actor.State.spiritPressure==50,"Combat pill immunity refusal avoids item and fatigue while preserving pressure");
}
Console.WriteLine($"Including useful combat pill gates: {assertions} assertions; engine boundaries mocked.");

foreach (bool fail in new[] { false,true }) foreach (int count in new[] { 1,5 }) {
 SetupSkill("TalismanCrossbow"); world.ClearWorld(); Game.player[0].inventory[54].stack=count; Terraria.Projectile.AllowSpawn=!fail;
 Skill(ArtifactSkill.TalismanShot);
 Check(Game.player[0].inventory[54].stack==(fail?count:count-1),"Rune Shot packet consumes one native arrow or restores last-arrow inventory on spawn failure");
 Check(Game.player[0].State.spiritualEnergy==(fail?100:82)&&Game.player[0].State.activeSkillCooldown==(fail?0:1200)&&!Game.player[0].State.ApplyingArtifactAmmo,"Rune Shot spawn outcome commits or rolls back spirit cooldown and transient ammo guard");
}
SetupSkill("TalismanCrossbow"); world.ClearWorld(); Game.player[0].inventory[54].TurnToAir(); Skill(ArtifactSkill.TalismanShot);
Check(Game.player[0].State.spiritualEnergy==100&&!Game.projectile.Any(p=>p.active),"Rune Shot rejects missing arrows without spending spirit");

// New Flame Fan identifier passes the actual skill packet dispatcher; native creation is audited separately.
SetupSkill("CinnabarTalismanFlameItem");world.ClearWorld();Skill(ArtifactSkill.FlameFan);
Check(Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.CinnabarTalismanFlame>()&&p.damage==37),"Flame Fan packet dispatch creates three canonical 150 percent flames");
Check(Game.player[0].State.spiritualEnergy==82&&Game.player[0].State.activeSkillCooldown==1200,"Flame Fan packet consumes eighteen energy and shared cooldown");
SetupSkill("CinnabarTalismanFlameItem");world.ClearWorld();Terraria.Projectile.SpawnBudget=1;Skill(ArtifactSkill.FlameFan);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Flame Fan creation removes earlier flames and rolls back energy");
Console.WriteLine($"Including Flame Fan dispatch and partial-spawn rollback: {assertions} assertions.");

SetupSkill("WoodgrainFlyingSword");world.ClearWorld();Skill(ArtifactSkill.WoodgrainRecall);
Check(Game.projectile.Count(p=>p.active)==3&&Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.WoodgrainSwordProjectile>()&&p.damage==31),"Woodgrain Recall packet dispatch creates three canonical 125 percent returning swords");
Check(Game.player[0].State.spiritualEnergy==84&&Game.player[0].State.activeSkillCooldown==1200,"Woodgrain Recall packet spends sixteen and shares cooldown");
SetupSkill("WoodgrainFlyingSword");world.ClearWorld();Terraria.Projectile.SpawnBudget=1;Skill(ArtifactSkill.WoodgrainRecall);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Woodgrain Recall creation cleans up and rolls back energy");
Console.WriteLine($"Including Woodgrain Recall packet and rollback: {assertions} assertions.");

SetupSkill("SpiritwoodCrossbow"); world.ClearWorld(); Skill(ArtifactSkill.SpiritwoodVolley);
Check(Game.projectile.Count(p=>p.active)==3 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.SpiritBoltProjectile>()&&p.damage==37),"Spiritwood volley packet dispatch creates three canonical ranged bolts");
Check(Game.player[0].State.spiritualEnergy==82&&Game.player[0].State.activeSkillCooldown==1200,"Spiritwood volley consumes eighteen energy and shared cooldown");
SetupSkill("SpiritwoodCrossbow"); world.ClearWorld(); Terraria.Projectile.SpawnBudget=1; Skill(ArtifactSkill.SpiritwoodVolley);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial spiritwood volley creation rolls back all bolts and energy");

// Ordinary attacks and alternative skills have independent costs and cooldowns.
SetupSkill("ThunderTalismanArrayPlate"); world.ClearWorld(); Game.player[0].Center=new(400,400); Game.projectile[0]=CreateDischargeField(Game.player[0]); Skill(ArtifactSkill.ArrayDischarge);
Check(Game.projectile.Count(p=>p.active)==4 && Game.projectile.Count(p=>p.active&&p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.MinorThunderboltProjectile>()&&p.damage==43)==3,"Array Discharge packet creates three canonical magic bolts and preserves field");
Check(Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200,"Array Discharge consumes thirty energy and shared cooldown");
SetupSkill("ThunderTalismanArrayPlate"); Game.player[0].Center=new(400,400); Game.projectile[0]=CreateDischargeField(Game.player[0]); Terraria.Projectile.SpawnBudget=1; Skill(ArtifactSkill.ArrayDischarge);
Check(Game.projectile.Count(p=>p.active)==1&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Array Discharge preserves field and refunds energy");
SetupSkill("GreenwoodMedicineCauldron"); world.ClearWorld(); Game.hardMode=Terraria.NPC.downedPlantBoss=true; Game.player[0].statLife=50; Game.projectile[0]=CreateBloomField(Game.player[0]); Skill(ArtifactSkill.CauldronBloom);
Check(Game.player[0].statLife==80&&Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200,"Cauldron Bloom packet heals thirty with exact energy and shared cooldown");
SetupSkill("GreenwoodMedicineCauldron"); Game.hardMode=Terraria.NPC.downedPlantBoss=true; Game.player[0].statLife=50; Skill(ArtifactSkill.CauldronBloom);
Check(Game.player[0].statLife==50&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Cauldron Bloom packet without a valid field preserves health energy and cooldown");
SetupSkill("BrokenHeavenDecree"); world.ClearWorld(); Skill(ArtifactSkill.DecreeTriad);
Check(Game.projectile.Count(p=>p.active)==3 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.DecreeJudgementBeam>()&&p.damage==37&&p.velocity.LengthSquared()==0),"Decree Triad packet creates three stationary canonical pillars");
Check(Game.player[0].State.spiritualEnergy==64&&Game.player[0].State.activeSkillCooldown==1200,"Decree Triad consumes thirty-six energy and shared cooldown");
SetupSkill("BrokenHeavenDecree"); Terraria.Projectile.SpawnBudget=1; Skill(ArtifactSkill.DecreeTriad);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Decree Triad removes created pillar and refunds energy");
SetupSkill("BrokenHeavenDecree"); Terraria.Collision.Visible=false; Skill(ArtifactSkill.DecreeTriad);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Decree Triad rejects wall-separated focus without spending"); Terraria.Collision.Visible=true;
SetupSkill("ArchiveStarCodex"); world.ClearWorld(); Game.player[0].State.cultivationStage=CultivationStage.Tribulation; Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true; Skill(ArtifactSkill.CodexConstellation);
Check(Game.projectile.Count(p=>p.active)==3 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.ArchiveStarOrb>()&&p.damage==43),"Codex Constellation packet creates three canonical charging magic orbs");
Check(Game.player[0].State.spiritualEnergy==40&&Game.player[0].State.activeSkillCooldown==1200,"Codex Constellation consumes sixty energy and shared cooldown");
SetupSkill("ArchiveStarCodex"); Game.player[0].State.cultivationStage=CultivationStage.Tribulation; Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true; Terraria.Projectile.SpawnBudget=1; Skill(ArtifactSkill.CodexConstellation);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Codex Constellation removes created orb and refunds energy");
SetupSkill("StarCalamityMechanismCase"); world.ClearWorld(); Game.player[0].State.cultivationStage=CultivationStage.Tribulation; Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true; Skill(ArtifactSkill.CalamityVolley);
Check(Game.projectile.Count(p=>p.active)==5 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.StarCalamityMechanismBolt>()&&p.damage==37),"Calamity Volley packet creates five canonical bouncing bolts");
Check(Game.player[0].State.spiritualEnergy==40&&Game.player[0].State.activeSkillCooldown==1200,"Calamity Volley consumes sixty energy and shared cooldown");
SetupSkill("StarCalamityMechanismCase"); Game.player[0].State.cultivationStage=CultivationStage.Tribulation; Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=Terraria.NPC.downedMoonlord=true; Terraria.Projectile.SpawnBudget=2; Skill(ArtifactSkill.CalamityVolley);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Calamity Volley removes created bolts and refunds energy");
SetupSkill("HeavenLawArbalest"); world.ClearWorld(); Game.player[0].State.cultivationStage=CultivationStage.SpiritSevering; Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=true; Skill(ArtifactSkill.HeavenLawVolley);
Check(Game.projectile.Count(p=>p.active)==3 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.HeavenLawBolt>()&&p.damage==43),"Heaven Law Volley packet creates three canonical Ichor bolts");
Check(Game.player[0].State.spiritualEnergy==52&&Game.player[0].State.activeSkillCooldown==1200,"Heaven Law Volley consumes forty-eight energy and shared cooldown");
SetupSkill("HeavenLawArbalest"); Game.player[0].State.cultivationStage=CultivationStage.SpiritSevering; Game.hardMode=Terraria.NPC.downedPlantBoss=Terraria.NPC.downedGolemBoss=true; Terraria.Projectile.SpawnBudget=1; Skill(ArtifactSkill.HeavenLawVolley);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Heaven Law Volley removes created bolts and refunds energy");
SetupSkill("SectMechanismCrossbow"); world.ClearWorld(); Game.hardMode=Terraria.NPC.downedPlantBoss=true; Skill(ArtifactSkill.SectVolley);
Check(Game.projectile.Count(p=>p.active)==5 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.SectMechanismBolt>()&&p.damage==37),"Sect Volley packet creates five canonical mechanism bolts");
Check(Game.player[0].State.spiritualEnergy==60&&Game.player[0].State.activeSkillCooldown==1200,"Sect Volley consumes forty energy and shared cooldown");
SetupSkill("SectMechanismCrossbow"); Game.hardMode=Terraria.NPC.downedPlantBoss=true; Terraria.Projectile.SpawnBudget=3; Skill(ArtifactSkill.SectVolley);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial Sect Volley removes all three created bolts and refunds energy");
SetupSkill("StarEclipseArbalest"); world.ClearWorld(); Skill(ArtifactSkill.StarSplitVolley);
Check(Game.projectile.Count(p=>p.active)==3 && Game.projectile.Where(p=>p.active).All(p=>p.type==ModContent.ProjectileType<XianXia.Content.Projectiles.StarEclipseSplitBolt>()&&p.damage==31),"Star split skill packet creates three canonical parent bolts");
Check(Game.player[0].State.spiritualEnergy==70&&Game.player[0].State.activeSkillCooldown==1200,"Star split skill consumes thirty energy and shared cooldown");
SetupSkill("StarEclipseArbalest"); world.ClearWorld(); Terraria.Projectile.SpawnBudget=1; Skill(ArtifactSkill.StarSplitVolley);
Check(!Game.projectile.Any(p=>p.active)&&Game.player[0].State.spiritualEnergy==100&&Game.player[0].State.activeSkillCooldown==0,"Partial star split skill creation cleans up without children and refunds energy");
foreach (int mode in new[] { 0, 1, 2 }) foreach (string name in new[] { "WoodgrainFlyingSword", "CinnabarTalismanFlameItem" }) {
 SetupSkill(name); world.ClearWorld(); Game.netMode=mode; var actor=Game.player[0];
 ModItem inputWeapon=name=="WoodgrainFlyingSword" ? new XianXia.Content.Items.Weapons.WoodgrainFlyingSword() : new XianXia.Content.Items.Weapons.CinnabarTalismanFlameItem();
 inputWeapon.Mod=mod; inputWeapon.Name=name; inputWeapon.SetDefaults(); inputWeapon.Item.type=601; inputWeapon.Item.stack=1; inputWeapon.Item.ModItem=inputWeapon;
 var refinement=inputWeapon.Item.GetGlobalItem<XianXia.Common.Items.RefinedArtifact>(); refinement.SetLevel(3); refinement.TryAwaken(); actor.inventory[1]=inputWeapon.Item; actor.selectedItem=1;
 int skillCost=name=="WoodgrainFlyingSword" ? 16 : 18;
 actor.altFunctionUse=2; actor.State.spiritualEnergy=skillCost-1; Check(!inputWeapon.CanUseItem(actor),"Actual right-click refuses less than active skill cost");
 actor.State.spiritualEnergy=skillCost; Check(inputWeapon.CanUseItem(actor),"Actual right-click accepts exact active skill cost");
 actor.State.activeSkillCooldown=1; Check(!inputWeapon.CanUseItem(actor),"Actual right-click respects shared skill cooldown");
 actor.altFunctionUse=0; Check(inputWeapon.CanUseItem(actor),"Ordinary attack remains usable during active skill cooldown");
 refinement.SetLevel(2); actor.altFunctionUse=2; Check(!inputWeapon.CanUseItem(actor),"Dormant artifact cannot use alternative skill");
}
Console.WriteLine($"Including woodgrain and cinnabar alternative input gates: {assertions} assertions.");

sealed class TestBossSummon : XianXia.Common.Items.CultivationBossSummonItem
{
    public string RulesBossId;
    public override int BossType => 100;
    public override bool CanUseItem(Terraria.Player player) => base.CanUseItem(player)
        && (RulesBossId == null || BossSummonRules.CanUseGeneratedBossSummon(player, RulesBossId));
}

sealed class TestWeapon : XianXia.Common.Items.CultivationWeaponItem
{
    public bool Array;
    public override int GetSpiritCost(Terraria.Player player) => 4;
    public override bool DeploysArray => Array;
}
sealed class TestInscriptionTool : XianXia.Common.Items.InscriptionToolItem
{
    public InscriptionKind Next;
    public bool Refining;
    public bool Awakening;
    public bool Transforming;
    public override bool TransformsArtifact=>Transforming;
    public override bool AwakensArtifact=>Awakening;
    public override bool RefinesArtifact=>Refining;
    public override InscriptionKind TargetKind=>Next;
}
