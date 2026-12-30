using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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
        draft.Profiles, draft.Groups, Startup.IsChecked, Enabled = EnabledSwitch.IsChecked, Mode.SelectedIndex,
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
    bool? powerToysReady;
    bool bannerClosedThisSession;
    Point? profileDragStart;
    Profile? draggedProfile;
    Border? profileDropTarget;
    Point? ruleDragStart;
    Rule? draggedRule;
    Border? ruleDropTarget;
    ReleaseInfo? availableUpdate;
    Action<string>? updateNotice;
    Action? updateQuit;
    System.Threading.CancellationToken updateToken;
    bool checkingUpdates;
    bool installingUpdate;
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
        var versionText = "v" + typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        VersionLabel.Text = versionText;
        InstalledVersionText.Text = $"Versão instalada: {versionText}";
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
        GroupsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Collapsed;
        Home.Visibility = Visibility.Visible;
        HomeButton.Background = Brush("#143436");
        HomeButton.Foreground = (Brush)FindResource("Mint");
        GroupsButton.Background = Brushes.Transparent;
        GroupsButton.Foreground = Brushes.White;
        SettingsButton.Background = Brushes.Transparent;
        SettingsButton.Foreground = Brushes.White;
        Home.ScrollToTop();
        UpdatePowerToysBanner();
        RefreshState();
    }

    void ShowGroups(object sender, RoutedEventArgs e)
    {
        Sidebar.SelectedIndex = -1;
        Home.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Collapsed;
        GroupsView.Visibility = Visibility.Visible;
        GroupsButton.Background = Brush("#143436");
        GroupsButton.Foreground = (Brush)FindResource("Mint");
        HomeButton.Background = Brushes.Transparent;
        HomeButton.Foreground = Brushes.White;
        SettingsButton.Background = Brushes.Transparent;
        SettingsButton.Foreground = Brushes.White;
        DrawGroups();
        GroupsView.ScrollToTop();
        UpdatePowerToysBanner();
        RefreshState();
    }

    void ShowSettings(object sender, RoutedEventArgs e)
    {
        Sidebar.SelectedIndex = -1;
        Home.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Collapsed;
        GroupsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Visible;
        SettingsButton.Background = Brush("#143436");
        SettingsButton.Foreground = (Brush)FindResource("Mint");
        HomeButton.Background = Brushes.Transparent;
        HomeButton.Foreground = Brushes.White;
        GroupsButton.Background = Brushes.Transparent;
        GroupsButton.Foreground = Brushes.White;
        SettingsView.ScrollToTop();
        UpdatePowerToysBanner();
        RefreshState();
    }

    internal void ConfigureUpdater(Action<string> notice, Action quit, System.Threading.CancellationToken token)
    {
        updateNotice = notice;
        updateQuit = quit;
        updateToken = token;
    }

    internal void SetAvailableUpdate(ReleaseInfo? info)
    {
        availableUpdate = info;
        if (info == null)
        {
            InstallUpdateButton.Visibility = Visibility.Collapsed;
            return;
        }
        InstallUpdateButton.Content = $"Atualizar para v{info.Version}";
        InstallUpdateButton.Visibility = Visibility.Visible;
        SettingsUpdateStatus.Text = $"Nova versão v{info.Version} disponível. Ao atualizar, o TelaFlow será baixado, validado e reiniciado.";
        SettingsUpdateStatus.Foreground = (Brush)FindResource("Mint");
        UpdateStatus.Text = $"Nova versão v{info.Version} disponível em Configurações.";
    }

    internal void OpenSettingsAndCheckUpdates()
    {
        ShowSettings(this, new RoutedEventArgs());
        CheckUpdatesClick(this, new RoutedEventArgs());
    }

    async void CheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        if (checkingUpdates || installingUpdate) return;
        checkingUpdates = true;
        CheckUpdatesButton.IsEnabled = false;
        SettingsUpdateStatus.Text = "Verificando atualizações…";
        SettingsUpdateStatus.Foreground = (Brush)FindResource("Muted");
        try
        {
            var info = await AutoUpdate.CheckAsync(updateToken);
            if (info != null) SetAvailableUpdate(info);
            else
            {
                SetAvailableUpdate(null);
                SettingsUpdateStatus.Text = $"Você já está na versão mais recente (v{AutoUpdate.Current}).";
                SettingsUpdateStatus.Foreground = (Brush)FindResource("Mint");
            }
        }
        catch (Exception ex)
        {
            SettingsUpdateStatus.Text = ReleaseClient.DescribeError(ex);
            SettingsUpdateStatus.Foreground = Brush("#FFCA80");
        }
        finally
        {
            checkingUpdates = false;
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    async void InstallUpdateClick(object sender, RoutedEventArgs e)
    {
        if (availableUpdate == null || installingUpdate || checkingUpdates) return;
        if (Editing)
        {
            SettingsUpdateStatus.Text = "Salve ou descarte as edições pendentes antes de atualizar.";
            SettingsUpdateStatus.Foreground = Brush("#FFCA80");
            return;
        }
        installingUpdate = true;
        CheckUpdatesButton.IsEnabled = false;
        InstallUpdateButton.IsEnabled = false;
        SettingsUpdateStatus.Text = $"Baixando e validando v{availableUpdate.Version}… O TelaFlow vai reiniciar ao concluir.";
        SettingsUpdateStatus.Foreground = (Brush)FindResource("Muted");
        var error = await AutoUpdate.InstallChosenAsync(
            availableUpdate, this, updateNotice ?? UpdateMessage, updateQuit ?? Close, updateToken);
        if (error != null)
        {
            SettingsUpdateStatus.Text = error;
            SettingsUpdateStatus.Foreground = Brush("#FFCA80");
            installingUpdate = false;
            CheckUpdatesButton.IsEnabled = true;
            InstallUpdateButton.IsEnabled = true;
        }
    }

    void ResumeProfile(object sender, RoutedEventArgs e) => Select(current);

    internal static bool ShouldShowPowerToysBanner(bool? ready, bool dismissed, bool closedThisSession, bool inSettings)
    {
        if (inSettings || closedThisSession) return false;
        if (ready == false) return true;
        return !dismissed;
    }

    void UpdatePowerToysBanner()
    {
        PowerToysBanner.Visibility = ShouldShowPowerToysBanner(
            powerToysReady, draft.PowerToysBannerDismissed, bannerClosedThisSession,
            SettingsView.Visibility == Visibility.Visible)
            ? Visibility.Visible : Visibility.Collapsed;
    }

    void DismissPowerToys(object sender, RoutedEventArgs e)
    {
        bannerClosedThisSession = true;
        draft.PowerToysBannerDismissed = true;
        controller.DismissPowerToysBanner();
        UpdatePowerToysBanner();
    }

    async void CheckPowerToys(object sender, RoutedEventArgs e)
    {
        if (!CheckButton.IsEnabled) return;
        CheckButton.IsEnabled = false;
        SettingsCheckButton.IsEnabled = false;
        PowerStatus.Text = "Verificando PowerToys…";
        PowerStatus.Foreground = (Brush)FindResource("Muted");
        SettingsPowerStatus.Text = PowerStatus.Text;
        SettingsPowerStatus.Foreground = PowerStatus.Foreground;
        var result = await System.Threading.Tasks.Task.Run(FancyZones.CheckInstallation);
        layouts = await System.Threading.Tasks.Task.Run(FancyZones.Layouts);
        DrawScreens(controller.Displays());
        if (powerToysReady == true && !result.Ready) bannerClosedThisSession = false;
        powerToysReady = result.Ready;
        PowerStatus.Text = result.Message;
        PowerStatus.Foreground = result.Ready ? (Brush)FindResource("Mint") : Brush("#FFCA80");
        SettingsPowerStatus.Text = PowerStatus.Text;
        SettingsPowerStatus.Foreground = PowerStatus.Foreground;
        UpdatePowerToysBanner();
        CheckButton.IsEnabled = true;
        SettingsCheckButton.IsEnabled = true;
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
            ? "Vale o primeiro perfil compatível com as telas ativas. Arraste ou use as setas para mudar a prioridade."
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
        GroupsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
        HomeButton.Background = Brushes.Transparent;
        HomeButton.Foreground = Brushes.White;
        GroupsButton.Background = Brushes.Transparent;
        GroupsButton.Foreground = Brushes.White;
        SettingsButton.Background = Brushes.Transparent;
        SettingsButton.Foreground = Brushes.White;
        current = profile;
        ProfileName.Text = current.Name;
        RemoveProfile.IsEnabled = draft.Profiles.Count > 1;
        DrawScreens(controller.Displays());
        DrawRules();
        Editor.ScrollToTop();
        UpdatePowerToysBanner();
    }

    static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    void ClearProfileDropTarget()
    {
        if (profileDropTarget == null) return;
        profileDropTarget.BorderBrush = Brushes.Transparent;
        profileDropTarget = null;
    }

    void ProfileMouseDown(object sender, MouseButtonEventArgs e)
    {
        var item = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (item?.DataContext is Profile profile)
        {
            profileDragStart = e.GetPosition(Sidebar);
            draggedProfile = profile;
        }
        else
        {
            profileDragStart = null;
            draggedProfile = null;
        }
    }

    void ProfileMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || profileDragStart == null || draggedProfile == null)
        {
            profileDragStart = null;
            draggedProfile = null;
            return;
        }
        var delta = e.GetPosition(Sidebar) - profileDragStart.Value;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var profile = draggedProfile;
        profileDragStart = null;
        draggedProfile = null;
        DragDrop.DoDragDrop(Sidebar, new DataObject(typeof(Profile), profile), DragDropEffects.Move);
        ClearProfileDropTarget();
    }

    void ProfileDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(Profile)))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        var item = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        var panel = item?.Template.FindName("panel", item) as Border;
        if (panel != profileDropTarget)
        {
            ClearProfileDropTarget();
            profileDropTarget = panel;
            if (profileDropTarget != null) profileDropTarget.BorderBrush = (Brush)FindResource("Mint");
        }
    }

    void ProfileDragLeave(object sender, DragEventArgs e) => ClearProfileDropTarget();

    void ProfileDrop(object sender, DragEventArgs e)
    {
        ClearProfileDropTarget();
        if (e.Data.GetData(typeof(Profile)) is not Profile source) return;
        var item = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not Profile target || ReferenceEquals(source, target)) return;
        int from = draft.Profiles.IndexOf(source);
        int to = draft.Profiles.IndexOf(target);
        if (from >= 0 && to >= 0 && from != to)
        {
            draft.Profiles.Move(from, to);
            Select(source);
        }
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

    void AddGroupRule(object sender, RoutedEventArgs e)
    {
        var used = current.Rules.Where(r => !string.IsNullOrWhiteSpace(r.GroupId))
            .Select(r => r.GroupId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var group = draft.Groups.FirstOrDefault(g => !used.Contains(g.Id)) ?? draft.Groups.FirstOrDefault();
        if (group == null)
        {
            ShowGroups(sender, e);
            return;
        }
        var rule = new Rule { GroupId = group.Id, Target = current.Screens.LastOrDefault()?.Id ?? "" };
        current.Rules.Add(rule);
        DrawRules();
        Editor.ScrollToBottom();
    }

    void AddGroup(object sender, RoutedEventArgs e)
    {
        var group = new AppGroup { Name = "Novo grupo" };
        group.Apps.Add("");
        draft.Groups.Add(group);
        DrawGroups();
        GroupsView.ScrollToBottom();
    }

    void DrawGroups()
    {
        GroupsList.Children.Clear();
        if (draft.Groups.Count == 0)
        {
            GroupsList.Children.Add(new TextBlock
            {
                Text = "Nenhum grupo criado ainda. Clique em Novo grupo para começar.",
                Foreground = (Brush)FindResource("Muted"),
                Margin = new Thickness(0, 6, 0, 0)
            });
            return;
        }
        foreach (var group in draft.Groups)
        {
            var body = new StackPanel();
            var card = new Border
            {
                Background = Brush("#182535"),
                BorderBrush = Brush("#2A3A50"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Margin = new Thickness(0, 0, 0, 14),
                Padding = new Thickness(16, 14, 16, 14),
                Child = body
            };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var removeGroup = new Button
            {
                Style = (Style)FindResource("Icon"),
                Content = "\uE74D",
                ToolTip = "Excluir grupo",
                Padding = new Thickness(7)
            };
            removeGroup.Click += (_, _) =>
            {
                bool inUse = draft.Profiles.Any(p => p.Rules.Any(r =>
                    string.Equals(r.GroupId, group.Id, StringComparison.OrdinalIgnoreCase)));
                var prompt = inUse
                    ? $"Excluir o grupo “{group.Name}”? As regras que usam este grupo serão removidas dos perfis."
                    : $"Excluir o grupo “{group.Name}”?";
                if (MessageBox.Show(this, prompt, "TelaFlow", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;
                foreach (var p in draft.Profiles)
                    foreach (var r in p.Rules.Where(r => string.Equals(r.GroupId, group.Id, StringComparison.OrdinalIgnoreCase)).ToArray())
                        p.Rules.Remove(r);
                draft.Groups.Remove(group);
                DrawGroups();
            };
            DockPanel.SetDock(removeGroup, Dock.Right);
            header.Children.Add(removeGroup);
            var addApp = new Button
            {
                Content = "＋  App",
                Padding = new Thickness(10, 6, 10, 6),
                FontSize = 12,
                Margin = new Thickness(0, 0, 6, 0)
            };
            addApp.Click += (_, _) => { group.Apps.Add(""); DrawGroups(); };
            DockPanel.SetDock(addApp, Dock.Right);
            header.Children.Add(addApp);
            var nameBox = new TextBox
            {
                Text = group.Name,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 12, 0),
                ToolTip = "Nome do grupo"
            };
            nameBox.TextChanged += (_, _) => group.Name = nameBox.Text;
            header.Children.Add(nameBox);
            body.Children.Add(header);

            for (int i = 0; i < group.Apps.Count; i++)
            {
                int index = i;
                var appRow = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                var removeApp = new Button
                {
                    Style = (Style)FindResource("Icon"),
                    Content = "\uE711",
                    ToolTip = "Remover aplicativo do grupo",
                    Padding = new Thickness(6),
                    Width = 32,
                    FontSize = 14
                };
                removeApp.Click += (_, _) => { group.Apps.RemoveAt(index); DrawGroups(); };
                DockPanel.SetDock(removeApp, Dock.Right);
                var appBox = new TextBox { Text = group.Apps[index], ToolTip = "Nome do processo, ex. firefox.exe" };
                appBox.TextChanged += (_, _) => group.Apps[index] = appBox.Text;
                var browse = new Button
                {
                    Style = (Style)FindResource("Icon"),
                    Content = "\uE8B7",
                    ToolTip = "Escolher processo ou procurar executável",
                    Padding = new Thickness(6),
                    Width = 32,
                    FontSize = 15
                };
                browse.Click += (_, _) =>
                {
                    var dialog = new AppPicker { Owner = this };
                    if (dialog.ShowDialog() == true) appBox.Text = dialog.SelectedExe;
                };
                DockPanel.SetDock(browse, Dock.Right);
                appRow.Children.Add(removeApp);
                appRow.Children.Add(browse);
                appRow.Children.Add(appBox);
                body.Children.Add(appRow);
            }
            GroupsList.Children.Add(card);
        }
    }

    void DrawRules()
    {
        drawing = true;
        Options(DefaultTarget, Targets("Não mover"), current.DefaultTarget);
        AddGroupRuleButton.IsEnabled = draft.Groups.Count > 0;
        Rules.Children.Clear();
        foreach (var rule in current.Rules)
        {
            var field = Row(rule);
            if (field != null && rule.Exe.Length == 0) field.Focus();
        }
        drawing = false;
    }

    void ClearRuleDropTarget()
    {
        if (ruleDropTarget == null) return;
        ruleDropTarget.BorderBrush = Brushes.Transparent;
        ruleDropTarget = null;
    }

    TextBox? Row(Rule rule)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 7), Background = Brushes.Transparent, AllowDrop = true, Tag = rule };
        for (int i = 0; i < 3; i++) row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions[0].Width = new GridLength(1.35, GridUnitType.Star);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        var dropIndicator = new Border
        {
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0, 2, 0, 2),
            CornerRadius = new CornerRadius(6),
            IsHitTestVisible = false
        };
        Grid.SetColumnSpan(dropIndicator, 4);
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
        var grip = new TextBlock
        {
            Text = "\uE700",
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            FontSize = 13,
            Foreground = Brush("#5A6C84"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.SizeAll,
            ToolTip = "Arraste para reordenar"
        };
        var source = new DockPanel();
        DockPanel.SetDock(grip, Dock.Left);
        source.Children.Add(grip);
        TextBox? app = null;
        if (!string.IsNullOrWhiteSpace(rule.GroupId))
        {
            var groupCombo = new ComboBox();
            var groupChoices = draft.Groups.ToDictionary(g => g.Id, g => $"{g.Name} ({g.Apps.Count})");
            if (!groupChoices.ContainsKey(rule.GroupId)) groupChoices[rule.GroupId] = "Grupo removido";
            Options(groupCombo, groupChoices, rule.GroupId);
            groupCombo.SelectionChanged += (_, _) =>
            {
                if (groupCombo.SelectedValue is string id) rule.GroupId = id;
            };
            source.Children.Add(groupCombo);
        }
        else
        {
            app = new TextBox { Text = rule.Exe, ToolTip = "Nome do processo, ex. firefox.exe" };
            app.TextChanged += (_, _) => rule.Exe = app.Text;
            var browse = ActionButton("\uE8B7", "Escolher processo ou procurar executável", () =>
            {
                var dialog = new AppPicker { Owner = this };
                if (dialog.ShowDialog() == true) app.Text = dialog.SelectedExe;
            });
            DockPanel.SetDock(browse, Dock.Right);
            source.Children.Add(browse);
            source.Children.Add(app);
        }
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
        row.Children.Add(dropIndicator);
        row.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var origin = e.OriginalSource as DependencyObject;
            if (origin != grip && (FindAncestor<TextBoxBase>(origin) != null ||
                FindAncestor<ComboBox>(origin) != null || FindAncestor<ButtonBase>(origin) != null))
            {
                ruleDragStart = null;
                draggedRule = null;
                return;
            }
            ruleDragStart = e.GetPosition(Rules);
            draggedRule = rule;
        };
        row.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || ruleDragStart == null || draggedRule != rule) return;
            var delta = e.GetPosition(Rules) - ruleDragStart.Value;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            ruleDragStart = null;
            draggedRule = null;
            DragDrop.DoDragDrop(row, new DataObject(typeof(Rule), rule), DragDropEffects.Move);
            ClearRuleDropTarget();
        };
        row.DragOver += (_, e) =>
        {
            if (!e.Data.GetDataPresent(typeof(Rule)))
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            if (dropIndicator != ruleDropTarget)
            {
                ClearRuleDropTarget();
                ruleDropTarget = dropIndicator;
                ruleDropTarget.BorderBrush = (Brush)FindResource("Mint");
            }
        };
        row.DragLeave += (_, _) => ClearRuleDropTarget();
        row.Drop += (_, e) =>
        {
            ClearRuleDropTarget();
            if (e.Data.GetData(typeof(Rule)) is not Rule dragged || ReferenceEquals(dragged, rule)) return;
            int from = current.Rules.IndexOf(dragged);
            int to = current.Rules.IndexOf(rule);
            if (from >= 0 && to >= 0 && from != to)
            {
                current.Rules.Move(from, to);
                DrawRules();
                ((FrameworkElement)Rules.Children[to]).BringIntoView();
            }
        };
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
