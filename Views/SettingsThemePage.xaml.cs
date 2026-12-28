namespace MultiRfApp.Views;

/// <summary>Ajustes › Tema: Claro / Oscuro / Automático. Persiste en App ("ui_theme") y aplica
/// el tema (reconstruye la ventana para recolorear las páginas).</summary>
public partial class SettingsThemePage : ContentPage
{
    bool _loading;

    public SettingsThemePage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _loading = true;
        switch (App.SavedTheme)
        {
            case "claro":  RbLight.IsChecked = true; break;
            case "oscuro": RbDark.IsChecked = true; break;
            default:       RbAuto.IsChecked = true; break;
        }
        _loading = false;
    }

    void OnPick(object? sender, CheckedChangedEventArgs e)
    {
        if (_loading || !e.Value) return;   // solo reaccionar al que se MARCA (no al que se desmarca)
        var theme = sender == RbLight ? "claro" : sender == RbDark ? "oscuro" : "auto";
        if (Application.Current is App app) app.ApplyTheme(theme);
    }
}
