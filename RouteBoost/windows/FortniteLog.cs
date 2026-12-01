using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class FortniteLog
{
    private const int ReadLimit = 1024 * 1024;
    private static readonly Regex Browse = new Regex(@"LogNet:\s*(?:(?:Display|Verbose):\s*)?Browse:\s*(?<endpoint>[^/\s?]+)", RegexOptions.IgnoreCase);
    private static readonly Regex Remote = new Regex(@"\bRemoteAddr:\s*(?<endpoint>[^,\s]+)", RegexOptions.IgnoreCase);
    private static readonly Regex Endpoint = new Regex(@"^(?<ip>\d{1,3}(?:\.\d{1,3}){3})(?::(?<port>\d+))?$|^\[(?<ip>[0-9a-f:]+)\](?::(?<port>\d+))?$", RegexOptions.IgnoreCase);
    private long offset;
    private DateTime creation;
    private string partial = "";
    private IPAddress pending;
    internal IPAddress Address { get; private set; }

    internal IPAddress Read(string path)
    {
        if (!File.Exists(path))
        {
            Reset();
            return null;
        }
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            DateTime created = File.GetCreationTimeUtc(path);
            long length = file.Length;
            if (created != creation || length < offset || length - offset > ReadLimit)
            {
                Reset();
                creation = created;
                offset = Math.Max(0, length - ReadLimit);
                if (offset > 0) partial = "\0";
            }
            int size = (int)(length - offset);
            if (size == 0) return Address;

            var bytes = new byte[size];
            file.Position = offset;
            int count = 0;
            while (count < size)
            {
                int read = file.Read(bytes, count, size - count);
                if (read == 0) break;
                count += read;
            }
            offset += count;
            string[] lines = (partial + Encoding.UTF8.GetString(bytes, 0, count)).Split('\n');
            for (int i = 0; i + 1 < lines.Length; i++)
            {
                if (!lines[i].StartsWith("\0", StringComparison.Ordinal))
                    Accept(lines[i]);
            }
            partial = lines[lines.Length - 1];
            if (partial.Length > 65536) partial = "\0";
        }

        return Address;
    }

    private void Reset()
    {
        offset = 0;
        partial = "";
        pending = Address = null;
    }

    private void Accept(string line)
    {
        if (!Has(line, "LogNet:")) return;
        Match browse = Browse.Match(line);
        if (browse.Success || Has(line, "LogNet: Browse:"))
        {
            pending = browse.Success ? ParseEndpoint(browse.Groups["endpoint"].Value) : null;
            Address = null;
        }
        else if (Has(line, "UPendingNetGame::InitNetDriver") && Has(line, "Sending hello") &&
                 Has(line, "PendingNetDriver") && !Has(line, "Beacon"))
        {
            Match remote = Remote.Match(line);
            if (remote.Success) pending = ParseEndpoint(remote.Groups["endpoint"].Value);
        }
        else if (Has(line, "Welcomed by server"))
        {
            if (pending != null) Address = pending;
            pending = null;
        }
        else if ((Has(line, "UNetConnection::Close:") && Has(line, "GameNetDriver")) ||
                 Has(line, "Network Failure: GameNetDriver") ||
                 (Has(line, "BroadcastNetworkFailure") &&
                  (Has(line, "GameNetDriver") || Has(line, "PendingNetDriver"))))
        {
            Match remote = Remote.Match(line);
            var closed = remote.Success ? ParseEndpoint(remote.Groups["endpoint"].Value) : null;
            if (!remote.Success || Equals(Address, closed)) Address = null;
            if (!remote.Success || Equals(pending, closed)) pending = null;
        }
    }

    private static bool Has(string line, string value)
    {
        return line.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static IPAddress ParseEndpoint(string value)
    {
        Match match = Endpoint.Match(value);
        int port;
        if (!match.Success || (match.Groups["port"].Success &&
            (!int.TryParse(match.Groups["port"].Value, out port) || port < 1 || port > 65535)))
            return null;
        try { return Profile.GameAddress(match.Groups["ip"].Value); }
        catch (FormatException) { return null; }
    }
}
