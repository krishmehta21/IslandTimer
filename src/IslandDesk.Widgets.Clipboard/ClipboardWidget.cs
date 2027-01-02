using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Clipboard;

public sealed class ClipboardWidget : IWidget, IDisposable
{
    private static readonly string[] Keywords =
    [
        "clipboard", "copy", "paste", "history", "text", "snippets", "pin"
    ];

    private ClipboardView? _view;
    private bool _disposed;

    public string Id => "clipboard";
    public string Title => "Clipboard";
    public string IconGlyph => "\uE77F";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        if (_view is null && !_disposed)
        {
            _view = new ClipboardView();
        }

        return _view ?? throw new ObjectDisposedException(nameof(ClipboardWidget));
    }

    public void OnActivate()
    {
        if (_disposed)
        {
            return;
        }

        _view?.OnWidgetActivated();
    }

    public void OnDeactivate()
    {
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _view?.Dispose();
        _view = null;
    }
}
