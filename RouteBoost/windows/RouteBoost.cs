using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class RouteBoost : Form
{
    private const int ProbeCount = 10;
    private readonly TextBox address = new TextBox();
    private readonly CheckBox fortniteAuto = new CheckBox();
    private readonly Label fortniteStatus = new Label();
    private readonly Timer fortniteTimer = new Timer { Interval = 2000 };
    private FortniteLog fortniteLog;
    private bool fortniteReading;
    private readonly Label directResult = new Label();
    private readonly Label tunnelResult = new Label();
    private readonly Label status = new Label();
    private readonly Button exportButton;
    private readonly Button directButton;
    private readonly Button tunnelButton;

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
        ClientSize = new Size(585, 400);
        MinimumSize = new Size(540, 360);
        Font = new Font("Segoe UI", 10);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            AutoScroll = true,
            Padding = new Padding(18),
        };
        Controls.Add(layout);

        layout.Controls.Add(Instruction("IP игрового сервера"));
        address.Dock = DockStyle.Top;
        layout.Controls.Add(address);
        fortniteAuto.Text = "Автоопределение IP в Fortnite";
        fortniteAuto.AutoSize = true;
        layout.Controls.Add(fortniteAuto);
        fortniteStatus.AutoSize = true;
        layout.Controls.Add(fortniteStatus);
        fortniteTimer.Tick += async (sender, args) => await UpdateFortniteAddress();
        fortniteAuto.CheckedChanged += async (sender, args) =>
        {
            address.ReadOnly = fortniteAuto.Checked;
            fortniteLog = fortniteAuto.Checked ? new FortniteLog() : null;
            fortniteTimer.Enabled = fortniteAuto.Checked;
            fortniteStatus.Text = "";
            if (fortniteAuto.Checked)
            {
                address.Clear();
                await UpdateFortniteAddress();
            }
        };
        FormClosed += (sender, args) => fortniteTimer.Dispose();

        exportButton = ActionButton("Создать профиль из файла WireGuard…");
        exportButton.Margin = new Padding(3, 10, 3, 7);
        exportButton.Click += (sender, args) => ExportProfile();
        layout.Controls.Add(exportButton);

        layout.Controls.Add(Instruction("Перед замером отключите туннель WireGuard."));
        directButton = AddProbe(layout, "Замерить напрямую", directResult);
        layout.Controls.Add(Instruction("Перед замером включите созданный профиль в WireGuard."));
        tunnelButton = AddProbe(layout, "Замерить через WireGuard", tunnelResult);

        status.AutoSize = true;
        status.Margin = new Padding(3, 12, 3, 3);
        layout.Controls.Add(status);
        address.TextChanged += (sender, args) => ResetResults();
        ResetResults();
        ActiveControl = address;
    }

    private async Task UpdateFortniteAddress()
    {
        if (!address.Enabled || fortniteReading || fortniteLog == null) return;
        var reader = fortniteLog;
        fortniteReading = true;
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FortniteGame", "Saved", "Logs", "FortniteGame.log");
            var detected = await Task.Run(() => reader.Read(path));
            if (IsDisposed || reader != fortniteLog || !address.Enabled) return;
            string value = detected == null ? "" : detected.ToString();
            if (address.Text != value) address.Text = value;
            fortniteStatus.Text = detected == null
                ? "Ожидаю адрес матча в журнале Fortnite."
                : "Адрес матча найден в журнале Fortnite.";
        }
        catch (IOException)
        {
            if (!IsDisposed && reader == fortniteLog)
                fortniteStatus.Text = "Журнал временно недоступен. Повторяю проверку.";
        }
        catch (UnauthorizedAccessException)
        {
            if (!IsDisposed && reader == fortniteLog)
                fortniteStatus.Text = "Нет доступа к журналу Fortnite.";
        }
        finally { fortniteReading = false; }
    }

    private static Label Instruction(string text)
    {
        return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
    }

    private static Button ActionButton(string text)
    {
        return new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    }

    private Button AddProbe(TableLayoutPanel layout, string text, Label result)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var button = ActionButton(text);
        result.AutoSize = true;
        result.Margin = new Padding(10, 7, 3, 3);
        row.Controls.Add(button);
        row.Controls.Add(result);
        layout.Controls.Add(row);
        button.Click += async (sender, args) => await Measure(result);
        return button;
    }

    private void ResetResults()
    {
        directResult.Text = tunnelResult.Text = "—";
        status.Text = "Введите IP сервера для замера или создания профиля.";
    }

    private void ExportProfile()
    {
        try
        {
            var ip = Profile.GameAddress(address.Text);
            using (var open = new OpenFileDialog { Filter = "WireGuard (*.conf)|*.conf", Title = "Выберите исходный профиль" })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                string profile = Profile.ForGame(File.ReadAllText(open.FileName, new UTF8Encoding(false, true)), ip);
                using (var save = new SaveFileDialog { Filter = open.Filter, FileName = "RouteBoost.conf", Title = "Сохранить новый профиль" })
                {
                    if (save.ShowDialog(this) != DialogResult.OK) return;
                    string path = save.FileName;
                    using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(file, new UTF8Encoding(false)))
                        writer.Write(profile);
                }
            }
            status.Text = "Профиль сохранён. Импортируйте его в WireGuard.";
        }
        catch (FormatException error) { status.Text = error.Message; }
        catch (DecoderFallbackException) { status.Text = "Выберите текстовый профиль в кодировке UTF-8."; }
        catch (UnauthorizedAccessException) { status.Text = "Нет доступа к выбранному файлу или папке."; }
        catch (IOException) { status.Text = "Не удалось прочитать или сохранить файл. Выберите новое имя."; }
    }

    private async Task Measure(Label result)
    {
        try
        {
            var ip = Profile.GameAddress(address.Text);
            SetControls(false);
            result.Text = "Замер…";
            status.Text = "Отправляю " + ProbeCount + " ICMP-запросов на " + ip + ".";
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
            result.Text = Describe(samples);
            status.Text = "Замер завершён.";
        }
        catch (FormatException error) { status.Text = error.Message; }
        catch (PingException)
        {
            result.Text = "—";
            status.Text = "Windows не смог выполнить проверку ICMP.";
        }
        finally { if (!IsDisposed) SetControls(true); }
    }

    private void SetControls(bool enabled)
    {
        fortniteAuto.Enabled = address.Enabled = exportButton.Enabled = directButton.Enabled = tunnelButton.Enabled = enabled;
    }

    private static string Describe(List<long> samples)
    {
        int count = samples.Count;
        string missed = "без ответа " + (ProbeCount - count) * 100 / ProbeCount + "%";
        if (count == 0) return missed;
        samples.Sort();
        double median = (samples[(count - 1) / 2] + samples[count / 2]) / 2.0;
        return string.Format("медиана {0:g} мс · {1}", median, missed);
    }
}
