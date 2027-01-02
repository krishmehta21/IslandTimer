using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using WinRT;

namespace IslandDesk.Theming;

/// <summary>
/// Applies translucent iOS-style frosted glassmorphism via DesktopAcrylicController
/// on Windows 11/10, falling back cleanly if system backdrop is unavailable.
/// </summary>
public sealed class GlassBackdropHelper : IDisposable
{
    private DesktopAcrylicController? _acrylicController;
    private SystemBackdropConfiguration? _configurationSource;

    public bool TryAttach(Window window, string tintHex = "#17141D", float tintOpacity = 0.42f, float luminosityOpacity = 0.65f)
    {
        if (!DesktopAcrylicController.IsSupported())
        {
            return false;
        }

        _configurationSource = new SystemBackdropConfiguration
        {
            IsInputActive = true,
            Theme = SystemBackdropTheme.Dark
        };

        _acrylicController = new DesktopAcrylicController
        {
            Kind = DesktopAcrylicKind.Thin,
            TintColor = ThemeService.ParseColor(tintHex),
            TintOpacity = tintOpacity,
            LuminosityOpacity = luminosityOpacity,
            FallbackColor = ThemeService.ParseColor("#E017141D")
        };

        _acrylicController.AddSystemBackdropTarget(window.As<ICompositionSupportsSystemBackdrop>());
        _acrylicController.SetSystemBackdropConfiguration(_configurationSource);
        return true;
    }

    public void UpdateTint(string tintHex, float tintOpacity = 0.42f, float luminosityOpacity = 0.65f)
    {
        if (_acrylicController is null) return;
        _acrylicController.TintColor = ThemeService.ParseColor(tintHex);
        _acrylicController.TintOpacity = tintOpacity;
        _acrylicController.LuminosityOpacity = luminosityOpacity;
    }

    public void Dispose()
    {
        _acrylicController?.Dispose();
        _acrylicController = null;
        _configurationSource = null;
    }
}
