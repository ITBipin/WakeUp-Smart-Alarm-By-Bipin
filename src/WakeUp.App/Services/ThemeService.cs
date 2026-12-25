using System.Windows;
using WakeUp.Core.Enums;

namespace WakeUp.App.Services;

public sealed class ThemeService
{
    private const string DarkUri = "Themes/DarkTheme.xaml";
    private const string LightUri = "Themes/LightTheme.xaml";

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Dark;

    public void ApplyTheme(AppTheme theme)
    {
        CurrentTheme = theme;
        var app = System.Windows.Application.Current;
        if (app is null) return;

        var targetUri = new Uri(theme == AppTheme.Light ? LightUri : DarkUri, UriKind.Relative);
        var merged = app.Resources.MergedDictionaries;

        var existing = merged.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        var newDict = new ResourceDictionary { Source = targetUri };
        if (existing is not null)
        {
            var idx = merged.IndexOf(existing);
            merged[idx] = newDict;
        }
        else
        {
            merged.Insert(0, newDict);
        }
    }
}
