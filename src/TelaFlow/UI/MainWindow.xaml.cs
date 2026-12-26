using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace TelaFlow;

public partial class MainWindow : Window
{
    readonly IController controller;
    readonly Settings draft;
    string baseline = "";
    string Snapshot() => System.Text.Json.JsonSerializer.Serialize(new
    {
        draft.Profiles, Startup.IsChecked, Enabled = EnabledSwitch.IsChecked, Mode.SelectedIndex,
        Selected = Mode.SelectedIndex == 1 ? current.Id : ""
    });
    internal bool Editing => !IsEnabled || System.Windows.Application.Current.Windows.Count > 1 || Snapshot() != baseline;
    internal void UpdateMessage(string message) => UpdateStatus.Text = message;
    readonly Dictionary<string, string> known = new();
    Dictionary<string, string> layouts = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    Profile current = null!;
    bool drawing;
    string lastDevices = "";
    DateTime feedbackUntil;
    static readonly Dictionary<string, string> Positions = new()
    {
        ["keep"] = "Manter tamanho",
        ["max"] = "Maximizar",
        ["left"] = "Metade esquerda",
        ["right"] = "Metade direita",
        ["top"] = "Metade superior",
        ["bottom"] = "Metade inferior",
        ["bottom-left"] = "Canto inferior esq.",
        ["bottom-right"] = "Canto inferior dir."
    };

    public MainWindow(IController controller)
    {
        this.controller = controller;
        draft = controller.Draft();
        InitializeComponent();
        VersionLabel.Text = "v" + typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        Loaded += CheckPowerToys;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        foreach (var screen in draft.Profiles.SelectMany(p => p.Screens)) known[screen.Id] = screen.Name;
        EnabledSwitch.IsChecked = draft.Enabled;
        Startup.IsChecked = draft.StartOnLogin;
        Mode.ItemsSource = new[] { "Automática", "Manual" };
        Mode.SelectedIndex = draft.Automatic ? 0 : 1;
        Sidebar.ItemsSource = draft.Profiles;
        Select(draft.Profiles.FirstOrDefault(p => p.Id == draft.SelectedId) ?? draft.Profiles.First());
        AddTip("01", "Escolha um perfil", "Selecione um perfil na lateral ou crie um novo. No modo automático, o primeiro perfil com as mesmas telas ativas será usado.");
        AddTip("02", "Escolha os aplicativos", "Em Nova regra, use a pasta para escolher um processo aberto ou procurar um arquivo .exe. Defina o monitor e a posição da janela.");
        AddTip("03", "Teste antes de automatizar", "Com a automação desligada, clique em Salvar e aplicar para testar uma vez. Depois, ative Automação e salve para organizar novas janelas.");
        ShowHome(this, new RoutedEventArgs());
        baseline = Snapshot();
        timer.Tick += (_, _) => RefreshState();
        IsVisibleChanged += (_, _) => { timer.IsEnabled = IsVisible; if (IsVisible) RefreshState(); };
    }

