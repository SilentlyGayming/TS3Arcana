namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;

    internal enum PageSlot
    {
        RankTrack = 0, RankFill = 1, PointsHelp = 6, Points = 7,
        PointsIcon = 8, PointsValue = 9, PointsHelpOuter = 10,
        PowersPanel = 11, UltimateStar = 12, Pending = 14,
        RankSparkClip = 40, RankSparkTipClip = 64, SelectionOverlay = 119
    }

    internal static class PowerLayout
    {
        internal const float TileSize = 84f;
        internal const float IconSize = 64f;
        internal const float IconTop = 4f;
        internal const float BandTop = IconTop + IconSize + 2f;
        internal const float BandHeight = 18f;
        internal const float CellHeight = BandTop + BandHeight + 2f;
        internal const float PitchX = 140f;
        internal const float PitchY = 114f;
        internal const float GridTop = 178f;
        internal const int ConnectionSlots = 64;

        internal const float RankMarker = 40f;
        internal const float StarSize = 22f;
        internal const float RankTrackWidth = 13f;
        internal const float PanelTop = WindowGeometry.ContentTop;
        internal const float PanelBottom = WindowGeometry.ContentBottom;
        internal const float PowersPanelLeft = WindowGeometry.ContentLeft;
        internal const float PowersPanelRight = WindowGeometry.ContentRight;

        internal const float CostIconSize = 16f;
        internal const float CostGap = 3f;
        internal const float CostDigitWidth = 8f;
        internal const float FooterIconSize = 22f;
        internal const float FooterLabelGap = 16f;
        internal const float FooterValueGap = 6f;
        internal const float PendingLeftGap = 44f;
        internal const float PendingWidth = 140f;
        internal const float CaptionWidth = 110f;
        internal const float CostGroupWidth = CostIconSize + CostGap + CostDigitWidth;

        internal const int NotchesPerRank = 2;
        internal const int NotchSlot = 16;
        internal const float NotchWidth = 10f;
        internal const float NotchHeight = 4f;

        internal const float CounterWidth = 38f;
        internal const float CounterHeight = 20f;

        internal const float FooterHeight = 44f;
        internal const float FooterTop = PanelBottom + 8f;
        internal const float HelpSize = 44f;
        internal const float HelpDiscSize = 31f;
        internal const float HelpOffsetX = 12f;
        internal const float HelpGlyphShiftX = 1f;
        internal const float HelpGlyphShiftY = 2.3f;
        internal const float HelpRaise = 6.5f;
        internal const float FooterIconRaise = 1.5f;
        internal const float HelpGap = 14f;
        internal const float PointsLeft = PowersPanelLeft;

        private const int TopRank = PerkProgression.RankCount - 1;

        internal const int Rows = PerkProgression.RankCount + 1;
        internal const int UltimateRow = 0;
        internal const float RankBarOffset = 90f;
        internal const float BranchPitch = 300f;
        internal const float LineWidth = 3f;
        internal const float TreeCenter = (WindowGeometry.ContentLeft + WindowGeometry.ContentRight + RankBarOffset + RankMarker / 2f) / 2f;
        internal const float LanesLeft = TreeCenter - (3f * PitchX + TileSize) / 2f;

        internal static float LaneX(float lane) { return (float)Math.Round(LanesLeft + lane * PitchX); }
        internal static float RowY(int row) { return GridTop + row * PitchY; }
        internal static int RankRow(int rank) { return Rows - 1 - rank; }
        internal static int RowOf(PerkSlot slot) { return slot.Ultimate ? UltimateRow : RankRow((int)slot.Rank); }
        internal static float RankY(int row) { return RowY(row) + (CellHeight - RankMarker) / 2f; }
        internal static float NotchTop(int rank, int notch)
        {
            float upperBottom = RankY(RankRow(rank + 1)) + RankMarker;
            float lowerTop = RankY(RankRow(rank));
            float gaps = (lowerTop - upperBottom) - NotchesPerRank * NotchHeight;
            float gap = gaps * notch / (NotchesPerRank + 1);
            return (float)Math.Floor(upperBottom + gap + 0.5f) + (notch - 1) * NotchHeight;
        }
        internal static float RankFillFraction(int rank, float progress)
        {
            if (rank >= TopRank)
            {
                return 1f;
            }
            if (rank < 0)
            {
                return 0f;
            }

            float lowerCenter = RankY(RankRow(rank)) + RankMarker / 2f;
            float first = lowerCenter - (NotchTop(rank, 2) + NotchHeight / 2f);
            float second = lowerCenter - (NotchTop(rank, 1) + NotchHeight / 2f);
            float thirds = Math.Max(0f, Math.Min(1f, progress)) * 3f;
            float height = thirds < 1f ? first * thirds
                : thirds < 2f ? first + (second - first) * (thirds - 1f)
                : second + (PitchY - second) * (thirds - 2f);
            return (rank * PitchY + height) / RankTrackHeight;
        }

        internal static float RankBarCenter(float leftmostPerk) { return leftmostPerk - RankBarOffset; }
        internal static float RankTrackHeight { get { return RowY(RankRow(0)) - RowY(RankRow(TopRank)); } }
        // Ultimate is a display row, never part of the five-rank proficiency track.
        internal static float RankTrackTop { get { return RowY(RankRow(TopRank)) + CellHeight / 2f; } }
    }

    internal sealed class SPJournalPerks
    {
        private const uint FadedAlpha = 0x66000000;
        private const int MostFlights = 4;
        private static readonly Color LitIcon = new Color(0xFFFFFFFF);
        private static readonly Color FadedIcon = new Color(0x80A0A8B4);
        private static readonly Color UnaffordableCost = new Color(0xFFC02828);
        private static readonly Color PendingPlate = new Color(0xFFFFD4D0);
        private static readonly Color PendingText = new Color(0xFFD42020);
        private const uint FadedEdgeAlpha = 0x66000000;

        private readonly OccultTree tree;
        private readonly List<WindowBase> controls = new List<WindowBase>();
        private readonly Button[] tiles;
        private readonly Window[] icons;
        private readonly Window[] edges;
        private readonly UIImage[] iconImages;
        private readonly Text[] counts;
        private readonly Window[] counterPlates;
        private readonly Text[] costs;
        private readonly Window[] costPlates;
        private readonly Window[] costIcons;
        private readonly bool[] faded;
        private readonly bool[] unaffordableCost;
        private readonly bool[] pending;
        private readonly Button[] ranks;
        private readonly bool ultimateRow;
        private readonly Text pointsValue;
        private readonly Text pendingText;
        private readonly Window progressTrack;
        private readonly Window progressFill;
        private readonly RankGlitter glitter;
        private readonly PerkFeedback feedback;

        private PowerSelection selection;
        private Color ink;
        private Color costShade;
        private Color plateShade;
        private bool styled;
        private bool visible = true;
        private bool repaintQueued;

        internal static SPJournalPerks Create(SPJournalWindow journal, OccultTree tree)
        {
            return journal.HasControl(tree.Id(PageControl.Page, (int)PageSlot.RankTrack)) ? new SPJournalPerks(journal, tree) : null;
        }

        internal OccultTree Tree { get { return tree; } }

        private SPJournalPerks(SPJournalWindow journal, OccultTree tree)
        {
            this.tree = tree;
            int perks = tree.Perks.Length;
            tiles = new Button[perks];
            icons = new Window[perks];
            edges = new Window[perks];
            iconImages = new UIImage[perks];
            counts = new Text[perks];
            counterPlates = new Window[perks];
            costs = new Text[perks];
            costPlates = new Window[perks];
            costIcons = new Window[perks];
            faded = new bool[perks];
            unaffordableCost = new bool[perks];
            pending = new bool[perks];
            ranks = new Button[tree.RankNames.Length];
            ultimateRow = tree.HasUltimateRow;

            progressTrack = Add(journal.Control<Window>(Slot(PageSlot.RankTrack)));
            progressFill = Add(journal.Control<Window>(Slot(PageSlot.RankFill)));
            glitter = new RankGlitter(journal.Control<Window>(Slot(PageSlot.RankSparkClip)),
                journal.Control<Window>(Slot(PageSlot.RankSparkTipClip)));
            float leftmost = PowerLayout.LanesLeft;
            if (perks > 0)
            {
                leftmost = float.MaxValue;
                foreach (Perk column in tree.Perks)
                {
                    leftmost = Math.Min(leftmost, PowerLayout.LaneX(column.Lane));
                }
            }
            float barCenter = PowerLayout.RankBarCenter(leftmost);
            journal.Place(progressTrack, barCenter - PowerLayout.RankTrackWidth / 2f,
                PowerLayout.RankTrackTop, PowerLayout.RankTrackWidth, PowerLayout.RankTrackHeight);
            for (int rank = 0; rank < ranks.Length - 1; rank++)
            {
                for (int notch = 1; notch <= PowerLayout.NotchesPerRank; notch++)
                {
                    int first = PowerLayout.NotchSlot + (rank * PowerLayout.NotchesPerRank + notch - 1) * 3;
                    float left = barCenter - PowerLayout.NotchWidth / 2f;
                    float top = PowerLayout.NotchTop(rank, notch);
                    float row = PowerLayout.NotchHeight / 4f;
                    journal.Place(Add(journal.Control<Window>(tree.Id(PageControl.Page, first))),
                        left + 1f, top, PowerLayout.NotchWidth - 2f, row);
                    journal.Place(Add(journal.Control<Window>(tree.Id(PageControl.Page, first + 1))),
                        left, top + row, PowerLayout.NotchWidth, row * 2f);
                    journal.Place(Add(journal.Control<Window>(tree.Id(PageControl.Page, first + 2))),
                        left + 1f, top + row * 3f, PowerLayout.NotchWidth - 2f, row);
                }
            }
            journal.Place(Add(journal.Control<Window>(Slot(PageSlot.PowersPanel))), PowerLayout.PowersPanelLeft,
                PowerLayout.PanelTop, PowerLayout.PowersPanelRight - PowerLayout.PowersPanelLeft,
                PowerLayout.PanelBottom - PowerLayout.PanelTop);
            CreateConnections(journal);
            if (tree.Paths != null)
            {
                for (int i = 0; i < tree.Paths.Length; i++)
                {
                    PerkPath path = tree.Paths[i];
                    Add(journal.Label(tree.Id(PageControl.PathCaption, i), path.Name,
                        PerkCenter(path.Entry) - PowerLayout.BranchPitch / 2f, PowerLayout.PanelTop + 5f, PowerLayout.BranchPitch, 25f));
                }
            }

            for (int i = 0; i < ranks.Length; i++)
            {
                int rank = i;
                ranks[i] = Add(journal.Button(tree.Id(PageControl.RankMarker, i), JournalText.Numeral(i + 1), barCenter - PowerLayout.RankMarker / 2f,
                    PowerLayout.RankY(PowerLayout.RankRow(i)), PowerLayout.RankMarker, PowerLayout.RankMarker, delegate { }));
                if (tree.RankUnlocks != null)
                {
                    ranks[i].CreateTooltipCallbackFunction = delegate(Vector2 mouse, WindowBase window, ref Vector2 position)
                    {
                        return BuildRankTooltip(rank);
                    };
                }
            }

            if (ultimateRow)
            {
                float markerLeft = barCenter - PowerLayout.RankMarker / 2f;
                float markerTop = PowerLayout.RankY(PowerLayout.UltimateRow);
                Add(journal.Button(tree.Id(PageControl.RankMarker, ranks.Length), "", markerLeft, markerTop,
                    PowerLayout.RankMarker, PowerLayout.RankMarker, delegate { }));
                Window star = Add(journal.Control<Window>(Slot(PageSlot.UltimateStar)));
                star.IgnoreMouse = true;
                journal.Place(star, markerLeft + (PowerLayout.RankMarker - PowerLayout.StarSize) / 2f,
                    markerTop + (PowerLayout.RankMarker - PowerLayout.StarSize) / 2f, PowerLayout.StarSize, PowerLayout.StarSize);
            }

            for (int i = 0; i < perks; i++)
            {
                Perk perk = tree.Perks[i];
                float x = PowerLayout.LaneX(perk.Lane);
                float y = PowerLayout.RowY(PowerLayout.RowOf(perk));
                tiles[i] = Add(journal.Button(tree.Id(PageControl.Tile, i), "", x, y, PowerLayout.TileSize, PowerLayout.CellHeight,
                    delegate { StagePerk(perk); }));
                tiles[i].CreateTooltipCallbackFunction = TooltipFor(perk);
                Window edge = journal.Control<Window>(tree.Id(PageControl.Edge, i));
                if (perk.Face != 0)
                {
                    edges[i] = Add(edge);
                    journal.Place(edge, x, y, PowerLayout.TileSize, PowerLayout.CellHeight);
                    edge.ShadeColor = new Color(perk.Face);
                }
                else
                {
                    edge.Visible = false;
                }
                icons[i] = Add(journal.Control<Window>(tree.Id(PageControl.Icon, i)));
                journal.Place(icons[i], x + (PowerLayout.TileSize - PowerLayout.IconSize) / 2f, y + PowerLayout.IconTop,
                    PowerLayout.IconSize, PowerLayout.IconSize);
                float badgeLeft = perk.Tiers > 1 ? x + 2f : x + (PowerLayout.TileSize - PowerLayout.CounterWidth) / 2f;
                counts[i] = Add(journal.Label(tree.Id(PageControl.Counter, i), "", badgeLeft, y + 2f,
                    PowerLayout.CounterWidth, PowerLayout.CounterHeight));
                counterPlates[i] = Add(journal.Control<Window>(tree.Id(PageControl.CounterPlate, i)));
                journal.Place(counterPlates[i], badgeLeft, y + 2f, PowerLayout.CounterWidth, PowerLayout.CounterHeight);
                float top = y + PowerLayout.BandTop;
                costPlates[i] = Add(journal.Control<Window>(tree.Id(PageControl.CostPlate, i)));
                journal.Place(costPlates[i], x + 4f, top, PowerLayout.TileSize - 8f, PowerLayout.BandHeight);
                float groupLeft = x + (PowerLayout.TileSize - PowerLayout.CostGroupWidth) / 2f;
                costIcons[i] = Add(journal.Control<Window>(tree.Id(PageControl.CostIcon, i)));
                journal.Place(costIcons[i], groupLeft, top + 1f, PowerLayout.CostIconSize, PowerLayout.CostIconSize);
                float digitCenter = groupLeft + PowerLayout.CostIconSize + PowerLayout.CostGap + PowerLayout.CostDigitWidth / 2f;
                costs[i] = Add(journal.Label(tree.Id(PageControl.Cost, i), "", digitCenter - 11f, top,
                    22f, PowerLayout.BandHeight));
            }

            float pointsLeft = PowerLayout.PointsLeft;
            Window helpDisc = Add(journal.Control<Window>(Slot(PageSlot.PointsHelpOuter)));
            Text helpGlyph = Add(journal.Control<Text>(Slot(PageSlot.PointsHelp)));
            float helpLeft = pointsLeft + PowerLayout.HelpOffsetX;
            PlaceHelp(journal, helpDisc, helpLeft, PowerLayout.HelpDiscSize, 0f, 0f);
            PlaceHelp(journal, helpGlyph, helpLeft, PowerLayout.HelpDiscSize,
                PowerLayout.HelpGlyphShiftX, PowerLayout.HelpGlyphShiftY);
            helpGlyph.Caption = "?";
            helpGlyph.TooltipText = tree.PointsHelp;
            float captionLeft = pointsLeft + PowerLayout.HelpSize + PowerLayout.HelpGap;
            Add(journal.Label(Slot(PageSlot.Points), JournalText.Format("Arcana.Journal.Perks.PointsCaption", tree.PointsName), captionLeft - 28f,
                PowerLayout.FooterTop, PowerLayout.CaptionWidth + 28f, PowerLayout.FooterHeight));
            float iconLeft = captionLeft + PowerLayout.CaptionWidth + PowerLayout.FooterLabelGap;
            journal.Place(Add(journal.Control<Window>(Slot(PageSlot.PointsIcon))), iconLeft,
                PowerLayout.FooterTop + (PowerLayout.FooterHeight - PowerLayout.FooterIconSize) / 2f - PowerLayout.FooterIconRaise,
                PowerLayout.FooterIconSize, PowerLayout.FooterIconSize);
            pointsValue = Add(journal.Label(Slot(PageSlot.PointsValue), "", iconLeft + PowerLayout.FooterIconSize + PowerLayout.FooterValueGap,
                PowerLayout.FooterTop, 60f, PowerLayout.FooterHeight));
            pendingText = Add(journal.Label(Slot(PageSlot.Pending), "", iconLeft + PowerLayout.FooterIconSize + PowerLayout.FooterValueGap + PowerLayout.PendingLeftGap,
                PowerLayout.FooterTop, PowerLayout.PendingWidth, PowerLayout.FooterHeight));
            Window overlay = journal.Control<Window>(Slot(PageSlot.SelectionOverlay));
            journal.Place(overlay, 0f, 0f, WindowGeometry.Width, WindowGeometry.Height);
            feedback = new PerkFeedback(journal, overlay);
        }

        private static float PerkCenter(PerkSlot slot)
        {
            return PowerLayout.LaneX(slot.Lane) + PowerLayout.TileSize / 2f;
        }

        private void CreateConnections(SPJournalWindow journal)
        {
            if (tree.Connections == null && tree.Foundation == null) return;
            int slot = 0;
            if (tree.Connections != null)
            {
                foreach (PerkConnection connection in tree.Connections) Bracket(journal, ref slot, connection);
            }
            if (tree.Foundation != null) Foundation(journal, ref slot);
            for (int i = slot; i < PowerLayout.ConnectionSlots; i++)
                journal.Control<Window>(tree.Id(PageControl.Connection, i)).Visible = false;
        }

        private void Bracket(SPJournalWindow journal, ref int slot, PerkConnection connection)
        {
            float lower = PowerLayout.RowY(PowerLayout.RowOf(connection.Lower[0]));
            float upper = PowerLayout.RowY(PowerLayout.RowOf(connection.Upper[0])) + PowerLayout.CellHeight;
            float middle = (lower + upper) / 2f;
            float left = float.MaxValue;
            float right = float.MinValue;
            foreach (PerkSlot perk in connection.Lower)
            {
                float x = PerkCenter(perk);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                Line(journal, ref slot, x, middle, x, lower, connection.Color);
            }
            foreach (PerkSlot perk in connection.Upper)
            {
                float x = PerkCenter(perk);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                Line(journal, ref slot, x, upper, x, middle, connection.Color);
            }
            if (right > left) Line(journal, ref slot, left, middle, right, middle, connection.Color);
        }

        private void Foundation(SPJournalWindow journal, ref int slot)
        {
            PerkFoundation foundation = tree.Foundation;
            float lower = PowerLayout.RowY(PowerLayout.RowOf(foundation.Lower[0]));
            float upper = PowerLayout.RowY(PowerLayout.RowOf(foundation.Upper[0])) + PowerLayout.CellHeight;
            float middle = (lower + upper) / 2f;
            float half = PowerLayout.LineWidth / 2f;
            float left = float.MaxValue;
            float right = float.MinValue;
            foreach (PerkSlot perk in foundation.Lower)
            {
                float x = PerkCenter(perk);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                Bar(journal, ref slot, x - half, middle + half, PowerLayout.LineWidth, lower + half - (middle + half), tree.FoundationColor);
            }
            foreach (PerkSlot perk in foundation.Upper)
            {
                float x = PerkCenter(perk);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                Bar(journal, ref slot, x - half, upper - half, PowerLayout.LineWidth, middle - half - (upper - half), tree.FoundationColor);
            }
            Bar(journal, ref slot, left - half, middle - half, right - left + PowerLayout.LineWidth, PowerLayout.LineWidth, tree.FoundationColor);
        }

        private void Line(SPJournalWindow journal, ref int slot, float x1, float y1, float x2, float y2, uint color)
        {
            float half = PowerLayout.LineWidth / 2f;
            Bar(journal, ref slot, Math.Min(x1, x2) - half, Math.Min(y1, y2) - half,
                Math.Abs(x2 - x1) + PowerLayout.LineWidth, Math.Abs(y2 - y1) + PowerLayout.LineWidth, color);
        }

        private void Bar(SPJournalWindow journal, ref int slot, float x, float y, float width, float height, uint color)
        {
            if (slot >= PowerLayout.ConnectionSlots) throw new InvalidOperationException("Too many perk connection segments.");
            Window line = Add(journal.Control<Window>(tree.Id(PageControl.Connection, slot++)));
            journal.Place(line, x, y, width, height);
            line.FillColor = new Color(color);
        }

        private static void PlaceHelp(SPJournalWindow journal, WindowBase control, float left,
            float size, float xOffset, float yOffset)
        {
            journal.Place(control,
                left + (PowerLayout.HelpSize - size) / 2f + xOffset,
                PowerLayout.FooterTop + (PowerLayout.FooterHeight - size) / 2f + yOffset - PowerLayout.HelpRaise,
                size, size);
        }

        private uint Slot(PageSlot slot)
        {
            return tree.Id(PageControl.Page, (int)slot);
        }

        private T Add<T>(T control) where T : WindowBase
        {
            controls.Add(control);
            return control;
        }

        internal void Show(PowerSelection current)
        {
            if (selection != current)
            {
                selection = current;
                feedback.Hide();
            }

            bool show = current != null;
            bool revealed = show && !visible;
            if (visible != show)
            {
                visible = show;
                if (!show)
                {
                    StopAnimations();
                }
                foreach (WindowBase control in controls)
                {
                    control.Visible = show;
                }
            }
            if (visible)
            {
                Refresh();
            }
            if (revealed)
            {
                QueueRankLabelRepaint();
            }
        }

        private void QueueRankLabelRepaint()
        {
            if (repaintQueued)
            {
                return;
            }
            repaintQueued = true;
            JournalBootstrap.RunLater(delegate
            {
                repaintQueued = false;
                if (!visible)
                {
                    return;
                }
                foreach (Button rank in ranks)
                {
                    if (!rank.Disposed)
                    {
                        rank.Invalidate();
                    }
                }
            });
        }

        internal void Discard()
        {
            if (selection != null)
            {
                selection.DiscardStaged();
            }
        }

        internal bool Commit(bool celebrate)
        {
            if (selection == null)
            {
                return false;
            }

            List<Perk> staged = celebrate && visible ? StagedPerks() : null;
            if (!selection.Commit())
            {
                return false;
            }

            JournalBootstrap.RefreshPerkPoints();
            if (staged != null)
            {
                Celebrate(staged);
            }
            return true;
        }

        private List<Perk> StagedPerks()
        {
            List<Perk> staged = new List<Perk>();
            foreach (Perk perk in tree.Perks)
            {
                if (selection.Staged(perk) > 0)
                {
                    staged.Add(perk);
                }
            }
            return staged;
        }

        private void Celebrate(List<Perk> bought)
        {
            Vector2 target;
            if (!JournalBootstrap.TryButtonCenter(out target))
            {
                return;
            }

            int flights = Math.Min(bought.Count, MostFlights);
            for (int i = 0; i < flights; i++)
            {
                Window icon = icons[bought[i].Index];
                ImageDrawable image = icon.Drawable as ImageDrawable;
                if (image == null)
                {
                    continue;
                }
                Rect area = icon.Area;
                PurchaseEffect.Fly(image.Image, icon.WindowToScreen(new Vector2(area.Width / 2f, area.Height / 2f)), target);
            }
        }

        internal UIImage PerkIcon(Perk perk)
        {
            if (perk.Index < 0 || perk.Index >= icons.Length)
            {
                return null;
            }
            if (iconImages[perk.Index] == null)
            {
                ImageDrawable image = icons[perk.Index].Drawable as ImageDrawable;
                iconImages[perk.Index] = image == null ? null : image.Image;
            }
            return iconImages[perk.Index];
        }

        internal void StopAnimations()
        {
            glitter.Stop();
            feedback.Hide();
        }

        internal void Release()
        {
            glitter.Stop();
            feedback.Release();
        }

        private void StagePerk(Perk perk)
        {
            if (selection != null && selection.StageNext(perk))
            {
                Refresh();
                JournalBootstrap.RefreshPerkPoints();
                feedback.Play(tiles[perk.Index]);
            }
        }

        internal void RefreshProgress()
        {
            if (!visible || selection == null)
            {
                return;
            }

            Rect track = progressTrack.Area;
            float inset = track.Width / 8f;
            float fill = selection.Available
                ? PowerLayout.RankFillFraction((int)selection.Rank, selection.RankProgress)
                : 0f;
            float height = (track.Height - 2f * inset) * fill;
            float bottom = track.BottomRight.y - inset;
            progressFill.Area = NativeLayouts.Box(track.TopLeft.x + inset, bottom - height,
                track.Width - 2f * inset, height);
            progressFill.Visible = height > 0f;
            glitter.SetFill(progressFill.Area, track);
        }

        private void Refresh()
        {
            RefreshProgress();
            for (int i = 0; i < ranks.Length; i++)
            {
                ranks[i].Selected = selection.Available && i <= (int)selection.Rank;
                if (tree.RankUnlocks == null)
                {
                    ranks[i].TooltipText = RankTooltipTitle(i);
                }
            }

            if (!styled)
            {
                ink = costs[0].TextColor;
                costShade = costIcons[0].ShadeColor;
                plateShade = counterPlates[0].ShadeColor;
            }
            for (int i = 0; i < tiles.Length; i++)
            {
                Perk perk = tree.Perks[i];
                int tier = selection.Tier(perk);
                bool open = tier > 0 || selection.CanStage(perk);
                tiles[i].Enabled = open;
                tiles[i].Selected = tier > 0;
                SetEdge(i, perk, !open);
                SetPerkFaded(i, !open, selection.ShortOnPoints(perk));
                bool staged = selection.Staged(perk) > 0;
                SetPending(i, staged);
                Color badgeColor = staged ? PendingText : (faded[i] ? GetFadedColor(ink) : ink);
                if (counts[i].TextColor.ARGB != badgeColor.ARGB)
                {
                    counts[i].TextColor = badgeColor;
                    counts[i].Invalidate();
                }
                counts[i].Caption = perk.Tiers > 1 ? JournalText.Format("Arcana.Common.CompactRatio", tier, perk.Tiers) : (staged ? "+1" : "");
                counterPlates[i].Visible = perk.Tiers > 1 || staged;
                bool upgradable = tier < perk.Tiers;
                costs[i].Caption = upgradable ? perk.Costs[tier].ToString() : "";
                costPlates[i].Visible = upgradable;
                costIcons[i].Visible = upgradable;
            }
            styled = true;

            pointsValue.Caption = selection.PowerPointsLeft.ToString();
            int waiting = selection.PendingCount;
            pendingText.Caption = waiting > 0 ? JournalText.Format("Arcana.Journal.Perks.Pending", waiting) : "";
            pendingText.Visible = visible && waiting > 0;
        }

        private void SetEdge(int index, Perk perk, bool fade)
        {
            if (edges[index] == null)
            {
                return;
            }
            uint wanted = fade ? (perk.Face & 0x00FFFFFF) | FadedEdgeAlpha : perk.Face;
            if (edges[index].ShadeColor.ARGB != wanted)
            {
                edges[index].ShadeColor = new Color(wanted);
                edges[index].Invalidate();
            }
        }

        private void SetPending(int index, bool staged)
        {
            if (styled && pending[index] == staged)
            {
                return;
            }
            pending[index] = staged;
            counterPlates[index].ShadeColor = staged ? PendingPlate : plateShade;
            counterPlates[index].Invalidate();
        }

        private void SetPerkFaded(int index, bool fade, bool unaffordable)
        {
            if (styled && faded[index] == fade && unaffordableCost[index] == unaffordable)
            {
                return;
            }
            faded[index] = fade;
            unaffordableCost[index] = unaffordable;
            icons[index].ShadeColor = fade ? FadedIcon : LitIcon;
            icons[index].Invalidate();
            costIcons[index].ShadeColor = fade ? GetFadedColor(costShade) : costShade;
            costIcons[index].Invalidate();
            Color price = unaffordable ? UnaffordableCost : ink;
            costs[index].TextColor = fade ? GetFadedColor(price) : price;
            costs[index].Invalidate();
            counts[index].TextColor = fade ? GetFadedColor(ink) : ink;
            counts[index].Invalidate();
        }

        private static Color GetFadedColor(Color color)
        {
            return new Color((color.ARGB & 0x00FFFFFF) | FadedAlpha);
        }

        private string RankTooltipTitle(int rank)
        {
            string title = tree.RankTitle(rank);
            return selection != null && selection.Available && rank == (int)selection.Rank
                ? JournalText.Format("Arcana.Journal.Perks.CurrentRank", title) : title;
        }

        private Tooltip BuildRankTooltip(int rank)
        {
            return PerkTooltip.Create(RankTooltipTitle(rank), JournalText.Get("Arcana.Status.Label.MagicalProficiency"),
                tree.RankUnlocks(rank), null);
        }

        private WindowBase.CreateTooltipCallback TooltipFor(Perk perk)
        {
            return delegate(Vector2 mouse, WindowBase window, ref Vector2 position)
            {
                return BuildTooltip(perk);
            };
        }

        private Tooltip BuildTooltip(Perk perk)
        {
            if (selection == null)
            {
                return null;
            }

            string text = perk.Describe(selection.Tier(perk), selection.SimName);
            string requirement = selection.Requirement(perk);
            if (requirement != null)
            {
                text += "\n" + requirement;
            }
            return PerkTooltip.Create(perk.Name, perk.Tagline, text, ConflictLine(perk),
                tree.BenefitsFor(perk, selection.Tier(perk)));
        }

        private string ConflictLine(Perk perk)
        {
            Perk[] rivals = perk.Rivals;
            if (rivals.Length == 0)
            {
                return null;
            }
            if (selection.Tier(perk) == 0)
            {
                foreach (Perk other in rivals)
                {
                    if (selection.Acquired(other) > 0)
                    {
                        return JournalText.Format("Arcana.Journal.Perks.Conflict.Acquired", other.Name);
                    }
                }
                foreach (Perk other in rivals)
                {
                    if (selection.Staged(other) > 0)
                    {
                        return JournalText.Format("Arcana.Journal.Perks.Conflict.Selected", other.Name);
                    }
                }
            }
            string names = rivals[0].Name;
            for (int i = 1; i < rivals.Length; i++)
            {
                names += ", " + rivals[i].Name;
            }
            return JournalText.Format("Arcana.Journal.Perks.Conflict.Caption", names);
        }
    }

    internal struct TooltipModifier
    {
        internal readonly string Text;
        internal readonly bool Positive;
        internal readonly bool Neutral;
        internal readonly bool Nested;
        internal readonly bool Section;
        internal readonly int IndentLevel;
        internal readonly bool AlignWithPreviousValue;

        internal TooltipModifier(string text, bool positive) : this(text, positive, false)
        {
        }

        internal TooltipModifier(string text, bool positive, bool neutral) : this(text, positive, neutral, false)
        {
        }

        internal TooltipModifier(string text, bool positive, bool neutral, bool nested) : this(text, positive, neutral, nested, false)
        {
        }

        internal TooltipModifier(string text, bool positive, bool neutral, bool nested, bool section) : this(text, positive, neutral, nested, section, 2, false)
        {
        }

        internal TooltipModifier(string text, bool positive, bool neutral, bool nested, bool section, int nestedIndentLevel, bool alignWithPreviousValue)
        {
            Text = text;
            Positive = positive;
            Neutral = neutral;
            Nested = nested;
            Section = section;
            IndentLevel = section ? 0 : (nested ? nestedIndentLevel : 1);
            AlignWithPreviousValue = alignWithPreviousValue;
        }
    }

    internal sealed class PerkTooltip : Tooltip
    {
        private const uint TaglineColor = 0xFF2D8CD8;
        private const uint ConflictColor = 0xFFD03030;
        private const uint PositiveModifierColor = 0xFFA0E9AE;
        private const uint NegativeModifierColor = 0xFFFFA5A5;
        private const uint DarkPositiveModifierColor = 0xFF1D7038;
        private const uint DarkNegativeModifierColor = 0xFFAA273C;

        private const float TextWidth = 320f;
        private const float Padding = 10f;
        private const float TaglineGap = 2f;
        private const float BodyGap = 6f;
        private const float ConflictGap = 4f;
        private const float ModifierIndent = 14f;
        private const float ModifierGap = 2f;
        private const float SectionGap = 5f;

        private const uint TitleId = 0x53E00081;
        private const uint TaglineId = 0x53E00082;
        private const uint BodyId = 0x53E00083;
        private const uint ConflictId = 0x53E00084;
        private const uint FirstModifierId = 0x53E00085;

        private PerkTooltip()
            : base(NativeLayouts.PerkTooltip, NativeLayouts.RootExport)
        {
        }

        internal static Tooltip Create(string title, string tagline, string description, string conflict)
        {
            return Create(title, tagline, description, conflict, null);
        }

        internal static Tooltip Create(string title, string tagline, string description, string conflict, TooltipModifier[] modifiers)
        {
            PerkTooltip tooltip = null;
            try
            {
                tooltip = new PerkTooltip();
                if (tooltip.Fill(title, tagline, description, conflict, modifiers))
                {
                    return tooltip;
                }
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Building the perk tooltip", error);
            }

            Discard(tooltip);
            string text = title + "\n" + tagline + "\n\n" + description;
            if (modifiers != null)
            {
                foreach (TooltipModifier modifier in modifiers)
                {
                    text += (modifier.Section ? "\n\n" : "\n" + new string(' ', modifier.IndentLevel * 4)) + modifier.Text;
                }
            }
            return Plain(text + (string.IsNullOrEmpty(conflict) ? "" : "\n" + conflict));
        }

        private bool Fill(string title, string tagline, string description, string conflict, TooltipModifier[] modifiers)
        {
            Window root = TooltipWindow as Window;
            if (root == null)
            {
                return false;
            }

            Text name = root.GetChildByID(TitleId, true) as Text;
            Text line = root.GetChildByID(TaglineId, true) as Text;
            Text body = root.GetChildByID(BodyId, true) as Text;
            Text warning = root.GetChildByID(ConflictId, true) as Text;
            if (name == null || line == null || body == null || warning == null)
            {
                return false;
            }

            SPJournalBaseLayout.ApplyTooltip(root, name, line, body);
            line.TextColor = new Color(TaglineColor);
            warning.TextStyle = body.TextStyle;
            warning.TextColor = new Color(ConflictColor);

            float scale = NativeLayouts.UIScale();
            float width = TextWidth * scale;
            float left = Padding * scale;
            float top = left;
            top += Place(name, title, left, top, width, scale) + TaglineGap * scale;
            top += Place(line, tagline, left, top, width, scale) + BodyGap * scale;
            if (string.IsNullOrEmpty(description))
            {
                body.Visible = false;
            }
            else
            {
                top += Place(body, description, left, top, width, scale);
            }
            if (modifiers != null && modifiers.Length != 0)
            {
                float indent = ModifierIndent * scale;
                Color ink = body.TextColor;
                bool lightPanel = 3 * ink.Red + 6 * ink.Green + ink.Blue < 1280;
                Color positive = new Color(lightPanel ? DarkPositiveModifierColor : PositiveModifierColor);
                Color negative = new Color(lightPanel ? DarkNegativeModifierColor : NegativeModifierColor);
                top += ModifierGap * scale;
                float previousValueIndent = -1f;
                int extraModifier = modifiers.Length;
                for (int i = 0; i < modifiers.Length; i++)
                {
                    Text modifier = root.GetChildByID(FirstModifierId + (uint)i, true) as Text;
                    if (modifier == null)
                    {
                        return false;
                    }

                    modifier.TextStyle = body.TextStyle;
                    modifier.TextColor = modifiers[i].Neutral ? ink : (modifiers[i].Positive ? positive : negative);
                    if (modifiers[i].Section && i > 0)
                    {
                        top += SectionGap * scale;
                    }
                    float rowIndent = modifiers[i].IndentLevel * indent;
                    if (modifiers[i].AlignWithPreviousValue && previousValueIndent >= 0f)
                    {
                        rowIndent = previousValueIndent;
                    }
                    previousValueIndent = -1f;
                    string caption = modifiers[i].Text;

                    int valueStart = caption.IndexOf('+');
                    if (i + 1 < modifiers.Length && modifiers[i + 1].AlignWithPreviousValue && valueStart > 0)
                    {
                        Text value = root.GetChildByID(FirstModifierId + (uint)extraModifier, true) as Text;
                        if (value != null)
                        {
                            string prefix = caption.Substring(0, valueStart).TrimEnd();
                            modifier.Caption = prefix;
                            modifier.Area = new Rect(left + rowIndent, top, left + width, top + 10f);
                            modifier.AutoSize(false);
                            float prefixWidth = modifier.Area.Width;
                            if (!(prefixWidth > 0f) || float.IsInfinity(prefixWidth) || prefixWidth >= width - rowIndent)
                            {
                                prefixWidth = prefix.Length * 6.5f * scale;
                            }
                            float valueIndent = Math.Min(width - 40f * scale, rowIndent + prefixWidth + 4f * scale);
                            value.TextStyle = modifier.TextStyle;
                            value.TextColor = modifier.TextColor;
                            float prefixHeight = Place(modifier, prefix, left + rowIndent, top, valueIndent - rowIndent, scale);
                            float valueHeight = Place(value, caption.Substring(valueStart), left + valueIndent, top, width - valueIndent, scale);
                            value.Visible = true;
                            modifier.Visible = true;
                            top += Math.Max(prefixHeight, valueHeight);
                            previousValueIndent = valueIndent;
                            extraModifier++;
                            continue;
                        }
                    }
                    top += Place(modifier, modifiers[i].Text, left + rowIndent, top, width - rowIndent, scale);
                    modifier.Visible = true;
                }
            }
            if (!string.IsNullOrEmpty(conflict))
            {
                top += ConflictGap * scale;
                top += Place(warning, conflict, left, top, width, scale);
            }
            else
            {
                warning.Visible = false;
            }
            top += Padding * scale;

            root.Area = new Rect(0f, 0f, left + width + left, top);
            return true;
        }

        private float Place(Text text, string caption, float left, float top, float width, float scale)
        {
            text.Caption = caption;
            text.Area = new Rect(left, top, left + width, top + 10f);
            text.AutoSize(true);
            float height = text.Area.Height;
            if (!(height >= 1f) || height > 4000f)
            {
                height = Estimate(caption, width, scale);
            }
            text.Area = new Rect(left, top, left + width, top + height);
            return height;
        }

        internal static float Estimate(string caption, float width, float scale)
        {
            float perLine = Math.Max(1f, width / (6.5f * scale));
            int lines = Math.Max(1, (int)Math.Ceiling(caption.Length / perLine));
            return lines * 16f * scale;
        }

        private static Tooltip Plain(string text)
        {
            try
            {
                return new SimpleTextTooltip(text, false, "SimpleTextTooltip", 1, (int)(TextWidth * NativeLayouts.UIScale()));
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Creating the wide plain tooltip", error);
                return new SimpleTextTooltip(text);
            }
        }

        private static void Discard(PerkTooltip tooltip)
        {
            if (tooltip == null)
            {
                return;
            }
            try
            {
                tooltip.Dispose();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Disposing a partly built perk tooltip", error);
            }
        }
    }

    internal enum PerkPurchaseChoice
    {
        Dismissed,
        Yes,
        No
    }

    internal sealed class PerkPurchaseDialog : TwoButtonDialog
    {
        private const uint DismissID = uint.MaxValue;

        private readonly Action<PerkPurchaseChoice> completed;
        private WindowBase observedWindow;
        private bool started;
        private bool ended;

        internal PerkPurchaseDialog(Action<PerkPurchaseChoice> completed)
            : base(JournalText.Get("Arcana.Journal.Perks.Confirmation.Message"),
                JournalText.Get("Arcana.Common.Yes"), JournalText.Get("Arcana.Common.No"), true, true, new Vector2(-2f, -2f), true)
        {
            this.completed = completed;
        }

        internal bool Open()
        {
            Dialog window = ModalDialogWindow as Dialog;
            if (window == null)
            {
                return false;
            }

            window.TitleText = string.Empty;
            window.ShowTitle = false;
            window.ShowTitleBar = false;
            NativeUi.DisableDialogPause(this);
            NativeUi.WatchShutdown(window, OnWindowShutdown, true);
            observedWindow = window;
            started = true;
            StartModal(false);
            return UIManager.GetModalWindow() == window;
        }

        public override void OnTriggerCancel()
        {
            EndDialog(DismissID);
        }

        protected override void EndDialog(uint endID)
        {
            if (ended)
            {
                return;
            }

            ended = true;
            PerkPurchaseChoice choice = endID == OkayID ? PerkPurchaseChoice.Yes
                : endID == CancelID ? PerkPurchaseChoice.No : PerkPurchaseChoice.Dismissed;
            bool closed = false;
            try
            {
                try
                {
                    StopWatchingWindow();
                }
                finally
                {
                    base.EndDialog(endID);
                }
                closed = true;
            }
            finally
            {
                completed(closed ? choice : PerkPurchaseChoice.Dismissed);
            }
        }

        private void OnWindowShutdown(WindowBase sender, UIEventArgs args)
        {
            observedWindow = null;
            if (!ended)
            {
                ended = true;
                completed(PerkPurchaseChoice.Dismissed);
            }
        }

        private void StopWatchingWindow()
        {
            WindowBase window = observedWindow;
            observedWindow = null;
            if (window != null && !window.Disposed)
            {
                NativeUi.WatchShutdown(window, OnWindowShutdown, false);
            }
        }

        internal void Dismiss()
        {
            if (ended)
            {
                return;
            }

            if (started && ModalDialogWindow != null && !ModalDialogWindow.Disposed)
            {
                EndDialog(DismissID);
            }
            else
            {
                try
                {
                    StopWatchingWindow();
                }
                finally
                {
                    Dispose();
                }
            }
        }
    }

    internal sealed class PerkFeedback
    {
        private const int SoundGapMilliseconds = 120;

        private readonly SparkleBurst sparkles;
        private int lastSound;
        private bool soundPlayed;

        internal PerkFeedback(SPJournalWindow journal, Window overlay)
        {
            sparkles = new SparkleBurst(journal, overlay);
        }

        internal void Play(Button tile)
        {
            sparkles.Play(tile);
            PlaySound();
        }

        internal void Hide()
        {
            sparkles.Hide();
        }

        internal void Release()
        {
            sparkles.Release();
        }

        private void PlaySound()
        {
            int now = System.Environment.TickCount;
            if (soundPlayed && now - lastSound < SoundGapMilliseconds)
            {
                return;
            }

            soundPlayed = true;
            lastSound = now;
            JournalSounds.Play(JournalSounds.Staged);
        }
    }

    internal sealed class RankGlitter
    {
        internal const int TileCount = 10;
        private const float BaseCycleMilliseconds = 1900f;
        internal const float GlitterSpeed = 0.82f;
        private const int CycleMilliseconds = (int)(BaseCycleMilliseconds / GlitterSpeed + 0.5f);
        private const int TipCycleMilliseconds = 1300;
        private const float TipMinSide = 0.85f;
        private const float TipMaxSide = 1.20f;
        private const float TipMinOpacity = 0.50f;
        private const float TipMaxOpacity = 1f;
        private const float TipCoreInset = 0.25f;
        private readonly Window clip;
        private readonly Window tipClip;
        private readonly Window tip;
        private readonly Window[] tiles = new Window[TileCount];
        private readonly UiAnimation animation;
        private Rect fill;
        private Rect track;

        internal RankGlitter(Window clip, Window tipClip)
        {
            this.clip = clip;
            this.tipClip = tipClip;
            tip = (Window)tipClip.GetChildByIndex(0);
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = (Window)clip.GetChildByIndex((uint)i);
            }
            animation = new UiAnimation("rank XP glitter", Paint, Hide);
        }

        internal void SetFill(Rect newFill, Rect newTrack)
        {
            fill = newFill;
            track = newTrack;
            if (fill.Width <= 0f || fill.Height <= 0f)
            {
                animation.Stop();
                return;
            }

            clip.Area = fill;
            tipClip.Area = track;
            animation.Start();
        }

        private bool Paint(int elapsed)
        {
            if (clip.Disposed || tipClip.Disposed || clip.Parent == null || !clip.Parent.Visible)
            {
                return false;
            }
            float step = Math.Max(1f, (float)Math.Ceiling(track.Height / (TileCount - 2)));
            float phase = (elapsed % CycleMilliseconds) / (float)CycleMilliseconds * step;
            float y = -phase;
            for (int i = 0; i < tiles.Length; i++)
            {
                Window tile = tiles[i];
                bool visible = y < fill.Height;
                if (visible)
                {
                    tile.Area = NativeLayouts.Box(0f, y, fill.Width, step);
                }
                tile.Visible = visible;
                y += step;
            }

            float wave = (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (elapsed % TipCycleMilliseconds) / TipCycleMilliseconds));
            float glint = wave * wave;
            float side = track.Width * (TipMinSide + (TipMaxSide - TipMinSide) * glint);
            float core = Math.Min(track.Width * TipCoreInset, track.Height / 2f);
            float center = Math.Max(core, Math.Min(track.Height - core, fill.TopLeft.y - track.TopLeft.y));
            tip.Area = NativeLayouts.Box((track.Width - side) / 2f, center - side / 2f, side, side);
            tip.ShadeColor = UiAnimation.Tint(0xFFFFFF, TipMinOpacity + (TipMaxOpacity - TipMinOpacity) * glint);
            tip.Visible = true;
            tip.Invalidate();
            tipClip.Visible = true;
            clip.Visible = true;
            return true;
        }

        internal void Stop()
        {
            animation.Stop();
        }

        private void Hide()
        {
            if (!clip.Disposed)
            {
                clip.Visible = false;
            }
            if (!tipClip.Disposed)
            {
                tipClip.Visible = false;
            }
        }
    }

    internal sealed class SparkleBurst
    {
        internal const int ParticlesPerBurst = 28;
        internal const int BurstCount = 3;
        private const int SpinFrames = 12;
        private const ulong FirstSpinFrame = 0x33D0573FF965EC9EUL;
        private const float FullTurn = (float)(2.0 * Math.PI);
        private static readonly uint[] Golds = { 0xFFCE4D, 0xFFE04F, 0xFFEE91, 0xFFF8C4, 0xFFFFF5 };

        private sealed class Burst
        {
            internal Button Tile;
            internal int Started;
        }

        private struct Spark
        {
            internal Window Sprite;
            internal ImageDrawable Drawable;
            internal float Angle, Curve, Distance, Size, Spin, Orientation, Brightness;
            internal int Delay, Lifetime, SpinFrame;
            internal uint Tint;
        }

        private readonly SPJournalWindow journal;
        private readonly Window overlay;
        private readonly Burst[] bursts = new Burst[BurstCount];
        private readonly Spark[] sparks = new Spark[BurstCount * ParticlesPerBurst];
        private readonly UIImage[] images = new UIImage[SpinFrames];
        private readonly Random random = new Random();
        private readonly UiAnimation animation;
        private bool imagesLoaded;

        internal SparkleBurst(SPJournalWindow journal, Window overlay)
        {
            this.journal = journal;
            this.overlay = overlay;
            animation = new UiAnimation("perk sparkler", Paint, Clear);
            for (int i = 0; i < bursts.Length; i++)
            {
                bursts[i] = new Burst();
            }
            for (int i = 0; i < sparks.Length; i++)
            {
                Window sprite = overlay.GetChildByIndex((uint)i) as Window;
                ImageDrawable drawable = sprite == null ? null : sprite.Drawable as ImageDrawable;
                if (drawable == null)
                {
                    throw new InvalidOperationException("Missing sparkler image control " + i);
                }
                sparks[i].Sprite = sprite;
                sparks[i].Drawable = drawable;
                sparks[i].SpinFrame = -1;
            }
        }

        internal void Play(Button tile)
        {
            if (tile.Disposed || overlay.Disposed)
            {
                return;
            }
            if (!imagesLoaded && !LoadImages())
            {
                return;
            }

            int now = System.Environment.TickCount;
            int slot = 0;
            for (int i = 0; i < bursts.Length; i++)
            {
                if (bursts[i].Tile == null)
                {
                    slot = i;
                    break;
                }
                if (unchecked(now - bursts[i].Started) > unchecked(now - bursts[slot].Started))
                {
                    slot = i;
                }
            }

            ClearBurst(slot);
            bursts[slot].Tile = tile;
            bursts[slot].Started = now;
            int first = slot * ParticlesPerBurst;
            float startAngle = Range(0f, FullTurn);
            for (int i = 0; i < ParticlesPerBurst; i++)
            {
                Spark spark = sparks[first + i];
                spark.Angle = startAngle + (i + Range(-0.4f, 0.4f)) * FullTurn / ParticlesPerBurst;
                spark.Curve = Range(-0.38f, 0.38f);
                spark.Distance = Range(27f, 65f);
                spark.Size = i % 8 == 0 ? Range(6f, 8f) : i % 3 == 0 ? Range(4f, 5f) : Range(2.5f, 3.8f);
                spark.Spin = Range(2.5f, 6.5f) * (i % 2 == 0 ? 1 : -1);
                spark.Orientation = Range(0f, 1f);
                spark.Brightness = Range(0.74f, 1f);
                spark.Delay = random.Next(0, 85);
                spark.Lifetime = random.Next(900, 1190);
                spark.Tint = Golds[random.Next(Golds.Length)];
                sparks[first + i] = spark;
            }

            animation.Start();
        }

        private bool LoadImages()
        {
            try
            {
                for (int i = 0; i < images.Length; i++)
                {
                    images[i] = UIManager.LoadUIImage(new ResourceKey(FirstSpinFrame + (ulong)i, 0x2F7D0004, 0));
                    if (images[i] == null)
                    {
                        throw new InvalidOperationException("Missing spark image " + i);
                    }
                }
                imagesLoaded = true;
                return true;
            }
            catch (ResetException)
            {
                ReleaseImages();
                throw;
            }
            catch (Exception error)
            {
                ReleaseImages();
                JournalBootstrap.ReportOnce("Loading the perk sparkler", error);
                return false;
            }
        }

        private float Range(float min, float max)
        {
            return min + (max - min) * (float)random.NextDouble();
        }

        private bool Paint(int elapsed)
        {
            if (overlay.Disposed || !journal.IsOpen || !journal.RootWindow.Visible)
            {
                return false;
            }

            int now = System.Environment.TickCount;
            bool any = false;
            for (int slot = 0; slot < bursts.Length; slot++)
            {
                Burst burst = bursts[slot];
                if (burst.Tile == null)
                {
                    continue;
                }
                if (burst.Tile.Disposed || !PaintBurst(slot, unchecked(now - burst.Started)))
                {
                    ClearBurst(slot);
                }
                else
                {
                    any = true;
                }
            }
            overlay.Visible = any;
            return any;
        }

        private bool PaintBurst(int slot, int elapsed)
        {
            Button tile = bursts[slot].Tile;
            Rect area = tile.Area;
            Vector2 start = overlay.ScreenToWindow(tile.WindowToScreen(new Vector2(0f, 0f)));
            Vector2 end = overlay.ScreenToWindow(tile.WindowToScreen(new Vector2(area.Width, area.Height)));
            float scale = journal.LayoutScale;
            float halfWidth = (end.x - start.x) / 2f;
            float halfHeight = (end.y - start.y) / 2f;
            float centerX = start.x + halfWidth;
            float centerY = start.y + halfHeight;
            bool alive = false;

            int first = slot * ParticlesPerBurst;
            for (int i = first; i < first + ParticlesPerBurst; i++)
            {
                Spark spark = sparks[i];
                int age = elapsed - spark.Delay;
                if (age >= spark.Lifetime)
                {
                    spark.Sprite.Visible = false;
                    continue;
                }
                alive = true;
                if (age < 0)
                {
                    continue;
                }

                float progress = age / (float)spark.Lifetime;
                float dx = (float)Math.Cos(spark.Angle);
                float dy = (float)Math.Sin(spark.Angle);
                float rim = Math.Min(halfWidth / Math.Max(0.001f, Math.Abs(dx)),
                    halfHeight / Math.Max(0.001f, Math.Abs(dy))) - (spark.Size / 2f + 1f) * scale;
                float travel = spark.Distance * scale * progress * (1.72f - 0.72f * progress);
                float heading = spark.Angle + spark.Curve * progress;
                float x = centerX + dx * rim + (float)Math.Cos(heading) * travel;
                float y = centerY + dy * rim + (float)Math.Sin(heading) * travel + 7f * scale * progress * progress;
                float fade = Math.Min(1f, (1f - progress) / 0.53f);
                float alpha = Math.Min(1f, 0.24f + age / 65f) * fade * fade * spark.Brightness;
                float size = Math.Max(1f, spark.Size * scale * (1f - 0.20f * progress));
                float angle = spark.Orientation + spark.Spin * progress;
                int spinFrame = (int)((angle - Math.Floor(angle)) * SpinFrames);
                if (spinFrame != spark.SpinFrame)
                {
                    spark.Drawable.Image = images[spinFrame];
                    sparks[i].SpinFrame = spinFrame;
                }
                spark.Sprite.Area = NativeLayouts.Box(x - size / 2f, y - size / 2f, size, size);
                spark.Sprite.ShadeColor = UiAnimation.Tint(spark.Tint, alpha);
                spark.Sprite.Visible = true;
                spark.Sprite.Invalidate();
            }
            return alive;
        }

        private void ClearBurst(int slot)
        {
            bursts[slot].Tile = null;
            int first = slot * ParticlesPerBurst;
            for (int i = first; i < first + ParticlesPerBurst; i++)
            {
                Window sprite = sparks[i].Sprite;
                if (!sprite.Disposed)
                {
                    sprite.Visible = false;
                }
            }
        }

        private void Clear()
        {
            for (int i = 0; i < bursts.Length; i++)
            {
                ClearBurst(i);
            }
            if (!overlay.Disposed)
            {
                overlay.Visible = false;
            }
        }

        internal void Hide()
        {
            animation.Stop();
        }

        internal void Release()
        {
            Hide();
            foreach (Spark spark in sparks)
            {
                if (!spark.Sprite.Disposed)
                {
                    spark.Drawable.Image = null;
                }
            }
            ReleaseImages();
        }

        private void ReleaseImages()
        {
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null)
                {
                    images[i].Dispose();
                    images[i] = null;
                }
            }
            imagesLoaded = false;
        }
    }

    internal static class PurchaseEffect
    {
        internal const float FlightIconSize = 64f;
        private const float EndIconSize = 46f;
        private const int DurationMilliseconds = 620;
        private const float Loft = 16f;
        private const float NativeHalfIcon = 16.5f;

        internal static void Fly(UIImage image, Vector2 start, Vector2 end)
        {
            if (image == null)
            {
                return;
            }

            try
            {
                new Flight(image, start, end).Start();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Starting the large perk purchase effect", error);
                try
                {
                    Sims3.UI.Hud.IconZoop.Zoop(image, null,
                        new Vector2(start.x - NativeHalfIcon, start.y - NativeHalfIcon),
                        new Vector2(end.x - NativeHalfIcon, end.y - NativeHalfIcon),
                        false, null, null, false, -1f);
                }
                catch (ResetException)
                {
                    throw;
                }
                catch (Exception fallback)
                {
                    JournalBootstrap.ReportOnce("Falling back to the native perk zoop", fallback);
                }
            }
        }

        private sealed class Flight
        {
            private Layout layout;
            private Window icon;
            private readonly UIImage image;
            private readonly Vector2 screenStart;
            private readonly Vector2 screenEnd;
            private Vector2 from;
            private Vector2 to;
            private int started;
            private float uiScale = 1f;
            private bool ended;

            internal Flight(UIImage image, Vector2 start, Vector2 end)
            {
                this.image = image;
                screenStart = start;
                screenEnd = end;
            }

            internal void Start()
            {
                try
                {
                    layout = UIManager.LoadLayoutAndAddToWindow(
                        NativeLayouts.Key(NativeLayouts.PurchaseFlight), UICategory.Dialogs);
                    icon = NativeLayouts.Root<Window>(layout, NativeLayouts.PurchaseFlight);
                    ImageDrawable drawable = icon.Drawable as ImageDrawable;
                    if (drawable == null || icon.Parent == null)
                    {
                        throw new InvalidOperationException("The perk flight layout has no image drawable or parent.");
                    }
                    icon.Visible = false;
                    drawable.Image = image;
                    icon.IgnoreMouse = true;
                    icon.Topmost = true;
                    icon.MoveToFront();
                    from = icon.Parent.ScreenToWindow(screenStart);
                    to = icon.Parent.ScreenToWindow(screenEnd);
                    uiScale = NativeLayouts.UIScale();
                    started = System.Environment.TickCount;
                    Frame();
                    if (!ended && !icon.Disposed)
                    {
                        icon.Visible = true;
                    }
                }
                catch
                {
                    End();
                    throw;
                }
            }

            private void Frame()
            {
                if (ended || icon == null || icon.Disposed)
                {
                    End();
                    return;
                }

                try
                {
                    int elapsed = unchecked(System.Environment.TickCount - started);
                    float progress = Math.Min(1f, Math.Max(0f, elapsed / (float)DurationMilliseconds));
                    float ease = 1f - (float)Math.Pow(1f - progress, 2.2);
                    float centerX = from.x + (to.x - from.x) * ease;
                    float centerY = from.y + (to.y - from.y) * ease
                        - Loft * uiScale * (float)Math.Sin(Math.PI * progress);
                    float size = uiScale * (FlightIconSize + (EndIconSize - FlightIconSize) * progress * progress);
                    icon.Area = NativeLayouts.Box(centerX - size / 2f, centerY - size / 2f,
                        size, size);

                    float opacity = progress < 0.78f ? 1f : Math.Max(0f, (1f - progress) / 0.22f);
                    uint alpha = (uint)(opacity * 255f);
                    icon.ShadeColor = new Color((alpha << 24) | 0x00FFFFFF);
                    icon.Invalidate();

                    if (progress >= 1f)
                    {
                        End();
                    }
                    else
                    {
                        JournalBootstrap.RunLater(Frame);
                    }
                }
                catch (ResetException)
                {
                    End();
                    throw;
                }
                catch (Exception error)
                {
                    JournalBootstrap.ReportOnce("Animating the large perk icon", error);
                    End();
                }
            }

            private void End()
            {
                if (ended)
                {
                    return;
                }
                ended = true;
                if (layout != null)
                {
                    NativeLayouts.Release(layout, icon != null && icon.Disposed);
                    layout = null;
                }
            }
        }
    }
}
