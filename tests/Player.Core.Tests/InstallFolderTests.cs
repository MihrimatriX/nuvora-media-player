using System.Security.AccessControl;
using System.Security.Principal;
using Player.App;

namespace Player.Core.Tests;

public class InstallFolderTests
{
    [Fact]
    public void RestrictToCurrentUser_RemovesSharedWriteAccess_FromTheFolderAndItsFiles()
    {
        if (!OperatingSystem.IsWindows()) return;
        var dir = Directory.CreateTempSubdirectory("nuvora-acl-");
        try
        {
            // What a folder created under C:\ inherits.
            var security = dir.GetAccessControl();
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
                FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            dir.SetAccessControl(security);
            var current = Directory.CreateDirectory(Path.Combine(dir.FullName, "current")).FullName;
            var exe = Path.Combine(current, "app.exe");
            File.WriteAllText(exe, "old");
            Assert.True(InstallFolder.IsSharedWritable(dir.FullName));
            Assert.True(InstallFolder.IsSharedWritable(current));

            InstallFolder.RestrictToCurrentUser(dir.FullName);

            Assert.False(InstallFolder.IsSharedWritable(dir.FullName));
            Assert.False(InstallFolder.IsSharedWritable(current));
            File.WriteAllText(exe, "new"); // the owner can still update the app
            Assert.Equal("new", File.ReadAllText(exe));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
