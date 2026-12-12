using System.Net;
using System.Net.Sockets;

namespace Monitor.Contracts;

public static class AddressPolicy
{
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address)
            || address.Equals(IPAddress.Any)
            || address.Equals(IPAddress.IPv6Any)
            || address.Equals(IPAddress.Broadcast))
            return false;

        var bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? IsPublicV6(bytes)
            : IsPublicV4(bytes);
    }

    private static bool IsPublicV4(byte[] b) =>
        !(b[0] == 0
          || b[0] == 10
          || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
          || (b[0] == 169 && b[1] == 254)
          || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
          || (b[0] == 192 && b[1] == 168)
          || (b[0] == 192 && b[1] == 0 && b[2] == 0)
          || b[0] >= 224);

    private static bool IsPublicV6(byte[] b) =>
        !((b[0] & 0xFE) == 0xFC
          || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80)
          || (b[0] == 0xFE && (b[1] & 0xC0) == 0xC0)
          || b[0] == 0xFF);
}
