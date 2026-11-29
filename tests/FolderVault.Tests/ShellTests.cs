using FolderVault.Shell;
using Xunit;

namespace FolderVault.Tests;

public class ShellTests
{
    [Theory]
    [InlineData(new[] { "-Embedding" }, true)]
    [InlineData(new[] { "/Embedding" }, true)]
    [InlineData(new[] { "-embedding", "-Embedding" }, true)]
    [InlineData(new[] { "encrypt", @"C:\Embedding" }, false)]
    [InlineData(new string[0], false)]
    public void Recognises_COM_activation(string[] args, bool expected) =>
        Assert.Equal(expected, ExplorerCommandServer.IsEmbeddingRequest(args));

    [Fact]
    public void Command_clsid_matches_the_manifest()
    {
        string manifest = File.ReadAllText(FindRepoFile("packaging", "msix", "Package.appxmanifest"));
        string clsid = EncryptCommand.Clsid.ToString().ToUpperInvariant();
        Assert.Contains($"<com:Class Id=\"{clsid}\"", manifest);
        Assert.Contains($"Clsid=\"{clsid}\"", manifest);
    }

    private static string FindRepoFile(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine([dir.FullName, .. parts]);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException(Path.Combine(parts));
    }
}
