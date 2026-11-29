using System.Security.Cryptography;
using UnattendLocal.Core;
using UnattendLocal.Localization;
using static UnattendLocal.Core.OfflinePackageDirectoryReview;

static class OfflinePackageDirectoryReviewTests
{
    public static int Run()
    {
        int count = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Offline package review: " + name);
            count++;
        }

        string root = Path.Combine(Path.GetTempPath(), $"UnattendLocal-packages-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            byte[] data = new byte[256 * 1024 + 3];
            for (int i = 0; i < data.Length; i++)
                data[i] = (byte)i;
            string hash = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            string main = Path.Combine(root, "KB Two.MSU");
            File.WriteAllBytes(main, data);
            File.WriteAllText(Path.Combine(root, "kb-one.CAB"), "checkpoint");
            File.WriteAllText(Path.Combine(root, "notes.txt"), "ignored");
            Directory.CreateDirectory(Path.Combine(root, "subfolder"));
            File.WriteAllText(Path.Combine(root, "subfolder", "nested.msu"), "ignored");
            string list = $"KB-ONE.cab\r\nKB Two.msu | {hash}";
            var valid = Read(root, list);
            Check(valid.Passed && valid.Packages.Select(p => p.Status).SequenceEqual([Status.Readable, Status.HashVerified]),
                "full stream reads validate ordered case-insensitive matches and a lower-case SHA-256");
            Check(valid.Unlisted.Count == 0 && valid.Packages.Select(p => p.Name).SequenceEqual(["KB-ONE.cab", "KB Two.msu"]),
                "subfolders and other extensions are ignored without reordering the manifest");
            string description = UiText.EnglishText(valid.Describe());
            Check(description.Contains("SHA-256 matches", StringComparison.Ordinal) && !description.Contains(hash, StringComparison.Ordinal),
                "localized report records the check without exposing hash text");

            string extra = Path.Combine(root, "extra.CAB");
            File.WriteAllText(extra, "unlisted");
            File.WriteAllBytes(Path.Combine(root, "empty.cab"), []);
            Directory.CreateDirectory(Path.Combine(root, "missing.msu"));
            data[^1] ^= 1;
            File.WriteAllBytes(main, data);
            var issues = Read(root, $"missing.msu\nempty.cab\nKB Two.msu | {hash}\nKB-ONE.cab");
            Check(!issues.Passed && issues.Packages.Select(p => p.Status).SequenceEqual(
                [Status.Missing, Status.Empty, Status.HashMismatch, Status.Readable]), "reports every bad listed package in order");
            Check(issues.Unlisted.SequenceEqual(["extra.CAB"]), "reports the unrelated update in the directory");
            Check(!Read(root, list).Passed, "extra or changed files cannot pass");

            for (int i = 0; i < 34; i++)
                File.WriteAllText(Path.Combine(root, $"unknown-{i}.cab"), "extra");
            var many = Read(root, list);
            Check(many.Unlisted.Count == 32 && UiText.EnglishText(many.Describe()).Contains("4 more", StringComparison.Ordinal),
                "bounds the unlisted report while accounting for all matching files");

            bool invalid = false;
            try { Read(root, "..\\external.msu"); }
            catch (ConfigurationValidationException error) when (error.Field == nameof(InstallPlan.PeOfflinePackageNames)) { invalid = true; }
            Check(invalid, "shares the PE manifest path and filename rules");

            bool cancelled = false;
            try { Read(root, list, new CancellationToken(true)); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled, "honors cancellation before accessing files");

            if (!OperatingSystem.IsWindows())
            {
                File.CreateSymbolicLink(Path.Combine(root, "linked.cab"), main);
                var linked = Read(root, "linked.cab");
                Check(linked.Packages.Single().Status == Status.Unreadable, "does not read a linked package");
                string caseTest = Directory.CreateDirectory(Path.Combine(root, "case-test")).FullName;
                File.WriteAllText(Path.Combine(caseTest, "KB.cab"), "one");
                File.WriteAllText(Path.Combine(caseTest, "kb.cab"), "two");
                if (Directory.GetFiles(caseTest).Length == 2)
                    Check(Read(caseTest, "KB.cab").Packages.Single().Status == Status.Ambiguous, "detects conflicting case variants");
            }
            Check(File.ReadAllBytes(main).SequenceEqual(data), "verification does not modify update packages");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
        return count;
    }
}
