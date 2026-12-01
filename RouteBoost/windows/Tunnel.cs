using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

internal sealed class Tunnel
{
    private readonly string name = "RouteBoost-" + Guid.NewGuid().ToString("N").Substring(0, 10);
    private readonly string executable;
    private readonly IPAddress address;
    private string folder;
    private bool installationAttempted;

    internal Tunnel(string executable, IPAddress address)
    {
        this.executable = executable;
        this.address = address;
    }

    internal static string FindWireGuard()
    {
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return Path.Combine(programFiles, "WireGuard", "wireguard.exe");
    }

    internal async Task Start(string profile)
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), name);
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(true, false);
        foreach (var group in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(group, null),
                FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
        Directory.CreateDirectory(path, security);
        folder = path;
        string config = Path.Combine(folder, name + ".conf");
        File.WriteAllText(config, profile, new UTF8Encoding(false));

        installationAttempted = true;
        if (await Run(executable, "/installtunnelservice \"" + config + "\"") != 0)
            throw new InvalidOperationException("WireGuard не запустил туннель. Проверьте профиль.");
        string service = "WireGuardTunnel$" + name;
        string sc = Path.Combine(Environment.SystemDirectory, "sc.exe");
        if (await Run(sc, "config " + service + " start= demand") != 0)
            throw new InvalidOperationException("Не удалось настроить временную службу WireGuard.");
        for (int attempt = 0; attempt < 30; attempt++)
        {
            try { if (IsTestRoute()) return; }
            catch (Win32Exception) when (attempt < 29) { }
            await Task.Delay(250);
        }
        throw new InvalidOperationException("Windows не выбрала туннель для IP игры.");
    }

    internal async Task Stop()
    {
        try
        {
            if (installationAttempted)
            {
                int exit = await Run(executable, "/uninstalltunnelservice " + name);
                if (exit != 0 && await ServiceExists())
                {
                    if (await Run(executable, "/uninstalltunnelservice " + name) != 0 && await ServiceExists())
                        throw new InvalidOperationException("Отключите службу WireGuardTunnel$" + name + " в Windows.");
                }
            }
        }
        finally
        {
            if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private async Task<bool> ServiceExists()
    {
        string sc = Path.Combine(Environment.SystemDirectory, "sc.exe");
        // SC returns ERROR_SERVICE_DOES_NOT_EXIST when installation never completed.
        return await Run(sc, "query WireGuardTunnel$" + name) != 1060;
    }

    private static Task<int> Run(string file, string arguments)
    {
        return Task.Run(() =>
        {
            using (var process = Process.Start(new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(file)
            }))
            {
                process.OutputDataReceived += (sender, args) => { };
                process.ErrorDataReceived += (sender, args) => { };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(20000))
                {
                    if (!process.HasExited) process.Kill();
                    process.WaitForExit();
                    throw new InvalidOperationException("Команда WireGuard не завершилась вовремя.");
                }
                return process.ExitCode;
            }
        });
    }

    internal bool IsTestRoute()
    {
        return string.Equals(BestInterface(address)?.Name, name, StringComparison.OrdinalIgnoreCase);
    }

    internal static NetworkInterface BestInterface(IPAddress address)
    {
        bool ipv4 = address.AddressFamily == AddressFamily.InterNetwork;
        var sockaddr = new byte[ipv4 ? 16 : 28];
        Buffer.BlockCopy(BitConverter.GetBytes((short)address.AddressFamily), 0, sockaddr, 0, 2);
        byte[] bytes = address.GetAddressBytes();
        Buffer.BlockCopy(bytes, 0, sockaddr, ipv4 ? 4 : 8, bytes.Length);
        uint index;
        uint error = GetBestInterfaceEx(sockaddr, out index);
        if (error != 0) throw new Win32Exception((int)error);

        return NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(candidate =>
        {
            var properties = candidate.GetIPProperties();
            if (ipv4) return properties.GetIPv4Properties()?.Index == index;
            return properties.GetIPv6Properties()?.Index == index;
        });
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint GetBestInterfaceEx([In] byte[] destination, out uint index);
}
