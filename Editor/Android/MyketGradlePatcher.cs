using System;
using System.Text.RegularExpressions;

namespace MyketPlugin.Editor
{
    /// <summary>
    /// Text changes applied to the generated Android Gradle project. Pure string logic without Unity APIs,
    /// so it works the same with the Gradle files of Unity 2021.3, 2022.3 and Unity 6.
    /// </summary>
    public static class MyketGradlePatcher
    {
        public const string BeginMarker = "// Myket IAB placeholders (begin)";
        public const string EndMarker = "// Myket IAB placeholders (end)";
        public const string ProguardMarker = "# Myket IAB keep rules";

        public const string MarketApplicationId = "ir.mservices.market";
        public const string MarketBindAddress = "ir.mservices.market.InAppBillingService.BIND";
        public const string MarketPermission = "ir.mservices.market.BILLING";

        private static readonly Regex DefaultConfigStart = new Regex(@"\bdefaultConfig\s*\{", RegexOptions.Compiled);
        private static readonly Regex ExistingBlock = new Regex(
            @"[ \t]*" + Regex.Escape(BeginMarker) + @".*?" + Regex.Escape(EndMarker) + @"[ \t]*\r?\n?",
            RegexOptions.Compiled | RegexOptions.Singleline);

        public const string ProguardRules =
            ProguardMarker + "\n" +
            "-keep class ir.myket.billingclient.** { *; }\n" +
            "-keep interface ir.myket.billingclient.** { *; }\n" +
            "-keep class com.android.vending.billing.** { *; }\n" +
            "-keep interface com.android.vending.billing.** { *; }\n";

        /// <summary>
        /// Adds the manifest placeholders that the Myket billing library manifest needs to the end of the
        /// defaultConfig block of the launcher build.gradle. Existing placeholders are kept (putAll), and a
        /// previous Myket block is replaced, so the patch is idempotent.
        /// </summary>
        public static string AddManifestPlaceholders(string gradle)
        {
            if (gradle == null)
                throw new ArgumentNullException("gradle");

            gradle = ExistingBlock.Replace(gradle, string.Empty);

            var match = DefaultConfigStart.Match(gradle);
            if (!match.Success)
                throw new InvalidOperationException("The launcher build.gradle has no defaultConfig block.");

            var close = FindClosingBrace(gradle, match.Index + match.Length - 1);
            if (close < 0)
                throw new InvalidOperationException("The defaultConfig block of the launcher build.gradle is not closed.");

            var newline = gradle.Contains("\r\n") ? "\r\n" : "\n";
            var lineStart = gradle.LastIndexOf('\n', close) + 1;
            var closingIndent = gradle.Substring(lineStart, close - lineStart);
            var onlyIndentBefore = closingIndent.Trim().Length == 0;
            var indent = (onlyIndentBefore ? closingIndent : string.Empty) + "    ";

            var block =
                indent + BeginMarker + newline +
                indent + "manifestPlaceholders.putAll([" + newline +
                indent + "    marketApplicationId: \"" + MarketApplicationId + "\"," + newline +
                indent + "    marketBindAddress  : \"" + MarketBindAddress + "\"," + newline +
                indent + "    marketPermission   : \"" + MarketPermission + "\"" + newline +
                indent + "])" + newline +
                indent + EndMarker + newline;

            if (onlyIndentBefore)
                return gradle.Substring(0, lineStart) + block + gradle.Substring(lineStart);

            return gradle.Substring(0, close) + newline + block + gradle.Substring(close);
        }

        /// <summary>Appends the keep rules for the reflection-based billing bridge when they are missing.</summary>
        public static string AddProguardRules(string proguard)
        {
            proguard = proguard ?? string.Empty;
            if (proguard.Contains(ProguardMarker))
                return proguard;

            if (proguard.Length > 0 && !proguard.EndsWith("\n", StringComparison.Ordinal))
                proguard += "\n";
            return proguard + ProguardRules;
        }

        private static int FindClosingBrace(string text, int openIndex)
        {
            var depth = 0;
            for (var i = openIndex; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    i = SkipToLineEnd(text, i);
                    continue;
                }

                if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (end < 0)
                        return -1;
                    i = end + 1;
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    i = SkipString(text, i);
                    continue;
                }

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return i;
                }
            }

            return -1;
        }

        private static int SkipToLineEnd(string text, int index)
        {
            var end = text.IndexOf('\n', index);
            return end < 0 ? text.Length : end;
        }

        private static int SkipString(string text, int index)
        {
            var quote = text[index];
            for (var i = index + 1; i < text.Length; i++)
            {
                if (text[i] == '\\')
                {
                    i++;
                    continue;
                }

                if (text[i] == quote || text[i] == '\n')
                    return i;
            }

            return text.Length;
        }
    }
}
