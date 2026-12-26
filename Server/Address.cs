using System.Net;

namespace Game.Server;

/// <summary>Where a visitor really comes from, although nginx and Cloudflare stand in between.</summary>
static class Address
{
    /// <summary>Cloudflare's own computers, from cloudflare.com/ips. Only what they say about a visitor is believed.</summary>
    static readonly IPNetwork[] cloudflare = Array.ConvertAll(new[]
    {
        "173.245.48.0/20", "103.21.244.0/22", "103.22.200.0/22", "103.31.4.0/22", "141.101.64.0/18", "108.162.192.0/18", "190.93.240.0/20", "188.114.96.0/20", "197.234.240.0/22", "198.41.128.0/17",
        "162.158.0.0/15", "104.16.0.0/13", "104.24.0.0/14", "172.64.0.0/13", "131.0.72.0/22",
        "2400:cb00::/32", "2606:4700::/32", "2803:f800::/32", "2405:b500::/32", "2405:8100::/32", "2a06:98c0::/29", "2c0f:f248::/32"
    }, IPNetwork.Parse);
    /// <summary>This computer and the way into the box: there stands our own nginx.</summary>
    static readonly IPNetwork[] near = Array.ConvertAll(new[] { "127.0.0.0/8", "::1/128", "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16" }, IPNetwork.Parse);

    public static string Of(HttpContext context) =>
        Of(context.Connection.RemoteIpAddress, context.Request.Headers["X-Forwarded-For"].ToString(), context.Request.Headers["CF-Connecting-IP"].ToString());

    /// <param name="forwarded">What nginx says: the last one in the row is its own word, the others anybody can write.</param>
    public static string Of(IPAddress peer, string forwarded, string visitor)
    {
        var from = Plain(peer ?? IPAddress.None);
        if (In(near, from) && IPAddress.TryParse(forwarded.Split(',')[^1].Trim(), out var told)) from = Plain(told);
        if (In(cloudflare, from) && IPAddress.TryParse(visitor, out var real)) from = Plain(real);
        if (from.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return from.ToString();
        // One household has a whole network of these.
        var bytes = from.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }

    static IPAddress Plain(IPAddress a) => a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a;
    static bool In(IPNetwork[] some, IPAddress a) => Array.Exists(some, n => n.Contains(a));
}
