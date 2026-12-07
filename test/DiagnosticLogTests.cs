using System.IO;
using NetworkProfileManager.Helpers;

namespace NetworkProfileManager.Tests;

// AUD-02 / ADR-086: the local diagnostic log is bounded and never keeps secrets.
// DiagnosticLog is process-wide, so these tests share one collection and reset it.
[Collection(nameof(DiagnosticLogTests))]
public sealed class DiagnosticLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "AVNT_DiagLog_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        DiagnosticLog.Initialize(null);
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string ReadAll() => string.Join("\n", Directory.GetFiles(_dir, "app*.log").Select(File.ReadAllText));

    [Fact]
    public void SecretsFromProjectAndUrlFixturesNeverReachTheLog()
    {
        DiagnosticLog.Initialize(_dir);
        const string payload = "{\"Name\":\"Rack A\",\"Password\":\"S3cr3t-Fixture!\",\"devicePassword\": \"Dev1ce-Fixture\","
            + "\"Url\":\"https://admin:P4ss-Fixture@10.0.0.5/login?token=Tok3n-Fixture&x=1#frag-Fixture\"}";
        DiagnosticLog.Exception("Test.Fault", new InvalidOperationException("Bad project " + payload,
            new IOException("api_key=K3y-Fixture; session: Sess-Fixture refresh_token=Ref-Fixture")));
        DiagnosticLog.Write("Test.Event", "password=Plain-Fixture secret: Sec-Fixture authorization=\"Bearer Auth-Fixture\"");

        var log = ReadAll();
        foreach (var secret in new[] { "S3cr3t-Fixture", "Dev1ce-Fixture", "admin", "P4ss-Fixture", "Tok3n-Fixture", "frag-Fixture",
                     "K3y-Fixture", "Sess-Fixture", "Ref-Fixture", "Plain-Fixture", "Sec-Fixture", "Auth-Fixture" })
            Assert.DoesNotContain(secret, log);
        Assert.Contains("https://10.0.0.5/login?[redacted]", log);
        Assert.Contains("\"Name\":\"Rack A\"", log); // ordinary fields stay readable
        Assert.Contains("Test.Fault System.InvalidOperationException", log);
        Assert.Contains("---> System.IO.IOException", log);
    }

    [Fact]
    public void ExitCodesAndStagesStayReadable()
    {
        Assert.Equal("Apply.Outcome state=Failed stage=Address exitCode=1", DiagnosticLog.Redact("Apply.Outcome state=Failed stage=Address exitCode=1"));
    }

    [Fact]
    public void LogStaysBoundedAcrossRotation()
    {
        DiagnosticLog.Initialize(_dir);
        var detail = new string('x', 1000);
        for (int i = 0; i < 2000; i++) DiagnosticLog.Write("Test.Fill", detail); // ~2 MB requested

        var files = Directory.GetFiles(_dir, "app*.log");
        Assert.True(files.Length <= DiagnosticLog.MaxFiles, $"{files.Length} files");
        Assert.All(files, f => Assert.True(new FileInfo(f).Length <= DiagnosticLog.MaxFileBytes + 8 * 1024, f));
        Assert.Contains(Path.Combine(_dir, "app.log"), files);
    }

    [Fact]
    public void LinesBeforeTheDataFolderIsKnownAreKept()
    {
        DiagnosticLog.Initialize(null);
        DiagnosticLog.Write("Test.Early", "marker=" + _dir.GetHashCode());
        DiagnosticLog.Initialize(_dir);
        Assert.Contains("Test.Early marker=" + _dir.GetHashCode(), ReadAll());
    }

    [Fact]
    public void StackTracesKeepFileNamesButNotLocalPaths()
    {
        Exception caught;
        try { throw new InvalidOperationException("boom"); }
        catch (Exception e) { caught = e; }
        var text = DiagnosticLog.Describe(caught);
        Assert.Contains(nameof(StackTracesKeepFileNamesButNotLocalPaths), text);
        Assert.DoesNotContain(Path.GetDirectoryName(typeof(DiagnosticLogTests).Assembly.Location)!, text);
        if (text.Contains(":line")) Assert.Contains("in DiagnosticLogTests.cs:line", text);
    }

    [Fact]
    public void AnUnusableFolderNeverThrows()
    {
        Directory.CreateDirectory(_dir);
        var blocker = Path.Combine(_dir, "not-a-folder");
        File.WriteAllText(blocker, "");
        DiagnosticLog.Initialize(blocker);
        DiagnosticLog.Write("Test.Ignored");
        DiagnosticLog.Exception("Test.Ignored", new InvalidOperationException());
    }
}
