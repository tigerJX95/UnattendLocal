using System.Text.RegularExpressions;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public static class SetupFailureLogs
{
    public static string BuildCommand(string answerFile, string logDirectory)
    {
        if (!ValidPath(answerFile, requireFileName: true) || !answerFile.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(UiText.Source("setupCopyLogs.answerError"));

        string destination = logDirectory.TrimEnd('\\');
        if (!ValidPath(destination) || destination.StartsWith("X:", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(UiText.Source("setupCopyLogs.destinationError"));

        return $".\\setup.exe /Unattend:\"{answerFile}\" /CopyLogs \"{destination}\"";
    }

    private static bool ValidPath(string path, bool requireFileName = false)
    {
        // The command is copied to CMD. Quoting cannot suppress % or ! expansion.
        if (path.Length is < 4 or > 259 || path != path.Trim() ||
            path.Any(c => char.IsControl(c) || "\"<>|?*%!^/".Contains(c)))
            return false;

        bool unc = path.StartsWith(@"\\", StringComparison.Ordinal);
        if (!unc && !Regex.IsMatch(path, @"\A[A-Za-z]:\\", RegexOptions.CultureInvariant)) return false;

        var segments = path[(unc ? 2 : 3)..].Split('\\');
        return (!unc || segments.Length >= (requireFileName ? 3 : 2)) && segments.All(segment =>
            segment.Length > 0 && !segment.EndsWith(' ') && !segment.EndsWith('.') && !segment.Contains(':') &&
            !Regex.IsMatch(segment.Split('.')[0], @"\A(?:CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }
}
