namespace Arcana
{
    using global::System;
    using global::System.Globalization;
    using global::System.Text;
    using global::Sims3.SimIFace;

    internal static class JournalText
    {
        private const char NativeMark = '@';
        private const string ClassicSuffix = ".Classic";
        private const int NativeIdLength = 16;

        // Every language table is complete at build time, so a missing string shows its key rather than nothing.
        internal static string Get(string key)
        {
            string classic = Classic(key);
            if (classic != null) return classic;
            string text = StringTable.GetLocalizedString(ResourceUtils.HashString64(key));
            if (string.IsNullOrEmpty(text)) return key;
            return text[0] == NativeMark ? Native(text) : text;
        }

        // The Classic Names version of a line, or null when the setting is off or the line names no magic.
        internal static string Classic(string key)
        {
            if (!ArcanaSettingsStore.ClassicNames) return null;
            string text = StringTable.GetLocalizedString(ResourceUtils.HashString64(key + ClassicSuffix));
            return string.IsNullOrEmpty(text) ? null : text;
        }

        // The key to show for a line the game looks up itself.
        internal static string Shown(string key) { return Classic(key) == null ? key : key + ClassicSuffix; }

        // "@" + the ID of a string the game already translates + the English text to use without it.
        private static string Native(string text)
        {
            ulong id;
            if (text.Length <= NativeIdLength + 1 || !ulong.TryParse(text.Substring(1, NativeIdLength),
                NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out id)) return text;
            string official = StringTable.GetLocalizedString(id);
            return string.IsNullOrEmpty(official) ? text.Substring(NativeIdLength + 1) : official;
        }

        private static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };

        internal static string Numeral(int value)
        {
            return value >= 1 && value <= Numerals.Length ? Numerals[value - 1] : value.ToString();
        }

        // A translation with broken placeholders is shown as written instead of stopping the page.
        internal static string Format(string key, params object[] values)
        {
            string text = Get(key);
            try { return string.Format(CultureInfo.CurrentCulture, text, values); }
            catch (FormatException) { return text; }
        }
    }

    internal static class NativeText
    {
        internal static string Normalize(string value)
        {
            StringBuilder result = new StringBuilder();
            if (value != null)
                foreach (char character in value)
                    if (char.IsLetterOrDigit(character)) result.Append(char.ToLowerInvariant(character));
            return result.ToString();
        }
    }

    internal static class PerkText
    {
        internal static string[] Entry(string treePrefix, string key, int tiers)
        {
            string prefix = treePrefix + key;
            string[] entry = new string[tiers + 1];
            entry[0] = JournalText.Get(prefix + ".Tagline");
            for (int tier = 1; tier <= tiers; tier++)
            {
                entry[tier] = JournalText.Get(prefix + ".Description." + tier.ToString(CultureInfo.InvariantCulture));
            }
            return entry;
        }
    }

    internal static class PercentText
    {
        internal static long AbsoluteTenths(double percent)
        {
            return (long)Math.Floor(Math.Abs(percent) * 10.0 + 0.5);
        }

        internal static string Format(float percent, bool signed)
        {
            if (float.IsNaN(percent) || float.IsInfinity(percent))
            {
                return JournalText.Get("Arcana.Common.UnavailableValue");
            }

            long tenths = AbsoluteTenths(percent);
            string number = (tenths / 10m).ToString("0.#", CultureInfo.CurrentCulture);

            if (signed)
            {
                return JournalText.Format("Arcana.Common.SignedPercent", percent < 0f && tenths != 0 ? "-" : "+", number);
            }
            return JournalText.Format("Arcana.Common.Percent", number);
        }
    }
}
