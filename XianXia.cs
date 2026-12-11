using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;
using XianXia.Common.Players;
using XianXia.Common.Systems;
using XianXia.Content.NPCs.Town;

namespace XianXia;

public class XianXia : Mod
{
    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        try
        {
            ReadPacket(reader, whoAmI);
        }
        catch (IOException)
        {
            // A truncated request must not terminate the server or mutate a partial state.
        }
    }

    private static bool TryGetPacketPlayer(int index, out Player player)
    {
        player = null;
        if (Main.player == null || index < 0 || index >= Main.maxPlayers || index >= Main.player.Length
            || Main.player[index] is not Player candidate || !candidate.TryGetModPlayer<XianXiaPlayer>(out _)) return false;
        player = candidate; return true;
    }

    private static bool TryGetCommissionConversation(Player player, int npcIndex, out CultivationTownNPC town)
    {
        town = null;
        if (!player.active || player.dead || player.ghost || player.talkNPC != npcIndex
            || Main.npc == null || npcIndex < 0 || npcIndex >= Main.maxNPCs || npcIndex >= Main.npc.Length
            || Main.npc[npcIndex] is not { active: true, ModNPC: CultivationTownNPC current } npc)
            return false;

        float distance = Vector2.DistanceSquared(player.Center, npc.Center);
        if (!float.IsFinite(distance) || distance > 600f * 600f)
            return false;
        town = current;
        return true;
    }

    private void ReadPacket(BinaryReader reader, int whoAmI)
    {
        byte message = reader.ReadByte();
        if (Main.netMode == NetmodeID.MultiplayerClient && whoAmI != 256) return;
        if (Main.netMode == NetmodeID.Server && !TryGetPacketPlayer(whoAmI, out _)) return;
        if (message == Common.Systems.HeavenTabletGuardPush.Message)
        {
            Common.Systems.HeavenTabletGuardPush.Receive(reader, whoAmI);
            return;
        }
        if (message == 14)
        {
            byte index = reader.ReadByte();
            long epoch = reader.ReadInt64();
            if (Main.netMode == NetmodeID.MultiplayerClient && TryGetPacketPlayer(index,out Player actor))
                actor.GetModPlayer<XianXiaPlayer>().TryReceiveTribulationEpoch(index,epoch);
            return;
        }
        if (message == 13)
        {
            Common.Systems.AuthoritativeInventorySync.Receive(reader, whoAmI);
            return;
        }
        if (message == 10)
        {
            var skill = (Common.Systems.ArtifactSkill)reader.ReadByte(); byte slot = reader.ReadByte(); int type = reader.ReadInt32();
            var aim = new Microsoft.Xna.Framework.Vector2(reader.ReadSingle(), reader.ReadSingle());
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.ArtifactSkillTransactions.HandleRequest(Main.player[whoAmI], skill, slot, type, aim);
            return;
        }
        if (message == 9)
        {
            byte toolSlot = reader.ReadByte();
            int toolType = reader.ReadInt32();
            byte targetSlot = reader.ReadByte();
            int targetType = reader.ReadInt32();
            int prefix = reader.ReadInt32();
            byte previous = reader.ReadByte();
            byte previousLevel = reader.ReadByte();
            bool previousAwakened = reader.ReadBoolean();
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.InscriptionTransactions.HandleRequest(Main.player[whoAmI], toolSlot, toolType, targetSlot, targetType, prefix, previous, previousLevel, previousAwakened);
            return;
        }
        if (message == 12)
        {
            byte toolSlot = reader.ReadByte(); int toolType = reader.ReadInt32();
            byte targetSlot = reader.ReadByte(); int targetType = reader.ReadInt32(); int prefix = reader.ReadInt32();
            byte kind = reader.ReadByte(), level = reader.ReadByte(); bool awakened = reader.ReadBoolean();
            byte daoRoute = reader.ReadByte(), worldRoute = reader.ReadByte();
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.DaoArtifactTransactions.Handle(Main.player[whoAmI],toolSlot,toolType,targetSlot,targetType,prefix,kind,level,awakened,daoRoute,worldRoute);
            return;
        }
        if (message is 11 or 16)
        {
            byte slot = reader.ReadByte();
            int type = reader.ReadInt32();
            byte route = reader.ReadByte();
            uint requestId = message == 16 ? reader.ReadUInt32() : 0;
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.EndgameRouteTransactions.Handle(Main.player[whoAmI], slot, type, route, requestId);
            return;
        }
        if (message == 15)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) return;
            uint requestId = reader.ReadUInt32();
            string reason = NetworkText.Deserialize(reader).ToString();
            if (!ModContent.GetInstance<Common.Systems.EndgameRouteUISystem>().ReceiveRejection(requestId, reason))
                Main.NewText(reason, 220, 210, 120);
            return;
        }
        if (message == 8)
        {
            byte slot = reader.ReadByte();
            int type = reader.ReadInt32();
            var aim = new Microsoft.Xna.Framework.Vector2(reader.ReadSingle(), reader.ReadSingle());
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.WeaponShotTransactions.HandleRequest(Main.player[whoAmI], slot, type, aim);
            return;
        }
        if (message == 6)
        {
            byte slot = reader.ReadByte();
            int type = reader.ReadInt32();
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.BossSummonTransactions.HandleRequest(Main.player[whoAmI], slot, type);
            return;
        }
        if (message == 7)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) return;
            NetworkText text = NetworkText.Deserialize(reader);
            Main.NewText(text.ToString(), 255, 210, 120);
            return;
        }
        if (message == 3 || message == 4)
        {
            byte index = reader.ReadByte();
            CultivationSnapshot state = CultivationSnapshot.Read(reader);
            if (!state.IsValid()) return;
            // Vanilla may already have removed the old Player. Remember the slot's
            // delivery order independently of the availability of its ModPlayer.
            if (message == 4 && Main.netMode == NetmodeID.MultiplayerClient
                && !CultivationNetworkingSystem.AcceptSnapshot(index, reader.ReadInt64())) return;
            if (!TryGetPacketPlayer(index, out Player recipient)) return;
            XianXiaPlayer target = recipient.GetModPlayer<XianXiaPlayer>();
            if (message == 3 && Main.netMode == NetmodeID.Server && index == whoAmI)
            {
                if (target.TryInitializeNetwork(state)) target.SyncPlayer(-1, -1, false);
            }
            else if (message == 4 && Main.netMode == NetmodeID.MultiplayerClient)
            {
                target.NotifySnapshot(state);
                target.ApplySnapshot(state);
            }
            return;
        }

        if (message == 5)
        {
            byte slot = reader.ReadByte();
            int type = reader.ReadInt32();
            if (Main.netMode == NetmodeID.Server && whoAmI >= 0 && whoAmI < Main.maxPlayers)
                Common.Systems.CultivationItemTransactions.HandleRequest(Main.player[whoAmI], slot, type);
            return;
        }
        if (message is 1 or 18 or 19 or CommissionRequests.InitialClaim or CommissionRequests.BoundClaim or CommissionRequests.BoundPreview)
        {
            short npcIndex = reader.ReadInt16();
            uint request = reader.ReadUInt32();
            byte[] token = message == 1 ? null : reader.ReadBytes(32);
            if (token != null && (token.Length != 32 || System.Array.TrueForAll(token, b => b == 0))) return;
            if (Main.netMode != NetmodeID.Server)
                return;
            Player player = Main.player[whoAmI];
            if (!TryGetCommissionConversation(player, npcIndex, out var town)) return;
            if (message == CommissionRequests.BoundPreview)
            {
                if (town.CommissionContact == 0 || reader.ReadByte() != town.CommissionContact) return;
                message = 19;
            }
            else if (message == CommissionRequests.BoundClaim)
            {
                byte target = reader.ReadByte();
                bool followup = (target & CommissionRequests.FollowupFlag) != 0;
                if (town.CommissionContact == 0 || (target & ~CommissionRequests.FollowupFlag) != town.CommissionContact
                    || (followup && !town.InitialClaimed)) return;
                message = followup ? (byte)18 : CommissionRequests.InitialClaim;
            }
            if (!CommissionRequests.TryAcceptOnServer(player, request)) return;
            NetworkText response = message switch
            {
                19 => CommissionRecovery.Preview(player, town, token),
                CommissionRequests.InitialClaim => CommissionRecovery.Handle(player, town, token, initialOnly: true),
                18 => CommissionRecovery.Handle(player, town, token),
                _ => town.ClaimCommissionOnServer(player)
            };
            if (response == null) return;
            ModPacket reply = GetPacket();
            reply.Write((byte)(message == 19 ? 20 : 2));
            reply.Write(npcIndex);
            reply.Write(request);
            response.Serialize(reply);
            reply.Send(whoAmI);
            return;
        }

        if (message is 2 or 20)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;
            short npcIndex = reader.ReadInt16();
            uint request = reader.ReadUInt32();
            NetworkText response = NetworkText.Deserialize(reader);
            if (TryGetPacketPlayer(Main.myPlayer, out Player local)
                && CommissionRequests.TryConsume(local, npcIndex, request, preview: message == 20)
                && TryGetCommissionConversation(local, npcIndex, out _))
                Main.npcChatText = message == 20 ? response + "\n\n" + Main.npcChatText : response.ToString();
            return;
        }

        // Type 0 is retired. Runtime resource values are never imported from a client.
    }
}
