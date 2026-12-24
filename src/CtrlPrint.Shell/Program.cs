using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace CtrlPrint.Shell;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var existingUrl = Environment.GetEnvironmentVariable("CTRLPRINT_APP_URL");
        if (!string.IsNullOrWhiteSpace(existingUrl))
        {
            Application.Run(new ShellForm(existingUrl, ownedApp: null));
            return;
        }

        var app = AppLocator.Find();
        if (app is null)
        {
            MessageBox.Show(
                "Ctrl-Print's web app could not be found.\n\nBuild the solution first (dotnet build CtrlPrint.sln), or publish the app under an 'app' folder beside this program.",
                "Ctrl-Print",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        var port = AppLocator.PickPort(5188);

        Process? child = null;
        try
        {
            child = AppLauncher.Start(app, port);
            if (!AppLauncher.WaitUntilReady(port, TimeSpan.FromSeconds(45), child))
            {
                var detail = AppLauncher.ReadTail(AppLauncher.LogFile);
                MessageBox.Show(
                    "Ctrl-Print started but did not answer in time." + (string.IsNullOrEmpty(detail) ? "" : "\n\n" + detail),
                    "Ctrl-Print",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                AppLauncher.Stop(child);
                return;
            }

            Application.Run(new ShellForm($"http://127.0.0.1:{port}", child));
        }
        catch (Exception ex)
        {
            AppLauncher.Stop(child);
            MessageBox.Show("Ctrl-Print could not start: " + ex.Message, "Ctrl-Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal sealed record AppLocation(string DllPath, string WorkingDirectory, bool Published);

internal static class AppLocator
{
    public static AppLocation? Find()
    {
        var env = Environment.GetEnvironmentVariable("CTRLPRINT_APP_PATH");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
        {
            var dir = Path.GetDirectoryName(env)!;
            return new AppLocation(env, dir, Published: Directory.Exists(Path.Combine(dir, "wwwroot")));
        }

        var baseDir = AppContext.BaseDirectory;

        // Published layout: <shell>/app/CtrlPrint.App.dll
        var published = Path.Combine(baseDir, "app", "CtrlPrint.App.dll");
        if (File.Exists(published)) return new AppLocation(published, Path.GetDirectoryName(published)!, Published: true);
        var beside = Path.Combine(baseDir, "CtrlPrint.App.dll");
        if (File.Exists(beside)) return new AppLocation(beside, baseDir, Published: true);

        // Dev layout: walk up to the repository, then use the built app under src/CtrlPrint.App.
        for (var dir = new DirectoryInfo(baseDir); dir is not null; dir = dir.Parent)
        {
            if (!File.Exists(Path.Combine(dir.FullName, "CtrlPrint.sln"))) continue;
            foreach (var config in new[] { "Debug", "Release" })
            {
                var dll = Path.Combine(dir.FullName, "src", "CtrlPrint.App", "bin", config, "net8.0", "CtrlPrint.App.dll");
                if (File.Exists(dll))
                    return new AppLocation(dll, Path.Combine(dir.FullName, "src", "CtrlPrint.App"), Published: false);
            }
            break;
        }

        return null;
    }

    public static int PickPort(int preferred)
    {
        try
        {
            using var probe = new TcpListener(IPAddress.Loopback, preferred);
            probe.Start();
            probe.Stop();
            return preferred;
        }
        catch (SocketException)
        {
            using var free = new TcpListener(IPAddress.Loopback, 0);
            free.Start();
            var port = ((IPEndPoint)free.LocalEndpoint).Port;
            free.Stop();
            return port;
        }
    }
}

internal static class AppLauncher
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(2) };

    public static string LogFile { get; } = CreateLogPath();

    private static string CreateLogPath()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CtrlPrint");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "shell-app.log");
    }

    public static Process Start(AppLocation app, int port)
    {
        var info = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"\"{app.DllPath}\"",
            WorkingDirectory = app.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        info.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
        info.Environment["ASPNETCORE_ENVIRONMENT"] = app.Published ? "Production" : "Development";

        var process = Process.Start(info) ?? throw new InvalidOperationException("dotnet could not be started. Is the .NET 8 SDK or runtime installed?");

        void Append(string line)
        {
            try { File.AppendAllText(LogFile, line + Environment.NewLine); }
            catch { /* logging is best-effort */ }
        }

        try { File.WriteAllText(LogFile, $"--- Ctrl-Print started {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} on port {port} ---{Environment.NewLine}"); }
        catch { /* logging is best-effort */ }

        process.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) Append(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) Append(e.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    public static bool WaitUntilReady(int port, TimeSpan timeout, Process child)
    {
        var url = $"http://127.0.0.1:{port}/";
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (child.HasExited) return false;
            try
            {
                using var response = Http.GetAsync(url).GetAwaiter().GetResult();
                if (response.IsSuccessStatusCode) return true;
            }
            catch
            {
                // not listening yet
            }
            Thread.Sleep(300);
        }
        return false;
    }

    public static string ReadTail(string file)
    {
        try
        {
            if (!File.Exists(file)) return "";
            var lines = File.ReadAllLines(file);
            return string.Join(Environment.NewLine, lines.TakeLast(6));
        }
        catch
        {
            return "";
        }
    }

    public static void Stop(Process? process)
    {
        if (process is null) return;
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch
        {
            // already gone
        }
        finally
        {
            process.Dispose();
        }
    }
}
