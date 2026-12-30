global using System;
global using System.Linq;
global using System.IO;
global using System.Collections.Generic;
global using System.Collections.ObjectModel;
namespace TelaFlow;

public record Display(string Id, string Name, string Device, bool Primary, int X, int Y, int Width, int Height);
public class Settings
{
    public ObservableCollection<Profile> Profiles { get; set; } = new();
    public ObservableCollection<AppGroup> Groups { get; set; } = new();
    public bool StartOnLogin { get; set; }
    public bool Enabled { get; set; }
    public bool Automatic { get; set; } = true;
    public string SelectedId { get; set; } = "";
    public bool PowerToysBannerDismissed { get; set; }
}
public class AppGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public ObservableCollection<string> Apps { get; set; } = new();
}
public class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public ObservableCollection<ScreenConfig> Screens { get; set; } = new();
    public ObservableCollection<Rule> Rules { get; set; } = new();
    public string DefaultTarget { get; set; } = "";
}
public class ScreenConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Layout { get; set; } = "";
}
public class Rule
{
    public string Exe { get; set; } = "";
    public string GroupId { get; set; } = "";
    public string Target { get; set; } = "";
    public string Position { get; set; } = "keep";
}
