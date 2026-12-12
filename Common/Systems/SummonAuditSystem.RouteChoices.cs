using System;
using System.IO;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using XianXia.Common.Players;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.HandGenerated;
using XianXia.Content.Tiles.BossDecorations;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static Hook SkipBossChecklistClientUiForHeadlessWorldAudit()
    {
        if (!Main.dedServ || !ModLoader.TryGetMod("BossChecklist", out Mod checklist))
            return null;

        var receive = checklist.GetType().Assembly.GetType("BossChecklist.Systems.BossLogSystem")
            ?.GetMethod(nameof(ModSystem.NetReceive), BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly,
                null, new[] { typeof(BinaryReader) }, null);
        if (receive == null)
            return null;

        // tModLoader isolates each ModSystem's section. The headless replica cannot initialize Boss Checklist's UI.
        return new Hook(receive, (Action<ModSystem, BinaryReader>)((_, reader) =>
            reader.BaseStream.Position = reader.BaseStream.Length));
    }

    private static void AuditRouteChoices(Action<bool,string> check)
    {
        var routeEntries = new[] { DownedBossSystem.EndgameRoute.RebuildHeaven,
            DownedBossSystem.EndgameRoute.SeverHeaven, DownedBossSystem.EndgameRoute.AcceptStarAbyss };
        foreach (var route in routeEntries)
        {
            string nameKey = EndgameRouteTransactions.NameKey(route);
            string entry = HeavenDaoRouteHint.DescribeRoute(route);
            check(!entry.Contains("Mods.XianXia.") && entry.Contains(Language.GetTextValue(nameKey))
                && entry.Contains(Language.GetTextValue(nameKey + "Description")),
                "native route guide formats the localized name and description of each route");
        }
        Player[] originals=Main.player.Take(2).ToArray();int mode=Main.netMode,local=Main.myPlayer;var random=Main.rand;
        var clients=(RemoteClient[])Netplay.Clients.Clone();bool[] broadcasts=NetMessage.buffer.Take(2).Select(b=>b.broadcast).ToArray();
        var world=ModContent.GetInstance<DownedBossSystem>();var savedWorld=new TagCompound();world.SaveWorldData(savedWorld);
        int x=Main.maxTilesX/2,y=12;Tile tile=Main.tile[x,y];bool has=tile.HasTile;ushort oldType=tile.TileType;
        var outputs=new[]{new AuditOutputSocket(true),new AuditOutputSocket(true)};var mod=ModContent.GetInstance<global::XianXia.XianXia>();using var probe=mod.GetPacket();int offset=(int)probe.BaseStream.Position;
        int material=mod.Find<ModItem>("RouteMaterial").Type;
        byte[] Inventory(Player actor) {using var stream=new MemoryStream();TagIO.ToStream(new TagCompound {["items"]=actor.inventory.Take(58).Select(ItemIO.Save).ToList()},stream,false);return stream.ToArray();}
        bool ReplyIs(int peer,string key) {byte[] packet=outputs[peer].Sent.Last(p=>p.Length>offset&&p[offset]==7);using var reader=new BinaryReader(new MemoryStream(packet[(offset+1)..]));return NetworkText.Deserialize(reader).ToString()==NetworkText.FromKey(key).ToString();}
        try {
            for(int i=0;i<Netplay.Clients.Length;i++)Netplay.Clients[i]=new RemoteClient {Id=i,Socket=i<2?outputs[i]:new AuditOutputSocket(),State=i<2?10:0,IsActive=i<2};for(int i=0;i<2;i++)NetMessage.buffer[i].broadcast=true;
            foreach(int netMode in new[]{NetmodeID.SinglePlayer,NetmodeID.Server})foreach(int stage in new[]{7,8})
            foreach(byte first in new byte[]{1,2,3})foreach(byte second in new byte[]{1,2,3})for(int gate=0;gate<4;gate++) {
                Main.netMode=netMode;Main.myPlayer=Main.maxPlayers;Main.rand=new Terraria.Utilities.UnifiedRandom(328);world.LoadWorldData(new TagCompound());DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                tile.HasTile=true;tile.TileType=(ushort)mod.Find<ModTile>("DaoSeveringAltarTile").Type;
                for(int peer=0;peer<2;peer++) {
                    var actor=new Player {whoAmI=peer,active=true,statLife=100,selectedItem=0};actor.Center=new Microsoft.Xna.Framework.Vector2(x*16+8,y*16+8);Main.player[peer]=actor;actor.inventory[0]=new Item(material);
                    var state=actor.GetModPlayer<XianXiaPlayer>();state.cultivationStage=(CultivationStage)stage;state.discoveredSpiritualEnergy=true;check(state.TryInitializeNetwork(state.CaptureSnapshot()),"native route confirmation fixture imports each participant state");outputs[peer].Sent.Clear();
                }
                string expected="";
                if(gate==1){DownedBossSystem.DownedBosses.Remove("old_heaven_dao_core");expected="Mods.XianXia.Routes.NeedCore";}
                if(gate==2){Main.player[0].GetModPlayer<XianXiaPlayer>().cultivationStage=CultivationStage.SpiritSevering;expected="Mods.XianXia.Routes.NeedRealm";}
                if(gate==3){Main.player[0].Center+=new Microsoft.Xna.Framework.Vector2(400,0);expected="Mods.XianXia.Routes.NeedAltar";}
                byte[][] before=Main.player.Take(2).Select(Inventory).ToArray();
                check(EndgameRouteTransactions.RequirementFailure(Main.player[0])==expected,"native route shared preview identifies core realm altar or ready condition");
                Main.netMode=NetmodeID.MultiplayerClient;check(EndgameRouteTransactions.RequirementFailure(Main.player[0])==expected,"native client route preview matches authority requirement result");Main.netMode=netMode;
                check(Main.player.Take(2).Select((p,i)=>Inventory(p).SequenceEqual(before[i])).All(v=>v)&&DownedBossSystem.ChosenRoute==DownedBossSystem.EndgameRoute.None,"native route browsing requirements neither spend materials nor choose a world route");
                EndgameRouteTransactions.Handle(Main.player[0],0,material,first);
                check(DownedBossSystem.ChosenRoute==(gate==0?(DownedBossSystem.EndgameRoute)first:DownedBossSystem.EndgameRoute.None)&&Main.player[0].inventory[0].IsAir==(gate==0)&&Main.player[1].inventory[0].type==material,"native first route request only commits and spends when all requirements are met");
                if (netMode == NetmodeID.Server && stage == (int)CultivationStage.Tribulation && gate == 0 && second == 1)
                    AuditCommittedRouteWorldSync(check, world, outputs, Main.player[0], new Microsoft.Xna.Framework.Point(x, y));
                if(gate!=0&&netMode==NetmodeID.Server)check(ReplyIs(0,expected),"native route server refusal uses exact shared preview reason");
                if (gate != 0)
                    check(Main.player[0].GetModPlayer<InscriptionPlayer>().TransactionCooldown == 0,
                        "native unmet route prerequisites do not start the shared equipment cooldown");
                byte[] afterFirst=Inventory(Main.player[0]);int sent=outputs.Sum(o=>o.Sent.Count);EndgameRouteTransactions.Handle(Main.player[0],0,material,first);
                check(Inventory(Main.player[0]).SequenceEqual(afterFirst)&&outputs.Sum(o=>o.Sent.Count)==sent,"native repeated first route request cannot repeat spending or output");
                DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                check(EndgameRouteTransactions.RequirementFailure(Main.player[1])==(gate==0?"Mods.XianXia.Routes.AlreadyChosen":""),"native second participant sees committed route lock or readiness after first refusal");
                EndgameRouteTransactions.Handle(Main.player[1],0,material,second);
                var chosen=(DownedBossSystem.EndgameRoute)(gate==0?first:second);
                check(DownedBossSystem.ChosenRoute==chosen&&Main.player[0].inventory[0].IsAir==(gate==0)&&Main.player[1].inventory[0].IsAir==(gate!=0),"native same-tick competing route requests consume exactly one participant material and preserve first valid choice");
                int loser=gate==0?1:0;Main.player[loser].GetModPlayer<InscriptionPlayer>().Initialize();byte[] loserBefore=Inventory(Main.player[loser]);
                EndgameRouteTransactions.Handle(Main.player[loser],0,material,(byte)((int)chosen%3+1));
                check(Inventory(Main.player[loser]).SequenceEqual(loserBefore)&&DownedBossSystem.ChosenRoute==chosen,"native route lock rejects losing participant after cooldown reset without material loss");
                if(netMode==NetmodeID.Server)check(ReplyIs(loser,"Mods.XianXia.Routes.AlreadyChosen"),"native losing participant receives permanent world lock feedback");
                var committed=new TagCompound();world.SaveWorldData(committed);world.LoadWorldData(committed);
                check(DownedBossSystem.ChosenRoute==chosen&&EndgameRouteTransactions.RequirementFailure(Main.player[loser])=="Mods.XianXia.Routes.AlreadyChosen","native chosen route remains locked after actual world-data save and reload hooks");
            }
            Main.netMode = NetmodeID.Server;
            byte packetKind = ((MemoryStream)probe.BaseStream).ToArray()[2];
            foreach (var (requestId, changedSlot, cooldown, unavailable) in new[]
            {
                (41u, false, false, false), (42u, true, false, false),
                (43u, false, true, false), (44u, false, false, true)
            })
            {
                world.LoadWorldData(new TagCompound());
                DownedBossSystem.DownedBosses.Add("old_heaven_dao_core");
                var requester = new Player { whoAmI = 0, active = true, statLife = 100, selectedItem = changedSlot ? 1 : 0 };
                requester.Center = new Microsoft.Xna.Framework.Vector2(x * 16 + 8, y * 16 + 8);
                Main.player[0] = requester;
                requester.inventory[0] = new Item(changedSlot || cooldown || unavailable ? material : ItemID.StoneBlock);
                requester.noItems = unavailable;
                requester.inventory[1] = new Item(material);
                var state = requester.GetModPlayer<XianXiaPlayer>();
                state.cultivationStage = CultivationStage.Tribulation;
                state.discoveredSpiritualEnergy = true;
                check(state.TryInitializeNetwork(state.CaptureSnapshot()), "native stale route fixture initializes its requester");
                var transactions = requester.GetModPlayer<InscriptionPlayer>();
                if (cooldown)
                    check(transactions.BeginTransaction(), "native authority has a shared equipment cooldown before a route click");
                byte[] before = Inventory(requester);
                foreach (var output in outputs) output.Sent.Clear();

                using var payload = new MemoryStream();
                using var writer = new BinaryWriter(payload);
                writer.Write((byte)16);
                writer.Write((byte)0);
                writer.Write(material);
                writer.Write((byte)DownedBossSystem.EndgameRoute.RebuildHeaven);
                writer.Write(requestId);
                payload.Position = 0;
                using var packet = new BinaryReader(payload);
                mod.HandlePacket(packet, 0);

                bool IsRejection(byte[] bytes) => bytes.Length > offset && bytes[2] == packetKind && bytes[offset] == 15;
                var refusals = outputs[0].Sent.Where(IsRejection).ToArray();
                check(refusals.Length == 1 && !outputs[1].Sent.Any(IsRejection),
                    "native correlated route refusal reaches only the requester");
                if (refusals.Length == 1)
                {
                    using var reply = new BinaryReader(new MemoryStream(refusals[0][(offset + 1)..]));
                    string reason = unavailable ? "PlayerUnavailable" : cooldown ? "TransactionCoolingDown" : "MaterialChanged";
                    check(reply.ReadUInt32() == requestId
                        && NetworkText.Deserialize(reply).ToString() == Language.GetTextValue("Mods.XianXia.Routes." + reason),
                        $"native route refusal carries the original request ID and {reason} reason");
                }
                check(Inventory(requester).SequenceEqual(before) && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None,
                    "native stale route request does not consume inventory or change the world");
                if (!cooldown && !unavailable)
                {
                    payload.Position = 0;
                    mod.HandlePacket(packet, 0);
                    check(outputs[0].Sent.Count(IsRejection) == 1 && transactions.TransactionCooldown == 0,
                        "native stale material replays are bounded without starting the shared transaction cooldown");
                    requester.selectedItem = 1;
                    var altarCenter = requester.Center;
                    requester.Center += new Microsoft.Xna.Framework.Vector2(400, 0);
                    EndgameRouteTransactions.Handle(requester, 1, material, 1, requestId + 1);
                    EndgameRouteTransactions.Handle(requester, 1, material, 1, requestId + 2);
                    check(outputs[0].Sent.Count(IsRejection) == 2 && transactions.TransactionCooldown == 0
                        && requester.inventory[1].stack == 1,
                        "native repeated requests outside altar range report once without blocking a corrected attempt");
                    requester.Center = altarCenter;
                    EndgameRouteTransactions.Handle(requester, 1, material, 1, requestId + 3);
                    check(requester.inventory[1].IsAir && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven,
                        "native corrected route material and altar distance allow immediate confirmation");
                }
                if (cooldown)
                {
                    payload.Position = 0;
                    mod.HandlePacket(packet, 0);
                    check(outputs[0].Sent.Count(IsRejection) == 1,
                        "native retries during the same route cooldown do not spam feedback");
                    for (int tick = 0; tick < 60; tick++) transactions.UpdateDead();
                    EndgameRouteTransactions.Handle(requester, 0, material, 1, requestId + 1);
                    check(requester.inventory[0].IsAir && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven,
                        "native fresh route confirmation succeeds after the cooldown expires");
                }
                if (unavailable)
                {
                    payload.Position = 0;
                    mod.HandlePacket(packet, 0);
                    check(outputs[0].Sent.Count(IsRejection) == 1 && transactions.TransactionCooldown == 0,
                        "native unavailable route replay does not spam replies or start a shared cooldown");
                    requester.noItems = false;
                    EndgameRouteTransactions.Handle(requester, 0, material, 1, requestId + 1);
                    check(requester.inventory[0].IsAir && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven,
                        "native recovery allows immediate route confirmation");
                    string completion = NetworkText.FromKey("Mods.XianXia.Routes.Completed",
                        NetworkText.FromKey(EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute))).ToString();
                    bool IsCompletion(byte[] bytes)
                    {
                        if (bytes.Length <= offset || bytes[2] != packetKind || bytes[offset] != 7) return false;
                        using var message = new BinaryReader(new MemoryStream(bytes[(offset + 1)..]));
                        return NetworkText.Deserialize(message).ToString() == completion;
                    }
                    check(outputs.All(output => output.Sent.Count(IsCompletion) == 1),
                        "native route completion reaches the winner with an empty slot and the other participant");
                    AuditRouteMaterialSync(check, requester, outputs, offset, packetKind, material, mod);
                    int winnerRefusals = outputs[0].Sent.Count(IsRejection);
                    EndgameRouteTransactions.Handle(requester, 0, material, 1, requestId + 1);
                    check(outputs[0].Sent.Count(IsRejection) == winnerRefusals
                        && outputs.All(output => output.Sent.Count(IsCompletion) == 1),
                        "native replay of the winning correlated confirmation remains silent");
                    Player competitor = Main.player[1];
                    competitor.inventory[0] = new Item(material);
                    var competitorTransactions = competitor.GetModPlayer<InscriptionPlayer>();
                    competitorTransactions.Initialize();
                    check(competitorTransactions.BeginTransaction(), "native competing route participant is already cooling down");
                    EndgameRouteTransactions.Handle(competitor, 0, material, 2, requestId + 1);
                    EndgameRouteTransactions.Handle(competitor, 0, material, 3, requestId + 2);
                    var conflicts = outputs[1].Sent.Where(IsRejection).ToArray();
                    check(conflicts.Length == 1 && outputs[0].Sent.Count(IsRejection) == winnerRefusals,
                        "native permanent route conflict is bounded and reaches only the losing participant");
                    if (conflicts.Length == 1)
                    {
                        using var conflict = new BinaryReader(new MemoryStream(conflicts[0][(offset + 1)..]));
                        check(conflict.ReadUInt32() == requestId + 1
                            && NetworkText.Deserialize(conflict).ToString() == Language.GetTextValue("Mods.XianXia.Routes.AlreadyChosen"),
                            "native conflict reports the permanent lock even while the loser is cooling down");
                    }
                    check(competitor.inventory[0].stack == 1 && competitorTransactions.TransactionCooldown == 60
                        && DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.RebuildHeaven,
                        "native permanent lock preserves losing material, equipment cooldown, and winning route");
                }
            }
        } finally {
            tile.HasTile=has;tile.TileType=oldType;world.LoadWorldData(savedWorld);for(int i=0;i<2;i++){Main.player[i]=originals[i];NetMessage.buffer[i].broadcast=broadcasts[i];}Main.netMode=mode;Main.myPlayer=local;Main.rand=random;clients.CopyTo(Netplay.Clients,0);
        }
        check(Main.player.Take(2).SequenceEqual(originals)&&tile.HasTile==has&&tile.TileType==oldType,"native competing route audit restores both participants tile world and connections");
    }

    private static void AuditCommittedRouteWorldSync(Action<bool, string> check, DownedBossSystem world,
        AuditOutputSocket[] outputs, Player requester, Microsoft.Xna.Framework.Point altar)
    {
        bool IsWorldData(byte[] packet) => packet.Length > 2 && packet[2] == MessageID.WorldData;
        var broadcasts = outputs.Select(output => output.Sent.Where(IsWorldData).ToArray()).ToArray();
        check(broadcasts.All(packets => packets.Length == 1),
            "native route confirmation broadcasts one world snapshot to each connected participant");
        if (broadcasts.Any(packets => packets.Length != 1)) return;

        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        var previousConnection = Netplay.Connection;
        var previousClient = Netplay.Clients[2];
        var joinOutput = new AuditOutputSocket(true);
        var saved = new TagCompound();
        world.SaveWorldData(saved);
        var committed = DownedBossSystem.ChosenRoute;
        int[] rewards = [ModContent.ItemType<RebuiltHeavenHeart>(), ModContent.ItemType<SeveredHeavenEdge>(),
            ModContent.ItemType<StarAbyssPact>()];
        var recipes = rewards.Select(type => Main.recipe.Take(Recipe.numRecipes).Single(recipe => recipe.createItem.type == type)).ToArray();
        var frame = ModContent.GetInstance<EndgameRouteFrameTile>();
        void CheckFrame(DownedBossSystem.EndgameRoute expected, int peer)
        {
            const string mapKey = "Mods.XianXia.Tiles.EndgameRouteFrameTile.MapEntry";
            string name = Language.GetTextValue(mapKey);
            string routeName = Language.GetTextValue(EndgameRouteTransactions.NameKey(expected));
            float r = 1, g = 1, b = 1;
            frame.ModifyLight(altar.X, altar.Y, ref r, ref g, ref b);
            var expectedLight = expected switch
            {
                DownedBossSystem.EndgameRoute.RebuildHeaven => (.12f, .3f, .18f),
                DownedBossSystem.EndgameRoute.SeverHeaven => (.32f, .08f, .06f),
                DownedBossSystem.EndgameRoute.AcceptStarAbyss => (.18f, .1f, .35f),
                _ => (.08f, .08f, .08f)
            };
            check(Main.tileLighted[frame.Type] && (r, g, b) == expectedLight
                && EndgameRouteFrameTile.GetMapLabel(name) == name + " · " + routeName
                && !name.StartsWith("Mods.XianXia.", StringComparison.Ordinal)
                && !routeName.StartsWith("Mods.XianXia.", StringComparison.Ordinal),
                $"native registered route frame light and map label follow {expected} for peer {peer}");
        }
        int Decode(byte[] snapshot)
        {
            byte[] payload = snapshot[2..];
            using var reader = new BinaryReader(new MemoryStream(payload));
            var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
            buffer.GetData(0, payload.Length, out int kind);
            return kind;
        }
        try
        {
            Netplay.Clients[2] = new RemoteClient { Id = 2, Socket = joinOutput, State = 3, IsActive = true };
            NetMessage.SendData(MessageID.WorldData, 2);
            var joinPackets = joinOutput.Sent.Where(IsWorldData).ToArray();
            check(joinPackets.Length == 1, "native server sends the committed world snapshot to a joining client");
            if (joinPackets.Length != 1) return;

            var alternate = (DownedBossSystem.EndgameRoute)((int)committed % 3 + 1);
            var alternateProgress = new TagCompound();
            world.SaveWorldData(alternateProgress);
            alternateProgress["chosenRoute"] = (int)alternate;
            world.LoadWorldData(alternateProgress);
            joinOutput.Sent.Clear();
            NetMessage.SendData(MessageID.WorldData, 2);
            byte[] alternateSnapshot = joinOutput.Sent.Single(IsWorldData);
            world.LoadWorldData(saved);

            Main.netMode = NetmodeID.MultiplayerClient;
            var snapshots = new[] { broadcasts[0][0], broadcasts[1][0], joinPackets[0] };
            for (int peer = 0; peer < snapshots.Length; peer++)
            {
                world.LoadWorldData(new TagCompound());
                CheckFrame(DownedBossSystem.EndgameRoute.None, peer);
                check(recipes.All(recipe => recipe.Conditions.All(condition => !condition.IsMet())),
                    $"native empty progress keeps all route recipes locked before peer {peer} receives {committed}");
                Main.myPlayer = peer;
                Netplay.Connection = new RemoteServer { State = 10 };
                check(Decode(snapshots[peer]) == MessageID.WorldData && DownedBossSystem.ChosenRoute == committed
                    && DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core")
                    && EndgameRouteTransactions.PreviewRequirementFailure(requester) == EndgameRouteTransactions.WorldRouteLocked,
                    $"native world decoder restores {committed}, core defeat and selection lock for peer {peer}");
                CheckFrame(committed, peer);
                for (int i = 0; i < recipes.Length; i++)
                    check(recipes[i].Conditions.Single().IsMet() == ((int)committed == i + 1),
                        $"native {committed} snapshot gates {recipes[i].createItem.Name} for peer {peer}");
            }
            AuditRouteCraft(check, committed, altar, receivingPlayer: 2, onCrafted: (actor, slot) =>
            {
                Item crafted = actor.inventory[slot];
                actor.armor[3] = crafted;
                actor.inventory[slot] = new Item();
                void CheckTooltip(bool enabled)
                {
                    var previousCulture = Language.ActiveCulture;
                    try
                    {
                        foreach (var culture in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
                        {
                            LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(culture));
                            var lines = new System.Collections.Generic.List<TooltipLine>();
                            crafted.ModItem.ModifyTooltips(lines);
                            string required = Language.GetTextValue(EndgameRouteTransactions.NameKey(committed));
                            string current = Language.GetTextValue(EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute));
                            string expected = enabled ? Language.GetTextValue("Mods.XianXia.Routes.RewardActive", required)
                                : Language.GetTextValue("Mods.XianXia.Routes.RewardWrongRoute", required, current);
                            check(lines.Count == 1 && lines[0].Name == "RouteRewardStatus" && lines[0].Text == expected
                                && !expected.Contains("Mods.XianXia.", StringComparison.Ordinal)
                                && expected.Contains(required, StringComparison.Ordinal)
                                && (enabled || expected.Contains(current, StringComparison.Ordinal)),
                                $"native crafted {committed} tooltip follows the world snapshot in {culture}; enabled={enabled}");
                        }
                    }
                    finally
                    {
                        LanguageManager.Instance.SetLanguage(previousCulture);
                    }
                }
                var active = ReadRouteAccessoryBonuses(actor);
                CheckTooltip(true);

                check(Decode(alternateSnapshot) == MessageID.WorldData && DownedBossSystem.ChosenRoute == alternate,
                    $"native client receives a different world route while wearing its crafted {committed} accessory");
                CheckFrame(alternate, 2);
                var inactive = ReadRouteAccessoryBonuses(actor);
                CheckRouteAccessoryBonuses(check, committed, true, inactive, active);
                CheckTooltip(false);

                check(Decode(joinPackets[0]) == MessageID.WorldData && DownedBossSystem.ChosenRoute == committed
                    && ReadRouteAccessoryBonuses(actor) == active && ReferenceEquals(actor.armor[3], crafted)
                    && actor.inventory[slot].IsAir,
                    $"native returning {committed} snapshot restores the same equipped accessory bonuses without duplicating the item");
                CheckFrame(committed, 2);
                CheckTooltip(true);
            });
        }
        finally
        {
            world.LoadWorldData(saved);
            Netplay.Clients[2] = previousClient;
            Netplay.Connection = previousConnection;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
        }
    }

    private static void AuditRouteMaterialSync(Action<bool, string> check, Player winner, AuditOutputSocket[] outputs,
        int offset, byte packetKind, int material, Mod mod)
    {
        bool IsOwnerCorrection(byte[] bytes) => bytes.Length > offset && bytes[2] == packetKind && bytes[offset] == 13;
        var ownerPackets = outputs[0].Sent.Where(IsOwnerCorrection).ToArray();
        var observerPackets = outputs[1].Sent.Where(bytes => bytes.Length > 2 && bytes[2] == MessageID.SyncEquipment).ToArray();
        check(ownerPackets.Length == 1 && !outputs[1].Sent.Any(IsOwnerCorrection) && observerPackets.Length == 1,
            "native route material spend sends one owner-only correction and one observer slot update");
        if (ownerPackets.Length != 1 || observerPackets.Length != 1) return;

        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        bool previousSsc = Main.ServerSideCharacter;
        var previousConnection = Netplay.Connection;
        try
        {
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.ServerSideCharacter = false;
            Netplay.Connection = new RemoteServer();
            var receiver = new Player { whoAmI = winner.whoAmI, active = true };
            receiver.inventory[0] = new Item(material) { favorited = true };
            receiver.inventory[1] = new Item(material);
            Main.player[winner.whoAmI] = receiver;
            byte[] vanillaPayload = observerPackets[0][2..];
            void DecodeVanillaAs(int local)
            {
                Main.myPlayer = local;
                using var reader = new BinaryReader(new MemoryStream(vanillaPayload));
                var buffer = new MessageBuffer { whoAmI = 256, readBuffer = vanillaPayload, reader = reader };
                buffer.GetData(0, vanillaPayload.Length, out int messageType);
                check(messageType == MessageID.SyncEquipment, "native equipment decoder recognizes the route material update");
            }
            void DecodeOwner(int sender)
            {
                using var reader = new BinaryReader(new MemoryStream(ownerPackets[0][offset..]));
                mod.HandlePacket(reader, sender);
            }

            DecodeVanillaAs(winner.whoAmI);
            DecodeOwner(1);
            check(receiver.inventory[0].type == material && receiver.inventory[0].favorited,
                "native owner ignores vanilla self-update and another player's correction");
            DecodeOwner(256);
            check(receiver.inventory[0].IsAir && !receiver.inventory[0].favorited && receiver.inventory[1].type == material,
                "native route owner applies the server correction to the spent slot only");
            var replacement = new Item(ItemID.StoneBlock);
            receiver.inventory[0] = replacement;
            DecodeOwner(256);
            check(ReferenceEquals(receiver.inventory[0], replacement), "native route owner rejects a replayed correction after refilling the slot");

            receiver.inventory[0] = new Item(material);
            DecodeVanillaAs(1);
            check(receiver.inventory[0].IsAir && receiver.inventory[1].type == material,
                "native route observer applies the vanilla update to the winning player's slot only");
        }
        finally
        {
            Main.player[winner.whoAmI] = winner;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            Main.ServerSideCharacter = previousSsc;
            Netplay.Connection = previousConnection;
        }
    }

    private static void AuditRouteTownDialogue(Action<bool, string> check)
    {
        var system = ModContent.GetInstance<DownedBossSystem>();
        var savedWorld = new TagCompound();
        system.SaveWorldData(savedWorld);
        var previousCulture = Language.ActiveCulture;
        var previousPlayers = (Main.player[0], Main.player[1]);
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        var previousClient = Netplay.Clients[0];
        var previousConnection = Netplay.Connection;
        var mod = ModLoader.GetMod("XianXia");
        string[] sellers = { "HerbSectApprentice", "WanderingArtificer", "TribulationObserver",
            "ArchiveScrollSpirit", "FallenHeavenMessenger" };
        string[] endings = { "RebuildEnding", "SeverEnding", "StarAbyssEnding" };
        try
        {
            var socket = new AuditOutputSocket(true);
            Netplay.Clients[0] = new RemoteClient { Id = 0, Socket = socket, State = 3, IsActive = true };
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            byte[,][] snapshots = new byte[4, 3][];
            for (int route = 0; route < snapshots.GetLength(0); route++)
            for (int progress = 0; progress < snapshots.GetLength(1); progress++)
            {
                var bosses = new System.Collections.Generic.List<string>();
                if (progress < 2) bosses.Add("old_heaven_dao_core");
                if (progress == 1) bosses.Add("moonbone_immortal");
                system.LoadWorldData(new TagCompound { ["chosenRoute"] = route,
                    ["downedBosses"] = bosses });
                socket.Sent.Clear();
                NetMessage.SendData(MessageID.WorldData, 0);
                snapshots[route, progress] = socket.Sent.Single(packet => packet.Length > 2 && packet[2] == MessageID.WorldData)[2..];
            }
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.player[0] = new Player { active = true, whoAmI = 0 };
            Main.player[1] = new Player { active = true, whoAmI = 1 };
            Main.player[0].GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.QiAwakening;
            Main.player[1].GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.DaoSevering;
            var npcs = sellers.Select(name => {
                var npc = new NPC();
                npc.SetDefaults(mod.Find<ModNPC>(name).Type);
                return npc.ModNPC;
            }).ToArray();
            var messenger = npcs.Single(npc => npc.Name == "FallenHeavenMessenger").NPC;
            var messengerShop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                .Single(shop => shop.FullName == "XianXia/FallenHeavenMessenger/Shop");
            void CheckFrameStock(bool unlocked, int route, int viewer)
            {
                var filled = new System.Collections.Generic.List<Item>();
                messengerShop.FillShop(filled, messenger);
                var stock = Enumerable.Range(0, 40).Select(_ => new Item()).ToArray();
                filled.CopyTo(stock, 0);
                NPCLoader.ModifyActiveShop(messenger, "Shop", stock);
                var offers = stock.Where(item => item?.type == ModContent.ItemType<EndgameRouteFrame>()).ToArray();
                check(offers.Length == (unlocked ? 1 : 0)
                    && offers.All(item => item.value == Item.buyPrice(gold: 15))
                    && stock.Any(item => item?.type == ModContent.ItemType<HeavenDaoRouteHint>()),
                    $"native synchronized Moonbone progress gates the frame and preserves the route guide: {route}/{viewer}/{unlocked}");
            }
            int ReceiveTownSnapshot(byte[] payload)
            {
                using var reader = new BinaryReader(new MemoryStream(payload));
                var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
                buffer.GetData(0, payload.Length, out int kind);
                return kind;
            }
            foreach (var language in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                LanguageManager.Instance.SetLanguage(GameCulture.FromCultureName(language));
                foreach (int route in new[] { 0, 1, 2, 3, 0 })
                {
                    for (int viewer = 0; viewer < 2; viewer++)
                    {
                        Main.myPlayer = viewer;
                        Netplay.Connection = new RemoteServer { State = 10 };
                        check(ReceiveTownSnapshot(snapshots[route, 0]) == MessageID.WorldData && (int)DownedBossSystem.ChosenRoute == route
                            && DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core"),
                            $"native town visitor receives route {route} and core progress from a server snapshot: {language}/{viewer}");
                        int reputation = DownedBossSystem.SectReputation;
                        var state = Main.LocalPlayer.GetModPlayer<XianXiaPlayer>();
                        var snapshot = state.CaptureSnapshot();
                        foreach (var npc in npcs)
                        {
                            string prefix = $"Mods.XianXia.TownGuidance.Dialogue.{npc.Name}.";
                            string[] localizedEndings = endings.Select(key => Language.GetTextValue(prefix + key)).ToArray();
                            string chat = npc.GetChat();
                            bool retryExpected = npc.Name == "TribulationObserver" && viewer == 1;
                            check(localizedEndings.Select((ending, index) => chat.StartsWith(ending, StringComparison.Ordinal)
                                    == (!retryExpected && route == index + 1)).All(match => match)
                                && chat.Contains(Language.GetTextValue($"Mods.XianXia.TownGuidance.Services.{npc.Name}"), StringComparison.Ordinal)
                                && !chat.Contains("Mods.XianXia.", StringComparison.Ordinal),
                                $"native town dialogue follows the synchronized world route for either viewer: {npc.Name}/{language}/{route}/{viewer}");
                            if (npc.Name == "FallenHeavenMessenger")
                            {
                                const string lockedService = "Mods.XianXia.TownGuidance.RouteLockedService";
                                const string selectionService = "Mods.XianXia.TownGuidance.RouteSelectionService";
                                string readOnlyHint = Language.GetTextValue(lockedService);
                                string selectionHint = Language.GetTextValue(selectionService);
                                check(readOnlyHint != lockedService && selectionHint != selectionService
                                    && chat.Contains(readOnlyHint, StringComparison.Ordinal) == (route != 0)
                                    && chat.Contains(selectionHint, StringComparison.Ordinal) == (route == 0),
                                    $"native messenger distinguishes route selection from read-only review: {language}/{route}/{viewer}");
                            }
                            if (retryExpected)
                            {
                                string retry = Language.GetTextValue("Mods.XianXia.Items.SectLedger.Guidance.RetryTribulation");
                                check(state.CanRetryTribulation() && chat.StartsWith(retry, StringComparison.Ordinal),
                                    $"native observer prioritizes the current visitor's trial retry over world dialogue: {language}/{route}");
                                int previousTimer = state.tribulationTimer;
                                try
                                {
                                    state.tribulationTimer = 60;
                                    check(npc.GetChat().StartsWith(Language.GetTextValue(prefix + "Active"), StringComparison.Ordinal),
                                        $"native observer prioritizes an active trial over world dialogue: {language}/{route}");
                                    Main.LocalPlayer.dead = true;
                                    CheckObserverPublicDialogue();
                                    state.tribulationTimer = previousTimer;
                                    CheckObserverPublicDialogue();

                                    void CheckObserverPublicDialogue()
                                    {
                                        string publicChat = npc.GetChat();
                                        check(!publicChat.StartsWith(Language.GetTextValue(prefix + "Active"), StringComparison.Ordinal)
                                            && !publicChat.StartsWith(retry, StringComparison.Ordinal)
                                            && (route == 0 || publicChat.StartsWith(localizedEndings[route - 1], StringComparison.Ordinal)),
                                            $"native observer uses public dialogue during death despite pending trial state: {language}/{route}");
                                    }
                                }
                                finally
                                {
                                    Main.LocalPlayer.dead = false;
                                    state.tribulationTimer = previousTimer;
                                }
                            }
                            if (route == 0 && npc.Name == "FallenHeavenMessenger")
                            {
                                check(chat.StartsWith(Language.GetTextValue(prefix + "CoreDefeated"), StringComparison.Ordinal),
                                    "native messenger restores route-selection guidance in the world with no choice");
                                string reason = viewer == 0 ? "NeedRealm" : "NeedAltar";
                                check(chat.EndsWith("\n" + Language.GetTextValue("Mods.XianXia.Routes." + reason), StringComparison.Ordinal)
                                    && chat.EndsWith(SectLedger.RouteReadiness(Main.LocalPlayer), StringComparison.Ordinal),
                                    $"native messenger gives the current visitor's own route blocker: {language}/{viewer}");
                                var actor = Main.LocalPlayer;
                                int savedDifficulty = Main.GameMode;
                                bool savedGoodWorld = Main.getGoodWorld;
                                Item savedItem = actor.inventory[57];
                                try
                                {
                                    Main.getGoodWorld = false;
                                    int materialType = ModContent.ItemType<RouteMaterial>();
                                    int bagType = mod.Find<ModItem>("OldHeavenDaoCoreBag").Type;
                                    string material = Lang.GetItemNameValue(materialType);
                                    string bag = Lang.GetItemNameValue(bagType);
                                    string boss = Lang.GetNPCNameValue(mod.Find<ModNPC>("OldHeavenDaoCore").Type);
                                    const string sourcePrefix = "Mods.XianXia.ClassPaths.BossMaterial";
                                    Main.GameMode = GameModeID.Normal;
                                    string direct = Language.GetTextValue(sourcePrefix + "Direct", material, boss);
                                    check(npc.GetChat().Contains(direct, StringComparison.Ordinal),
                                        $"native classic messenger names the direct route material source: {language}/{viewer}");
                                    Main.GameMode = GameModeID.Expert;
                                    string fromBag = Language.GetTextValue(sourcePrefix + "Bag", material, bag, boss);
                                    check(npc.GetChat().Contains(fromBag, StringComparison.Ordinal),
                                        $"native expert messenger names the route material bag: {language}/{viewer}");
                                    actor.inventory[57] = new Item(bagType);
                                    string carried = Language.GetTextValue(sourcePrefix + "CarriedBag", material, bag);
                                    check(npc.GetChat().Contains(carried, StringComparison.Ordinal) && actor.inventory[57].stack == 1,
                                        $"native expert messenger points to the carried bag without opening it: {language}/{viewer}");
                                    actor.inventory[57] = new Item(materialType);
                                    string supplied = npc.GetChat();
                                    check(!supplied.Contains(fromBag, StringComparison.Ordinal) && !supplied.Contains(carried, StringComparison.Ordinal)
                                        && actor.inventory[57].stack == 1 && state.CaptureSnapshot() == snapshot,
                                        $"native messenger omits material acquisition when already supplied: {language}/{viewer}");
                                }
                                finally
                                {
                                    Main.getGoodWorld = savedGoodWorld;
                                    Main.GameMode = savedDifficulty;
                                    actor.inventory[57] = savedItem;
                                }
                            }
                            if (route != 0 && npc.Name == "FallenHeavenMessenger")
                            {
                                var actor = Main.LocalPlayer;
                                int reward = route switch
                                {
                                    1 => ModContent.ItemType<RebuiltHeavenHeart>(),
                                    2 => ModContent.ItemType<SeveredHeavenEdge>(),
                                    _ => ModContent.ItemType<StarAbyssPact>()
                                };
                                string crafting = SectLedger.RouteRewardGuidance(DownedBossSystem.ChosenRoute, actor);
                                check(crafting.Contains(Lang.GetItemNameValue(reward), StringComparison.Ordinal)
                                    && chat.EndsWith(crafting, StringComparison.Ordinal),
                                    $"native messenger gives the current world reward recipe: {language}/{route}/{viewer}");
                                Item original = actor.armor[3];
                                try
                                {
                                    actor.armor[3] = new Item(reward);
                                    string equippedChat = npc.GetChat();
                                    check(equippedChat == chat[..^crafting.Length] && actor.armor[3].stack == 1,
                                        $"native messenger omits the recipe when the route reward is already equipped: {language}/{route}/{viewer}");
                                }
                                finally
                                {
                                    actor.armor[3] = original;
                                }
                            }
                        }
                        check(state.CaptureSnapshot() == snapshot && DownedBossSystem.SectReputation == reputation
                            && (int)DownedBossSystem.ChosenRoute == route && DownedBossSystem.ClaimedCommissions.Count == 0,
                            "native route dialogue does not progress the viewer or alter the world route");
                        CheckFrameStock(false, route, viewer);
                        check(ReceiveTownSnapshot(snapshots[route, 1]) == MessageID.WorldData
                            && (int)DownedBossSystem.ChosenRoute == route && DownedBossSystem.DownedBosses.Contains("moonbone_immortal"),
                            $"native messenger shop receives Moonbone progress alongside route {route}");
                        CheckFrameStock(true, route, viewer);
                        if (route == 0) continue;
                        check(ReceiveTownSnapshot(snapshots[route, 2]) == MessageID.WorldData
                            && (int)DownedBossSystem.ChosenRoute == route
                            && !DownedBossSystem.DownedBosses.Contains("old_heaven_dao_core"),
                            $"native client receives the recorded route without a Core defeat: {language}/{route}/{viewer}");
                        string recordedRoute = Language.GetTextValue(EndgameRouteTransactions.NameKey(DownedBossSystem.ChosenRoute));
                        foreach (var npc in npcs)
                        {
                            string prefix = $"Mods.XianXia.TownGuidance.Dialogue.{npc.Name}.";
                            string chat = npc.GetChat();
                            check(endings.All(ending => !chat.StartsWith(Language.GetTextValue(prefix + ending), StringComparison.Ordinal))
                                && !chat.Contains("Mods.XianXia.", StringComparison.Ordinal)
                                && (npc.Name != "FallenHeavenMessenger"
                                    || chat.StartsWith(Language.GetTextValue(prefix + "RouteNeedsCore", recordedRoute), StringComparison.Ordinal)
                                    && chat.Contains(Language.GetTextValue("Mods.XianXia.TownGuidance.RouteLockedService"), StringComparison.Ordinal)),
                                $"native {npc.Name} dialogue accounts for the missing Core defeat: {language}/{route}/{viewer}");
                        }
                    }
                }
            }
        }
        finally
        {
            (Main.player[0], Main.player[1]) = previousPlayers;
            Netplay.Clients[0] = previousClient;
            Netplay.Connection = previousConnection;
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            LanguageManager.Instance.SetLanguage(previousCulture);
            system.LoadWorldData(savedWorld);
        }
    }
}
