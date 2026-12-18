namespace S2NextProject.Services;

/// <summary>Keeps MessageBox out of the view models so they stay testable.</summary>
public interface IDialogService
{
    bool Confirm(string message, string title);
    void ShowError(string message, string title = "Error");
}