    void AddTip(string index, string title, string body)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 17) };
        row.Children.Add(new TextBlock { Text = index, Width = 38, Foreground = (Brush)FindResource("Mint"), FontWeight = FontWeights.SemiBold });
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 15 });
        content.Children.Add(new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, LineHeight = 20,
            Margin = new Thickness(0, 4, 0, 0), Foreground = (Brush)FindResource("Muted") });
        row.Children.Add(content);
        Tips.Children.Add(row);
    }

    void ShowHome(object sender, RoutedEventArgs e)
    {
        Sidebar.SelectedIndex = -1;
        Editor.Visibility = Visibility.Collapsed;
        Home.Visibility = Visibility.Visible;
        HomeButton.Background = Brush("#143436");
        HomeButton.Foreground = (Brush)FindResource("Mint");
        Home.ScrollToTop();
        RefreshState();
    }

    void ResumeProfile(object sender, RoutedEventArgs e) => Select(current);

    async void CheckPowerToys(object sender, RoutedEventArgs e)
    {
        if (!CheckButton.IsEnabled) return;
        CheckButton.IsEnabled = false;
        PowerStatus.Text = "Verificando PowerToys…";
        PowerStatus.Foreground = (Brush)FindResource("Muted");
        var result = await System.Threading.Tasks.Task.Run(FancyZones.CheckInstallation);
        layouts = await System.Threading.Tasks.Task.Run(FancyZones.Layouts);
        DrawScreens(controller.Displays());
        PowerStatus.Text = result.Message;
        PowerStatus.Foreground = result.Ready ? (Brush)FindResource("Mint") : Brush("#FFCA80");
        CheckButton.IsEnabled = true;
    }

    void OpenStore(object sender, RoutedEventArgs e)
    {
        const string product = "XP89DCGQ3K6VLD";
        foreach (var uri in new[] { "ms-windows-store://pdp/?ProductId=" + product, "https://apps.microsoft.com/detail/" + product })
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true });
                return;
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
        MessageBox.Show(this, "Procure Microsoft PowerToys na Microsoft Store.", "Não foi possível abrir a loja");
    }

    void RefreshState()
    {
        StatusLine.Text = controller.Status;
        if (DateTime.UtcNow >= feedbackUntil) Feedback.Text = "";
        var active = controller.Displays();
        HomeDisplays.Text = active.Length == 0 ? "Nenhuma tela detectada" : string.Join("\n", active.Select(d => $"{d.Name}   ·   {d.Width} × {d.Height}"));
        ResumeButton.ToolTip = current.Name;
        if (lastDevices != string.Join("|", active)) DrawScreens(active);
    }

    void ModeChanged(object sender, SelectionChangedEventArgs e) =>
        ModeHint.Text = Mode.SelectedIndex == 0
            ? "Vale o primeiro perfil compatível com as telas ativas. Use as setas para mudar a prioridade."
            : "Ao salvar, o perfil selecionado será usado até você escolher outro.";

    void Select(Profile profile)
    {
        Sidebar.SelectedItem = profile;
        Sidebar.ScrollIntoView(profile);
    }

    void Pick(object sender, SelectionChangedEventArgs e)
    {
        if (Sidebar.SelectedItem is not Profile profile) return;
        Home.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
        HomeButton.Background = Brushes.Transparent;
        HomeButton.Foreground = Brushes.White;
        current = profile;
        ProfileName.Text = current.Name;
        RemoveProfile.IsEnabled = draft.Profiles.Count > 1;
        DrawScreens(controller.Displays());
        DrawRules();
        Editor.ScrollToTop();
    }

    void Rename(object sender, TextChangedEventArgs e)
    {
        if (current == null || current.Name == ProfileName.Text) return;
        current.Name = ProfileName.Text;
        Sidebar.Items.Refresh();
    }

    void Up(object sender, RoutedEventArgs e) => Move(-1);
    void Down(object sender, RoutedEventArgs e) => Move(1);
    void Move(int delta)
    {
        if (Sidebar.SelectedIndex < 0) return;
        int i = draft.Profiles.IndexOf(current);
        if (i + delta < 0 || i + delta >= draft.Profiles.Count) return;
        draft.Profiles.Move(i, i + delta);
        Select(current);
    }

    void Add(Profile p)
    {
        draft.Profiles.Add(p);
        Select(p);
        ProfileName.Focus();
        ProfileName.SelectAll();
    }

    void Create(object sender, RoutedEventArgs e) => Add(new Profile
    {
        Name = "Novo perfil",
        Screens = new(controller.Displays().Select(d => new ScreenConfig { Id = d.Id, Name = d.Name }))
    });

    void Duplicate(object sender, RoutedEventArgs e)
    {
        var copy = Profiles.Copy(draft).Profiles.Single(p => p.Id == current.Id);
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name += " (cópia)";
        Add(copy);
    }

    void Delete(object sender, RoutedEventArgs e)
    {
        if (draft.Profiles.Count > 1 && MessageBox.Show(this, $"Excluir o perfil “{current.Name}”?",
            "TelaFlow", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            draft.Profiles.Remove(current);
            Select(draft.Profiles.First());
        }
    }

    void RefreshScreens(object sender, RoutedEventArgs e) => DrawScreens(controller.Displays());

    void DrawScreens(Display[] active)
    {
        lastDevices = string.Join("|", active);
        foreach (var d in active) known[d.Id] = d.Name;
        Screens.Children.Clear();
        foreach (var (id, name) in known)
        {
            var live = active.FirstOrDefault(d => d.Id == id);
            var config = current.Screens.FirstOrDefault(s => s.Id == id);
            bool chosen = config != null;
            var body = new StackPanel();
            var card = new Border
            {
                Background = Brush("#182535"),
                BorderBrush = Brush(chosen ? "#306762" : "#2A3A50"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Margin = new Thickness(5, 0, 5, 7),
                Padding = new Thickness(15, 13, 15, 14),
                Child = body
            };
            var title = new DockPanel();
            title.Children.Add(new TextBlock
            {
                Text = "\uE7F4",
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                FontSize = 27,
                Foreground = (Brush)FindResource(chosen ? "Mint" : "Muted"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            });
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock
            {
                Text = live == null ? "Desconectado" : $"{live.Width} × {live.Height}  ·  {(live.Primary ? "Principal" : "Ativo")}",
                FontSize = 12,
                Foreground = (Brush)FindResource("Muted")
            });
            title.Children.Add(info);
            var toggle = new CheckBox { Content = title, IsChecked = chosen, ToolTip = id };
            toggle.Click += (_, _) =>
            {
                if (config == null) current.Screens.Add(new ScreenConfig { Id = id, Name = name });
                else
                {
                    if (current.DefaultTarget == id || current.Rules.Any(r => r.Target == id))
                    {
                        if (MessageBox.Show(this, "As regras desta tela passarão a ignorar os aplicativos. Continuar?",
                            "Remover tela do perfil", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                        { toggle.IsChecked = true; return; }
                    }
                    current.Screens.Remove(config);
                    if (current.DefaultTarget == id) current.DefaultTarget = "";
                    foreach (var rule in current.Rules.Where(r => r.Target == id)) rule.Target = "";
                }
                DrawScreens(controller.Displays());
                DrawRules();
            };
            body.Children.Add(toggle);
            var field = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            field.Children.Add(new TextBlock
            {
                Text = "FancyZones",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("Muted"),
                Margin = new Thickness(0, 0, 10, 0)
            });
            var layout = new ComboBox { IsEnabled = chosen, Opacity = chosen ? 1 : .38 };
            var choices = new Dictionary<string, string> { [""] = "Manter layout atual" };
            foreach (var pair in layouts) choices[pair.Key] = pair.Value;
            var saved = config?.Layout ?? "";
            if (Guid.TryParse(saved, out var uuid)) saved = uuid.ToString();
            var selected = choices.Keys.FirstOrDefault(k => k.Equals(saved, StringComparison.OrdinalIgnoreCase)) ?? saved;
            if (!choices.ContainsKey(selected)) choices[selected] = "Layout salvo (indisponível)";
            Options(layout, choices, selected);
            layout.ToolTip = choices[selected];
            if (config != null) layout.SelectionChanged += (_, _) =>
            {
                if (layout.SelectedValue is string key) { config.Layout = key; layout.ToolTip = choices[key]; }
            };
            field.Children.Add(layout);
            body.Children.Add(field);
            Screens.Children.Add(card);
        }
    }

    static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    Dictionary<string, string> Targets(string blank)
    {
        var targets = new Dictionary<string, string> { [""] = blank };
        foreach (var s in current.Screens) targets[s.Id] = s.Name;
        return targets;
    }

    sealed record Choice(string Key, string Value)
    {
        public override string ToString() => Value;
    }

    static void Options(ComboBox combo, Dictionary<string, string> choices, string key)
    {
        TextSearch.SetTextPath(combo, "Value");
        combo.SelectedValuePath = "Key";
        combo.ItemsSource = choices.Select(pair => new Choice(pair.Key, pair.Value)).ToArray();
        combo.SelectedValue = key;
    }

    void DefaultChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!drawing && DefaultTarget.SelectedValue is string id) current.DefaultTarget = id;
    }

    void AddRule(object sender, RoutedEventArgs e)
    {
        var rule = new Rule { Target = current.Screens.LastOrDefault()?.Id ?? "" };
        current.Rules.Add(rule);
        DrawRules();
        Editor.ScrollToBottom();
    }

    void DrawRules()
    {
        drawing = true;
        Options(DefaultTarget, Targets("Não mover"), current.DefaultTarget);
        Rules.Children.Clear();
        foreach (var rule in current.Rules)
        {
            var field = Row(rule);
            if (rule.Exe.Length == 0) field.Focus();
        }
        drawing = false;
    }

    TextBox Row(Rule rule)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        for (int i = 0; i < 3; i++) row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions[0].Width = new GridLength(1.35, GridUnitType.Star);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        var app = new TextBox { Text = rule.Exe, ToolTip = "Nome do processo, ex. firefox.exe" };
        app.TextChanged += (_, _) => rule.Exe = app.Text;
        var target = new ComboBox();
        var position = new ComboBox { IsEnabled = rule.Target != "" };
        Options(target, Targets("Ignorar"), rule.Target);
        Options(position, Positions, rule.Position);
        target.SelectionChanged += (_, _) =>
        {
            if (target.SelectedValue is string id) { rule.Target = id; position.IsEnabled = id != ""; }
        };
        position.SelectionChanged += (_, _) =>
        {
            if (position.SelectedValue is string value) rule.Position = value;
        };
        Button ActionButton(string glyph, string description, Action click)
        {
            var button = new Button { Style = (Style)FindResource("Icon"), Content = glyph, ToolTip = description,
                Padding = new Thickness(6), Width = 32, FontSize = 15 };
            System.Windows.Automation.AutomationProperties.SetName(button, description);
            button.Click += (_, _) => click();
            return button;
        }
        var source = new DockPanel();
        var browse = ActionButton("\uE8B7", "Escolher processo ou procurar executável", () =>
        {
            var dialog = new AppPicker { Owner = this };
            if (dialog.ShowDialog() == true) app.Text = dialog.SelectedExe;
        });
        DockPanel.SetDock(browse, Dock.Right);
        source.Children.Add(browse);
        source.Children.Add(app);
        void Shift(int delta)
        {
            int i = current.Rules.IndexOf(rule);
            if (i + delta < 0 || i + delta >= current.Rules.Count) return;
            current.Rules.Move(i, i + delta);
            DrawRules();
            ((FrameworkElement)Rules.Children[i + delta]).BringIntoView();
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(ActionButton("\uE74A", "Subir regra", () => Shift(-1)));
        actions.Children.Add(ActionButton("\uE74B", "Descer regra", () => Shift(1)));
        actions.Children[0].IsEnabled = current.Rules.IndexOf(rule) > 0;
        actions.Children[1].IsEnabled = current.Rules.IndexOf(rule) < current.Rules.Count - 1;
        actions.Children.Add(ActionButton("\uE711", "Excluir regra", () => { current.Rules.Remove(rule); DrawRules(); }));
        foreach (FrameworkElement item in new FrameworkElement[] { source, target, position, actions })
        {
            if (item != actions) item.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(item, row.Children.Count);
            row.Children.Add(item);
        }
        Rules.Children.Add(row);
        return app;
    }

    void SaveOnly(object sender, RoutedEventArgs e) => Save(false);
    void ApplyNow(object sender, RoutedEventArgs e) => Save(true);

    void Save(bool apply)
    {
        try
        {
            draft.StartOnLogin = Startup.IsChecked == true;
            draft.Enabled = EnabledSwitch.IsChecked == true;
            draft.Automatic = Mode.SelectedIndex == 0;
            draft.SelectedId = current.Id;
            controller.Save(Profiles.Copy(draft));
            baseline = Snapshot();
            if (apply) controller.Apply();
            Feedback.Text = apply ? "Configuração salva • Aplicação solicitada" : "Configuração salva";
            feedbackUntil = DateTime.UtcNow.AddSeconds(4);
            RefreshState();
        }
        catch (Exception ex)
        {
            Feedback.Text = "";
            MessageBox.Show(this, ex.Message, "TelaFlow", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
