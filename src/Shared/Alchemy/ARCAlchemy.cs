namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.Interactions;
    using global::Sims3.Gameplay.Interfaces;
    using global::Sims3.Gameplay.Objects;
    using global::Sims3.Gameplay.Skills;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;
    using global::Sims3.UI.Hud;

    // Restrict Alchemy covers practice only. Owning, trading and using elixirs stays open to every Sim.
    internal static class AlchemyAccess
    {
        private enum Use { Other, Practice, Book, BookList }

        private static readonly Dictionary<Type, Use> uses = new Dictionary<Type, Use>();

        internal static bool Allowed(Sim sim)
        {
            return !ArcanaSettingsStore.RestrictAlchemy || MagicCasters.HasOccult(sim, OccultTypes.Witch | OccultTypes.Fairy);
        }

        internal static bool IsAlchemyBook(object item)
        {
            if (item is BookAlchemyRecipe) return true;
            BookSkill book = item as BookSkill;
            BookSkillData data = book == null ? null : book.Data as BookSkillData;
            return data != null && data.SkillGuid == SkillNames.Spellcraft;
        }

        internal static bool ListsBooks(InteractionDefinition native) { return UseOf(native.GetType()) == Use.BookList; }

        internal static void Install(GameObject target)
        {
            if (target == null || target.HasBeenDestroyed) return;
            Gate(target.Interactions, target.CurrentCommodityInteractionMap);
            if (target.ItemComp != null)
                Gate(target.ItemComp.InteractionsInventory, target.ItemComp.InventoryParent == null ? null : target.ItemComp.InventoryParent.CommodityInteractionMap);
            // A shelf fills itself when it is placed, without placing or buying its books.
            Bookshelf shelf = target as Bookshelf;
            if (shelf != null && shelf.Inventory != null)
                foreach (Book book in shelf.Inventory.FindAll<Book>(false)) Install(book);
        }

        private static void Gate(List<InteractionObjectPair> pairs, CommodityInteractionMap autonomy)
        {
            if (pairs == null) return;
            for (int i = 0; i < pairs.Count; i++)
            {
                InteractionObjectPair pair = pairs[i];
                if (pair == null || pair.InteractionDefinition == null || !Practices(pair.InteractionDefinition, pair.Target)) continue;
                pairs[i] = new KnowledgePair(new AlchemyGateDefinition(pair.InteractionDefinition), pair.Target, pair.Tuning);
                if (autonomy != null) Replace(autonomy, pair, pairs[i]);
            }
        }

        // The lot and the inventory keep their own lists for autonomy, one for each need an interaction serves.
        private static void Replace(CommodityInteractionMap autonomy, InteractionObjectPair native, InteractionObjectPair gated)
        {
            if (native.Tradeoff == null) return;
            foreach (CommodityChange output in native.Tradeoff.mOutputs)
            {
                List<InteractionObjectPair> serving = autonomy.InteractionsForCommodity(output.Commodity);
                int index = serving == null ? -1 : serving.IndexOf(native);
                if (index >= 0) serving[index] = gated;
            }
        }

        private static bool Practices(InteractionDefinition native, IGameObject target)
        {
            RabbitHole.AttendClassInRabbitHole.Definition lesson = native as RabbitHole.AttendClassInRabbitHole.Definition;
            if (lesson != null) return lesson.Skill == SkillNames.Spellcraft;
            Use use = UseOf(native.GetType());
            return use == Use.Book ? IsAlchemyBook(target) : use != Use.Other;
        }

        private static Use UseOf(Type definition)
        {
            Use use;
            if (uses.TryGetValue(definition, out use)) return use;
            Type owner = definition.DeclaringType;
            // Every interaction whose tuning trains Alchemy. They are private or belong to Store content, so they are found by name.
            switch (owner == null ? null : owner.FullName)
            {
                case "Sims3.Gameplay.Objects.Alchemy.AlchemyStation+ResearchAlchemy":
                case "Sims3.Gameplay.Objects.Alchemy.AlchemyStation+MixPotion":
                case "Sims3.Gameplay.Objects.Alchemy.AlchemyPotion+MixAlchemyPotionIntoDrink":
                case "Sims3.Store.Objects.MagicCauldronRegency+BrewPotion":
                case "Sims3.Store.Objects.MagicCauldronRegency+Conjure":
                case "Sims3.Store.Objects.MagicCauldronRegency+SpellEnchant": use = Use.Practice; break;
                case "Sims3.Gameplay.Objects.ReadBookChooser":
                case "Sims3.Gameplay.Objects.ReadWhileRocking": use = Use.Book; break;
                case "Sims3.Gameplay.Objects.Bookshelf_Read":
                case "Sims3.Store.Objects.Tablet+ChooseBookOnTablet": use = Use.BookList; break;
                default: use = Use.Other; break;
            }
            uses.Add(definition, use);
            return use;
        }
    }

    // The game's own interaction, hidden from Sims who can't practice. The queued interaction is the native one.
    [Persistable]
    internal sealed class AlchemyGateDefinition : InteractionDefinition, IOverridesVisualType, IOverridesPostureIcon, IOverridesCalculateScore
    {
        internal InteractionDefinition Native;
        internal AlchemyGateDefinition(InteractionDefinition native) { Native = native; }

        public InteractionTestResult Test(ref InteractionInstanceParameters parameters, ref GreyedOutTooltipCallback tooltip)
        {
            if (Native == null || parameters.Actor == null || parameters.Target == null) return InteractionTestResult.Def_TestFailed;
            bool allowed = AlchemyAccess.Allowed(parameters.Actor as Sim);
            if (allowed || AlchemyAccess.ListsBooks(Native))
            {
                InteractionInstanceParameters original = parameters.CloneForNewInteraction(Native);
                InteractionTestResult result = Native.Test(ref original, ref tooltip);
                if (allowed || result != InteractionTestResult.Pass || HasOtherBooks(ref parameters)) return result;
            }
            // The menu hides an unavailable interaction that has no tooltip.
            tooltip = null;
            return InteractionTestResult.Def_TestFailed;
        }

        // A shelf or tablet stays usable for its other books. On their own, Sims only pick general books from one.
        private bool HasOtherBooks(ref InteractionInstanceParameters parameters)
        {
            if (parameters.Autonomous) return true;
            List<ObjectPicker.TabInfo> tabs;
            List<ObjectPicker.HeaderInfo> headers;
            int selectable;
            PopulatePieMenuPicker(ref parameters, out tabs, out headers, out selectable);
            if (tabs != null)
                foreach (ObjectPicker.TabInfo tab in tabs)
                    if (tab.RowInfo != null && tab.RowInfo.Count > 0) return true;
            return false;
        }

        public void PopulatePieMenuPicker(ref InteractionInstanceParameters parameters, out List<ObjectPicker.TabInfo> tabs,
            out List<ObjectPicker.HeaderInfo> headers, out int selectable)
        {
            NativeWrapperPairs.PopulatePicker(Native, ref parameters, out tabs, out headers, out selectable);
            if (tabs == null || AlchemyAccess.Allowed(parameters.Actor as Sim)) return;
            foreach (ObjectPicker.TabInfo tab in tabs)
                if (tab.RowInfo != null) tab.RowInfo.RemoveAll(delegate(ObjectPicker.RowInfo row) { return AlchemyAccess.IsAlchemyBook(row.Item); });
        }

        public void AddInteractions(InteractionObjectPair pair, IActor actor, List<InteractionObjectPair> results)
        {
            if (Native == null) return;
            List<InteractionObjectPair> expanded = new List<InteractionObjectPair>();
            Native.AddInteractions(new InteractionObjectPair(Native, pair.Target), actor, expanded);
            foreach (InteractionObjectPair item in expanded)
                results.Add(new KnowledgePair(new AlchemyGateDefinition(item.InteractionDefinition), item.Target, item.Tuning));
        }

        public float CalculateScore(InteractionObjectPair pair, Autonomy autonomy)
        {
            IOverridesCalculateScore provider = Native as IOverridesCalculateScore;
            return provider == null ? autonomy.CalculateScoreForObjectInteraction(pair) : provider.CalculateScore(pair, autonomy);
        }

        public InteractionVisualTypes GetVisualType
        {
            get { IOverridesVisualType provider = Native as IOverridesVisualType; return provider == null ? InteractionVisualTypes.Standard : provider.GetVisualType; }
        }

        public bool AllowPostureIcon(Sim actor, IGameObject target)
        {
            IOverridesPostureIcon provider = Native as IOverridesPostureIcon;
            return provider == null || provider.AllowPostureIcon(actor, target);
        }

        public string GetInteractionName(IActor actor, IGameObject target, InteractionObjectPair pair)
        { return NativeWrapperPairs.Name(Native, actor, target); }
        public string GetInteractionName(ref InteractionInstanceParameters parameters)
        { return NativeWrapperPairs.Name(Native, ref parameters); }
        public string[] GetPath(bool female) { return Native == null ? new string[0] : Native.GetPath(female); }
        public MenuItem.ObjectPickerTitleDelegate GetPickerTitleDelegate() { return Native == null ? null : Native.GetPickerTitleDelegate(); }

        public InteractionInstance CreateInstanceFromParameters(ref InteractionInstanceParameters parameters)
        {
            if (Native == null || parameters.Actor == null || parameters.Target == null) return null;
            InteractionInstanceParameters original = NativeWrapperPairs.Rebind(ref parameters, Native,
                parameters.InteractionObjectPair == null ? null : parameters.InteractionObjectPair.Tuning, true);
            return Native.CreateInstanceFromParameters(ref original);
        }
        public InteractionInstance CreateInstance(IGameObject target, IActor actor, InteractionPriority priority, bool autonomous, bool cancellable)
        { return Native == null ? null : Native.CreateInstance(target, actor, priority, autonomous, cancellable); }
        public InteractionInstance CreateInstanceWithCallbacks(IGameObject target, IActor actor, InteractionPriority priority, bool autonomous,
            bool cancellable, Callback started, Callback completed, Callback failed)
        {
            return Native == null ? null
                : Native.CreateInstanceWithCallbacks(target, actor, priority, autonomous, cancellable, started, completed, failed);
        }
    }
}
