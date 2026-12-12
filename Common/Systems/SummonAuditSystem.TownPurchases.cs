using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using XianXia.Common.Players;
using XianXia.Content.Items.Guides;
using XianXia.Content.Items.Materials;
using XianXia.Content.NPCs.Town;
using XianXia.Content.Projectiles;

namespace XianXia.Common.Systems;

public partial class SummonAuditSystem
{
    private static void AuditTownPurchases(Action<bool,string> check)
    {
        int npcSlot=Enumerable.Range(0,Main.maxNPCs).First(i=>!Main.npc[i].active);NPC oldNpc=Main.npc[npcSlot];Player oldPlayer=Main.player[0];
        int mode=Main.netMode,local=Main.myPlayer,npcShop=Main.npcShop,oldShop=Main.oldNPCShop,split=Main.stackSplit;
        bool left=Main.mouseLeft,release=Main.mouseLeftRelease;Item mouse=Main.mouseItem;var shops=Main.instance.shop;var sellback=Main.shopSellbackHelper;var random=Main.rand;string chat=Main.npcChatText;bool inventory=Main.playerInventory;
        var existing=Main.item.Where(i=>i.active).ToHashSet();
        int[] recipes=(int[])Main.availableRecipe.Clone();int recipeCount=Main.numAvailableRecipes,focus=Main.focusRecipe;

        try {
            Main.netMode=NetmodeID.SinglePlayer;Main.myPlayer=0;Main.instance.shop=shops==null?new Chest[100]:(Chest[])shops.Clone();Main.shopSellbackHelper=new ItemShopSellbackHelper();

            Main.rand=new Terraria.Utilities.UnifiedRandom(319);
            var mod=ModContent.GetInstance<global::XianXia.XianXia>();
            AuditTownNameTransport(check, npcSlot);
            var gates = TownStockGateFixtures().ToDictionary(rule => (rule.Seller, rule.Item));
            var reputationField = typeof(DownedBossSystem).GetField("<SectReputation>k__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            var sellers = new[] { ("HerbSectApprentice", "AlchemyCauldron"), ("WanderingArtificer", "ArtifactForge"),
                ("TribulationObserver", "TribulationGauge"), ("ArchiveScrollSpirit", "SectLedger"),
                ("FallenHeavenMessenger", "HeavenDaoFragment"), ("HerbSectApprentice", "ClassPathManual"),
                ("ArchiveScrollSpirit", "ClassPathManual"), ("HerbSectApprentice", "QiCondensingPill"),
                ("TribulationObserver", "TribulationTrainingToken") }.Concat(gates.Keys);
            var profiles = new[] { (Adjustment: 1.0, Discount: false), (Adjustment: 0.75, Discount: false), (Adjustment: 0.75, Discount: true) };
            foreach(var seller in sellers)foreach(var profile in profiles)foreach(int wallet in new[]{0,1,2,3}) {
                var npc=new NPC { whoAmI=npcSlot };npc.SetDefaults(mod.Find<ModNPC>(seller.Item1).Type);npc.active=true;npc.Center=new Microsoft.Xna.Framework.Vector2(Main.maxTilesX*8,100);Main.npc[npcSlot]=npc;

                var actor=new Player { whoAmI=0,active=true,statLife=100 };actor.Center=npc.Center;Main.player[0]=actor;actor.SetTalkNPC(npcSlot,false);Main.SetNPCShopIndex(1);
                gates.TryGetValue(seller, out var gate);
                actor.GetModPlayer<XianXiaPlayer>().cultivationStage = seller.Item2 == "QiCondensingPill"
                    ? CultivationStage.QiAwakening : gate.Stage;
                string shopName = null;
                npc.ModNPC.OnChatButtonClicked(true, ref shopName);
                NPCShop shop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                    .Single(candidate => candidate.FullName == $"XianXia/{seller.Item1}/{shopName}");
                if (wallet == 0 && profile.Adjustment == 1.0 && seller.Item2 != "ClassPathManual")
                    AuditTownServiceChat(npc.ModNPC, check);
                if (seller.Item1 == "WanderingArtificer" && wallet == 0 && profile.Adjustment == 1.0)
                {
                    string dialogue = npc.ModNPC.GetChat();
                    foreach (string station in new[] { "ArtifactForge", "ThunderPatternForge", "HeavenFireFurnace", "DaoSeveringAltar" })
                        check(dialogue.Contains(Lang.GetItemNameValue(mod.Find<ModItem>(station).Type), StringComparison.Ordinal),
                            $"native artificer identifies the registered refining station {station}");
                }
                if (seller.Item2 == "HeavenDaoFragment" && wallet == 0 && profile.Adjustment == 1.0)
                {
                    string dialogue = npc.ModNPC.GetChat();
                    var mentionedItems = new List<string> { "HeavenDaoRouteHint", "RouteMaterial", "OldHeavenDaoCoreBag" };
                    if (DownedBossSystem.ChosenRoute == DownedBossSystem.EndgameRoute.None) mentionedItems.Add("DaoSeveringAltar");
                    foreach (string itemName in mentionedItems)
                        check(dialogue.Contains(Lang.GetItemNameValue(mod.Find<ModItem>(itemName).Type), StringComparison.Ordinal),
                            $"native messenger route dialogue identifies the registered item {itemName}");
                }
                actor.currentShoppingSettings=new ShoppingSettings { PriceAdjustment=profile.Adjustment };actor.discountEquipped=actor.discountAvailable=profile.Discount;Main.shopSellbackHelper=new ItemShopSellbackHelper();
                bool routeFrame = seller.Item2 == "EndgameRouteFrame";
                bool addedBoss = gate.Boss != null && DownedBossSystem.DownedBosses.Add(gate.Boss);
                bool previousWyrm = DownedBossSystem.DownedSpiritVeinWyrm;
                int previousReputation = DownedBossSystem.SectReputation;
                var chest = new Chest();
                try
                {
                    if (gate.Boss == "spirit_vein_wyrm") DownedBossSystem.DownedSpiritVeinWyrm = true;
                    reputationField.SetValue(null, Math.Max(previousReputation, gate.Reputation));
                    var rows = new List<Item>();
                    shop.FillShop(rows, npc);
                    rows.CopyTo(chest.item, 0);
                    NPCLoader.ModifyActiveShop(npc, "Shop", chest.item);
                }
                finally
                {
                    if (addedBoss) DownedBossSystem.DownedBosses.Remove(gate.Boss);
                    DownedBossSystem.DownedSpiritVeinWyrm = previousWyrm;
                    reputationField.SetValue(null, previousReputation);
                }
                Main.instance.shop[1] = chest;
                int product = mod.Find<ModItem>(seller.Item2).Type;
                int index = Array.FindIndex(chest.item, item => item?.type == product);
                check(index >= 0, $"native town purchase finds unlocked stock for {seller.Item1}/{seller.Item2}");
                Item item = chest.item[index];
                actor.GetItemExpectedPrice(item, out _, out long buying);
                check(buying>0&&buying<10000000,"native town purchase quote is positive and within funded wallet fixture: "+seller.Item1+"/"+profile);
                if (routeFrame && profile.Adjustment == 1.0)
                    check(buying == Item.buyPrice(gold: 15), "native neutral messenger quote for the route frame is fifteen gold");
                long value=wallet switch { 0=>0L,1=>buying-1,2=>buying,_=>10000000L };
                SetAuditCoinWallet(actor, value);
                long before=CountAuditCoins(actor);bool funded=wallet>=2;int stock=item.stack;
                Main.mouseItem=new Item();Main.mouseLeft=Main.mouseLeftRelease=true;Main.stackSplit=0;
                bool verifyPillGuide = (seller.Item2 is "QiCondensingPill" or "FoundationPill")
                    && profile.Adjustment == 1.0 && wallet == 2;
                string pillDirections = null;
                var ledger = ModContent.GetInstance<SectLedger>();
                if (seller.Item2 == "TribulationTrainingToken" && profile.Adjustment == 1.0 && wallet == 2)
                    actor.GetModPlayer<XianXiaPlayer>().cultivationStage = CultivationStage.Foundation;
                if (verifyPillGuide)
                {
                    string location = NearbySupplyGuide.RelativeLocation(actor.Center.ToTileCoordinates(), npc.Center.ToTileCoordinates());
                    pillDirections = ledger.GetLocalization("Guidance.ScrollShop").Format(
                        Lang.GetNPCNameValue(npc.type), location, Lang.GetItemNameValue(product));
                    check(SectLedger.GetPreparation(actor).Contains(pillDirections, StringComparison.Ordinal),
                        $"native ledger gives shop directions before buying {seller.Item2}");
                }
                ItemSlot.LeftClick(chest.item,ItemSlot.Context.ShopItem,index);
                check(funded?Main.mouseItem.type==product&&Main.mouseItem.stack==1:Main.mouseItem.IsAir,"native town purchase click delivers one service item only with enough coins: "+seller.Item1+"/"+profile+"/"+wallet);
                check(CountAuditCoins(actor)==before-(funded?buying:0),"native town purchase click applies exact quote at zero short exact and change boundaries: "+seller.Item1+"/"+profile+"/"+wallet);
                if (seller.Item2 == "ClassPathManual" && funded)
                {
                    check(Main.mouseItem.type == product && Main.mouseItem.stack == 1 && !Main.mouseItem.CanShimmer(),
                        $"native purchased class path manual rejects Shimmer: {seller.Item1}/{profile}/{wallet}");
                }
                ItemSlot.LeftClick(chest.item,ItemSlot.Context.ShopItem,index);
                check((funded?Main.mouseItem.type==product&&Main.mouseItem.stack==1:Main.mouseItem.IsAir)&&CountAuditCoins(actor)==before-(funded?buying:0)&&chest.item[index].type==product&&chest.item[index].stack==stock,"native immediate repeated town purchase click cannot double-spend or alter unlimited stock: "+seller.Item1+"/"+profile+"/"+wallet);
                check(Main.item.Where(i=>i.active).ToHashSet().SetEquals(existing),"native town purchase transfers to cursor without duplicate world drops");
                if (seller.Item2 == "TribulationTrainingToken" && profile.Adjustment == 1.0 && wallet == 2)
                {
                    string name = Lang.GetItemNameValue(product);
                    string cursorHint = ledger.GetLocalization("Guidance.RetryWithCursorToken").Format(name);
                    string carriedHint = ledger.GetLocalization("Guidance.RetryWithCarriedToken").Format(name);
                    check(SectLedger.GetPreparation(actor).Contains(cursorHint),
                        "native transaction puts the bought retry token on the cursor and the ledger shows how to stow it");
                    Main.mouseLeft = Main.mouseLeftRelease = true;
                    ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, 0);
                    Item token = actor.inventory[0];
                    check(Main.mouseItem.IsAir && token.type == product && token.stack == 1
                        && SectLedger.GetPreparation(actor).Contains(carriedHint),
                        "native transaction stows the bought retry token and the ledger recognizes the carried token");
                    actor.selectedItem = 0;
                    var state = actor.GetModPlayer<XianXiaPlayer>();
                    check(token.ModItem.CanUseItem(actor) && token.ModItem.UseItem(actor) == true
                        && state.tribulationTimer > 0 && state.cultivationStage == CultivationStage.Foundation,
                        "native bought retry token starts the unfinished Foundation trial");
                    var activeTrial = state.CaptureSnapshot();
                    check(!token.ModItem.CanUseItem(actor) && token.ModItem.UseItem(actor) == false
                        && state.CaptureSnapshot() == activeTrial && token.stack == 1 && !token.consumable
                        && CountAuditCoins(actor) == before - buying,
                        "native duplicate retry neither restarts the active trial nor costs another token or charge");
                }
                bool verifyResale = gate.Item != null && profile.Discount && wallet == 2;
                if (routeFrame && funded)
                {
                    const int destination = 0;
                    Main.mouseLeft = Main.mouseLeftRelease = true;
                    ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, destination);
                    Item frame = actor.inventory[destination];
                    check(Main.mouseItem.IsAir && frame.type == product && frame.stack == 1 && frame.consumable
                        && frame.createTile == ModContent.TileType<Content.Tiles.BossDecorations.EndgameRouteFrameTile>()
                        && CountAuditCoins(actor) == before - buying,
                        $"native purchased route frame reaches the backpack as one placeable item: {profile}/{wallet}");
                    if (profile.Adjustment == 1.0 && wallet == 2)
                        AuditPurchasedRouteFrameLifecycle(check, actor, destination);
                }

                if (seller.Item2 == "FoundationPill" && funded)
                    AuditPurchasedFoundationEligibility(check, actor, Main.mouseItem);
                if (verifyPillGuide)
                {
                    string pillName = Lang.GetItemNameValue(product);
                    string cursorHint = ledger.GetLocalization("Guidance.MoveBreakthroughItemFromCursor").Format(pillName);
                    string carriedHint = ledger.GetLocalization("Guidance.CarriedBreakthroughItem").Format(pillName);
                    string heldGuide = SectLedger.GetPreparation(actor);
                    check(heldGuide.Contains(cursorHint, StringComparison.Ordinal) && !heldGuide.Contains(pillDirections, StringComparison.Ordinal),
                        $"native ledger directs the buyer to stow {seller.Item2} after the shop click");
                    const int destination = 0;
                    Main.mouseLeft = Main.mouseLeftRelease = true;
                    ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, destination);
                    string carriedGuide = SectLedger.GetPreparation(actor);
                    check(Main.mouseItem.IsAir && actor.inventory[destination].type == product && actor.inventory[destination].stack == 1
                        && carriedGuide.Contains(carriedHint, StringComparison.Ordinal)
                        && !carriedGuide.Contains(cursorHint, StringComparison.Ordinal) && !carriedGuide.Contains(pillDirections, StringComparison.Ordinal)
                        && CountAuditCoins(actor) == before - buying,
                        $"native ledger recognizes the purchased {seller.Item2} in inventory without another charge");
                    AuditPurchasedBreakthroughUse(check, actor, destination, before - buying,
                        seller.Item2 == "QiCondensingPill" ? CultivationStage.QiCondensation : CultivationStage.Foundation);
                }

