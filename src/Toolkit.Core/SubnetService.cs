using System.Globalization;

namespace Toolkit.Core;

public sealed record SubnetInfo(
    string Address,
    int PrefixLength,
    string SubnetMask,
    string WildcardMask,
    string NetworkAddress,
    string BroadcastAddress,
    string FirstHost,
    string LastHost,
    long UsableHostCount,
    string AddressBinary,
    string MaskBinary);

public sealed record SubnetSummary(
    string NetworkAddress,
    int PrefixLength,
    string FirstHost,
    string LastHost,
    long UsableHostCount);

public static class SubnetService
{
    public static CoreResult<SubnetInfo> CalculateCidr(string cidr)
    {
        if (string.IsNullOrWhiteSpace(cidr))
            return CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");

        var parts = cidr.Trim().Split('/');
        if (parts.Length != 2)
            return CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");
        if (!TryParseAddress(parts[0], out var address))
            return CoreResult<SubnetInfo>.Fail("Enter a valid IPv4 address.");
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix))
            return CoreResult<SubnetInfo>.Fail("Prefix must be from 0 to 32.");
        return Build(address, prefix);
    }

    public static CoreResult<SubnetInfo> CalculateMask(string addressText, string dottedMask)
    {
        if (string.IsNullOrWhiteSpace(addressText) || string.IsNullOrWhiteSpace(dottedMask))
            return CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");
        if (!TryParseAddress(addressText.Trim(), out var address))
            return CoreResult<SubnetInfo>.Fail("Enter a valid IPv4 address.");
        if (!TryParseAddress(dottedMask.Trim(), out var mask) || !IsContiguous(mask))
            return CoreResult<SubnetInfo>.Fail("Mask must be a contiguous IPv4 mask.");

        var prefix = mask == 0 ? 0 : 32 - System.Numerics.BitOperations.TrailingZeroCount(mask);
        return Build(address, prefix);
    }

    public static CoreResult<IReadOnlyList<SubnetSummary>> Split(SubnetInfo network, int targetPrefix)
    {
        if (targetPrefix <= network.PrefixLength || targetPrefix > 32)
            return CoreResult<IReadOnlyList<SubnetSummary>>.Fail(
                $"Choose a prefix more specific than /{network.PrefixLength}.");

        var bits = targetPrefix - network.PrefixLength;
        var count = 1L << bits;
        if (count > 4096)
            return CoreResult<IReadOnlyList<SubnetSummary>>.Fail(
                $"Split would produce {count} networks. Choose a closer prefix.");

        if (!TryParseAddress(network.NetworkAddress, out var start))
            return CoreResult<IReadOnlyList<SubnetSummary>>.Fail("Enter a valid IPv4 address.");

        var step = 1u << (32 - targetPrefix);
        var rows = new List<SubnetSummary>();
        for (long i = 0; i < count; i++)
        {
            var child = Build(start + (uint)i * step, targetPrefix).Value!;
            rows.Add(new SubnetSummary(
                child.NetworkAddress,
                child.PrefixLength,
                child.FirstHost,
                child.LastHost,
                child.UsableHostCount));
        }

        return CoreResult<IReadOnlyList<SubnetSummary>>.Success(rows);
    }

    private static CoreResult<SubnetInfo> Build(uint address, int prefix)
    {
        if (prefix is < 0 or > 32)
            return CoreResult<SubnetInfo>.Fail("Prefix must be from 0 to 32.");

        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        var network = address & mask;
        var broadcast = network | ~mask;
        string first;
        string last;
        long usable;
        if (prefix == 32)
        {
            first = last = Format(address);
            usable = 1;
            network = address;
            broadcast = address;
        }
        else if (prefix == 31)
        {
            first = Format(network);
            last = Format(broadcast);
            usable = 2;
        }
        else
        {
            first = Format(network + 1);
            last = Format(broadcast - 1);
            usable = (1L << (32 - prefix)) - 2;
        }

        var wildcard = ~mask;
        return CoreResult<SubnetInfo>.Success(new SubnetInfo(
            Format(address),
            prefix,
            Format(mask),
            Format(wildcard),
            Format(network),
            Format(broadcast),
            first,
            last,
            usable,
            Binary(address),
            Binary(mask)));
    }

    private static bool TryParseAddress(string text, out uint address)
    {
        address = 0;
        var parts = text.Split('.');
        if (parts.Length != 4)
            return false;
        for (var i = 0; i < 4; i++)
        {
            if (!byte.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var octet))
                return false;
            address = (address << 8) | octet;
        }
        return true;
    }

    private static bool IsContiguous(uint mask)
    {
        var inverted = ~mask;
        return (inverted & (inverted + 1)) == 0;
    }

    private static string Format(uint address) =>
        $"{(address >> 24) & 255}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}";

    private static string Binary(uint address)
    {
        var octets = new string[4];
        for (var i = 0; i < 4; i++)
            octets[i] = Convert.ToString((address >> (24 - 8 * i)) & 255, 2).PadLeft(8, '0');
        return string.Join('.', octets);
    }
}
