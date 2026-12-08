using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using XianXia.Content.NPCs.Enemies;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditHeavenTabletGuardPush(Action<bool, string> check)
    {
        var mod = ModContent.GetInstance<global::XianXia.XianXia>();
        using var probe = mod.GetPacket();
        int offset = (int)probe.BaseStream.Position;
        byte packetKind = ((MemoryStream)probe.BaseStream).ToArray()[2];
        var owner = new AuditOutputSocket(true);
        var bystander = new AuditOutputSocket(true);
        Player[] players = Main.player.Take(2).ToArray();
        RemoteClient[] clients = Netplay.Clients.Take(2).ToArray();
        var context = (Main.netMode, Main.myPlayer);
        int slot = -1;
        try
        {
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            for (int i = 0; i < 2; i++)
            {
                Main.player[i] = new Player { whoAmI = i, active = true, statLife = 100 };
                Netplay.Clients[i] = new RemoteClient { Id = i, State = 10, IsActive = true, Socket = i == 0 ? owner : bystander };
            }
            int x = Main.maxTilesX * 8;
            slot = NPC.NewNPC(new EntitySource_Misc("HeavenTabletGuardPushAudit"), x, 200, ModContent.NPCType<HeavenTabletGuard>());
            check(slot < Main.maxNPCs, "native guard push fixture spawns a registered guard");
            var guard = (HeavenTabletGuard)Main.npc[slot].ModNPC;
            guard.NPC.target = 0;
            Main.player[0].Center = guard.NPC.Center + new Vector2(48, 0);
            guard.NPC.localAI[1] = 100;
            guard.PostAI();
            check(owner.Sent.Count == 0 && Main.player[0].velocity == Vector2.Zero,
                "native guard does not send a push at the excluded 48-pixel boundary");
            Main.player[0].Center = guard.NPC.Center + new Vector2(-30, 0);
            Main.player[0].velocity = new Vector2(1, 2);
            guard.PostAI();
            guard.PostAI();
            var packets = owner.Sent.Where(packet => packet.Length > offset && packet[2] == packetKind
                && packet[offset] == HeavenTabletGuardPush.Message).ToArray();
            check(packets.Length == 1 && bystander.Sent.Count == 0 && Main.player[0].velocity == new Vector2(-1, 2),
                "native guard pushes on the server once and addresses the impulse only to its target");

            byte[] payload = packets.Single()[offset..];
            Main.player[0].velocity = new Vector2(4, -1);
            Deliver(payload, 0);
            check(Main.player[0].velocity == new Vector2(4, -1), "native server ignores client attempts to send a guard push");
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 1;
            Deliver(payload, 256);
            check(Main.player[1].velocity == Vector2.Zero && Main.player[0].velocity == new Vector2(4, -1),
                "native observer cannot apply a guard push addressed to another player");
            Main.myPlayer = 0;
            Deliver(payload, 1);
            Deliver(payload[..^1], 256);
            byte[] invalid = (byte[])payload.Clone();
            BitConverter.GetBytes(float.NaN).CopyTo(invalid, 2);
            Deliver(invalid, 256);
            BitConverter.GetBytes(3f).CopyTo(invalid, 2);
            Deliver(invalid, 256);
            check(Main.player[0].velocity == new Vector2(4, -1), "native client ignores untrusted, truncated, and invalid guard impulses");
            Main.player[0].dead = true;
            Deliver(payload, 256);
            check(Main.player[0].velocity == new Vector2(4, -1), "native guard impulse is ignored after the target dies");
            Main.player[0].dead = false;
            Deliver(payload, 256);
            check(Main.player[0].velocity == new Vector2(2, -1), "native target applies the received guard impulse to current local velocity");

            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            Main.player[0].Center = guard.NPC.Center + new Vector2(80, 0);
            Main.player[1].Center = guard.NPC.Center + new Vector2(30, 0);
            for (int tick = 0; tick < 159; tick++) guard.PostAI();
            check(guard.NPC.localAI[1] == 180, "native guard starts a new advance bound to its current target");
            Main.player[0].active = false;
            guard.PostAI();
            check(guard.NPC.target == 1 && guard.NPC.localAI[1] == 0 && guard.NPC.localAI[0] == 0
                && Main.player[1].velocity == Vector2.Zero && bystander.Sent.Count == 0,
                "native disconnect cancels the advance without redirecting a push to the replacement target");
            for (int tick = 0; tick < 161; tick++) guard.PostAI();
            check(Main.player[1].velocity == new Vector2(2, 0) && bystander.Sent.Count == 1 && owner.Sent.Count == 1,
                "native guard sends a separate push to the replacement only after a fresh advance");
        }
        finally
        {
            if (slot >= 0 && slot < Main.maxNPCs) Main.npc[slot].active = false;
            players.CopyTo(Main.player, 0);
            clients.CopyTo(Netplay.Clients, 0);
            (Main.netMode, Main.myPlayer) = context;
        }

        void Deliver(byte[] payload, int sender)
        {
            using var reader = new BinaryReader(new MemoryStream(payload));
            mod.HandlePacket(reader, sender);
        }
    }
}
