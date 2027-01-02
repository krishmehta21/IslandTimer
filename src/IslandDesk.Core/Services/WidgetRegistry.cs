using IslandDesk.Core.Widgets;

namespace IslandDesk.Core.Services;

public sealed class WidgetRegistry : IWidgetRegistry
{
    private readonly List<IWidget> _widgets = [];
    private readonly Dictionary<string, IWidget> _byId = new(StringComparer.OrdinalIgnoreCase);

    public void Register(IWidget widget)
    {
        ArgumentNullException.ThrowIfNull(widget);
        if (_byId.ContainsKey(widget.Id))
        {
            throw new InvalidOperationException($"Widget '{widget.Id}' is already registered.");
        }

        _widgets.Add(widget);
        _byId[widget.Id] = widget;
    }

    public IReadOnlyList<IWidget> GetAll() => _widgets;

    public IWidget? GetById(string id) =>
        _byId.TryGetValue(id, out var widget) ? widget : null;

    public IReadOnlyList<IWidget> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _widgets;
        }

        var trimmed = query.Trim();
        return _widgets
            .Where(w =>
                w.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                w.Id.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                w.SearchKeywords.Any(k => k.Contains(trimmed, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
