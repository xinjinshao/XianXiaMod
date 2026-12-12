using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.NPCs.Town;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditCommissionFeedbackTransport(Action<bool, string> check)
    {
        const string prior = "archive_scroll_spirit_trial", followup = "archive_scroll_spirit_moon", boss = "moonbone_immortal";
        const string feedback = "Mods.XianXia.FollowupCommissions.Feedback.";
        const string quest = "Mods.XianXia.FollowupCommissions.ArchiveScrollSpirit.";
        const int rewardReputation = 24;
        string Preview() => $"{Lang.GetItemNameValue(ModContent.ItemType<ArchiveRemnantLight>())} ×4, "
            + $"{Lang.GetItemNameValue(ModContent.ItemType<ColdMoonDust>())} ×6";
        int slot = Array.FindIndex(Main.npc, 0, Main.maxNPCs, npc => !npc.active);
        NPC originalNpc = Main.npc[slot];
        Player[] originalPlayers = Main.player.Take(2).ToArray();
        Item[] originalItems = (Item[])Main.item.Clone();
        int[] reuse = (int[])Main.timeItemSlotCannotBeReusedFor.Clone();
        int mode = Main.netMode, local = Main.myPlayer;
        bool moonLord = NPC.downedMoonlord, hardmode = Main.hardMode, plantera = NPC.downedPlantBoss, golem = NPC.downedGolemBoss;
        string chat = Main.npcChatText;
        var clients = (RemoteClient[])Netplay.Clients.Clone();
        bool[] broadcast = NetMessage.buffer.Take(2).Select(buffer => buffer.broadcast).ToArray();
        var world = ModContent.GetInstance<DownedBossSystem>();
        var saved = new TagCompound();
        world.SaveWorldData(saved);
        var mod = ModContent.GetInstance<global::XianXia.XianXia>();
        using var probe = mod.GetPacket();
        int offset = (int)probe.BaseStream.Position;
        byte packetKind = ((MemoryStream)probe.BaseStream).ToArray()[2];
        var owner = new AuditOutputSocket(true);
        var bystander = new AuditOutputSocket(true);
        var previousConnection = Netplay.Connection;
        var outbound = new AuditOutputSocket(true);
        byte[] lastRequest = null;
        bool IsReply(byte[] packet) => packet.Length > offset && packet[2] == packetKind && packet[offset] == 2;
        uint Request(int sender, bool defer = false)
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = sender;
            Netplay.Connection = new RemoteServer { Socket = outbound };
            outbound.Sent.Clear();
            string shopName = null;
            ModNPC service = Main.npc[slot].ModNPC;
            service.OnChatButtonClicked(true, ref shopName);
            check(shopName == "Shop" && outbound.Sent.Count == 0,
                "native shop button opens the local shop without requesting a commission");

            shopName = null;
            string previousChat = Main.npcChatText;
            service.OnChatButtonClicked(false, ref shopName);
            check(outbound.Sent.Count == 1 && shopName == null && Main.npcChatText == previousChat,
                "native commission button sends one request and waits for the server reply");
            byte[] packet = outbound.Sent.Single();
            check(packet.Length == offset + 40 && packet[2] == packetKind
                && packet[offset] == CommissionRequests.BoundClaim
                && packet[offset + 39] == (4 | (((CultivationTownNPC)service).InitialClaimed ? CommissionRequests.FollowupFlag : 0)) && BitConverter.ToInt16(packet, offset + 1) == slot,
                "native commission button addresses the same NPC in the actual mod packet");

            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Netplay.Connection = previousConnection;
            lastRequest = packet[offset..];
            using var reader = new BinaryReader(new MemoryStream(lastRequest));
            if (!defer) mod.HandlePacket(reader, sender);
            return BitConverter.ToUInt32(packet, offset + 3);
        }
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            for (int i = 0; i < Netplay.Clients.Length; i++)
                Netplay.Clients[i] = new RemoteClient { Id = i, Socket = i == 0 ? owner : i == 1 ? bystander : new AuditOutputSocket(),
                    State = i < 2 ? 10 : 0, IsActive = i < 2 };
            NetMessage.buffer[0].broadcast = NetMessage.buffer[1].broadcast = true;
            var actor = new Player { whoAmI = 0, active = true, statLife = 100 };
            actor.Center = new Vector2(Main.maxTilesX * 8, 400);
            Main.player[0] = actor;
            var npc = new NPC { whoAmI = slot };
            Main.npc[slot] = npc;
            npc.SetDefaults(ModContent.NPCType<ArchiveScrollSpirit>());
            npc.whoAmI = slot;
            npc.active = true;
            npc.Center = actor.Center;
            actor.SetTalkNPC(slot);
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            Netplay.Connection = new RemoteServer { Socket = outbound };
            var nearby = actor.Center;
            foreach (string blockedClick in new[] { "crowd-control", "no-items", "too-far", "closed-dialogue" })
            {
                actor.frozen = blockedClick == "crowd-control";
                actor.noItems = blockedClick == "no-items";
                actor.Center = blockedClick == "too-far" ? nearby + new Vector2(601, 0) : nearby;
                actor.SetTalkNPC(blockedClick == "closed-dialogue" ? -1 : slot, false);
                string shopName = null;
                npc.ModNPC.OnChatButtonClicked(false, ref shopName);
                check(outbound.Sent.Count == 0 && shopName == null
                    && Main.npcChatText == Language.GetTextValue("Mods.XianXia.NPCs.Commission.Unavailable"),
                    $"native unavailable client commission click gives local feedback without sending a request: {blockedClick}");
                npc.ModNPC.OnChatButtonClicked(true, ref shopName);
                check(shopName == "Shop" && outbound.Sent.Count == 0, "native shop button remains independent of the commission click");
            }
            actor.frozen = actor.noItems = false;
            actor.SetTalkNPC(-1, false);
            actor.Center = nearby + new Vector2(601, 0);
            actor.SetTalkNPC(slot, false);
            check(outbound.Sent.Count == 0, "native out-of-range recovery dialogue does not send a preview request");
            actor.SetTalkNPC(-1, false);
            actor.Center = nearby;
            actor.SetTalkNPC(slot, false);
            check(outbound.Sent.Count == 1 && outbound.Sent[0][offset] == CommissionRequests.BoundPreview,
                "native reopening recovery dialogue within range sends exactly one preview request");
            outbound.Sent.Clear();
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Netplay.Connection = previousConnection;
            world.LoadWorldData(new TagCompound());
            DownedBossSystem.TryClaimCommission(prior, 16);
            int reputation = DownedBossSystem.SectReputation;
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = true;
            var state = actor.GetModPlayer<XianXiaPlayer>();
            var blockers = new[]
            {
                NetworkText.FromKey(feedback + "NeedRealm", NetworkText.FromKey("Mods.XianXia.CultivationStatus.Realms.Tribulation")),
                NetworkText.FromKey("Mods.XianXia.Progression.BreakthroughRequiresMoonLord"),
                NetworkText.FromKey(feedback + "NeedBoss", NetworkText.FromKey("Mods.XianXia.NPCs.MoonboneImmortal.DisplayName"))
            };
            for (int i = 0; i < blockers.Length; i++)
            {
                Main.netMode = NetmodeID.Server;
                Main.myPlayer = Main.maxPlayers;
                state.cultivationStage = i == 0 ? CultivationStage.SpiritSevering : CultivationStage.Tribulation;
                NPC.downedMoonlord = i == 2;
                owner.Sent.Clear();
                bystander.Sent.Clear();
                uint request = Request(0);

                var replies = owner.Sent.Where(IsReply).ToArray();
                check(replies.Length == 1 && bystander.Sent.Count == 0,
                    "native rejected commission sends exactly one feedback packet and only to its requester");
                byte[] payload = replies.Single()[offset..];
                string expected = NetworkText.FromKey(feedback + "Blocked",
                    NetworkText.FromKey(quest + "Locked", Preview(), rewardReputation), blockers[i]).ToString();
                using (var reader = new BinaryReader(new MemoryStream(payload)))
                {
                    check(reader.ReadByte() == 2 && reader.ReadInt16() == slot && reader.ReadUInt32() == request
                        && NetworkText.Deserialize(reader).ToString() == expected,
                        "native serialized commission feedback retains the NPC and localized first blocker");
                }
                check(DownedBossSystem.SectReputation == reputation && !DownedBossSystem.ClaimedCommissions.Contains(followup)
                    && actor.inventory.Take(58).All(item => item.IsAir), "native rejected packet leaves commission progress and inventory untouched");

                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = 0;
                int sentBeforeLedger = owner.Sent.Count;
                var previousCulture = Language.ActiveCulture;
                try
                {
                    foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                    {
                        LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                        using var reader = new BinaryReader(new MemoryStream(payload));
                        reader.ReadByte();
                        reader.ReadInt16();
                        reader.ReadUInt32();
                        string decoded = NetworkText.Deserialize(reader).ToString();
                        string ledger = SectLedger.GetNextGuidance(actor);
                        check(ledger.Contains(decoded, StringComparison.Ordinal)
                            && ledger.Contains(Lang.GetNPCNameValue(npc.type), StringComparison.Ordinal)
                            && decoded.Contains(Preview(), StringComparison.Ordinal)
                            && (i != 2 || decoded.Contains(Lang.GetNPCNameValue(ModContent.NPCType<Content.NPCs.Bosses.MoonboneImmortal>()), StringComparison.Ordinal))
                            && !decoded.Contains("Mods.XianXia.", StringComparison.Ordinal),
                            "native ledger shows the same localized blocker as the dedicated server feedback");
                    }
                }
                finally
                {
                    LanguageManager.Instance.SetLanguage(previousCulture);
                }
                check(owner.Sent.Count == sentBeforeLedger && bystander.Sent.Count == 0 && DownedBossSystem.SectReputation == reputation
                    && !DownedBossSystem.ClaimedCommissions.Contains(followup) && actor.inventory.Take(58).All(item => item.IsAir),
                    "native reading the ledger leaves commission packets, reputation and inventory untouched");
                Main.npcChatText = "unchanged";
                using (var reader = new BinaryReader(new MemoryStream(payload))) mod.HandlePacket(reader, 1);
                check(Main.npcChatText == "unchanged", "native client accepts commission feedback only from the server");
                if (i == 0)
                {
                    byte[] superseded = payload;
                    owner.Sent.Clear();
                    check(Request(0) != request, "native consecutive commission clicks carry distinct request identifiers");
                    payload = owner.Sent.Single(IsReply)[offset..];
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = 0;
                    using var replay = new BinaryReader(new MemoryStream(superseded));
                    mod.HandlePacket(replay, 256);
                    check(Main.npcChatText == "unchanged", "native older commission reply cannot overtake a newer click on the same NPC");
                }
                using (var reader = new BinaryReader(new MemoryStream(payload))) mod.HandlePacket(reader, 256);
                check(Main.npcChatText == expected, "native client displays the decoded blocker in the matching NPC conversation");
                Main.npcChatText = "unchanged";
                using (var reader = new BinaryReader(new MemoryStream(payload))) mod.HandlePacket(reader, 256);
                check(Main.npcChatText == "unchanged", "native accepted commission reply cannot be applied twice");

                void DeliverLate(Action invalidate, string assertion)
                {
                    owner.Sent.Clear();
                    Request(0);
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = 0;
                    invalidate();
                    using var reader = new BinaryReader(new MemoryStream(owner.Sent.Single(IsReply)[offset..]));
                    mod.HandlePacket(reader, 256);
                    check(Main.npcChatText == "unchanged", assertion);
                }
                DeliverLate(() => actor.SetTalkNPC(-1), "native late commission feedback cannot overwrite another conversation");
                actor.SetTalkNPC(slot);
                Vector2 previousCenter = actor.Center;
                DeliverLate(() => actor.Center = Main.npc[slot].Center + new Vector2(601, 0),
                    "native late commission feedback cannot update chat outside interaction range");
                actor.Center = previousCenter;
                DeliverLate(() => actor.dead = true, "native late commission feedback cannot update chat for a dead reader");
                actor.dead = false;
                DeliverLate(() => actor.ghost = true, "native delayed commission reply leaves ghost chat untouched");
                actor.ghost = false;
                DeliverLate(() => Main.npc[slot].active = false, "native late commission feedback cannot update chat for a vanished NPC");
                Main.npc[slot].active = true;
                if (i == 0)
                {
                    DeliverLate(() =>
                    {
                        actor.SetTalkNPC(-1, false);
                        actor.SetTalkNPC(slot, false);
                    }, "native closing and reopening the same NPC conversation discards its previous reply");
                    owner.Sent.Clear();
                    Request(0);
                    Main.netMode = NetmodeID.MultiplayerClient;
                    Main.myPlayer = 0;
                    actor.SetTalkNPC(slot, false);
                    using var reopenedReply = new BinaryReader(new MemoryStream(owner.Sent.Single(IsReply)[offset..]));
                    mod.HandlePacket(reopenedReply, 256);
                    check(Main.npcChatText == expected, "native new request after reopening the same NPC still displays its reply");

                    var replacement = new NPC { whoAmI = slot };
                    replacement.SetDefaults(npc.type);
                    replacement.active = true;
                    replacement.Center = npc.Center;
                    Main.npcChatText = "unchanged";
                    try
                    {
                        DeliverLate(() => Main.npc[slot] = replacement,
                            "native reply for the old resident cannot overwrite dialogue for a same-type replacement in its slot");
                        check(actor.talkNPC == slot && replacement.ModNPC is ArchiveScrollSpirit,
                            "native resident replacement keeps the active conversation on the same registered service type and slot");

                        owner.Sent.Clear();
                        Request(0);
                        Main.netMode = NetmodeID.MultiplayerClient;
                        Main.myPlayer = 0;
                        using var replacementReply = new BinaryReader(new MemoryStream(owner.Sent.Single(IsReply)[offset..]));
                        mod.HandlePacket(replacementReply, 256);
                        check(Main.npcChatText == expected,
                            "native new request to the replacement resident displays its own localized reply");
                    }
                    finally { Main.npc[slot] = npc; }
                }
            }

            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            NPC.downedMoonlord = true;
            DownedBossSystem.MarkDowned(boss);
            int eligibleReputation = DownedBossSystem.SectReputation;
            check(eligibleReputation == reputation + 60,
                "native moonbone boss clear contributes its registered reputation before claiming the commission");
            for (int i = 0; i < Main.item.Length; i++) Main.item[i] = new Item { whoAmI = i };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            var second = new Player { whoAmI = 1, active = true, statLife = 100 };
            Main.player[1] = second;
            second.Center = actor.Center;
            second.SetTalkNPC(slot);
            second.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.Tribulation;
            string readyHint = Language.GetTextValue(quest + "Ready", Preview(), rewardReputation);
            check(SectLedger.GetNextGuidance(actor).Contains(readyHint, StringComparison.Ordinal),
                "native ledger changes from a blocker to ready guidance once the final boss requirement is met");
            owner.Sent.Clear();
            bystander.Sent.Clear();
            Request(0);
            check(Reply(owner) == NetworkText.FromKey(quest + "Claimed", rewardReputation, eligibleReputation + rewardReputation, Preview(), NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Dropped")).ToString()
                && !bystander.Sent.Any(IsReply),
                "native winning commission packet returns a formatted acknowledgement only to its claimant");
            var claimCulture = Language.ActiveCulture;
            try
            {
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    check(Reply(owner) == Language.GetTextValue(quest + "Claimed", rewardReputation,
                        eligibleReputation + rewardReputation, Preview(), NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Dropped")), $"native claim acknowledgement localizes item names on the {culture} receiver");
                }
            }
            finally
            {
                LanguageManager.Instance.SetLanguage(claimCulture);
            }
            Item[] rewards = Main.item.Take(Main.maxItems).Where(item => item.active).ToArray();
            check(DownedBossSystem.ClaimedCommissions.Contains(followup) && DownedBossSystem.SectReputation == eligibleReputation + rewardReputation
                && rewards.Length == 2 && rewards.All(item => item.playerIndexTheItemIsReservedFor == actor.whoAmI)
                && rewards.Any(item => item.type == ModContent.ItemType<ArchiveRemnantLight>() && item.stack == 4)
                && rewards.Any(item => item.type == ModContent.ItemType<ColdMoonDust>() && item.stack == 6),
                "native winning commission request reserves each expected reward for the claimant and credits reputation once");

            owner.Sent.Clear();
            bystander.Sent.Clear();
            Request(1);
            check(Reply(bystander) == NetworkText.FromKey(quest + "Completed").ToString()
                && !owner.Sent.Any(IsReply),
                "native second eligible claimant alone receives the already-claimed reply");
            check(DownedBossSystem.SectReputation == eligibleReputation + rewardReputation
                && Main.item.Take(Main.maxItems).Where(item => item.active).SequenceEqual(rewards),
                "native competing commission request never duplicates rewards or reputation");
            check(!SectLedger.GetNextGuidance(actor).Contains(readyHint, StringComparison.Ordinal)
                && FollowupCommissions.LedgerGuidance(actor).Length == 0,
                "native ledger stops offering a commission once its world claim is recorded");
            const string otherPrior = "wandering_artificer_furnace";
            const string otherBoss = "formless_sword_soul";
            bool addedPrior = DownedBossSystem.ClaimedCommissions.Add(otherPrior);
            bool addedBoss = DownedBossSystem.DownedBosses.Add(otherBoss);
            try
            {
                string otherRewards = $"{Lang.GetItemNameValue(ModContent.ItemType<ArtifactQuenchingCrystal>())} ×2, "
                    + $"{Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.ArtifactBlankShard>())} ×6";
                string next = Language.GetTextValue("Mods.XianXia.FollowupCommissions.WanderingArtificer.Ready", otherRewards, 16);
                string ledger = SectLedger.GetNextGuidance(actor);
                check(ledger.Contains(next, StringComparison.Ordinal) && !ledger.Contains(readyHint, StringComparison.Ordinal)
                    && DownedBossSystem.SectReputation == eligibleReputation + rewardReputation,
                    "native ledger advances to another ready follow-up without retaining the previous offer or changing reputation");
            }
            finally
            {
                if (addedPrior) DownedBossSystem.ClaimedCommissions.Remove(otherPrior);
                if (addedBoss) DownedBossSystem.DownedBosses.Remove(otherBoss);
            }

            var claimedWorld = new TagCompound();
            world.SaveWorldData(claimedWorld);
            using (var stream = new MemoryStream())
            {
                TagIO.ToStream(claimedWorld, stream, true);
                world.LoadWorldData(new TagCompound());
                check(!DownedBossSystem.ClaimedCommissions.Contains(followup),
                    "native commission reload fixture clears the previous in-memory claims");
                stream.Position = 0;
                world.LoadWorldData(TagIO.FromStream(stream, true));
            }
            check(DownedBossSystem.ClaimedCommissions.Contains(prior) && DownedBossSystem.ClaimedCommissions.Contains(followup)
                && DownedBossSystem.SectReputation == eligibleReputation + rewardReputation,
                "native world save round trip retains both commission claims and exact reputation");

            var reconnected = new[] { new AuditOutputSocket(true), new AuditOutputSocket(true) };
            for (int peer = 0; peer < reconnected.Length; peer++)
            {
                Netplay.Clients[peer] = new RemoteClient { Id = peer, Socket = reconnected[peer], State = 10, IsActive = true };
                var player = new Player { whoAmI = peer, active = true, statLife = 100, Center = npc.Center };
                Main.player[peer] = player;
                player.SetTalkNPC(slot);
                player.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.Tribulation;
            }

            for (int peer = 0; peer < reconnected.Length; peer++)
            {
                foreach (var output in reconnected)
                    output.Sent.Clear();
                Request(peer);
                check(Reply(reconnected[peer]) == NetworkText.FromKey(quest + "Completed").ToString()
                    && !reconnected[1 - peer].Sent.Any(IsReply),
                    $"native reconnected commission requester alone receives the persisted completion reply: {peer}");
                check(DownedBossSystem.SectReputation == eligibleReputation + rewardReputation
                    && Main.item.Take(Main.maxItems).Where(item => item.active).SequenceEqual(rewards),
                    $"native reconnected commission request cannot duplicate saved rewards or reputation: {peer}");
            }

            world.LoadWorldData(new TagCompound());
            DownedBossSystem.MarkDowned("formless_sword_soul");
            int initialReputation = DownedBossSystem.SectReputation;
            for (int i = 0; i < Main.item.Length; i++) Main.item[i] = new Item { whoAmI = i };
            Array.Clear(Main.timeItemSlotCannotBeReusedFor);
            foreach (var output in reconnected) output.Sent.Clear();
            Request(0, defer: true);
            byte[] delayed = lastRequest;
            NPC originalContact = Main.npc[slot];
            try
            {
                NPC replacement = Main.npc[slot] = new NPC { whoAmI = slot };
                replacement.SetDefaults(ModContent.NPCType<HerbSectApprentice>());
                replacement.active = true;
                replacement.Center = originalContact.Center;
                using var wrongContact = new BinaryReader(new MemoryStream(delayed));
                mod.HandlePacket(wrongContact, 0);
                check(!reconnected[0].Sent.Any(IsReply) && DownedBossSystem.ClaimedCommissions.Count == 0
                    && DownedBossSystem.SectReputation == initialReputation && !Main.item.Any(item => item.active),
                    "native recycled town slot rejects a different contact without spending the request ID");
            }
            finally { Main.npc[slot] = originalContact; }
            Request(1);
            byte[] initialRequest = lastRequest;
            var initialDrops = Main.item.Where(item => item.active).ToArray();
            check(initialDrops.Length == 2 && initialDrops.All(item => item.playerIndexTheItemIsReservedFor == 1)
                && !reconnected[0].Sent.Any(IsReply), "native initial commission reserves both drops and sends a receipt only to the winning peer");
            var initialCulture = Language.ActiveCulture;
            try
            {
                foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                {
                    LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                    string rewardNames = string.Join(", ", initialDrops.Select(item => $"{Lang.GetItemNameValue(item.type)} ×{item.stack}"));
                    check(Reply(reconnected[1]) == Language.GetTextValue("Mods.XianXia.NPCs.Commission.ArchiveScrollSpirit.Claimed",
                        16, initialReputation + 16, rewardNames, NetworkText.FromKey("Mods.XianXia.NPCs.Commission.Dropped")), $"native initial receipt matches the issued stacks in {culture}");
                }
            }
            finally
            {
                LanguageManager.Instance.SetLanguage(initialCulture);
            }
            foreach (var output in reconnected) output.Sent.Clear();
            DownedBossSystem.MarkDowned(boss);
            int beforeDelayed = DownedBossSystem.SectReputation;
            using (var late = new BinaryReader(new MemoryStream(delayed))) mod.HandlePacket(late, 0);
            check(delayed[0] == CommissionRequests.BoundClaim && delayed[39] == 4
                && Reply(reconnected[0]) == Language.GetTextValue("Mods.XianXia.NPCs.Commission.AlreadyClaimed")
                && !reconnected[1].Sent.Any(IsReply) && DownedBossSystem.ClaimedCommissions.SetEquals(new[] { prior })
                && DownedBossSystem.SectReputation == beforeDelayed
                && Main.item.Where(item => item.active).SequenceEqual(initialDrops),
                "native delayed first claim cannot spend a newly unlocked follow-up for the second visitor");
            int beforeReplay = DownedBossSystem.SectReputation;
            reconnected[1].Sent.Clear();
            using (var replay = new BinaryReader(new MemoryStream(initialRequest))) mod.HandlePacket(replay, 1);
            check(!reconnected[1].Sent.Any(IsReply) && DownedBossSystem.ClaimedCommissions.SetEquals(new[] { prior })
                && DownedBossSystem.SectReputation == beforeReplay
                && Main.item.Where(item => item.active).SequenceEqual(initialDrops),
                "native replay of the initial click cannot claim the now-ready next commission");
            Request(1);
            check(DownedBossSystem.ClaimedCommissions.Contains(followup)
                && DownedBossSystem.SectReputation == beforeReplay + rewardReputation
                && Main.item.Count(item => item.active) == initialDrops.Length + 2
                && Reply(reconnected[1]).Contains(Preview(), StringComparison.Ordinal),
                "native fresh click still claims the ready follow-up with its exact rewards");
        }
        finally
        {
            originalPlayers.CopyTo(Main.player, 0);
            originalItems.CopyTo(Main.item, 0);
            reuse.CopyTo(Main.timeItemSlotCannotBeReusedFor, 0);
            Main.npc[slot] = originalNpc;
            Main.netMode = mode;
            Main.myPlayer = local;
            Main.npcChatText = chat;
            Main.hardMode = hardmode;
            NPC.downedPlantBoss = plantera;
            NPC.downedGolemBoss = golem;
            NPC.downedMoonlord = moonLord;
            world.LoadWorldData(saved);
            Netplay.Connection = previousConnection;
            clients.CopyTo(Netplay.Clients, 0);
            for (int i = 0; i < broadcast.Length; i++) NetMessage.buffer[i].broadcast = broadcast[i];
        }

        string Reply(AuditOutputSocket output)
        {
            byte[] packet = output.Sent.Single(IsReply);
            using var reader = new BinaryReader(new MemoryStream(packet[(offset + 1)..]));
            check(reader.ReadInt16() == slot, "native commission confirmation identifies the same NPC");
            reader.ReadUInt32();
            return NetworkText.Deserialize(reader).ToString();
        }
    }
}
