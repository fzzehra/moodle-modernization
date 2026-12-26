using Moodle.Infrastructure.DataMigration.Asg;

namespace Moodle.IntegrationTests;

public sealed class AsgArchivePathTests
{
    // Resolve the existing test base only, before adding any fixture or archive name.
    internal static string PhysicalTemp()
    {
        var path = Path.GetFullPath(Path.GetTempPath());
        var current = Path.GetPathRoot(path)!;
        foreach (var part in path[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = new DirectoryInfo(Path.Combine(current, part));
            current = directory.ResolveLinkTarget(true)?.FullName ?? directory.FullName;
        }
        return current;
    }

    [Fact]
    public void Private_archive_accepts_physical_temp_and_rejects_linked_ancestor()
    {
        var lab = Directory.CreateTempSubdirectory("asg-archive-");
        var root = Path.Combine(PhysicalTemp(), lab.Name);
        try
        {
            var valid = Path.Combine(root, "approved");
            if (OperatingSystem.IsMacOS() && Path.GetTempPath().StartsWith("/var/", StringComparison.Ordinal))
            {
                Assert.StartsWith("/private/var/", root);
                Assert.Throws<AsgMigrationBlocked>(() => AsgMigrationArchive.PrepareRoot(Path.Combine(lab.FullName, "approved")));
            }
            AsgMigrationArchive.PrepareRoot(valid);
            Assert.True(Directory.Exists(valid));
            var alias = Path.Combine(root, "alias");
            if (OperatingSystem.IsWindows())
            {
                using var process = System.Diagnostics.Process.Start("cmd.exe", $"/d /c mklink /J \"{alias}\" \"{valid}\"")!;
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }
            else
            {
                Directory.CreateSymbolicLink(alias, valid);
            }
            try
            {
                var error = Assert.Throws<AsgMigrationBlocked>(() =>
                    AsgMigrationArchive.PrepareRoot(Path.Combine(alias, "nested", "archive")));
                Assert.Equal("D09: archive parent symbolic link rejected", error.Message);
                Assert.False(Directory.Exists(Path.Combine(valid, "nested")));
            }
            finally
            {
                Directory.Delete(alias);
            }
        }
        finally
        {
            lab.Delete(true);
        }
    }
}
