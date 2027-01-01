using System.Security.AccessControl;
using System.Text;

namespace UnattendLocal.Core;

// A failed write must not truncate an existing configuration. Stage in the
// destination directory so the final rename stays on the same filesystem.
public static class AtomicFile
{
    public static void WriteAllText(string destination, string text, Encoding encoding, bool overwrite = true)
        => WriteAllBytes(destination, [.. encoding.GetPreamble(), .. encoding.GetBytes(text)], overwrite);

    public static void WriteAllBytes(string destination, byte[] bytes, bool overwrite = true)
        => Write(destination, stream => stream.Write(bytes), overwrite);

    private static bool IsFatDrive(string full)
    {
        // Installation media may be FAT32/exFAT. Do not probe the drive of
        // UNC paths or infer lack of ACL support from a permissions error.
        string? root = Path.GetPathRoot(full);
        return root is { Length: 3 } && root[1] == ':' &&
            new DriveInfo(root).DriveFormat is "FAT" or "FAT32" or "exFAT";
    }

    private static FileStream CreateStage(string temporary, string full, bool replacing, bool preserveAcl)
    {
        if (!OperatingSystem.IsWindows())
        {
            var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            if (replacing) mode &= File.GetUnixFileMode(full);
            return new FileStream(temporary, new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, UnixCreateMode = mode
            });
        }
        if (!preserveAcl)
            return new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);

        // A protected file may sit in a shared directory. Apply its DACL at
        // creation, before any XML, script or JSON content is written.
        var acl = new FileInfo(full).GetAccessControl(AccessControlSections.Access);
        return new FileInfo(temporary).Create(FileMode.CreateNew, FileSystemRights.Write | FileSystemRights.Synchronize, FileShare.None,
            4096, FileOptions.None, acl);
    }

    internal static void Write(string destination, Action<FileStream> write, bool overwrite = true)
    {
        string full = Path.GetFullPath(destination);
        string temporary = Path.Combine(Path.GetDirectoryName(full)!, ".unattend-save-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool replacing = overwrite && File.Exists(full);
        if (replacing && (File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0)
            throw new IOException(UnattendLocal.Localization.UiText.Source("dialog.saveCollision"));
        bool preserveAcl = replacing && OperatingSystem.IsWindows() && !IsFatDrive(full);
        bool staged = false;
        try
        {
            using (var output = CreateStage(temporary, full, replacing, preserveAcl))
            {
                staged = true;
                write(output);
                output.Flush(flushToDisk: true);
            }
            // If another writer created the file while we were staging, do
            // not overwrite it. Never retry a failed ACL merge as a rename.
            if (preserveAcl)
                File.Replace(temporary, full, null, ignoreMetadataErrors: false);
            else
                File.Move(temporary, full, replacing);
            staged = false;
        }
        catch (IOException error) when (!replacing && File.Exists(full))
        {
            throw new ArgumentException(UnattendLocal.Localization.UiText.Source("dialog.saveCollision"), error);
        }
        finally
        {
            if (staged)
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
