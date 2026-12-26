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
        manual.Profiles[0].Rules.Add(new Rule { Exe = "FiReFoX" });
        try { Profiles.Validate(manual); throw new Exception("duplicata aceita"); }
        catch (InvalidDataException) { Check(true, "rejeição de regras duplicadas"); }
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
        if (args.Contains("--check-live"))
        {
            var live = FancyZones.CheckInstallation().GetAwaiter().GetResult();
            Check(live.Ready, live.Message);
        }
        if (args.Contains("--preview"))
        {
            var app = new System.Windows.Application();
            var window = new MainWindow(new Preview([a, b])) { Width = 1120, Height = 820, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            var check = (System.Windows.Controls.Button)window.FindName("CheckButton");
            var limit = DateTime.UtcNow.AddSeconds(10);
            while (!check.IsEnabled && DateTime.UtcNow < limit)
            {
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                System.Threading.Thread.Sleep(25);
            }
            window.UpdateLayout();
            var image = new RenderTargetBitmap(1120, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            image.Render(window);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using var output = File.Create("preview.png");
            png.Save(output);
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
