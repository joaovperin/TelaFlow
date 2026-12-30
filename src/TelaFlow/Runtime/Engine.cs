using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace TelaFlow;

/// <summary>Serializes display changes, profile activation and window placement on one worker.</summary>
public sealed class Engine : IDisposable
{
    private sealed record Request(Settings Settings, bool Force);
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private volatile Request pending = new(new Settings(), false);
    private volatile string status = "Detectando telas…";
    private volatile Display[] displays = [];

    // Worker-owned state. An explicit Apply creates a new request even for identical settings.
    private Request? applied;
    private Display[]? stable;
    private readonly HashSet<(nint Handle, int Process, string Exe)> handled = [];
    private string layoutMessage = "";
    private int failures;

    public Engine()
    {
        displays = Desktop.Displays();
        worker = Task.Run(Run);
    }

    public string Status => status;
    public Display[] Displays() => [.. displays];

    public void Configure(Settings settings)
    {
        var snapshot = Profiles.Copy(settings);
        pending = new(snapshot, false);
    }

    public void Apply() => pending = new(pending.Settings, true);

    public static Profile? SelectProfile(Settings settings, Display[] displays)
    {
        var ids = displays.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ids.Count == 0 || ids.Count != displays.Length) return null;
        return settings.Profiles.FirstOrDefault(profile =>
            profile.Screens.Count > 0 &&
            (settings.Automatic ? profile.Screens.Count == ids.Count : profile.Id == settings.SelectedId) &&
            profile.Screens.Select(s => s.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == profile.Screens.Count &&
            profile.Screens.All(s => ids.Contains(s.Id)));
    }

    public static Rule? MatchRule(Settings settings, Profile profile, string exe)
    {
        var direct = profile.Rules.FirstOrDefault(r =>
            string.IsNullOrWhiteSpace(r.GroupId) &&
            string.Equals(r.Exe.Trim(), exe, StringComparison.OrdinalIgnoreCase));
        if (direct != null) return direct;
        foreach (var rule in profile.Rules)
        {
            if (string.IsNullOrWhiteSpace(rule.GroupId)) continue;
            var group = settings.Groups.FirstOrDefault(g =>
                string.Equals(g.Id, rule.GroupId, StringComparison.OrdinalIgnoreCase));
            if (group != null && group.Apps.Any(a => string.Equals(a.Trim(), exe, StringComparison.OrdinalIgnoreCase)))
                return rule;
        }
        return null;
    }

    private async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            try { await Tick(); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex) { status = $"Falha ao organizar as telas · {ex.Message}"; }
            try { await Task.Delay(800, stop.Token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task Tick()
    {
        var current = Desktop.Displays();
        if (!current.SequenceEqual(displays))
        {
            displays = current;
            stable = null;
            status = "Detectando mudança de telas…";
            return;
        }

        var request = pending;
        var settings = request.Settings;
        var profile = SelectProfile(settings, current);
        bool once = request.Force && !ReferenceEquals(applied, request);
        if (!settings.Enabled && !once)
        {
            if (!ReferenceEquals(applied, request) || stable == null)
                status = profile == null ? "Pausado · Sem perfil compatível" : $"Pausado · {profile.Name}";
            stable = current;
            return;
        }

        if (profile == null)
        {
            status = "Nenhum perfil compatível com as telas ativas";
            applied = request;
            stable = null;
            return;
        }

        if (stable == null || !ReferenceEquals(applied, request))
        {
            status = $"Aplicando · {profile.Name}";
            layoutMessage = await FancyZones.Apply(profile, current, stop.Token);
            // A CLI call can take seconds. Never move windows based on stale coordinates.
            if (!ReferenceEquals(pending, request) || !current.SequenceEqual(Desktop.Displays())) return;
            handled.Clear();
            failures = 0;
            stable = current;
            applied = request;
        }

        // A minimized or temporarily hidden window should not lose its user's manual placement.
        handled.RemoveWhere(item => !IsWindow(item.Handle));
        foreach (var window in Desktop.Windows())
        {
            if (stop.IsCancellationRequested || !ReferenceEquals(pending, request)) return;
            if (!handled.Add((window.Handle, window.ProcessId, window.Exe))) continue;
            var rule = MatchRule(settings, profile, window.Exe);
            var target = rule?.Target ?? profile.DefaultTarget;
            if (string.IsNullOrWhiteSpace(target)) continue;
            var display = current.FirstOrDefault(d => string.Equals(d.Id, target, StringComparison.OrdinalIgnoreCase));
            if (display == null || !Desktop.Place(window, display, rule?.Position ?? "keep")) failures++;
        }

        var mode = settings.Enabled ? "Ativo" : "Aplicado · Pausado";
        status = $"{mode} · {profile.Name}{layoutMessage}" + (failures == 0 ? "" : $" · Falhas ao mover: {failures}");
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint handle);

    public void Dispose()
    {
        if (stop.IsCancellationRequested) return;
        stop.Cancel();
        if (worker.Wait(1500)) stop.Dispose();
    }
}
