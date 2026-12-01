using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

internal static class GameTraffic
{
    internal static async Task<IPAddress> Detect(int processId)
    {
        var endpoints = new TrafficEndpoints();
        using (var session = new TraceEventSession("RouteBoost-" + Guid.NewGuid().ToString("N")))
        {
            var kernel = session.Source.Kernel;
            kernel.UdpIpSend += e => endpoints.Record(e.ProcessID == processId, e.daddr, e.dport, true, true);
            kernel.UdpIpRecv += e => endpoints.Record(e.ProcessID == processId, e.saddr, e.sport, true, false);
            kernel.UdpIpSendIPV6 += e => endpoints.Record(e.ProcessID == processId, e.daddr, e.dport, true, true);
            kernel.UdpIpRecvIPV6 += e => endpoints.Record(e.ProcessID == processId, e.saddr, e.sport, true, false);
            kernel.TcpIpSend += e => endpoints.Record(e.ProcessID == processId, e.daddr, e.dport, false, true);
            kernel.TcpIpRecv += e => endpoints.Record(e.ProcessID == processId, e.saddr, e.sport, false, false);
            kernel.TcpIpSendIPV6 += e => endpoints.Record(e.ProcessID == processId, e.daddr, e.dport, false, true);
            kernel.TcpIpRecvIPV6 += e => endpoints.Record(e.ProcessID == processId, e.saddr, e.sport, false, false);
            session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);

            Task processing = Task.Run(() => session.Source.Process());
            await Task.WhenAny(processing, Task.Delay(TimeSpan.FromSeconds(7))).ConfigureAwait(false);
            session.Stop();
            await processing.ConfigureAwait(false);
        }

        return endpoints.BestAddress();
    }
}

internal sealed class TrafficEndpoints
{
    private sealed class Flow
    {
        internal IPAddress Address;
        internal bool Udp;
        internal int Sent;
        internal int Received;
    }

    private readonly Dictionary<Tuple<IPAddress, int, bool>, Flow> flows =
        new Dictionary<Tuple<IPAddress, int, bool>, Flow>();

    internal void Record(bool belongsToGame, IPAddress address, int port, bool udp, bool sent)
    {
        if (!belongsToGame || address == null || port <= 0 ||
            port == 53 || port == 123 || (!udp && (port == 80 || port == 443))) return;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6Multicast ||
            address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) ||
            address.Equals(IPAddress.Broadcast) ||
            (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
             (address.GetAddressBytes()[0] & 240) == 224)) return;

        var key = Tuple.Create(address, port, udp);
        Flow flow;
        if (!flows.TryGetValue(key, out flow))
        {
            flow = new Flow { Address = address, Udp = udp };
            flows.Add(key, flow);
        }
        if (sent) flow.Sent++;
        else flow.Received++;
    }

    internal IPAddress BestAddress()
    {
        var ranked = flows.Values
            .Where(flow => Math.Min(flow.Sent, flow.Received) >= (flow.Udp ? 8 : 4))
            .GroupBy(flow => flow.Address)
            .Select(group => new
            {
                Address = group.Key,
                Score = group.Max(flow => Math.Min(flow.Sent, flow.Received) * (flow.Udp ? 2L : 1L))
            })
            .OrderByDescending(item => item.Score)
            .Take(2)
            .ToArray();

        if (ranked.Length == 0 || (ranked.Length > 1 && ranked[0].Score * 2 < ranked[1].Score * 3))
            return null;
        return ranked[0].Address;
    }
}
