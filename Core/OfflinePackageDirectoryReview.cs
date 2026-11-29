using System.Globalization;
using System.Security.Cryptography;
using UnattendLocal.Localization;

namespace UnattendLocal.Core;

public sealed class OfflinePackageDirectoryReview
{
    private const int MaxEntries = 2000;
    private const int MaxUnlistedRows = 32;

    internal enum Status { Readable, HashVerified, Missing, Empty, Unreadable, HashMismatch, Ambiguous }

    internal sealed record PackageResult(string Name, Status Status);

    internal IReadOnlyList<PackageResult> Packages { get; }
    internal IReadOnlyList<string> Unlisted { get; }
    private readonly int unlistedCount;

    private OfflinePackageDirectoryReview(List<PackageResult> packages, List<string> unlisted, int unlistedCount)
    {
        Packages = packages;
        Unlisted = unlisted;
        this.unlistedCount = unlistedCount;
    }

    public bool Passed => unlistedCount == 0 && Packages.All(p => p.Status is Status.Readable or Status.HashVerified);

    public static OfflinePackageDirectoryReview Read(string directory, string packageList, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var packages = PeOfflinePackageSettings.ReadPackages(packageList);
        var root = new DirectoryInfo(directory);
        var attributes = File.GetAttributes(root.FullName);
        if (!attributes.HasFlag(FileAttributes.Directory) || attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new ArgumentException(UiText.Source("v158.packageReview.invalidFolder"));

        var expected = new HashSet<string>(packages.Select(package => package.Name), StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var unlisted = new List<string>();
        int visited = 0, unlistedCount = 0;
        foreach (string path in Directory.EnumerateFiles(root.FullName, "*", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++visited > MaxEntries)
                throw new ArgumentException(UiText.Source("v158.packageReview.tooMany"));
            string extension = Path.GetExtension(path);
            if (!extension.Equals(".msu", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".cab", StringComparison.OrdinalIgnoreCase)) continue;

            string name = Path.GetFileName(path);
            if (!expected.Contains(name))
            {
                unlistedCount++;
                if (unlisted.Count < MaxUnlistedRows) unlisted.Add(name);
            }
            else if (!found.TryAdd(name, path))
            {
                // A case-sensitive source can contain two names WinPE may treat as one.
                found[name] = null;
            }
        }

        var buffer = new byte[128 * 1024];
        var results = new List<PackageResult>(packages.Length);
        foreach (var package in packages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Status result = found.TryGetValue(package.Name, out string? path)
                ? path == null ? Status.Ambiguous : CheckFile(path, package.Hash, buffer, cancellationToken)
                : Status.Missing;
            results.Add(new(package.Name, result));
        }
        unlisted.Sort(StringComparer.OrdinalIgnoreCase);
        return new(results, unlisted, unlistedCount);
    }

    private static Status CheckFile(string path, string expected, byte[] buffer, CancellationToken cancellationToken)
    {
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return Status.Unreadable;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, FileOptions.SequentialScan);
            using var hash = expected.Length > 0 ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
            long total = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int read = file.Read(buffer);
                if (read == 0) break;
                total += read;
                hash?.AppendData(buffer, 0, read);
            }
            if (total == 0) return Status.Empty;
            if (hash is null) return Status.Readable;
            string actual = Convert.ToHexString(hash.GetHashAndReset());
            return actual.Equals(expected, StringComparison.OrdinalIgnoreCase) ? Status.HashVerified : Status.HashMismatch;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Status.Unreadable;
        }
    }

    public string Describe()
    {
        var lines = new List<string>
        {
            UiText.Source(Passed ? "v158.packageReview.pass" : "v158.packageReview.issues")
        };
        foreach (var result in Packages)
        {
            string key = result.Status switch
            {
                Status.Readable => "v158.packageReview.readable",
                Status.HashVerified => "v158.packageReview.hashVerified",
                Status.Missing => "v158.packageReview.missing",
                Status.Empty => "v158.packageReview.empty",
                Status.Unreadable => "v158.packageReview.unreadable",
                Status.HashMismatch => "v158.packageReview.hashMismatch",
                Status.Ambiguous => "v158.packageReview.ambiguous",
                _ => throw new InvalidOperationException()
            };
            lines.Add(UiText.Format(key, result.Name));
        }
        foreach (string file in Unlisted)
        {
            string name = new(file.Select(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format ? '�' : c).ToArray());
            lines.Add(UiText.Format("v158.packageReview.unlisted", name));
        }
        if (unlistedCount > Unlisted.Count)
            lines.Add(UiText.Format("v158.packageReview.more", (unlistedCount - Unlisted.Count).ToString(CultureInfo.InvariantCulture)));
        return UiText.Join("\n", lines, false);
    }
}
