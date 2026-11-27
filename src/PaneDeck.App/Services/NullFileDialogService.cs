using PaneDeck.Core.Operations;

namespace PaneDeck.App.Services;

/// <summary>测试或无窗口环境下的保守实现。</summary>
public sealed class NullFileDialogService : IFileDialogService
{
    public static NullFileDialogService Instance { get; } = new();

    public Task<string?> PromptForNameAsync(string title, string prompt, string initialValue) =>
        Task.FromResult<string?>(null);

    public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(false);

    public Task<ConflictResolution> ResolveConflictAsync(FileConflict conflict) =>
        Task.FromResult(ConflictResolution.Skip);
}
