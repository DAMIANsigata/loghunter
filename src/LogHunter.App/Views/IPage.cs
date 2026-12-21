namespace LogHunter.App.Views;

/// <summary>Implemented by every page shown in the main window.</summary>
public interface IPage
{
    string Title { get; }
    string Subtitle { get; }
}

/// <summary>Pages that refresh their data when they are shown.</summary>
public interface IRefreshable
{
    void OnNavigated();
}
