using System.Text.Json;
using System.Text.RegularExpressions;

namespace TokenHud.Core.Handoff;

public static partial class TranscriptSanitizer
{
    [GeneratedRegex(@"\x1B\[[0-9;?]*[ -/]*[@-~]|\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled)]
    private static partial Regex AnsiEscapeRegex();

    [GeneratedRegex(@"(?:data:[a-zA-Z0-9/+.-]+;base64,)?[A-Za-z0-9+/]{160,}={0,2}", RegexOptions.Compiled)]
    private static partial Regex Base64BlobRegex();

    [GeneratedRegex(@"\r\n|\r", RegexOptions.Compiled)]
    private static partial Regex NewlineRegex();

    [GeneratedRegex(@"\n{3,}", RegexOptions.Compiled)]
    private static partial Regex ExcessiveBlankLinesRegex();

    [GeneratedRegex(@"(?:exit(?:ed)?(?:\s+with)?\s+code|exit_code|returncode)\s*[:=]?\s*(-?\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ExitCodeRegex();

    [GeneratedRegex(@"^\*{3}\s+(?:Update|Add|Delete)\s+File:\s*(.+)$", RegexOptions.Multiline | RegexOptions.Compiled)]
    private static partial Regex PatchFileHeaderRegex();

    public static int EstimateTokens(string? text) =>
        string.IsNullOrEmpty(text) ? 0 : (int)Math.Ceiling(text.Length / 4.0);

    public static string StripAnsiAndNoise(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var cleaned = AnsiEscapeRegex().Replace(text, string.Empty);
        cleaned = Base64BlobRegex().Replace(cleaned, "[binary/base64 omitted]");
        cleaned = NewlineRegex().Replace(cleaned, "\n");
        cleaned = ExcessiveBlankLinesRegex().Replace(cleaned, "\n\n");
        return cleaned.Trim();
    }

    public static string TruncateEnd(string text, int maxChars)
    {
        if (string.IsNullOrEmpty(text) || maxChars <= 0)
        {
            return string.Empty;
        }

        if (text.Length <= maxChars)
        {
            return text;
        }

        if (maxChars == 1)
        {
            return "…";
        }

        return string.Concat(text.AsSpan(0, maxChars - 1).TrimEnd(), "…");
    }

    public static string TruncateMiddleOrTail(string text, int maxChars)
    {
        if (string.IsNullOrEmpty(text) || maxChars <= 0)
        {
            return string.Empty;
        }

        if (text.Length <= maxChars)
        {
            return text;
        }

        if (maxChars < 40)
        {
            return TruncateEnd(text, maxChars);
        }

        var headLen = (maxChars - 7) / 2;
        var tailLen = maxChars - 7 - headLen;
        return string.Concat(
            text.AsSpan(0, headLen).TrimEnd(),
            "\n…\n",
            text.AsSpan(text.Length - tailLen).TrimStart());
    }

    public static (int? ExitCode, string? ErrorExcerpt) ExtractErrorTail(string? output, int maxLines = 4, int maxChars = 320)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return (null, null);
        }

        var cleaned = StripAnsiAndNoise(output);
        int? exitCode = null;
        var exitMatch = ExitCodeRegex().Match(cleaned);
        if (exitMatch.Success && int.TryParse(exitMatch.Groups[1].Value, out var parsedCode))
        {
            exitCode = parsedCode;
        }

        var lines = cleaned.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var errorLines = lines
            .Where(IsErrorLine)
            .TakeLast(maxLines)
            .ToArray();

        if (errorLines.Length == 0 && exitCode is > 0 or < 0)
        {
            errorLines = lines.TakeLast(Math.Min(2, maxLines)).ToArray();
        }

        if (errorLines.Length == 0)
        {
            return (exitCode, null);
        }

        var joined = string.Join(" | ", errorLines);
        return (exitCode, TruncateEnd(joined, maxChars));
    }

    public static (ToolActivityKind Kind, IReadOnlyList<string> TargetPaths, string? CommandSummary, int? ExitCode, string? ErrorExcerpt)
        ClassifyToolActivity(string toolName, string? rawInput, string? rawOutput)
    {
        var kind = ClassifyKind(toolName);
        var paths = ExtractTargetPaths(rawInput);
        var commandSummary = kind == ToolActivityKind.Command ? ExtractCommandSummary(rawInput) : null;
        var (exitCode, errorExcerpt) = ExtractErrorTail(rawOutput);
        return (kind, paths, commandSummary, exitCode, errorExcerpt);
    }

    private static ToolActivityKind ClassifyKind(string toolName)
    {
        var lower = toolName.Trim().ToLowerInvariant();
        if (lower.Contains("patch", StringComparison.Ordinal) ||
            lower.Contains("write", StringComparison.Ordinal) ||
            lower.Contains("edit", StringComparison.Ordinal) ||
            lower.Contains("replace", StringComparison.Ordinal) ||
            lower.Contains("create", StringComparison.Ordinal))
        {
            return ToolActivityKind.Write;
        }

        if (lower.Contains("read", StringComparison.Ordinal) ||
            lower.Contains("view", StringComparison.Ordinal) ||
            lower.Contains("list", StringComparison.Ordinal) ||
            lower.Contains("find", StringComparison.Ordinal) ||
            lower.Contains("grep", StringComparison.Ordinal) ||
            lower.Contains("search", StringComparison.Ordinal))
        {
            return ToolActivityKind.Read;
        }

        if (lower.Contains("shell", StringComparison.Ordinal) ||
            lower.Contains("exec", StringComparison.Ordinal) ||
            lower.Contains("command", StringComparison.Ordinal) ||
            lower.Contains("bash", StringComparison.Ordinal) ||
            lower.Contains("powershell", StringComparison.Ordinal) ||
            lower.Contains("terminal", StringComparison.Ordinal))
        {
            return ToolActivityKind.Command;
        }

        return ToolActivityKind.Other;
    }

    private static IReadOnlyList<string> ExtractTargetPaths(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return [];
        }

        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddPath(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var trimmed = candidate.Trim().Trim('"', '\'');
            if (trimmed.Length is > 0 and <= 260 && seen.Add(trimmed))
            {
                paths.Add(trimmed);
            }
        }

        foreach (Match match in PatchFileHeaderRegex().Matches(rawInput))
        {
            AddPath(match.Groups[1].Value);
        }

        var trimmedInput = rawInput.TrimStart();
        if (trimmedInput.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmedInput);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var propName in new[] { "path", "file_path", "filePath", "TargetFile", "AbsolutePath", "file" })
                    {
                        if (doc.RootElement.TryGetProperty(propName, out var value) && value.ValueKind == JsonValueKind.String)
                        {
                            AddPath(value.GetString());
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore non-JSON tool input.
            }
        }

        return paths;
    }

    private static string? ExtractCommandSummary(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return null;
        }

        var trimmed = rawInput.Trim();
        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var propName in new[] { "cmd", "command", "CommandLine", "script" })
                    {
                        if (doc.RootElement.TryGetProperty(propName, out var value) && value.ValueKind == JsonValueKind.String)
                        {
                            var cmd = StripAnsiAndNoise(value.GetString());
                            return string.IsNullOrEmpty(cmd) ? null : TruncateEnd(cmd.Replace('\n', ' '), 120);
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Fall back to raw text truncation.
            }
        }

        var cleaned = StripAnsiAndNoise(trimmed).Replace('\n', ' ');
        return string.IsNullOrEmpty(cleaned) ? null : TruncateEnd(cleaned, 120);
    }

    private static bool IsErrorLine(string line)
    {
        if (line.Contains("0 error(s)", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("0 failed", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return line.Contains("error:", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("exception", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("FAIL", StringComparison.Ordinal) ||
               line.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("fatal:", StringComparison.OrdinalIgnoreCase) ||
               line.Contains("CS", StringComparison.Ordinal) && Regex.IsMatch(line, @"\bCS\d{4}\b");
    }
}
