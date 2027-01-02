namespace IslandDesk.Core.Widgets;

public interface IWidgetSettingsSchema
{
    IReadOnlyList<WidgetSettingField> Fields { get; }
}

public sealed record WidgetSettingField(
    string Key,
    string Label,
    WidgetSettingType Type,
    object? DefaultValue,
    string? Description = null);

public enum WidgetSettingType
{
    Toggle,
    Text,
    Number,
    Choice
}

public interface IWidget
{
    string Id { get; }
    string Title { get; }
    string IconGlyph { get; }
    string[] SearchKeywords { get; }
    IWidgetSettingsSchema? SettingsSchema { get; }

    object CreateView();
    void OnActivate();
    void OnDeactivate();
}

public interface IWidgetRegistry
{
    void Register(IWidget widget);
    IReadOnlyList<IWidget> GetAll();
    IWidget? GetById(string id);
    IReadOnlyList<IWidget> Search(string? query);
}
