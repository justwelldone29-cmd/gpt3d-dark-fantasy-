using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class RouteBoost : Form
{
    private static readonly Dictionary<string, string> GameNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["FortniteClient-Win64-Shipping"] = "Fortnite",
        ["cs2"] = "Counter-Strike 2",
        ["VALORANT-Win64-Shipping"] = "VALORANT",
        ["r5apex"] = "Apex Legends",
        ["RobloxPlayerBeta"] = "Roblox",
        ["Minecraft.Windows"] = "Minecraft for Windows",
        ["TslGame"] = "PUBG",
        ["Overwatch"] = "Overwatch 2",
        ["RainbowSix"] = "Rainbow Six Siege",
        ["dota2"] = "Dota 2",
        ["League of Legends"] = "League of Legends",
        ["cod"] = "Call of Duty",
    };

    private readonly ComboBox games = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button compare = new Button { Text = "Сравнить пинг", AutoSize = true };
    private readonly Label directResult = new Label { AutoSize = true };
    private readonly Label tunnelResult = new Label { AutoSize = true };
    private readonly Label difference = new Label { AutoSize = true };
    private readonly Label status = new Label { AutoSize = true, MaximumSize = new Size(540, 0) };
    private string profilePath;
    private bool running;
    private const int ProbeCount = 8;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new RouteBoost());
    }

    private RouteBoost()
    {
        Text = "RouteBoost";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(585, 330);
        MinimumSize = new Size(540, 350);
        Font = new Font("Segoe UI", 10);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Padding = new Padding(18),
        };
        Controls.Add(layout);
        layout.Controls.Add(new Label { Text = "Запущенные игры", AutoSize = true });
        games.Dock = DockStyle.Top;
        games.DropDown += (sender, args) => RefreshGames();
        games.SelectionChangeCommitted += (sender, args) => ResetResults();
        layout.Controls.Add(games);
        compare.Margin = new Padding(3, 10, 3, 8);
        layout.Controls.Add(compare);
        layout.Controls.Add(directResult);
        layout.Controls.Add(tunnelResult);
        layout.Controls.Add(difference);
        status.Margin = new Padding(3, 12, 3, 3);
        layout.Controls.Add(status);

        compare.Click += async (sender, args) => await Compare();
        FormClosing += (sender, args) =>
        {
            if (running && args.CloseReason == CloseReason.UserClosing)
            {
                args.Cancel = true;
                status.Text = "Дождитесь завершения замера и отключения тестового туннеля.";
            }
        };
        RefreshGames();
        ResetResults();
    }

    private void RefreshGames()
    {
        var current = games.SelectedItem as Game;
        var found = new List<Game>();
        int ownId;
        int sessionId;
        using (var own = Process.GetCurrentProcess())
        {
            ownId = own.Id;
            sessionId = own.SessionId;
        }
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == ownId || process.SessionId != sessionId) continue;
                    string name = process.ProcessName;
                    string label;
                    bool recognized = GameNames.TryGetValue(name, out label);
                    if (!recognized)
                    {
                        if (process.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(process.MainWindowTitle))
                            continue;
                        label = process.MainWindowTitle.Trim();
                        if (label.Length > 90) label = label.Substring(0, 87) + "…";
                    }
                    found.Add(new Game(process.Id, label, name, recognized));
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            }
        }
        Game[] sorted = found.OrderByDescending(game => game.Recognized).ThenBy(game => game.Label).ToArray();
        games.BeginUpdate();
        games.Items.Clear();
        games.Items.AddRange(sorted);
        int index = current == null ? -1 : Array.FindIndex(sorted, game => game.Id == current.Id && game.Name == current.Name);
        if (index < 0 && sorted.Count(game => game.Recognized) == 1) index = 0;
        games.SelectedIndex = index;
        games.EndUpdate();
    }

    private void ResetResults()
    {
        directResult.Text = "Напрямую: —";
        tunnelResult.Text = "Через WireGuard: —";
        difference.Text = "Разница: —";
        status.Text = "Выберите запущенную игру и зайдите на сервер или в матч.";
    }

    private async Task Compare()
    {
        var game = games.SelectedItem as Game;
        if (game == null || !game.IsRunning())
        {
            RefreshGames();
            status.Text = "Запустите игру и выберите её в списке.";
            return;
        }

        running = true;
        compare.Enabled = games.Enabled = false;
        ResetResults();
        Tunnel tunnel = null;
        string cleanupError = null;
        try
        {
            status.Text = "Ищу сервер игры. Оставайтесь в матче.";
            IPAddress ip = await Detect(game);
            if (ip == null || !game.IsRunning())
            {
                status.Text = "Адрес сервера не определился. Зайдите в матч и повторите.";
                return;
            }

            var directInterface = Tunnel.BestInterface(ip);
            if (directInterface == null || directInterface.NetworkInterfaceType == NetworkInterfaceType.Tunnel ||
                new[] { "WireGuard", "Wintun", "Tailscale", " VPN", "TAP-Windows" }
                    .Any(word => directInterface.Description.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                status.Text = "Отключите текущий VPN для прямого замера и повторите.";
                return;
            }

            status.Text = "Измеряю пинг без тестового туннеля…";
            long[] direct = await Measure(ip);
            if (Tunnel.BestInterface(ip)?.Id != directInterface.Id)
                throw new InvalidOperationException("Маршрут изменился во время прямого замера. Повторите.");
            directResult.Text = "Напрямую: " + Describe(direct);

            string wireGuard = Tunnel.FindWireGuard();
            if (!File.Exists(wireGuard))
            {
                status.Text = "Для второго замера установите WireGuard для Windows.";
                return;
            }
            if (!ChooseProfile())
            {
                status.Text = "Для второго замера нужен рабочий профиль WireGuard (.conf).";
                return;
            }
            string split;
            try
            {
                split = await Task.Run(() => Profile.ForGame(File.ReadAllText(profilePath), ip));
            }
            catch
            {
                profilePath = null;
                throw;
            }

            if (!game.IsRunning())
                throw new InvalidOperationException("Игра закрылась до второго замера.");
            if (Tunnel.BestInterface(ip)?.Id != directInterface.Id)
                throw new InvalidOperationException("Маршрут изменился перед вторым замером. Повторите.");

            status.Text = "Включаю временный маршрут WireGuard…";
            tunnel = new Tunnel(wireGuard, ip);
            await tunnel.Start(split);
            status.Text = "Измеряю пинг через WireGuard…";
            long[] routed = await Measure(ip);
            if (!tunnel.IsTestRoute())
                throw new InvalidOperationException("Маршрут изменился во время замера WireGuard. Повторите.");
            tunnelResult.Text = "Через WireGuard: " + Describe(routed);
            difference.Text = Difference(direct, routed);
            status.Text = "Замеры завершены. Отключаю тестовый туннель…";
        }
        catch (FormatException error) { status.Text = error.Message; }
        catch (PingException) { status.Text = "Windows не смогла выполнить замер ICMP."; }
        catch (InvalidOperationException error) { status.Text = error.Message; }
        catch (NetworkInformationException) { status.Text = "Не удалось проверить сетевой маршрут Windows."; }
        catch (Win32Exception error) { status.Text = "Windows не смогла выполнить замер: " + error.Message; }
        catch (UnauthorizedAccessException) { status.Text = "Windows отказала в доступе к сети или профилю."; }
        catch (IOException) { status.Text = "Не удалось прочитать журнал игры или профиль WireGuard."; }
        finally
        {
            if (tunnel != null)
            {
                try { await tunnel.Stop(); }
                catch (Exception error) { cleanupError = "Не удалось убрать временный туннель: " + error.Message; }
                if (cleanupError != null) status.Text = cleanupError;
                else if (tunnelResult.Text != "Через WireGuard: —") status.Text = "Готово. Тестовый туннель отключён.";
            }
            compare.Enabled = games.Enabled = true;
            running = false;
        }
    }

    private bool ChooseProfile()
    {
        if (profilePath != null && File.Exists(profilePath)) return true;
        using (var dialog = new OpenFileDialog
        {
            Filter = "WireGuard (*.conf)|*.conf",
            Title = "Выберите рабочий профиль WireGuard",
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return false;
            profilePath = dialog.FileName;
            return true;
        }
    }

    private static async Task<IPAddress> Detect(Game game)
    {
        if (game.Name.Equals("FortniteClient-Win64-Shipping", StringComparison.OrdinalIgnoreCase))
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FortniteGame", "Saved", "Logs", "FortniteGame.log");
            IPAddress logged = await Task.Run(() =>
            {
                // Logs from an earlier game process cannot identify the current match.
                if (File.GetLastWriteTimeUtc(path) < game.StartTimeUtc()) return null;
                return new FortniteLog().Read(path);
            });
            if (logged != null) return logged;
        }
        return await Task.Run(() => GameTraffic.Detect(game.Id));
    }

    private static async Task<long[]> Measure(IPAddress ip)
    {
        var samples = new List<long>();
        using (var ping = new Ping())
        {
            for (int i = 0; i < ProbeCount; i++)
            {
                PingReply reply = await ping.SendPingAsync(ip, 1000);
                if (reply.Status == IPStatus.Success) samples.Add(reply.RoundtripTime);
                if (i + 1 < ProbeCount) await Task.Delay(150);
            }
        }
        samples.Sort();
        return samples.ToArray();
    }

    private static double Median(long[] samples)
    {
        return (samples[(samples.Length - 1) / 2] + samples[samples.Length / 2]) / 2.0;
    }

    private static string Describe(long[] samples)
    {
        string dropped = (ProbeCount - samples.Length) + "/" + ProbeCount + " без ответа";
        return samples.Length == 0 ? dropped : Median(samples).ToString("0.#") + " мс · " + dropped;
    }

    private static string Difference(long[] direct, long[] routed)
    {
        if (direct.Length == 0 || routed.Length == 0) return "Разница: недостаточно ответов";
        double gain = Median(direct) - Median(routed);
        if (gain == 0) return "Разница: 0 мс";
        return "Через WireGuard " + (gain > 0 ? "быстрее" : "медленнее") + " на " +
            Math.Abs(gain).ToString("0.#") + " мс";
    }

    private sealed class Game
    {
        internal readonly int Id;
        internal readonly string Label;
        internal readonly string Name;
        internal readonly bool Recognized;

        internal Game(int id, string label, string name, bool recognized)
        {
            Id = id;
            Label = label;
            Name = name;
            Recognized = recognized;
        }

        internal bool IsRunning()
        {
            try
            {
                using (var process = Process.GetProcessById(Id))
                    return !process.HasExited && process.ProcessName.Equals(Name, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
        }

        internal DateTime StartTimeUtc()
        {
            using (var process = Process.GetProcessById(Id))
                return process.StartTime.ToUniversalTime();
        }

        public override string ToString() { return Label; }
    }
}
