namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Reflection;
    using global::Sims3.Gameplay;
    using global::Sims3.Gameplay.ActorSystems;
    using global::Sims3.Gameplay.Actors;
    using global::Sims3.Gameplay.Autonomy;
    using global::Sims3.Gameplay.CAS;
    using global::Sims3.SimIFace;
    using global::Sims3.UI;
    using global::Sims3.UI.Hud;

    // Use the native motive freeze and save only which needs Arcana disabled.
    internal static class FairyNeeds
    {
        private static readonly CommodityKind[] Held = { CommodityKind.Hunger, CommodityKind.Bladder };
        private static readonly FieldInfo Disabled = typeof(Motive).GetField("mInstanceDisabled", NativeReflection.Instance);
        internal static bool ActiveForHud(Sim sim)
        {
            if (!PerkLedger.WorldReady || sim == null || sim.HasBeenDestroyed || sim.SimDescription == null || !FairyPower.IsFairy(sim)) return false;
            SpellKnowledgeSkill state = FairyPower.Read(sim.SimDescription, false);
            bool newer;
            PerkRecord perks = state == null ? null : PerkRecord.Decode(state.GetPerkData(Sims3.UI.Hud.OccultTypes.Fairy), out newer);
            return FairyPerkLayer.Read(perks).Feeling;
        }
        internal static void RefreshAll() { RefreshAll(Sims3.Gameplay.Queries.GetObjects<Sim>()); }
        internal static void RefreshAll(Sim[] sims) { RefreshAll(sims, null); }
        internal static void RefreshAll(Sim[] sims, Dictionary<Sim, bool> refreshed)
        {
            foreach (Sim sim in sims)
            {
                if (sim == null || (refreshed != null && refreshed.ContainsKey(sim))) continue;
                try { Refresh(sim); }
                catch (Sims3.SimIFace.ResetException) { throw; }
                catch (Exception error) { JournalBootstrap.ReportOnce("Fairy needs upkeep", error); }
            }
        }
        internal static void Refresh(Sim sim)
        {
            if (sim == null || sim.HasBeenDestroyed || sim.SimDescription == null || sim.Motives == null) return;
            Refresh(sim, FairyPerkLayer.Read(FairyPower.IsFairy(sim) ? FairyProgressStore.Ledger.ReadCommitted(sim.SimDescription) : null));
        }
        internal static void Refresh(Sim sim, FairyRules rules)
        {
            if (sim == null || sim.HasBeenDestroyed || sim.SimDescription == null || sim.Motives == null) return;
            bool active = rules.Feeling;
            SpellKnowledgeSkill state = FairyPower.Read(sim.SimDescription, active || rules.Changeling);
            if (state == null) return;
            FairyAging.Refresh(sim, state, rules.Changeling);
            foreach (CommodityKind kind in Held)
            {
                Motive motive = sim.Motives.GetMotive(kind);
                if (motive == null) continue;
                string key = kind == CommodityKind.Hunger ? "fairy_needs_owned_Hunger" : "fairy_needs_owned_Bladder";
                float owned = state.Value(key);
                bool disabled = (bool)NativeReflection.Field(Disabled, motive, "Motive.mInstanceDisabled");
                if (active)
                {
                    if (owned == 0f && !disabled)
                    {
                        bool decays = motive.HasDecay;
                        state.SetValue(key, decays ? 1f : 2f);
                    }
                    if (!disabled)
                    {
                        sim.Motives.DisableMotive(kind);
                        ClearDistress(sim, kind);
                    }
                }
                else if (owned != 0f)
                {
                    // Other native occults keep their own disabling. A perk refund
                    // must not turn a PlantSim's or mummy's needs back on.
                    bool native = sim.SimDescription.IsPlantSim || (kind == CommodityKind.Bladder && sim.SimDescription.IsMummy);
                    if (!native)
                    {
                        sim.Motives.EnableMotive(kind);
                        if (owned == 2f) sim.Motives.FreezeDecay(kind, false);
                    }
                    state.SetValue(key, 0f);
                }
            }
        }
        private static void ClearDistress(Sim sim, CommodityKind kind)
        {
            if (sim.BuffManager == null) return;
            BuffNames[] buffs = kind == CommodityKind.Hunger
                ? new[] { BuffNames.Hungry, BuffNames.VeryHungry, BuffNames.Starving }
                : new[] { BuffNames.HasToPee, BuffNames.ReallyHasToPee };
            foreach (BuffNames id in buffs) sim.BuffManager.RemoveElement(id);
        }
    }

    // Changeling stops aging with the Age Freeze Potion's native flag, which the game saves, carries through travel and shows as "Never".
    internal static class FairyAging
    {
        internal const string OwnedKey = "changeling_aging_owned";

        internal static void Refresh(Sim sim, SpellKnowledgeSkill state, bool active)
        {
            SimDescription description = sim.SimDescription;
            if (active)
            {
                if (!description.AgingEnabled || (description.AgingState != null && description.AgingState.IsAgingInProgress())) return;
                state.SetValue(OwnedKey, 1f);
                description.AgingEnabled = false;
            }
            else
            {
                if (state.Value(OwnedKey) == 0f) return;
                state.SetValue(OwnedKey, 0f);
                if (description.AgingEnabled || FrozenElsewhere(description)) return;
                description.AgingEnabled = true;
            }
            Sims3.Gameplay.UI.HudModel hud = Responder.Instance.HudModel as Sims3.Gameplay.UI.HudModel;
            if (hud != null) hud.OnSimAgeChanged(sim.ObjectId);
        }

        // The potion marks its own freeze with this trait, and the dead do not age.
        private static bool FrozenElsewhere(SimDescription description)
        {
            return description.TraitManager.HasElement(TraitNames.ForeverYoung)
                || (description.DeathStyle != SimDescription.DeathType.None && !description.IsPlayableGhost);
        }

        // Travel copies the flag onto the home Sim without telling that world's aging manager.
        internal static void ApplyTravel(Sim sim)
        {
            if (!FairyPower.IsFairy(sim)) return;
            sim.SimDescription.mbAgingEnabledPushedToAgingManager = false;
            sim.SimDescription.PushAgingEnabledToAgingManager();
        }
    }

    // Use private covers positioned from native controls without editing those controls.
    internal sealed class FairyNeedsHud : IDisposable
    {
        private static readonly Type PanelType = typeof(HudController).Assembly.GetType("Sims3.UI.Hud.MotivesPanel");
        private static readonly MethodInfo PanelInstance = NativeReflection.Getter(PanelType, "Instance", NativeReflection.Static);
        private static readonly FieldInfo Hunger = PanelType == null ? null : PanelType.GetField("mHungerPlantSimWraps", NativeReflection.Instance);
        private static readonly FieldInfo Bladder = PanelType == null ? null : PanelType.GetField("mBladderPlantSimWraps", NativeReflection.Instance);
        private Cover hunger, bladder;
        private readonly FairyNeedColors colors = new FairyNeedColors();
        internal void Update(IHudModel model)
        {
            if (PanelInstance == null)
            {
                Dispose();
                return;
            }
            object panel = NativeReflection.Call(PanelInstance, null, null, "MotivesPanel.Instance");
            SimInfo info = model == null ? null : model.GetCurrentSimInfo();
            Sim sim = info == null ? null : GlobalFunctions.ConvertGuidToObject<Sim>(info.mGuid);
            colors.Update(panel, info, MagicCasters.HasOccult(sim, OccultTypes.Fairy));
            if (panel == null || !FairyNeeds.ActiveForHud(sim) || Hunger == null || Bladder == null) { ReleaseCovers(); return; }
            Window hungerCover = NativeReflection.Field(Hunger, panel, "MotivesPanel.mHungerPlantSimWraps") as Window;
            Window bladderCover = NativeReflection.Field(Bladder, panel, "MotivesPanel.mBladderPlantSimWraps") as Window;
            if (hungerCover == null || bladderCover == null || hungerCover.Disposed || bladderCover.Disposed || hungerCover.Parent == null || bladderCover.Parent == null)
            { ReleaseCovers(); return; }
            if (hunger == null || !hunger.Matches(hungerCover) || bladder == null || !bladder.Matches(bladderCover))
            {
                ReleaseCovers();
                try
                {
                    hunger = new Cover(hungerCover, "Arcana.Fairy.Needs.Hunger");
                    bladder = new Cover(bladderCover, "Arcana.Fairy.Needs.Bladder");
                }
                catch { ReleaseCovers(); throw; }
            }
            hunger.Show(); bladder.Show();
        }
        public void Dispose()
        {
            try { ReleaseCovers(); } finally { colors.Dispose(); }
        }
        private void ReleaseCovers()
        {
            Cover oldHunger = hunger, oldBladder = bladder;
            hunger = null; bladder = null;
            try { if (oldHunger != null) oldHunger.Dispose(); }
            finally { if (oldBladder != null) oldBladder.Dispose(); }
        }
        private sealed class Cover : IDisposable
        {
            private readonly Window template;
            private readonly Layout layout;
            private readonly Window root, dust;
            private readonly ImageDrawable dustDrawing;
            private readonly string message;
            private bool disposed;
            private readonly bool dustAvailable;
            internal Cover(Window source, string key)
            {
                template = source; message = JournalText.Get(key);
                try
                {
                    layout = UIManager.LoadLayoutAndAddToWindow(NativeLayouts.Key(NativeLayouts.FairyNeedsCover), source.Parent);
                    root = NativeLayouts.Root<Window>(layout, NativeLayouts.FairyNeedsCover);
                    root.Visible = false;
                    dust = NativeLayouts.Require<Window>(root, NativeLayouts.FairyNeedsDust);
                    dustDrawing = dust.Drawable as ImageDrawable;
                    if (dustDrawing == null)
                        throw new InvalidOperationException("Fairy dust cover image slot is unavailable.");
                    ResourceKey art = new ResourceKey(ResourceUtils.HashString64("SupernaturalExpandedFairyNeedsDustCover"), 0x2F7D0004, 0);
                    if (World.ResourceExists(art))
                    {
                        UIImage loaded = UIManager.LoadUIImage(art);
                        if (NativeUi.HasImage(loaded)) { dustDrawing.Image = loaded; dustAvailable = true; }
                    }

                    dust.IgnoreMouse = true;
                    root.TooltipText = message;
                }
                catch { Dispose(); throw; }
            }
            internal bool Matches(Window source)
            { return !disposed && source == template && !root.Disposed && root.Parent == source.Parent; }
            internal void Show()
            {
                if (disposed || root.Disposed || template.Disposed) return;
                root.Area = template.Area;
                Rect local = new Rect(0f, 0f, root.Area.Width, root.Area.Height);
                dust.Area = local;
                bool visible = dustAvailable && NativeUi.HasImage(dustDrawing.Image);
                dust.Visible = visible;
                root.TooltipText = message;
                root.Visible = visible;
                root.MoveToFront();
            }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                // Remove only Arcana's cover, even after a native HUD rebuild.
                NativeLayouts.Release(layout, root != null && root.Disposed);
            }
        }
    }

    // Tint only the displayed bars after native repaint; leave motive data and textures intact.
    internal sealed class FairyNeedColors : IDisposable
    {
        private static readonly Type PanelType = typeof(HudController).Assembly.GetType("Sims3.UI.Hud.MotivesPanel");
        private static readonly Type BarType = PanelType == null ? null : PanelType.GetNestedType("MotiveBar", BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo Bars = PanelType == null ? null : PanelType.GetField("mMotiveBars", NativeReflection.Instance);
        private static readonly FieldInfo Foreground = BarType == null ? null : BarType.GetField("mForegroundFillWin", NativeReflection.Instance);
        private static readonly FieldInfo NativeRanges = typeof(Sims3.Gameplay.Autonomy.Motive).GetField("kLHSMoodColorRanges", NativeReflection.Static);

        private const float MissingMotive = -1000f;
        private readonly Dictionary<WindowBase, Color> natives = new Dictionary<WindowBase, Color>();
        private readonly Dictionary<WindowBase, uint> painted = new Dictionary<WindowBase, uint>();

        internal void Update(object panel, SimInfo info, bool fairy)
        {
            if (panel == null || !fairy || info == null || info.mMotives == null || Bars == null || Foreground == null) { Dispose(); return; }
            Array bars = NativeReflection.Field(Bars, panel, "MotivesPanel.mMotiveBars") as Array;
            if (bars == null) { Dispose(); return; }
            float hue, saturation, value;
            Color accent = new Color(OccultAssetData.Accent(OccultTypes.Fairy));
            ToHsv(accent, out hue, out saturation, out value);
            float topSaturation, topValue;
            NativeTop(out topSaturation, out topValue);
            List<WindowBase> present = new List<WindowBase>();
            for (int i = 0; i < bars.Length && i < info.mMotives.Length; i++)
            {
                object bar = bars.GetValue(i);
                MotiveInfo motive = info.mMotives[i];
                if (bar == null || motive == null || motive.mValue <= MissingMotive) continue;
                // EA declares this control as WindowBase, not necessarily Window.
                WindowBase fill = NativeReflection.Field(Foreground, bar, "MotiveBar.mForegroundFillWin") as WindowBase;
                if (fill == null || fill.Disposed) continue;
                present.Add(fill);
                // Native fills are HSV tuning already converted to RGB; urgency lives in the
                // background fill, so keep the native depth cue and swap only the hue.
                float nativeHue, nativeSaturation, nativeValue;
                ToHsv(motive.mFillColor, out nativeHue, out nativeSaturation, out nativeValue);
                uint tint = FromHsv(hue, Math.Min(1f, nativeSaturation * saturation / topSaturation),
                    Math.Min(1f, nativeValue * value / topValue), motive.mFillColor.Alpha);
                natives[fill] = motive.mFillColor;
                painted[fill] = tint;
                if (fill.ShadeColor.ARGB != tint)
                {
                    fill.ShadeColor = new Color(tint);
                    fill.Invalidate();
                }
            }
            List<WindowBase> gone = new List<WindowBase>();
            foreach (WindowBase fill in painted.Keys)
                if (!present.Contains(fill)) gone.Add(fill);
            foreach (WindowBase fill in gone) Restore(fill);
        }

        private static void NativeTop(out float saturation, out float value)
        {
            saturation = 0.9f; value = 0.9f;
            float[] ranges = NativeRanges == null ? null : NativeRanges.GetValue(null) as float[];
            if (ranges == null || ranges.Length < 6 || ranges[4] <= 0f || ranges[5] <= 0f) return;
            saturation = ranges[4]; value = ranges[5];
        }

        private static void ToHsv(Color color, out float hue, out float saturation, out float value)
        {
            float red = color.Red / 255f, green = color.Green / 255f, blue = color.Blue / 255f;
            float brightest = Math.Max(red, Math.Max(green, blue)), darkest = Math.Min(red, Math.Min(green, blue)), spread = brightest - darkest;
            value = brightest;
            saturation = brightest <= 0f ? 0f : spread / brightest;
            if (spread <= 0f) { hue = 0f; return; }
            if (brightest == red) hue = (green - blue) / spread;
            else if (brightest == green) hue = 2f + (blue - red) / spread;
            else hue = 4f + (red - green) / spread;
            hue /= 6f;
            if (hue < 0f) hue += 1f;
        }

        private static uint FromHsv(float hue, float saturation, float value, byte alpha)
        {
            float sector = hue * 6f % 6f;
            int index = (int)Math.Floor(sector);
            float part = sector - index;
            float low = value * (1f - saturation), falling = value * (1f - saturation * part), rising = value * (1f - saturation * (1f - part));
            float red, green, blue;
            switch (index)
            {
                case 0: red = value; green = rising; blue = low; break;
                case 1: red = falling; green = value; blue = low; break;
                case 2: red = low; green = value; blue = rising; break;
                case 3: red = low; green = falling; blue = value; break;
                case 4: red = rising; green = low; blue = value; break;
                default: red = value; green = low; blue = falling; break;
            }
            return new Color((int)Math.Round(red * 255f), (int)Math.Round(green * 255f), (int)Math.Round(blue * 255f), alpha).ARGB;
        }

        private void Restore(WindowBase fill)
        {
            uint tint;
            Color native;

            if (painted.TryGetValue(fill, out tint) && natives.TryGetValue(fill, out native)
                && !fill.Disposed && fill.ShadeColor.ARGB == tint)
            {
                fill.ShadeColor = native;
                fill.Invalidate();
            }
            painted.Remove(fill);
            natives.Remove(fill);
        }

        public void Dispose()
        {
            foreach (WindowBase fill in new List<WindowBase>(painted.Keys)) Restore(fill);
            painted.Clear(); natives.Clear();
        }
    }
}
