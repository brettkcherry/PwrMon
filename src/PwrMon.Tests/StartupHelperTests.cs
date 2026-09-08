using PwrMon.Services;

namespace PwrMon.Tests;

/// <summary>
/// Covers the ACL predicate that decides whether elevated autostart is safe to offer.
/// If this check is wrong in the permissive direction, PwrMon would hand a logon-time
/// admin launch to a binary any user-level process can replace — so it's worth pinning
/// against real locations rather than trusting the rights math by inspection.
/// </summary>
public class StartupHelperTests
{
    [Fact]
    public void ProgramFiles_IsNotReplaceableByNonAdmins()
    {
        // The location an installed build lands in — the whole reason elevated autostart
        // is offered at all. If this ever returns true the feature silently disappears.
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Assert.False(StartupHelper.IsReplaceableByNonAdmins(programFiles));
    }

    [Fact]
    public void LocalAppData_IsReplaceableByNonAdmins()
    {
        // Where a portable exe typically ends up, and writable by the user by definition.
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.True(StartupHelper.IsReplaceableByNonAdmins(localAppData));
    }

    [Fact]
    public void TempDirectory_IsReplaceableByNonAdmins()
    {
        Assert.True(StartupHelper.IsReplaceableByNonAdmins(Path.GetTempPath()));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void MissingPath_FailsClosed(string? path)
    {
        // No path means no proof of protection; the safe answer is "assume writable".
        Assert.True(StartupHelper.IsReplaceableByNonAdmins(path!));
    }

    [Fact]
    public void UnreadablePath_FailsClosed()
    {
        Assert.True(StartupHelper.IsReplaceableByNonAdmins(@"Z:\no\such\volume\PwrMon.exe"));
    }

    // ── task-definition parsing ─────────────────────────────────────────────────────
    // `schtasks /Query` exits 0 for a task that exists but is switched off, so presence alone
    // read as "autostart on": a task disabled in Task Scheduler left the Settings checkbox
    // re-ticking itself with no way to clear it (observed 2026-09-08). The enabled flag has to
    // come out of the definition, and out of /XML rather than the listing — the Status column
    // is localised, these element names are not.

    private const string EnabledTask = """
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2"><Settings><Enabled>true</Enabled></Settings></Task>
        """;

    private const string DisabledTask = """
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2"><Settings><Enabled>false</Enabled></Settings></Task>
        """;

    [Fact]
    public void EnabledTaskXml_IsNotDisabled() => Assert.False(StartupHelper.TaskXmlSaysDisabled(EnabledTask));

    [Fact]
    public void DisabledTaskXml_IsDisabled() => Assert.True(StartupHelper.TaskXmlSaysDisabled(DisabledTask));

    [Fact]
    public void TaskXml_WithoutAnEnabledElement_CountsAsEnabled()
    {
        // absent means enabled in the Task Scheduler schema, so failing closed here would
        // hide a real autostart entry rather than surface it
        Assert.False(StartupHelper.TaskXmlSaysDisabled("<Task><Settings/></Task>"));
    }
}
