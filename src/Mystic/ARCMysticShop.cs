namespace Arcana
{
    using global::Sims3.Gameplay.ActorSystems;
    using global::System;
    using global::System.Collections;
    using global::System.Collections.Generic;
    using global::System.Reflection;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.Core;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Interfaces;
    using global::Sims3.Gameplay.Objects;
    using global::Sims3.Gameplay.Objects.Alchemy;
    using global::Sims3.Gameplay.Objects.FoodObjects;
    using global::Sims3.Gameplay.Objects.Insect;
    using global::Sims3.Gameplay.Rewards;
    using global::Sims3.Gameplay.Services;
    using global::Sims3.Gameplay.Socializing;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.SimIFace.BuildBuy;
    using global::Sims3.UI;

    #region Shopping window and transactions

    // The native shopping model under her name, with nothing to sell back.
    public sealed class MysticShoppingModel : ShoppingModel, IShoppingModel
    {
        internal readonly Sim Buyer, Seller;
        internal bool Entered;

        internal MysticShoppingModel(Sim buyer, Sim seller)
        {
            Buyer = buyer;
            Seller = seller;
        }

        string IShoppingModel.StoreName { get { return JournalText.Get("Arcana.Mystic.Shop.Title"); } }
        bool IShoppingModel.HideSellTab { get { return true; } }

        internal ObjectGuid Create(object data, ref Simulator.ObjectInitParameters parameters, Quality quality)
        {
            MysticWare ware = data as MysticWare;
            if (ware == null || ware.Stock <= 0) return ObjectGuid.InvalidObjectGuid;
            GameObject made = null;
            JournalBootstrap.TryRun(delegate { made = MysticStock.Make(ware, Buyer); });
            if (made is Sims3.Gameplay.Core.FailureObject)
            {
                made.Destroy();
                made = null;
            }
            if (made == null) return ObjectGuid.InvalidObjectGuid;
            ware.Stock--;
            return made.ObjectId;
        }

        // The game delivers right after this, before its checkout task yields, so the check runs once delivery has been tried.
        internal static void Deliver(object data, IGameObject item)
        {
            MysticWare ware = data as MysticWare;
            GameObject made = item as GameObject;
            if (ware != null) JournalBootstrap.RunLater(delegate { MysticStock.Settle(ware, made); });
        }
    }

    internal static class MysticShop
    {
        private static readonly FieldInfo Model = typeof(Sims3.Gameplay.UI.Responder).GetField("mShoppingModel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static ShoppingModel native;
        private static IGameObject previousStore;
        private static MysticShoppingModel open;

        internal static bool IsServing(Sim seller) { return open != null && open.Seller == seller; }

        internal static bool Open(Sim customer, Sim seller)
        {
            Sims3.Gameplay.UI.Responder responder = Sims3.UI.Responder.Instance as Sims3.Gameplay.UI.Responder;
            if (responder == null || Model == null || customer.Inventory == null || open != null) return false;
            MysticShoppingModel session = new MysticShoppingModel(customer, seller);
            List<StoreItem> items = Items(session);
            if (items.Count == 0) return false;
            native = responder.ShoppingModel as ShoppingModel;
            previousStore = ShoppingModel.CurrentStore;
            open = session;
            InWorldState.InWorldSubStateChanging += OnSubStateChanging;
            try
            {
                Model.SetValue(responder, session);
                ShoppingModel.CurrentStore = null;
                Dictionary<string, List<StoreItem>> shelves = new Dictionary<string, List<StoreItem>>();
                shelves.Add("All", items);
                ShoppingRabbitHole.StartShopping(customer, shelves, 0f, 0f, 0, null, customer.Inventory, new List<string>(), OnFinished, NothingToSell, true);
            }
            finally
            {
                if (!session.Entered) Close();
            }
            return session.Entered;
        }

        // Every way out of the window passes here, including the ones that never report back.
        private static void OnSubStateChanging(InWorldState.SubState previous, InWorldState.SubState next)
        {
            if (open != null && next == InWorldState.SubState.ShoppingMode && !open.Entered) open.Entered = true;
            else Close();
        }

        private static List<ISellableUIItem> NothingToSell(Sim customer) { return new List<ISellableUIItem>(); }

        private static void OnFinished(Sim customer, bool boughtForHome)
        {
            Close();
            if (boughtForHome) TellAboutFamilyInventory(customer);
        }

        internal static void TellAboutFamilyInventory(Sim customer)
        {
            customer.ShowTNSIfSelectable(JournalText.Get("Arcana.Mystic.Shop.FamilyInventory"), StyledNotification.NotificationStyle.kGameMessagePositive);
        }

        internal static void Close()
        {
            InWorldState.InWorldSubStateChanging -= OnSubStateChanging;
            Sims3.Gameplay.UI.Responder responder = Sims3.UI.Responder.Instance as Sims3.Gameplay.UI.Responder;
            if (open != null && responder != null && Model != null && Model.GetValue(responder) == open)
            {
                Model.SetValue(responder, native);
                if (ShoppingModel.CurrentStore == null && open.BuyingItems != BuyResult.Pending) ShoppingModel.CurrentStore = previousStore;
            }
            previousStore = null;
            open = null;
            native = null;
        }

        private static List<StoreItem> Items(MysticShoppingModel session)
        {
            List<StoreItem> items = new List<StoreItem>();
            int number = 0;
            foreach (MysticWare ware in MysticStock.Wares)
            {
                number++;
                string name = ware.Stock > 0 ? MysticStock.Name(ware) : null;
                if (string.IsNullOrEmpty(name)) continue;
                string id = "ArcanaMysticWare" + number, details = MysticStock.Describe(ware);
                LimitedQuantityStoreItem item = details == null
                    ? new LimitedQuantityStoreItem(name, ware.Price, ware, MysticStock.Picture(ware), id, session.Create, MysticShoppingModel.Deliver, null, ware.Stock)
                    : new LimitedQuantityStoreItemWithTooltip(name, ware.Price, ware, MysticStock.Picture(ware), id, session.Create, MysticShoppingModel.Deliver, null, ware.Stock,
                        delegate(Vector2 mouse, WindowBase parent, ref Vector2 position) { return new SimpleTextTooltip(details); });
                item.SetPurchasedPrice = false;
                item.PlaceInFamilyInventory = ware.Kind == MysticWareKind.Enchanted && !MysticStock.Portable(ware.Key);
                items.Add(item);
            }
            return items;
        }
    }

    [Persistable]
    public sealed class PurchaseMagicalGoods : SocialInteraction
    {
        public static readonly InteractionDefinition Singleton = new Definition();

        internal static bool Trading(Sim mystic)
        {
            MysticSituation visit = ServiceSituation.FindServiceSituationInvolving(mystic) as MysticSituation;
            return visit != null && visit.CanTrade;
        }

        protected override bool Run()
        {
            if (!Trading(Target) || !SafeToSync()) return false;
            if (!BeginSocialInteraction(new SocialInteractionB.Definition(null, JournalText.Get("Arcana.Mystic.Shop.Selling"), false), true, false)) return false;
            StandardEntry();
            BeginCommodityUpdates();
            EnterStateMachine("social_askFor", "Enter", "x", "y");
            AnimateJoinSims("AskFor");
            AnimateJoinSims("Neutral");
            bool opened = Trading(Target) && !Actor.HasExitReason(ExitReason.Default) && MysticShop.Open(Actor, Target);
            FinishLinkedInteraction(true);
            WaitForSyncComplete();
            EndCommodityUpdates(opened);
            StandardExit();
            return opened;
        }

        [Persistable, DoesntRequireTuning]
        public sealed class Definition : InteractionDefinition<Sim, Sim, PurchaseMagicalGoods>
        {
            protected override string GetInteractionName(Sim actor, Sim target, InteractionObjectPair pair) { return JournalText.Get("Arcana.Mystic.Shop.Interaction"); }

            public override string[] GetPath(bool female) { return MysticMenu.Path; }

            protected override bool Test(Sim actor, Sim target, bool autonomous, ref GreyedOutTooltipCallback tooltip)
            {
                if (autonomous || actor == target || !actor.IsSelectable || !actor.IsHuman || !actor.SimDescription.TeenOrAbove || !Trading(target)) return false;
                if (MysticStock.AnythingLeft) return true;
                tooltip = delegate { return JournalText.Get("Arcana.Mystic.Shop.SoldOut"); };
                return false;
            }
        }
    }

    #endregion

    #region Stock and item creation

    internal enum MysticWareKind { LovePotion, FairyDust, Ingredient, Gem, Enchanted, TarotDeck }

    [Persistable]
    internal sealed class MysticWare
    {
        internal MysticWareKind Kind;
        internal string Key;
        internal string Detail;
        internal int Emotion;
        internal int Price;
        internal int Stock;
    }

    internal static class MysticStock
    {
        private static readonly KeyValuePair<string, ProductVersion>[] Vessels =
        {
            new KeyValuePair<string, ProductVersion>("TeddyBear", ProductVersion.BaseGame),
            new KeyValuePair<string, ProductVersion>("teddyBearAntiqueWizard", ProductVersion.EP7),
            new KeyValuePair<string, ProductVersion>("teddyBearAntiqueVampire", ProductVersion.EP7),
            new KeyValuePair<string, ProductVersion>("teddyBearAntiqueGenie", ProductVersion.EP7),
            new KeyValuePair<string, ProductVersion>("teddyBearAntiqueMummy", ProductVersion.EP7),
            new KeyValuePair<string, ProductVersion>("sculptureTableAntiqueBustFemale", ProductVersion.EP7),
            new KeyValuePair<string, ProductVersion>("sculptureJarOddityBunny", ProductVersion.EP7)
        };
        private static readonly string[] Cuts = { "Emerald", "Oval", "Pear", "Plumbbob", "Marquis", "Crystalball", "Brilliant", "Heart", "Star" };

        internal const int HighestTier = 1;

        // Only the bears can be dragged in Live Mode, so the ornaments belong in the family inventory.
        internal static bool Portable(string vessel) { return vessel.StartsWith("teddyBear", StringComparison.OrdinalIgnoreCase); }

        internal static List<MysticWare> Wares
        {
            get
            {
                MysticRecord record = MysticRegistry.Record;
                if (record.Wares == null || SimClock.CurrentTicks >= record.RefreshAt)
                {
                    record.Wares = Draw();
                    record.RefreshAt = SimClock.CurrentTicks + SimClock.ConvertToTicks(Math.Max(1f, MysticTuning.kStockRefreshHours), TimeUnit.Hours);
                }
                return record.Wares;
            }
        }

        internal static bool AnythingLeft
        {
            get
            {
                foreach (MysticWare ware in Wares) if (ware.Stock > 0) return true;
                return false;
            }
        }

        private static List<MysticWare> Draw()
        {
            List<MysticWare> wares = new List<MysticWare>();
            if (LovePotion.Recipe != null && RandomUtil.RandomChance(MysticTuning.kLovePotionChance))
                Add(wares, MysticWareKind.LovePotion, LovePotion.Key, null, MysticTuning.kLovePotionPrice, MysticTuning.kLovePotionStock);
            if (RandomUtil.RandomChance(MysticTuning.kFairyDustChance))
                Add(wares, MysticWareKind.FairyDust, FairyDustSupply.NativeName, null, MysticTuning.kFairyDustPrice, MysticTuning.kFairyDustStock);
            if (RandomUtil.RandomChance(MysticTuning.kTarotDeckChance))
                Add(wares, MysticWareKind.TarotDeck, "TarotDeck", null, MysticTuning.kTarotDeckPrice, MysticTuning.kTarotDeckStock);
            DrawIngredients(wares);
            DrawGems(wares);
            DrawEnchanted(wares);
            return wares;
        }

        private static MysticWare Add(List<MysticWare> wares, MysticWareKind kind, string key, string detail, float price, float[] stock)
        {
            MysticWare ware = new MysticWare { Kind = kind, Key = key, Detail = detail, Price = Math.Max(1, (int)Math.Ceiling(price)), Stock = MysticTuning.Amount(stock) };
            wares.Add(ware);
            return ware;
        }

        private static void DrawIngredients(List<MysticWare> wares)
        {
            List<IngredientRule> pool = new List<IngredientRule>();
            foreach (IngredientRule rule in IngredientCatalog.All)
            {
                int value = MysticIngredients.Value(rule);
                if (value > 0 && value <= MysticTuning.kMostNativeValue) pool.Add(rule);
            }
            for (int i = 0; i < MysticTuning.kIngredientChoices && pool.Count > 0; i++)
            {
                IngredientRule rule = Take(pool);
                Add(wares, MysticWareKind.Ingredient, rule.Id, null, MysticIngredients.Value(rule) * MysticTuning.kIngredientMarkup, MysticTuning.kIngredientStock);
            }
        }

        private static void DrawGems(List<MysticWare> wares)
        {
            List<RockGemMetal> pool = new List<RockGemMetal>();
            foreach (KeyValuePair<RockGemMetal, RockGemMetalData> entry in RockGemMetalBase.sData)
                if (entry.Value is GemData && Worth(entry.Value) > 0 && Worth(entry.Value) <= MysticTuning.kMostNativeValue) pool.Add(entry.Key);
            for (int i = 0; i < MysticTuning.kGemChoices && pool.Count > 0; i++)
            {
                RockGemMetal gem = Take(pool);
                string cut = Cuts[RandomUtil.GetInt(0, Cuts.Length - 1)];
                RockGemMetalBase.CutData data = RockGemMetalBase.GetGemCutData(cut);
                Add(wares, MysticWareKind.Gem, gem.ToString(), cut, Worth(RockGemMetalBase.sData[gem]) * (data == null ? 1f : Math.Max(1f, data.Multiplier)) * MysticTuning.kGemMarkup,
                    MysticTuning.kGemStock);
            }
        }

        internal static int Worth(RockGemMetalData data) { return (data.MinPrice + data.MaxPrice) / 2; }

        private static void DrawEnchanted(List<MysticWare> wares)
        {
            List<EnchantmentRecipe> recipes = new List<EnchantmentRecipe>();
            foreach (EnchantmentRecipe recipe in EnchantmentCatalog.Recipes)
                if (recipe.Tier <= HighestTier && !recipe.NeedsRepairable && EnchantmentCatalog.Offered(recipe)) recipes.Add(recipe);
            for (int i = 0; i < MysticTuning.kEnchantedChoices && recipes.Count > 0; i++)
            {
                EnchantmentRecipe recipe = Take(recipes);
                List<KeyValuePair<string, ProductVersion>> fitting = new List<KeyValuePair<string, ProductVersion>>();
                foreach (KeyValuePair<string, ProductVersion> vessel in Vessels)
                    if (Product(vessel) != null && (recipe.Household || Portable(vessel.Key))) fitting.Add(vessel);
                if (fitting.Count == 0) continue;
                KeyValuePair<string, ProductVersion> chosen = Take(fitting);
                MysticWare ware = Add(wares, MysticWareKind.Enchanted, chosen.Key, recipe.Id,
                    Product(chosen).Price + MysticTuning.EnchantmentPrice(recipe.Tier), MysticTuning.kEnchantedStock);
                ware.Emotion = recipe.IsInfusion && RandomUtil.CoinFlip() ? -1 : 1;
            }
        }

        private static T Take<T>(List<T> pool)
        {
            int index = RandomUtil.GetInt(0, pool.Count - 1);
            T item = pool[index];
            pool.RemoveAt(index);
            return item;
        }

        private static BuildBuyProduct Product(KeyValuePair<string, ProductVersion> vessel)
        {
            if (!GameUtils.IsInstalled(vessel.Value)) return null;
            return UserToolUtils.GetProduct(UserToolUtils.BuildBuyProductType.Object, GlobalFunctions.CreateProductKey(vessel.Key, vessel.Value));
        }

        private static bool FindVessel(string key, out KeyValuePair<string, ProductVersion> found)
        {
            foreach (KeyValuePair<string, ProductVersion> vessel in Vessels)
                if (vessel.Key == key) { found = vessel; return true; }
            found = new KeyValuePair<string, ProductVersion>();
            return false;
        }

        private static GemData Gem(MysticWare ware) { return RockGemMetalBase.GetRockGemMetalData(ware.Key) as GemData; }

        internal static string Name(MysticWare ware)
        {
            switch (ware.Kind)
            {
                case MysticWareKind.LovePotion: return LovePotion.Recipe == null ? null : JournalText.Get("Arcana.Mystic.LovePotion.Name");
                case MysticWareKind.FairyDust: return JournalText.Get("Arcana.Ingredient.fairy_dust.Name");
                case MysticWareKind.TarotDeck: return JournalText.Get("Arcana.Tarot.Name");
                case MysticWareKind.Ingredient: return IngredientCatalog.Find(ware.Key) == null ? null : JournalText.Get("Arcana.Ingredient." + ware.Key + ".Name");
                case MysticWareKind.Gem: GemData gem = Gem(ware); return gem == null ? null : gem.GetLocalizedName(ware.Detail, false);
                default:
                    KeyValuePair<string, ProductVersion> vessel;
                    EnchantmentRecipe recipe = EnchantmentCatalog.Find(ware.Detail);
                    BuildBuyProduct product = FindVessel(ware.Key, out vessel) ? Product(vessel) : null;
                    return recipe == null || recipe.Tier > HighestTier || product == null ? null
                        : JournalText.Format("Arcana.Mystic.Shop.Enchanted", product.CatalogName, EnchantmentName(ware, recipe));
            }
        }

        private static string EnchantmentName(MysticWare ware, EnchantmentRecipe recipe)
        {
            return !recipe.IsInfusion ? EnchantmentText.Name(recipe.Id)
                : JournalText.Get(ware.Emotion < 0 ? "Arcana.Fairy.Moodlet.EnchantedGloom.Name" : "Arcana.Fairy.Moodlet.EnchantedDelight.Name");
        }

        internal static string Describe(MysticWare ware)
        {
            if (ware.Kind == MysticWareKind.TarotDeck) return JournalText.Get("Arcana.Tarot.Description");
            EnchantmentRecipe recipe = ware.Kind == MysticWareKind.Enchanted ? EnchantmentCatalog.Find(ware.Detail) : null;
            if (recipe == null) return null;
            string name = EnchantmentName(ware, recipe);
            string description = JournalText.Get("Arcana.Enchantment." + recipe.Id + ".Description");
            if (EnchantmentCatalog.DurationTier(recipe, null) >= 4 || recipe.Uses > 0)
                return JournalText.Format("Arcana.Mystic.Shop.EnchantedPermanent", name, description);
            return JournalText.Format("Arcana.Mystic.Shop.EnchantedDetails", name, EnchantmentCatalog.DurationText(recipe, null), description);
        }

        internal static ThumbnailKey Picture(MysticWare ware)
        {
            switch (ware.Kind)
            {
                case MysticWareKind.LovePotion: return LovePotion.Recipe.GetThumbnailKey();
                case MysticWareKind.FairyDust: return new ThumbnailKey(GlobalFunctions.CreateProductKey(FairyDustSupply.NativeName, ProductVersion.EP7), ThumbnailSize.Medium);
                case MysticWareKind.TarotDeck: return new ThumbnailKey(Sims3.Gameplay.Objects.Arcana.TarotDeck.Key, ThumbnailSize.Medium);
                case MysticWareKind.Ingredient: return MysticIngredients.Picture(IngredientCatalog.Find(ware.Key));
                case MysticWareKind.Gem: return Gem(ware).GetThumbnailKey(ThumbnailSize.Medium, ware.Detail, string.Empty);
                default:
                    KeyValuePair<string, ProductVersion> vessel;
                    FindVessel(ware.Key, out vessel);
                    return new ThumbnailKey(Product(vessel).ProductResourceKey, ThumbnailSize.Medium);
            }
        }

        internal static GameObject Make(MysticWare ware, Sim buyer)
        {
            switch (ware.Kind)
            {
                case MysticWareKind.LovePotion: return AlchemyPotion.CreatePotion(LovePotion.Recipe, false, 0UL);
                case MysticWareKind.FairyDust: return GlobalFunctions.CreateObjectOutOfWorld(FairyDustSupply.NativeName, ProductVersion.EP7) as GameObject;
                case MysticWareKind.TarotDeck: return Sims3.Gameplay.Objects.Arcana.TarotDeck.Make();
                case MysticWareKind.Ingredient: return MysticIngredients.Make(IngredientCatalog.Find(ware.Key));
                case MysticWareKind.Gem:
                    RockGemMetal type;
                    return ParserFunctions.TryParseEnum<RockGemMetal>(ware.Key, out type, RockGemMetal.Undefined)
                        ? Sims3.Gameplay.Objects.Spawners.Gem.MakeCutGem(type, ware.Detail, false) : null;
                default: return MakeEnchanted(ware, buyer);
            }
        }

        private static GameObject MakeEnchanted(MysticWare ware, Sim buyer)
        {
            KeyValuePair<string, ProductVersion> vessel;
            EnchantmentRecipe recipe = EnchantmentCatalog.Find(ware.Detail);
            if (recipe == null || recipe.Tier > HighestTier || !FindVessel(ware.Key, out vessel)) return null;
            GameObject made = GlobalFunctions.CreateObjectOutOfWorld(vessel.Key, vessel.Value) as GameObject;
            if (made == null) return null;
            bool ready = false;
            try
            {
                if (recipe.Household ? EnchantmentTargets.Household(made) : EnchantmentTargets.Trinket(made))
                {
                    Enchant(ware, recipe, made, buyer);
                    ready = true;
                }
            }
            finally { if (!ready) Discard(made); }
            return ready ? made : null;
        }

        // The same record a Fairy's cast leaves behind, without a caster: it holds no one's enchantment slot and runs out on its own.
        private static void Enchant(MysticWare ware, EnchantmentRecipe recipe, GameObject obj, Sim buyer)
        {
            EnchantmentRecord record = new EnchantmentRecord();
            record.Id = record.Group = FairyEnchantments.NewId();
            record.Recipe = recipe.Id;
            record.ObjectId = obj.ObjectId.Value;
            record.Expires = EnchantmentCatalog.Expiry(recipe, null, SimClock.CurrentTicks);
            record.Uses = recipe.Uses;
            record.Emotion = ware.Emotion < 0 ? -1 : 1;
            record.Holder = buyer.SimDescription.SimDescriptionId;
            record.Shape = EnchantmentRuntime.ShapeOf(obj);
            FairyEnchantments.Records.Add(record);
            EnchantmentRuntime.FinishCast(record, obj, new List<EnchantmentRecord>(), false);
        }

        private static void Discard(GameObject made)
        {
            ulong id = made.ObjectId.Value;
            foreach (EnchantmentRecord record in FairyEnchantments.Records.FindAll(delegate(EnchantmentRecord other) { return other.ObjectId == id; }))
                EnchantmentRuntime.End(record, false);
            made.Destroy();
        }

        // The game takes no money for an item that neither the buyer nor the household could hold, but it leaves the item behind.
        internal static void Settle(MysticWare ware, GameObject made)
        {
            if (made != null && made.InInventory)
            {
                if (ware.Kind == MysticWareKind.Enchanted) EnchantmentRuntime.QueueContextRefresh();
                return;
            }
            ware.Stock++;
            if (made != null && !made.HasBeenDestroyed) Discard(made);
        }

        // Moves household items out of Sims' inventories, where Live Mode cannot place them.
        internal static void Unpack()
        {
            List<GameObject> sold = new List<GameObject>();
            MysticRecord record = MysticRegistry.Record;
            if (record.AwaitingPlacement != null)
                foreach (ulong id in record.AwaitingPlacement) sold.Add(GlobalFunctions.ConvertGuidToObject<GameObject>(new ObjectGuid(id)));
            record.AwaitingPlacement = null;
            foreach (EnchantmentRecord enchantment in FairyEnchantments.Records)
                if (enchantment.Creator == 0UL) sold.Add(EnchantmentRuntime.Resolve(enchantment));
            Sim moved = null;
            foreach (GameObject item in sold)
            {
                Inventory pocket = item == null || item.IsLiveDraggingEnabled() ? null : Inventory.ParentInventory(item);
                Sim owner = pocket == null ? null : pocket.Owner as Sim;
                if (owner != null && owner.Household.SharedFamilyInventory.Inventory.TryToMove(item)) moved = owner;
            }
            if (moved != null) MysticShop.TellAboutFamilyInventory(moved);
        }
    }

    internal static class MysticIngredients
    {
        private static IngredientData Food(IngredientRule rule)
        {
            IngredientData data;
            foreach (string key in rule.NativeKeys)
                if (IngredientData.NameToDataMap.TryGetValue(key, out data) && data != null && !data.IsAbstract) return data;
            return null;
        }

        private static bool Insect(IngredientRule rule, out InsectType type, out InsectData data)
        {
            data = null;
            return ParserFunctions.TryParseEnum<InsectType>(rule.NativeKeys[0], out type, InsectType.Undefined) && InsectData.sData.TryGetValue(type, out data) && data != null;
        }

        private static bool Metal(IngredientRule rule, out RockGemMetal type, out MetalData data)
        {
            data = null;
            RockGemMetalData found;
            if (!ParserFunctions.TryParseEnum<RockGemMetal>(rule.NativeKeys[0], out type, RockGemMetal.Undefined) || !RockGemMetalBase.sData.TryGetValue(type, out found)) return false;
            data = found as MetalData;
            return data != null;
        }

        internal static int Value(IngredientRule rule)
        {
            switch (rule.Kind)
            {
                case "ingredient":
                case "fish":
                    IngredientData food = Food(rule);
                    return food == null ? 0 : food.Price;
                case "insect":
                    InsectType insect;
                    InsectData bug;
                    return Insect(rule, out insect, out bug) ? bug.BaseCost : 0;
                case "rock":
                    RockGemMetal type;
                    MetalData metal;
                    return Metal(rule, out type, out metal) ? MysticStock.Worth(metal) : 0;
                default: return 0;
            }
        }

        internal static ThumbnailKey Picture(IngredientRule rule)
        {
            InsectType insect;
            InsectData bug;
            RockGemMetal type;
            MetalData metal;
            if (rule.Kind == "insect" && Insect(rule, out insect, out bug)) return bug.GetThumbnailKey();
            if (rule.Kind == "rock" && Metal(rule, out type, out metal)) return metal.GetThumbnailKey(ThumbnailSize.Medium, false, false);
            IngredientData food = Food(rule);
            return food == null ? ThumbnailKey.kInvalidThumbnailKey : food.GetThumbnailKey();
        }

        internal static GameObject Make(IngredientRule rule)
        {
            if (rule == null) return null;
            InsectType insect;
            InsectData bug;
            RockGemMetal type;
            MetalData metal;
            if (rule.Kind == "insect") return Insect(rule, out insect, out bug) ? Terrarium.Create(insect) : null;
            if (rule.Kind == "rock") return Metal(rule, out type, out metal) ? RockGemMetalBase.Make(type, true) as GameObject : null;
            IngredientData food = Food(rule);
            if (food == null) return null;
            Simulator.ObjectInitParameters parameters = null;
            return GlobalFunctions.ConvertGuidToObject<GameObject>(Ingredient.CreateID(food, Quality.Nice, ref parameters));
        }
    }

    #endregion

    #region Love Potion No. 8.5

    // A native potion described by ARCMysticPotions.xml, so drinking, animations and saving are the game's own.
    internal static class LovePotion
    {
        internal const string Key = "ArcanaLovePotion";
        private const string Table = "ArcanaMysticPotions";
        private const string Icon = "Arcana.Moodlet." + "Irresistible";
        internal static readonly BuffNames Irresistible = (BuffNames)ResourceUtils.HashString64("ArcanaMystic:Irresistible");

        private static readonly List<Sim> drinkers = new List<Sim>();

        internal static AlchemyRecipe Recipe { get { return AlchemyRecipe.GetAlchemyRecipe(Key); } }

        private static float Minutes { get { return Math.Max(0.25f, MysticTuning.kIrresistibleHours) * 60f; } }

        // Runs before a save is read. The recipe leaves the list that feeds random elixirs and spell books.
        internal static void Prepare()
        {
            if (!GameUtils.IsInstalled(ProductVersion.EP7)) return;
            RegisterMoodlet();
            if (Recipe == null) AlchemyRecipe.LoadAlchemyRecipeData(XmlDbData.ReadData(Table));
            AlchemyRecipe recipe = Recipe;
            if (recipe == null) return;
            AlchemyRecipe.AlchemyRecipes.RemoveAll(delegate(AlchemyRecipe other) { return object.ReferenceEquals(other, recipe); });
            ArrayList effects = recipe.ParsedConsumptionEffects;
            if (effects == null) return;
            RewardInfo effect = null;
            foreach (object entry in effects)
            {
                RewardInfo reward = entry as RewardInfo;
                if (reward != null && reward.mType == RewardType.Buff && reward.mGuid == (ulong)Irresistible)
                {
                    effect = reward;
                    break;
                }
            }
            if (effect == null)
            {
                effect = new RewardInfo { mType = RewardType.Buff, mGuid = (ulong)Irresistible };
                effects.Add(effect);
            }
            effect.mAmount = MysticTuning.kIrresistibleMood;
            effect.mData = ((int)Math.Round(Minutes)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void RegisterMoodlet()
        {
            if (BuffManager.BuffDictionary.ContainsKey((ulong)Irresistible)) return;
            Buff.BuffData data = OccultMoodlets.Data(Irresistible, "Arcana.Mystic.Irresistible.Name", "Arcana.Mystic.Irresistible.Description",
                MysticTuning.kIrresistibleMood, Minutes / 60f, false);
            data.mProductVersion = ProductVersion.EP7;
            data.mIncreasedEffectivenessList.Add(SocialManager.SocialEffectiveness.Romance);
            ResourceKey image = ResourceKey.CreatePNGKey(Icon, 0u);
            if (World.ResourceExists(image)) { data.mThumbKey = image; data.mThumbString = Icon; }
            OccultMoodlets.Add(Irresistible, new IrresistibleMoodlet(data), "Arcana.Mystic.Irresistible.Name");
        }

        internal static List<Sim> Drinkers
        {
            get
            {
                drinkers.RemoveAll(delegate(Sim sim) { return sim.HasBeenDestroyed; });
                return drinkers;
            }
        }

        internal static void Adopt(Sim sim)
        {
            if (sim != null && !sim.HasBeenDestroyed && sim.BuffManager != null && sim.BuffManager.HasElement(Irresistible) && !drinkers.Contains(sim))
                drinkers.Add(sim);
        }

        internal static void Forget() { drinkers.Clear(); }

        internal static void Began(Sim sim)
        {
            if (!drinkers.Contains(sim)) drinkers.Add(sim);
            EnchantmentRuntime.QueueContextRefresh();
        }

        internal static void Ended(Sim sim)
        {
            drinkers.Remove(sim);
            EnchantmentRuntime.QueueContextRefresh();
        }
    }

    internal sealed class IrresistibleMoodlet : Buff
    {
        internal IrresistibleMoodlet(BuffData data) : base(data) { }

        public override void OnAddition(BuffManager manager, BuffInstance instance, bool travelReaddition) { LovePotion.Began(manager.Actor); }

        public override void OnRemoval(BuffManager manager, BuffInstance instance) { LovePotion.Ended(manager.Actor); }
    }

    #endregion
}
