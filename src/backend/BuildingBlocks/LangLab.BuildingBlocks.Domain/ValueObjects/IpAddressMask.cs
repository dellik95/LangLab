using System.Net;
using System.Net.Sockets;

namespace LangLab.BuildingBlocks.Domain.ValueObjects;

public static class IpAddressMask
{
    public static string? Mask(string? address)
    {
        if (!IPAddress.TryParse(address?.Trim(), out var ip)) return null;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return "127.0.0.x";

        var bytes = ip.GetAddressBytes();
        return ip.AddressFamily == AddressFamily.InterNetwork
            ? $"{bytes[0]}.{bytes[1]}.{bytes[2]}.x"
            : $"{Convert.ToHexString(bytes, 0, 2)}:{Convert.ToHexString(bytes, 2, 2)}:{Convert.ToHexString(bytes, 4, 2)}::xxxx";
    }
}
