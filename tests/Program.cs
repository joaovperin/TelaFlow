using System.IO;
using TelaFlow;
using System.Drawing;
using System.Windows.Media.Imaging;

internal class Program
{
    static void Check(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
        Console.WriteLine($"OK  {test}");
    }

    [STAThread]
    static void Main(string[] args)
    {
        ReleaseTests.Run();
        var config = Profiles.Create([]);
        Profiles.Validate(config);
        var a = new Display("AUS32E0", "ASUS VG32VQ1B", "DISPLAY1", true, 0, 0, 2560, 1440);
        var b = new Display("DELA1C4", "DELL P2422H", "DISPLAY2", false, 2560, 0, 1920, 1080);
        var dual = config.Profiles[0];
        Check(!config.Enabled && !config.StartOnLogin, "inicialização pausada");
        Check(Engine.SelectProfile(config, [a]) == config.Profiles[1], "só ASUS");
        Check(Engine.SelectProfile(config, [b with { Primary = true, Device = "DISPLAY1", X = 0 }]) == config.Profiles[2], "só Dell renumerado");
        Check(Engine.SelectProfile(config, [b, a]) == dual, "ordem invertida");
        Check(Engine.SelectProfile(config, []) == null && Engine.SelectProfile(config, [a, a]) == null, "sem telas ou ambíguas");
        Check(Engine.SelectProfile(config, [a, b, b with { Id = "EXTRA" }]) == null, "tela extra");
        Check(dual.Rules.All(r => r.Target == b.Id) && dual.DefaultTarget == "", "destinos no modo duplo");
        var manual = Profiles.Copy(config);
        manual.Automatic = false;
        manual.SelectedId = manual.Profiles[0].Id;
        Check(Engine.SelectProfile(manual, [a]) == null && Engine.SelectProfile(manual, [a, b]) != null, "manual compatível");
        var conflict = Profiles.Copy(config);
        var altDual = Profiles.Copy(conflict).Profiles[0];
        altDual.Id = Guid.NewGuid().ToString("N");
        altDual.Name = "Trabalho";
        conflict.Profiles.Insert(1, altDual);
        Check(Engine.SelectProfile(conflict, [a, b])?.Id == conflict.Profiles[0].Id, "conflito prioriza perfil mais acima");
        conflict.Profiles.Move(1, 0);
        Check(Engine.SelectProfile(conflict, [a, b])?.Id == altDual.Id, "reordenação muda prioridade em conflito");
        conflict.Automatic = false;
        conflict.SelectedId = conflict.Profiles[1].Id;
        Check(Engine.SelectProfile(conflict, [a, b])?.Id == conflict.Profiles[1].Id, "seleção manual vence prioridade em conflito");
        Check(MainWindow.ShouldShowPowerToysBanner(true, false, false, false), "aviso PowerToys no primeiro acesso");
        Check(!MainWindow.ShouldShowPowerToysBanner(true, true, false, false), "aviso PowerToys oculto após fechar com PowerToys pronto");
        Check(MainWindow.ShouldShowPowerToysBanner(false, true, false, false), "aviso PowerToys reaparece se desinstalar");
        Check(!MainWindow.ShouldShowPowerToysBanner(false, false, false, true), "banner oculto na tela Configurações");
        Check(!MainWindow.ShouldShowPowerToysBanner(false, false, true, false), "banner oculto ao fechar na sessão");
        Check(config.Groups.Select(g => g.Name).SequenceEqual(["Social", "Navegadores", "IDEs", "Jogos"]), "grupos iniciais pré-configurados");
        Check(Engine.MatchRule(config, dual, "firefox.exe")?.Target == b.Id, "regra por grupo resolve executável");
        Check(Engine.MatchRule(config, dual, "Discord.exe")?.Target == b.Id, "regra por grupo Social");
        var overrideConfig = Profiles.Copy(config);
        overrideConfig.Profiles[0].Rules.Add(new Rule { Exe = "firefox.exe", Target = a.Id });
        Check(Engine.MatchRule(overrideConfig, overrideConfig.Profiles[0], "firefox.exe")?.Target == a.Id, "regra individual vence regra de grupo");
        manual.Profiles[0].Rules.Add(new Rule { Exe = "SpOtIfY" });
        try { Profiles.Validate(manual); throw new Exception("duplicata aceita"); }
        catch (InvalidDataException) { Check(true, "rejeição de regras duplicadas"); }
        var dupGroup = Profiles.Copy(config);
        dupGroup.Profiles[0].Rules.Add(new Rule { GroupId = dupGroup.Groups[1].Id, Target = b.Id });
        try { Profiles.Validate(dupGroup); throw new Exception("grupo duplicado aceito"); }
        catch (InvalidDataException) { Check(true, "rejeição de grupos duplicados no perfil"); }
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Profiles.Write(file, config);
            Profiles.Write(file, config);
            Check(Profiles.Read(file, []).Profiles[0].Id == dual.Id && File.Exists(file + ".bak"), "persistência e backup");
        }
        finally { File.Delete(file); File.Delete(file + ".bak"); }
        var area = new Rectangle(-1920, 0, 1920, 1040);
        Check(Desktop.ComputeBounds("bottom-right", default, default, area) == new Rectangle(-960, 520, 960, 520), "coordenadas negativas");
        Check(Desktop.ComputeBounds("keep", new(100, 100, 2560, 1440), default, area) == area, "redução para área útil");
        var sample = "Monitor 3:\n Monitor: DELA1C4\n Resolution: 1920x1080\n";
        Check(FancyZones.FindMonitor(sample, b) == "3" && FancyZones.FindMonitor(sample + sample, b) == null, "índice do FancyZones e ambiguidade");
        Check(FancyZones.InstallationStatus(false, false, false).Contains("não encontrado"), "instalação ausente");
        Check(FancyZones.InstallationStatus(true, false, false).Contains("ative"), "FancyZones inativo");
        Check(FancyZones.InstallationStatus(true, true, false).Contains("CLI ausente"), "CLI indisponível");
        var id = Guid.NewGuid();
        var custom = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
            { ["custom-layouts"] = new[] { new { uuid = id.ToString("B"), name = "Criação" } } });
        var layouts = FancyZones.ParseLayouts($"[T3] columns\r\n[1] Test\n    UUID: {id:B}", custom);
        Check(layouts.Count == 2 && layouts[id.ToString()] == "Criação" && layouts["columns"] == "Colunas", "layouts por nome e UUID normalizado");
        Check(FancyZones.ParseLayouts("", "{").Count == 6, "modelos sem PowerToys ou JSON válido");
        if (args.Contains("--check-live"))
        {
            var live = FancyZones.CheckInstallation().GetAwaiter().GetResult();
            Check(live.Ready, live.Message);
            Check(FancyZones.Layouts().GetAwaiter().GetResult().ContainsKey("priority-grid"), "layouts locais");
        }
        if (args.Contains("--preview"))
        {
            var app = new System.Windows.Application();
            System.Threading.SynchronizationContext.SetSynchronizationContext(
                new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher));
            var window = new MainWindow(new Preview([a, b])) { Width = 1120, Height = 820, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            var check = (System.Windows.Controls.Button)window.FindName("CheckButton");
            var limit = DateTime.UtcNow.AddSeconds(10);
            while (!check.IsEnabled && DateTime.UtcNow < limit)
            {
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                System.Threading.Thread.Sleep(25);
            }
            void Render(string path)
            {
                window.UpdateLayout();
                var image = new RenderTargetBitmap(1120, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(window);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using var output = File.Create(path);
                png.Save(output);
            }
            Render("preview.png");
            var sidebar = (System.Windows.Controls.ListBox)window.FindName("Sidebar");
            Check(sidebar.SelectedIndex == -1, "início");
            Check(!window.Editing, "atualização sem rascunho");
            sidebar.SelectedIndex = 0;
            Render("preview-editor.png");
            var profile = (Profile)sidebar.SelectedItem;
            var rules = (System.Windows.Controls.StackPanel)window.FindName("Rules");
            var row = (System.Windows.Controls.Grid)rules.Children[0];
            var buttons = (System.Windows.Controls.StackPanel)row.Children[3];
            var first = profile.Rules[0];
            buttons.Children[1].RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(profile.Rules[1] == first, "descer regra");
            Check(window.Editing, "adiar atualização com edições pendentes");
            var screens = (System.Windows.Controls.Primitives.UniformGrid)window.FindName("Screens");
            var card = (System.Windows.Controls.Border)screens.Children[0];
            var field = (System.Windows.Controls.DockPanel)((System.Windows.Controls.StackPanel)card.Child).Children[1];
            var combo = (System.Windows.Controls.ComboBox)field.Children[1];
            combo.SelectedValue = "columns";
            Check(profile.Screens[0].Layout == "columns", "seleção de layout na tela");
            var picker = new AppPicker { Owner = window, ShowActivated = false, ShowInTaskbar = false };
            picker.Show();
            var reload = (System.Windows.Controls.Button)picker.FindName("Reload");
            limit = DateTime.UtcNow.AddSeconds(10);
            while (!reload.IsEnabled && DateTime.UtcNow < limit)
            {
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                System.Threading.Thread.Sleep(30);
            }
            var list = (System.Windows.Controls.ListBox)picker.FindName("Processes");
            var scope = (System.Windows.Controls.ComboBox)picker.FindName("Scope");
            var search = (System.Windows.Controls.TextBox)picker.FindName("Search");
            Check(scope.SelectedIndex == 1 && list.Items.Cast<AppPicker.Entry>().All(item => item.HasWindow), "inicia em Só abertos");
            scope.SelectedIndex = 0;
            Check(list.Items.Count > 0, "processos da sessão");
            Check(list.Items.Cast<AppPicker.Entry>().All(item => item.AppIcon.IsFrozen && item.AppIcon.PixelWidth > 0),
                "ícones disponíveis em todos os processos");
            var all = list.Items.Cast<object>().ToHashSet();
            scope.SelectedIndex = 1;
            var opened = list.Items.Cast<object>().ToHashSet();
            scope.SelectedIndex = 2;
            var background = list.Items.Cast<object>().ToHashSet();
            Check(!opened.Overlaps(background) && all.SetEquals(opened.Union(background)), "abertos e segundo plano");
            search.Text = "?:*";
            Check(list.Items.Count == 0 && list.SelectedItem == null, "busca com filtro");
            search.Text = ".EXE";
            Check(list.Items.Count == background.Count, "busca preserva filtro");
            reload.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            limit = DateTime.UtcNow.AddSeconds(10);
            while (!reload.IsEnabled && DateTime.UtcNow < limit)
            {
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                System.Threading.Thread.Sleep(30);
            }
            Check(reload.IsEnabled && scope.SelectedIndex == 2 && search.Text == ".EXE", "atualizar preserva filtro e busca");
            scope.SelectedIndex = 0;
            Check(list.Items.Count > 0, "retorno a todos");
            picker.Close();
            app.Shutdown();
        }
    }

    private sealed class Preview(Display[] screens) : IController
    {
        public Settings Draft() => Profiles.Create(screens);
        public Display[] Displays() => screens;
        public string Status => "Pausado · Jogos e aplicativos";
        public void Apply() => throw new NotSupportedException();
        public void Save(Settings settings) => throw new NotSupportedException();
    }
}
