// Based on McmBridge.cs from the Mod Configuration Menu SDK: calls MCM by reflection, so Arcana also runs without it.
// Changed for Arcana: game resets are passed on unwrapped, and LastError keeps the reason a call failed.
using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.SimIFace;

namespace Arcana
{
    internal static class McmBridge
    {
        private const string AssemblyName = "ModConfigurationMenu";
        private const string ApiType = "ModConfigurationMenu.Mcm";

        private static readonly Dictionary<string, MethodInfo> sMethods = new Dictionary<string, MethodInfo>();
        private static Type sApi;
        private static int sApiVersion;
        private static bool sSearched;
        private static Exception sLastError;

        internal static bool Available { get { return Api != null; } }

        internal static Exception LastError { get { return sLastError; } }

        internal static int ApiVersion { get { return Api != null ? sApiVersion : 0; } }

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
                        MethodInfo version = type == null ? null : type.GetMethod("GetApiVersion", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                        if (version == null) throw new MissingMethodException(ApiType, "GetApiVersion");
                        sApiVersion = (int)version.Invoke(null, null);
                        sApi = type;
                        break;
                    }
                }
                catch (Exception error)
                {
                    PassReset(error);
                    sLastError = error;
                    sApi = null;
                }
                return sApi;
            }
        }

        // Looks for MCM again on the next call if it was not found; call it from your world load handler.
        internal static void Refresh()
        {
            if (sApi == null) sSearched = false;
            sLastError = null;
        }

        // Calls one of MCM's static methods, or returns null when MCM or the method is missing.
        private static object Call(string name, Type[] signature, object[] args)
        {
            Type api = Api;
            if (api == null) return null;
            try
            {
                MethodInfo method;
                if (!sMethods.TryGetValue(name, out method))
                    sMethods[name] = method = api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, signature, null);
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

        private static bool CallBool(string name, Type[] signature, params object[] args)
        {
            object result = Call(name, signature, args);
            return result is bool && (bool)result;
        }

        private static readonly Type S = typeof(string);

        // Registers a declaration from script; error says why when it returns false.
        internal static bool RegisterModXml(string xml, out string error)
        {
            object[] args = { xml, null };
            object result = Call("RegisterModXml", new Type[] { S, S.MakeByRefType() }, args);
            error = args[1] as string ?? (Api == null ? "Mod Configuration Menu is not installed" : null);
            return result is bool && (bool)result;
        }

        internal static bool RegisterMod(string modId, string name) { return CallBool("RegisterMod", new Type[] { S, S }, modId, name); }

        internal static bool RegisterTab(string modId, string tabId, string name) { return CallBool("RegisterTab", new Type[] { S, S, S }, modId, tabId, name); }

        internal static bool RegisterSetting(string modId, string tabId, string kind, string settingId, string name, string defaultValue, string attributes)
        {
            return CallBool("RegisterSetting", new Type[] { S, S, S, S, S, S, S }, modId, tabId, kind, settingId, name, defaultValue, attributes);
        }

        internal static bool UnregisterMod(string modId) { return CallBool("UnregisterMod", new Type[] { S }, modId); }

        internal static bool IsRegistered(string modId) { return CallBool("IsRegistered", new Type[] { S }, modId); }

        internal static bool RegisterAction(string modId, string actionId, Action<string> handler)
        {
            return CallBool("RegisterAction", new Type[] { S, S, typeof(Action<string>) }, modId, actionId, handler);
        }

        internal static bool BindSetting(string modId, string settingId, Converter<string, string> getter, Action<KeyValuePair<string, string>> setter)
        {
            return CallBool("BindSetting", new Type[] { S, S, typeof(Converter<string, string>), typeof(Action<KeyValuePair<string, string>>) }, modId, settingId, getter, setter);
        }

        internal static bool RegisterValidator(string modId, string settingId, Converter<string, string> validator)
        {
            return CallBool("RegisterValidator", new Type[] { S, S, typeof(Converter<string, string>) }, modId, settingId, validator);
        }

        internal static bool RegisterCondition(string modId, string conditionId, Predicate<string> check)
        {
            return CallBool("RegisterCondition", new Type[] { S, S, typeof(Predicate<string>) }, modId, conditionId, check);
        }

        internal static bool SubscribeChanged(string modId, Action<string> handler) { return CallBool("SubscribeChanged", new Type[] { S, typeof(Action<string>) }, modId, handler); }

        internal static void UnsubscribeChanged(string modId, Action<string> handler) { Call("UnsubscribeChanged", new Type[] { S, typeof(Action<string>) }, new object[] { modId, handler }); }

        internal static string GetValueText(string modId, string settingId) { return Call("GetValueText", new Type[] { S, S }, new object[] { modId, settingId }) as string; }

        internal static bool GetBool(string modId, string settingId, bool fallback)
        {
            object value = Call("GetBool", new Type[] { S, S, typeof(bool) }, new object[] { modId, settingId, fallback });
            return value is bool ? (bool)value : fallback;
        }

        internal static int GetInt(string modId, string settingId, int fallback)
        {
            object value = Call("GetInt", new Type[] { S, S, typeof(int) }, new object[] { modId, settingId, fallback });
            return value is int ? (int)value : fallback;
        }

        internal static float GetFloat(string modId, string settingId, float fallback)
        {
            object value = Call("GetFloat", new Type[] { S, S, typeof(float) }, new object[] { modId, settingId, fallback });
            return value is float ? (float)value : fallback;
        }

        internal static string GetString(string modId, string settingId, string fallback)
        {
            return Call("GetString", new Type[] { S, S, S }, new object[] { modId, settingId, fallback }) as string ?? fallback;
        }
    }
}
