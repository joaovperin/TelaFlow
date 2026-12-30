using System.Threading;
using System.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace TelaFlow;

internal sealed class Controller : IController, IDisposable
{
    private readonly string path = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "TelaFlow", "profiles.json");
    private readonly Engine engine = new();
    private Settings saved;

    public Controller()
    {
        saved = Profiles.Read(path, Desktop.Displays());
        if (!File.Exists(path)) Profiles.Write(path, saved);
        engine.Configure(saved);
    }
    public Settings Draft() => Profiles.Copy(saved);
    public Display[] Displays() => engine.Displays();
    public string Status => engine.Status;
    public void Apply() => engine.Apply();
    public void Dispose() => engine.Dispose();

    private static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled) key.SetValue("TelaFlow", $"\"{Environment.ProcessPath}\" --tray");
        else key.DeleteValue("TelaFlow", false);
    }

    public void Save(Settings edited)
    {
        var next = Profiles.Copy(edited);
        Profiles.Validate(next);
        bool changed = next.StartOnLogin != saved.StartOnLogin;
        if (changed) SetStartup(next.StartOnLogin);
        try { Profiles.Write(path, next); }
        catch
        {
            if (changed) SetStartup(saved.StartOnLogin);
            throw;
        }
        saved = next;
        engine.Configure(saved);
    }

    public void DismissPowerToysBanner()
    {
        if (saved.PowerToysBannerDismissed) return;
        var next = Profiles.Copy(saved);
        next.PowerToysBannerDismissed = true;
        Profiles.Write(path, next);
        saved = next;
    }
}

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.FirstOrDefault() == "--install") { AutoUpdate.Install(args); return; }
        if (args.FirstOrDefault() == "--check-update")
        {
            var current = args.Length > 1 && Version.TryParse(args[1], out var v) ? v : AutoUpdate.Current;
            try
            {
                var info = ReleaseClient.CheckAsync(current, CancellationToken.None).GetAwaiter().GetResult();
                Console.WriteLine(info == null ? $"UP_TO_DATE v{current}" : $"UPDATE_AVAILABLE {info.Tag} {info.Size} {info.Sha256}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ReleaseClient.DescribeError(ex));
                Environment.ExitCode = 1;
            }
            return;
        }
        using var single = new Mutex(true, @"Local\TelaFlow.Instance", out bool first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TelaFlow.Show");
        if (!first) { show.Set(); return; }
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            using var controller = new Controller();
            var window = new MainWindow(controller);
            app.MainWindow = window;
            void Open()
            {
                window.Show();
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            }
            bool exiting = false;
            window.Closing += (_, e) =>
            {
                if (exiting) return;
                e.Cancel = true;
                window.Hide();
            };
            app.SessionEnding += (_, _) => exiting = true;
            using var menu = new Forms.ContextMenuStrip();
            var versionItem = new Forms.ToolStripMenuItem($"TelaFlow v{AutoUpdate.Current}") { Enabled = false };
            menu.Items.Add(versionItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Abrir TelaFlow", null, (_, _) => Open());
            menu.Items.Add("Aplicar perfil salvo agora", null, (_, _) => controller.Apply());
            menu.Items.Add("Verificar atualizações", null, (_, _) => { Open(); window.OpenSettingsAndCheckUpdates(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Sair", null, (_, _) => { exiting = true; app.Shutdown(); });
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
            using var tray = new Forms.NotifyIcon
            {
                Icon = icon ?? System.Drawing.SystemIcons.Application,
                Text = "TelaFlow",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += (_, _) => Open();
            using var lifetime = new CancellationTokenSource();
            app.Exit += (_, _) => lifetime.Cancel();
            void Notice(string message)
            {
                window.UpdateMessage(message);
                tray.ShowBalloonTip(6000, "TelaFlow", message, Forms.ToolTipIcon.Info);
            }
            var listener = ThreadPool.RegisterWaitForSingleObject(show,
                (_, _) => app.Dispatcher.BeginInvoke((Action)Open), null, Timeout.Infinite, false);
            if (!args.Contains("--tray")) Open();
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                window.ConfigureUpdater(Notice, () => { exiting = true; app.Shutdown(); }, lifetime.Token);
                AutoUpdate.Confirm(args, Notice);
                _ = AutoUpdate.Watch(window, Notice, lifetime.Token);
            }));
            app.Run();
            listener.Unregister(null);
        }
        catch (Exception error)
        {
            if (args.FirstOrDefault() == "--updated") { Environment.ExitCode = 1; return; }
            MessageBox.Show($"Falha ao abrir o TelaFlow. {error.Message}\n\nConfiguração em %LOCALAPPDATA%\\TelaFlow.",
                "TelaFlow", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
