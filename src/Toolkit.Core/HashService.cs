using System.Security.Cryptography;
using System.Text;

namespace Toolkit.Core;

public static class HashService
{
    private static readonly (string Name, HashAlgorithmName Algorithm)[] Algorithms =
    [
        ("MD5", HashAlgorithmName.MD5),
        ("SHA-1", HashAlgorithmName.SHA1),
        ("SHA-256", HashAlgorithmName.SHA256),
        ("SHA-384", HashAlgorithmName.SHA384),
        ("SHA-512", HashAlgorithmName.SHA512)
    ];

    public static CoreResult<IReadOnlyDictionary<string, string>> HashText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail("Enter text to hash.");

        return CoreResult<IReadOnlyDictionary<string, string>>.Success(
            Digest(new MemoryStream(Encoding.UTF8.GetBytes(text))));
    }

    public static CoreResult<IReadOnlyDictionary<string, string>> HashFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail("Choose a file to hash.");

        FileStream? stream = null;
        var hashers = Algorithms
            .Select(item => (item.Name, Hash: IncrementalHash.CreateHash(item.Algorithm)))
            .ToArray();
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buffer = new byte[81920];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                foreach (var hasher in hashers)
                    hasher.Hash.AppendData(buffer.AsSpan(0, read));
            }

            var digests = hashers.ToDictionary(
                hasher => hasher.Name,
                hasher => Convert.ToHexString(hasher.Hash.GetHashAndReset()).ToLowerInvariant());
            return CoreResult<IReadOnlyDictionary<string, string>>.Success(digests);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail($"Could not read {path}: {ex.Message}");
        }
        finally
        {
            stream?.Dispose();
            foreach (var hasher in hashers)
                hasher.Hash.Dispose();
        }
    }

    private static Dictionary<string, string> Digest(Stream stream)
    {
        var hashers = Algorithms
            .Select(item => (item.Name, Hash: IncrementalHash.CreateHash(item.Algorithm)))
            .ToArray();
        try
        {
            var buffer = new byte[81920];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                foreach (var hasher in hashers)
                    hasher.Hash.AppendData(buffer.AsSpan(0, read));
            }

            return hashers.ToDictionary(
                hasher => hasher.Name,
                hasher => Convert.ToHexString(hasher.Hash.GetHashAndReset()).ToLowerInvariant());
        }
        finally
        {
            foreach (var hasher in hashers)
                hasher.Hash.Dispose();
        }
    }
}
