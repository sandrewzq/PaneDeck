using PaneDeck.Core.Operations;
using PaneDeck.Native;

namespace PaneDeck.App.Services;

public sealed class NativeTrashService(NativePlugin native) : ITrashService
{
    public bool TryTrash(string path, out string? trashedPath) =>
        native.TryTrash(path, out trashedPath);
}
