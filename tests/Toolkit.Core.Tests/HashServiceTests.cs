using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class HashServiceTests
{
    [Fact]
    public void HashText_of_abc_matches_known_digests()
    {
        var result = HashService.HashText("abc");

        Assert.True(result.Ok);
        Assert.Equal("900150983cd24fb0d6963f7d28e17f72", result.Value!["MD5"]);
        Assert.Equal("a9993e364706816aba3e25717850c26c9cd0d89d", result.Value["SHA-1"]);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", result.Value["SHA-256"]);
        Assert.Equal("cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed8086072ba1e7cc2358baeca134c825a7", result.Value["SHA-384"]);
        Assert.Equal("ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f", result.Value["SHA-512"]);
    }

    [Fact]
    public void HashText_empty_fails()
    {
        var result = HashService.HashText("");

        Assert.False(result.Ok);
        Assert.Equal("Enter text to hash.", result.Error);
    }

    [Fact]
    public void HashFile_of_abc_bytes_matches_HashText()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, "abc"u8.ToArray());
            var file = HashService.HashFile(path);
            var text = HashService.HashText("abc");

            Assert.True(file.Ok);
            Assert.Equal(text.Value, file.Value);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HashFile_empty_file_has_empty_sha256()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, Array.Empty<byte>());
            var result = HashService.HashFile(path);

            Assert.True(result.Ok);
            Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", result.Value!["SHA-256"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HashFile_missing_path_names_the_file()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var result = HashService.HashFile(missing);

        Assert.False(result.Ok);
        Assert.StartsWith($"Could not read {missing}:", result.Error);
    }

    [Fact]
    public void HashFile_blank_path_asks_for_a_file()
    {
        var result = HashService.HashFile("  ");

        Assert.Equal("Choose a file to hash.", result.Error);
    }
}
