namespace Arcana
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Reflection;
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

    // Based on McmBridge.cs from the Mod Configuration Menu SDK: calls MCM by reflection, so Arcana also runs without it.
    // Changed for Arcana: game resets are passed on unwrapped, and LastError keeps the reason a call failed.
    internal static class McmBridge
    {
        private const string AssemblyName = "ModConfigurationMenu";
        private const string ApiType = "ModConfigurationMenu.Mcm";
        private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

        private static Type sApi;
        private static bool sSearched;
        private static Exception sLastError;

        internal static bool Available { get { return Api != null; } }
        internal static Exception LastError { get { return sLastError; } }

        // Finds MCM among the loaded assemblies once, until Refresh asks again.
        private static Type Api
        {
            get
            {
                if (sSearched) return sApi;
                sSearched = true;
                try
                {
                    foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (assembly.GetName().Name != AssemblyName) continue;
                        Type type = assembly.GetType(ApiType, false);
                        MethodInfo version = type == null ? null : type.GetMethod("GetApiVersion", PublicStatic, null, Type.EmptyTypes, null);
                        if (version == null) throw new MissingMethodException(ApiType, "GetApiVersion");
                        // A version that cannot be read means this MCM cannot be used.
                        version.Invoke(null, null);
                        sApi = type;
                        break;
                    }
                }
                catch (Exception error)
                {
                    PassReset(error);
                    sLastError = error;
                }
                return sApi;
            }
        }

        // Looks for MCM again on the next call if it was not found.
        internal static void Refresh()
        {
            if (sApi == null) sSearched = false;
            sLastError = null;
        }

        internal static bool BindSetting(string modId, string settingId, Converter<string, string> getter, Action<KeyValuePair<string, string>> setter)
        {
            object bound = Call("BindSetting", new Type[] { typeof(string), typeof(string), typeof(Converter<string, string>), typeof(Action<KeyValuePair<string, string>>) },
                modId, settingId, getter, setter);
            return bound is bool && (bool)bound;
        }

        internal static string GetValueText(string modId, string settingId)
        {
            return Call("GetValueText", new Type[] { typeof(string), typeof(string) }, modId, settingId) as string;
        }

        // Calls one of MCM's static methods, or returns null when MCM or the method is missing.
        private static object Call(string name, Type[] signature, params object[] args)
        {
            Type api = Api;
            if (api == null) return null;
            try
            {
                MethodInfo method = api.GetMethod(name, PublicStatic, null, signature, null);
                if (method == null) throw new MissingMethodException(ApiType, name);
                return method.Invoke(null, args);
            }
            catch (Exception error)
            {
                PassReset(error);
                sLastError = error;
                return null;
            }
        }

        // The game resets scripts with a ResetException. Reflection wraps it, and callers only recognize the original.
        private static void PassReset(Exception error)
        {
            for (; error != null; error = error.InnerException)
            {
                ResetException reset = error as ResetException;
                if (reset != null) throw reset;
            }
        }
    }
}
