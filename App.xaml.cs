using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Storage;

namespace MultiRfApp;

public partial class App : Application
{
    const string ThemeKey = "ui_theme";   // "claro" | "oscuro" | "auto"

    public App()
    {
        InitializeComponent();
        // En el arranque solo mergeamos el diccionario que toque (las paginas aun no existen,
        // asi que tomaran los colores correctos al construirse). No reconstruimos.
        ApplyTheme(SavedTheme, rebuild: false);
        // Si el ajuste es "auto", seguir los cambios de tema del sistema.
        RequestedThemeChanged += (_, _) => { if (SavedTheme == "auto") ApplyTheme("auto"); };
    }

    public static string SavedTheme => Preferences.Get(ThemeKey, "auto");

    protected override Window CreateWindow(IActivationState? activationState)
        => new Window(new AppShell());

    /// <summary>Aplica el tema ("claro"/"oscuro"/"auto"): guarda la preferencia, fija UserAppTheme
    /// (controles nativos + estilos base) y mergea/quita ThemeDark. Con rebuild=true reconstruye la
    /// ventana para que las paginas (que usan StaticResource) tomen los colores nuevos.</summary>
    public void ApplyTheme(string theme, bool rebuild = true)
    {
        Preferences.Set(ThemeKey, theme);
        UserAppTheme = theme switch
        {
            "claro"  => AppTheme.Light,
            "oscuro" => AppTheme.Dark,
            _        => AppTheme.Unspecified,   // auto = sigue el sistema
        };
        SyncThemeDict();
        UpdateNativeBars();
        if (rebuild)
            Dispatcher.Dispatch(() => { if (Windows.Count > 0) Windows[0].Page = new AppShell(); });
    }

    /// <summary>Sincroniza la barra de estado y la de navegacion de Android con el tema EFECTIVO
    /// (chrome claro/oscuro + color de iconos). Hace falta hacerlo en codigo porque el tema se
    /// puede forzar (claro/oscuro) independientemente del sistema, cosa que los recursos day/night
    /// no cubren. Si la ventana aun no existe (arranque), no hace nada y lo repite MainActivity.OnResume.</summary>
    public void UpdateNativeBars()
    {
#if ANDROID
        try
        {
            var window = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window;
            if (window is null) return;
            bool dark = EffectiveDark();
            var chrome = Android.Graphics.Color.ParseColor(dark ? "#272936" : "#F9F5F3");
            window.SetStatusBarColor(chrome);
            window.SetNavigationBarColor(chrome);
            var controller = AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView);
            if (controller is not null)
            {
                controller.AppearanceLightStatusBars = !dark;        // iconos oscuros sobre chrome claro
                controller.AppearanceLightNavigationBars = !dark;
            }
        }
        catch { /* ventana no lista todavia: lo hara MainActivity.OnResume */ }
#endif
    }

    bool EffectiveDark()
    {
        var t = SavedTheme;
        if (t == "oscuro") return true;
        if (t == "claro")  return false;
        return PlatformAppTheme == AppTheme.Dark;   // auto
    }

    void SyncThemeDict()
    {
        bool dark = EffectiveDark();
        var merged = Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d => d is Themes.ThemeDark);
        if (dark && existing is null) merged.Add(new Themes.ThemeDark());
        else if (!dark && existing is not null) merged.Remove(existing);
    }
}
