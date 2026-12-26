using System.Text.Json;
using System.Text.RegularExpressions;

namespace TelaFlow;

public static class Profiles
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };
    public static Settings Copy(Settings data) => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(data))!;

    public static Settings Create(Display[] displays)
    {
        var settings = new Settings();
        var known = new[] {
            new Display("AUS32E0", "ASUS VG32VQ1B", "", true, 0, 0, 2560, 1440),
            new Display("DELA1C4", "DELL P2422H", "", false, 2560, 0, 1920, 1080)
        };
        var screens = displays.Length == 0 || displays.All(d => known.Any(x => x.Id == d.Id))
            ? known : displays.OrderByDescending(d => d.Primary).ToArray();

        void Add(string name, Display[] monitors)
        {
            var profile = new Profile { Name = name };
            foreach (var screen in monitors)
                profile.Screens.Add(new() { Id = screen.Id, Name = screen.Name });
            foreach (var exe in new[] { "firefox.exe", "chrome.exe", "msedge.exe", "WhatsApp.Root.exe",
                         "WhatsApp.exe", "Spotify.exe", "Discord.exe" })
                profile.Rules.Add(new Rule { Exe = exe, Target = monitors.Last().Id });
            settings.Profiles.Add(profile);
            if (monitors.Select(d => d.Id).ToHashSet().SetEquals(displays.Select(d => d.Id)))
                settings.SelectedId = profile.Id;
        }
        if (screens.Length > 1) Add("Jogos e aplicativos", screens);
        foreach (var screen in screens) Add("Só " + screen.Name, [screen]);
        if (settings.SelectedId == "") settings.SelectedId = settings.Profiles.First().Id;
        return settings;
    }

    public static void Validate(Settings settings)
    {
        if (settings.Profiles is not { Count: > 0 } || settings.Profiles.Any(p => p is null || string.IsNullOrWhiteSpace(p.Id)) ||
            settings.Profiles.DistinctBy(p => p.Id).Count() != settings.Profiles.Count)
            throw new InvalidDataException("Mantenha ao menos um perfil e use identificadores únicos.");
        if (!settings.Automatic && !settings.Profiles.Any(p => p.Id == settings.SelectedId))
            throw new InvalidDataException("Escolha o perfil manual.");
        foreach (var p in settings.Profiles)
        {
            void Check(bool valid, string message)
            {
                if (!valid) throw new InvalidDataException($"Perfil “{p.Name}” — {message}");
            }
            Check(!string.IsNullOrWhiteSpace(p.Name), "informe o nome.");
            Check(p.Screens.Count > 0, "selecione pelo menos um monitor.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var screen in p.Screens)
            {
                Check(!string.IsNullOrWhiteSpace(screen.Id) && ids.Add(screen.Id), "confira os monitores.");
                screen.Layout = screen.Layout.Trim();
                Check(screen.Layout == "" || Guid.TryParse(screen.Layout, out _) ||
                      Regex.IsMatch(screen.Layout, @"^[a-zA-Z][a-zA-Z0-9-]{0,48}$"), "use o nome de um modelo ou UUID do FancyZones.");
            }
            Check(string.IsNullOrEmpty(p.DefaultTarget) || ids.Contains(p.DefaultTarget), "confira o monitor padrão.");
            var apps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in p.Rules)
            {
                rule.Exe = rule.Exe.Trim();
                Check(rule.Exe.Length > 0 && rule.Exe.IndexOfAny(Path.GetInvalidFileNameChars()) == -1,
                      "informe apenas o nome do executável.");
                if (!rule.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) rule.Exe += ".exe";
                Check(apps.Add(rule.Exe), $"há duas regras para {rule.Exe}.");
                Check(string.IsNullOrEmpty(rule.Target) || ids.Contains(rule.Target), $"confira o destino de {rule.Exe}.");
                Check(rule.Position is "keep" or "max" or "left" or "right" or "top" or "bottom" or "bottom-left" or "bottom-right",
                      "posição desconhecida.");
            }
        }
    }

    public static Settings Read(string path, Display[] displays)
    {
        if (!File.Exists(path)) return Create(displays);
        var result = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Arquivo vazio.");
        Validate(result);
        return result;
    }

    public static void Write(string path, Settings data)
    {
        Validate(data);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(data, Format));
        if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
        else File.Move(temp, path);
    }
}
