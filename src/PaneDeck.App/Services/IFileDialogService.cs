using PaneDeck.Core.Operations;

namespace PaneDeck.App.Services;

public interface IFileDialogService
{
    Task<string?> PromptForNameAsync(string title, string prompt, string initialValue);

    Task<bool> ConfirmAsync(string title, string message);

    Task<ConflictResolution> ResolveConflictAsync(FileConflict conflict);
}
