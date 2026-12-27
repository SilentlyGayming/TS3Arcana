namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;
    using global::Sims3.UI.Hud;

    // Layout and geometry

    internal static class WindowGeometry
    {
        internal const float Width = 1386f;
        internal const float Height = 974f;
        internal const float ContentLeft = 24f;
        internal const float ContentTop = 144f;
        internal const float RightMargin = 32f;
        internal const float BottomMargin = 102f;
        internal const float ContentRight = Width - RightMargin;
        internal const float ContentBottom = Height - BottomMargin;
        internal const float ContentInset = 24f;
        internal const float ContentWidth = ContentRight - ContentLeft;
        internal const float ContentHeight = ContentBottom - ContentTop;
    }

    internal static class HeaderLayout
    {
        internal const float PanelTop = 32f;
        internal const float PanelWidth = 388f;
        internal const float RightMargin = 36f;
        internal const float PanelGap = 12f;
        internal const float Padding = 12f;
        internal const float IconSize = 24f;
        internal const float IconGap = 8f;
        internal const float LabelWidth = 136f;
        internal const float LabelGap = 8f;
        internal const float BarWidth = 104f;
        internal const float BarHeight = 12f;
        internal const float BarGap = 8f;
        internal const float ValueWidth = 76f;
        internal const float RowHeight = 24f;
        internal const float RowPitch = 34f;
        internal const float FirstRowCenter = 19f;

        internal static float PanelRight(float windowWidth) { return windowWidth - RightMargin; }
        internal static float PanelLeft(float windowWidth) { return PanelRight(windowWidth) - PanelWidth; }
        internal static float RowCenter(int row) { return PanelTop + FirstRowCenter + row * RowPitch; }
        internal static float IconLeft(float windowWidth) { return PanelLeft(windowWidth) + Padding; }
        internal static float LabelLeft(float windowWidth) { return IconLeft(windowWidth) + IconSize + IconGap; }
        internal static float BarLeft(float windowWidth) { return LabelLeft(windowWidth) + LabelWidth + LabelGap; }
        internal static float ValueLeft(float windowWidth) { return BarLeft(windowWidth) + BarWidth + BarGap; }
    }

    internal struct HeaderMeterBounds
    {
        private const float LeftInset = 4f;
        private const float RightInset = 7f;
        private const float SparkleCapInset = 2f;
        private const float SparkleHeight = 5f;

        internal readonly Rect Track;
        internal readonly Rect Fill;
        internal readonly Rect SparkleClip;

        internal HeaderMeterBounds(Rect track, float fraction)
        {
            Track = track;
            float horizontalScale = track.Width / HeaderLayout.BarWidth;
            float innerLeft = track.TopLeft.x + LeftInset * horizontalScale;
            float innerRight = track.BottomRight.x - RightInset * horizontalScale;

            float clamped = fraction > 0f ? Math.Min(fraction, 1f) : 0f;
            float end = clamped == 1f ? innerRight : innerLeft + (innerRight - innerLeft) * clamped;
            Fill = new Rect(innerLeft, track.TopLeft.y, end, track.BottomRight.y);

            float inset = SparkleCapInset * horizontalScale;
            float height = SparkleHeight * track.Height / HeaderLayout.BarHeight;
            float y = track.TopLeft.y + (track.Height - height) * .5f;
            float left = Math.Min(Fill.BottomRight.x, innerLeft + inset);
            float right = Math.Max(left, Math.Min(Fill.BottomRight.x, innerRight - inset));
            SparkleClip = new Rect(left, y, right, y + height);
        }

        internal Rect FillArt
        {
            get
            {
                return NativeLayouts.Box(Track.TopLeft.x - Fill.TopLeft.x,
                    Track.TopLeft.y - Fill.TopLeft.y, Track.Width, Track.Height);
            }
        }
    }

    internal static class SPJournalBaseLayout
    {
        private static readonly Color ArrowEnabled = new Color(0xFFFFFFFF);
        private static readonly Color ArrowDisabled = new Color(0xFFAEB9CC);

        internal static void TintArrow(Button arrow, bool enabled)
        {
            Color shade = enabled ? ArrowEnabled : ArrowDisabled;
            if (arrow.ShadeColor.ARGB == shade.ARGB) return;
            arrow.ShadeColor = shade;
            arrow.Invalidate();
        }

        internal static void ApplyHud(Button book, Window glyph, Button familyTree, WindowBase panel)
        {
            try
            {
                CopyFace(Frame(book.Drawable), Frame(familyTree.Drawable));
                Window zodiac = NativeLayouts.Find<Window>(panel, NativeLayouts.Zodiac);
                if (zodiac != null && !zodiac.Disposed)
                {
                    Color shade = zodiac.ShadeColor;
                    if (shade.Alpha != 0 && shade.ARGB != 0xFF002D74 && shade.ARGB != 0xFFFFFFFF)
                    {
                        glyph.ShadeColor = shade;
                    }
                }
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Reading the active UI skin for the HUD button", error);
            }
        }

        internal static JournalFrames ApplyDialog(Dialog journal)
        {
            JournalFrames frames = new JournalFrames(journal);
            UseDonor("HUDCollectionJournalDialog", 1, delegate(WindowBase donor)
            {
                frames.StyleCollection(donor);
                StyleClose(journal, donor);
            });
            frames.HasTwoButtonFace = StyleTwoButtonFrame(frames.TwoButtonFace);
            StyleCancel(journal);
            UseDonor("ThreeButtonDialog", 0x10000, delegate(WindowBase donor)
            {
                Text message = NativeLayouts.Find<Text>(donor, 1);
                if (message != null && message.TextColor.Alpha != 0)
                {
                    Color color = message.TextColor;
                    for (uint i = 0; ; i++)
                    {
                        WindowBase child = journal.GetChildByIndex(i);
                        if (child == null)
                        {
                            break;
                        }
                        Text label = child as Text;
                        if (label != null)
                        {
                            label.TextColor = color;
                        }
                    }
                }

                Button sample = NativeLayouts.Find<Button>(donor, 2);
                if (sample != null)
                {
                    StyleCounters(journal, Frame(sample.Drawable));
                }
            });
            for (uint i = 0; i < SPJournalGrimoire.CategoryCount; i++)
            {
                Text caption = NativeLayouts.Find<Text>(journal, NativeLayouts.GrimoireFirstCaption + i);
                if (caption != null)
                {
                    caption.TextColor = new Color(0xFF0B246E);
                }
            }
            uint[] headerIds = {
                NativeLayouts.GrimoireListTitle,
                NativeLayouts.GrimoireTierHeader,
                NativeLayouts.GrimoireCostHeader,
                NativeLayouts.GrimoireTypeHeader,
                NativeLayouts.GrimoireIngredientsHeader,
                NativeLayouts.GrimoireDescriptionName,
                NativeLayouts.GrimoireDescriptionText
            };
            foreach (uint id in headerIds)
            {
                Text heading = NativeLayouts.Find<Text>(journal, id);
                if (heading != null)
                {
                    heading.TextColor = new Color(0xFF0B246E);
                }
            }
            Text empty = NativeLayouts.Find<Text>(journal, NativeLayouts.GrimoireEmptyList);
            if (empty != null) empty.TextColor = new Color(0xFF0B246E);
            uint[] mutedIds = { NativeLayouts.GrimoireDescriptionMeta, NativeLayouts.GrimoireDescriptionCost, NativeLayouts.GrimoireDescriptionPrompt, NativeLayouts.GrimoireDescriptionIngredients, NativeLayouts.GrimoireDescriptionDuration };
            foreach (uint id in mutedIds)
            {
                Text note = NativeLayouts.Find<Text>(journal, id);
                if (note != null) note.TextColor = new Color(0xFF5F78A3);
            }
            for (uint row = 0; row < SPJournalGrimoire.VisibleRows; row++)
            {
                Text type = NativeLayouts.Find<Text>(journal, NativeLayouts.GrimoireFirstRowType + row);
                if (type != null) type.TextColor = new Color(0xFF0B246E);
                uint first = NativeLayouts.GrimoireFirstRow + row * 5;
                for (uint field = 2; field <= 4; field++)
                {
                    Text cell = NativeLayouts.Find<Text>(journal, first + field);
                    if (cell != null) cell.TextColor = new Color(0xFF0B246E);
                }
            }
            return frames;
        }

        internal static void ApplyTooltip(Window frame, Text title, Text tagline, Text body)
        {
            UseDonor("SimpleTextTooltip", 1, delegate(WindowBase donor)
            {
                StdDrawable source = DialogFrame(donor);
                StdDrawable target = Frame(frame.Drawable);
                if (source == null || target == null || source[DrawableBase.ControlStates.kNormal] == null)
                {
                    return;
                }

                CopyFace(target, source);
                frame.Invalidate();

                Text sample = donor as Text;
                if (sample != null)
                {
                    Color color = sample.TextColor;
                    if (color.Alpha != 0)
                    {
                        title.TextColor = color;
                        body.TextColor = color;
                    }
                    uint font = sample.TextStyle;
                    if (font != 0)
                    {
                        tagline.TextStyle = font;
                        body.TextStyle = font;
                    }
                }
            });
        }

        private static void StyleClose(Dialog journal, WindowBase donor)
        {
            Button sample = NativeLayouts.Find<Button>(donor, NativeLayouts.CollectionOkay);
            Button close = NativeLayouts.Find<Button>(journal, NativeLayouts.Close);
            if (sample == null || close == null)
            {
                return;
            }

            CopyFace(Frame(close.Drawable), Frame(sample.Drawable));
            if (sample.ShadeColor.Alpha != 0)
            {
                close.ShadeColor = sample.ShadeColor;
            }

            foreach (SPJournalOccult occult in SPJournalOccult.All)
            {
                Window help = occult.Tree == null ? null
                    : NativeLayouts.Find<Window>(journal, occult.Tree.Id(PageControl.Page, (int)PageSlot.PointsHelpOuter));
                if (help != null && !help.Disposed)
                {
                    CopyFace(Frame(help.Drawable), Frame(close.Drawable));
                    help.ShadeColor = close.ShadeColor;
                    help.Invalidate();
                }
            }
        }

        private static readonly ulong[] TwoButtonLayouts =
        {
            0x54D0A9831E5754E7UL,
            0xB73E807A1250DC6FUL,
            0xBD8616686C83937BUL
        };
        private static readonly int[] TwoButtonExports = { 1, 1, 0x10000 };

        private static bool StyleTwoButtonFrame(Window footer)
        {
            StdDrawable target = Frame(footer.Drawable);
            if (target == null)
            {
                return false;
            }

            for (int i = 0; i < TwoButtonLayouts.Length; i++)
            {
                Layout layout = null;
                try
                {
                    layout = UIManager.LoadLayout(new ResourceKey(TwoButtonLayouts[i], 0x025C95B6, 0));
                    if (!NativeUi.HasLayout(layout))
                    {
                        continue;
                    }
                    WindowBase donor = layout.GetWindowByExportID(TwoButtonExports[i]);
                    if (donor == null || donor.Disposed)
                    {
                        continue;
                    }
                    StdDrawable source = DialogFrame(donor);
                    if (source == null || source[DrawableBase.ControlStates.kNormal] == null)
                    {
                        continue;
                    }

                    CopyFace(target, source);
                    footer.ShadeColor = donor.ShadeColor;
                    footer.Invalidate();
                    return true;
                }
                catch (ResetException)
                {
                    throw;
                }
                catch (Exception error)
                {
                    JournalBootstrap.ReportOnce("Loading a two-button frame donor", error);
                }
                finally
                {
                    NativeLayouts.Release(layout, false);
                }
            }
            return false;
        }

        private static void StyleCancel(Dialog journal)
        {
            Button checkmark = NativeLayouts.Find<Button>(journal, NativeLayouts.Close);
            Button cancel = NativeLayouts.Find<Button>(journal, NativeLayouts.Cancel);
            if (checkmark == null || cancel == null)
            {
                return;
            }

            CopyFace(Frame(cancel.Drawable), Frame(checkmark.Drawable));
            cancel.ShadeColor = checkmark.ShadeColor;
            cancel.Invalidate();
        }

        private static void StyleCounters(Dialog journal, StdDrawable face)
        {
            foreach (SPJournalOccult occult in SPJournalOccult.All)
            {
                OccultTree tree = occult.Tree;
                for (int i = 0; tree != null && i < tree.Perks.Length; i++)
                {
                    StyleFace(NativeLayouts.Find<Window>(journal, tree.Id(PageControl.CounterPlate, i)), face);
                }
            }
        }

        private static void StyleFace(Window target, StdDrawable face)
        {
            if (target != null)
            {
                CopyFace(Frame(target.Drawable), face);
                target.Invalidate();
            }
        }

        private static void UseDonor(string name, int export, Action<WindowBase> apply)
        {
            try
            {
                Layout layout = UIManager.LoadLayout(NativeLayouts.Key(name));
                try
                {
                    if (NativeUi.HasLayout(layout))
                    {
                        WindowBase donor = layout.GetWindowByExportID(export);
                        if (donor != null && !donor.Disposed)
                        {
                            apply(donor);
                        }
                    }
                }
                finally
                {
                    NativeLayouts.Release(layout, false);
                }
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Loading native donor layout " + name, error);
            }
        }

        internal static StdDrawable DialogFrame(WindowBase dialog)
        {
            return Frame(NativeUi.DialogDrawable(dialog));
        }

        internal static StdDrawable Frame(DrawableBase drawable)
        {
            MultiDrawable layers = drawable as MultiDrawable;
            return layers == null ? drawable as StdDrawable : layers[0] as StdDrawable;
        }

        internal static void CopyFace(StdDrawable target, StdDrawable source)
        {
            if (CopyImages(target, source))
            {
                target.ScaleType = source.ScaleType;
                target.ScaleAmount = source.ScaleAmount;
                target.ScaleArea = source.ScaleArea;
            }
        }

        private static bool CopyImages(StdDrawable target, StdDrawable source)
        {
            if (source == null || target == null || source[DrawableBase.ControlStates.kNormal] == null)
            {
                return false;
            }

            for (int i = 0; i < 8; i++)
            {
                DrawableBase.ControlStates state = (DrawableBase.ControlStates)i;
                UIImage image = source[state];
                if (image != null)
                {
                    target[state] = image;
                }
            }
            return true;
        }
    }

    // Frames, tabs and header

    internal sealed class JournalFrames
    {
        private const float FooterWidth = 144f;
        private const float FooterHeight = 86f;

        private readonly Dialog journal;
        private readonly Window upper;
        private readonly Window lowerLeft;
        private readonly Window footer;
        private readonly Window upperFace;
        private readonly Window lowerLeftFace;
        private readonly Window singleButtonFace;
        internal readonly Window TwoButtonFace;
        internal bool HasTwoButtonFace;

        internal JournalFrames(Dialog journal)
        {
            this.journal = journal;
            upper = Clip(NativeLayouts.FrameUpper);
            lowerLeft = Clip(NativeLayouts.FrameLowerLeft);
            footer = Clip(NativeLayouts.FrameFooter);
            upperFace = Face(upper, NativeLayouts.FrameUpper + 1);
            lowerLeftFace = Face(lowerLeft, NativeLayouts.FrameLowerLeft + 1);
            singleButtonFace = Face(footer, NativeLayouts.FrameFooter + 1);
            TwoButtonFace = Face(footer, NativeLayouts.FrameFooter + 2);
        }

        private Window Clip(uint id)
        {
            Window clip = NativeLayouts.Require<Window>(journal, id);
            clip.Clip = true;
            clip.IgnoreMouse = true;
            return clip;
        }

        private static Window Face(Window clip, uint id)
        {
            Window face = NativeLayouts.Require<Window>(clip, id);
            face.IgnoreMouse = true;
            return face;
        }

        internal void StyleCollection(WindowBase donor)
        {
            StdDrawable face = SPJournalBaseLayout.DialogFrame(donor);
            Apply(upperFace, face, donor.ShadeColor);
            Apply(lowerLeftFace, face, donor.ShadeColor);
            Apply(singleButtonFace, face, donor.ShadeColor);
        }

        private static void Apply(Window target, StdDrawable face, Color shade)
        {
            SPJournalBaseLayout.CopyFace(SPJournalBaseLayout.Frame(target.Drawable), face);
            target.ShadeColor = shade;
            target.Invalidate();
        }

        internal void Layout(float scale)
        {
            float width = journal.Area.Width;
            float height = journal.Area.Height;
            float x = width - (float)Math.Round(FooterWidth * scale);
            float y = height - (float)Math.Round(FooterHeight * scale);
            upper.Area = new Rect(0f, 0f, width, y);
            lowerLeft.Area = new Rect(0f, y, x, height);
            footer.Area = new Rect(x, y, width, height);
            upperFace.Area = NativeLayouts.Box(0f, 0f, width, height);
            lowerLeftFace.Area = NativeLayouts.Box(0f, -y, width, height);
            singleButtonFace.Area = NativeLayouts.Box(-x, -y, width, height);
            TwoButtonFace.Area = singleButtonFace.Area;
        }

        internal void Show(bool wantTwoNotch)
        {
            bool twoButtons = wantTwoNotch && HasTwoButtonFace;
            singleButtonFace.Visible = !twoButtons;
            TwoButtonFace.Visible = twoButtons;
        }
    }

    internal sealed class TabFaces
    {
        private static readonly DrawableBase.ControlStates[] Replaced =
        {
            DrawableBase.ControlStates.kNormal,
            DrawableBase.ControlStates.kHighlighted,
            DrawableBase.ControlStates.kCheckedNormal,
            DrawableBase.ControlStates.kCheckedHighlighted,
            DrawableBase.ControlStates.kCheckedActive
        };

        private readonly Button[] buttons;
        private readonly UIImage[][] original;
        private readonly UIImage[] pressed;

        internal TabFaces(Button[] buttons)
        {
            this.buttons = buttons;
            original = new UIImage[buttons.Length][];
            pressed = new UIImage[buttons.Length];
            for (int i = 0; i < buttons.Length; i++)
            {
                StdDrawable face = SPJournalBaseLayout.Frame(buttons[i].Drawable);
                if (face == null)
                {
                    continue;
                }

                original[i] = new UIImage[Replaced.Length];
                for (int stateIndex = 0; stateIndex < Replaced.Length; stateIndex++)
                {
                    original[i][stateIndex] = face[Replaced[stateIndex]];
                }
                pressed[i] = face[DrawableBase.ControlStates.kActive];
            }
        }

        internal void Show(int active)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                StdDrawable face = SPJournalBaseLayout.Frame(buttons[i].Drawable);
                if (face == null || original[i] == null || original[i][0] == null || pressed[i] == null)
                {
                    continue;
                }

                for (int stateIndex = 0; stateIndex < Replaced.Length; stateIndex++)
                {
                    UIImage keep = original[i][stateIndex] ?? original[i][0];
                    face[Replaced[stateIndex]] = i == active ? pressed[i] : keep;
                }
                buttons[i].Invalidate();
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

        internal SectionFrame(SPJournalWindow journal, uint firstId)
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

    internal sealed class StatusHeader
    {
        private sealed class Row
        {
            internal readonly StatusField Field = new StatusField();
            internal Window Icon;
            internal ImageDrawable IconImage;
            internal UIImage DefaultIcon;
            internal UIImage ShownIcon;
            internal Text Label;
            internal Text Value;
            internal Window Gloss, Fill, FillClip, Track;
            internal BarSparkles Sparkles;
            internal bool Shown;
        }

        private readonly SPJournalWindow journal;
        private readonly Window panel;
        private readonly Row progress = new Row();
        private readonly Row power = new Row();
        private readonly List<WindowBase> controls = new List<WindowBase>();
        private StatusSource source;
        private float width;
        private int shape = -1;
        private bool visible = true;

        internal static StatusHeader Create(SPJournalWindow journal)
        {
            return journal.HasControl(NativeLayouts.StatusPanel) ? new StatusHeader(journal) : null;
        }

        private StatusHeader(SPJournalWindow journal)
        {
            this.journal = journal;
            panel = journal.Control<Window>(NativeLayouts.StatusPanel);
            controls.Add(panel);
            Bind(progress, NativeLayouts.StatusProgress);
            Bind(power, NativeLayouts.StatusPower);
            Show(false);
        }

        private void Bind(Row row, uint first)
        {
            row.Icon = journal.Control<Window>(first);
            row.IconImage = row.Icon.Drawable as ImageDrawable;
            row.DefaultIcon = row.IconImage == null ? null : row.IconImage.Image;
            row.ShownIcon = row.DefaultIcon;
            row.Label = journal.Label(first + 1, "", 0, 0, 1, 1);
            row.Value = journal.Label(first + 2, "", 0, 0, 1, 1);
            row.Gloss = journal.Control<Window>(first + 3);
            row.Fill = journal.Control<Window>(first + 4);
            row.FillClip = journal.Control<Window>(first + 6);
            row.FillClip.Clip = true;
            row.Track = journal.Control<Window>(first + 5);
            controls.Add(row.Icon);
            controls.Add(row.Label);
            controls.Add(row.Value);
            controls.Add(row.Gloss);
            controls.Add(row.Track);
            if (journal.HasControl(first + 8))
            {
                row.Sparkles = new BarSparkles(journal, first + 8);
            }
        }

        internal bool Visible { get { return visible; } }
        internal StatusField PowerField { get { return visible && power.Field.Available ? power.Field : null; } }

        internal void Refresh(SimIdentity identity, IHudModel model, PowerSelection selection)
        {
            SPJournalOccult occult = identity == null ? null : SPJournalOccult.For(identity.Occults);
            if (occult == null)
            {
                source = null;
                Show(false);
                return;
            }

            if (source == null || source.Id != identity.Id)
            {
                source = new StatusSource(identity.Id, model.GetCurrentSimInfo());
            }
            else
            {
                source.Info = model.GetCurrentSimInfo();
            }

            progress.Field.Clear();
            power.Field.Clear();
            ReadProgress(occult, identity, selection, progress.Field);
            occult.ReadPower(source, power.Field);
            SetIcon(progress.Field, occult.Type, false);
            SetIcon(power.Field, occult.Type, true);
            Show(true);
            int rows = (progress.Field.Available ? 1 : 0) + (power.Field.Available ? 2 : 0);
            if (rows != shape)
            {
                shape = rows;
                Layout(width);
            }
            uint tint = OccultAssetData.BarTint(occult.Type);
            Apply(progress, tint);
            Apply(power, tint);
        }

        private static void ReadProgress(SPJournalOccult occult, SimIdentity identity, PowerSelection selection, StatusField field)
        {
            Rank rank = Rank.Novice;
            bool ranked = selection != null && selection.Available && occult.TryReadRank(identity, selection, out rank);
            field.Set(JournalText.Get("Arcana.Status.Label.MagicalProficiency"),
                ranked ? JournalText.Format("Arcana.Status.RankValue", JournalText.Numeral((int)rank + 1)) : JournalText.Get("Arcana.Common.UnavailableValue"),
                ranked ? selection.Proficiency : 0f, null);
        }

        private static void SetIcon(StatusField field, OccultTypes type, bool powerRow)
        {
            if (!field.Available)
            {
                return;
            }
            UIImage icon = StatusReaders.StatusIcon(OccultAssetData.StatusIcon(type, powerRow));
            if (icon != null)
            {
                field.Icon = icon;
            }
        }

        internal void Layout(float windowWidth)
        {
            width = windowWidth;
            if (!visible)
            {
                return;
            }

            int row = 0;
            PlaceRow(progress, progress.Field.Available ? row++ : -1);
            PlaceRow(power, power.Field.Available ? row++ : -1);
            float height = HeaderLayout.FirstRowCenter * 2f + Math.Max(0, row - 1) * HeaderLayout.RowPitch;
            journal.Place(panel, HeaderLayout.PanelLeft(width), HeaderLayout.PanelTop, HeaderLayout.PanelWidth, height);
            SetSliceScale(panel, journal.LayoutScale);
        }

        private void PlaceRow(Row row, int index)
        {
            if (index < 0)
            {
                return;
            }

            float center = HeaderLayout.RowCenter(index);
            journal.Place(row.Icon, HeaderLayout.IconLeft(width), center - HeaderLayout.IconSize / 2f,
                HeaderLayout.IconSize, HeaderLayout.IconSize);
            journal.Place(row.Label, HeaderLayout.LabelLeft(width), center - HeaderLayout.RowHeight / 2f,
                HeaderLayout.LabelWidth, HeaderLayout.RowHeight);
            journal.Place(row.Value, HeaderLayout.ValueLeft(width), center - HeaderLayout.RowHeight / 2f,
                HeaderLayout.ValueWidth, HeaderLayout.RowHeight);

            float x = HeaderLayout.BarLeft(width);
            float y = center - HeaderLayout.BarHeight / 2f;
            journal.Place(row.Track, x, y, HeaderLayout.BarWidth, HeaderLayout.BarHeight);
            journal.Place(row.Gloss, x, y, HeaderLayout.BarWidth, HeaderLayout.BarHeight);

            SetSliceScale(row.Track, journal.LayoutScale);
            SetSliceScale(row.Fill, journal.LayoutScale);
            SetSliceScale(row.Gloss, journal.LayoutScale);
        }

        private static void SetSliceScale(Window window, float scale)
        {
            StdDrawable drawable = window.Drawable as StdDrawable;
            if (drawable != null)
            {
                drawable.ScaleAmount = new Vector2(scale, scale);
            }
        }

        internal void RefreshBars()
        {
            FillBar(progress);
            FillBar(power);
        }

        private void FillBar(Row row)
        {
            if (!visible || !row.Field.Available)
            {
                HideFill(row);
                return;
            }

            HeaderMeterBounds bounds = new HeaderMeterBounds(row.Track.Area, row.Field.Fraction);
            if (bounds.Fill.Width <= 0f || bounds.Fill.Height <= 0f)
            {
                HideFill(row);
                return;
            }

            row.FillClip.Area = bounds.Fill;
            row.Fill.Area = bounds.FillArt;
            row.FillClip.Visible = true;
            if (row.Sparkles != null)
            {
                row.Sparkles.SetFill(bounds);
            }
        }

        private static void HideFill(Row row)
        {
            row.FillClip.Visible = false;
            if (row.Sparkles != null)
            {
                row.Sparkles.Stop();
            }
        }

        internal void StopAnimations()
        {
            if (power.Sparkles != null)
            {
                power.Sparkles.Stop();
            }
        }

        private void Apply(Row row, uint fill)
        {
            bool show = row.Field.Available;
            if (row.Shown != show)
            {
                row.Shown = show;
                row.Label.Visible = show;
                row.Value.Visible = show;
                row.Gloss.Visible = show;
                row.Track.Visible = show;
            }
            if (!show)
            {
                row.Icon.Visible = false;
                HideFill(row);
                return;
            }

            if (row.Label.Caption != row.Field.Label)
            {
                row.Label.Caption = row.Field.Label;
            }
            if (row.Value.Caption != row.Field.Caption)
            {
                row.Value.Caption = row.Field.Caption;
            }
            if (row.Fill.ShadeColor.ARGB != fill)
            {
                row.Fill.ShadeColor = new Color(fill);
                row.Fill.Invalidate();
            }

            UIImage icon = row.Field.Icon ?? row.DefaultIcon;
            if (icon != row.ShownIcon && row.IconImage != null)
            {
                row.ShownIcon = icon;
                row.IconImage.Image = icon;
                row.Icon.Invalidate();
            }
            row.Icon.Visible = icon != null;
            FillBar(row);
        }

        private void Show(bool show)
        {
            if (visible == show)
            {
                return;
            }

            visible = show;
            foreach (WindowBase control in controls)
            {
                control.Visible = show;
            }
            progress.Shown = show;
            power.Shown = show;
            if (!show)
            {
                shape = -1;
                HideFill(progress);
                HideFill(power);
            }
        }
    }

    internal sealed class BarSparkles
    {
        internal const int Layers = 2;
        private static readonly int[] TwinkleMilliseconds = { 1000, 1620 };
        private static readonly int[] PhaseMilliseconds = { 0, 410 };
        private static readonly float[] PeakOpacity = { 0.78f, 0.88f };
        private const float MinimumOpacity = 0.16f;

        private readonly SPJournalWindow journal;
        private readonly Window clip;
        private readonly Window[] layers = new Window[Layers];
        private readonly UiAnimation animation;

        internal BarSparkles(SPJournalWindow journal, uint clipId)
        {
            this.journal = journal;
            clip = journal.Control<Window>(clipId);
            clip.Clip = true;
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = journal.Control<Window>(NativeLayouts.StatusSparkleFirst + (uint)i);
            }
            animation = new UiAnimation("Magical Power twinkle", Paint, Hide);
        }

        internal void SetFill(HeaderMeterBounds bounds)
        {
            if (clip.Disposed)
            {
                return;
            }

            Rect fill = bounds.SparkleClip;
            if (fill.Width <= 0f || fill.Height <= 0f)
            {
                Stop();
                return;
            }

            if (clip.Area != fill)
            {
                clip.Area = fill;
                Rect local = NativeLayouts.Box(0f, 0f, fill.Width, fill.Height);
                foreach (Window layer in layers)
                {
                    layer.Area = local;
                }
            }
            animation.Start();
        }

        private bool Paint(int elapsed)
        {
            if (clip.Disposed || !journal.IsOpen)
            {
                return false;
            }

            for (int i = 0; i < layers.Length; i++)
            {
                int period = TwinkleMilliseconds[i];
                float phase = ((elapsed % period + PhaseMilliseconds[i]) % period) / (float)period;
                float wave = (float)(0.5 - 0.5 * Math.Cos(phase * 2.0 * Math.PI));
                Window layer = layers[i];
                layer.ShadeColor = UiAnimation.Tint(0xFFFFFF, MinimumOpacity + (PeakOpacity[i] - MinimumOpacity) * wave);
                layer.Visible = true;
                layer.Invalidate();
            }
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
        }
    }

    // Animation

    internal delegate bool AnimationFrame(int elapsedMilliseconds);

    internal sealed class UiAnimation
    {
        private readonly string name;
        private readonly AnimationFrame paint;
        private readonly JournalAction hide;
        private int started;
        private bool running;

        internal UiAnimation(string name, AnimationFrame paint, JournalAction hide)
        {
            this.name = name;
            this.paint = paint;
            this.hide = hide;
        }

        internal void Start()
        {
            if (running)
            {
                return;
            }

            started = System.Environment.TickCount;
            running = true;
            try
            {
                UiAnimationClock.Add(this);
            }
            catch (ResetException)
            {
                Stop();
                throw;
            }
            catch (Exception error)
            {
                Stop();
                JournalBootstrap.ReportOnce("Starting " + name, error);
            }
        }

        internal void Stop()
        {
            if (!running)
            {
                return;
            }
            running = false;
            UiAnimationClock.Remove(this);
            hide();
        }

        internal void Advance(int now)
        {
            if (!running)
            {
                return;
            }
            int elapsed = Math.Max(0, unchecked(now - started));
            try
            {
                if (!paint(elapsed))
                {
                    Stop();
                    return;
                }
            }
            catch (ResetException)
            {
                Stop();
                throw;
            }
            catch (Exception error)
            {
                Stop();
                JournalBootstrap.ReportOnce("Animating " + name, error);
            }
        }

        internal static Color Tint(uint rgb, float opacity)
        {
            return new Color(((uint)(255f * opacity + 0.5f) << 24) | rgb);
        }
    }

    internal sealed class UiAnimationClock : Sims3.SimIFace.Task
    {
        private const int MinimumFrameMilliseconds = 16;
        private static readonly List<UiAnimation> active = new List<UiAnimation>(3);
        private readonly List<UiAnimation> frame = new List<UiAnimation>(3);
        private static UiAnimationClock clock;
        private int lastFrame = unchecked(System.Environment.TickCount - MinimumFrameMilliseconds);

        internal static void Add(UiAnimation animation)
        {
            active.Add(animation);
            if (clock != null)
            {
                return;
            }

            UiAnimationClock candidate = new UiAnimationClock();
            ObjectGuid id = Simulator.AddObject(candidate);
            if (!id.IsValid)
            {
                throw new InvalidOperationException("The simulator did not register the UI animation task.");
            }
            clock = candidate;
        }

        internal static void Remove(UiAnimation animation)
        {
            active.Remove(animation);
        }

        internal static void Shutdown()
        {
            while (active.Count != 0)
            {
                active[active.Count - 1].Stop();
            }
            if (clock != null)
            {
                clock.Unregister();
            }
        }

        public override void Simulate()
        {
            if (clock != this)
            {
                return;
            }
            if (active.Count == 0)
            {
                Unregister();
                return;
            }

            int now = System.Environment.TickCount;
            if (unchecked(now - lastFrame) < MinimumFrameMilliseconds)
            {
                return;
            }
            lastFrame = now;
            frame.AddRange(active);
            try
            {
                foreach (UiAnimation animation in frame)
                {
                    animation.Advance(now);
                }
            }
            finally
            {
                frame.Clear();
            }
        }

        public override void Dispose()
        {
            if (clock == this)
            {
                clock = null;
                while (active.Count != 0)
                {
                    active[active.Count - 1].Stop();
                }
            }
        }

        private void Unregister()
        {
            clock = null;
            if (ObjectId.IsValid)
            {
                Simulator.DestroyObject(ObjectId);
            }
        }
    }

    // Window

    internal delegate void JournalAction();

    internal sealed class SPJournalWindow : IDisposable
    {
        private const float IdentityLeft = 110f;
        private const float IdentityTop = 31f;
        private const float IdentityLineHeight = 24f;
        private const float IdentityLineSpacing = 25f;
        private const float TabTop = 107f;
        private const float TabLeft = 41f;
        private const float TabGap = 9f;
        private const float TabHeight = 43f;
        private const float SelectedTabRise = 3f;
        private static readonly Color SelectedTabColor = new Color(0xFFFFFFFF);
        private static readonly Color UnselectedTabColor = new Color(0xFF8FA9D3);
        private const float CloseSize = 56f;
        private const float CancelSize = 29f;
        private const float CloseCenterX = 41f;
        private const float CancelCenterX = 79.5f;
        private const float FooterCenterY = 41f;
        private const uint AcceptTrigger = 0x042B0000;
        private const uint CancelTrigger = 0x042B0001;
        private const uint NextTrigger = 0x042B0002;
        private const uint PreviousTrigger = 0x042B0003;
        private const uint AlternatePreviousTrigger = 0x042B0006;

        private readonly IHudModel model;
        private readonly Dictionary<WindowBase, Rect> placements = new Dictionary<WindowBase, Rect>();
        private readonly Dictionary<WindowBase, bool> snapped = new Dictionary<WindowBase, bool>();
        private readonly Dictionary<Button, JournalAction> actions = new Dictionary<Button, JournalAction>();
        private readonly List<Button> keyboardOrder = new List<Button>();
        private readonly Button[] tabs = new Button[JournalPages.Titles.Length];

        private Layout layout;
        private Dialog root;
        private WindowBase viewport;
        private Window portrait;
        private ImageDrawable portraitImage;
        private Text title;
        private Text simName;
        private Text occultRank;
        private Button close;
        private Button cancel;
        private JournalFrames frames;
        private Window content;
        private SimIdentity identity;
        private SPJournalOccult occult;
        private PowerSelection selection;
        private SPJournalPerks perkPage;
        private readonly List<SPJournalPerks> perkPages = new List<SPJournalPerks>();
        private SPJournalGrimoire grimoirePage;
        private SPJournalOverview overviewPage;
        private StatusHeader header;
        private bool headerReported;
        private bool overviewReported;
        private Button keyboardButton;
        private JournalModal modal;
        internal event JournalAction ReadingClosed;
        private void EndReading() { JournalAction closed=ReadingClosed;ReadingClosed=null;if(closed!=null)closed(); }
        private PerkPurchaseDialog perkConfirmation;
        private int page;
        private float scale = 1f;
        private float placedScale = 1f;
        private bool windowPlaced;
        private bool placedHeader;
        private bool subscribed;
        private bool watchingShutdown;
        private bool gone;
        private bool disposed;
        private bool closing;
        private bool keyActivation;

        internal SPJournalWindow(IHudModel model)
        {
            this.model = model;
        }

        private PowerSelection ActiveSelection
        {
            get { return page == JournalPages.Perks && perkPage != null ? selection : null; }
        }

        private bool PerkPageShown
        {
            get { return page == JournalPages.Perks && perkPage != null && selection != null; }
        }

        internal int ReservedPerkPoints(ulong simDescriptionId)
        {
            return IsOpen && !closing && selection != null && selection.Available
                && selection.SimDescriptionId == simDescriptionId ? selection.PendingPowerCost : 0;
        }

        internal bool IsOpen { get { return !disposed && !gone && root != null && !root.Disposed; } }
        private bool Covered { get { return modal != null && modal.Covered; } }
        internal WindowBase RootWindow { get { return root; } }
        internal Sim CurrentActor { get { return identity == null ? null : identity.Actor; } }
        internal float LayoutScale { get { return scale; } }

        internal bool TryGetCursor(out float x, out float y)
        {
            x = 0f;
            y = 0f;
            if (root == null || root.Disposed) return false;
            Vector2 cursor = root.ScreenToWindow(UIManager.GetCursorPosition());
            x = cursor.x / Math.Max(0.01f, scale);
            y = cursor.y / Math.Max(0.01f, scale);
            return true;
        }

        internal bool TryGetCursorY(out float y)
        {
            float x;
            return TryGetCursor(out x, out y);
        }

        internal void NavigateToGrimoire()
        {
            if (IsOpen && !closing && !Covered) RequestPage(JournalPages.Grimoire);
        }

        internal void Open(SimIdentity selected, int initialPage)
        {
            page = initialPage == JournalPages.Grimoire ? JournalPages.Grimoire : JournalPages.Overview;
            layout = UIManager.LoadLayoutAndAddToWindow(NativeLayouts.Key(NativeLayouts.Journal), UICategory.Dialogs);
            root = NativeLayouts.Root<Dialog>(layout, NativeLayouts.Journal);
            root.Visible = false;
            root.Topmost = false;
            root.ClickToFront = true;
            root.ShowCloseButton = false;

            title = Label(NativeLayouts.Title, JournalText.Get("Arcana.Journal.Title"),
                IdentityLeft, IdentityTop, 635, IdentityLineHeight);
            portrait = Control<Window>(NativeLayouts.Portrait);
            portraitImage = portrait.Drawable as ImageDrawable;
            if (portraitImage == null)
            {
                throw new InvalidOperationException("The native portrait control has no image drawable.");
            }
            float identityCenterY = IdentityTop + IdentityLineSpacing + IdentityLineHeight / 2f;
            Place(portrait, 25f, identityCenterY - 32f, 64f, 64f);
            Place(Control<Window>(NativeLayouts.PortraitFrame),
                23f, identityCenterY - 34f, 68f, 68f);
            simName = Label(NativeLayouts.JournalSimName, "",
                IdentityLeft, IdentityTop + IdentityLineSpacing, 635, IdentityLineHeight);
            occultRank = Label(NativeLayouts.OccultRank, "",
                IdentityLeft, IdentityTop + 2f * IdentityLineSpacing, 635, IdentityLineHeight);
            content = Control<Window>(NativeLayouts.Content);
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                tabs[i] = Button(NativeLayouts.FirstTab + (uint)i, JournalPages.Titles[i], TabLeft, TabTop, 137, TabHeight,
                    delegate { RequestPage(tab); });
            }
            cancel = Control<Button>(NativeLayouts.Cancel);
            cancel.Visible = false;
            cancel.TooltipText = JournalText.Get("Arcana.Journal.Perks.Tooltip.Discard");
            Bind(cancel, RequestCancel);
            close = Control<Button>(NativeLayouts.Close);
            close.Visible = true;
            close.CreateTooltipCallbackFunction = delegate(Vector2 mouse, WindowBase window, ref Vector2 position)
            {
                PowerSelection active = ActiveSelection;
                return new SimpleTextTooltip(active != null && active.PendingCount > 0 ? JournalText.Get("Arcana.Journal.Perks.Tooltip.Confirm") : JournalText.Get("Arcana.Common.Close"));
            };
            Bind(close, RequestClose);
            foreach (SPJournalOccult registered in SPJournalOccult.All)
            {
                SPJournalPerks created = registered.Tree == null ? null : SPJournalPerks.Create(this, registered.Tree);
                if (created != null)
                {
                    perkPages.Add(created);
                    created.Show(null);
                }
            }
            perkPage = perkPages.Count > 0 ? perkPages[0] : null;
            grimoirePage = SPJournalGrimoire.Create(this);
            overviewPage = SPJournalOverview.Create(this);
            grimoirePage.EntriesChanged += OnKnowledgeChanged;
            SpellKnowledge.Changed += OnSpellLearned;
            header = StatusHeader.Create(this);

            frames = SPJournalBaseLayout.ApplyDialog(root);
            overviewPage.ApplyInk();
            grimoirePage.UseFaces(new TabFaces(grimoirePage.Tabs));
            viewport = root.Parent;
            if (viewport != null)
            {
                viewport.AreaChange += OnViewportChanged;
            }
            RefreshSim(selected);
            NativeUi.WatchShutdown(root, OnWindowShutdown, true);
            watchingShutdown = true;
            root.TriggerDown += OnTrigger;
            Subscribe();
            // Live Grimoire reading pauses too: the Sim and book hold the reading pose until the journal closes.
            modal = new JournalModal(root,true);
            modal.Begin();
            Focus();
        }

        internal void Focus()
        {
            if (!IsOpen || closing || perkConfirmation != null || Covered)
            {
                return;
            }

            root.MoveToFront();
            UIManager.SetFocus(InputContext.kICKeyboard, root);
            SetKeyboardButton(tabs[page]);
        }

        private void OnViewportChanged(WindowBase sender, UIAreaChangeEventArgs args)
        {
            if (IsOpen)
            {
                windowPlaced = false;
                UpdateLayout();
            }
        }

        private static float GetFitScale(float width, float height)
        {
            Rect screen = UIManager.ScreenArea;
            return Math.Min(NativeLayouts.UIScale(), Math.Min(Math.Max(1f, screen.Width - 30f) / width,
                Math.Max(1f, screen.Height - 72f) / height));
        }

        private void UpdateLayout()
        {
            PlaceWindow();
            LayoutActivePage();
        }

        private void PlaceWindow()
        {
            float width = WindowGeometry.Width;
            float height = WindowGeometry.Height;
            float fit = GetFitScale(width, height);
            bool showHeader = header != null && header.Visible;
            if (windowPlaced && fit == scale && showHeader == placedHeader)
            {
                return;
            }
            windowPlaced = true;
            placedHeader = showHeader;
            scale = fit;

            root.Area = NativeLayouts.Box(0, 0, (float)Math.Round(width * scale), (float)Math.Round(height * scale));
            root.CenterInParent();
            float top = Math.Max(4f, (float)Math.Round(root.Area.TopLeft.y - 24f * scale));
            root.Position = new Vector2((float)Math.Round(root.Area.TopLeft.x), top);
            frames.Layout(scale);
            float textRight = showHeader ? HeaderLayout.PanelLeft(width) - HeaderLayout.PanelGap : width - 30f;
            Place(title, IdentityLeft, IdentityTop, textRight - IdentityLeft, IdentityLineHeight);
            if (showHeader)
            {
                header.Layout(width);
            }
            Place(simName, IdentityLeft, IdentityTop + IdentityLineSpacing,
                textRight - IdentityLeft, IdentityLineHeight);
            Place(occultRank, IdentityLeft, IdentityTop + 2f * IdentityLineSpacing,
                textRight - IdentityLeft, IdentityLineHeight);
            Place(close, width - CloseCenterX - CloseSize / 2f, height - FooterCenterY - CloseSize / 2f, CloseSize, CloseSize);
            Place(cancel, width - CancelCenterX - CancelSize / 2f, height - FooterCenterY - CancelSize / 2f, CancelSize, CancelSize);
            Place(content, WindowGeometry.ContentLeft, WindowGeometry.ContentTop, WindowGeometry.ContentWidth, WindowGeometry.ContentHeight);
            if (scale != placedScale)
            {
                placedScale = scale;
                foreach (KeyValuePair<WindowBase, Rect> item in placements)
                {
                    item.Key.Area = snapped.ContainsKey(item.Key) ? Snap(Scaled(item.Value)) : Scaled(item.Value);
                }
            }
            if (header != null)
            {
                header.RefreshBars();
            }
        }

        private void LayoutActivePage()
        {
            content.Visible = !PerkPageShown;
            if (page == JournalPages.Overview && overviewPage != null)
            {
                overviewPage.Layout();
            }
            if (grimoirePage != null)
            {
                grimoirePage.Layout();
            }
            if (perkPage != null)
            {
                perkPage.RefreshProgress();
            }
        }

        private Rect Scaled(Rect area)
        {
            return NativeLayouts.Box(area.TopLeft.x * scale, area.TopLeft.y * scale,
                area.Width * scale, area.Height * scale);
        }

        internal void Place(WindowBase control, float x, float y, float width, float height)
        {
            Rect area = NativeLayouts.Box(x, y, width, height);
            placements[control] = area;
            control.Area = Scaled(area);
        }

        internal void PlaceSnapped(WindowBase control, float x, float y, float width, float height)
        {
            Rect area = NativeLayouts.Box(x, y, width, height);
            placements[control] = area;
            snapped[control] = true;
            control.Area = Snap(Scaled(area));
        }

        private static Rect Snap(Rect area)
        {
            return NativeLayouts.Box((float)Math.Round(area.TopLeft.x), (float)Math.Round(area.TopLeft.y),
                Math.Max(1f, (float)Math.Round(area.Width)), Math.Max(1f, (float)Math.Round(area.Height)));
        }

        internal bool HasControl(uint id)
        {
            return NativeLayouts.Find<WindowBase>(root, id) != null;
        }

        internal T Control<T>(uint id) where T : WindowBase
        {
            return NativeLayouts.Require<T>(root, id);
        }

        internal Text Label(uint id, string caption, float x, float y, float width, float height)
        {
            Text label = Control<Text>(id);
            label.Caption = caption;
            Place(label, x, y, width, height);
            return label;
        }

        internal Button Button(uint id, string caption, float x, float y, float width, float height, JournalAction action)
        {
            Button button = Control<Button>(id);
            button.Caption = caption;
            button.ButtonType = Sims3.UI.Button.ButtonTypes.Standard;
            button.Visible = true;
            Place(button, x, y, width, height);
            Bind(button, action);
            return button;
        }

        private void Bind(Button button, JournalAction action)
        {
            actions.Add(button, action);
            keyboardOrder.Add(button);
            button.Click += OnClick;
        }

        private void OnClick(WindowBase sender, UIButtonClickEventArgs args)
        {
            Button button = sender as Button;
            JournalAction action;
            if (button == null || !IsOpen || closing || perkConfirmation != null || Covered
                || !actions.TryGetValue(button, out action))
            {
                return;
            }
            args.Handled = true;
            UIManager.SetFocus(InputContext.kICKeyboard, root);
            SetKeyboardButton(button);
            Activate(action);
        }

        private void SetKeyboardButton(Button button)
        {
            if (keyboardButton != null && !keyboardButton.Disposed)
            {
                keyboardButton.Highlighted = false;
            }
            keyboardButton = button;
            if (keyboardButton != null)
            {
                keyboardButton.Highlighted = true;
            }
        }

        private static bool IsNavigable(Button button)
        {
            return button != null && !button.Disposed && button.Visible && button.Enabled;
        }

        private void OnTrigger(WindowBase sender, UITriggerEventArgs args)
        {
            if (!IsOpen || closing || perkConfirmation != null || Covered)
            {
                return;
            }
            switch (args.TriggerCode)
            {
                case CancelTrigger:
                    args.Handled = true;
                    Close(CloseMode.Cancel, true);
                    break;
                case AcceptTrigger:
                    if (IsNavigable(keyboardButton))
                    {
                        args.Handled = true;
                        keyActivation = true;
                        try
                        {
                            Activate(actions[keyboardButton]);
                        }
                        finally
                        {
                            keyActivation = false;
                        }
                    }
                    break;
                case NextTrigger:
                    args.Handled = true;
                    MoveKeyboard(1);
                    break;
                case PreviousTrigger:
                case AlternatePreviousTrigger:
                    args.Handled = true;
                    MoveKeyboard(-1);
                    break;
            }
        }

        private void Activate(JournalAction action)
        {
            try
            {
                action();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Handling Supernatural Journal input", error);
                Abandon();
            }
        }

        private void MoveKeyboard(int direction)
        {
            int index = keyboardOrder.IndexOf(keyboardButton);
            int count = keyboardOrder.Count;
            for (int i = 0; i < count; i++)
            {
                index = (index + direction + count) % count;
                Button button = keyboardOrder[index];
                if (IsNavigable(button))
                {
                    SetKeyboardButton(button);
                    return;
                }
            }
        }

        private void Subscribe()
        {
            subscribed = true;
            model.SimChanged += OnSimChanged;
            model.SimNameChanged += OnSimChanged;
            model.SimAppearanceChanged += OnSimChanged;
            model.OccultUpdated += OnOccultUpdated;
            model.SkillChanged += OnSkillChanged;
            model.MinuteChanged += OnMinuteChanged;
            model.SimBuffsChanged += OnBuffsChanged;
            if (header != null)
            {
                model.SimMotivesChanged += OnMotivesChanged;
                model.MagicMotiveChanged += OnMagicMotiveChanged;
            }
        }

        private void Unsubscribe()
        {
            if (subscribed)
            {
                subscribed = false;
                model.SimChanged -= OnSimChanged;
                model.SimNameChanged -= OnSimChanged;
                model.SimAppearanceChanged -= OnSimChanged;
                model.OccultUpdated -= OnOccultUpdated;
                model.SkillChanged -= OnSkillChanged;
                model.MinuteChanged -= OnMinuteChanged;
                model.SimBuffsChanged -= OnBuffsChanged;
                if (header != null)
                {
                    model.SimMotivesChanged -= OnMotivesChanged;
                    model.MagicMotiveChanged -= OnMagicMotiveChanged;
                }
            }
        }

        private void OnSimChanged(ObjectGuid id)
        {
            UpdateFromHud();
        }

        private void OnOccultUpdated()
        {
            UpdateFromHud();
        }

        private void UpdateFromHud()
        {
            if (!IsOpen || closing)
            {
                return;
            }
            try
            {
                SimIdentity next = SimIdentity.Read(model);
                if (next == null)
                {
                    Abandon();
                    return;
                }
                RefreshSim(next);
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Refreshing the selected Sim", error);
                Abandon();
            }
        }

        private void RefreshSim(SimIdentity next)
        {
            bool changed = identity == null || identity.Id != next.Id;
            if (changed)
            {
                DismissPerkConfirmation();
            }
            occult = SPJournalOccult.For(next.Occults);
            PerkProgressSource progress = occult == null ? null : occult.Progress;
            if (progress == null)
            {
                selection = null;
            }
            else if (changed || selection == null || selection.SimDescriptionId != next.SimDescriptionId || selection.Tree != progress.Tree)
            {
                selection = new PowerSelection(next.SimDescriptionId, progress.Read(next), progress.Tree);
            }
            else
            {
                selection.Update(progress.Read(next));
            }
            if (selection != null)
            {
                selection.SimName = next.FirstName;
            }
            UsePerkPage(selection == null ? null : selection.Tree);

            identity = next;
            if (changed && grimoirePage != null)
            {
                grimoirePage.Reset();
                grimoirePage.Populate(identity, occult);
            }
            RefreshHeader();
            simName.Caption = identity.Name;
            RefreshOccultRank();
            portraitImage.Image = identity.Portrait(model);
            portrait.Visible = portraitImage.Image != null;
            portrait.Invalidate();

            float left = TabLeft;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].Visible = JournalPages.IsAvailable(i, occult);
                if (tabs[i].Visible)
                {
                    float width = TabWidth(JournalPages.Titles[i]);
                    Place(tabs[i], left, TabTop, width, TabHeight);
                    left += width + TabGap;
                }
            }

            if (!JournalPages.IsAvailable(page, occult))
            {
                page = JournalPages.Overview;
                SetKeyboardButton(tabs[page]);
            }
            SelectPage(page);
        }

        private void RefreshOccultRank()
        {
            string caption = occult == null ? "" : occult.RankCaption(identity, selection);
            occultRank.Caption = caption;
            occultRank.Visible = caption.Length != 0;
        }

        private void RefreshHeader()
        {
            if (header == null)
            {
                return;
            }
            try
            {
                header.Refresh(identity, model, selection);
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                if (!headerReported)
                {
                    headerReported = true;
                    JournalBootstrap.ReportOnce("Refreshing the journal status header", error);
                }
                header.Refresh(null, model, null);
            }
        }

        private void OnMotivesChanged(SimInfo info)
        {
            UpdateHeaderFromHud();
        }

        private void OnBuffsChanged(SimInfo info)
        {
            if (IsOpen && !closing)
            {
                RefreshOverview();
                RefreshGrimoireCosts();
            }
        }

        private void OnMagicMotiveChanged()
        {
            UpdateHeaderFromHud();
        }

        private void OnSkillChanged()
        {
            RefreshProgression();
            UpdateHeaderFromHud();
        }

        private void OnMinuteChanged()
        {
            if (RefreshProgression())
            {
                UpdateHeaderFromHud();
            }
            else if (IsOpen && page == JournalPages.Overview && selection != null)
            {
                RefreshOverview();
            }
        }

        private void UsePerkPage(OccultTree tree)
        {
            SPJournalPerks chosen = null;
            foreach (SPJournalPerks candidate in perkPages)
            {
                if (candidate.Tree == tree)
                {
                    chosen = candidate;
                }
                else
                {
                    candidate.Show(null);
                }
            }
            perkPage = chosen;
        }

        private bool RefreshProgression()
        {
            if (!IsOpen || identity == null || selection == null)
            {
                return false;
            }
            try
            {
                if (identity.SimDescriptionId == 0UL)
                {
                    SimIdentity refreshed = SimIdentity.Read(model);
                    if (refreshed == null || refreshed.Id != identity.Id || refreshed.SimDescriptionId == 0UL)
                    {
                        return false;
                    }
                    RefreshSim(refreshed);
                    return true;
                }

                PowerProgress progress = occult.Progress.Read(identity, selection);
                if (progress == null || !selection.Update(progress))
                {
                    return false;
                }
                RefreshOccultRank();
                if (ActiveSelection != null)
                {
                    perkPage.Show(ActiveSelection);
                }
                RefreshOverview();
                return true;
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Refreshing occult progression", error);
                Abandon();
                return false;
            }
        }

        private void UpdateHeaderFromHud()
        {
            if (!IsOpen || header == null)
            {
                return;
            }
            bool shown = header.Visible;
            RefreshHeader();
            if (shown != header.Visible)
            {
                UpdateLayout();
            }
            RefreshOverview();
            RefreshGrimoireCosts();
        }

        internal void RefreshGrimoireCosts()
        {
            if (grimoirePage == null || page != JournalPages.Grimoire || identity == null)
            {
                return;
            }
            grimoirePage.Populate(identity, occult);
            grimoirePage.RefreshAffordability();
        }

        private static float TabWidth(string title)
        {
            return Math.Max(137f, 24f + 7f * title.Length);
        }

        private void RequestPage(int index)
        {
            if (index == page || !tabs[index].Visible || perkConfirmation != null)
            {
                return;
            }

            PowerSelection pending = ActiveSelection;
            if (pending == null || pending.PendingCount == 0)
            {
                SelectPage(index);
                return;
            }

            if (!ModalDialog.EnableModalDialogs)
            {
                SetKeyboardButton(tabs[page]);
                return;
            }

            PerkPurchaseDialog prompt = null;
            try
            {
                prompt = new PerkPurchaseDialog(delegate(PerkPurchaseChoice choice)
                {
                    JournalBootstrap.RunLater(delegate { ResolvePerkNavigation(prompt, index, pending, choice); });
                });
                perkConfirmation = prompt;
                if (!prompt.Open())
                {
                    DismissPerkConfirmation();
                    SetKeyboardButton(tabs[page]);
                }
            }
            catch (ResetException)
            {
                DismissPerkConfirmation();
                throw;
            }
            catch (Exception error)
            {
                DismissPerkConfirmation();
                JournalBootstrap.ReportOnce("Opening the perk purchase confirmation", error);
                SetKeyboardButton(tabs[page]);
            }
        }

        private void ResolvePerkNavigation(PerkPurchaseDialog prompt, int index, PowerSelection pending,
            PerkPurchaseChoice choice)
        {
            if (perkConfirmation != prompt)
            {
                return;
            }
            perkConfirmation = null;
            if (!IsOpen || closing || ActiveSelection != pending)
            {
                return;
            }
            if (choice == PerkPurchaseChoice.Dismissed || !tabs[index].Visible)
            {
                SetKeyboardButton(tabs[page]);
                return;
            }

            try
            {
                if (choice == PerkPurchaseChoice.Yes)
                {
                    if (!perkPage.Commit(true))
                    {
                        SetKeyboardButton(tabs[page]);
                        return;
                    }
                    JournalSounds.Play(JournalSounds.Purchase);
                }
                else
                {
                    perkPage.Discard();
                    JournalBootstrap.RefreshPerkPoints();
                }
                SelectPage(index);
                SetKeyboardButton(tabs[page]);
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Resolving the perk purchase confirmation", error);
                SetKeyboardButton(tabs[page]);
            }
        }

        private void DismissPerkConfirmation()
        {
            PerkPurchaseDialog prompt = perkConfirmation;
            perkConfirmation = null;
            if (prompt != null)
            {
                prompt.Dismiss();
            }
        }

        private void SelectPage(int index)
        {
            if (!tabs[index].Visible)
            {
                return;
            }
            page = index;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].Selected = i == page;
                float rise = i == page ? SelectedTabRise : 0f;
                Rect area = placements[tabs[i]];
                Place(tabs[i], area.TopLeft.x, TabTop - rise, area.Width, TabHeight + rise);
                tabs[i].ShadeColor = i == page ? SelectedTabColor : UnselectedTabColor;
                tabs[i].Invalidate();
            }
            bool twoNotch = page == JournalPages.Perks;
            cancel.Visible = twoNotch;
            if (frames != null)
            {
                frames.Show(twoNotch);
            }
            bool showDashboard = page == JournalPages.Overview;
            if (perkPage != null)
            {
                perkPage.Show(ActiveSelection);
            }
            if (overviewPage != null)
            {
                overviewPage.Show(showDashboard);
                if (showDashboard)
                {
                    if (grimoirePage != null) grimoirePage.Populate(identity, occult);
                    RefreshOverview();
                }
            }
            if (grimoirePage != null)
            {
                if (page == JournalPages.Grimoire) grimoirePage.Populate(identity, occult);
                grimoirePage.Show(page == JournalPages.Grimoire);
            }
            UpdateLayout();
            if (!IsNavigable(keyboardButton))
            {
                SetKeyboardButton(tabs[page]);
            }
        }

        private void OnSpellLearned(ulong simId)
        {
            if (identity == null || identity.SimDescriptionId != simId || grimoirePage == null) return;
            grimoirePage.Populate(identity, occult);
            RefreshOverview();
        }

        private void OnKnowledgeChanged(object sender, EventArgs args)
        {
            RefreshOverview();
        }

        private void RefreshOverview()
        {
            if (overviewPage == null || page != JournalPages.Overview)
            {
                return;
            }
            try
            {
                overviewPage.Refresh(OverviewData.Read(new OverviewContext(identity, occult, selection,
                    header == null ? null : header.PowerField, perkPage, grimoirePage)));
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                if (!overviewReported)
                {
                    overviewReported = true;
                    JournalBootstrap.ReportOnce("Refreshing the Overview", error);
                }
                overviewPage.Refresh(null);
            }
        }

        private void OnWindowShutdown(WindowBase sender, UIEventArgs args)
        {
            gone = true;
            Unsubscribe();
            Abandon();
        }

        private enum CloseMode
        {
            Confirm,
            Cancel,
            Abandon
        }

        private void RequestClose()
        {
            Close(CloseMode.Confirm, keyActivation);
        }

        private void RequestCancel()
        {
            Close(CloseMode.Cancel, keyActivation);
        }

        private void Abandon()
        {
            Close(CloseMode.Abandon, false);
        }

        private void Close(CloseMode mode, bool keyboard)
        {
            if (closing)
            {
                return;
            }
            closing = true;

            try
            {
                bool bought = false;
                if (mode == CloseMode.Confirm)
                {
                    bought = perkPage != null && perkPage.Commit(true);
                }
                else if (perkPage != null)
                {
                    perkPage.Discard();
                }
                if (mode != CloseMode.Abandon)
                {
                    if (keyboard)
                    {
                        JournalSounds.Play(JournalSounds.Key);
                    }
                    JournalSounds.Play(bought ? JournalSounds.Purchase : JournalSounds.Close);
                }
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Closing Supernatural Journal", error);
            }
            finally
            {
                Dismiss();
            }
        }

        private void Dismiss()
        {
            EndReading();
            try
            {
                DismissPerkConfirmation();
                if (!gone && root != null && !root.Disposed)
                {
                    root.Visible = false;
                }
                if (modal != null)
                {
                    modal.End();
                }
            }
            finally
            {
                try
                {
                    foreach (SPJournalPerks each in perkPages)
                    {
                        each.StopAnimations();
                    }
                    if (header != null)
                    {
                        header.StopAnimations();
                    }
                    JournalBootstrap.RefreshPerkPoints();
                }
                finally
                {
                    JournalBootstrap.RunLater(delegate { JournalBootstrap.Close(this); });
                }
            }
        }

        public void Dispose()
        {
            EndReading();
            if (disposed)
            {
                return;
            }
            disposed = true;
            Unsubscribe();

            try
            {
                DismissPerkConfirmation();
                if (modal != null)
                {
                    modal.End();
                }
                if (overviewPage != null)
                {
                    overviewPage.Release();
                }
                if (grimoirePage != null)
                {
                    grimoirePage.EntriesChanged -= OnKnowledgeChanged;
                    SpellKnowledge.Changed -= OnSpellLearned;
                    grimoirePage.Release();
                }
                foreach (SPJournalPerks each in perkPages)
                {
                    each.Release();
                }
                if (header != null)
                {
                    header.StopAnimations();
                }
                if (viewport != null && !viewport.Disposed)
                {
                    viewport.AreaChange -= OnViewportChanged;
                }
                if (!gone && root != null && !root.Disposed)
                {
                    if (watchingShutdown)
                    {
                        NativeUi.WatchShutdown(root, OnWindowShutdown, false);
                        watchingShutdown = false;
                    }
                    root.TriggerDown -= OnTrigger;
                    root.Visible = false;
                }
                foreach (Button button in keyboardOrder)
                {
                    if (!button.Disposed)
                    {
                        button.Click -= OnClick;
                    }
                }
            }
            finally
            {
                NativeLayouts.Release(layout, gone);
            }
        }
    }

    internal static class JournalPages
    {
        internal const int Overview = 0;
        internal const int Perks = 1;
        internal const int Grimoire = 2;

        internal static readonly string[] Titles =
        {
            JournalText.Get("Arcana.Journal.Tab.Overview"), JournalText.Get("Arcana.Journal.Tab.Perks"), JournalText.Get("Arcana.Journal.Tab.Grimoire")
        };

        internal static bool IsAvailable(int page, SPJournalOccult occult)
        {
            return occult != null && (page != Perks || occult.Progress != null) && (page != Grimoire || occult.HasGrimoire);
        }
    }

    // Dialogs and sounds

    internal sealed class JournalModal
    {
        private const string TriggerMap = "OKCancelDialog";
        private const int WindowModalPriority = 18;

        private readonly Dialog window;
        private readonly bool pauseSimulation;
        private WindowBase previousFocus;
        private uint hook;
        private bool dimmed;
        private bool modal;
        private bool paused;
        private bool ended;

        internal JournalModal(Dialog window) : this(window,true) { }
        internal JournalModal(Dialog window,bool pauseSimulation)
        { this.window=window; this.pauseSimulation=pauseSimulation; }

        internal bool Covered
        {
            get
            {
                WindowBase top = UIManager.GetModalWindow();
                return top != null && top != window;
            }
        }

        internal void Begin()
        {
            UIManager.DarkenBackground(true);
            dimmed = true;
            window.Visible = true;
            previousFocus = UIManager.GetFocus(InputContext.kICKeyboard);
            UIManager.SetFocus(InputContext.kICKeyboard, window);
            hook = window.AddModalTriggerHook(TriggerMap, TriggerActivationMode.kPermanent, WindowModalPriority);
            modal = UIManager.BeginModal(window);
            if (pauseSimulation) Pause();
        }

        internal void End()
        {
            if (ended)
            {
                return;
            }
            ended = true;

            ResetException reset = null;
            JournalAction[] steps = { RemoveHook, EndModal, Undim, Resume, RestoreFocus };
            foreach (JournalAction step in steps)
            {
                try
                {
                    step();
                }
                catch (ResetException error)
                {
                    reset = error;
                }
                catch (Exception error)
                {
                    JournalBootstrap.ReportOnce("Ending the Supernatural Journal modal state", error);
                }
            }
            if (reset != null)
            {
                throw reset;
            }
        }

        private void RemoveHook()
        {
            if (hook != 0 && !window.Disposed)
            {
                window.RemoveTriggerHook(hook);
            }
            hook = 0;
        }

        private void EndModal()
        {
            if (modal)
            {
                modal = false;
                if (!window.Disposed)
                {
                    UIManager.EndModal(window);
                }
            }
        }

        private void Undim()
        {
            if (dimmed)
            {
                dimmed = false;
                UIManager.DarkenBackground(false, UIManager.GetModalWindow() == null);
            }
        }

        private void Pause()
        {
            Sims3.UI.IResponder responder = Sims3.UI.Responder.Instance;
            ISimClockSpeedModel clock = responder == null ? null : responder.ClockSpeedModel;
            if (clock == null || clock.GameSpeedLocked)
            {
                return;
            }
            clock.LockGameSpeed(Sims3.SimIFace.Gameflow.GameSpeed.Pause);
            paused = true;
        }

        private void Resume()
        {
            if (!paused)
            {
                return;
            }
            paused = false;
            Sims3.UI.IResponder responder = Sims3.UI.Responder.Instance;
            ISimClockSpeedModel clock = responder == null ? null : responder.ClockSpeedModel;
            if (clock != null)
            {
                clock.UnlockGameSpeed();
            }
        }

        private void RestoreFocus()
        {
            WindowBase focus = previousFocus;
            previousFocus = null;
            if (focus != null && !focus.Disposed)
            {
                UIManager.SetFocus(InputContext.kICKeyboard, focus);
            }
        }
    }

    internal static class JournalSounds
    {
        internal const string Staged = "ui_cart_add_to";
        internal const string Close = "ui_hardwindow_close";
        internal const string Purchase = "ui_lifetime_reward_buy";
        internal const string Key = "ui_secondary_button";

        internal static void Play(string sound)
        {
            try
            {
                Audio.StartSound(sound);
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                JournalBootstrap.ReportOnce("Playing the interface sound " + sound, error);
            }
        }
    }
}
