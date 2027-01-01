using Sims3.SimIFace;
using System.Reflection;

[assembly: Tunable]
[assembly: PersistableStatic]
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: AssemblyFileVersion("0.9.26.7")]

namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;

    // The class keeps its first name: the game finds its tuning resource by it.
    public static partial class JournalBootstrap
    {
        [Tunable]
        public static bool kInstantiator = false;

        [Tunable] public static float kStudyExperienceFraction = 0.40f;
        [Tunable] public static float kStudyResearchIntervalMinutes = 30f;
        [Tunable] public static float kStudyDiscoveryChancePercent = 25f;
        [Tunable] public static float kStudyWitchSpeed = 1f;
        [Tunable] public static float kStudyFairySpeed = 0.5f;
        [Tunable] public static float kStudyGenieSpeed = 0.5f;
        [Tunable] public static float kStudyWitchMasterBonusPercent = 10f;
        [Tunable] public static float kStudyGenieAscendantBonusPercent = 25f;
        [Tunable] public static float kStudyWitchingHourBonusPercent = 20f;

        private static SPJournalBaseHooks entry;
        private static OccultMeter meter;
        private static SPJournalWindow window;
        private static bool worldReady;
        internal static bool IsWorldReady { get { return worldReady; } }
        private static int generation;
        [Persistable(false)] private static string loadedWorld;
        [Persistable(false)] private static bool loadPending;
        [Persistable(false)] private static readonly List<string> reported = new List<string>();

        static JournalBootstrap()
        {
            DeathManagement.Install();
            // Only occults registered here get Arcana's Journal and HUD meter; every other life state keeps its vanilla interface.
            SPJournalOccult.All.Add(new WitchJournal());
            SPJournalOccult.All.Add(new GenieJournal());
            SPJournalOccult.All.Add(new FairyJournal());
            World.OnWorldLoadFinishedEventHandler += OnWorldLoaded;
            World.OnWorldLoadStartedEventHandler += OnWorldStarting;
            World.OnWorldQuitEventHandler += OnWorldQuit;
        }

        private static void OnWorldStarting(object sender, EventArgs args)
        {
            loadPending = true;
            WorldStateOwnership.Suspend();
            EnchantedGrove.ForgetAll();
            OnWorldExiting(sender, args);
            reported.Clear();
            foreach (PerkProgressSource source in PerkProgressSource.All) source.ResetThresholds();
            TryRun(WishState.Prepare);
            if (GameUtils.IsInstalled(ProductVersion.EP7)) TryRun(SpellKnowledgeGates.Prepare);
            TryRun(MagicLifecycle.Prepare);
            TryRun(LovePotion.Prepare);
            TryRun(MysticFortunes.Prepare);
        }

        private static void OnWorldLoaded(object sender, EventArgs args)
        {
            string currentWorld = World.GetWorldFileName();
            bool transitioning = loadPending || (loadedWorld != null && !string.Equals(loadedWorld, currentWorld, StringComparison.OrdinalIgnoreCase));
            WorldStateOwnership.Suspend();
            if (transitioning) EnchantedGrove.ForgetAll();
            OnWorldExiting(sender, args);
            // A restored collection has a different managed identity from the previous
            // world's live collection. A missing static field may retain that identity.
            ReconcileWorldState(transitioning);
            loadedWorld = currentWorld;
            loadPending = false;
            worldReady = true;
            DeathManagement.Start();
            if (GameUtils.IsInstalled(ProductVersion.EP7)) TryRun(PerkLedger.StartWorld);
            TryRun(FairyHooks.HideObsoleteFairyReward);
            RunLater(FairyHooks.HideObsoleteFairyReward);
            TryRun(ArcanaCheats.Start);
            TryRun(ArcanaSettingsAccess.Start);
            OccultPieMenu.Start();
            TryRun(WishState.Start);
            entry = new SPJournalBaseHooks();
            entry.Refresh();
            meter = new OccultMeter();
            TryRun(MagicLifecycle.Start);
            TryRun(MoodletNames.Refresh);
            // World loading can replace the native buff and recipe tables.
            TryRun(LovePotion.Prepare);
            TryRun(MysticFortunes.Prepare);
            TryRun(MysticVisits.Start);
            meter.RefreshNow();
            meter.Refresh();
        }

        private static void OnWorldQuit(object sender, EventArgs args)
        {
            WorldStateOwnership.Suspend();
            EnchantedGrove.ForgetAll();
            try { OnWorldExiting(sender, args); }
            finally
            {
                WorldStateOwnership.Clear();
                loadedWorld = null;
                loadPending = false;
                ArcanaSettingsStore.ClearAfterQuit();
                StatusReaders.ClearIcons();
                MagicCasters.GeneratedHands = null;
                HeartsDesireLedger.Clear();
                RisingTide.Clear();
                GeniePerks.Clear();
                WitchProgressStore.sRecords = null;
                GenieProgressStore.sRecords = null;
                FairyProgressStore.sRecords = null;
                FairyEnchantments.Clear();
                EnchantmentEffects.ClearSaved();
                EnchantmentNative.ClearSaved();
                SupernaturalVisitors.ClearSaved();
                MysticRegistry.ClearSaved();
                EnchantmentRuntime.Clear();
                FairyMenu.Clear();
                FairyTuning.Clear();
                GenieRain.ResetSaved();
                WishLamp.ResetSaved();
                WishRepossession.ResetSaved();
                SpellKnowledgeGates.Restore();
                SpellKnowledgeRegistration.Restore();
                GenieWishMenu.Restore();
                DeathManagement.ClearSaved();
            }
        }

        private static void ReconcileWorldState(bool transitioning)
        {
            MagicCasters.ReconcileWorld(transitioning);
            WorldStateOwnership.Reconcile("witchPerks", ref WitchProgressStore.sRecords, transitioning);
            WorldStateOwnership.Reconcile("geniePerks", ref GenieProgressStore.sRecords, transitioning);
            WorldStateOwnership.Reconcile("fairyPerks", ref FairyProgressStore.sRecords, transitioning);
            FairyEnchantments.ReconcileWorld(transitioning);
            EnchantmentEffects.ReconcileWorld(transitioning);
            EnchantmentNative.ReconcileWorld(transitioning);
            SupernaturalVisitors.ReconcileWorld(transitioning);
            MysticRegistry.ReconcileWorld(transitioning);
            GeniePerks.ReconcileWorld(transitioning);
            RisingTide.ReconcileWorld(transitioning);
            HeartsDesireLedger.ReconcileWorld(transitioning);
            WorldStateOwnership.Reconcile("rain", ref GenieRain.sRain, transitioning);
            WorldStateOwnership.Reconcile("lamp", ref WishLamp.sHandoffs, transitioning);
            WorldStateOwnership.Reconcile("repo", ref WishRepossession.sRequests, transitioning);
            WorldStateOwnership.Reconcile("settings", ref ArcanaSettingsStore.sValues, transitioning);
            DeathManagement.ReconcileWorld(transitioning);
            WorldStateOwnership.Activate();
        }

        private static void OnWorldExiting(object sender, EventArgs args)
        {
            worldReady = false;
            PerkLedger.WorldReady = false;
            generation++;
            // Each system stops on its own, so one failure cannot leave the others running into the next world.
            TryRun(DeathManagement.Stop);
            TryRun(ArcanaSettingsAccess.Stop);
            TryRun(ArcanaCheats.Stop);
            TryRun(SupernaturalVisitors.Suspend);
            TryRun(MysticVisits.Stop);
            TryRun(OccultPieMenu.Stop);
            TryRun(LampRetreat.ReleaseAll);
            TryRun(WishAging.Clear);
            TryRun(WishState.Stop);
            TryRun(MagicLifecycle.Stop);
            TryRun(UiAnimationClock.Shutdown);
            TryRun(delegate { Close(window); });
            if (meter != null)
            {
                OccultMeter oldMeter = meter;
                meter = null;
                TryRun(oldMeter.Dispose);
            }
            if (entry != null)
            {
                SPJournalBaseHooks old = entry;
                entry = null;
                TryRun(old.Dispose);
            }
        }

        internal static void RunLater(Sims3.UI.Function action)
        {
            if (!worldReady)
            {
                return;
            }
            int token = generation;
            Simulator.AddObject(new Sims3.UI.OneShotFunctionTask(delegate
            {
                if (worldReady && token == generation) TryRun(action);
            }));
        }

        // For engine callbacks only: a listener or repeating alarm that throws is dropped for the session.
        internal static void TryRun(Sims3.UI.Function action)
        {
            try { action(); }
            catch (ResetException) { throw; }
            catch (Exception error) { Report(error); }
        }

        private const int MostReports = 20;

        // Uses the game's own script error file, once for each distinct error in a world.
        internal static void Report(Exception error)
        {
            string text = error.ToString();
            if (reported.Count >= MostReports || reported.Contains(text)) return;
            reported.Add(text);
            new Sims3.Gameplay.Utilities.ScriptError(null, error, 0).WriteMiniScriptError();
        }
    }

    // Track collection identity across world changes without keeping the previous world's objects
    // alive.
    internal static class WorldStateOwnership
    {
        [Persistable(false)] private static readonly Dictionary<string, WeakReference> owned = new Dictionary<string, WeakReference>();
        [Persistable(false)] private static bool active;

        internal static T Own<T>(string key, T value) where T : class
        {
            if (active) Remember(key, value);
            return value;
        }

        private static void Remember(string key, object value)
        {
            if (value == null) owned.Remove(key);
            else owned[key] = new WeakReference(value);
        }

        internal static void Reconcile<T>(string key, ref T value, bool transitioning) where T : class
        {
            WeakReference previous;
            if (transitioning && value != null && owned.TryGetValue(key, out previous)
                && object.ReferenceEquals(previous.Target, value)) value = null;
            // A newly deserialized field, even from an untagged legacy save, is retained.
            Remember(key, value);
        }

        internal static void Activate() { active = true; }
        internal static void Suspend() { active = false; }
        internal static void Clear() { active = false; owned.Clear(); }
    }
}
