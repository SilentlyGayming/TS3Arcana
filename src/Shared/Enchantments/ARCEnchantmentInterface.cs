namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Text;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.Abstracts;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Utilities;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;
    using global::Sims3.UI.Hud;

    internal static class EnchantmentText
    {
        internal const uint Navy = 0xFF0B246E, Green = 0xFF28763C, Red = 0xFFB32C35;
        private static readonly Dictionary<ulong, string> cache = new Dictionary<ulong, string>();
        private static readonly Dictionary<ulong, long> cachedHour = new Dictionary<ulong, long>();

        internal static string Name(string recipe) { return JournalText.Get("Arcana.Enchantment." + recipe + ".Name"); }

        internal static string Remaining(EnchantmentRecord record)
        {
            long hour = record.Timed ? (long)Math.Ceiling(SimClock.ConvertFromTicks(Math.Max(0L, record.Expires - SimClock.CurrentTicks), TimeUnit.Hours)) : record.Expires;
            string text;
            long seen;
            long stamp = hour * 64L + Math.Max(0, Math.Min(63, record.Uses));
            if (cache.TryGetValue(record.Id, out text) && cachedHour.TryGetValue(record.Id, out seen) && seen == stamp) return text;
            text = Build(record);
            cache[record.Id] = text;
            cachedHour[record.Id] = stamp;
            return text;
        }

        private static string Build(EnchantmentRecord record)
        {
            if (record.Uses > 0) return JournalText.Format("Arcana.Enchant.Status.Uses", record.Uses);
            if (record.Permanent) return JournalText.Format("Arcana.Enchant.Status.Duration", JournalText.Get("Arcana.Journal.Grimoire.Enchantment.Duration.Legendary"));
            if (record.Lifetime) return JournalText.Format("Arcana.Enchant.Status.Duration", JournalText.Get("Arcana.Journal.Grimoire.Enchantment.Duration.Master"));
            return JournalText.Format("Arcana.Enchant.Status.Remaining", Span(record.Expires - SimClock.CurrentTicks));
        }

        internal static string Span(long ticks)
        {
            int hours = Math.Max(1, (int)Math.Ceiling(SimClock.ConvertFromTicks(Math.Max(0L, ticks), TimeUnit.Hours)));
            int days = hours / 24;
            hours %= 24;
            string dayText = days == 1 ? JournalText.Get("Arcana.Enchant.Time.Day") : JournalText.Format("Arcana.Enchant.Time.Days", days);
            string hourText = hours == 1 ? JournalText.Get("Arcana.Enchant.Time.Hour") : JournalText.Format("Arcana.Enchant.Time.Hours", hours);
            if (days == 0) return hourText;
            if (hours == 0) return dayText;
            return JournalText.Format("Arcana.Enchant.Time.DaysAndHours", dayText, hourText);
        }

        internal static string Describe(GameObject obj)
        {
            StringBuilder text = new StringBuilder();
            foreach (EnchantmentRecord record in EnchantmentRuntime.On(obj))
            {
                if (record.Timed && record.Expires <= SimClock.CurrentTicks) continue;

                if (text.Length > 0) text.Append("\n\n");
                text.Append(JournalText.Format("Arcana.Enchant.Status.Name", Name(record.Recipe)));
                EnchantmentRecipe recipe = EnchantmentCatalog.Find(record.Recipe);
                if (recipe != null)
                {
                    string type = JournalText.Get("Arcana.Journal.Grimoire.Type." + (recipe.Household ? "Household" : "Inventory"));
                    string typeLine = JournalText.Format("Arcana.Enchant.Status.Type", type);
                    bool inactive = recipe.Household ? !EnchantmentRuntime.IsPlaced(obj) : !EnchantmentRuntime.PersonallyCarried(record, obj);
                    text.Append('\n').Append(typeLine);
                    if (inactive) text.Append(' ').Append(JournalText.Get("Arcana.Enchant.Status.InactiveSuffix"));
                }
                if (!record.Permanent || record.Uses > 0) text.Append('\n').Append(Remaining(record));
            }
            return text.ToString();
        }

        internal static string Tooltip(GameObject obj)
        {
            if (obj == null || obj.HasBeenDestroyed) return String.Empty;
            string enchantments = Describe(obj);
            if (String.IsNullOrEmpty(enchantments)) return String.Empty;
            return JournalText.Format("Arcana.Enchant.Hover", obj.GetLocalizedName(), enchantments);
        }

        internal static void Forget(ulong id) { cache.Remove(id); cachedHour.Remove(id); }

        internal static void Clear() { cache.Clear(); cachedHour.Clear(); }

        internal static string State(EnchantmentState state)
        {
            switch (state)
            {
                case EnchantmentState.Active: return JournalText.Get("Arcana.Enchant.State.Active");
                case EnchantmentState.Suppressed: return JournalText.Get("Arcana.Enchant.State.Suppressed");
                case EnchantmentState.Away: return JournalText.Get("Arcana.Enchant.State.Away");
                default: return JournalText.Get("Arcana.Enchant.State.Inactive");
            }
        }

        internal static UIImage Icon(Sim actor)
        {
            UIImage image = UIManager.LoadUIImage(new ResourceKey(ResourceUtils.HashString64("SupernaturalExpanded.UI.Grimoire.Category.Enchantments"), 0x2F7D0004, 0));
            return image ?? UIManager.LoadUIImage(OccultActionIcons.For(actor));
        }
    }

    internal sealed class EnchantmentChoice : IAbilityChoice, IAbilityChoiceMetadata, IAbilityChoiceDetails, IAbilityChoiceOrder
    {
        internal readonly EnchantmentRecipe Recipe;
        private readonly Sim actor;
        private readonly PerkRecord perks;
        private readonly string reason;
        private readonly CostQuote quote;
        private readonly bool affordable;
        private readonly bool unlocked, hasIngredients, compatible;
        private readonly GrimoireIngredient[] ingredients;

        internal EnchantmentChoice(Sim actor, GameObject target, EnchantmentRecipe recipe, PerkRecord perks, CastingRules rules, IngredientInventory inventory)
        {
            this.actor = actor;
            this.perks = perks;
            Recipe = recipe;
            reason = EnchantingRules.Failure(actor, target, recipe, perks, rules, inventory, out quote);
            affordable = quote.Affordable(actor, rules);
            ingredients = inventory.For(recipe.IngredientIds);
            SpellKnowledgeSkill learned = SpellKnowledge.Read(actor.SimDescription, false);
            unlocked = learned != null && learned.KnowsEnchantment(recipe.Id) && recipe.Tier <= EnchantmentCatalog.UnlockedTier(perks);
            hasIngredients = quote.Kind == ChargeKind.Free || inventory.Pick(recipe.IngredientIds) != null;
            compatible = EnchantingRules.Compatible(actor, target, recipe);
        }

        internal bool Shown(ChoiceFilter filter)
        {
            if (filter == ChoiceFilter.All) return compatible;
            return compatible && unlocked && (filter == ChoiceFilter.Unlocked || hasIngredients);
        }

        public int Order { get { return Recipe.Tier; } }

        public string Name { get { return EnchantmentText.Name(Recipe.Id); } }
        public string ColumnKey { get { return "Arcana.Journal.Grimoire.Column.Tier"; } }
        public string Value { get { return EnchantmentCatalog.TierName(Recipe.Tier); } }
        public uint Color { get { return Recipe.Tier <= EnchantmentCatalog.UnlockedTier(perks) ? EnchantmentText.Green : EnchantmentText.Red; } }
        public string Body { get { return JournalText.Get("Arcana.Enchantment." + Recipe.Id + ".Description"); } }
        public string Benefit { get { return JournalText.Format("Arcana.Journal.Grimoire.Enchantment.Effect", JournalText.Get("Arcana.Enchantment." + Recipe.Id + ".Effect")); } }
        // The native row uses Description for hover text. Body supplies the visible column.
        public string Description { get { return String.Empty; } }

        public List<ChoiceRun> Details
        {
            get
            {
                List<ChoiceRun> runs = new List<ChoiceRun>();
                runs.Add(new ChoiceRun(JournalText.Get("Arcana.Enchant.Detail.PowerLabel"), EnchantmentText.Navy, true));
                runs.Add(new ChoiceRun(MagicCostRules.Number(quote.Upfront), affordable ? EnchantmentText.Green : EnchantmentText.Red, false, WordGap));
                if (Recipe.Uses > 0 || EnchantmentCatalog.DurationTier(Recipe, perks) < 4)
                {
                    runs.Add(new ChoiceRun(JournalText.Get(Recipe.Uses > 0 ? "Arcana.Enchant.Detail.UsesLabel" : "Arcana.Journal.Grimoire.Details.DurationLabel"), EnchantmentText.Navy, false, ItemGap));
                    AppendNumbers(runs, Recipe.Uses > 0 ? Recipe.Uses.ToString() : EnchantmentCatalog.DurationText(Recipe, perks), EnchantmentText.Green, WordGap);
                }
                runs.Add(new ChoiceRun(JournalText.Get("Arcana.Enchant.Detail.Ingredients"), EnchantmentText.Navy, true));
                if (quote.Kind == ChargeKind.Free)
                {
                    runs.Add(new ChoiceRun(JournalText.Get("Arcana.Enchant.Detail.NoIngredientsRequired"), EnchantmentText.Green, false, WordGap));
                    return runs;
                }
                List<string> seen = new List<string>();
                for (int i = 0; i < ingredients.Length; i++)
                {
                    if (seen.Contains(ingredients[i].Id)) continue;
                    if (seen.Count > 0) runs.Add(new ChoiceRun(JournalText.Get("Arcana.Enchant.Detail.Separator"), EnchantmentText.Navy, false));
                    seen.Add(ingredients[i].Id);
                    runs.Add(new ChoiceRun(ingredients[i].Name, ingredients[i].Owned ? EnchantmentText.Green : EnchantmentText.Red, false, WordGap));
                }
                return runs;
            }
        }

        private static void AppendNumbers(List<ChoiceRun> runs, string text, uint numberColor, float gap)
        {
            int start = 0;
            while (start < text.Length)
            {
                bool numeric = Char.IsDigit(text[start]);
                int end = start + 1;
                while (end < text.Length && Char.IsDigit(text[end]) == numeric) end++;
                runs.Add(new ChoiceRun(text.Substring(start, end - start), numeric ? numberColor : EnchantmentText.Navy, false, gap));
                gap = 0f;
                start = end;
            }
        }

        private const float ItemGap = 36f, WordGap = 6f;

        public ResourceKey ImageKey { get { return ResourceKey.kInvalidResourceKey; } }
        public UIImage Icon { get { return EnchantmentText.Icon(actor); } }
        public bool HideIfDisabled { get { return false; } }
        public int Price { get { return 0; } }
        public LifetimeRewardCategories LifetimeRewardCategory { get { return LifetimeRewardCategories.All; } }
        public bool IsSameAs(IUIRewardTrait other) { return Object.ReferenceEquals(this, other); }
        public bool IsTraitDisabled() { return reason != null; }
        public bool HasRequiredChip(out string name) { name = String.Empty; return false; }
    }

    internal sealed class EnchantedChoice : IAbilityChoice, IAbilityChoiceMetadata
    {
        internal readonly EnchantmentRecord Record;
        internal readonly ulong Group;
        private readonly Sim actor;
        private readonly string name, body, state;
        private readonly uint color;

        internal EnchantedChoice(Sim actor, EnchantmentRecord record)
        {
            this.actor = actor;
            Record = record;
            Group = record.Group;
            name = EnchantmentText.Name(record.Recipe);
            body = EnchantmentText.Remaining(record);
            EnchantmentState current = EnchantmentRuntime.StateOf(record);
            state = EnchantmentText.State(current);
            color = current == EnchantmentState.Active ? EnchantmentText.Green : EnchantmentText.Navy;
        }

        internal EnchantedChoice(Sim actor, ulong group, string objectName, List<EnchantmentSlot> slots, EnchantmentState current)
        {
            this.actor = actor;
            Group = group;
            name = objectName;
            StringBuilder text = new StringBuilder();
            foreach (EnchantmentSlot slot in slots)
            {
                if (text.Length > 0) text.Append(JournalText.Get("Arcana.Enchant.Detail.Separator"));
                text.Append(EnchantmentText.Name(slot.Recipe));
            }
            body = text.ToString();
            state = EnchantmentText.State(current);
            color = current == EnchantmentState.Active ? EnchantmentText.Green : EnchantmentText.Navy;
        }

        public string Name { get { return name; } }
        public string ColumnKey { get { return "Arcana.Enchant.Column.State"; } }
        public string Value { get { return state; } }
        public uint Color { get { return color; } }
        public string Body { get { return body; } }
        public string Benefit { get { return body; } }
        public string Description { get { return String.Empty; } }
        public ResourceKey ImageKey { get { return ResourceKey.kInvalidResourceKey; } }
        public UIImage Icon { get { return EnchantmentText.Icon(actor); } }
        public bool HideIfDisabled { get { return false; } }
        public int Price { get { return 0; } }
        public LifetimeRewardCategories LifetimeRewardCategory { get { return LifetimeRewardCategories.All; } }
        public bool IsSameAs(IUIRewardTrait other) { return Object.ReferenceEquals(this, other); }
        public bool IsTraitDisabled() { return false; }
        public bool HasRequiredChip(out string name) { name = String.Empty; return false; }
    }

    internal sealed class InfusionChoice : IAbilityChoice
    {
        internal readonly int Emotion;
        private readonly Sim actor;
        private readonly string moodlet;

        internal InfusionChoice(Sim actor, int emotion)
        {
            this.actor = actor;
            Emotion = emotion;
            moodlet = emotion < 0 ? "EnchantedGloom" : "EnchantedDelight";
        }

        public string Name { get { return JournalText.Get("Arcana.Fairy.Moodlet." + moodlet + ".Name"); } }
        public string Body { get { return JournalText.Get(Emotion < 0 ? "Arcana.Enchant.Emotion.Gloom.Description" : "Arcana.Enchant.Emotion.Delight.Description"); } }
        public string Benefit { get { return Body; } }
        public string Description { get { return String.Empty; } }
        public ResourceKey ImageKey { get { return ResourceKey.kInvalidResourceKey; } }
        public UIImage Icon { get { return EnchantmentText.Icon(actor); } }
        public bool HideIfDisabled { get { return false; } }
        public int Price { get { return 0; } }
        public LifetimeRewardCategories LifetimeRewardCategory { get { return LifetimeRewardCategories.All; } }
        public bool IsSameAs(IUIRewardTrait other) { return Object.ReferenceEquals(this, other); }
        public bool IsTraitDisabled() { return false; }
        public bool HasRequiredChip(out string name) { name = String.Empty; return false; }
    }

    internal static class EnchantmentMenu
    {
        internal static EnchantmentRecipe Choose(Sim actor, GameObject target, bool? household)
        {
            List<EnchantmentChoice> choices = Choices(actor, target, household);
            ChoiceSource source = delegate(ChoiceFilter filter)
            {
                List<IAbilityChoice> rows = new List<IAbilityChoice>();
                foreach (EnchantmentChoice choice in choices) if (choice.Shown(filter)) rows.Add(choice);
                return rows;
            };
            EnchantmentChoice picked = AbilityChoiceDialog.Show(source, ChoiceFilter.Ready, "Arcana.Enchant.Title",
                "Arcana.Enchant.Column", "Arcana.Enchant.Accept", null) as EnchantmentChoice;
            return picked == null ? null : picked.Recipe;
        }

        private static List<EnchantmentChoice> Choices(Sim actor, GameObject target, bool? household)
        {
            List<EnchantmentChoice> rows = new List<EnchantmentChoice>();
            PerkRecord perks = FairyProgressStore.Ledger.ReadCommitted(actor.SimDescription);
            CastingRules rules = MagicCasters.ReadRules(actor, perks);
            IngredientInventory inventory = IngredientInventory.Read(actor, target);
            foreach (EnchantmentRecipe recipe in EnchantmentCatalog.Recipes)
                if ((!household.HasValue || household.Value == recipe.Household) && EnchantingRules.Compatible(actor, target, recipe))
                    rows.Add(new EnchantmentChoice(actor, target, recipe, perks, rules, inventory));
            return rows;
        }

        internal static EnchantmentRecord ChooseReplaced(Sim actor, List<EnchantmentRecord> own, EnchantmentRecipe incoming)
        {
            if (own.Count == 1)
                return Confirm(JournalText.Format("Arcana.Enchant.Replace.Confirm", EnchantmentText.Name(own[0].Recipe), EnchantmentText.Name(incoming.Id))) ? own[0] : null;
            return ChooseRecord(actor, own, "Arcana.Enchant.Replace.Title", "Arcana.Enchant.Replace.Accept", "Arcana.Enchant.Replace.Prompt");
        }

        internal static EnchantmentRecord ChooseRecord(Sim actor, List<EnchantmentRecord> records, string titleKey, string acceptKey, string promptKey)
        {
            List<IAbilityChoice> rows = new List<IAbilityChoice>();
            foreach (EnchantmentRecord record in records) rows.Add(new EnchantedChoice(actor, record));
            EnchantedChoice picked = AbilityChoiceDialog.Show(rows, titleKey, "Arcana.Enchant.Column", acceptKey, promptKey) as EnchantedChoice;
            return picked == null ? null : picked.Record;
        }

        internal static bool Holds(Sim actor, ulong group)
        {
            if (group == 0UL) return false;
            long now = SimClock.CurrentTicks;
            foreach (EnchantmentSlot slot in FairyEnchantments.Slots(actor.SimDescription))
                if (slot.KnownRecipe && slot.Group == group && (slot.Expires <= 0L || slot.Expires > now)) return true;
            return false;
        }

        // At capacity, choose one object to release only after the replacement enchantment succeeds.
        internal static bool MakeRoom(Sim actor, PerkRecord perks, out ulong release)
        {
            release = 0UL;
            int limit = FairyEnchantments.Capacity(perks);
            ulong id = actor.SimDescription.SimDescriptionId;
            if (limit < 0 || FairyEnchantments.ActiveCount(id) < limit) return true;
            Dictionary<ulong, List<EnchantmentSlot>> groups = new Dictionary<ulong, List<EnchantmentSlot>>();
            long now = SimClock.CurrentTicks;
            foreach (EnchantmentSlot slot in FairyEnchantments.Slots(actor.SimDescription))
            {
                if (!slot.KnownRecipe || (slot.Expires > 0L && slot.Expires <= now)) continue;
                List<EnchantmentSlot> list;
                if (!groups.TryGetValue(slot.Group, out list)) groups[slot.Group] = list = new List<EnchantmentSlot>();
                list.Add(slot);
            }
            List<IAbilityChoice> rows = new List<IAbilityChoice>();
            foreach (KeyValuePair<ulong, List<EnchantmentSlot>> group in groups)
            {
                EnchantmentRecord record = FairyEnchantments.Find(group.Value[0].Id);
                GameObject obj = EnchantmentRuntime.Resolve(record);
                string name = obj != null ? obj.CatalogName : record != null ? ShapeName(record.Shape) : JournalText.Get("Arcana.Enchant.Release.Elsewhere");
                EnchantmentState state = record == null ? EnchantmentState.Away : EnchantmentRuntime.StateOf(record);
                rows.Add(new EnchantedChoice(actor, group.Key, name, group.Value, state));
            }
            if (rows.Count == 0) return false;
            if (!EnableDialogs()) return false;
            EnchantedChoice picked = AbilityChoiceDialog.Show(rows, "Arcana.Enchant.Release.Title", "Arcana.Enchant.Release.Column",
                "Arcana.Enchant.Release.Accept", "Arcana.Enchant.Release.Prompt") as EnchantedChoice;
            if (picked == null) return false;
            release = picked.Group;
            return FairyEnchantments.ActiveCount(id) - 1 < limit;
        }

        private static string ShapeName(string shape)
        {
            int slash = shape == null ? -1 : shape.IndexOf('/');
            string name = slash < 0 ? null : shape.Substring(slash + 1);
            return string.IsNullOrEmpty(name) ? JournalText.Get("Arcana.Enchant.Release.Elsewhere") : name;
        }

        internal static bool ChooseEmotion(Sim actor, out int emotion)
        {
            emotion = 1;
            List<IAbilityChoice> rows = new List<IAbilityChoice>();
            rows.Add(new InfusionChoice(actor, 1));
            rows.Add(new InfusionChoice(actor, -1));
            InfusionChoice picked = AbilityChoiceDialog.Show(rows, "Arcana.Enchant.Emotion.Title", "Arcana.Enchant.Emotion.Column",
                "Arcana.Enchant.Emotion.Accept", "Arcana.Enchant.Emotion.Prompt") as InfusionChoice;
            if (picked == null) return false;
            emotion = picked.Emotion;
            return true;
        }

        internal static bool Confirm(string prompt)
        {
            return EnableDialogs() && TwoButtonDialog.Show(prompt, JournalText.Get("Arcana.Common.Yes"), JournalText.Get("Arcana.Common.No"));
        }

        private static bool EnableDialogs() { return ModalDialog.EnableModalDialogs; }
    }

    // InventoryItemWin.CreateTooltip overrides the window callback. Let the HUD pick the
    // object and own hover timing, then extend the tooltip it actually displayed.
    internal static class EnchantmentHoverTips
    {
        private static WindowBase observed, layer, attached;
        private static Tooltip card;
        private static Text last;
        private static Text.TextWrapModes wrap;
        private static Rect originalArea, lastArea;
        private static string originalText, details;
        private static ulong current;
        private static int nextCheck, nextContext, nextText, entered, displayed;
        private static bool showing, timedOut;

        internal static void Start()
        {
            Stop();
            SimpleTextTooltip probe = new SimpleTextTooltip(String.Empty);
            try
            {
                layer = probe.TooltipWindow.Parent;
            }
            finally { probe.Dispose(); }
            nextCheck = nextContext = System.Environment.TickCount;
            observed = UIManager.GetMainWindow();
            if (observed != null) observed.Tick += OnTick;
        }

        internal static void Stop()
        {
            if (observed != null && !observed.Disposed) observed.Tick -= OnTick;
            observed = layer = null;
            Reset();
        }

        private static void Reset()
        {
            showing = timedOut = false;
            current = 0;
            details = null;
            Restore();
        }

        private static void Restore()
        {
            if (card != null) { card.Dispose(); card = null; }
            if (attached != null && !attached.Disposed)
            {
                if (last != null && !last.Disposed)
                {
                    attached.Area = originalArea;
                    last.WordWrap = wrap;
                    last.Caption = originalText;
                    last.Area = lastArea;
                }
                else if (attached is Text && attached.ShadeColor.Alpha != 0)
                    attached.Visible = true;
            }
            last = null;
            attached = null;
        }

        private static void OnTick(WindowBase sender, UIEventArgs args)
        {
            int now = System.Environment.TickCount;
            if (unchecked(now - nextCheck) < 0) return;
            nextCheck = unchecked(now + (current == 0 ? 100 : 33));
            try
            {
                if (FairyEnchantments.Records.Count == 0) { Reset(); return; }

                if (global::Sims3.Gameplay.Gameflow.CurrentGameSpeed == global::Sims3.SimIFace.Gameflow.GameSpeed.Pause
                    && unchecked(now - nextContext) >= 0)
                {
                    nextContext = unchecked(now + 1000);
                    EnchantmentRuntime.WatchContext();
                }
                if (UIManager.GetModalWindow() != null
                    || Sims3.UI.Hud.PieMenu.IsVisible) { Reset(); return; }
                Vector2 mouse = UIManager.GetCursorPosition();
                WindowBase hit = UIManager.GetWindowFromPoint(mouse);
                ulong id;

                bool grid = TryInventoryGridGuid(hit, mouse, out id);
                if (!grid) id = HoveredId(hit);
                if (!grid && id == 0 && IsInventoryHover(hit))
                {
                    InventoryItemWin cell = PickInventoryCell(hit, mouse);
                    if (cell != null) id = InventoryGuid(cell);
                }
                if (id == 0 || !EnchantmentRuntime.IsEnchanted(id)) { Reset(); return; }
                if (id != current)
                {
                    Reset();
                    current = id;
                    nextText = entered = now;
                }
                if (timedOut) return;
                float limit = TooltipManager.TOOLTIP_DEFAULT_TIMEOUT_TIME;
                if (showing && limit >= 0f && unchecked(now - displayed) >= limit * 1000f)
                {
                    timedOut = true;
                    // A hidden source belongs to EA. Do not bring it back at timeout.
                    if (attached is Text) attached = null;
                    Restore();
                    return;
                }

                // The HUD may retire its simple tooltip during the same hover. Its
                // lifetime must not control the separate native RGM card.
                if (attached != null)
                {
                    if (last != null && (attached.Disposed || !attached.Visible)) Restore();
                    else if (attached.Disposed || (last == null && attached.ShadeColor.Alpha == 0)) attached = null;
                }
                if (card != null)
                {
                    WindowBase window = card.TooltipWindow;
                    if (window == null || window.Disposed) Restore();
                    else
                    {
                        if (!window.Visible) window.Visible = true;
                        if (window.ShadeColor.Alpha == 0) window.ShadeColor = new Color(0xFFFFFFFFu);
                        if (attached != null && attached.Visible) attached.Visible = false;
                    }
                }
                if ((last != null || (card != null && attached != null)) && unchecked(now - nextText) < 0) return;
                GameObject obj = GlobalFunctions.ConvertGuidToObject<GameObject>(new ObjectGuid(id));
                if (obj == null || obj.HasBeenDestroyed || !EnchantmentRuntime.IsEnchanted(obj)
                    || (obj is Sims3.Gameplay.Objects.Arcana.GrandioseGrimoire && !obj.InInventory)) { Reset(); return; }
                if (unchecked(now - nextText) >= 0)
                {
                    nextText = unchecked(now + 500);
                    string value = EnchantmentText.Describe(obj);
                    if (String.IsNullOrEmpty(value)) { Reset(); return; }
                    if (value != details) Restore();
                    details = value;
                }
                if (last != null || layer == null || layer.Disposed) return;
                bool inventory = grid || obj.InInventory || IsInventoryHover(hit);
                bool occupied = false;
                string name = obj.GetLocalizedName();
                for (uint i = 0; i < 512; i++)
                {
                    WindowBase panel = layer.GetChildByIndex(i);
                    if (panel == null) break;
                    if (panel.Disposed || !panel.Visible || panel.ShadeColor.Alpha == 0 ||
                        (card != null && panel == card.TooltipWindow)) continue;
                    occupied = true;
                    if (!HasName(panel, name, 0, true) && !HasName(panel, obj.CatalogName, 0, true))
                    {
                        if (card != null && inventory) Restore();
                        continue;
                    }
                    if (!showing) { displayed = now; showing = true; }
                    Text simple = panel as Text;
                    if (simple != null)
                    {
                        attached = panel;
                        panel.Visible = false;
                        if (card == null) ShowCard(obj, name, mouse);
                    }
                    else
                    {
                        Restore();
                        Extend(panel, mouse);
                    }
                    return;
                }
                // InventoryItemWin always requests its own tooltip. A second timer
                // can put a card on screen before EA has created its title panel.
                if (inventory || card != null || occupied) return;
                if (unchecked(now - entered) < TooltipManager.TOOLTIP_DEFAULT_START_TIME * 1000f) return;
                if (!showing) { displayed = now; showing = true; }
                ShowCard(obj, name, mouse);
            }
            catch (ResetException) { Reset(); throw; }
            catch (Exception error)
            {
                Reset();
                JournalBootstrap.ReportOnce("Showing enchanted object hover text", error);
            }
        }

        private static ulong HoveredId(WindowBase window)
        {
            SceneMgrWindow scene = UIManager.GetSceneWindow();
            for (int depth = 0; window != null && depth < 16; depth++, window = window.Parent)
            {
                InventoryItemWin inventory = window as InventoryItemWin;
                if (inventory != null)
                {
                    return InventoryGuid(inventory);
                }
                if (window == scene)
                {
                    if (!scene.ForwardingEventsToGame || scene.MapViewModeEnabled || scene.IgnoreMouseFromCamera) return 0UL;
                    ScenePickArgs pick = scene.GetPreviousMouseMovePickArgs();
                    return pick.mObjectType == ScenePickObjectType.Object ? pick.mObjectId : 0UL;
                }
            }
            return 0UL;
        }

        private static bool IsInventoryHover(WindowBase window)
        {
            for (int depth = 0; window != null && depth < 16; depth++, window = window.Parent)
            {
                if (window is InventoryItemWin || window.GetType().Name.IndexOf("Inventory", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (window == UIManager.GetSceneWindow()) return false;
            }
            return false;
        }

        private static bool TryInventoryGridGuid(WindowBase hit, Vector2 mouse, out ulong id)
        {
            id = 0UL;
            for (int depth = 0; hit != null && depth < 16; depth++, hit = hit.Parent)
            {
                if (hit == UIManager.GetSceneWindow()) break;
                ItemGrid grid = hit as ItemGrid;
                if (grid == null || grid.Disposed || !grid.Visible) continue;
                ItemGridCellItem cell = new ItemGridCellItem();
                if (!grid.GetItemAtPosition(grid.ScreenToWindow(mouse), ref cell)) continue;
                InventoryItemWin item = cell.mWin as InventoryItemWin;
                if (item == null || item.Disposed) continue;

                IInventoryItemStack stack = cell.mTag as IInventoryItemStack;
                if (stack != null) id = stack.Count > 0 ? stack.TopObject.Value : 0UL;
                else if (cell.mTag is ObjectGuid) id = ((ObjectGuid)cell.mTag).Value;
                else id = InventoryGuid(item);
                return true;
            }
            return false;
        }

        private static InventoryItemWin PickInventoryCell(WindowBase window, Vector2 mouse)
        {
            for (int depth = 0; window != null && depth < 12; depth++, window = window.Parent)
            {
                if (window == UIManager.GetSceneWindow()) break;
                if (window is InventoryItemWin) return (InventoryItemWin)window;
                if (window.GetType().Name.IndexOf("Inventory", StringComparison.OrdinalIgnoreCase) < 0) continue;
                int budget = 128;
                InventoryItemWin cell = PickInventoryChild(window, mouse, 0, ref budget);
                if (cell != null) return cell;
            }
            return null;
        }

        private static InventoryItemWin PickInventoryChild(WindowBase window, Vector2 mouse, int depth, ref int budget)
        {
            if (window == null || window.Disposed || !window.Visible || depth > 6 || --budget < 0) return null;
            Vector2 origin = window.WindowToScreen(new Vector2(0f, 0f));
            Rect area = window.Area;
            if (mouse.x < origin.x || mouse.y < origin.y || mouse.x > origin.x + area.Width || mouse.y > origin.y + area.Height) return null;
            InventoryItemWin cell = window as InventoryItemWin;
            if (cell != null) return cell;
            for (uint i = 0; i < 128 && budget > 0; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null) break;
                cell = PickInventoryChild(child, mouse, depth + 1, ref budget);
                if (cell != null) return cell;
            }
            return null;
        }

        // The game tags every filled inventory cell with its stack, or with the object itself in an expanded stack.
        private static ulong InventoryGuid(InventoryItemWin window)
        {
            IInventoryItemStack stack = window.Tag as IInventoryItemStack;
            if (stack != null) return stack.Count > 0 ? stack.TopObject.Value : 0UL;
            return window.Tag is ObjectGuid ? ((ObjectGuid)window.Tag).Value : 0UL;
        }

        // Use the native description field for the enchantments alone.
        // An enchanted toy has no gem weight or sale price to display.
        private static void ShowCard(GameObject obj, string name, Vector2 mouse)
        {
            card = new RgmTooltip(obj.GetThumbnailKey(), name, String.Empty, details, 0f, 0);
            WindowBase panel = card.TooltipWindow;
            Text price = NativeLayouts.Find<Text>(panel, 98642434u);
            if (price != null) price.Visible = false;
            Text bodyText = NativeLayouts.Require<Text>(panel, 98642433u);
            Text title = NativeLayouts.Require<Text>(panel, 98642432u);
            Rect bounds = panel.Area, bodyArea = bodyText.Area;
            float padding = bodyArea.TopLeft.x;
            if (title.Area.BottomRight.y + 4f > bodyArea.TopLeft.y)
                bodyText.Position = new Vector2(padding, title.Area.BottomRight.y + 4f);
            bounds.Height = bodyText.Area.BottomRight.y + padding;
            panel.Area = bounds;
            IgnoreMouse(panel);
            Position(panel, mouse);
            panel.Visible = true;
        }

        // Preserve special item layouts, including gems, by extending the last native text.
        private static void Extend(WindowBase panel, Vector2 mouse)
        {
            Text bottom = null;
            for (uint i = 0; i < 128; i++)
            {
                WindowBase child = panel.GetChildByIndex(i);
                if (child == null) break;
                Text text = child as Text;
                if (text == null || !text.Visible || String.IsNullOrEmpty(text.Caption)) continue;
                if (bottom == null || text.Area.BottomRight.y > bottom.Area.BottomRight.y) bottom = text;
            }
            if (bottom == null) return;
            originalArea = panel.Area;
            lastArea = bottom.Area;
            originalText = bottom.Caption;
            wrap = bottom.WordWrap;
            attached = panel;
            last = bottom;
            Rect area = lastArea;
            area.Width = Math.Max(area.Width, originalArea.Width - 2f * area.TopLeft.x);
            bottom.Area = area;
            bottom.WordWrap = Text.TextWrapModes.kTWOn;
            bottom.Caption = originalText + "\n\n" + details;
            bottom.AutoSize(true);
            Rect bounds = originalArea;
            bounds.Height += Math.Max(0f, bottom.Area.Height - lastArea.Height);
            panel.Area = bounds;
            Position(panel, mouse);
        }

        private static void Position(WindowBase window, Vector2 mouse)
        {
            WindowBase parent = window.Parent;
            WindowBase main = UIManager.GetUITopWindow();
            Vector2 position = parent.ScreenToWindow(mouse + new Vector2(15f, -15f));
            Vector2 lower = parent.ScreenToWindow(main.Parent.WindowToScreen(main.Area.TopLeft));
            Vector2 upper = parent.ScreenToWindow(main.Parent.WindowToScreen(main.Area.BottomRight));
            Rect area = window.Area;
            position.x = Math.Max(lower.x, Math.Min(position.x, upper.x - area.Width));
            position.y = Math.Max(lower.y, Math.Min(position.y, upper.y) - area.Height);
            window.Position = position;
        }

        private static void IgnoreMouse(WindowBase window)
        {
            if (window == null) return;
            window.IgnoreMouse = true;
            for (uint i = 0; i < 64; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null) break;
                IgnoreMouse(child);
            }
        }
        private static bool HasName(WindowBase window, string name, int depth, bool rich)
        {
            if (depth > 5) return false;
            Text text = window as Text;
            if (text != null && (MatchesName(text.Caption, name) || (rich && MatchesRichTitle(text.Caption, name)))) return true;
            for (uint i = 0; i < 64; i++)
            {
                WindowBase child = window.GetChildByIndex(i);
                if (child == null) break;
                if (child.Visible && HasName(child, name, depth + 1, rich)) return true;
            }
            return false;
        }

        internal static bool MatchesName(string caption, string name)
        {
            if (String.IsNullOrEmpty(caption) || String.IsNullOrEmpty(name)) return false;
            caption = Normalize(caption);
            name = Normalize(name);
            if (!caption.StartsWith(name, StringComparison.CurrentCultureIgnoreCase)) return false;
            return caption.Length == name.Length || Char.IsWhiteSpace(caption[name.Length])
                || caption[name.Length] == '(' || caption[name.Length] == '[' || caption[name.Length] == ':';
        }

        private static bool MatchesRichTitle(string caption, string name)
        {
            if (String.IsNullOrEmpty(caption) || String.IsNullOrEmpty(name)) return false;
            caption = Normalize(caption); name = Normalize(name);
            int offset = caption.Length - name.Length;
            return offset > 0 && Char.IsWhiteSpace(caption[offset - 1])
                && caption.EndsWith(name, StringComparison.CurrentCultureIgnoreCase);
        }

        private static string Normalize(string value)
        {
            return String.Join(" ", value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }

    }
}
