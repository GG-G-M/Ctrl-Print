using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CtrlPrint.Shell;

internal sealed class ShellForm : Form
{
    private readonly string _url;
    private readonly Process? _ownedApp;
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly Label _loading = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Text = "Opening Ctrl-Print…",
        Font = new Font("Georgia", 16f),
        ForeColor = Color.FromArgb(0x1c, 0x19, 0x17),
        BackColor = Color.FromArgb(0xf7, 0xf4, 0xee)
    };

    public ShellForm(string url, Process? ownedApp)
    {
        _url = url;
        _ownedApp = ownedApp;

        Text = "Ctrl-Print";
        Width = 1440;
        Height = 920;
        MinimumSize = new Size(1024, 700);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0xf7, 0xf4, 0xee);
        Icon = TryLoadIcon();

        Controls.Add(_loading);
        Controls.Add(_web);
        _web.Visible = false;

        Shown += async (_, _) => await InitializeAsync();
        FormClosed += (_, _) => AppLauncher.Stop(_ownedApp);
    }

    private static Icon? TryLoadIcon()
    {
        try
        {
            var icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? "");
            return icon;
        }
        catch
        {
            return null;
        }
    }

    private async Task InitializeAsync()
    {
        try
        {
            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CtrlPrint", "webview2");
            var environment = await CoreWebView2Environment.CreateAsync(null, userData);
            await _web.EnsureCoreWebView2Async(environment);

            var core = _web.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsZoomControlEnabled = true;
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                var target = e.Uri;
                if (target.StartsWith(_url, StringComparison.OrdinalIgnoreCase)) return;
                try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
                catch { /* ignore external link failures */ }
            };
            core.NavigationCompleted += (_, e) =>
            {
                _loading.Visible = false;
                _web.Visible = true;
                if (!e.IsSuccess) Text = "Ctrl-Print — connection lost";
                else Text = "Ctrl-Print";
            };
            core.DocumentTitleChanged += (_, _) =>
            {
                var title = core.DocumentTitle;
                Text = string.IsNullOrWhiteSpace(title) ? "Ctrl-Print" : title;
            };

            _web.Source = new Uri(_url);
        }
        catch (Exception ex)
        {
            _loading.Text = "Ctrl-Print could not open its window.\n\n" + ex.Message +
                "\n\nWebView2 Runtime is required: https://developer.microsoft.com/microsoft-edge/webview2/";
            _loading.Font = new Font("Segoe UI", 11f);
        }
    }
}
