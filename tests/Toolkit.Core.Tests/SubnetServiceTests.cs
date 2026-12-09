using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class SubnetServiceTests
{
    [Fact]
    public void Cidr_24_has_the_spec_fields()
    {
        var result = SubnetService.CalculateCidr("192.168.1.10/24");

        Assert.True(result.Ok);
        var info = result.Value!;
        Assert.Equal("192.168.1.10", info.Address);
        Assert.Equal(24, info.PrefixLength);
        Assert.Equal("255.255.255.0", info.SubnetMask);
        Assert.Equal("0.0.0.255", info.WildcardMask);
        Assert.Equal("192.168.1.0", info.NetworkAddress);
        Assert.Equal("192.168.1.255", info.BroadcastAddress);
        Assert.Equal("192.168.1.1", info.FirstHost);
        Assert.Equal("192.168.1.254", info.LastHost);
        Assert.Equal(254, info.UsableHostCount);
        Assert.Equal("11000000.10101000.00000001.00001010", info.AddressBinary);
        Assert.Equal("11111111.11111111.11111111.00000000", info.MaskBinary);
    }

    [Fact]
    public void Mask_input_matches_cidr_24()
    {
        var cidr = SubnetService.CalculateCidr("192.168.1.10/24").Value!;
        var mask = SubnetService.CalculateMask("192.168.1.10", "255.255.255.0").Value!;

        Assert.Equal(cidr, mask);
    }

    [Fact]
    public void Prefix_31_and_32_follow_the_host_rules()
    {
        var slash31 = SubnetService.CalculateCidr("192.168.1.10/31").Value!;
        Assert.Equal(2, slash31.UsableHostCount);
        Assert.Equal("192.168.1.10", slash31.FirstHost);
        Assert.Equal("192.168.1.11", slash31.LastHost);

        var slash32 = SubnetService.CalculateCidr("192.168.1.10/32").Value!;
        Assert.Equal(1, slash32.UsableHostCount);
        Assert.Equal("192.168.1.10", slash32.NetworkAddress);
        Assert.Equal("192.168.1.10", slash32.BroadcastAddress);
        Assert.Equal("192.168.1.10", slash32.FirstHost);
        Assert.Equal("192.168.1.10", slash32.LastHost);
    }

    [Fact]
    public void Split_10_8_into_10_returns_four_networks()
    {
        var network = SubnetService.CalculateCidr("10.0.0.0/8").Value!;
        var split = SubnetService.Split(network, 10);

        Assert.True(split.Ok);
        Assert.Equal(
            new[] { "10.0.0.0", "10.64.0.0", "10.128.0.0", "10.192.0.0" },
            split.Value!.Select(item => item.NetworkAddress).ToArray());
        Assert.All(split.Value!, item => Assert.Equal(10, item.PrefixLength));
    }

    [Theory]
    [InlineData("255.255.255.1")]
    public void Non_contiguous_mask_fails(string mask)
    {
        var result = SubnetService.CalculateMask("192.168.1.10", mask);

        Assert.Equal("Mask must be a contiguous IPv4 mask.", result.Error);
    }

    [Fact]
    public void Prefix_33_fails()
    {
        Assert.Equal("Prefix must be from 0 to 32.", SubnetService.CalculateCidr("192.168.1.10/33").Error);
    }

    [Fact]
    public void Split_to_same_or_wider_prefix_fails()
    {
        var network = SubnetService.CalculateCidr("192.168.1.0/24").Value!;

        Assert.Equal("Choose a prefix more specific than /24.", SubnetService.Split(network, 24).Error);
        Assert.Equal("Choose a prefix more specific than /24.", SubnetService.Split(network, 16).Error);
    }

    [Fact]
    public void Empty_cidr_asks_for_input()
    {
        Assert.Equal("Enter an IPv4 address and prefix or mask.", SubnetService.CalculateCidr("  ").Error);
    }
}
