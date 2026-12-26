using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace TelaFlow;

public partial class AppPicker : Window
{
    internal sealed record Entry(string Name, bool HasWindow, BitmapSource AppIcon)
    {
        public string Status => HasWindow ? "Com janela" : "Em segundo plano";
    }

    private Entry[] entries = [];
    public string SelectedExe { get; private set; } = "";

    public AppPicker()
    {
        InitializeComponent();
        Scope.ItemsSource = new[] { "Todos", "Só abertos", "Segundo plano" };
        Scope.SelectedIndex = 1;
        Scope.SelectionChanged += Filter;
    }

    private static BitmapSource ReadIcon(System.Drawing.Icon icon)
    {
        var image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        image.Freeze();
        return image;
    }

    private static BitmapSource GetAppIcon(string? path, BitmapSource fallback)
    {
        if (string.IsNullOrEmpty(path)) return fallback;
        try
        {
            using var icon = System.Drawing.Icon.ExtractIcon(path, 0, 32);
            if (icon != null) return ReadIcon(icon);
        }
        catch (Exception e) when (e is Win32Exception or IOException or ArgumentException or
            UnauthorizedAccessException or NotSupportedException or System.Runtime.InteropServices.ExternalException)
        {
            // O executável pode ter sido removido ou estar inacessível.
        }
        return fallback;
    }

    private static Entry[] Enumerate()
    {
        var names = new Dictionary<string, (bool HasWindow, string? Path)>(StringComparer.OrdinalIgnoreCase);
        using var self = Process.GetCurrentProcess();
        var session = self.SessionId;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == self.Id || process.SessionId != session) continue;
                    var name = process.ProcessName + ".exe";
                    var previous = names.GetValueOrDefault(name);
                    var hasWindow = previous.HasWindow || process.MainWindowHandle != 0;
                    names[name] = (hasWindow, previous.Path);
                    if (previous.Path == null || (hasWindow && !previous.HasWindow))
                        names[name] = (hasWindow, process.MainModule?.FileName ?? previous.Path);
                }
                catch (Exception e) when (e is InvalidOperationException or Win32Exception or NotSupportedException)
                {
                    // Processos encerrados ou protegidos podem desaparecer durante a enumeração.
                }
            }
        }
        var fallback = ReadIcon(System.Drawing.SystemIcons.Application);
        return names.Select(pair => new Entry(pair.Key, pair.Value.HasWindow, GetAppIcon(pair.Value.Path, fallback)))
            .OrderByDescending(item => item.HasWindow)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private async void LoadApps(object sender, RoutedEventArgs e)
    {
        Reload.IsEnabled = false;
        Search.Focus();
        Count.Text = "Carregando…";
        try
        {
            entries = await Task.Run(Enumerate);
            Filter(sender, e);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            Count.Text = "Falha ao listar processos";
        }
        finally { Reload.IsEnabled = true; }
    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        var query = Search.Text.Trim();
        bool? withWindow = Scope.SelectedIndex switch { 1 => true, 2 => false, _ => null };
        var matches = entries.Where(item => (withWindow == null || item.HasWindow == withWindow)
            && item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        var previous = Processes.SelectedItem as Entry;
        Processes.ItemsSource = matches;
        Processes.SelectedItem = matches.FirstOrDefault(item => item.Name == previous?.Name) ?? matches.FirstOrDefault();
        if (Processes.SelectedItem != null) Processes.ScrollIntoView(Processes.SelectedItem);
        Count.Text = matches.Length switch { 0 => "Nenhum resultado", 1 => "1 processo", _ => $"{matches.Length} processos" };
    }

    private void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down || Processes.SelectedItem == null) return;
        Processes.Focus();
        e.Handled = true;
    }

    private void Selected(object sender, RoutedEventArgs e) => Confirm.IsEnabled = Processes.SelectedItem is Entry;

    private void Choose(object sender, RoutedEventArgs e)
    {
        if (Processes.SelectedItem is not Entry entry) return;
        SelectedExe = entry.Name;
        DialogResult = true;
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Escolher executável", Filter = "Aplicativos (*.exe)|*.exe",
            CheckFileExists = true, AddToRecent = false, DefaultExt = ".exe"
        };
        if (dialog.ShowDialog(this) != true) return;
        if (!dialog.SafeFileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Escolha um arquivo .exe.", Title);
            return;
        }
        SelectedExe = dialog.SafeFileName;
        DialogResult = true;
    }
}
