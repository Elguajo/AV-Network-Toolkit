using System.IO;
using System.Reflection;

namespace NetworkProfileManager.Tests;

// AUD-13: the repository root comes from MSBuild (AssemblyMetadata in the test project),
// so tests that read source, examples or strings also pass when the build output lives
// outside the repository (dotnet test --artifacts-path).
internal static class TestPaths
{
    internal static readonly string RepositoryRoot = Find();

    private static string Find()
    {
        var root = typeof(TestPaths).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "RepositoryRoot")?.Value;
        if (!string.IsNullOrEmpty(root) && File.Exists(Path.Combine(root, "AVNetworkToolkit.sln")))
            return Path.GetFullPath(root);
        throw new DirectoryNotFoundException($"Repository root not found (RepositoryRoot metadata: '{root}').");
    }

    internal static string Combine(params string[] parts) => Path.Combine([RepositoryRoot, .. parts]);
}
