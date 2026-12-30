using System.Text.Json;
using System.Text.RegularExpressions;

namespace TelaFlow;

public static class Profiles
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };
    public static Settings Copy(Settings data) => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(data))!;

    public static ObservableCollection<AppGroup> DefaultGroups() => new()
    {
        new AppGroup { Name = "Social", Apps = new(["WhatsApp.Root.exe", "WhatsApp.exe", "Discord.exe", "Fluxxer.exe"]) },
        new AppGroup { Name = "Navegadores", Apps = new(["chrome.exe", "firefox.exe", "msedge.exe"]) },
        new AppGroup { Name = "IDEs", Apps = new(["idea64.exe", "Code.exe", "orca.exe"]) },
        new AppGroup { Name = "Jogos", Apps = new(["GTA5.exe", "steam.exe", "EpicGamesLauncher.exe"]) }
    };

    public static Settings Create(Display[] displays)
    {
        var settings = new Settings { Groups = DefaultGroups() };
        var known = new[] {
            new Display("AUS32E0", "ASUS VG32VQ1B", "", true, 0, 0, 2560, 1440),
            new Display("DELA1C4", "DELL P2422H", "", false, 2560, 0, 1920, 1080)
        };
        var screens = displays.Length == 0 || displays.All(d => known.Any(x => x.Id == d.Id))
            ? known : displays.OrderByDescending(d => d.Primary).ToArray();
        var browsers = settings.Groups.First(g => g.Name == "Navegadores").Id;
        var social = settings.Groups.First(g => g.Name == "Social").Id;

        void Add(string name, Display[] monitors)
        {
            var profile = new Profile { Name = name };
            foreach (var screen in monitors)
                profile.Screens.Add(new() { Id = screen.Id, Name = screen.Name });
            profile.Rules.Add(new Rule { GroupId = browsers, Target = monitors.Last().Id });
            profile.Rules.Add(new Rule { GroupId = social, Target = monitors.Last().Id });
            profile.Rules.Add(new Rule { Exe = "Spotify.exe", Target = monitors.Last().Id });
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
        settings.Groups ??= new();
        var groupIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in settings.Groups)
        {
            if (group is null || string.IsNullOrWhiteSpace(group.Id) || !groupIds.Add(group.Id))
                throw new InvalidDataException("Use identificadores únicos para os grupos de aplicativos.");
            group.Name = group.Name.Trim();
            if (string.IsNullOrWhiteSpace(group.Name))
                throw new InvalidDataException("Informe o nome de todos os grupos de aplicativos.");
            group.Apps ??= new();
            var groupApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < group.Apps.Count; i++)
            {
                var exe = (group.Apps[i] ?? "").Trim();
                if (exe.Length == 0 || exe.IndexOfAny(Path.GetInvalidFileNameChars()) != -1)
                    throw new InvalidDataException($"Grupo “{group.Name}” — informe apenas o nome do executável.");
                if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
                if (!groupApps.Add(exe))
                    throw new InvalidDataException($"Grupo “{group.Name}” — há dois registros para {exe}.");
                group.Apps[i] = exe;
            }
        }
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
            var usedGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in p.Rules)
            {
                rule.GroupId = (rule.GroupId ?? "").Trim();
                if (rule.GroupId.Length > 0)
                {
                    rule.Exe = "";
                    Check(groupIds.Contains(rule.GroupId), "grupo de aplicativos não encontrado.");
                    var groupName = settings.Groups.First(g => g.Id.Equals(rule.GroupId, StringComparison.OrdinalIgnoreCase)).Name;
                    Check(usedGroups.Add(rule.GroupId), $"há duas regras para o grupo {groupName}.");
                    Check(string.IsNullOrEmpty(rule.Target) || ids.Contains(rule.Target), $"confira o destino do grupo {groupName}.");
                }
                else
                {
                    rule.Exe = (rule.Exe ?? "").Trim();
                    Check(rule.Exe.Length > 0 && rule.Exe.IndexOfAny(Path.GetInvalidFileNameChars()) == -1,
                          "informe apenas o nome do executável.");
                    if (!rule.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) rule.Exe += ".exe";
                    Check(apps.Add(rule.Exe), $"há duas regras para {rule.Exe}.");
                    Check(string.IsNullOrEmpty(rule.Target) || ids.Contains(rule.Target), $"confira o destino de {rule.Exe}.");
                }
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