                if (seller.Item2 == "ClassPathManual" && funded)
                {
                    string recipientName = seller.Item1 == "HerbSectApprentice" ? "ArchiveScrollSpirit" : "HerbSectApprentice";
                    var recipient = new NPC { whoAmI = npcSlot };
                    recipient.SetDefaults(mod.Find<ModNPC>(recipientName).Type);
                    recipient.active = true;
                    recipient.Center = npc.Center;
                    Main.npc[npcSlot] = recipient;

                    NPCShop recipientShop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                        .Single(candidate => candidate.FullName == $"XianXia/{recipientName}/{shopName}");
                    Item purchasedManual = Main.mouseItem;
                    Main.mouseItem = new Item();
                    Item[] purchaseInventory = actor.inventory.Select(entry => entry.Clone()).ToArray();

                    foreach (var resaleProfile in profiles)
                    {
                        // Each branch starts with the same purchase and a fresh vendor session.
                        for (int slot = 0; slot < actor.inventory.Length; slot++)
                            actor.inventory[slot] = purchaseInventory[slot].Clone();
                        Main.shopSellbackHelper = new ItemShopSellbackHelper();
                        actor.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = resaleProfile.Adjustment };
                        actor.discountEquipped = actor.discountAvailable = resaleProfile.Discount;

                        var recipientRows = new List<Item>();
                        recipientShop.FillShop(recipientRows, recipient);
                        var recipientChest = new Chest();
                        recipientRows.CopyTo(recipientChest.item, 0);
                        NPCLoader.ModifyActiveShop(recipient, shopName, recipientChest.item);
                        Main.instance.shop[1] = recipientChest;

                        const int saleSlot = 0;
                        actor.inventory[saleSlot] = purchasedManual.Clone();
                        actor.GetItemExpectedPrice(actor.inventory[saleSlot], out long adjustedValue, out _);
                        long saleProceeds = adjustedValue <= 0 ? 0 : Math.Max(1, adjustedValue / 5);
                        string scenario = $"{seller.Item1}/{profile}/{recipientName}/{resaleProfile}/{wallet}";
                        check(saleProceeds > 0 && saleProceeds <= buying,
                            $"native class path manual resale proceeds do not exceed purchase: {scenario}; {saleProceeds}/{buying}");

                        long balanceBeforeSale = CountAuditCoins(actor);
                        ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, saleSlot);
                        check(actor.inventory[saleSlot].IsAir && CountAuditCoins(actor) == balanceBeforeSale + saleProceeds,
                            $"native cross-vendor sale removes one manual and pays the quoted proceeds: {scenario}");
                        ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, saleSlot);
                        check(CountAuditCoins(actor) == balanceBeforeSale + saleProceeds && Main.item.Where(i => i.active).ToHashSet().SetEquals(existing),
                            $"native repeat sale of an empty slot adds no coins or world drops: {scenario}");
                    }
                }
                if (verifyResale)
                {
                    string recipientName = seller.Item1 == "HerbSectApprentice" ? "ArchiveScrollSpirit" : "HerbSectApprentice";
                    var recipient = new NPC { whoAmI = npcSlot };
                    recipient.SetDefaults(mod.Find<ModNPC>(recipientName).Type);
                    recipient.active = true;
                    recipient.Center = npc.Center;
                    Main.npc[npcSlot] = recipient;
                    var recipientShop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                        .Single(shop => shop.FullName == $"XianXia/{recipientName}/Shop");
                    var recipientStock = new List<Item>();
                    recipientShop.FillShop(recipientStock, recipient);
                    var recipientChest = new Chest();
                    recipientStock.CopyTo(recipientChest.item, 0);
                    NPCLoader.ModifyActiveShop(recipient, "Shop", recipientChest.item);
                    Main.instance.shop[1] = recipientChest;
                    Main.shopSellbackHelper = new ItemShopSellbackHelper();
                    actor.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = 1.5 };
                    actor.discountAvailable = actor.discountEquipped = false;
                    const int saleSlot = 0;
                    if (!routeFrame)
                    {
                        Main.mouseLeft = Main.mouseLeftRelease = true;
                        ItemSlot.LeftClick(actor.inventory, ItemSlot.Context.InventoryItem, saleSlot);
                    }
                    Item purchasedOffer = actor.inventory[saleSlot];
                    check(Main.mouseItem.IsAir && purchasedOffer.type == product && purchasedOffer.stack == 1,
                        $"native gated resale uses the one purchased item: {seller.Item1}/{seller.Item2}");
                    actor.GetItemExpectedPrice(purchasedOffer, out long adjustedValue, out _);
                    long saleQuote = adjustedValue <= 0 ? 0 : Math.Max(1, adjustedValue / 5);
                    long previousCoins = CountAuditCoins(actor);
                    ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, saleSlot);
                    check(actor.inventory[saleSlot].IsAir && CountAuditCoins(actor) == previousCoins + saleQuote
                        && saleQuote <= buying && Main.item.Where(entry => entry.active).ToHashSet().SetEquals(existing),
                        $"native discounted purchase cannot profit on cross-vendor resale: {seller.Item1}/{seller.Item2}");
                }
            }

            AuditFishingSales(check);
            AuditTownBiomePurchases(check, npcSlot, CountAuditCoins, existing);
        } finally {
            Main.npc[npcSlot]=oldNpc;Main.player[0]=oldPlayer;Main.netMode=mode;Main.myPlayer=local;Main.SetNPCShopIndex(npcShop);Main.oldNPCShop=oldShop;Main.stackSplit=split;Main.mouseLeft=left;Main.mouseLeftRelease=release;Main.mouseItem=mouse;Main.instance.shop=shops;Main.shopSellbackHelper=sellback;Main.rand=random;Main.npcChatText=chat;Main.playerInventory=inventory;
            recipes.CopyTo(Main.availableRecipe,0);Main.numAvailableRecipes=recipeCount;Main.focusRecipe=focus;
        }
        check(ReferenceEquals(Main.npc[npcSlot],oldNpc)&&ReferenceEquals(Main.player[0],oldPlayer)&&ReferenceEquals(Main.mouseItem,mouse)&&ReferenceEquals(Main.instance.shop,shops)&&ReferenceEquals(Main.shopSellbackHelper,sellback)&&Main.availableRecipe.SequenceEqual(recipes),"native town purchase audit restores seller buyer cursor shop sellback and recipe context");
    }

    private static void AuditPurchasedBreakthroughUse(Action<bool, string> check, Player actor, int slot, long balance,
        CultivationStage target)
    {
        var state = actor.GetModPlayer<XianXiaPlayer>();
        Item pill = actor.inventory[slot];
        int type = pill.type;
        state.discoveredSpiritualEnergy = true;
        check(!pill.GetGlobalItem<PillQualitySystem>().Crafted && state.TryInitializeNetwork(state.CaptureSnapshot()),
            $"native shop-bought pill uses standard quality and initializes the isolated authority player for {target}");
        int previousMode = Main.netMode, previousLocal = Main.myPlayer;
        int previousSelected = actor.selectedItem;
        RemoteClient previousClient = Netplay.Clients[actor.whoAmI];
        string boss = CultivationRules.GetRequiredBoss(target);
        bool requiresBoss = boss.Length > 0;
        bool previouslyDefeated = requiresBoss && DownedBossSystem.DownedBosses.Remove(boss);
        try
        {
            Netplay.Clients[actor.whoAmI] = new RemoteClient {
                Id = actor.whoAmI, Socket = new AuditOutputSocket(true), State = 10, IsActive = true
            };
            actor.selectedItem = slot;
            Main.netMode = NetmodeID.Server;
            Main.myPlayer = Main.maxPlayers;
            if (requiresBoss)
            {
                var locked = state.CaptureSnapshot();
                CultivationItemTransactions.HandleRequest(actor, slot, type);
                check(ReferenceEquals(actor.inventory[slot], pill) && pill.stack == 1
                    && state.CaptureSnapshot() == locked && CountAuditCoins(actor) == balance
                    && state.ProgressionItemCooldown > 0,
                    "native authority keeps the exact purchased Foundation Pill when the prerequisite boss is alive");
                DownedBossSystem.DownedBosses.Add(boss);
                state.ProgressionItemCooldown = 0;
            }
            CultivationItemTransactions.HandleRequest(actor, slot, type);
            var advanced = state.CaptureSnapshot();
            check(state.cultivationStage == target && actor.inventory[slot].IsAir
                && (requiresBoss ? advanced.Timer > 0 && advanced.TrialStage == (byte)target
                    && advanced.Kind == (byte)XianXiaPlayer.TribulationKind.Minor : advanced.Timer == 0)
                && CountAuditCoins(actor) == balance,
                $"native authority advances to {target}, consumes the exact purchased pill and starts only its required trial");
            CultivationItemTransactions.HandleRequest(actor, slot, type);
            check(state.CaptureSnapshot() == advanced && actor.inventory[slot].IsAir && CountAuditCoins(actor) == balance,
                $"native duplicate purchased pill request preserves inventory, realm and balance at {target}");
            if (requiresBoss)
                AuditPurchasedFoundationTrial(check, actor, state, slot, balance);
        }
        finally
        {
            Main.netMode = previousMode;
            Main.myPlayer = previousLocal;
            actor.selectedItem = previousSelected;
            Netplay.Clients[actor.whoAmI] = previousClient;
            if (requiresBoss && !previouslyDefeated) DownedBossSystem.DownedBosses.Remove(boss);
        }

        if (requiresBoss) return;
        string next = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
            CultivationStatusText.StageName(CultivationStage.Foundation),
            Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.FoundationPill>()));
        check(SectLedger.GetPreparation(actor).StartsWith(next + "\n", StringComparison.Ordinal),
            "native ledger advances to Foundation preparation after using the purchased condensation pill");
    }

    private static void AuditPurchasedFoundationTrial(Action<bool, string> check, Player actor, XianXiaPlayer state,
        int slot, long balance)
    {
        var ledger = ModContent.GetInstance<SectLedger>();
        string activeTrial = ledger.GetLocalization("Guidance.ActiveTribulation").Value;
        string minorAdvice = Language.GetTextValue("Mods.XianXia.CultivationStatus.MinorTrialAdvice");
        string activeGuide = SectLedger.GetNextGuidance(actor);
        check(activeGuide.Contains(activeTrial, StringComparison.Ordinal)
            && activeGuide.Contains("\n" + minorAdvice, StringComparison.Ordinal) && !minorAdvice.Contains("Mods.XianXia."),
            "native ledger shows localized lightning advice for the active purchased Foundation trial");
        var initial = state.CaptureSnapshot();
        var update = (Action)typeof(XianXiaPlayer).GetMethod("UpdateTribulation",
            BindingFlags.Instance | BindingFlags.NonPublic)!.CreateDelegate(typeof(Action), state);
        var freeSlots = Enumerable.Range(0, Main.maxProjectiles).Where(index => !Main.projectile[index].active)
            .ToDictionary(index => index, index => Main.projectile[index]);
        var random = Main.rand;
        try
        {
            Main.rand = new Terraria.Utilities.UnifiedRandom(2282);
            foreach (int index in freeSlots.Keys)
                Main.projectile[index] = new Projectile { whoAmI = index };
            int interval = Math.Max(38, 110 - initial.Intensity * 8);
            int warningType = ModContent.ProjectileType<TribulationWarningLineProjectile>();
            int lightningType = ModContent.ProjectileType<TribulationLightningProjectile>();
            int warnings = 0;
            Projectile[] Strikes() => freeSlots.Keys.Select(index => Main.projectile[index])
                .Where(shot => shot.active && shot.type == lightningType && shot.owner == actor.whoAmI).ToArray();

            for (int tick = 0; tick < initial.Timer; tick++)
            {
                update();
                if (state.tribulationTimer == 0 || state.tribulationTimer % interval != 0) continue;
                int index = freeSlots.Keys.Single(index => Main.projectile[index].active
                    && Main.projectile[index].owner == actor.whoAmI && Main.projectile[index].type == warningType);
                Projectile warning = Main.projectile[index];
                int strikesBefore = Strikes().Length;
                bool harmless = true;
                for (int frame = 1; frame < TribulationWarningLineProjectile.Lifetime; frame++)
                {
                    harmless &= warning.active && warning.ModProjectile.CanDamage() == false
                        && !warning.ModProjectile.CanHitPlayer(actor);
                    warning.Update(index);
                }
                check(harmless && warning.active && warning.timeLeft == 1 && Strikes().Length == strikesBefore,
                    "native purchased Foundation warning stays harmless and emits no strike before its final update");
                warning.Update(index);
                Projectile[] released = Strikes();
                check(released.Length == strikesBefore + 1 && released.All(shot => shot.ModProjectile.CanDamage() == true),
                    "native purchased Foundation warning releases one active strike on expiry");
                if (warnings == 0)
                {
                    AuditPurchasedTrialStrikeTargets(check, actor, released.Single());
                    AuditPurchasedTrialStrikeFlight(check, actor, released.Single(), floorTile: -1);
                }
                if (warnings == 1)
                    AuditPurchasedTrialStrikeFlight(check, actor, released.Single(), TileID.Stone);
                if (warnings == 2)
                    AuditPurchasedTrialStrikeFlight(check, actor, released.Single(), TileID.Platforms);
                warnings++;
            }
            check(warnings > 0 && warnings == (initial.Timer - 1) / interval,
                "native purchased Foundation trial schedules each expected warning across its full countdown");
            Projectile[] remnants = Strikes();
            check(remnants.Length == warnings - 3 && remnants.All(shot => shot.ModProjectile.CanDamage() == false),
                "native purchased Foundation trial completion immediately disarms its previously released strikes");
            foreach (Projectile strike in remnants)
            {
                var center = strike.Center;
                bool fadesInPlace = true;
                for (int frame = 1; frame < TribulationLightningProjectile.CancellationFade; frame++)
                {
                    strike.Update(strike.whoAmI);
                    fadesInPlace &= strike.active && strike.Center == center
                        && strike.timeLeft == TribulationLightningProjectile.CancellationFade - frame
                        && strike.ModProjectile.CanDamage() == false && !strike.ModProjectile.CanHitPlayer(actor);
                }
                check(fadesInPlace, "native completed Foundation strike fades in place without harm for each remaining frame");
                strike.Update(strike.whoAmI);
                check(!strike.active, "native completed Foundation strike expires on its final cancellation update");
            }
            check(!freeSlots.Keys.Any(index => Main.projectile[index].active),
                "native purchased Foundation trial teardown leaves no active hazard or replacement projectile");
            var completed = state.CaptureSnapshot();
            check(completed.Stage == (byte)CultivationStage.Foundation && completed.Timer == 0 && completed.Kind == 0
                && completed.TrialStage == 0 && completed.ClearedStages == 1 << (int)CultivationStage.Foundation
                && completed.Comprehension == 1 && !state.CanRetryTribulation(),
                "native purchased Foundation trial completes and awards exactly one comprehension");
            update();
            check(state.CaptureSnapshot() == completed && actor.inventory[slot].IsAir && CountAuditCoins(actor) == balance,
                "native extra tick cannot repeat the purchased Foundation trial reward or charge");
            string next = Language.GetTextValue("Mods.XianXia.BreakthroughGuide.Next",
                CultivationStatusText.StageName(CultivationStage.GoldenCore),
                Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.StarEclipseCrystal>()));
            string nextGuide = SectLedger.GetNextGuidance(actor);
            check(!nextGuide.Contains(activeTrial, StringComparison.Ordinal)
                && !nextGuide.Contains(minorAdvice, StringComparison.Ordinal)
                && SectLedger.GetPreparation(actor).StartsWith(next + "\n", StringComparison.Ordinal),
                "native ledger drops the active trial hint and shows Golden Core preparation after completion");
        }
        finally
        {
            foreach (var (index, projectile) in freeSlots)
                Main.projectile[index] = projectile;
            Main.rand = random;
        }
    }

    private static void AuditPurchasedTrialStrikeFlight(Action<bool, string> check, Player actor, Projectile strike, int floorTile)
    {
        var origin = strike.Center.ToTileCoordinates();
        const int corridorWidth = 5;
        const int floorRow = 13;
        int rows = floorTile == TileID.Stone ? floorRow + 1
            : (TribulationLightningProjectile.Lifetime * 18 + strike.height) / 16 + 3;
        var terrain = new AuditTileSnapshot[corridorWidth, rows];
        int left = origin.X - corridorWidth / 2, top = Math.Max(0, origin.Y - 2);
        var originalCenter = actor.Center;
        for (int x = 0; x < corridorWidth; x++)
        for (int y = 0; y < rows; y++)
            terrain[x, y] = AuditTileSnapshot.Capture(Main.tile[left + x, top + y]);
        try
        {
            for (int x = 0; x < corridorWidth; x++)
            for (int y = 0; y < rows; y++)
                Main.tile[left + x, top + y].ClearEverything();
            actor.Center = strike.Center + new Microsoft.Xna.Framework.Vector2(160f, 0f);
            int floor = top + floorRow;
            if (floorTile >= 0)
            {
                for (int x = 0; x < corridorWidth; x++)
                {
                    Tile tile = Main.tile[left + x, floor];
                    tile.HasTile = true;
                    tile.TileType = (ushort)floorTile;
                }
            }
            if (floorTile == TileID.Stone)
            {
                strike.Update(strike.whoAmI);
                check(strike.active && strike.ModProjectile.CanDamage() == true,
                    "native purchased Foundation lightning is active before reaching the solid floor");
                int frame = 1;
                for (; frame < TribulationLightningProjectile.Lifetime && strike.active; frame++)
                    strike.Update(strike.whoAmI);
                float bottom = strike.position.Y + strike.height;
                check(!strike.active && frame < TribulationLightningProjectile.Lifetime
                    && bottom >= floor * 16f - 18f && bottom < (floor + 1) * 16f,
                    $"native purchased Foundation lightning collides before natural expiry: frame={frame}; bottom={bottom}; floor={floor * 16}");
                return;
            }
            float initialX = strike.Center.X;
            bool descendsForFullLifetime = true;
            for (int frame = 1; frame < TribulationLightningProjectile.Lifetime; frame++)
            {
                float previousY = strike.Center.Y;
                strike.Update(strike.whoAmI);
                descendsForFullLifetime &= strike.active && strike.Center.X == initialX && strike.Center.Y > previousY
                    && strike.velocity.Y is >= 8f and <= 18f
                    && strike.timeLeft == TribulationLightningProjectile.Lifetime - frame
                    && strike.ModProjectile.CanDamage() == true;
            }
            check(descendsForFullLifetime, "native purchased Foundation lightning descends straight with bounded speed throughout active flight");
            if (floorTile == TileID.Platforms)
                check(strike.active && strike.position.Y > (floor + 1) * 16f,
                    "native purchased Foundation lightning passes entirely through a wooden platform without losing its active flight");
            strike.Update(strike.whoAmI);
            check(!strike.active, "native purchased Foundation lightning expires naturally after 120 updates in open terrain");
        }
        finally
        {
            actor.Center = originalCenter;
            for (int x = 0; x < corridorWidth; x++)
            for (int y = 0; y < rows; y++)
                terrain[x, y].Restore(Main.tile[left + x, top + y]);
        }
    }

    private static void AuditPurchasedTrialStrikeTargets(Action<bool, string> check, Player owner, Projectile strike)
    {
        var originalOwner = (owner.Center, owner.velocity, owner.statLife, owner.statLifeMax2, owner.immune, owner.immuneTime);
        var engine = (Main.netMode, Main.myPlayer, Main.combatText, strike.owner, strike.penetrate);
        Player previousSpectator = Main.player[1];
        int[] cooldowns = (int[])owner.hurtCooldowns.Clone();
        int[] buffs = (int[])owner.buffType.Clone(), buffTimes = (int[])owner.buffTime.Clone();
        int disorder = ModContent.BuffType<Content.Buffs.SpiritualPressureDisorderBuff>();
        var origin = strike.Center.ToTileCoordinates();
        var terrain = new AuditTileSnapshot[8, 3];
        for (int x = 0; x < terrain.GetLength(0); x++)
        for (int y = 0; y < terrain.GetLength(1); y++)
            terrain[x, y] = AuditTileSnapshot.Capture(Main.tile[origin.X - 2 + x, origin.Y - 1 + y]);
        try
        {
            for (int x = 0; x < terrain.GetLength(0); x++)
            for (int y = 0; y < terrain.GetLength(1); y++)
                Main.tile[origin.X - 2 + x, origin.Y - 1 + y].ClearEverything();

            owner.Center = strike.Center;
            var spectator = new Player { whoAmI = 1, active = true, statLife = 100, statLifeMax2 = 100, Center = strike.Center };
            check(strike.Hitbox.Intersects(owner.Hitbox) && strike.ModProjectile.CanHitPlayer(owner)
                && strike.Hitbox.Intersects(spectator.Hitbox) && !strike.ModProjectile.CanHitPlayer(spectator),
                "native purchased Foundation strike allows its owner and protects a spectator at the same position");
            Main.player[1] = spectator;
            Main.netMode = NetmodeID.SinglePlayer;
            Main.combatText = Enumerable.Range(0, 100).Select(_ => new CombatText { active = true }).ToArray();
            strike.penetrate = -1;
            Main.myPlayer = strike.owner = spectator.whoAmI;
            strike.Damage();
            check(spectator.statLife == 100 && !spectator.HasBuff(disorder),
                "native purchased Foundation strike applies no damage or disorder to the overlapping spectator");
            Main.myPlayer = strike.owner = owner.whoAmI;
            owner.statLife = owner.statLifeMax2 = 1000;
            owner.immune = false;
            owner.immuneTime = 0;
            Array.Clear(owner.hurtCooldowns);
            owner.Center += new Microsoft.Xna.Framework.Vector2(64, 0);
            check(!strike.Hitbox.Intersects(owner.Hitbox) && strike.ModProjectile.CanHitPlayer(owner),
                "native sideways movement leaves the purchased Foundation strike hitbox in clear terrain");
            strike.Damage();
            check(owner.statLife == 1000 && !owner.HasBuff(disorder),
                "native purchased Foundation strike does no damage after the owner steps outside the hitbox");
            for (int y = -1; y <= 1; y++)
            {
                Tile wall = Main.tile[origin.X + 2, origin.Y + y];
                wall.HasTile = true;
                wall.TileType = TileID.Stone;
            }
            check(!strike.ModProjectile.CanHitPlayer(owner),
                "native solid terrain blocks the purchased Foundation strike's player hit gate");
            owner.Center = strike.Center;
            strike.Damage();
            check(owner.statLife is > 0 and < 1000 && owner.HasBuff(disorder),
                "native purchased Foundation strike damages and debuffs the overlapping owner in clear line of sight");
        }
        finally
        {
            (owner.Center, owner.velocity, owner.statLife, owner.statLifeMax2, owner.immune, owner.immuneTime) = originalOwner;
            (Main.netMode, Main.myPlayer, Main.combatText, strike.owner, strike.penetrate) = engine;
            Main.player[1] = previousSpectator;
            cooldowns.CopyTo(owner.hurtCooldowns, 0);
            buffs.CopyTo(owner.buffType, 0);
            buffTimes.CopyTo(owner.buffTime, 0);
            for (int x = 0; x < terrain.GetLength(0); x++)
            for (int y = 0; y < terrain.GetLength(1); y++)
                terrain[x, y].Restore(Main.tile[origin.X - 2 + x, origin.Y - 1 + y]);
        }
    }

    private static void AuditFishingSales(Action<bool, string> check)
    {
        int npcSlot = Array.FindIndex(Main.npc, npc => npc is { active: false });
        check(npcSlot >= 0, "native fishing economy has an unused seller slot");
        var previousNpc = Main.npc[npcSlot];
        var previousPlayer = Main.player[0];
        var shops = Main.instance.shop;
        var sellback = Main.shopSellbackHelper;
        var mouse = Main.mouseItem;
        var shopState = (Main.npcShop, Main.oldNPCShop, Main.stackSplit, Main.npcChatText, Main.playerInventory,
            Main.mouseLeft, Main.mouseLeftRelease);
        var network = (Main.netMode, Main.myPlayer);
        var recipes = (int[])Main.availableRecipe.Clone();
        var recipeState = (Main.numAvailableRecipes, Main.focusRecipe);
        var existing = Main.item.Where(item => item.active).ToHashSet();
        var progress = (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord, Main.rand);
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Main.myPlayer = 0;
            Main.instance.shop = shops == null ? new Chest[100] : (Chest[])shops.Clone();
            Main.hardMode = NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
            var npc = new NPC { whoAmI = npcSlot };
            npc.SetDefaults(ModContent.NPCType<HerbSectApprentice>());
            npc.active = true;
            Main.npc[npcSlot] = npc;
            var shop = NPCShopDatabase.AllShops.OfType<NPCShop>().Single(s => s.FullName == "XianXia/HerbSectApprentice/Shop");
            foreach (var (_, crate) in CultivationFishingRules.CrateSites())
            foreach (var (profile, adjustment, discount) in new[] { ("neutral", 1.0, false), ("happy", 0.75, false), ("discount", 0.75, true), ("unhappy", 1.5, false) })
            {
                var actor = new Player { whoAmI = 0, active = true, statLife = 100, Center = npc.Center };
                Main.player[0] = actor;
                actor.SetTalkNPC(npcSlot, false);
                Main.SetNPCShopIndex(1);
                Main.mouseItem = new Item();
                Main.shopSellbackHelper = new ItemShopSellbackHelper();
                actor.currentShoppingSettings = new ShoppingSettings { PriceAdjustment = adjustment };
                actor.discountEquipped = actor.discountAvailable = discount;
                var rows = new List<Item>();
                shop.FillShop(rows, npc);
                var chest = new Chest();
                rows.CopyTo(chest.item, 0);
                NPCLoader.ModifyActiveShop(npc, "Shop", chest.item);
                Main.instance.shop[1] = chest;
                long Unit(Item item)
                {
                    actor.GetItemExpectedPrice(item, out long value, out _);
                    return value <= 0 ? 0 : Math.Max(1, value / 5);
                }
                long Sell(Item stack)
                {
                    long before = CountAuditCoins(actor), quote = Unit(stack) * stack.stack;
                    actor.inventory[0] = stack;
                    ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, 0);
                    long paid = CountAuditCoins(actor) - before;
                    check(actor.inventory[0].IsAir && paid == quote,
                        $"native fishing sale matches stack quote {crate.Name}/{profile}: {paid}/{quote}");
                    ItemSlot.SellOrTrash(actor.inventory, ItemSlot.Context.InventoryItem, 0);
                    check(CountAuditCoins(actor) == before + paid, "native fishing repeat sale cannot pay twice");
                    return paid;
                }
                Main.rand = new Terraria.Utilities.UnifiedRandom(1987 + crate.Type);
                long sealedPrice = Sell(new Item(crate.Type));
                actor.OpenFishingCrate(crate.Type);
                var drops = Main.item.Where(i => i.active && !existing.Contains(i)).ToArray();
                int stone = ModContent.ItemType<LowGradeSpiritStone>();
                var stones = drops.Single(i => i.type == stone);
                var materials = drops.Single(i => i.type == crate.BiomeMaterialType);
                long low = 4 * Unit(stones) + 2 * Unit(materials);
                long high = 8 * Unit(stones) + 4 * Unit(materials);
                bool starter = crate is global::XianXia.Content.Items.Fishing.SpiritVeinFishingCrate;
                check(sealedPrice < low && (profile != "neutral" || sealedPrice == (starter ? 80 : 400)),
                    $"native sealed crate sells below minimum contents {crate.Name}/{profile}: {sealedPrice} < {low}");
                long opened = Sell(stones.Clone()) + Sell(materials.Clone());
                check(drops.Length == 2 && sealedPrice > 0 && low <= opened && opened <= high,
                    $"native fishing economy {crate.Name} {profile} sealed={sealedPrice} opened={opened} range={low}-{high}");
                foreach (var drop in drops) drop.active = false;
            }
        }
        finally
        {
            (Main.hardMode, NPC.downedPlantBoss, NPC.downedGolemBoss, NPC.downedMoonlord, Main.rand) = progress;
            foreach (var drop in Main.item.Where(i => i.active && !existing.Contains(i))) drop.active = false;
            Main.npc[npcSlot] = previousNpc;
            Main.player[0] = previousPlayer;
            Main.instance.shop = shops;
            Main.shopSellbackHelper = sellback;
            Main.mouseItem = mouse;
            Main.SetNPCShopIndex(shopState.npcShop);
            (Main.oldNPCShop, Main.stackSplit, Main.npcChatText, Main.playerInventory,
                Main.mouseLeft, Main.mouseLeftRelease) = (shopState.oldNPCShop, shopState.stackSplit,
                    shopState.npcChatText, shopState.playerInventory, shopState.mouseLeft, shopState.mouseLeftRelease);
            (Main.netMode, Main.myPlayer) = network;
            recipes.CopyTo(Main.availableRecipe, 0);
            (Main.numAvailableRecipes, Main.focusRecipe) = recipeState;
        }
        check(ReferenceEquals(Main.npc[npcSlot], previousNpc) && ReferenceEquals(Main.player[0], previousPlayer)
            && ReferenceEquals(Main.instance.shop, shops) && ReferenceEquals(Main.shopSellbackHelper, sellback)
            && ReferenceEquals(Main.mouseItem, mouse) && Main.npcShop == shopState.npcShop
            && Main.availableRecipe.SequenceEqual(recipes)
            && Main.item.Where(item => item.active).ToHashSet().SetEquals(existing),
            "native fishing economy restores seller buyer inventory and shop context");
    }

    private static void AuditTownBiomePurchases(Action<bool, string> check, int npcSlot, Func<Player, long> coins,
        HashSet<Item> existingDrops)
    {
        int product = ModContent.ItemType<LowGradeSpiritStone>();
        foreach (var template in ModContent.GetInstance<HerbSectApprentice>().Mod.GetContent<CultivationTownNPC>())
        {
            foreach (var (biome, affection) in AuditShoppingPreferences(template))
            {
                var seller = new NPC { whoAmI = npcSlot };
                seller.SetDefaults(template.Type);
                seller.active = true;
                Main.npc[npcSlot] = seller;
                var buyer = new Player { whoAmI = 0, active = true, statLife = 100 };
                Main.player[0] = buyer;
                buyer.SetTalkNPC(npcSlot, false);
                Main.SetNPCShopIndex(1);

                string shopName = null;
                seller.ModNPC.OnChatButtonClicked(true, ref shopName);
                NPCShop shop = NPCShopDatabase.AllShops.OfType<NPCShop>()
                    .Single(candidate => candidate.FullName == $"XianXia/{template.Name}/{shopName}");
                var rows = new List<Item>();
                shop.FillShop(rows, seller);
                var chest = new Chest();
                rows.CopyTo(chest.item, 0);
                NPCLoader.ModifyActiveShop(seller, shopName, chest.item);
                Main.instance.shop[1] = chest;
                int slot = Array.FindIndex(chest.item, item => item?.type == product);
                check(slot >= 0, $"native biome purchase finds registered spirit stone stock for {template.Name}");
                SetAuditShoppingBiome(buyer, seller, new SnowBiome());
                buyer.GetItemExpectedPrice(chest.item[slot], out _, out long neutralPrice);
                SetAuditShoppingBiome(buyer, seller, biome);
                buyer.GetItemExpectedPrice(chest.item[slot], out _, out long price);
                string scenario = $"{template.Name}/{biome.GetType().Name}/{price}";
                bool followsWorldPricing = Main.remixWorld ? price == neutralPrice
                    : affection == AffectionLevel.Dislike ? price > neutralPrice : price < neutralPrice;
                check(price > 1 && price < 10_000_000 && followsWorldPricing,
                    $"native biome purchase uses the {(Main.remixWorld ? "Remix neutral" : "happiness-adjusted")} quote: {scenario} vs {neutralPrice}");
                Main.shopSellbackHelper = new ItemShopSellbackHelper();
                int stock = chest.item[slot].stack;

                void ClickWithBalance(long balance)
                {
                    SetAuditCoinWallet(buyer, balance);
                    Main.mouseItem = new Item();
                    Main.mouseLeft = Main.mouseLeftRelease = true;
                    Main.stackSplit = 0;
                    ItemSlot.LeftClick(chest.item, ItemSlot.Context.ShopItem, slot);
                }

                ClickWithBalance(price - 1);
                check(Main.mouseItem.IsAir && coins(buyer) == price - 1,
                    $"native biome purchase refuses a wallet one copper short: {scenario}");
                ClickWithBalance(price);
                check(Main.mouseItem.type == product && Main.mouseItem.stack == 1 && coins(buyer) == 0,
                    $"native biome purchase deducts the quoted amount and delivers one spirit stone: {scenario}");
                ItemSlot.LeftClick(chest.item, ItemSlot.Context.ShopItem, slot);
                check(Main.mouseItem.type == product && Main.mouseItem.stack == 1 && coins(buyer) == 0
                    && chest.item[slot].type == product && chest.item[slot].stack == stock
                    && Main.item.Where(item => item.active).ToHashSet().SetEquals(existingDrops),
                    $"native biome purchase repeat creates no extra stone, charge, stock change or drop: {scenario}");
            }
        }
    }

    private static long CountAuditCoins(Player actor) => actor.inventory.Concat(actor.bank.item).Concat(actor.bank2.item).Concat(actor.bank3.item).Concat(actor.bank4.item).Sum(i=>i.type switch { ItemID.CopperCoin=>(long)i.stack,ItemID.SilverCoin=>100L*i.stack,ItemID.GoldCoin=>10000L*i.stack,ItemID.PlatinumCoin=>1000000L*i.stack,_=>0L });

    private static void SetAuditCoinWallet(Player player, long value)
    {
        int[] denominations = [ItemID.CopperCoin, ItemID.SilverCoin, ItemID.GoldCoin, ItemID.PlatinumCoin];
        for (int unit = 0; unit < denominations.Length; unit++)
        {
            int amount = (int)(unit == denominations.Length - 1 ? value : value % 100);
            player.inventory[50 + unit] = amount > 0 ? new Item(denominations[unit], amount) : new Item();
            value /= 100;
        }
    }

    private static void AuditPurchasedFoundationEligibility(Action<bool, string> check, Player actor, Item pill)
    {
        string boss = CultivationRules.GetRequiredBoss(CultivationStage.Foundation);
        bool wasDefeated = DownedBossSystem.DownedBosses.Remove(boss);
        int local = Main.myPlayer;
        try
        {
            Main.myPlayer = Main.maxPlayers;
            check(!CombinedHooks.CanUseItem(actor, pill) && pill.stack == 1
                && !pill.GetGlobalItem<PillQualitySystem>().Crafted,
                "native purchased foundation pill remains intact and unusable before its prerequisite boss");
            DownedBossSystem.DownedBosses.Add(boss);
            check(CombinedHooks.CanUseItem(actor, pill) && pill.stack == 1,
                "native the same purchased foundation pill becomes usable after the prerequisite boss");
        }
        finally
        {
            if (!wasDefeated) DownedBossSystem.DownedBosses.Remove(boss);
            else DownedBossSystem.DownedBosses.Add(boss);
            Main.myPlayer = local;
        }
    }

    private static void AuditTownNameTransport(Action<bool, string> check, int slot)
    {
        const int NpcNameMessage = 56; // Vanilla NPC name packet has no public MessageID constant in this engine build.
        var before = (Main.netMode, Main.myPlayer, Main.npc[slot], Netplay.Clients[0], Netplay.Connection,
            NetMessage.buffer[0].broadcast, Language.ActiveCulture);
        var output = new AuditOutputSocket(true);
        var english = GameCulture.FromCultureName(GameCulture.CultureName.English);
        var chinese = GameCulture.FromCultureName(GameCulture.CultureName.Chinese);
        try
        {
            Netplay.Clients[0] = new RemoteClient { Id = 0, State = 10, IsActive = true, Socket = output };
            NetMessage.buffer[0].broadcast = true;
            foreach (int type in new[] { ModContent.NPCType<HerbSectApprentice>(), ModContent.NPCType<WanderingArtificer>(),
                ModContent.NPCType<TribulationObserver>(), ModContent.NPCType<ArchiveScrollSpirit>(), ModContent.NPCType<FallenHeavenMessenger>() })
            foreach (var (authorityCulture, receiverCulture) in new[] { (english, chinese), (chinese, english) })
            {
                Main.netMode = NetmodeID.Server;
                Main.myPlayer = Main.maxPlayers;
                LanguageManager.Instance.SetLanguage(authorityCulture);
                var authority = new NPC { whoAmI = slot };
                authority.SetDefaults(type);
                authority.active = true;
                Main.npc[slot] = authority;
                string chosen = authority.ModNPC.SetNPCNameList()[0];
                authority.GivenName = chosen;
                output.Sent.Clear();
                NetMessage.SendData(NpcNameMessage, remoteClient: 0, number: slot);
                byte[] packet = output.Sent.Single(bytes => bytes.Length > 2 && bytes[2] == NpcNameMessage);

                Main.netMode = NetmodeID.MultiplayerClient;
                Main.myPlayer = 0;
                Netplay.Connection = new RemoteServer { Socket = new AuditOutputSocket(true) };
                LanguageManager.Instance.SetLanguage(receiverCulture);
                var replica = new NPC { whoAmI = slot };
                replica.SetDefaults(type);
                replica.active = true;
                Main.npc[slot] = replica;
                check(!replica.ModNPC.SetNPCNameList().Contains(chosen),
                    "native town name receiver has a candidate list in a different language");
                byte[] payload = packet[2..];
                using var reader = new BinaryReader(new MemoryStream(payload));
                var buffer = new MessageBuffer { whoAmI = 256, readBuffer = payload, reader = reader };
                buffer.GetData(0, payload.Length, out int kind);
                check(kind == NpcNameMessage && replica.GivenOrTypeName == chosen,
                    "native NPC name packet preserves the name chosen by the differently localized server");
            }
        }
        finally
        {
            (Main.netMode, Main.myPlayer, Main.npc[slot], Netplay.Clients[0], Netplay.Connection,
                NetMessage.buffer[0].broadcast, _) = before;
            LanguageManager.Instance.SetLanguage(before.ActiveCulture);
        }
    }

    private static void AuditTownServiceChat(ModNPC npc, Action<bool, string> check)
    {
        var previousCulture = Language.ActiveCulture;
        string previousName = npc.NPC.GivenName;
        var previousRandom = Main.rand;
        const BindingFlags nameLookup = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        var nameRoll = typeof(NPC).GetMethod("getNewNPCName", nameLookup, null, new[] { typeof(int) }, null)
            ?? typeof(NPC).GetMethod("getNewNPCName", nameLookup, null, Type.EmptyTypes, null);
        check(nameRoll?.ReturnType == typeof(string), "native town name selection entry point is available");
        try
        {
            // A resident's given name comes from its stored NPC data, not the current candidate list.
            npc.NPC.GivenName = "Existing Resident";
            Main.rand = new Terraria.Utilities.UnifiedRandom(321);
            foreach (var language in new[] { GameCulture.CultureName.English, GameCulture.CultureName.Chinese })
            {
                var culture = GameCulture.FromCultureName(language);
                LanguageManager.Instance.SetLanguage(culture);
                var spawnNames = npc.SetNPCNameList();
                check(spawnNames.Count == 3 && spawnNames.Distinct().Count() == 3 && spawnNames.All(name =>
                        name.Length >= 2 && (language == GameCulture.CultureName.Chinese
                            ? name.All(character => character is >= '\u4E00' and <= '\u9FFF')
                            : name.All(char.IsAsciiLetter))),
                    $"native town NPC offers three localized spawn names: {npc.Name}/{language}");
                object[] rollArguments = nameRoll.GetParameters().Length == 0 ? null : new object[] { npc.Type };
                var rolled = Enumerable.Range(0, 48).Select(_ =>
                    (string)nameRoll.Invoke(nameRoll.IsStatic ? null : npc.NPC, rollArguments)).ToHashSet();
                check(rolled.SetEquals(spawnNames), $"native town name selection uses every localized candidate: {npc.Name}/{language}");
                check(npc.NPC.GivenOrTypeName == "Existing Resident",
                    $"native town resident keeps its existing given name after changing language: {npc.Name}/{language}");
                string shopButton = "", commissionButton = "";
                npc.SetChatButtons(ref shopButton, ref commissionButton);
                string serviceKey = $"Mods.XianXia.TownGuidance.Services.{npc.Name}";
                string service = Language.GetTextValue(serviceKey);
                check(Language.ActiveCulture == culture && !string.IsNullOrWhiteSpace(service) && service != serviceKey
                    && npc.GetChat().Contains(service, StringComparison.Ordinal),
                    $"native town chat includes its localized service description: {npc.Name}/{language}");
                check(!string.IsNullOrWhiteSpace(shopButton) && !string.IsNullOrWhiteSpace(commissionButton)
                    && shopButton != commissionButton && commissionButton != "Mods.XianXia.NPCs.Commission.Button",
                    $"native town chat offers distinct shop and commission buttons: {npc.Name}/{language}");
                if (npc is Content.NPCs.Town.HerbSectApprentice)
                {
                    string useHint = language == GameCulture.CultureName.Chinese
                        ? "击败劫云化身后才可使用筑基丹"
                        : "Defeat the Tribulation Cloud Avatar before using a Foundation Pill";
                    check(service.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.GreenwoodRoot>()))
                        && service.Contains(Lang.GetItemNameValue(ModContent.ItemType<Content.Items.Materials.QiCondensingPill>()))
                        && service.Contains(useHint, StringComparison.Ordinal),
                        $"native apprentice service chat names the starter pill and explains the Foundation Pill use requirement: {language}");
                }
            }
        }
        finally
        {
            npc.NPC.GivenName = previousName;
            Main.rand = previousRandom;
            LanguageManager.Instance.SetLanguage(previousCulture);
        }
    }
}
