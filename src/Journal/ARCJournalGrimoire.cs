namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;

    // One row of the Grimoire; suppliers set only the optional fields they use.
    internal sealed class GrimoireEntry
    {
        internal readonly string Id;
        internal readonly string Name;
        internal readonly SpellCategory Category;
        internal readonly int Tier;
        internal readonly float Cost;
        internal readonly string Description;
        internal ResourceKey Icon;
        internal string ObjectType = String.Empty;
        internal GrimoireIngredient[] Ingredients = new GrimoireIngredient[0];
        internal AbilityDetails Details;
        // Left null, the cost is compared with the Sim's available power and the tier is not coloured.
        internal bool? Affordable;
        internal bool? TierUnlocked;

        internal GrimoireEntry(string id, string name, SpellCategory category, int tier, float cost, string description)
        {
            if (String.IsNullOrEmpty(id)) throw new ArgumentException("An entry needs a stable ID", "id");
            Id = id;
            Name = name ?? String.Empty;
            Category = category;
            Tier = tier;
            Cost = cost;
            Description = description ?? String.Empty;
        }

        internal string TierName { get { return Tier < 0 ? String.Empty : JournalText.Numeral(Tier + 1); } }
        internal string Duration { get { return Details == null ? String.Empty : Details.Duration; } }
        internal string Tooltip { get { return Details == null ? String.Empty : Details.Explain(Description); } }

        internal string CostText
        {
            get
            {
                if (float.IsNaN(Cost)) return JournalText.Get("Arcana.Common.UnavailableValue");
                string cost = MagicCostRules.Number(Cost);
                return Details == null || !Details.Upkeep.Active ? cost
                    : JournalText.Format("Arcana.Journal.Grimoire.Cost.Recurring", cost, MagicCostRules.Number(Details.Upkeep.Amount), MagicCostRules.Number(Details.Upkeep.Minutes));
            }
        }

        internal bool Same(GrimoireEntry other)
        {
            if (Id != other.Id || Name != other.Name || Tier != other.Tier || !Cost.Equals(other.Cost) || Description != other.Description
                || !Icon.Equals(other.Icon) || ObjectType != other.ObjectType || Affordable != other.Affordable || TierUnlocked != other.TierUnlocked
                || Ingredients.Length != other.Ingredients.Length || !AbilityDetails.Same(Details, other.Details)) return false;
            for (int i = 0; i < Ingredients.Length; i++)
                if (Ingredients[i].Id != other.Ingredients[i].Id || Ingredients[i].Name != other.Ingredients[i].Name || Ingredients[i].Owned != other.Ingredients[i].Owned) return false;
            return true;
        }
    }

    // What an ability does beyond its tier and cost, read by its supplier from the gameplay definition.
    internal sealed class AbilityDetails
    {
        internal string Duration = String.Empty;
        internal RecurringCost Upkeep;
        internal float CooldownHours;
        internal Rank? UnlockRank;
        internal Perk UnlockPerk;

        internal string Explain(string description)
        {
            if (Duration.Length != 0) description += "\n\n" + JournalText.Format("Arcana.Journal.Grimoire.Enchantment.Duration", Duration);
            if (Upkeep.Active) description += "\n\n" + JournalText.Format("Arcana.Journal.Grimoire.Cost.Upkeep", MagicCostRules.Number(Upkeep.Amount), MagicCostRules.Number(Upkeep.Minutes));
            return description;
        }

        internal static bool Same(AbilityDetails first, AbilityDetails second)
        {
            if (first == null || second == null) return first == second;
            return first.Duration == second.Duration && first.Upkeep.Amount == second.Upkeep.Amount && first.Upkeep.Minutes == second.Upkeep.Minutes && first.CooldownHours == second.CooldownHours
                && first.UnlockRank == second.UnlockRank && first.UnlockPerk == second.UnlockPerk;
        }

        internal static string Describe(string description, string effect)
        { return description + "\n\n" + JournalText.Format("Arcana.Journal.Grimoire.Enchantment.Effect", effect); }
        internal static string Describe(string prefix)
        { return Describe(JournalText.Get(prefix + ".Description"), JournalText.Get(prefix + ".Effect")); }
        internal static string Lasting(string name) { return JournalText.Get("Arcana.Ability.Duration." + name); }
        internal static string Hours(float hours) { return JournalText.Format("Arcana.Ability.Duration.Hours", MagicCostRules.Number(hours)); }
        internal static string Minutes(float minutes)
        { return minutes >= 60f ? Hours(minutes / 60f) : JournalText.Format("Arcana.Ability.Duration.Minutes", MagicCostRules.Number(minutes)); }
    }

    internal sealed class SPJournalGrimoire
    {
        internal const int CategoryCount = (int)SpellCategory.Enchantment + 1;
        internal const int VisibleRows = 15;
        private const int IngredientRows = 13;
        private const float IconSize = 26f;
        private const float IconGap = 8f;
        private const float HeaderHeight = 29f;
        private const float RowHeight = 30f;
        private const float ScrollWidth = 15f;
        private const float ScrollArrowHeight = 15f;
        private const float ScrollGap = 6f;
        private const float OutlineInset = 3f;
        private const float OutlineBottomExtra = 2f;
        private const float TabTop = WindowGeometry.ContentTop + 14f;
        private const float PaneTop = TabTop + 54f;
        private const float PaneHeight = HeaderHeight + VisibleRows * RowHeight + 3f;
        private const float DescriptionGap = 8f;
        private const float BottomPad = 12f;
        private const float DescriptionHeight = WindowGeometry.ContentBottom - BottomPad - (PaneTop + PaneHeight + DescriptionGap);
        private const int MaxDescriptionLength = 240;
        private const float DetailMetaGap = 16f;
        private const int WheelRows = 1;
        // Display order is independent of the stable category IDs used by the data providers.
        internal static readonly int[] CategoryOrder = {
            (int)SpellCategory.Spell, (int)SpellCategory.Charm, (int)SpellCategory.Curse,
            (int)SpellCategory.Ritual, (int)SpellCategory.Enchantment, (int)SpellCategory.Ability
        };
        private static readonly string[] Categories = {
            JournalText.Get("Arcana.Journal.Grimoire.Category.Spells"), JournalText.Get("Arcana.Journal.Grimoire.Category.Charms"),
            JournalText.Get("Arcana.Journal.Grimoire.Category.Curses"), JournalText.Get("Arcana.Journal.Grimoire.Category.Rituals"),
            JournalText.Get("Arcana.Journal.Grimoire.Category.Abilities"), JournalText.Get("Arcana.Journal.Grimoire.Category.Enchantments")
        };
        private static readonly string[] EmptyMessages = {
            JournalText.Get("Arcana.Journal.Grimoire.EmptyList.Spells"), JournalText.Get("Arcana.Journal.Grimoire.EmptyList.Charms"),
            JournalText.Get("Arcana.Journal.Grimoire.EmptyList.Curses"), JournalText.Get("Arcana.Journal.Grimoire.EmptyList.Rituals"),
            JournalText.Get("Arcana.Journal.Grimoire.EmptyList.Abilities"), JournalText.Get("Arcana.Journal.Grimoire.EmptyList.Enchantments")
        };
        private static readonly string[] SelectPrompts = {
            JournalText.Get("Arcana.Journal.Grimoire.Select.Spells"), JournalText.Get("Arcana.Journal.Grimoire.Select.Charms"),
            JournalText.Get("Arcana.Journal.Grimoire.Select.Curses"), JournalText.Get("Arcana.Journal.Grimoire.Select.Rituals"),
            JournalText.Get("Arcana.Journal.Grimoire.Select.Abilities"), JournalText.Get("Arcana.Journal.Grimoire.Select.Enchantments")
        };
        private static readonly string[] EmptyPrompts = {
            JournalText.Get("Arcana.Journal.Grimoire.EmptyDetails.Spells"), JournalText.Get("Arcana.Journal.Grimoire.EmptyDetails.Charms"),
            JournalText.Get("Arcana.Journal.Grimoire.EmptyDetails.Curses"), JournalText.Get("Arcana.Journal.Grimoire.EmptyDetails.Rituals"),
            JournalText.Get("Arcana.Journal.Grimoire.EmptyDetails.Abilities"), JournalText.Get("Arcana.Journal.Grimoire.EmptyDetails.Enchantments")
        };

        private static readonly float[] CaptionWidths = { 49f, 60f, 53f, 56f, 65f, 105f };
        private readonly float[] captionWidths = new float[CategoryCount];
        private static readonly Color ActiveTabColor = new Color(0xFFBBC6E2);
        private static readonly Color InactiveTabColor = new Color(0xFFA5C6E6);
        private static readonly Color TextColor = new Color(0xFF0B246E);
        private static readonly Color MutedColor = new Color(0xFF5F78A3);
        private static readonly Color AffordableColor = new Color(0xFF28763C);
        private static readonly Color UnaffordableColor = new Color(0xFFB32C35);
        private const uint EvenRowFill = 0x00000000;
        private const uint OddRowFill = 0x70D2EBF7;
        private const uint HoverRowFill = 0xFFD2EBF7;
        private const uint SelectedRowFill = 0xFFB5D9FA;
        private readonly SPJournalWindow journal;
        private readonly Button[] tabs = new Button[CategoryCount];
        private readonly Window[] icons = new Window[CategoryCount];
        private readonly Text[] captions = new Text[CategoryCount];
        private readonly SectionFrame tableFrame;
        private readonly Window listPanel;
        private readonly Window listBody;
        private readonly Window descriptionPanel;
        private readonly Window descriptionBody;
        private readonly Text descriptionName;
        private readonly Text descriptionMeta;
        private readonly Text descriptionCost;
        private readonly Text descriptionPrompt;
        private readonly Text descriptionText;
        private readonly Button[] sortButtons = new Button[5];
        private readonly Text[] headers = new Text[5];
        private readonly Window[] sortArrows = new Window[5];
        private readonly Window[] sortArrowsDown = new Window[5];
        private readonly Window[] rowBackgrounds = new Window[VisibleRows];
        private readonly Button[] rowButtons = new Button[VisibleRows];
        private readonly Text[] rowNames = new Text[VisibleRows];
        private readonly Text[] rowTiers = new Text[VisibleRows];
        private readonly Text[][] rowIngredients = new Text[VisibleRows][];
        private readonly Text[] inspectorIngredients = new Text[4];
        private readonly Text descriptionDuration;
        private readonly Text descriptionTierValue, descriptionCostValue, descriptionDurationValue;
        private readonly Text ingredientHeading;
        private UiAnimation ingredientRefresh;
        private int lastIngredientRefresh;
        private float ingredientColumnLeft, ingredientColumnWidth;
        private float inspectorIngredientLeft, inspectorIngredientWidth, inspectorIngredientTop;
        private float detailLeft, detailTop, detailWidth;
        private readonly Text[] rowTypes = new Text[VisibleRows];
        private readonly Text[] rowCosts = new Text[VisibleRows];
        private readonly Window scrollTrack;
        private readonly Button scrollThumb;
        private readonly Button upArrow;
        private readonly Button downArrow;
        private readonly Text emptyMessage;
        private readonly List<GrimoireEntry>[] entries = new List<GrimoireEntry>[CategoryCount];
        private readonly List<GrimoireEntry>[] sorted = new List<GrimoireEntry>[CategoryCount];
        private readonly int[] sortColumn = new int[CategoryCount];
        private readonly bool[] descending = new bool[CategoryCount];
        private readonly int[] scrollRow = new int[CategoryCount];
        private readonly string[] selectedIds = new string[CategoryCount];
        private int category;
        private TabFaces tabFaces;
        private bool visible;
        private bool laidOut;
        private bool ShowsIngredients { get { return HasIngredients(category); } }
        private int PageRows { get { return RowsForCategory(category); } }
        private static int RowsForCategory(int index)
        {
            return HasIngredients(index) ? IngredientRows : VisibleRows;
        }
        // Only this category has the Type and Ingredients columns.
        private static bool HasIngredients(int index) { return index == (int)SpellCategory.Enchantment; }
        private float scrollbarTop;
        private float scrollbarTravel;
        private float scrollbarThumbSize;
        private bool dragging;
        private float dragOffset;
        private float scrollbarLeft;
        private float rowsLeft;
        private float rowsTop;
        private float rowsWidth;
        private int hoverRow = -1;
        private bool hasAvailablePower;
        private float availablePower;

        internal event EventHandler EntriesChanged;

        internal Button[] Tabs { get { return tabs; } }

        internal int GetEntryCount(int index)
        {
            return index < 0 || index >= CategoryCount ? 0 : entries[index].Count;
        }

        internal UIImage GetCategoryIcon(int index)
        {
            if (index < 0 || index >= CategoryCount)
            {
                return null;
            }
            ImageDrawable drawable = icons[index].Drawable as ImageDrawable;
            return drawable == null ? null : drawable.Image;
        }

        internal void UseFaces(TabFaces faces)
        {
            tabFaces = faces;
            tabFaces.Show(category);
        }

        internal static SPJournalGrimoire Create(SPJournalWindow journal)
        {
            return new SPJournalGrimoire(journal);
        }

        private SPJournalGrimoire(SPJournalWindow journal)
        {
            this.journal = journal;
            for (int i = 0; i < CategoryCount; i++)
            {
                int index = i;
                entries[i] = new List<GrimoireEntry>();
                sorted[i] = new List<GrimoireEntry>();
                tabs[i] = journal.Button(NativeLayouts.GrimoireFirstTab + (uint)i, "",
                    0f, 0f, 100f, 39f, delegate { Select(index); });
                icons[i] = journal.Control<Window>(NativeLayouts.GrimoireFirstIcon + (uint)i);
                icons[i].IgnoreMouse = true;
                captions[i] = journal.Label(NativeLayouts.GrimoireFirstCaption + (uint)i,
                    Categories[i], 0f, 0f, CaptionWidths[i], 39f);
                captions[i].IgnoreMouse = true;
                captions[i].TextColor = TextColor;
                captions[i].AutoSize(false);
                float measured = captions[i].Area.Width;
                captionWidths[i] = measured > 1f ? (float)Math.Ceiling(measured) : CaptionWidths[i];
            }

            tableFrame = new SectionFrame(journal, NativeLayouts.GrimoireTableFrame);
            listPanel = journal.Control<Window>(NativeLayouts.GrimoireListPanel);
            listBody = journal.Control<Window>(NativeLayouts.GrimoireListBody);
            listBody.IgnoreMouse = true;
            descriptionPanel = journal.Control<Window>(NativeLayouts.GrimoireDescriptionPanel);
            descriptionPanel.IgnoreMouse = true;
            descriptionBody = journal.Control<Window>(NativeLayouts.GrimoireDescriptionBody);
            descriptionBody.IgnoreMouse = true;
            descriptionName = journal.Label(NativeLayouts.GrimoireDescriptionName, "", 0, 0, 100, 22);
            descriptionName.IgnoreMouse = true;
            descriptionName.TextColor = TextColor;
            descriptionMeta = journal.Label(NativeLayouts.GrimoireDescriptionMeta, "", 0, 0, 100, 18);
            descriptionMeta.IgnoreMouse = true;
            descriptionMeta.TextColor = MutedColor;
            descriptionCost = journal.Label(NativeLayouts.GrimoireDescriptionCost, "", 0, 0, 100, 18);
            descriptionCost.IgnoreMouse = true;
            descriptionCost.TextColor = MutedColor;
            descriptionPrompt = journal.Label(NativeLayouts.GrimoireDescriptionPrompt, "", 0, 0, 100, 22);
            descriptionPrompt.IgnoreMouse = true;
            descriptionPrompt.TextColor = MutedColor;
            descriptionText = journal.Label(NativeLayouts.GrimoireDescriptionText, "", 0, 0, 100, 56);
            descriptionText.IgnoreMouse = true;
            descriptionText.TextColor = TextColor;
            ingredientHeading = journal.Label(NativeLayouts.GrimoireDescriptionIngredients,
                JournalText.Get("Arcana.Journal.Grimoire.Details.Ingredients"), 0, 0, 100, 18);
            descriptionDuration = journal.Label(NativeLayouts.GrimoireDescriptionDuration, "", 0, 0, 350, 22);
            descriptionDuration.IgnoreMouse = true;
            descriptionDuration.TextColor = MutedColor;
            descriptionTierValue = journal.Label(NativeLayouts.GrimoireDescriptionTierValue, "", 0, 0, 100, 18);
            descriptionCostValue = journal.Label(NativeLayouts.GrimoireDescriptionCostValue, "", 0, 0, 100, 18);
            descriptionDurationValue = journal.Label(NativeLayouts.GrimoireDescriptionDurationValue, "", 0, 0, 100, 18);
            descriptionTierValue.IgnoreMouse = descriptionCostValue.IgnoreMouse = descriptionDurationValue.IgnoreMouse = true;
            ingredientHeading.IgnoreMouse = true;
            ingredientHeading.TextColor = MutedColor;
            for (int i = 0; i < 4; i++)
            {
                inspectorIngredients[i] = journal.Label(NativeLayouts.GrimoireFirstInspectorIngredient + (uint)i, "", 0, 0, 100, 18);
                inspectorIngredients[i].IgnoreMouse = true;
            }
            uint[] headerIds = { NativeLayouts.GrimoireListTitle,
                NativeLayouts.GrimoireTierHeader, NativeLayouts.GrimoireCostHeader, NativeLayouts.GrimoireTypeHeader, NativeLayouts.GrimoireIngredientsHeader };
            string[] titles = { JournalText.Get("Arcana.Journal.Grimoire.Column.Name"), JournalText.Get("Arcana.Journal.Grimoire.Column.Tier"), JournalText.Get("Arcana.Journal.Grimoire.Column.EnergyCost"), JournalText.Get("Arcana.Journal.Grimoire.Column.Type"), JournalText.Get("Arcana.Journal.Grimoire.Column.Ingredients") };
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                headers[i] = journal.Label(headerIds[i], titles[i], 0, 0, 100, HeaderHeight);
                headers[i].IgnoreMouse = true;
                headers[i].TextColor = TextColor;
                sortArrows[i] = journal.Control<Window>(i == 4 ? NativeLayouts.GrimoireIngredientsSortArrow : i == 3 ? NativeLayouts.GrimoireTypeSortArrow : NativeLayouts.GrimoireFirstSortArrow + (uint)i);
                sortArrows[i].IgnoreMouse = true;
                sortArrowsDown[i] = journal.Control<Window>(i == 4 ? NativeLayouts.GrimoireIngredientsSortDescending : i == 3 ? NativeLayouts.GrimoireTypeSortDescending : NativeLayouts.GrimoireFirstSortDescending + (uint)i);
                sortArrowsDown[i].IgnoreMouse = true;
                sortButtons[i] = journal.Button(i == 4 ? NativeLayouts.GrimoireIngredientsButton : i == 3 ? NativeLayouts.GrimoireTypeButton : NativeLayouts.GrimoireFirstColumnButton + (uint)i,
                    "", 0, 0, 100, HeaderHeight, delegate { SortBy(index); });
            }

            for (int i = 0; i < VisibleRows; i++)
            {
                int row = i;
                rowIngredients[i] = new Text[4];
                for (int ingredient = 0; ingredient < 4; ingredient++)
                {
                    rowIngredients[i][ingredient] = journal.Label(NativeLayouts.GrimoireFirstRowIngredient + (uint)(i * 4 + ingredient), "", 0, 0, 100, RowHeight);
                    rowIngredients[i][ingredient].IgnoreMouse = true;
                }
                uint id = NativeLayouts.GrimoireFirstRow + (uint)(i * 5);
                rowBackgrounds[i] = journal.Control<Window>(id);
                rowBackgrounds[i].IgnoreMouse = true;
                rowButtons[i] = journal.Button(id + 1, "", 0, 0, 100, RowHeight,
                    delegate { SelectRow(row); });
                rowButtons[i].MouseMove += delegate(WindowBase sender, UIMouseEventArgs args)
                {
                    SetHover(row);
                    args.Handled = true;
                };
                rowTypes[i] = journal.Label(NativeLayouts.GrimoireFirstRowType + (uint)i, "", 0, 0, 100, RowHeight);
                rowTypes[i].TextColor = TextColor;
                rowTypes[i].IgnoreMouse = true;
                rowNames[i] = journal.Label(id + 2, "", 0, 0, 100, RowHeight);
                rowTiers[i] = journal.Label(id + 3, "", 0, 0, 100, RowHeight);
                rowCosts[i] = journal.Label(id + 4, "", 0, 0, 100, RowHeight);
                rowNames[i].TextColor = TextColor;
                rowTiers[i].TextColor = TextColor;
                rowCosts[i].TextColor = TextColor;
                rowNames[i].IgnoreMouse = true;
                rowTiers[i].IgnoreMouse = true;
                rowCosts[i].IgnoreMouse = true;
            }
            scrollTrack = journal.Control<Window>(NativeLayouts.GrimoireScrollTrack);
            scrollTrack.IgnoreMouse = false;
            scrollThumb = journal.Button(NativeLayouts.GrimoireScrollThumb, "", 0, 0, ScrollWidth, 28,
                delegate {  });
            upArrow = journal.Button(NativeLayouts.GrimoireScrollUp, "", 0, 0, ScrollWidth, ScrollArrowHeight,
                delegate { ScrollBy(-1); });
            downArrow = journal.Button(NativeLayouts.GrimoireScrollDown, "", 0, 0, ScrollWidth, ScrollArrowHeight,
                delegate { ScrollBy(1); });
            emptyMessage = journal.Label(NativeLayouts.GrimoireEmptyList,
                EmptyMessages[0], 0, 0, 200, 40);
            emptyMessage.TextColor = TextColor;
            emptyMessage.IgnoreMouse = true;

            listPanel.MouseWheel += OnWheel;
            scrollTrack.MouseWheel += OnWheel;
            scrollThumb.MouseWheel += OnWheel;
            upArrow.MouseWheel += OnWheel;
            downArrow.MouseWheel += OnWheel;
            for (int i = 0; i < VisibleRows; i++)
                rowButtons[i].MouseWheel += OnWheel;
            scrollTrack.MouseDown += OnTrackDown;
            scrollThumb.MouseDown += OnThumbDown;
            scrollThumb.MouseMove += OnThumbMove;
            scrollThumb.MouseUp += OnThumbUp;
            journal.RootWindow.MouseUp += OnThumbUp;
            journal.RootWindow.MouseMove += OnRootMove;
            ingredientRefresh = new UiAnimation("Grimoire ingredient refresh", delegate(int elapsed)
            {
                if (!visible || !ShowsIngredients) return false;
                if (elapsed - lastIngredientRefresh >= 1000)
                {
                    lastIngredientRefresh = elapsed;
                    RefreshAffordability();
                }
                return true;
            }, delegate { });
            Select(0);
            Show(false);
        }

        internal void Reset()
        {
            for (int i = 0; i < CategoryCount; i++)
            {
                sortColumn[i] = 0;
                descending[i] = false;
                scrollRow[i] = 0;
                selectedIds[i] = null;
                entries[i].Clear();
            }
            for (int i = 0; i < CategoryCount; i++) SortEntries(i);
            EndDrag();
            Select(0);
        }

        internal void Populate(SimIdentity identity, SPJournalOccult occult)
        {
            List<GrimoireEntry> supplied = new List<GrimoireEntry>();
            try
            {
                if (occult != null) occult.AddEntries(identity, supplied);
            }
            finally
            {
                bool changed = false;
                for (int i = 0; i < CategoryCount; i++)
                {
                    List<GrimoireEntry> incoming = new List<GrimoireEntry>();
                    foreach (GrimoireEntry entry in supplied)
                        if ((int)entry.Category == i && !HasEntryWithId(incoming, entry.Id)) incoming.Add(entry);
                    changed |= Replace(i, incoming);
                }
                if (changed && EntriesChanged != null) EntriesChanged(this, EventArgs.Empty);
            }
        }

        private bool Replace(int index, List<GrimoireEntry> incoming)
        {
            List<GrimoireEntry> target = entries[index];
            if (SameEntries(target, incoming)) return false;
            target.Clear();
            target.AddRange(incoming);
            SortEntries(index);
            if (selectedIds[index] != null && !HasEntryWithId(sorted[index], selectedIds[index]))
                selectedIds[index] = null;
            if (index == category) RefreshRows();
            return true;
        }

        private static bool SameEntries(List<GrimoireEntry> current, List<GrimoireEntry> incoming)
        {
            if (current.Count != incoming.Count) return false;
            for (int i = 0; i < current.Count; i++)
                if (!current[i].Same(incoming[i])) return false;
            return true;
        }

        private void Select(int index)
        {
            if (index < 0 || index >= CategoryCount) return;
            category = index;
            hoverRow = -1;
            EndDrag();
            for (int i = 0; i < CategoryCount; i++)
            {
                tabs[i].Selected = i == index;
                tabs[i].ShadeColor = i == index ? ActiveTabColor : InactiveTabColor;
                tabs[i].Invalidate();
            }
            if (tabFaces != null) tabFaces.Show(index);
            if (laidOut) Layout();
            RefreshHeader();
            RefreshRows();
            UpdateIngredientPolling();
        }

        private void SortBy(int column)
        {
            if (!visible || column < 0 || column > 4 || (column >= 3 && !ShowsIngredients)) return;
            if (sortColumn[category] == column) descending[category] = !descending[category];
            else { sortColumn[category] = column; descending[category] = false; }
            SortEntries(category);
            int selectedPosition = FindId(sorted[category], selectedIds[category]);
            scrollRow[category] = selectedPosition < 0 ? 0 :
                Math.Min(selectedPosition, Math.Max(0, sorted[category].Count - PageRows));
            RefreshHeader();
            RefreshRows();
            UpdateIngredientPolling();
        }

        private static int FindId(List<GrimoireEntry> list, string id)
        {
            if (id == null) return -1;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == id) return i;
            return -1;
        }

        private static bool HasEntryWithId(List<GrimoireEntry> list, string id)
        {
            return FindId(list, id) >= 0;
        }

        private void SortEntries(int index)
        {
            List<GrimoireEntry> original = entries[index];
            List<GrimoireEntry> result = sorted[index];
            result.Clear();
            result.AddRange(original);
            int column = sortColumn[index];
            bool reverse = descending[index];
            Dictionary<string, int> order = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < original.Count; i++) order[original[i].Id] = i;
            result.Sort(delegate(GrimoireEntry first, GrimoireEntry second)
            {
                int comparison;
                if (column == 1) comparison = first.Tier.CompareTo(second.Tier);
                else if (column == 4) comparison = StringComparer.OrdinalIgnoreCase.Compare(IngredientText(first), IngredientText(second));
                else if (column == 3) comparison = StringComparer.OrdinalIgnoreCase.Compare(first.ObjectType, second.ObjectType);
                else if (column == 2) comparison = first.Cost.CompareTo(second.Cost);
                else comparison = StringComparer.OrdinalIgnoreCase.Compare(first.Name, second.Name);
                if (reverse) comparison = -comparison;
                return comparison != 0 ? comparison : order[first.Id].CompareTo(order[second.Id]);
            });
            int maxScroll = Math.Max(0, result.Count - RowsForCategory(index));
            scrollRow[index] = Math.Max(0, Math.Min(maxScroll, scrollRow[index]));
        }

        private void RefreshHeader()
        {
            for (int i = 0; i < 5; i++)
            {
                bool show = visible && (i < 3 || ShowsIngredients);
                headers[i].Visible = show;
                sortButtons[i].Visible = show;
                bool active = show && i == sortColumn[category];
                sortArrows[i].Visible = active && !descending[category];
                sortArrowsDown[i].Visible = active && descending[category];
            }
        }

        private void RefreshRows()
        {
            ReadAvailablePower();
            RefreshIngredientReadings();
            List<GrimoireEntry> items = sorted[category];
            int first = Math.Max(0, Math.Min(scrollRow[category], Math.Max(0, items.Count - PageRows)));
            scrollRow[category] = first;
            bool hasEntries = items.Count > 0;
            emptyMessage.Caption = EmptyMessages[category];
            emptyMessage.Visible = visible && !hasEntries;
            if (!visible) hoverRow = -1;
            for (int i = 0; i < VisibleRows; i++)
            {
                int index = first + i;
                bool show = visible && i < PageRows && index < items.Count;
                rowBackgrounds[i].Visible = show;
                rowButtons[i].Visible = show;
                rowNames[i].Visible = show;
                rowTiers[i].Visible = show;
                rowCosts[i].Visible = show;
                rowTypes[i].Visible = show && ShowsIngredients;
                PaintIngredients(rowIngredients[i], show ? items[index].Ingredients : null,
                    ingredientColumnLeft, rowsTop + i * RowHeight, ingredientColumnWidth, RowHeight, show && ShowsIngredients, true);
                if (!show) continue;
                GrimoireEntry entry = items[index];
                rowNames[i].Caption = entry.Name;
                rowTypes[i].Caption = entry.ObjectType;
                rowButtons[i].TooltipText = ShowsIngredients ? String.Empty : entry.Tooltip;
                rowTiers[i].Caption = entry.TierName;
                rowTiers[i].TextColor = ColorForTier(entry, TextColor);
                rowCosts[i].Caption = entry.CostText;
                rowCosts[i].TextColor = ColorForCost(entry);
                rowButtons[i].Selected = entry.Id == selectedIds[category];
                PaintRow(i);
            }
            RefreshDescription();
            RefreshScrollbar();
        }

        private void PaintRow(int slot)
        {
            List<GrimoireEntry> items = sorted[category];
            int index = scrollRow[category] + slot;
            if (slot < 0 || slot >= PageRows || index >= items.Count) return;
            uint fill = items[index].Id == selectedIds[category] ? SelectedRowFill
                : slot == hoverRow ? HoverRowFill
                : index % 2 == 0 ? EvenRowFill : OddRowFill;
            if (rowBackgrounds[slot].FillColor.ARGB != fill)
            {
                rowBackgrounds[slot].FillColor = new Color(fill);
                rowBackgrounds[slot].Invalidate();
            }
        }

        private void SetHover(int slot)
        {
            if (slot == hoverRow) return;
            int previous = hoverRow;
            hoverRow = slot;
            PaintRow(previous);
            PaintRow(slot);
        }

        private static string IngredientText(GrimoireEntry entry)
        {
            List<string> names = new List<string>();
            foreach (GrimoireIngredient ingredient in entry.Ingredients) names.Add(ingredient.Name);
            return string.Join(", ", names.ToArray());
        }

        private void RefreshIngredientReadings()
        {
            if (!visible || !ShowsIngredients) return;
            IngredientInventory inventory = IngredientInventory.Read(journal.CurrentActor);
            foreach (GrimoireEntry entry in entries[category])
            {
                string[] ids = new string[entry.Ingredients.Length];
                for (int i = 0; i < ids.Length; i++) ids[i] = entry.Ingredients[i].Id;
                entry.Ingredients = inventory.For(ids);
            }
        }

        private void PaintIngredients(Text[] labels, GrimoireIngredient[] ingredients,
            float left, float top, float width, float height, bool show, bool center)
        {
            float total = 0f;
            int count = ingredients == null ? 0 : Math.Min(labels.Length, ingredients.Length);
            float[] measured = new float[count];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].Visible = show && i < count;
                if (!show || i >= count) continue;
                labels[i].Caption = ingredients[i].Name + (i + 1 < count ? "," : "");
                labels[i].TextColor = ingredients[i].Owned ? AffordableColor : UnaffordableColor;
                journal.Place(labels[i], left, top, width, height);

                labels[i].AutoSize(false);
                measured[i] = labels[i].Area.Width / journal.LayoutScale + 2f;
                if (!(measured[i] > 2f) || float.IsInfinity(measured[i]) || float.IsNaN(measured[i]))
                    measured[i] = labels[i].Caption.Length * 6.5f + 2f;
                if (i + 1 < count) measured[i] += 4f;
                total += measured[i];
            }
            if (!show) return;
            float fit = total > width ? width / total : 1f;
            float x = left + (center ? Math.Max(0f, (width - total) / 2f) : 0f);
            for (int i = 0; i < count; i++)
            {
                float cellWidth = measured[i] * fit;
                journal.Place(labels[i], x, top, Math.Max(1f, cellWidth), height);
                x += cellWidth;
            }
        }

        private void UpdateIngredientPolling()
        {
            if (ingredientRefresh == null) return;
            if (visible && ShowsIngredients)
            {
                lastIngredientRefresh = 0;
                ingredientRefresh.Start();
            }
            else ingredientRefresh.Stop();
        }

        private float PlaceDetailPair(Text heading, Text value, float left)
        {
            journal.Place(heading, left, detailTop, detailWidth, 18f);
            heading.AutoSize(false);
            float headingWidth = Math.Max(1f, heading.Area.Width / journal.LayoutScale) + 5f;
            journal.Place(heading, left, detailTop, headingWidth, 18f);
            journal.Place(value, left + headingWidth, detailTop, detailWidth, 18f);
            value.AutoSize(false);
            float valueWidth = Math.Max(1f, value.Area.Width / journal.LayoutScale) + 2f;
            journal.Place(value, left + headingWidth, detailTop, valueWidth, 18f);
            return left + headingWidth + valueWidth + DetailMetaGap;
        }

        private void LayoutDescriptionMeta(GrimoireEntry entry)
        {
            if (entry == null) return;
            float left = detailLeft;
            if (!String.IsNullOrEmpty(entry.TierName)) left = PlaceDetailPair(descriptionMeta, descriptionTierValue, left);
            left = PlaceDetailPair(descriptionCost, descriptionCostValue, left);
            if (!String.IsNullOrEmpty(entry.Duration)) left = PlaceDetailPair(descriptionDuration, descriptionDurationValue, left);
            if (ShowsIngredients)
            {
                journal.Place(ingredientHeading, left, detailTop, detailWidth, 18f);
                ingredientHeading.AutoSize(false);
                float headingWidth = Math.Max(1f, ingredientHeading.Area.Width / journal.LayoutScale) + 5f;
                journal.Place(ingredientHeading, left, detailTop, headingWidth, 18f);
                inspectorIngredientLeft = left + headingWidth;
                inspectorIngredientTop = detailTop;
                inspectorIngredientWidth = Math.Max(1f, detailLeft + detailWidth - inspectorIngredientLeft);
            }
        }

        private void RefreshDescription()
        {
            int position = visible ? FindId(sorted[category], selectedIds[category]) : -1;
            GrimoireEntry entry = position < 0 ? null : sorted[category][position];
            descriptionName.Caption = entry == null ? String.Empty : entry.Name;
            descriptionMeta.Caption = JournalText.Get("Arcana.Journal.Grimoire.Details.TierLabel");
            descriptionTierValue.Caption = entry == null ? String.Empty : entry.TierName;
            descriptionTierValue.TextColor = entry == null ? MutedColor : ColorForTier(entry, MutedColor);
            descriptionCost.Caption = JournalText.Get("Arcana.Journal.Grimoire.Details.CostLabel");
            descriptionCostValue.Caption = entry == null ? String.Empty : entry.CostText;
            descriptionCostValue.TextColor = entry == null ? MutedColor : ColorForCost(entry);
            descriptionText.Caption = entry == null ? String.Empty
                : ShowsIngredients || category == (int)SpellCategory.Ability ? entry.Description : ShortenDescription(entry.Description);
            descriptionText.TooltipText = entry == null || ShowsIngredients ? String.Empty : entry.Tooltip;
            ingredientHeading.Visible = visible && ShowsIngredients && entry != null;
            descriptionDuration.Caption = JournalText.Get("Arcana.Journal.Grimoire.Details.DurationLabel");
            descriptionDuration.Visible = visible && entry != null && !String.IsNullOrEmpty(entry.Duration);
            descriptionDurationValue.Caption = entry == null ? String.Empty : entry.Duration;
            descriptionDurationValue.TextColor = AffordableColor;
            descriptionDurationValue.Visible = descriptionDuration.Visible;
            descriptionCostValue.Visible = visible && entry != null;
            descriptionTierValue.Visible = visible && entry != null && !String.IsNullOrEmpty(entry.TierName);
            LayoutDescriptionMeta(entry);
            PaintIngredients(inspectorIngredients, entry == null ? null : entry.Ingredients,
                inspectorIngredientLeft, inspectorIngredientTop, inspectorIngredientWidth, 18f, visible && ShowsIngredients && entry != null, false);
            bool hint = visible && entry == null;
            descriptionPrompt.Caption = sorted[category].Count == 0 ? EmptyPrompts[category] : SelectPrompts[category];
            descriptionPrompt.Visible = hint;
            descriptionName.Visible = visible && entry != null;
            descriptionMeta.Visible = visible && entry != null && !String.IsNullOrEmpty(entry.TierName);
            descriptionCost.Visible = visible && entry != null;
            descriptionText.Visible = visible && entry != null;
        }

        internal void RefreshAffordability()
        {
            if (!visible) return;
            ReadAvailablePower();
            RefreshIngredientReadings();
            List<GrimoireEntry> items = sorted[category];
            for (int i = 0; i < VisibleRows; i++)
            {
                int index = scrollRow[category] + i;
                if (index >= items.Count) break;
                rowCosts[i].TextColor = ColorForCost(items[index]);
                PaintIngredients(rowIngredients[i], items[index].Ingredients, ingredientColumnLeft,
                    rowsTop + i * RowHeight, ingredientColumnWidth, RowHeight, i < PageRows && ShowsIngredients, true);
            }
            RefreshDescription();
        }

        private void ReadAvailablePower()
        {
            hasAvailablePower = false;
            Sim actor = journal.CurrentActor;
            if (!MagicCasters.IsCaster(actor) || actor.Motives == null) return;
            availablePower = MagicCasters.AvailablePower(actor, MagicCasters.ReadRules(actor));
            hasAvailablePower = true;
        }

        private static Color ColorForTier(GrimoireEntry entry, Color neutral)
        {
            return !entry.TierUnlocked.HasValue ? neutral : entry.TierUnlocked.Value ? AffordableColor : UnaffordableColor;
        }

        private Color ColorForCost(GrimoireEntry entry)
        {
            if (entry.Affordable.HasValue) return entry.Affordable.Value ? AffordableColor : UnaffordableColor;
            if (!hasAvailablePower || float.IsNaN(entry.Cost)) return TextColor;
            return entry.Cost <= availablePower + 0.005f ? AffordableColor : UnaffordableColor;
        }

        private static string ShortenDescription(string text)
        {
            if (String.IsNullOrEmpty(text) || text.Length <= MaxDescriptionLength) return text ?? String.Empty;
            string ellipsis = JournalText.Get("Arcana.Common.Ellipsis");
            return text.Substring(0, Math.Max(0, MaxDescriptionLength - ellipsis.Length)) + ellipsis;
        }

        private void OnRootMove(WindowBase sender, UIMouseEventArgs args)
        {
            if (hoverRow < 0) return;
            float x, y;
            if (journal.TryGetCursor(out x, out y))
            {
                float top = rowsTop + hoverRow * RowHeight;
                if (x >= rowsLeft && x < rowsLeft + rowsWidth && y >= top && y < top + RowHeight) return;
            }
            SetHover(-1);
        }

        private void SelectRow(int row)
        {
            int index = scrollRow[category] + row;
            if (index < 0 || index >= sorted[category].Count) return;
            selectedIds[category] = sorted[category][index].Id;
            RefreshRows();
        }

        private void ScrollBy(int delta)
        {
            int maxScroll = Math.Max(0, sorted[category].Count - PageRows);
            scrollRow[category] = Math.Max(0, Math.Min(maxScroll, scrollRow[category] + delta));
            RefreshRows();
        }

        private void RefreshScrollbar()
        {
            int max = GetMaxScroll();
            bool scrollable = visible && max > 0;
            scrollTrack.Visible = scrollable;
            upArrow.Visible = scrollable;
            downArrow.Visible = scrollable;
            scrollThumb.Visible = scrollable;
            upArrow.Enabled = scrollable && scrollRow[category] > 0;
            downArrow.Enabled = scrollable && scrollRow[category] < max;
            SPJournalBaseLayout.TintArrow(upArrow, upArrow.Enabled);
            SPJournalBaseLayout.TintArrow(downArrow, downArrow.Enabled);
            if (!scrollable)
            {
                EndDrag();
                return;
            }
            float trackHeight = PageRows * RowHeight - 2f * ScrollArrowHeight;
            scrollbarThumbSize = Math.Max(24f, trackHeight * PageRows / (float)sorted[category].Count);
            scrollbarTravel = Math.Max(1f, trackHeight - scrollbarThumbSize);
            journal.Place(scrollThumb, scrollbarLeft, GetThumbTop(max), ScrollWidth, scrollbarThumbSize);
        }

        private void OnWheel(WindowBase sender, UIMouseEventArgs args)
        {
            int delta = args.MouseWheelDelta;
            if (!visible || dragging || delta == 0) return;
            ScrollBy(delta > 0 ? -WheelRows : WheelRows);
            args.Handled = true;
        }

        private void OnThumbDown(WindowBase sender, UIMouseEventArgs args)
        {
            float y;
            if (!visible || !journal.TryGetCursorY(out y)) return;
            dragging = true;
            dragOffset = y - GetThumbTop(GetMaxScroll());
            UIManager.SetCaptureTarget(InputContext.kICMouse, scrollThumb);
            args.Handled = true;
        }

        private void OnTrackDown(WindowBase sender, UIMouseEventArgs args)
        {
            float y;
            if (!visible || dragging || GetMaxScroll() == 0 || !journal.TryGetCursorY(out y)) return;
            ScrollBy(y < GetThumbTop(GetMaxScroll()) ? -PageRows : PageRows);
            args.Handled = true;
        }

        private void OnThumbMove(WindowBase sender, UIMouseEventArgs args)
        {
            float y;
            if (!dragging) return;
            if (!visible || UIManager.GetCaptureTarget(InputContext.kICMouse) != scrollThumb)
            {
                dragging = false;
                return;
            }
            if (!journal.TryGetCursorY(out y)) return;
            int max = GetMaxScroll();
            float fraction = (y - dragOffset - scrollbarTop - ScrollArrowHeight) / scrollbarTravel;
            int target = Math.Max(0, Math.Min(max, (int)Math.Round(fraction * max)));
            if (target != scrollRow[category])
            {
                scrollRow[category] = target;
                RefreshRows();
            }
            args.Handled = true;
        }

        private void OnThumbUp(WindowBase sender, UIMouseEventArgs args)
        {
            EndDrag();
        }

        private void EndDrag()
        {
            if (!dragging) return;
            dragging = false;
            if (scrollThumb != null && !scrollThumb.Disposed)
                UIManager.ReleaseCapture(InputContext.kICMouse, scrollThumb);
        }

        internal void Release()
        {
            EndDrag();
            if (ingredientRefresh != null) ingredientRefresh.Stop();
        }

        private int GetMaxScroll()
        {
            return Math.Max(0, sorted[category].Count - PageRows);
        }

        private float GetThumbTop(int max)
        {
            return scrollbarTop + ScrollArrowHeight +
                scrollbarTravel * scrollRow[category] / (float)Math.Max(1, max);
        }

        internal void Show(bool show)
        {
            visible = show;
            for (int i = 0; i < CategoryCount; i++)
            {
                tabs[i].Visible = show;
                icons[i].Visible = show;
                captions[i].Visible = show;
            }
            tableFrame.Show(show);
            listPanel.Visible = show;
            listBody.Visible = show;
            descriptionPanel.Visible = show;
            descriptionBody.Visible = show;
            descriptionName.Visible = show;
            descriptionText.Visible = show;
            descriptionMeta.Visible = false;
            descriptionCost.Visible = false;
            descriptionPrompt.Visible = false;
            for (int i = 0; i < 5; i++)
            {
                headers[i].Visible = show;
                sortButtons[i].Visible = show;
            }
            RefreshHeader();
            RefreshRows();
            UpdateIngredientPolling();
        }

        internal void Layout()
        {
            laidOut = true;
            const float margin = WindowGeometry.ContentLeft + WindowGeometry.ContentInset;
            const float gap = 8f;
            float paneWidth = WindowGeometry.ContentWidth - 2f * WindowGeometry.ContentInset;
            float tabWidth = (paneWidth - (CategoryCount - 1) * gap) / CategoryCount;
            for (int position = 0; position < CategoryCount; position++)
            {
                int i = CategoryOrder[position];
                float x = margin + position * (tabWidth + gap);
                journal.Place(tabs[i], x, TabTop, tabWidth, 39f);
                float captionWidth = Math.Min(captionWidths[i], tabWidth - IconSize - IconGap - 8f);
                float combined = IconSize + IconGap + captionWidth;
                float groupX = x + (tabWidth - combined) / 2f;
                journal.Place(icons[i], groupX, TabTop + 6.5f, IconSize, IconSize);
                journal.Place(captions[i], groupX + IconSize + IconGap,
                    TabTop, captionWidth, 39f);
            }
            float paneHeight = PaneHeight - (VisibleRows - PageRows) * RowHeight;
            float descriptionHeight = DescriptionHeight + (VisibleRows - PageRows) * RowHeight;
            float headY = PaneTop;
            float listTop = headY;
            float bodyTop = headY + HeaderHeight - 1f;
            float tableWidth = paneWidth - ScrollWidth - ScrollGap;
            float outlineLeft = margin - OutlineInset;
            float outlineWidth = tableWidth + 2f * OutlineInset;
            float outlineHeight = PaneTop + paneHeight + OutlineBottomExtra - listTop;
            journal.Place(listPanel, outlineLeft, listTop, outlineWidth, outlineHeight);
            journal.Place(listBody, outlineLeft + 1f, bodyTop, outlineWidth - 2f, PaneTop + paneHeight + OutlineBottomExtra - bodyTop - 1f);

            float headerX = margin;
            tableFrame.Place(NativeLayouts.Box(outlineLeft, listTop, outlineWidth, outlineHeight),
                NativeLayouts.Box(headerX, headY + 1f, tableWidth, HeaderHeight - 1f), journal.LayoutScale);
            scrollbarLeft = margin + paneWidth - ScrollWidth;
            float usableWidth = tableWidth;
            float typeWidth = ShowsIngredients ? usableWidth * 0.11f : 0f;
            float ingredientsWidth = ShowsIngredients ? usableWidth * 0.39f : 0f;
            float nameWidth = usableWidth * (ShowsIngredients ? 0.25f : 0.57f);
            float tierWidth = usableWidth * (ShowsIngredients ? 0.12f : 0.20f);
            float costWidth = usableWidth - nameWidth - tierWidth - typeWidth - ingredientsWidth;
            float[] starts = { headerX, headerX + nameWidth + typeWidth, headerX + nameWidth + typeWidth + tierWidth, headerX + nameWidth, headerX + nameWidth + typeWidth + tierWidth + costWidth };
            float[] widths = { nameWidth, tierWidth, costWidth, typeWidth, ingredientsWidth };
            ingredientColumnLeft = starts[4] + 4f;
            ingredientColumnWidth = Math.Max(1f, ingredientsWidth - 8f);
            for (int i = 0; i < 5; i++)
            {
                if (i >= 3 && !ShowsIngredients) continue;
                float cellWidth = widths[i];
                journal.Place(sortButtons[i], starts[i], headY, cellWidth, HeaderHeight);
                journal.Place(headers[i], starts[i], headY, cellWidth, HeaderHeight);
                journal.Place(sortArrows[i], starts[i], headY, cellWidth - 3f, HeaderHeight);
                journal.Place(sortArrowsDown[i], starts[i], headY, cellWidth - 3f, HeaderHeight);
            }
            float rowsY = headY + HeaderHeight;
            rowsLeft = headerX + 1f;
            rowsTop = rowsY;
            rowsWidth = usableWidth - 2f;
            for (int i = 0; i < VisibleRows; i++)
            {
                float y = rowsY + i * RowHeight;
                journal.Place(rowBackgrounds[i], rowsLeft, y, rowsWidth, RowHeight);
                journal.Place(rowButtons[i], rowsLeft, y, rowsWidth, RowHeight);
                journal.Place(rowNames[i], headerX + 4f, y, nameWidth - 8f, RowHeight);
                journal.Place(rowTypes[i], starts[3], y, Math.Max(1f, typeWidth), RowHeight);
                journal.Place(rowTiers[i], starts[1], y, tierWidth, RowHeight);
                journal.Place(rowCosts[i], starts[2], y, costWidth, RowHeight);
            }
            scrollbarTop = rowsY;
            float downY = rowsY + PageRows * RowHeight - ScrollArrowHeight;
            journal.Place(upArrow, scrollbarLeft, rowsY, ScrollWidth, ScrollArrowHeight);
            journal.Place(scrollTrack, scrollbarLeft, rowsY + ScrollArrowHeight,
                ScrollWidth, PageRows * RowHeight - 2f * ScrollArrowHeight);
            journal.Place(downArrow, scrollbarLeft, downY, ScrollWidth, ScrollArrowHeight);
            journal.Place(emptyMessage, headerX + 5f,
                rowsY + (PageRows * RowHeight - 40f) / 2f,
                nameWidth - 10f, 40f);

            float descriptionTop = PaneTop + paneHeight + DescriptionGap;
            journal.Place(descriptionPanel, outlineLeft, descriptionTop, outlineWidth, descriptionHeight);
            journal.Place(descriptionBody, outlineLeft + 1f, descriptionTop + 1f, outlineWidth - 2f, descriptionHeight - 2f);
            journal.Place(descriptionName, margin + 14f, descriptionTop + 8f, tableWidth - 28f, 22f);
            detailLeft = margin + 14f;
            detailTop = descriptionTop + 32f;
            detailWidth = tableWidth - 28f;
            journal.Place(descriptionText, margin + 14f, descriptionTop + 56f, tableWidth - 28f, descriptionHeight - 64f);
            journal.Place(descriptionPrompt, margin + 14f, descriptionTop, tableWidth - 28f, descriptionHeight);
            RefreshRows();
        }
    }
}
