namespace TelaFlow;

public interface IController
{
    Settings Draft();
    Display[] Displays();
    string Status { get; }
    void Save(Settings edited);
    void Apply();
    void DismissPowerToysBanner() { }
}
