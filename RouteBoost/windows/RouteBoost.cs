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
    private static readonly KeyValuePair<string, string>[] GameCatalog =
    {
        Entry("FortniteClient-Win64-Shipping", "Fortnite"),
        Entry("PioneerGame", "ARC Raiders"),
        Entry("RustClient", "Rust"),
        Entry("cs2", "Counter-Strike 2"),
        Entry("VALORANT-Win64-Shipping", "VALORANT"),
        Entry("r5apex", "Apex Legends"),
        Entry("RobloxPlayerBeta", "Roblox"),
        Entry("Minecraft.Windows", "Minecraft for Windows"),
        Entry("TslGame", "PUBG"),
        Entry("Overwatch", "Overwatch 2"),
        Entry("RainbowSix", "Rainbow Six Siege"),
        Entry("dota2", "Dota 2"),
        Entry("League of Legends", "League of Legends"),
        Entry("cod", "Call of Duty"),
    };

    private static KeyValuePair<string, string> Entry(string process, string label)
    {
        return new KeyValuePair<string, string>(process, label);
    }

    private static readonly Dictionary<string, string> GameNames =
        GameCatalog.Concat(new[] { Entry("PioneerGame-Win64-Shipping", "ARC Raiders") })
            .ToDictionary(game => game.Key, game => game.Value, StringComparer.OrdinalIgnoreCase);
    private static readonly Color Canvas = Color.FromArgb(22, 24, 27);
    private static readonly Color Surface = Color.FromArgb(34, 37, 42);
    private static readonly Color Border = Color.FromArgb(68, 73, 78);
    private static readonly Color Ink = Color.FromArgb(245, 245, 239);
    private static readonly Color Muted = Color.FromArgb(180, 187, 193);
    private static readonly Color Accent = Color.FromArgb(214, 242, 151);

    private readonly FlowLayoutPanel games = new FlowLayoutPanel
    {
        Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
    };
    private readonly Timer gameRefresh = new Timer { Interval = 3500 };
    private readonly Button compare = new Button { Text = "Сравнить пинг", Height = 46, Dock = DockStyle.Top };
    private readonly Label directResult = new Label { AutoSize = true };
    private readonly Label tunnelResult = new Label { AutoSize = true };
    private readonly Label difference = new Label { AutoSize = true, ForeColor = Accent };
    private readonly Label status = new Label { AutoSize = true, MaximumSize = new Size(240, 0), ForeColor = Muted };
    private readonly Label selection = new Label { AutoSize = true, MaximumSize = new Size(240, 0) };
    private readonly ToolTip gameTips = new ToolTip();
    private Game[] catalog = new Game[0];
    private Game selected;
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
        ClientSize = new Size(1000, 620);
        MinimumSize = new Size(720, 470);
        Font = new Font("Segoe UI", 10);
        BackColor = Canvas;
        ForeColor = Ink;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(24),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(layout);

        var header = new Label
        {
            Text = "RouteBoost", AutoSize = true, Font = new Font(Font.FontFamily, 23, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 22),
        };
        layout.Controls.Add(header, 0, 0);
        layout.SetColumnSpan(header, 2);

        var library = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 20, 0),
        };
        library.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        library.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        library.Controls.Add(new Label { Text = "Игры", AutoSize = true, Margin = new Padding(3, 0, 0, 12) });
        library.Controls.Add(games);
        layout.Controls.Add(library, 0, 1);

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, BackColor = Surface,
            Padding = new Padding(20), Margin = Padding.Empty,
        };
        selection.Font = new Font(Font.FontFamily, 15, FontStyle.Bold);
        selection.Margin = new Padding(3, 0, 0, 18);
        panel.Controls.Add(selection);
        compare.FlatStyle = FlatStyle.Flat;
        compare.FlatAppearance.BorderSize = 0;
        compare.FlatAppearance.MouseOverBackColor = Color.FromArgb(228, 250, 178);
        compare.BackColor = Accent;
        compare.ForeColor = Canvas;
        compare.Margin = new Padding(3, 0, 3, 20);
        compare.Cursor = Cursors.Hand;
        panel.Controls.Add(compare);
        foreach (Label result in new[] { directResult, tunnelResult, difference })
        {
            result.Margin = new Padding(3, 0, 3, 12);
            panel.Controls.Add(result);
        }
        status.Margin = new Padding(3, 8, 3, 3);
        panel.Controls.Add(status);
        layout.Controls.Add(panel, 1, 1);

        compare.Enabled = false;
        compare.Click += async (sender, args) => await Compare();
        FormClosing += (sender, args) =>
        {
            if (running && args.CloseReason == CloseReason.UserClosing)
            {
                args.Cancel = true;
                status.Text = "Дождитесь завершения замера и отключения тестового туннеля.";
            }
        };
        Shown += (sender, args) => { RefreshGames(); gameRefresh.Start(); };
        gameRefresh.Tick += (sender, args) => { if (!running) RefreshGames(); };
        FormClosed += (sender, args) => { gameRefresh.Dispose(); gameTips.Dispose(); };
        ResetResults();
    }

    private void RefreshGames()
    {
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

        Game[] updated = GameCatalog.Select(entry =>
                found.Where(game => game.Recognized && game.Label == entry.Value)
                    .OrderBy(game => game.Id).FirstOrDefault() ?? new Game(0, entry.Value, entry.Key, true))
            .Concat(found.Where(game => !game.Recognized).OrderBy(game => game.Label).ThenBy(game => game.Id))
            .ToArray();
        if (updated.Select(game => (game.Id, game.Name, game.Label))
            .SequenceEqual(catalog.Select(game => (game.Id, game.Name, game.Label)))) return;

        catalog = updated;
        Game current = selected;
        selected = current == null ? null : catalog.FirstOrDefault(game => game.Key == current.Key);
        if (selected == null)
        {
            var active = catalog.Where(game => game.Recognized && game.Id != 0).Take(2).ToArray();
            if (active.Length == 1) selected = active[0];
        }

        games.SuspendLayout();
        Point scroll = games.AutoScrollPosition;
        gameTips.RemoveAll();
        while (games.Controls.Count > 0) games.Controls[0].Dispose();
        foreach (Game game in catalog)
        {
            string availability = game.Id == 0 ? "Не запущена" : game.Recognized ? "Запущена" : "Открытое окно";
            var card = new Button
            {
                Size = new Size(188, 88), Margin = new Padding(3, 3, 9, 9), Padding = new Padding(11),
                Text = game.Label + Environment.NewLine + availability, Tag = game,
                FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand,
                UseMnemonic = false, AccessibleName = game.Label + ", " + availability,
            };
            card.FlatAppearance.MouseOverBackColor = Color.FromArgb(49, 55, 62);
            card.Click += (sender, args) => SelectGame((Game)((Button)sender).Tag);
            gameTips.SetToolTip(card, game.Label);
            games.Controls.Add(card);
        }
        games.ResumeLayout(true);
        games.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);
        PaintSelection();
        if (current?.Key != selected?.Key || current?.Id != selected?.Id) ResetResults();
    }

    private void SelectGame(Game game)
    {
        if (selected?.Key == game.Key) return;
        selected = game;
        PaintSelection();
        ResetResults();
    }

    private void PaintSelection()
    {
        foreach (Button card in games.Controls)
        {
            var game = (Game)card.Tag;
            bool active = selected?.Key == game.Key;
            card.BackColor = active ? Color.FromArgb(47, 57, 39) : Surface;
            card.ForeColor = game.Id == 0 && !active ? Muted : Ink;
            card.FlatAppearance.BorderColor = active ? Accent : game.Id != 0 ? Muted : Border;
            card.FlatAppearance.BorderSize = active ? 2 : 1;
        }
        selection.Text = selected?.Label ?? "Выберите игру";
        compare.Enabled = selected != null && !running;
    }

    private void ResetResults()
    {
        directResult.Text = "Напрямую: —";
        tunnelResult.Text = "Через WireGuard: —";
        difference.Text = "Разница: —";
        status.Text = selected == null ? "Выберите игру в каталоге." :
            selected.Id == 0 ? "Запустите игру и зайдите в матч." :
            "Зайдите в матч и нажмите «Сравнить пинг».";
    }

    private async Task Compare()
    {
        RefreshGames();
        Game game = selected;
        if (game == null || !game.IsRunning())
        {
            status.Text = "Запустите выбранную игру и зайдите в матч.";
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
            running = false;
            games.Enabled = true;
            compare.Enabled = selected != null;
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

        internal string Key => Recognized ? Label : Id + ":" + Name;

        internal bool IsRunning()
        {
            if (Id == 0) return false;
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
