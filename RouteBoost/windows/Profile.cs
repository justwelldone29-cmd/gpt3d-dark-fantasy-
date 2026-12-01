using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;

internal static class Profile
{
    internal static IPAddress GameAddress(string input)
    {
        string value = input.Trim();
        IPAddress ip;
        if (!IPAddress.TryParse(value, out ip) || value.Contains("%") ||
            (ip.AddressFamily == AddressFamily.InterNetwork && value != ip.ToString()) ||
            ip.IsIPv4MappedToIPv6 || ip.IsIPv6LinkLocal || ip.IsIPv6Multicast ||
            IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) ||
            ip.Equals(IPAddress.Broadcast) ||
            (ip.AddressFamily == AddressFamily.InterNetwork && (ip.GetAddressBytes()[0] & 240) == 224))
            throw new FormatException("Введите IPv4 или IPv6 удалённого игрового сервера.");
        return ip;
    }

    internal static string ForGame(string source, IPAddress ip)
    {
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> current = null;
        foreach (string line in source.Split('\n'))
        {
            string content = line.Split('#')[0].Trim();
            if (content.Length == 0) continue;
            if (content.StartsWith("[") && content.EndsWith("]"))
            {
                string section = content.Substring(1, content.Length - 2).ToLowerInvariant();
                if ((section != "interface" && section != "peer") || sections.ContainsKey(section))
                    throw new FormatException("Нужен профиль с одной секцией [Interface] и одной [Peer].");
                current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                sections.Add(section, current);
                continue;
            }

            int equals = content.IndexOf('=');
            if (current == null || equals <= 0)
                throw new FormatException("Проверьте синтаксис исходного профиля.");
            string key = content.Substring(0, equals).Trim();
            if (current.ContainsKey(key))
                throw new FormatException("В исходном профиле повторяется поле.");
            current.Add(key, content.Substring(equals + 1).Trim());
        }

        Dictionary<string, string> local;
        Dictionary<string, string> peer;
        if (!sections.TryGetValue("interface", out local) || !sections.TryGetValue("peer", out peer))
            throw new FormatException("Нужны секции [Interface] и [Peer].");

        string addresses = Require(local, "Address");
        string allowed = Require(peer, "AllowedIPs");
        var tunnelIps = addresses.Split(',').Select(ParseNetwork).ToArray()
            .Select(network => network.Item1).Where(address => address.AddressFamily == ip.AddressFamily)
            .Select(address => address + "/" + (address.GetAddressBytes().Length * 8)).ToArray();
        if (tunnelIps.Length == 0)
            throw new FormatException("В профиле нет адреса нужной версии IP.");
        if (!allowed.Split(',').Select(ParseNetwork).ToArray().Any(network => Contains(network, ip)))
            throw new FormatException("Исходный профиль не разрешает маршрут до этого IP.");

        Require(local, "PrivateKey");
        Require(peer, "PublicKey");
        Require(peer, "Endpoint");
        var output = new StringBuilder("[Interface]\r\n");
        Append(output, local, "PrivateKey", "MTU");
        output.AppendFormat("Address = {0}\r\n", string.Join(", ", tunnelIps));
        output.Append("\r\n[Peer]\r\n");
        Append(output, peer, "PublicKey", "PresharedKey", "Endpoint", "PersistentKeepalive");
        output.AppendFormat("AllowedIPs = {0}/{1}\r\n", ip, ip.GetAddressBytes().Length * 8);
        return output.ToString();
    }

    private static string Require(Dictionary<string, string> section, string key)
    {
        string value;
        if (!section.TryGetValue(key, out value) || value.Length == 0)
            throw new FormatException("В профиле отсутствует поле " + key + ".");
        return value;
    }

    private static Tuple<IPAddress, int> ParseNetwork(string input)
    {
        string[] fields = input.Trim().Split('/');
        IPAddress address;
        if (fields.Length > 2 || !IPAddress.TryParse(fields[0].Trim(), out address))
            throw new FormatException("Проверьте адреса в полях Address и AllowedIPs.");

        int bits = address.GetAddressBytes().Length * 8;
        int prefix = bits;
        if (fields.Length == 2 &&
            (!int.TryParse(fields[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out prefix) || prefix > bits))
            throw new FormatException("Проверьте длину префикса в полях Address и AllowedIPs.");
        return Tuple.Create(address, prefix);
    }

    private static bool Contains(Tuple<IPAddress, int> network, IPAddress ip)
    {
        if (network.Item1.AddressFamily != ip.AddressFamily) return false;
        byte[] source = network.Item1.GetAddressBytes();
        byte[] target = ip.GetAddressBytes();
        int remaining = network.Item2;
        for (int i = 0; remaining > 0; i++, remaining -= 8)
        {
            int mask = 255 << Math.Max(0, 8 - remaining);
            if (((source[i] ^ target[i]) & mask) != 0) return false;
        }
        return true;
    }

    private static void Append(StringBuilder output, Dictionary<string, string> section, params string[] keys)
    {
        foreach (string key in keys)
        {
            string value;
            if (section.TryGetValue(key, out value) && value.Length > 0)
                output.AppendFormat("{0} = {1}\r\n", key, value);
        }
    }
}
