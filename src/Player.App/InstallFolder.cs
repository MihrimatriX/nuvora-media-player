using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

// These P/Invokes only target Windows' own DLLs; do not look for them next to the exe or in the current directory.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Player.App;

/// <summary>Permissions of the Velopack install folder. The default, C:\Apps\NuvoraPlayer, inherits "Authenticated
/// Users: Modify" from the drive root: any other account on the PC could replace NuvoraPlayer.exe or its DLLs, and
/// read the watch history in data\. A per-user install belongs to one user, like a folder under %LocalAppData%.</summary>
public static class InstallFolder
{
    static readonly WellKnownSidType[] SharedGroups =
        [WellKnownSidType.WorldSid, WellKnownSidType.AuthenticatedUserSid, WellKnownSidType.InteractiveSid, WellKnownSidType.BuiltinUsersSid];

    const FileSystemRights WriteRights = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete
        | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    /// <summary>Install root of the running exe (the parent of Velopack's current\), or null for portable and dev runs.</summary>
    public static string? Root
    {
        get
        {
            var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))?.FullName;
            return parent is not null && File.Exists(Path.Combine(parent, "Update.exe")) ? parent : null;
        }
    }

    /// <summary>Called from the install and update hooks. Never throws: a FAT drive or a folder owned by an
    /// administrator keeps its permissions, and the install goes on.</summary>
    [SupportedOSPlatform("windows")]
    public static void Protect()
    {
        if (Root is not { } root) return;
        try
        {
            if (IsSharedWritable(root)) RestrictToCurrentUser(root);
        }
        catch (SystemException e)
        {
            AppLog.Warn($"install folder permissions unchanged: {e.Message}");
        }
    }

    /// <summary>True when a group that covers other accounts may change files in <paramref name="dir"/>.</summary>
    [SupportedOSPlatform("windows")]
    public static bool IsSharedWritable(string dir)
    {
        var rules = new DirectoryInfo(dir).GetAccessControl(AccessControlSections.Access)
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
        return rules.Cast<FileSystemAccessRule>().Any(r =>
            r.AccessControlType == AccessControlType.Allow
            && (r.FileSystemRights & WriteRights) != 0
            && SharedGroups.Any(((SecurityIdentifier)r.IdentityReference).IsWellKnown));
    }

    /// <summary>Stops inheriting and grants full control to the current user, SYSTEM and Administrators only.
    /// Windows passes the new permissions on to everything already in the folder.</summary>
    [SupportedOSPlatform("windows")]
    public static void RestrictToCurrentUser(string dir)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[]
        {
            identity.User!,
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
        })
        {
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }
        new DirectoryInfo(dir).SetAccessControl(security);
    }
}
