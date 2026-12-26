using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace TelaFlow;

internal static class AutoUpdate
{
    internal static readonly Version Current = Version.Parse(typeof(AutoUpdate).Assembly.GetName().Version!.ToString(3));
    private const string Stage = ".telaflow-update";
    private const string Product = "TelaFlow.exe";
    private static string Self => Environment.ProcessPath!;
    private static string Event(string id) => @"Local\TelaFlow.Update." + id;
    private static string Dir => Path.Combine(AppContext.BaseDirectory, Stage);

    public static async Task Watch(MainWindow window, Action<string> notice, Action quit, CancellationToken token)
    {
        // Only self-contained single-file distributions participate.
        if (!IsBundled() ||
            !Path.GetFileName(Self).Equals(Product, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(8), token);
            while (!token.IsCancellationRequested)
            {
                UpdatePackage? package = null;
                try
                {
                    var marker = Path.Combine(Dir, "failed-version");
                    if (Directory.Exists(Dir))
                    {
                        if (File.GetAttributes(Dir).HasFlag(FileAttributes.ReparsePoint))
                            throw new IOException("Diretório de atualização redirecionado.");
                        foreach (var file in Directory.EnumerateFiles(Dir, "TelaFlow-*.exe"))
                            if (IsPackage(Path.GetFileName(file))) TryDelete(file);
                    }
                    var floor = Current;
                    if (File.Exists(marker) && Version.TryParse(File.ReadAllText(marker), out var failed) && failed > floor)
                        floor = failed;
                    package = await ReleaseClient.DownloadAsync(floor, Dir, token);
                    if (package != null)
                    {
                        if (window.Editing) notice($"Versão {package.Version} pronta. Aguardando o fim da edição.");
                        while (window.Editing) await Task.Delay(2000, token);
                        notice($"Atualizando para a versão {package.Version}. O TelaFlow vai reiniciar.");
                        await Task.Delay(4500, token);
                        await StartInstaller(package, window, token);
                        quit();
                        return;
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    window.UpdateMessage("Não foi possível atualizar agora. Nova verificação em 6 horas.");
                    if (package != null) TryDelete(package.Path);
                }
                await Task.Delay(TimeSpan.FromHours(6), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private static bool IsBundled()
    {
#pragma warning disable IL3000 // Assembly.Location is empty by design in the single-file build.
        return typeof(AutoUpdate).Assembly.Location.Length == 0;
#pragma warning restore IL3000
    }

    private static bool IsPackage(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name, @"\ATelaFlow-[a-f0-9]{32}\.exe\z");

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static Process Start(string path, params string[] args)
    {
        var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException("Inicialização indisponível");
    }

    private static async Task StartInstaller(UpdatePackage package, MainWindow window, CancellationToken token)
    {
        using var input = File.OpenRead(package.Path);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(input, token));
        if (actual != package.Sha256) throw new InvalidDataException();
        while (window.Editing) await Task.Delay(2000, token);
        var id = Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id));
        using var go = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id + ".go"));
        using var helper = Start(package.Path, "--install", Environment.ProcessId.ToString(), id,
            window.IsVisible ? "--show" : "--tray");
        if (!await Task.Run(() => ready.WaitOne(30000), token)) throw new TimeoutException();
        token.ThrowIfCancellationRequested();
        if (window.Editing) throw new OperationCanceledException();
        go.Set();
    }

    // The verified new binary runs from a sibling staging folder. Neither the
    // destination nor the replacement file is supplied by the command line.
    public static void Install(string[] args)
    {
        if (args.Length != 4 || !int.TryParse(args[1], out var pid) || !Guid.TryParseExact(args[2], "N", out _)) return;
        var dir = new DirectoryInfo(Path.GetDirectoryName(Self)!);
        if (dir.Name != Stage || dir.Parent == null || dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
        var target = Path.Combine(dir.Parent.FullName, Product);
        var backup = Path.Combine(dir.FullName, "previous.exe");
        var candidate = Self + ".new";
        var marker = Path.Combine(dir.FullName, "failed-version");
        var id = args[2];
        bool replaced = false, stopped = false;
        try
        {
            using var parent = Process.GetProcessById(pid);
            if (!target.Equals(parent.MainModule?.FileName, StringComparison.OrdinalIgnoreCase)) return;
            using var ready = EventWaitHandle.OpenExisting(Event(id));
            using var go = EventWaitHandle.OpenExisting(Event(id + ".go"));
            File.Copy(Self, candidate);
            ready.Set();
            if (!go.WaitOne(30000) || !parent.WaitForExit(30000)) return;
            stopped = true;
            using var booted = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id + ".boot"));
            File.Replace(candidate, target, backup);
            replaced = true;
            using var child = Start(target, "--updated", id, args[3], Path.GetFileName(Self));
            for (int i = 0; i < 240; i++)
            {
                if (booted.WaitOne(250)) { TryDelete(marker); return; }
                if (child.HasExited) throw new IOException("Falha ao iniciar a atualização");
            }
            // A slow but running application must never be forcibly terminated.
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            if (!stopped) return;
            try
            {
                if (replaced) File.Replace(backup, target, null);
                try { File.WriteAllText(marker, Current.ToString()); } catch (IOException) { }
                using var restored = Start(target, "--restored", args[3]);
            }
            catch (Exception failure) { Debug.WriteLine(failure); }
        }
        finally { TryDelete(candidate); }
    }

    internal static void Confirm(string[] args, Action<string> notice)
    {
        if (args.FirstOrDefault() == "--restored")
            notice("A atualização falhou. A versão anterior continua em uso.");
        if (args.Length != 4 || args[0] != "--updated" || !Guid.TryParseExact(args[1], "N", out _)) return;
        if (EventWaitHandle.TryOpenExisting(Event(args[1] + ".boot"), out var booted))
        {
            using (booted) booted.Set();
            notice($"TelaFlow atualizado para a versão {Current}.");
            var name = args[3];
            if (IsPackage(name))
                _ = Task.Run(async () => { await Task.Delay(4000); TryDelete(Path.Combine(Dir, name)); });
        }
    }
}
