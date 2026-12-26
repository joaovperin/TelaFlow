using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TelaFlow;

internal static class FancyZones
{
    internal static async Task<string> Apply(Profile profile, Display[] displays, CancellationToken token)
    {
        var requested = profile.Screens.Where(s => !string.IsNullOrWhiteSpace(s.Layout)).ToList();
        if (requested.Count == 0) return "";
        try
        {
            var cli = LocateCli();
            if (cli == null) return " · CLI do FancyZones ausente ou inativa";
            var output = await Run(cli, token, "get-monitors");
            foreach (var screen in requested)
            {
                var display = displays.Single(d => d.Id.Equals(screen.Id, StringComparison.OrdinalIgnoreCase));
                var number = FindMonitor(output, display);
                if (number == null || !displays.SequenceEqual(Desktop.Displays()))
                    return $" · Confira a identificação de {screen.Name} no FancyZones";
                var layout = screen.Layout.Trim();
                if (Guid.TryParse(layout, out Guid uuid)) layout = uuid.ToString();
                if (!Regex.IsMatch(layout, @"^[a-zA-Z0-9][a-zA-Z0-9 _-]{0,99}$"))
                    return " · Nome de layout inválido";
                await Run(cli, token, "set-layout", layout, "--monitor", number);
            }
            return " · FancyZones aplicado";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (TimeoutException) { return " · FancyZones sem resposta"; }
        catch (Exception) { return " · Confira o layout e a execução do FancyZones"; }
    }

    // The 1-based CLI index is the heading, NOT the 'Monitor Number' property or GDI display suffix.
    internal static string? FindMonitor(string output, Display display)
    {
        string[] id = display.Id.Split(':', 2);
        var matches = new List<string>();
        foreach (Match block in Regex.Matches(output.Replace("\r", ""),
            @"(?ms)^Monitor ([1-9]\d*):[ \t]*\n(.*?)(?=^Monitor \d+:|\z)"))
        {
            var body = block.Groups[2].Value;
            string Field(string key) => Regex.Match(body, $@"(?m)^[ \t]*{key}:[ \t]*(.*)$").Groups[1].Value.Trim();
            if (!Field("Monitor").Equals(id[0], StringComparison.OrdinalIgnoreCase)) continue;
            if (id.Length == 2 && !Field("Monitor Instance").Equals(id[1], StringComparison.OrdinalIgnoreCase)) continue;
            if (Field("Resolution") != $"{display.Width}x{display.Height}") continue;
            matches.Add(block.Groups[1].Value);
        }
        return matches.Count == 1 ? matches[0] : null;
    }

    internal static string InstallationStatus(bool installed, bool active, bool cli) =>
        !installed ? "PowerToys não encontrado" :
        !active ? "PowerToys instalado · Abra o PowerToys e ative o FancyZones" :
        !cli ? "PowerToys instalado · CLI ausente. Atualize o PowerToys" :
        "PowerToys instalado · FancyZones ativo";

    internal static async Task<(bool Ready, string Message)> CheckInstallation()
    {
        try
        {
            bool Running(string name)
            {
                var processes = Process.GetProcessesByName(name);
                foreach (var process in processes) process.Dispose();
                return processes.Length > 0;
            }
            var active = Running("PowerToys.FancyZones");
            var installed = active || Running("PowerToys") ||
                new[] { Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ProgramFiles }
                    .Any(root => File.Exists(Path.Combine(Environment.GetFolderPath(root), "PowerToys", "PowerToys.exe")));
            var cli = active ? LocateCli() : null;
            var status = InstallationStatus(installed, active, cli != null);
            if (cli == null) return (false, status);
            var output = await Run(cli, CancellationToken.None, "get-monitors");
            var screens = Desktop.Displays();
            if (screens.Length == 0 || screens.Any(d => FindMonitor(output, d) == null))
                return (false, "PowerToys instalado · Confira as telas no FancyZones");
            return (true, status + (screens.Length == 1 ? " · 1 tela" : $" · {screens.Length} telas"));
        }
        catch (TimeoutException) { return (false, "PowerToys instalado · FancyZones sem resposta"); }
        catch (Exception) { return (false, "Não foi possível verificar o FancyZones. Tente novamente."); }
    }

    private static string? LocateCli()
    {
        // Bind only to the running FancyZones installation, never a file in the working directory.
        foreach (var process in Process.GetProcessesByName("PowerToys.FancyZones"))
        {
            using (process)
            {
                var folder = Path.GetDirectoryName(process.MainModule?.FileName);
                if (folder == null) continue;
                foreach (var dir in new[] { Path.Combine(folder, "bin"), folder })
                {
                    var path = Path.Combine(dir, "PowerToys.FancyZones.CLI.exe");
                    if (File.Exists(path)) return path;
                }
            }
        }
        return null;
    }

    private static async Task<string> Run(string cli, CancellationToken token, params string[] args)
    {
        var start = new ProcessStartInfo(cli)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(output, errors);
            if (process.ExitCode != 0) throw new IOException();
            return await output;
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            if (token.IsCancellationRequested) throw;
            throw new TimeoutException();
        }
    }
}
