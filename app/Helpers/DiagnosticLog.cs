using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Helpers
{
    /// <summary>
    /// Local rolling diagnostic log in the data root (AUD-02, ADR-086): logs/app.log plus up
    /// to four older files of about 256 KB each. One redacted line per event: event name,
    /// exception types, messages and stack frames. It never records project payloads,
    /// device passwords, URL user info or URL query/fragment text, and it is never sent
    /// anywhere. Writing never throws and never blocks on a missing or locked folder.
    /// </summary>
    internal static class DiagnosticLog
    {
        internal const long MaxFileBytes = 256 * 1024;
        internal const int MaxFiles = 5;
        internal const int MaxLineChars = 4096;
        private const int MaxPendingLines = 64;

        private static readonly object Gate = new();
        private static readonly List<string> Pending = new();
        private static string? _directory;

        internal static string? Directory { get { lock (Gate) return _directory; } }

        /// <summary>Starts writing to <paramref name="directory"/>; lines recorded before this are kept.</summary>
        internal static void Initialize(string? directory)
        {
            lock (Gate)
            {
                _directory = directory;
                if (directory == null) return;
                foreach (var line in Pending) Append(directory, line);
                Pending.Clear();
            }
        }

        internal static void Write(string eventName, string? detail = null)
            => Record(eventName + (string.IsNullOrEmpty(detail) ? "" : " " + detail));

        internal static void Exception(string eventName, Exception error) => Record(eventName + " " + Describe(error));

        private static void Record(string text)
        {
            try
            {
                var line = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)
                    + " " + OneLine(Redact(text));
                lock (Gate)
                {
                    if (_directory != null) Append(_directory, line);
                    else if (Pending.Count < MaxPendingLines) Pending.Add(line);
                }
            }
            catch { /* diagnostics must never break the application */ }
        }

        private static void Append(string directory, string line)
        {
            try
            {
                System.IO.Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, "app.log");
                var info = new FileInfo(path);
                if (info.Exists && info.Length + line.Length + 2 > MaxFileBytes) Rotate(directory);
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private static void Rotate(string directory)
        {
            var oldest = Path.Combine(directory, $"app.{MaxFiles - 1}.log");
            if (File.Exists(oldest)) File.Delete(oldest);
            for (int i = MaxFiles - 2; i >= 1; i--)
            {
                var from = Path.Combine(directory, $"app.{i}.log");
                if (File.Exists(from)) File.Move(from, Path.Combine(directory, $"app.{i + 1}.log"));
            }
            File.Move(Path.Combine(directory, "app.log"), Path.Combine(directory, "app.1.log"));
        }

        /// <summary>Exception chain with types, messages and frames; source paths are cut to file names.</summary>
        internal static string Describe(Exception error)
        {
            var text = new StringBuilder();
            int depth = 0;
            for (Exception? e = error; e != null && depth < 8; e = e.InnerException, depth++)
            {
                if (depth > 0) text.Append(" ---> ");
                text.Append(e.GetType().FullName).Append(": ").Append(e.Message);
                if (e is AggregateException { InnerExceptions.Count: > 1 } many)
                    text.Append(" (").Append(many.InnerExceptions.Count.ToString(CultureInfo.InvariantCulture)).Append(" inner)");
            }
            if (error.StackTrace is { } stack) text.Append(" | ").Append(SourcePaths.Replace(stack, " in $1:line"));
            return text.ToString();
        }

        private static readonly Regex SourcePaths = new(@" in [^\r\n]*?([^\\/\r\n]+\.cs):line", RegexOptions.CultureInvariant);

        // scheme://user:pass@host/path?query#fragment -> scheme://host/path?[redacted]
        private static readonly Regex Urls = new(
            @"(?i)\b(?<scheme>[a-z][a-z0-9+.\-]*://)(?<user>[^/\s?#@""'<>]*@)?(?<place>[^\s?#""'<>]*)(?<rest>[?#][^\s""'<>]*)?",
            RegexOptions.CultureInvariant);

        // "key": "value", key=value, key: value. Only the key and separator are consumed, so a
        // secret right after an ordinary "Type: " prefix is still found.
        private static readonly Regex Pairs = new(
            @"(?i)(""?)([a-z0-9_\-]+)\1\s*[:=]\s*(?=(?<value>""(?:[^""\\]|\\.)*""|[^\s,;&}\]]+))",
            RegexOptions.CultureInvariant);

        /// <summary>Removes values of secret-looking keys and URL credentials, queries and fragments.</summary>
        internal static string Redact(string text)
        {
            text = Urls.Replace(text, m => m.Groups["scheme"].Value + m.Groups["place"].Value
                + (m.Groups["rest"].Success ? "?[redacted]" : ""));
            var result = new StringBuilder(text.Length);
            int position = 0;
            foreach (Match m in Pairs.Matches(text))
            {
                if (m.Index < position || !IsSecretKey(m.Groups[2].Value)) continue;
                result.Append(text, position, m.Index + m.Length - position).Append("[redacted]");
                position = m.Index + m.Length + m.Groups["value"].Length;
            }
            return result.Append(text, position, text.Length - position).ToString();
        }

        internal static bool IsSecretKey(string key)
        {
            var k = key.Replace('-', '_');
            return ProjectJson.SecretKeys.Contains(k)
                || k.Contains("password", StringComparison.OrdinalIgnoreCase)
                || k.Contains("secret", StringComparison.OrdinalIgnoreCase)
                || k.Contains("token", StringComparison.OrdinalIgnoreCase);
        }

        private static string OneLine(string text)
        {
            var line = text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            return line.Length <= MaxLineChars ? line : line[..MaxLineChars] + "…";
        }
    }
}
