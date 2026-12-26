namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::Sims3.SimIFace;

    internal static class ArcanaSettingsStore
    {
        // The setting IDs of the MCM page and the keys in saved games. Every setting starts on.
        internal static readonly string[] Keys = { "AdultLethalMode", "ClassicNames", "RestrictAlchemy", "EnchantedObjectSparkles" };
        [PersistableStatic] internal static Dictionary<string, bool> sValues;

        internal static void EnsureDefaults()
        {
            if (sValues == null) sValues = WorldStateOwnership.Own("settings", new Dictionary<string, bool>());
            foreach (string key in Keys)
                if (!sValues.ContainsKey(key)) sValues.Add(key, true);
        }
        internal static bool LethalityMode
        {
            get
            {
                bool enabled;
                return sValues == null || !sValues.TryGetValue("AdultLethalMode", out enabled) || enabled;
            }
        }
        internal static bool ClassicNames { get { return Enabled("ClassicNames"); } }
        internal static bool RestrictAlchemy { get { return Enabled("RestrictAlchemy"); } }
        internal static bool EnchantedObjectSparkles { get { return Enabled("EnchantedObjectSparkles"); } }
        internal static bool Enabled(string key)
        {
            bool enabled;
            return sValues == null || !sValues.TryGetValue(key, out enabled) || enabled;
        }
        internal static void Set(string key, bool enabled)
        {
            EnsureDefaults();
            sValues[key] = enabled;
            if (key == "ClassicNames") JournalBootstrap.RunLater(MoodletNames.Refresh);
            if (!EnchantedObjectSparkles) JournalBootstrap.RunLater(delegate
            { if (!EnchantedObjectSparkles) EnchantmentSparkles.Clear(); });
        }
        internal static void ClearAfterQuit() { sValues = null; }
    }

    // Settings are changed in Mod Configuration Menu. Without it, each save keeps the values it has.
    internal static class ArcanaSettingsAccess
    {
        private const string McmId = "SilentlyGayming.Arcana";
        private static bool active;

        internal static void Start()
        {
            active = true;
            ArcanaSettingsStore.EnsureDefaults();
            McmBridge.Refresh();
            string problem = null;
            if (McmBridge.Available)
            {
                List<string> missing = new List<string>();
                foreach (string key in ArcanaSettingsStore.Keys)
                    if (!Bind(key)) missing.Add(key);
                if (missing.Count > 0) problem = "MCM did not register: " + string.Join(", ", missing.ToArray());
            }
            else if (McmBridge.LastError != null) problem = "MCM is installed but could not be used.";
            if (problem != null) JournalBootstrap.Report("Connecting settings to MCM", new InvalidOperationException(problem, McmBridge.LastError));
        }

        // MCM accepts a binding even when its page has no such setting, so the setting is looked up as well.
        private static bool Bind(string key)
        {
            return McmBridge.BindSetting(McmId, key, ReadForMcm, WriteFromMcm) && McmBridge.GetValueText(McmId, key) != null;
        }

        internal static void Stop() { active = false; }

        private static string ReadForMcm(string key) { return ArcanaSettingsStore.Enabled(key) ? "true" : "false"; }
        private static void WriteFromMcm(KeyValuePair<string, string> change)
        {
            // MCM can finish loading a world first. Refusing here makes it send the value again when Arcana binds.
            if (!active) throw new InvalidOperationException("Arcana's settings are not loaded.");
            ArcanaSettingsStore.Set(change.Key, change.Value == "true");
        }
    }
}
