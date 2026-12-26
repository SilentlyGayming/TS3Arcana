namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;
    using global::Sims3.UI.Hud;

    internal sealed class OverviewPage
    {
        private const int PanelCount = 5;
        private const int Rank = 0, Statistics = 1, Perks = 2, Knowledge = 3, LifeState = 4;
        private const int StatisticsRows = 6;
        private const int PerkRows = 8;
        private const int KnowledgeRows = 8;
        private const int UpperSlots = 4;
        private const int LowerSlots = 6;
        private const float HeaderHeight = 38f;
        private const float HeadingPadding = 14f;
        private const float OutlineInset = 3f;
        private const float OutlineBottomExtra = 2f;
        private const float BottomEdge = 3f;
        private const float Gap = 12f;
        private const float TopInset = 14f;
        private const float BottomGap = 14f;
        private const float LeftShare = 0.6f;
        private const float LifeMinimumHeight = 120f;
        private const float PanelMargin = 10f;
        private const float RankPadding = 22f;
        private const float RankGap = 8f;
        private const float NumeralRaise = 6f;
        private const float ArtworkWidth = 150f;
        private const float LifeIconSize = 96f;
        private const float LifeIconGap = 24f;
        private const float LifePadding = 22f;
        private const float LifeTextGap = 6f;
        private const float LifeTextWidth = 760f;
        private const int WidthSteps = 8;
        private static readonly string NoRank = JournalText.Get("Arcana.Journal.Overview.Rank.Empty");
        private static readonly Color Ink = new Color(0xFF0B246E);
        private static readonly Color Accent = new Color(0xFF124F92);
        private static readonly Color Muted = new Color(0xFF5F78A3);

        private readonly JournalWindow journal;
        private readonly Window[] outlines = new Window[PanelCount];
        private readonly Window[] bodies = new Window[PanelCount];
        private readonly SectionFrame[] sections = new SectionFrame[3];
        private readonly Text[] titles = new Text[3];
        private readonly OverviewList[] lists = new OverviewList[3];
        private readonly Text rankTitle;
        private readonly Text rankText;
        private readonly Text numeral;
        private readonly Window artwork;
        private readonly ImageDrawable artworkImage;
        private readonly Window lifeIcon;
        private readonly ImageDrawable lifeImage;
        private readonly Window lifeArt;
        private readonly ImageDrawable lifeArtImage;
        private readonly Text lifeTitle;
        private readonly Text lifeText;
        private OverviewData data = new OverviewData();
        private bool visible;
        private bool laidOut;
        private bool artworkPlaced;
        private float rankLeft, rankTop, rankWidth, rankHeight;
        private float lifeLeft, lifeTop, lifeWidth, lifeHeight;

        internal static OverviewPage Create(JournalWindow journal)
        {
            return new OverviewPage(journal);
        }

        private OverviewPage(JournalWindow journal)
        {
            this.journal = journal;
            for (int i = 0; i < PanelCount; i++)
            {
                bodies[i] = journal.Control<Window>(NativeLayouts.OverviewFrame + (uint)(2 * i + 1));
                if (i == Rank || i == LifeState)
                {
                    outlines[i] = journal.Control<Window>(NativeLayouts.OverviewFrame + (uint)(2 * i));
                    outlines[i].IgnoreMouse = true;
                }
            }
            bodies[Rank].IgnoreMouse = true;
            bodies[LifeState].IgnoreMouse = true;

            string[] headings = { JournalText.Get("Arcana.Journal.Overview.Section.Attributes"), JournalText.Get("Arcana.Journal.Tab.Perks"), JournalText.Get("Arcana.Journal.Overview.Section.Knowledge") };
            for (int i = 0; i < 3; i++)
            {
                sections[i] = new SectionFrame(journal, NativeLayouts.OverviewSection + (uint)i * NativeLayouts.OverviewSectionStride);
                titles[i] = journal.Label(NativeLayouts.OverviewHeaderTitle + (uint)i, headings[i], 0, 0, 100, HeaderHeight);
            }

            lists[0] = new OverviewList(journal, GetListId(0), StatisticsRows, bodies[Statistics],
                JournalText.Get("Arcana.Journal.Overview.Empty.Attributes"), 0f, 124f, false, true);
            lists[1] = new OverviewList(journal, GetListId(1), PerkRows, bodies[Perks],
                JournalText.Get("Arcana.Journal.Overview.Empty.Perks"), 56f, 96f, false, false);
            lists[2] = new OverviewList(journal, GetListId(2), KnowledgeRows, bodies[Knowledge],
                JournalText.Get("Arcana.Journal.Overview.Empty.Knowledge"), 0f, 64f, true, false);

            rankTitle = journal.Label(NativeLayouts.OverviewRankTitle, JournalText.Get("Arcana.Journal.Overview.Section.Rank"), 0, 0, 100, 30);
            rankText = journal.Label(NativeLayouts.OverviewRankText, "", 0, 0, 100, 100);
            numeral = journal.Label(NativeLayouts.OverviewRankNumeral, "", 0, 0, 100, 100);
            artwork = journal.Control<Window>(NativeLayouts.OverviewArtwork);
            artworkImage = artwork.Drawable as ImageDrawable;
            lifeIcon = journal.Control<Window>(NativeLayouts.OverviewLifeIcon);
            lifeImage = lifeIcon.Drawable as ImageDrawable;
            lifeArt = journal.Control<Window>(NativeLayouts.OverviewLifeArt);
            lifeArtImage = lifeArt.Drawable as ImageDrawable;
            lifeTitle = journal.Label(NativeLayouts.OverviewLifeTitle, "", 0, 0, 100, 30);
            lifeText = journal.Label(NativeLayouts.OverviewLifeText, "", 0, 0, 100, 100);
            Show(false);
        }

        private static uint GetListId(int index)
        {
            return NativeLayouts.OverviewFirstList + (uint)index * NativeLayouts.OverviewListStride;
        }

        internal void ApplyInk()
        {
            for (int i = 0; i < titles.Length; i++)
            {
                titles[i].TextColor = Ink;
            }
            rankTitle.TextColor = Ink;
            rankText.TextColor = Ink;
            numeral.TextColor = Ink;
            lifeTitle.TextColor = Ink;
            lifeText.TextColor = Ink;
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i].ApplyInk(Ink, Accent, Muted);
            }
        }

        internal void Show(bool show)
        {
            visible = show;
            for (int i = 0; i < PanelCount; i++)
            {
                bodies[i].Visible = show;
            }
            outlines[Rank].Visible = show;
            outlines[LifeState].Visible = show;
            for (int i = 0; i < sections.Length; i++)
            {
                sections[i].Show(show);
                titles[i].Visible = show;
            }
            rankTitle.Visible = show;
            rankText.Visible = show;
            lifeTitle.Visible = show;
            lifeText.Visible = show;
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i].Show(show);
            }
            Apply();
        }

        internal void Refresh(OverviewData next)
        {
            data = next ?? new OverviewData();
            Apply();
        }

        private void Apply()
        {
            bool hasRank = data.RankTitle.Length != 0;
            bool rankChanged = (data.RankArtwork != null) != artworkPlaced;
            rankChanged |= OverviewList.SetCaption(rankTitle, hasRank ? data.RankTitle : JournalText.Get("Arcana.Journal.Overview.Section.Rank"));
            rankChanged |= OverviewList.SetCaption(rankText, hasRank ? data.RankDescription : NoRank);
            bool lifeChanged = OverviewList.SetCaption(lifeTitle, data.LifeStateTitle);
            lifeChanged |= OverviewList.SetCaption(lifeText, data.LifeStateText);
            SetImage(lifeIcon, lifeImage, data.LifeStateArt == null ? data.LifeStateIcon : null);
            SetImage(lifeArt, lifeArtImage, data.LifeStateArt);
            SetImage(artwork, artworkImage, data.RankArtwork);

            bool showNumeral = visible && data.RankLevel > 0;
            numeral.Visible = showNumeral;
            rankChanged |= OverviewList.SetCaption(numeral, showNumeral ? OverviewProviders.GetRomanNumeral(data.RankLevel) : "");

            lists[0].SetRows(data.Statistics);
            lists[1].SetRows(data.Perks);
            lists[2].SetRows(data.Knowledge);

            if (laidOut && visible && rankChanged)
            {
                PlaceRank();
            }
            if (laidOut && visible && lifeChanged)
            {
                PlaceLifeState();
            }
        }

        private void SetImage(Window window, ImageDrawable drawable, UIImage image)
        {
            if (drawable != null && drawable.Image != image)
            {
                drawable.Image = image;
                window.Invalidate();
            }
            window.Visible = visible && image != null;
        }

        private static float GetTableHeight(int rows)
        {
            return HeaderHeight + rows * OverviewList.RowHeight + BottomEdge;
        }

        internal void Layout()
        {
            float left = WindowGeometry.ContentLeft + WindowGeometry.ContentInset;
            float paneWidth = WindowGeometry.ContentWidth - 2f * WindowGeometry.ContentInset;
            float leftWidth = (float)Math.Floor((paneWidth - Gap) * LeftShare + 0.5f);
            float rightWidth = paneWidth - Gap - leftWidth;
            float rightLeft = left + leftWidth + Gap;
            float top = WindowGeometry.ContentTop + TopInset;
            float upperHeight = GetTableHeight(UpperSlots);
            float lowerHeight = GetTableHeight(LowerSlots);
            float lowerTop = top + upperHeight + Gap;
            lifeLeft = left;
            lifeTop = lowerTop + lowerHeight + Gap;
            lifeWidth = paneWidth;
            lifeHeight = Math.Max(LifeMinimumHeight, WindowGeometry.ContentBottom - BottomGap - lifeTop);

            rankLeft = left;
            rankTop = top;
            rankWidth = leftWidth;
            rankHeight = upperHeight;
            laidOut = true;
            PlaceRank();
            PlaceTable(Statistics, 0, rightLeft, top, rightWidth, upperHeight);
            PlaceTable(Perks, 1, left, lowerTop, leftWidth, lowerHeight);
            PlaceTable(Knowledge, 2, rightLeft, lowerTop, rightWidth, lowerHeight);
            PlaceLifeState();
            Apply();
        }

        private void PlaceFrame(int panel, float x, float y, float width, float height)
        {
            journal.Place(outlines[panel], x - OutlineInset, y, width + 2f * OutlineInset, height);
            journal.Place(bodies[panel], x - OutlineInset + 1f, y + 1f, width + 2f * OutlineInset - 2f, height - 2f);
        }

        private void PlaceRank()
        {
            float x = rankLeft, y = rankTop, width = rankWidth, height = rankHeight;
            PlaceFrame(Rank, x, y, width, height);

            artworkPlaced = data.RankArtwork != null;
            float textLeft = x + RankPadding;
            float textRight = x + width - RankPadding;
            if (artworkPlaced)
            {
                float artLeft = textRight - ArtworkWidth;
                journal.Place(artwork, artLeft, y + RankPadding, ArtworkWidth, height - 2f * RankPadding);
                textRight = artLeft - RankPadding;
            }
            float textWidth = Math.Max(1f, textRight - textLeft);

            float numeralHeight = MeasureHeight(numeral, textWidth);
            float numeralSpace = numeralHeight > 0f ? numeralHeight + RankGap : 0f;
            float titleHeight = MeasureHeight(rankTitle, textWidth);
            float bodyHeight = MeasureHeight(rankText, textWidth);
            float bodySpace = bodyHeight > 0f ? RankGap + bodyHeight : 0f;
            float room = height - 2f * PanelMargin;
            float top = y + PanelMargin + Math.Max(0f, (room - numeralSpace - titleHeight - bodySpace) / 2f);
            if (numeralHeight > 0f)
            {
                journal.PlaceSnapped(numeral, textLeft, top - NumeralRaise, textWidth, numeralHeight);
            }
            top += numeralSpace;
            journal.PlaceSnapped(rankTitle, textLeft, top, textWidth, titleHeight);
            PlaceBody(rankText, textLeft, top + titleHeight + RankGap, textWidth, bodyHeight, y + height - PanelMargin);
        }

        private float MeasureHeight(Text text, float width)
        {
            string caption = text.Caption;
            if (string.IsNullOrEmpty(caption))
            {
                return 0f;
            }

            float scale = journal.LayoutScale;
            float pixels = Math.Max(1f, (float)Math.Round(width * scale));
            text.Area = NativeLayouts.Box(0f, 0f, pixels, 10f);
            OverviewList.Reflow(text);
            text.AutoSize(true);
            float height = text.Area.Height;
            if (!(height >= 1f) || height > 4000f)
            {
                height = PerkTooltip.Estimate(caption, pixels, scale);
            }
            return (float)Math.Ceiling(height) / scale;
        }

        private float MeasureWidth(Text text, float widest)
        {
            float scale = journal.LayoutScale;
            text.Area = NativeLayouts.Box(0f, 0f, widest * scale, 10f);
            text.AutoSize(false);
            float width = text.Area.Width;
            return width >= 1f && width < widest * scale ? (float)Math.Ceiling(width) / scale + 2f : widest;
        }

        // Finds the narrowest width that keeps the text on the same number of lines as the widest one.
        private float FitWidth(Text text, float widest)
        {
            float height = MeasureHeight(text, widest);
            float low = 0f, high = widest;
            for (int i = 0; i < WidthSteps && height > 0f; i++)
            {
                float middle = (low + high) / 2f;
                if (MeasureHeight(text, middle) > height)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }
            return Math.Min(widest, (float)Math.Ceiling(high) + 2f);
        }

        private void PlaceBody(Text text, float left, float top, float width, float height, float bottom)
        {
            journal.PlaceSnapped(text, left, top, width, Math.Max(1f, Math.Min(height, bottom - top)));
            OverviewList.Reflow(text);
        }

        private void PlaceTable(int panel, int list, float x, float y, float width, float height)
        {
            float bodyTop = y + HeaderHeight - 1f;
            float bottom = y + height + OutlineBottomExtra;
            journal.Place(bodies[panel], x - OutlineInset + 1f, bodyTop, width + 2f * OutlineInset - 2f, bottom - bodyTop - 1f);
            sections[list].Place(NativeLayouts.Box(x - OutlineInset, y, width + 2f * OutlineInset, bottom - y),
                NativeLayouts.Box(x, y + 1f, width, HeaderHeight - 1f), journal.LayoutScale);
            journal.Place(titles[list], x + HeadingPadding, y, width - 2f * HeadingPadding, HeaderHeight);
            lists[list].Layout(x + 1f, y + HeaderHeight, width - 2f, height - HeaderHeight - BottomEdge);
        }

        private void PlaceLifeState()
        {
            float x = lifeLeft, y = lifeTop, width = lifeWidth, height = lifeHeight;
            PlaceFrame(LifeState, x, y, width, height);

            float iconSpace = data.LifeStateArt == null && data.LifeStateIcon == null ? 0f : LifeIconSize + LifeIconGap;
            float room = Math.Max(1f, width - 2f * LifePadding - iconSpace);
            float available = height - 2f * PanelMargin;
            float titleHeight = MeasureHeight(lifeTitle, room);
            float bodyWidth = Math.Min(room, LifeTextWidth);
            if (titleHeight + LifeTextGap + MeasureHeight(lifeText, bodyWidth) > available)
            {
                bodyWidth = room;
            }
            float textWidth = Math.Max(MeasureWidth(lifeTitle, room), FitWidth(lifeText, bodyWidth));
            float bodyHeight = MeasureHeight(lifeText, textWidth);

            float left = x + (width - iconSpace - textWidth) / 2f;
            float iconTop = y + (float)Math.Floor((height - LifeIconSize) / 2f);
            journal.Place(lifeIcon, left, iconTop, LifeIconSize, LifeIconSize);
            journal.Place(lifeArt, left, iconTop, LifeIconSize, LifeIconSize);

            float textLeft = left + iconSpace;
            float top = y + PanelMargin + Math.Max(0f, (available - titleHeight - LifeTextGap - bodyHeight) / 2f);
            journal.PlaceSnapped(lifeTitle, textLeft, top, textWidth, titleHeight);
            PlaceBody(lifeText, textLeft, top + titleHeight + LifeTextGap, textWidth, bodyHeight, y + height - PanelMargin);
        }

        internal void Release()
        {
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i].Release();
            }
        }
    }

    // Native outline and header art, clipped so that only the two top corners are redrawn as arcs.
    internal sealed class SectionFrame
    {
        private const int OutlinePieces = 2;
        private const float LineInset = 3f;
        private const float CornerSize = 5f;
        private static readonly float[] HeaderRows = { 1f, 2f, 4f };
        private static readonly float[] HeaderInsets = { 2f, 1f, 0f };

        private readonly Window[] corners = new Window[2];
        private readonly Window[] clips = new Window[OutlinePieces + HeaderRows.Length];
        private readonly Window[] faces = new Window[OutlinePieces + HeaderRows.Length];

        internal SectionFrame(JournalWindow journal, uint firstId)
        {
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = journal.Control<Window>(firstId + (uint)i);
                corners[i].IgnoreMouse = true;
            }
            uint pieceId = firstId + (uint)corners.Length;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = journal.Control<Window>(pieceId + (uint)(2 * i));
                clips[i].Clip = true;
                clips[i].IgnoreMouse = true;
                faces[i] = journal.Control<Window>(pieceId + (uint)(2 * i + 1));
                faces[i].IgnoreMouse = true;
            }
        }

        internal void Show(bool show)
        {
            foreach (Window corner in corners)
            {
                corner.Visible = show;
            }
            foreach (Window clip in clips)
            {
                clip.Visible = show;
            }
        }

        // The native border is drawn at a fixed pixel size, so the corners are measured in pixels too.
        internal void Place(Rect outlineArea, Rect headerArea, float scale)
        {
            Rect outline = ToPixels(outlineArea, scale);
            Rect header = ToPixels(headerArea, scale);
            float left = outline.TopLeft.x + LineInset;
            float right = outline.BottomRight.x - LineInset;
            float top = outline.TopLeft.y;
            float cornerBottom = top + CornerSize;
            corners[0].Area = new Rect(left, top, left + CornerSize, cornerBottom);
            corners[1].Area = new Rect(right - CornerSize, top, right, cornerBottom);

            PlacePiece(0, new Rect(left + CornerSize, top, right - CornerSize, cornerBottom), outline);
            PlacePiece(1, new Rect(outline.TopLeft.x, cornerBottom, outline.BottomRight.x, outline.BottomRight.y), outline);
            for (int i = 0; i < HeaderRows.Length; i++)
            {
                float bottom = i + 1 < HeaderRows.Length ? top + HeaderRows[i + 1] : header.BottomRight.y;
                PlacePiece(OutlinePieces + i, new Rect(Math.Max(header.TopLeft.x, left + HeaderInsets[i]), top + HeaderRows[i],
                    Math.Min(header.BottomRight.x, right - HeaderInsets[i]), bottom), header);
            }
        }

        private void PlacePiece(int index, Rect visible, Rect face)
        {
            clips[index].Area = visible;
            faces[index].Area = NativeLayouts.Box(face.TopLeft.x - visible.TopLeft.x, face.TopLeft.y - visible.TopLeft.y,
                face.Width, face.Height);
        }

        private static Rect ToPixels(Rect area, float scale)
        {
            return new Rect((float)Math.Round(area.TopLeft.x * scale), (float)Math.Round(area.TopLeft.y * scale),
                (float)Math.Round(area.BottomRight.x * scale), (float)Math.Round(area.BottomRight.y * scale));
        }
    }

    internal sealed class OverviewTip
    {
        internal readonly string Title;
        internal readonly string Tagline;
        internal readonly string Body;
        internal readonly TooltipModifier[] Modifiers;

        internal OverviewTip(string title, string tagline, string body)
            : this(title, tagline, body, null)
        {
        }

        internal OverviewTip(string title, string tagline, string body, TooltipModifier[] modifiers)
        {
            Title = title ?? "";
            Tagline = tagline ?? "";
            Body = body ?? "";
            Modifiers = modifiers;
        }

        internal static bool Same(OverviewTip first, OverviewTip second)
        {
            if (first == null || second == null)
            {
                return first == second;
            }
            if (first.Title != second.Title || first.Tagline != second.Tagline || first.Body != second.Body)
            {
                return false;
            }
            if (first.Modifiers == null || second.Modifiers == null)
            {
                return first.Modifiers == second.Modifiers;
            }
            if (first.Modifiers.Length != second.Modifiers.Length)
            {
                return false;
            }
            for (int i = 0; i < first.Modifiers.Length; i++)
            {
                if (first.Modifiers[i].Text != second.Modifiers[i].Text || first.Modifiers[i].Positive != second.Modifiers[i].Positive ||
                    first.Modifiers[i].Neutral != second.Modifiers[i].Neutral || first.Modifiers[i].Nested != second.Modifiers[i].Nested ||
                    first.Modifiers[i].Section != second.Modifiers[i].Section || first.Modifiers[i].IndentLevel != second.Modifiers[i].IndentLevel ||
                    first.Modifiers[i].AlignWithPreviousValue != second.Modifiers[i].AlignWithPreviousValue)
                {
                    return false;
                }
            }
            return true;
        }
    }

    internal sealed class OverviewRow
    {
        internal readonly UIImage Icon;
        internal readonly string Name;
        internal readonly string Detail;
        internal readonly string Value;
        internal readonly OverviewTip Tip;

        internal OverviewRow(UIImage icon, string name, string detail, string value)
            : this(icon, name, detail, value, null)
        {
        }

        internal OverviewRow(UIImage icon, string name, string detail, string value, OverviewTip tip)
        {
            Icon = icon;
            Name = name ?? "";
            Detail = detail ?? "";
            Value = value ?? "";
            Tip = tip;
        }
    }

    internal sealed class OverviewData
    {
        internal string RankTitle = "";
        internal string RankDescription = "";
        internal int RankLevel;
        internal UIImage RankArtwork = null;
        internal int PerkCount = -1;
        internal readonly List<OverviewRow> Statistics = new List<OverviewRow>();
        internal readonly List<OverviewRow> Perks = new List<OverviewRow>();
        internal readonly List<OverviewRow> Knowledge = new List<OverviewRow>();
        internal string LifeStateTitle = "";
        internal string LifeStateText = "";
        internal UIImage LifeStateIcon;
        internal UIImage LifeStateArt = null;
    }

    internal sealed class OverviewContext
    {
        internal readonly SimIdentity Identity;
        internal readonly OccultTypes Primary;
        internal readonly PowerSelection Selection;
        internal readonly StatusField Power;
        private readonly PowerPage perkPage;
        private readonly GrimoirePage grimoire;

        internal OverviewContext(SimIdentity identity, PowerSelection selection, StatusField power, PowerPage perkPage, GrimoirePage grimoire)
        {
            Identity = identity;
            Primary = OccultAssetData.Primary(identity.Occults);
            Selection = selection;
            Power = power;
            this.perkPage = perkPage;
            this.grimoire = grimoire;
        }

        internal UIImage KnowledgeIcon(int category)
        {
            return grimoire == null ? null : grimoire.GetCategoryIcon(category);
        }

        internal int KnowledgeCount(int category)
        {
            return grimoire == null ? 0 : grimoire.GetEntryCount(category);
        }

        internal UIImage PerkIcon(Perk perk)
        {
            return perkPage == null ? null : perkPage.PerkIcon(perk);
        }
    }

    internal interface IOverviewProvider
    {
        void Fill(OverviewContext context, OverviewData data);
    }

    internal static class OverviewProviders
    {
        private static readonly IOverviewProvider common = new CommonOverview();
        private static readonly IOverviewProvider witch = new WitchOverview();
        private static readonly IOverviewProvider magical = new MagicalOverview();
        private static readonly IOverviewProvider genie = new GenieOverview();

        private static IOverviewProvider For(OccultTypes primary)
        {
            switch (primary)
            {
                case OccultTypes.Witch:
                    return witch;
                case OccultTypes.Fairy:
                    return magical;
                case OccultTypes.Genie:
                    return genie;
                default:
                    return null;
            }
        }

        internal static OverviewData Build(OverviewContext context)
        {
            OverviewData data = new OverviewData();
            common.Fill(context, data);
            IOverviewProvider species = For(context.Primary);
            if (species != null)
            {
                species.Fill(context, data);
            }
            return data;
        }

        private static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        internal static string GetRomanNumeral(int value)
        {
            return value >= 1 && value <= Numerals.Length ? Numerals[value - 1] : value.ToString();
        }

        private sealed class CommonOverview : IOverviewProvider
        {
            public void Fill(OverviewContext context, OverviewData data)
            {
                SimIdentity identity = context.Identity;
                data.LifeStateTitle = JournalText.Format("Arcana.LifeState.Header", identity.LifeState);
                data.LifeStateText = LifeStateDescriptions.For(identity);
                data.LifeStateIcon = OverviewIcons.Species(context.Primary);
                data.LifeStateArt = OverviewIcons.Art(context.Primary);

                string rank = OccultRankLabel.Rank(identity, context.Selection);
                if (rank.Length != 0)
                {
                    data.RankTitle = JournalText.Format("Arcana.Journal.Overview.Rank.Header", rank);
                    data.RankLevel = 1;
                }
                else if (OccultRankLabel.FirstRank(context.Primary).Length != 0)
                {
                    data.RankTitle = JournalText.Format("Arcana.Journal.Overview.Rank.Header", OccultRankLabel.FirstRank(context.Primary));
                    data.RankDescription = OccultRankLabel.FirstRankDescription(context.Primary, identity.FirstName);
                }
                else
                {
                    data.RankTitle = JournalText.Get("Arcana.Journal.Overview.Rank.Unranked");
                    data.RankDescription = JournalText.Get("Arcana.Journal.Overview.Rank.Unimplemented");
                }

                StatusField power = context.Power;
                if (power != null && power.Available)
                {
                    data.Statistics.Add(new OverviewRow(power.Icon, power.Label, "", power.Caption, power.Tip));
                }
                try
                {
                    AttributeSources.AddRows(context, data);
                }
                catch (ResetException)
                {
                    throw;
                }
                catch (Exception error)
                {
                    JournalBootstrap.ReportOnce("Reading Overview attributes", error);
                }
            }
        }

        private static void AddKnowledge(OverviewContext context, OverviewData data)
        {
            for (int position = 0; position < KnowledgeNames.Length; position++)
            {
                int category = GrimoirePage.CategoryOrder[position];
                if (category == (int)SpellCategory.Enchantment && context.Primary != OccultTypes.Fairy) continue;
                data.Knowledge.Add(new OverviewRow(context.KnowledgeIcon(category), KnowledgeNames[category], "",
                    context.KnowledgeCount(category).ToString()));
            }
        }

        private static readonly string[] KnowledgeNames = {
            JournalText.Get("Arcana.Journal.Overview.Knowledge.Spells"), JournalText.Get("Arcana.Journal.Overview.Knowledge.Charms"),
            JournalText.Get("Arcana.Journal.Overview.Knowledge.Curses"), JournalText.Get("Arcana.Journal.Overview.Knowledge.Rituals"),
            JournalText.Get("Arcana.Journal.Overview.Knowledge.Abilities"), JournalText.Get("Arcana.Journal.Overview.Knowledge.Enchantments")
        };

        private sealed class MagicalOverview : IOverviewProvider
        {
            public void Fill(OverviewContext context, OverviewData data)
            {
                AddKnowledge(context, data);
                PerkRecord perks = FairyProgressStore.Ledger.ReadCommitted(context.Identity.Description);
                int capacity = FairyEnchantments.Capacity(perks);
                string limit = capacity < 0 ? JournalText.Get("Arcana.Journal.Overview.Enchantments.Unlimited") : capacity.ToString();
                string title = JournalText.Get("Arcana.Journal.Overview.Attributes.ActiveEnchantments");
                OverviewTip tip = new OverviewTip(title, JournalText.Get("Arcana.Journal.Overview.Enchantments.Tagline"),
                    JournalText.Get("Arcana.Journal.Overview.Enchantments.Body"));
                data.Statistics.Add(new OverviewRow(context.KnowledgeIcon((int)SpellCategory.Enchantment), title, "",
                    JournalText.Format("Arcana.Journal.Overview.Enchantments.Value", FairyEnchantments.ActiveCount(context.Identity.SimDescriptionId), limit), tip));
                PowerSelection selection = context.Selection;
                if (selection == null || !selection.Available) return;
                data.RankDescription = FairyRanks.Description(selection.Rank, context.Identity.FirstName);
                data.RankLevel = (int)selection.Rank + 1;
                AddPerks(context, data);
            }
        }

        private sealed class GenieOverview : IOverviewProvider
        {
            public void Fill(OverviewContext context, OverviewData data)
            {
                AddKnowledge(context, data);
                Rank rank;
                if (!GenieRanks.TryRead(context.Identity.Description, out rank)) return;
                data.RankDescription = GenieRanks.Description(rank, context.Identity.FirstName);
                data.RankLevel = (int)rank + 1;
                AddPerks(context, data);
            }
        }

        private sealed class WitchOverview : IOverviewProvider
        {
            public void Fill(OverviewContext context, OverviewData data)
            {
                AddKnowledge(context, data);

                PowerSelection selection = context.Selection;
                if (selection == null || !selection.Available)
                {
                    return;
                }

                int rank = (int)selection.Rank;
                data.RankDescription = WitchRankDescriptions.For(rank, context.Identity.FirstName);
                data.RankLevel = rank + 1;
                AddPerks(context, data);
            }
        }

        private static void AddPerks(OverviewContext context, OverviewData data)
        {
            PowerSelection selection = context.Selection;
            if (selection == null || !selection.Available)
            {
                return;
            }

            OccultTree tree = selection.Tree;
            for (int unlock = PerkProgression.RankCount - 1; unlock >= 0; unlock--)
            {
                foreach (Perk perk in tree.Perks)
                {
                    int bought = selection.Acquired(perk);
                    if ((int)perk.Rank != unlock || bought <= 0)
                    {
                        continue;
                    }
                    data.Perks.Add(new OverviewRow(context.PerkIcon(perk), perk.Name,
                        perk.Tiers > 1 ? JournalText.Format("Arcana.Common.CompactRatio", bought, perk.Tiers) : "",
                        JournalText.Format("Arcana.Journal.Overview.Perks.UnlockRank", GetRomanNumeral(unlock + 1)), PerkTip(tree, perk, bought, selection.SimName)));
                }
            }
            data.PerkCount = data.Perks.Count;
        }

        private static OverviewTip PerkTip(OccultTree tree, Perk perk, int bought, string simName)
        {
            string description = perk.Describe(bought - 1, simName);
            string body = perk.Tiers > 1 ? JournalText.Format("Arcana.Journal.Overview.Perks.OwnedRank", bought, perk.Tiers, description) : description;
            return new OverviewTip(perk.Name, perk.Tagline, body, tree.BenefitsFor(perk, bought - 1));
        }
    }

    internal static class WitchRankDescriptions
    {
        private const string Placeholder = "{Name}";
        private static readonly string[] Descriptions =
        {
            "Arcana.Witch.Rank.Description.Novice",
            "Arcana.Witch.Rank.Description.Apprentice",
            "Arcana.Witch.Rank.Description.Adept",
            "Arcana.Witch.Rank.Description.Master",
            "Arcana.Witch.Rank.Description.HighWitch"
        };

        internal static string For(int rank, string firstName)
        {
            int index = Math.Max(0, Math.Min(Descriptions.Length - 1, rank));
            string name = string.IsNullOrEmpty(firstName) ? JournalText.Get("Arcana.Common.ThisSim") : firstName;
            return JournalText.Get(Descriptions[index]).Replace(Placeholder, name);
        }
    }

    internal static class OverviewIcons
    {
        internal static UIImage Art(OccultTypes primary)
        {
            ulong instance = OccultAssetData.LifeStateArt(primary);
            return instance == 0ul ? null : StatusReaders.StatusIcon(instance);
        }

        internal static UIImage Species(OccultTypes primary)
        {
            if (primary == OccultTypes.None)
            {
                return null;
            }

            ulong instance = OccultAssetData.StatusIcon(primary, false);
            UIImage skill = instance == 0ul ? null : StatusReaders.StatusIcon(instance);
            if (primary == OccultTypes.Witch && skill != null)
            {
                return skill;
            }
            return OccultMeter.MeterIcon(primary) ?? skill;
        }
    }

    internal sealed class OverviewList
    {
        internal const float RowHeight = 42f;
        private const float IconSize = 30f;
        private const float FillShare = 0.88f;
        private const float MaxRowHeight = 84f;
        private const float MaxIconSize = 56f;
        private const float IconShare = 0.66f;
        private const float MinCompactRow = 30f;
        private const float CompactIconShare = 0.7f;
        private const float MinCompactIcon = 20f;
        private const int RowControls = 6;
        private const float Padding = 14f;
        private const float EdgePadding = 22f;
        private const float IconGap = 10f;
        private const float ScrollWidth = 15f;
        private const float ArrowHeight = 15f;
        private const float StripInset = 3f;
        private const float StripGap = 4f;
        private const int WheelRows = 1;

        private readonly JournalWindow journal;
        private readonly int capacity;
        private readonly bool fill;
        private readonly bool compact;
        private readonly float detailWidth;
        private readonly float valueWidth;
        private readonly Window[] icons;
        private readonly ImageDrawable[] iconImages;
        private readonly Text[] names;
        private readonly Text[] details;
        private readonly Text[] values;
        private readonly Window[] rules;
        private readonly Window[] hits;
        private readonly int[] hitRows;
        private readonly Window track;
        private readonly Button thumb;
        private readonly Button up;
        private readonly Button down;
        private readonly Text empty;
        private readonly List<OverviewRow> rows = new List<OverviewRow>();
        private bool visible;
        private bool barShown;
        private bool reviveQueued;
        private int first;
        private int slots;
        private float rowHeight = RowHeight;
        private float iconSize = IconSize;
        private float rowsTop;
        private float listHeight;
        private float listLeft;
        private float listTop;
        private float listWidth;
        private float scrollLeft;
        private float scrollTop;
        private float trackHeight;
        private float thumbSize;
        private float travel;
        private bool dragging;
        private float dragOffset;

        internal OverviewList(JournalWindow journal, uint firstId, int capacity, Window body, string emptyMessage,
            float detailWidth, float valueWidth, bool fill, bool compact)
        {
            this.journal = journal;
            this.capacity = capacity;
            this.fill = fill;
            this.compact = compact;
            slots = capacity;
            this.detailWidth = detailWidth;
            this.valueWidth = valueWidth;
            icons = new Window[capacity];
            iconImages = new ImageDrawable[capacity];
            names = new Text[capacity];
            details = new Text[capacity];
            values = new Text[capacity];
            rules = new Window[capacity];
            hits = new Window[capacity];
            hitRows = new int[capacity];
            for (int i = 0; i < capacity; i++)
            {
                uint id = firstId + (uint)(i * RowControls);
                icons[i] = journal.Control<Window>(id);
                iconImages[i] = icons[i].Drawable as ImageDrawable;
                names[i] = journal.Label(id + 1, "", 0, 0, 100, RowHeight);
                details[i] = journal.Label(id + 2, "", 0, 0, 100, RowHeight);
                values[i] = journal.Label(id + 3, "", 0, 0, 100, RowHeight);
                rules[i] = journal.Control<Window>(id + 4);
                icons[i].IgnoreMouse = true;
                names[i].IgnoreMouse = true;
                details[i].IgnoreMouse = true;
                values[i].IgnoreMouse = true;
                rules[i].IgnoreMouse = true;
                hits[i] = journal.Control<Window>(id + 5);
                hits[i].IgnoreMouse = false;
                hits[i].MouseWheel += OnWheel;
                hits[i].CreateTooltipCallbackFunction = TooltipFor(i);
                hits[i].Visible = false;
                hitRows[i] = -1;
            }

            uint parts = firstId + NativeLayouts.OverviewScrollOffset;
            track = journal.Control<Window>(parts);
            track.IgnoreMouse = false;
            thumb = journal.Button(parts + 1, "", 0, 0, ScrollWidth, 28, delegate {  });
            up = journal.Button(parts + 2, "", 0, 0, ScrollWidth, ArrowHeight, delegate { ScrollBy(-1); });
            down = journal.Button(parts + 3, "", 0, 0, ScrollWidth, ArrowHeight, delegate { ScrollBy(1); });
            empty = journal.Label(parts + 4, emptyMessage, 0, 0, 100, 40);

            body.MouseWheel += OnWheel;
            track.MouseWheel += OnWheel;
            thumb.MouseWheel += OnWheel;
            up.MouseWheel += OnWheel;
            down.MouseWheel += OnWheel;
            track.MouseDown += OnTrackDown;
            thumb.MouseDown += OnThumbDown;
            thumb.MouseMove += OnThumbMove;
            thumb.MouseUp += OnThumbUp;
            journal.RootWindow.MouseUp += OnThumbUp;
            Show(false);
        }

        internal void SetRows(List<OverviewRow> incoming)
        {
            if (HasSameRows(incoming))
            {
                return;
            }
            rows.Clear();
            if (incoming != null)
            {
                rows.AddRange(incoming);
            }
            Refresh();
        }

        internal void Show(bool show)
        {
            visible = show;
            Refresh();
        }

        private bool HasSameRows(List<OverviewRow> incoming)
        {
            int count = incoming == null ? 0 : incoming.Count;
            if (count != rows.Count)
            {
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                OverviewRow first = rows[i];
                OverviewRow second = incoming[i];
                if (first.Icon != second.Icon || first.Name != second.Name || first.Detail != second.Detail || first.Value != second.Value || !OverviewTip.Same(first.Tip, second.Tip))
                {
                    return false;
                }
            }
            return true;
        }

        internal void Layout(float left, float top, float width, float height)
        {
            listLeft = left;
            listTop = top;
            listWidth = width;
            listHeight = height;
            Fit();
            PlaceRows();

            scrollLeft = left + width - ScrollWidth - StripInset;
            scrollTop = top + StripInset;
            trackHeight = height - 2f * StripInset - 2f * ArrowHeight;
            journal.Place(up, scrollLeft, scrollTop, ScrollWidth, ArrowHeight);
            journal.Place(track, scrollLeft, scrollTop + ArrowHeight, ScrollWidth, trackHeight);
            journal.Place(down, scrollLeft, scrollTop + ArrowHeight + trackHeight, ScrollWidth, ArrowHeight);
            journal.Place(empty, left, top, width, height);
            Refresh();
        }

        private void Fit()
        {
            float nextRow = RowHeight;
            float nextIcon = IconSize;
            int nextSlots = capacity;
            if (listHeight > 0f)
            {
                if (fill && rows.Count > 0)
                {
                    nextRow = Math.Max(RowHeight, Math.Min(MaxRowHeight, (float)Math.Floor(listHeight * FillShare / rows.Count)));
                    nextIcon = Math.Max(IconSize, Math.Min(MaxIconSize, (float)Math.Floor(nextRow * IconShare)));
                }
                else if (compact && rows.Count > (int)Math.Floor(listHeight / RowHeight + 0.001f))
                {
                    nextRow = Math.Max(MinCompactRow, (float)Math.Floor(listHeight / rows.Count));
                    nextIcon = Math.Max(MinCompactIcon, Math.Min(IconSize, (float)Math.Floor(nextRow * CompactIconShare)));
                }
                nextSlots = Math.Max(1, Math.Min(capacity, (int)Math.Floor(listHeight / nextRow + 0.001f)));
            }

            float nextTop = 0f;
            if (fill && listHeight > 0f && rows.Count > 0 && rows.Count <= nextSlots)
            {
                nextTop = (float)Math.Floor((listHeight - rows.Count * nextRow) / 2f);
            }

            if (nextRow != rowHeight || nextIcon != iconSize || nextSlots != slots || nextTop != rowsTop)
            {
                rowHeight = nextRow;
                iconSize = nextIcon;
                slots = nextSlots;
                rowsTop = nextTop;
                PlaceRows();
            }
        }

        private void PlaceRows()
        {
            if (listWidth <= 0f)
            {
                return;
            }
            float rowWidth = barShown ? listWidth - ScrollWidth - StripInset - StripGap : listWidth;
            float ruleInset = fill ? 0f : Padding;
            float textLeft = listLeft + Padding + iconSize + IconGap;
            float valueLeft = listLeft + rowWidth - (barShown ? Padding : EdgePadding) - valueWidth;
            float detailLeft = valueLeft - detailWidth;
            float nameWidth = Math.Max(1f, detailLeft - textLeft - IconGap);
            for (int i = 0; i < capacity; i++)
            {
                float y = listTop + rowsTop + i * rowHeight;
                journal.Place(icons[i], listLeft + Padding, y + (float)Math.Floor((rowHeight - iconSize) / 2f), iconSize, iconSize);
                journal.Place(names[i], textLeft, y, nameWidth, rowHeight);
                journal.Place(details[i], detailLeft, y, detailWidth, rowHeight);
                journal.Place(values[i], valueLeft, y, valueWidth, rowHeight);
                journal.Place(rules[i], listLeft + ruleInset, y + rowHeight - 1f, rowWidth - 2f * ruleInset, 1f);
                journal.Place(hits[i], listLeft, y, rowWidth, rowHeight);
            }
        }

        internal void ApplyInk(Color ink, Color accent, Color muted)
        {
            for (int i = 0; i < capacity; i++)
            {
                names[i].TextColor = ink;
                values[i].TextColor = ink;
                details[i].TextColor = accent;
            }
            empty.TextColor = muted;
        }

        private int GetMaxScroll()
        {
            return Math.Max(0, rows.Count - slots);
        }

        private void Refresh()
        {
            Fit();
            first = Math.Max(0, Math.Min(first, GetMaxScroll()));
            int count = rows.Count;
            empty.Visible = visible && count == 0;
            int lastRule = fill ? Math.Min(slots, count - first) - 1 : slots - 1;
            bool hitsChanged = false;
            for (int i = 0; i < capacity; i++)
            {
                int index = first + i;
                bool show = visible && i < slots && index < count;
                names[i].Visible = show;
                details[i].Visible = show;
                values[i].Visible = show;
                rules[i].Visible = show && i < lastRule;
                hitsChanged |= UpdateHit(i, show ? index : -1);
                if (!show)
                {
                    icons[i].Visible = false;
                    continue;
                }

                OverviewRow row = rows[index];
                SetCaption(names[i], row.Name);
                SetCaption(details[i], row.Detail);
                SetCaption(values[i], row.Value);
                if (iconImages[i] != null && iconImages[i].Image != row.Icon)
                {
                    iconImages[i].Image = row.Icon;
                    icons[i].Invalidate();
                }
                icons[i].Visible = row.Icon != null;
            }
            RefreshScrollbar(visible && count > 0);
            if (hitsChanged)
            {
                QueueRevive();
            }
        }

        private bool UpdateHit(int slot, int index)
        {
            int target = index >= 0 && rows[index].Tip != null ? index : -1;
            if (hitRows[slot] == target)
            {
                return false;
            }
            hitRows[slot] = target;
            hits[slot].Visible = false;
            return target >= 0;
        }

        private void QueueRevive()
        {
            if (reviveQueued)
            {
                return;
            }
            reviveQueued = true;
            JournalBootstrap.RunLater(delegate
            {
                reviveQueued = false;
                for (int i = 0; i < capacity; i++)
                {
                    if (!hits[i].Disposed)
                    {
                        hits[i].Visible = visible && hitRows[i] >= 0;
                    }
                }
            });
        }

        private WindowBase.CreateTooltipCallback TooltipFor(int slot)
        {
            return delegate(Vector2 mouse, WindowBase window, ref Vector2 position)
            {
                int index = hitRows[slot];
                OverviewTip tip = index >= 0 && index < rows.Count ? rows[index].Tip : null;
                return tip == null ? null : PerkTooltip.Create(tip.Title, tip.Tagline, tip.Body, null, tip.Modifiers);
            };
        }

        internal static bool SetCaption(Text text, string caption)
        {
            if (text.Caption == caption)
            {
                return false;
            }
            text.Caption = caption;
            return true;
        }

        internal static void Reflow(Text text)
        {
            string caption = text.Caption;
            if (!string.IsNullOrEmpty(caption))
            {
                text.Caption = "";
                text.Caption = caption;
            }
        }

        private void RefreshScrollbar(bool shown)
        {
            int max = GetMaxScroll();
            bool scrollable = shown && max > 0;
            if (scrollable != barShown)
            {
                barShown = scrollable;
                PlaceRows();
            }
            track.Visible = scrollable;
            up.Visible = scrollable;
            down.Visible = scrollable;
            thumb.Visible = scrollable;
            if (!scrollable)
            {
                EndDrag();
                return;
            }

            up.Enabled = first > 0;
            down.Enabled = first < max;
            JournalTheme.TintArrow(up, up.Enabled);
            JournalTheme.TintArrow(down, down.Enabled);

            thumbSize = Math.Max(24f, trackHeight * slots / (float)rows.Count);
            travel = Math.Max(1f, trackHeight - thumbSize);
            journal.Place(thumb, scrollLeft, GetThumbTop(max), ScrollWidth, thumbSize);
        }

        private float GetThumbTop(int max)
        {
            return scrollTop + ArrowHeight + travel * first / (float)Math.Max(1, max);
        }

        private void ScrollBy(int delta)
        {
            int target = Math.Max(0, Math.Min(GetMaxScroll(), first + delta));
            if (target != first)
            {
                first = target;
                Refresh();
            }
        }

        private void OnWheel(WindowBase sender, UIMouseEventArgs args)
        {
            int delta = args.MouseWheelDelta;
            if (!visible || dragging || delta == 0 || GetMaxScroll() == 0)
            {
                return;
            }
            ScrollBy(delta > 0 ? -WheelRows : WheelRows);
            args.Handled = true;
        }

        private void OnTrackDown(WindowBase sender, UIMouseEventArgs args)
        {
            float y;
            if (!visible || dragging || GetMaxScroll() == 0 || !journal.TryGetCursorY(out y))
            {
                return;
            }
            ScrollBy(y < GetThumbTop(GetMaxScroll()) ? -slots : slots);
            args.Handled = true;
        }

        private void OnThumbDown(WindowBase sender, UIMouseEventArgs args)
        {
            float y;
            if (!visible || !journal.TryGetCursorY(out y))
            {
                return;
            }
            dragging = true;
            dragOffset = y - GetThumbTop(GetMaxScroll());
            UIManager.SetCaptureTarget(InputContext.kICMouse, thumb);
            args.Handled = true;
        }

        private void OnThumbMove(WindowBase sender, UIMouseEventArgs args)
        {
            float y;
            if (!dragging)
            {
                return;
            }
            if (!visible || UIManager.GetCaptureTarget(InputContext.kICMouse) != thumb)
            {
                dragging = false;
                return;
            }
            if (!journal.TryGetCursorY(out y))
            {
                return;
            }

            int max = GetMaxScroll();
            float fraction = (y - dragOffset - scrollTop - ArrowHeight) / travel;
            int target = Math.Max(0, Math.Min(max, (int)Math.Round(fraction * max)));
            if (target != first)
            {
                first = target;
                Refresh();
            }
            args.Handled = true;
        }

        private void OnThumbUp(WindowBase sender, UIMouseEventArgs args)
        {
            EndDrag();
        }

        private void EndDrag()
        {
            if (!dragging)
            {
                return;
            }
            dragging = false;
            if (thumb != null && !thumb.Disposed)
            {
                UIManager.ReleaseCapture(InputContext.kICMouse, thumb);
            }
        }

        internal void Release()
        {
            EndDrag();
        }
    }

    internal sealed class SimIdentity
    {
        internal readonly ObjectGuid Id;
        internal readonly string Name;
        internal readonly string LifeState;
        internal readonly OccultTypes Occults;
        internal readonly int Mood;
        internal readonly SimDescription Description;
        internal readonly ulong SimDescriptionId;

        private SimIdentity(ObjectGuid id, string name, string lifeState, OccultTypes occults, int mood,
            SimDescription description)
        {
            Id = id;
            Name = name;
            LifeState = lifeState;
            Occults = occults;
            Mood = mood;
            Description = description;
            SimDescriptionId = description == null ? 0UL : description.SimDescriptionId;
        }

        internal string FirstName
        {
            get
            {
                int space = Name.IndexOf(' ');
                return space > 0 ? Name.Substring(0, space) : Name;
            }
        }

        internal static SimIdentity Read(IHudModel model)
        {
            SimInfo info = model == null ? null : model.GetCurrentSimInfo();
            if (info == null || !info.mGuid.IsValid)
            {
                return null;
            }

            Sim sim = GlobalFunctions.ConvertGuidToObject<Sim>(info.mGuid);
            OccultTypes types = OccultsOf(info, sim);
            OccultTypes supported = JournalAccess.Filter(types);
            if (supported == OccultTypes.None)
            {
                return null;
            }

            SimDescription description = ReadDescription(model, info, sim);
            string name = info.mName;
            if (string.IsNullOrEmpty(name) && sim != null)
            {
                name = sim.FullName;
            }
            return new SimIdentity(info.mGuid, name ?? JournalText.Get("Arcana.Common.SelectedSim"),
                LifeStateName(types), supported, Math.Max(0, (int)info.mMood), description);
        }

        private static SimDescription ReadDescription(IHudModel model, SimInfo info, Sim sim)
        {
            if (sim != null && sim.SimDescription != null)
            {
                return sim.SimDescription;
            }
            if (info.UninstantiatedButInHousehold && info.UninstantiatedSimDescriptionId != 0UL)
            {
                return SimDescription.Find(info.UninstantiatedSimDescriptionId);
            }

            SimDescription selected = model.GetSimDescription() as SimDescription;
            Sim actor = selected == null ? null : selected.CreatedSim;
            return actor != null && actor.ObjectId == info.mGuid ? selected : null;
        }

        internal static OccultTypes ReadOccults(IHudModel model, out ObjectGuid id)
        {
            SimInfo info = model == null ? null : model.GetCurrentSimInfo();
            if (info == null || !info.mGuid.IsValid)
            {
                id = default(ObjectGuid);
                return OccultTypes.None;
            }

            id = info.mGuid;
            return OccultsOf(info, GlobalFunctions.ConvertGuidToObject<Sim>(info.mGuid));
        }

        private static OccultTypes OccultsOf(SimInfo info, Sim sim)
        {
            OccultTypes types = info.OccultInfo == null ? OccultTypes.None : info.OccultInfo.OccultType;
            if (sim != null)
            {
                if (sim.OccultManager != null)
                {
                    types |= sim.OccultManager.CurrentOccultTypes;
                }
                if (sim.SimDescription != null && sim.SimDescription.IsGhost)
                {
                    types |= OccultTypes.Ghost;
                }
            }
            return types & OccultAssetData.SupportedTypes;
        }

        private static string LifeStateName(OccultTypes types)
        {
            List<string> names = new List<string>();
            OccultTypes remaining = types;
            foreach (OccultTypes type in Enum.GetValues(typeof(OccultTypes)))
            {
                if (type == OccultTypes.None || (remaining & type) != type)
                {
                    continue;
                }
                remaining &= ~type;
                names.Add(LifeStateNames.For(type));
            }

            return string.Join(JournalText.Get("Arcana.LifeState.Separator"), names.ToArray());
        }

        internal UIImage Portrait(IHudModel model)
        {
            ThumbnailKey key = model.GetThumbnailForGameObject(Id, ThumbnailSize.Large, Mood);
            return UIManager.GetThumbnailImage(key);
        }
    }

    internal static class OccultRankLabel
    {
        internal static string FirstRankKey(OccultTypes primary)
        {
            switch (primary)
            {
                case OccultTypes.Witch: return "Uninitiated";
                case OccultTypes.Genie: return "Dormant";
                case OccultTypes.Fairy: return "Budding";
                default: return null;
            }
        }

        internal static string FirstRank(OccultTypes primary)
        {
            string key = FirstRankKey(primary);
            return key == null ? "" : JournalText.Get("Arcana." + LifeStateKey(primary) + ".Rank.Full." + key);
        }

        internal static string FirstRankDescription(OccultTypes primary, string firstName)
        {
            string key = FirstRankKey(primary);
            if (key == null) return "";
            string name = string.IsNullOrEmpty(firstName) ? JournalText.Get("Arcana.Common.ThisSim") : firstName;
            return JournalText.Get("Arcana." + LifeStateKey(primary) + ".Rank.Description." + key).Replace("{Name}", name);
        }

        private static string LifeStateKey(OccultTypes primary)
        {
            return primary == OccultTypes.Witch ? "Witch" : primary == OccultTypes.Genie ? "Genie" : "Fairy";
        }

        internal static string Rank(SimIdentity identity, PowerSelection witchProgress)
        {
            OccultTypes primary = OccultAssetData.Primary(identity.Occults);
            global::Arcana.Rank genieRank;
            if (primary == OccultTypes.Genie && GenieRanks.TryRead(identity.Description, out genieRank))
            {
                return GenieRanks.FullName(genieRank);
            }
            global::Arcana.Rank fairyRank;
            if (primary == OccultTypes.Fairy && FairyRankReader.TryRead(identity.Description, out fairyRank))
            {
                return FairyRanks.FullName(fairyRank);
            }
            if (primary == OccultTypes.Witch && witchProgress != null && witchProgress.Available)
            {
                return WitchTree.Tree.RankLabel((int)witchProgress.Rank);
            }
            return "";
        }

        internal static string For(SimIdentity identity, PowerSelection witchProgress)
        {
            OccultTypes primary = OccultAssetData.Primary(identity.Occults);
            string rank = Rank(identity, witchProgress);
            if (rank.Length == 0) rank = FirstRank(primary);
            string lifeState = LifeStateNames.For(primary);
            return rank.Length == 0 ? lifeState : JournalText.Format("Arcana.Common.WithQualifier", lifeState, rank);
        }
    }

    internal static class LifeStateNames
    {
        internal static string For(OccultTypes state)
        {
            switch (state)
            {
                case OccultTypes.Vampire: return JournalText.Get("Arcana.LifeState.Name.Vampire");
                case OccultTypes.Genie: return JournalText.Get("Arcana.LifeState.Name.Genie");
                case OccultTypes.Werewolf: return JournalText.Get("Arcana.LifeState.Name.Werewolf");
                case OccultTypes.Ghost: return JournalText.Get("Arcana.LifeState.Name.Ghost");
                case OccultTypes.Fairy: return JournalText.Get("Arcana.LifeState.Name.Fairy");
                case OccultTypes.Witch: return JournalText.Get("Arcana.LifeState.Name.Witch");
                case OccultTypes.Mermaid: return JournalText.Get("Arcana.LifeState.Name.Mermaid");
                default: return "";
            }
        }
    }

    internal static class LifeStateDescriptions
    {
        private static readonly OccultTypes[] States =
        {
            OccultTypes.Vampire, OccultTypes.Witch, OccultTypes.Werewolf, OccultTypes.Fairy,
            OccultTypes.Genie, OccultTypes.Ghost, OccultTypes.Mermaid
        };

        private static readonly string[] Descriptions =
        {
            "Arcana.LifeState.Description.Vampire",
            "Arcana.LifeState.Description.Witch",
            "Arcana.LifeState.Description.Werewolf",
            "Arcana.LifeState.Description.Fairy",
            "Arcana.LifeState.Description.Genie",
            "Arcana.LifeState.Description.Ghost",
            "Arcana.LifeState.Description.Mermaid"
        };

        internal static string For(SimIdentity identity)
        {
            for (int i = 0; i < States.Length; i++)
            {
                if ((identity.Occults & States[i]) != OccultTypes.None)
                {
                    return JournalText.Get(Descriptions[i]);
                }
            }

            return "";
        }
    }
}
