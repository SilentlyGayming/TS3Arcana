using Sims3.SimIFace;
using System.Reflection;

[assembly: Tunable]
[assembly: PersistableStatic]
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: AssemblyFileVersion("0.9.12.0")]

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
        private static readonly Dictionary<string, bool> reportedOperations = new Dictionary<string, bool>();
        private static int logs;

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
            reportedOperations.Clear();
            logs = 0;
            foreach (PerkProgressSource source in PerkProgressSource.All) source.ResetThresholds();
            try
            {
                WishState.Prepare();
                if (GameUtils.IsInstalled(ProductVersion.EP7)) SpellKnowledgeGates.Prepare();
                MagicLifecycle.Prepare();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                Report("Preparing Spell Knowledge and Witch recovery", error);
            }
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
            if (GameUtils.IsInstalled(ProductVersion.EP7))
            {
                try { PerkLedger.StartWorld(); }
                catch (ResetException) { throw; }
                catch (Exception error) { Report("Preparing travelling perk ledgers", error); }
            }
            FairyHooks.HideObsoleteFairyReward();
            RunLater(FairyHooks.HideObsoleteFairyReward);
            ArcanaCheats.Start();
            try { ArcanaSettingsAccess.Start(); }
            catch (ResetException) { ArcanaSettingsAccess.Stop(); throw; }
            catch (Exception error) { ArcanaSettingsAccess.Stop(); Report("Starting Arcana settings", error); }
            TryRun("Starting occult menu icons", OccultPieMenu.Start);
            try { WishState.Start(); }
            catch (ResetException) { throw; }
            catch (Exception error) { Report("Starting Genie wishes", error); }
            entry = new SPJournalBaseHooks();
            entry.Refresh();
            meter = new OccultMeter();
            try
            {
                MagicLifecycle.Start();
            }
            catch (ResetException)
            {
                throw;
            }
            catch (Exception error)
            {
                MagicLifecycle.Stop();
                Report("Starting Witch gameplay", error);
            }
            TryRun("Updating moodlet names", MoodletNames.Refresh);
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
            TryRun("Stopping death handling", DeathManagement.Stop);
            TryRun("Stopping Arcana settings", ArcanaSettingsAccess.Stop);
            TryRun("Stopping cheats", ArcanaCheats.Stop);
            TryRun("Stopping visitors", SupernaturalVisitors.Suspend);
            TryRun("Stopping occult menu icons", OccultPieMenu.Stop);
            TryRun("Releasing resting Genies", LampRetreat.ReleaseAll);
            TryRun("Clearing age wishes", WishAging.Clear);
            TryRun("Stopping Genie wishes", WishState.Stop);
            TryRun("Stopping magic", MagicLifecycle.Stop);
            TryRun("Stopping Journal animation", UiAnimationClock.Shutdown);
            Close(window);
            if (meter != null)
            {
                OccultMeter oldMeter = meter;
                meter = null;
                oldMeter.Dispose();
            }
            if (entry != null)
            {
                SPJournalBaseHooks old = entry;
                entry = null;
                try
                {
                    old.Dispose();
                }
                catch (ResetException)
                {
                    throw;
                }
                catch (Exception error)
                {
                    Report("Removing the Simology button", error);
                }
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
                if (worldReady && token == generation)
                {
                    try { action(); }
                    catch (ResetException) { throw; }
                    catch (Exception error)
                    {
                        MethodInfo method = action.Method;
                        string owner = method.DeclaringType == null ? "unknown" : method.DeclaringType.FullName;
                        ReportOnce("Deferred callback: " + owner + "." + method.Name, error);
                    }
                }
            }));
        }

        internal static void TryRun(string operation, Sims3.UI.Function action)
        {
            try { action(); }
            catch (ResetException) { throw; }
            catch (Exception error) { ReportOnce(operation, error); }
        }

        private const int MostLogs = 20;

        internal static void ReportOnce(string operation, Exception error) { Report(operation, error); }

        // Each failing operation is logged once per world.
        internal static void Report(string operation, Exception error)
        {
            if (reportedOperations.ContainsKey(operation)) return;
            reportedOperations[operation] = true;
            if (logs >= MostLogs) return;
            logs++;
            WriteLog("<Operation>" + Escape(operation) + "</Operation><Exception>"
                + Escape(error.ToString()) + "</Exception>");
        }

        private static bool WriteLog(string payload)
        {
            try
            {
                uint handle = 0;
                Simulator.CreateScriptErrorFile(ref handle);
                if (handle == 0)
                {
                    return false;
                }
                try
                {
                    string xml = "<SupernaturalJournal>" + payload + "</SupernaturalJournal>";
                    char[] buffer = new char[xml.Length + 1];
                    xml.CopyTo(0, buffer, 0, xml.Length);
                    return Simulator.AppendToScriptErrorFile(handle, buffer);
                }
                finally
                {
                    Simulator.CloseScriptErrorFile(handle);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string Escape(string value)
        {
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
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
